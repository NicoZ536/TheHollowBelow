#!/usr/bin/env python3
"""THE HOLLOW BELOW - performance log analyzer (Owner: qa-integration, Session 6).

Reads frame logs in the THB-PERF v1 CSV format (see docs/qa/PERF_LOG_FORMAT.md),
computes FPS, 1% lows, frame-time percentiles, sustained drops, hitches (shader-stall
proxy), memory trend, performance trend (thermal throttling indicator), load times
and errors, and judges the run against thresholds (Tools/qa/perf_thresholds.json).

Verdicts:
  PASS                 every hard threshold met, no warnings
  PASS_WITH_WARNINGS   hard thresholds met, at least one soft threshold missed
  FAIL                 at least one hard threshold missed
  INCOMPLETE           the run is shorter than the requested long-run tier
                       (a short run can never pass a 10/20/30 minute test)
  INVALID              the log cannot be evaluated (no/broken data)

Usage:
  python3 Tools/qa/perf_analyze.py run.csv [--tier 10|20|30] [--thresholds file]
                                   [--json out.json] [--markdown out.md]
Exit code: 0 PASS/PASS_WITH_WARNINGS, 1 FAIL, 3 INCOMPLETE, 4 INVALID, 2 tool failure.
"""
from __future__ import annotations

import argparse
import csv
import io
import json
import math
import sys
from dataclasses import dataclass, field
from pathlib import Path
from typing import Dict, List, Optional, Sequence, Tuple

FORMAT_TAG = "THB-PERF v1"
REQUIRED_COLUMNS = ("t_s", "frame_ms")
OPTIONAL_COLUMNS = ("cpu_ms", "gpu_ms", "alloc_mb", "reserved_mb", "gc_mb", "gc_alloc_b", "scene", "marker")

# Defaults follow docs/PERFORMANCE_REQUIREMENTS.md (§2, §5, §7, §10.2). Per-scenario overrides
# (BM-01 ... BM-06) live in Tools/qa/perf_thresholds.json under "scenarios".
DEFAULT_THRESHOLDS: Dict[str, float] = {
    "frame_budget_ms": 1000.0 / 30.0,     # 33.33 ms
    "min_avg_fps": 30.0,                  # hard
    "target_avg_fps": 40.0,               # soft: wanted 40-45 FPS headroom
    "min_one_percent_low_fps": 25.0,      # hard
    "sustained_window_s": 2.0,            # a drop counts as sustained when a window this long
    "max_sustained_drops": 0,             # hard: ... averages above the frame budget
    "hitch_ms": 100.0,                    # frame longer than this outside loads = stall
    "max_hitches_after_warmup": 2,        # hard
    "warmup_s": 60.0,                     # ignored for hitches/memory trend
    "max_memory_slope_mb_per_min": 2.0,   # hard (leak indicator), needs >= 5 min of data
    "max_peak_reserved_mb": 3000.0,       # hard: PERFORMANCE_REQUIREMENTS §2/§10.2 (3.0 GB)
    "max_p99_frame_ms": 33.3,             # hard: P99 <= 33.3 ms (§2, §10.2)
    "max_frame_ms": 0.0,                  # hard when > 0: no gameplay frame above this (BM-06: 50 ms)
    "max_avg_gc_alloc_bytes": 1024.0,     # hard: average GC allocation per frame (§7), needs gc_alloc_b
    "max_perf_degradation_pct": 10.0,     # soft: first vs last 3 minutes (thermal)
    "trend_window_s": 180.0,
    "max_load_time_s": 15.0,              # soft
    "max_errors": 0,                      # hard
    "tier_tolerance": 0.98,               # a 10-min tier needs >= 9.8 min of samples
}

HARD = "hard"
SOFT = "soft"


@dataclass
class Frame:
    t: float
    ms: float
    cpu: Optional[float] = None
    gpu: Optional[float] = None
    alloc: Optional[float] = None
    reserved: Optional[float] = None
    gc: Optional[float] = None
    gc_alloc: Optional[float] = None
    scene: str = ""
    marker: str = ""


@dataclass
class PerfLog:
    meta: Dict[str, str]
    frames: List[Frame]
    malformed_rows: int = 0


@dataclass
class Check:
    name: str
    kind: str          # hard | soft
    passed: bool
    value: object
    limit: object
    note: str = ""


@dataclass
class Result:
    verdict: str
    meta: Dict[str, str]
    metrics: Dict[str, object] = field(default_factory=dict)
    checks: List[Check] = field(default_factory=list)
    per_minute: List[Dict[str, float]] = field(default_factory=list)
    load_times: List[Tuple[str, float]] = field(default_factory=list)
    errors: List[str] = field(default_factory=list)
    reasons: List[str] = field(default_factory=list)


# ----------------------------------------------------------------------- parsing
def _num(value: Optional[str]) -> Optional[float]:
    if value is None:
        return None
    value = value.strip()
    if not value:
        return None
    x = float(value)
    if math.isnan(x) or math.isinf(x):
        raise ValueError("non-finite")
    return x


def parse_log(text: str) -> PerfLog:
    meta: Dict[str, str] = {}
    data_lines: List[str] = []
    for line in text.splitlines():
        if line.startswith("#"):
            body = line[1:].strip()
            if "=" in body:
                k, v = body.split("=", 1)
                meta[k.strip()] = v.strip()
            elif body:
                meta.setdefault("format", body)
        elif line.strip():
            data_lines.append(line)
    if not data_lines:
        return PerfLog(meta, [])
    reader = csv.DictReader(io.StringIO("\n".join(data_lines)))
    missing = [c for c in REQUIRED_COLUMNS if c not in (reader.fieldnames or [])]
    if missing:
        raise ValueError(f"missing required column(s): {', '.join(missing)}")
    frames: List[Frame] = []
    malformed = 0
    last_t = -math.inf
    for row in reader:
        try:
            t = _num(row.get("t_s"))
            ms = _num(row.get("frame_ms"))
            if t is None or ms is None or ms <= 0 or t < last_t:
                raise ValueError("bad time/frame value")
            f = Frame(t=t, ms=ms, cpu=_num(row.get("cpu_ms")), gpu=_num(row.get("gpu_ms")),
                      alloc=_num(row.get("alloc_mb")), reserved=_num(row.get("reserved_mb")),
                      gc=_num(row.get("gc_mb")), gc_alloc=_num(row.get("gc_alloc_b")), scene=(row.get("scene") or "").strip(),
                      marker=(row.get("marker") or "").strip())
        except (ValueError, TypeError):
            malformed += 1
            continue
        last_t = t
        frames.append(f)
    return PerfLog(meta, frames, malformed)


# ------------------------------------------------------------------------- stats
def percentile(sorted_values: Sequence[float], p: float) -> float:
    """Linear-interpolated percentile, p in [0, 100]; values must be sorted."""
    if not sorted_values:
        return float("nan")
    if len(sorted_values) == 1:
        return sorted_values[0]
    k = (len(sorted_values) - 1) * p / 100.0
    lo = math.floor(k)
    hi = math.ceil(k)
    if lo == hi:
        return sorted_values[int(k)]
    return sorted_values[lo] + (sorted_values[hi] - sorted_values[lo]) * (k - lo)


def avg_fps(frame_ms: Sequence[float]) -> float:
    total = sum(frame_ms)
    return 1000.0 * len(frame_ms) / total if total > 0 else float("nan")


def one_percent_low_fps(frame_ms: Sequence[float]) -> float:
    """FPS of the mean of the slowest floor(1 %) frames (at least one); same as HollowBelow.Rendering.Core."""
    if not frame_ms:
        return float("nan")
    worst = sorted(frame_ms, reverse=True)
    n = max(1, int(math.floor(len(worst) * 0.01)))
    return 1000.0 / (sum(worst[:n]) / n)


def linear_slope(xs: Sequence[float], ys: Sequence[float]) -> float:
    n = len(xs)
    if n < 2:
        return 0.0
    mx = sum(xs) / n
    my = sum(ys) / n
    den = sum((x - mx) ** 2 for x in xs)
    if den == 0:
        return 0.0
    return sum((x - mx) * (y - my) for x, y in zip(xs, ys)) / den


def load_intervals(frames: Sequence[Frame]) -> Tuple[List[Tuple[float, float]], List[Tuple[str, float]], List[str]]:
    """Returns (intervals, (label, seconds) list, problems) from load_begin/load_end markers."""
    intervals: List[Tuple[float, float]] = []
    times: List[Tuple[str, float]] = []
    problems: List[str] = []
    open_at: Optional[float] = None
    open_label = ""
    for f in frames:
        for marker in filter(None, (m.strip() for m in f.marker.split("|"))):
            name, _, arg = marker.partition(":")
            if name == "load_begin":
                if open_at is not None:
                    problems.append(f"load_begin at {f.t:.2f}s while a load is still open")
                open_at, open_label = f.t, arg or f.scene
            elif name == "load_end":
                if open_at is None:
                    problems.append(f"load_end at {f.t:.2f}s without load_begin")
                    continue
                # the frame carrying load_end is the long loading frame itself
                intervals.append((open_at, f.t))
                times.append((arg or open_label, f.t - open_at))
                open_at = None
    if open_at is not None:
        problems.append(f"load_begin at {open_at:.2f}s never finished")
        intervals.append((open_at, math.inf))
    return intervals, times, problems


def in_intervals(t: float, intervals: Sequence[Tuple[float, float]]) -> bool:
    return any(a <= t <= b for a, b in intervals)


def sustained_drops(frames: Sequence[Frame], budget_ms: float, window_s: float,
                    excluded: Sequence[Tuple[float, float]]) -> List[Tuple[float, float, float]]:
    """Non-overlapping windows of >= window_s whose mean frame time exceeds the budget.

    Returns (start_t, end_t, mean_ms). Frames inside load intervals are skipped; a time gap
    between consecutive usable frames (a skipped load) starts a new window, so a load
    never counts as a gameplay drop. t_s is the timestamp at the end of a frame."""
    usable = [f for f in frames if not in_intervals(f.t, excluded)]
    drops: List[Tuple[float, float, float]] = []
    start = 0
    acc_ms = 0.0

    def span(a: int, b: int) -> float:
        return usable[b].t - usable[a].t + usable[a].ms / 1000.0

    for i, f in enumerate(usable):
        if i > start and f.t - usable[i - 1].t > f.ms / 1000.0 + 0.25:
            start, acc_ms = i, 0.0
        acc_ms += f.ms
        # shrink from the left while the window would still cover window_s
        while start < i and span(start + 1, i) >= window_s:
            acc_ms -= usable[start].ms
            start += 1
        if span(start, i) >= window_s:
            mean = acc_ms / (i - start + 1)
            if mean > budget_ms:
                drops.append((usable[start].t - usable[start].ms / 1000.0, f.t, mean))
                start, acc_ms = i + 1, 0.0
    return drops


# ---------------------------------------------------------------------- analysis
def resolve_thresholds(config: Optional[Dict[str, object]], scenario: str) -> Dict[str, float]:
    """Defaults <- top-level config values <- config["scenarios"][<id>] for the log's scenario.

    The scenario id is the part of the "scenario" metadata before the first ':' or space (e.g. "BM-04")."""
    th: Dict[str, float] = dict(DEFAULT_THRESHOLDS)
    if not config:
        return th
    for k, v in config.items():
        if k != "scenarios" and not k.startswith("_"):
            th[k] = v  # type: ignore[assignment]
    sid = scenario.replace(" ", ":").split(":")[0].strip()
    overrides = (config.get("scenarios") or {}).get(sid)  # type: ignore[union-attr]
    if isinstance(overrides, dict):
        th.update({k: v for k, v in overrides.items() if not k.startswith("_")})
    return th


def analyze(log: PerfLog, thresholds: Optional[Dict[str, float]] = None,
            tier_minutes: Optional[int] = None) -> Result:
    th = resolve_thresholds(thresholds, log.meta.get("scenario", ""))
    res = Result(verdict="INVALID", meta=dict(log.meta))
    frames = log.frames
    total_rows = len(frames) + log.malformed_rows
    if len(frames) < 30:
        res.reasons.append(f"only {len(frames)} valid frame(s); need at least 30")
        return res
    if log.malformed_rows > 0.01 * total_rows:
        res.reasons.append(f"{log.malformed_rows} of {total_rows} rows malformed (>1 %)")
        return res

    budget = th["frame_budget_ms"]
    intervals, loads, load_problems = load_intervals(frames)
    res.load_times = loads
    res.errors = [f"{f.t:.2f}s {m}" for f in frames for m in f.marker.split("|") if m.strip().startswith("error")]
    res.errors += [f"marker problem: {p}" for p in load_problems]
    all_markers = [mk.strip() for f in frames for mk in f.marker.split("|") if mk.strip()]
    if any(mk.startswith("soak_begin") for mk in all_markers) and "soak_end" not in all_markers:
        res.errors.append("soak run has soak_begin but no soak_end (aborted, crashed or quit early)")

    gameplay = [f for f in frames if not in_intervals(f.t, intervals)]
    gp_ms = [f.ms for f in gameplay]
    if len(gp_ms) < 30:
        res.reasons.append("fewer than 30 gameplay frames outside loading")
        return res
    sorted_ms = sorted(gp_ms)
    duration = frames[-1].t - frames[0].t + frames[-1].ms / 1000.0
    m = res.metrics
    m["duration_s"] = round(duration, 2)
    m["frames"] = len(frames)
    m["gameplay_frames"] = len(gameplay)
    m["malformed_rows"] = log.malformed_rows
    m["avg_fps"] = round(avg_fps(gp_ms), 2)
    m["one_percent_low_fps"] = round(one_percent_low_fps(gp_ms), 2)
    m["frame_ms_p50"] = round(percentile(sorted_ms, 50), 2)
    m["frame_ms_p95"] = round(percentile(sorted_ms, 95), 2)
    m["frame_ms_p99"] = round(percentile(sorted_ms, 99), 2)
    m["frame_ms_max"] = round(sorted_ms[-1], 2)
    m["pct_frames_over_budget"] = round(100.0 * sum(1 for x in gp_ms if x > budget) / len(gp_ms), 2)
    gc_vals = [f.gc_alloc for f in gameplay if f.gc_alloc is not None]
    if gc_vals:
        m["avg_gc_alloc_bytes"] = round(sum(gc_vals) / len(gc_vals), 1)
        m["max_gc_alloc_bytes"] = round(max(gc_vals), 1)
    for key, attr in (("cpu_ms_p95", "cpu"), ("gpu_ms_p95", "gpu")):
        vals = sorted(getattr(f, attr) for f in gameplay if getattr(f, attr) is not None)
        if vals:
            m[key] = round(percentile(vals, 95), 2)

    drops = sustained_drops(frames, budget, th["sustained_window_s"], intervals)
    m["sustained_drops"] = len(drops)
    m["sustained_drop_windows"] = [(round(a, 2), round(b, 2), round(c, 2)) for a, b, c in drops[:20]]

    t0 = frames[0].t
    hitches = [f for f in gameplay if f.ms > th["hitch_ms"] and f.t - t0 >= th["warmup_s"]]
    m["hitches_after_warmup"] = len(hitches)
    m["hitch_times_s"] = [round(f.t, 2) for f in hitches[:20]]

    # memory
    mem_series = [(f.t, f.reserved if f.reserved is not None else f.alloc) for f in frames]
    mem_series = [(t, v) for t, v in mem_series if v is not None]
    mem_after = [(t, v) for t, v in mem_series if t - t0 >= th["warmup_s"]]
    memory_trend_valid = bool(mem_after) and (mem_after[-1][0] - mem_after[0][0]) >= 300.0
    if mem_series:
        m["memory_peak_mb"] = round(max(v for _, v in mem_series), 1)
        m["memory_start_mb"] = round(mem_series[0][1], 1)
        m["memory_end_mb"] = round(mem_series[-1][1], 1)
    if memory_trend_valid:
        slope_per_s = linear_slope([t for t, _ in mem_after], [v for _, v in mem_after])
        m["memory_slope_mb_per_min"] = round(slope_per_s * 60.0, 3)

    # per-minute and trend
    buckets: Dict[int, List[float]] = {}
    for f in gameplay:
        buckets.setdefault(int((f.t - t0) // 60), []).append(f.ms)
    for minute in sorted(buckets):
        vals = buckets[minute]
        res.per_minute.append({"minute": minute, "avg_fps": round(avg_fps(vals), 2),
                               "one_percent_low_fps": round(one_percent_low_fps(vals), 2),
                               "frames": len(vals)})
    window = th["trend_window_s"]
    first = [f.ms for f in gameplay if f.t - t0 < window]
    last = [f.ms for f in gameplay if frames[-1].t - f.t < window]
    trend_valid = duration >= 3 * window
    if trend_valid and first and last:
        a, b = avg_fps(first), avg_fps(last)
        m["avg_fps_first_window"] = round(a, 2)
        m["avg_fps_last_window"] = round(b, 2)
        m["perf_degradation_pct"] = round(100.0 * (a - b) / a, 2) if a > 0 else 0.0
        mins = [p["minute"] for p in res.per_minute]
        m["fps_slope_per_min"] = round(linear_slope(mins, [p["avg_fps"] for p in res.per_minute]), 3)
    thermal = [mk for f in frames for mk in f.marker.split("|") if mk.strip().startswith("thermal:")]
    if thermal:
        m["thermal_states"] = sorted(set(x.strip() for x in thermal))
    if loads:
        m["max_load_time_s"] = round(max(s for _, s in loads), 2)
    m["errors"] = len(res.errors)

    # ---------------------------------------------------------------- checks
    def add(name: str, kind: str, passed: bool, value: object, limit: object, note: str = "") -> None:
        res.checks.append(Check(name, kind, passed, value, limit, note))

    add("avg_fps", HARD, m["avg_fps"] >= th["min_avg_fps"], m["avg_fps"], f">= {th['min_avg_fps']}")
    add("avg_fps_headroom", SOFT, m["avg_fps"] >= th["target_avg_fps"], m["avg_fps"], f">= {th['target_avg_fps']}",
        "40-45 FPS reserve wanted")
    add("one_percent_low_fps", HARD, m["one_percent_low_fps"] >= th["min_one_percent_low_fps"],
        m["one_percent_low_fps"], f">= {th['min_one_percent_low_fps']}")
    add("sustained_drops", HARD, len(drops) <= th["max_sustained_drops"], len(drops),
        f"<= {int(th['max_sustained_drops'])}", f"windows >= {th['sustained_window_s']} s above {budget:.2f} ms")
    add("hitches_after_warmup", HARD, len(hitches) <= th["max_hitches_after_warmup"], len(hitches),
        f"<= {int(th['max_hitches_after_warmup'])}", f"frames > {th['hitch_ms']} ms outside loads (shader stall proxy)")
    if "memory_peak_mb" in m:
        add("memory_peak_mb", HARD, m["memory_peak_mb"] <= th["max_peak_reserved_mb"], m["memory_peak_mb"],
            f"<= {th['max_peak_reserved_mb']}")
    else:
        add("memory_peak_mb", SOFT, False, None, "data", "no memory columns in log")
    if memory_trend_valid:
        add("memory_slope", HARD, m["memory_slope_mb_per_min"] <= th["max_memory_slope_mb_per_min"],
            m["memory_slope_mb_per_min"], f"<= {th['max_memory_slope_mb_per_min']} MB/min")
    else:
        add("memory_slope", SOFT, False, None, ">= 5 min after warm-up",
            "not evaluated: run too short or no memory data")
    if "perf_degradation_pct" in m:
        add("perf_degradation", SOFT, m["perf_degradation_pct"] <= th["max_perf_degradation_pct"],
            m["perf_degradation_pct"], f"<= {th['max_perf_degradation_pct']} %", "thermal throttling indicator")
        add("last_window_fps", HARD, m["avg_fps_last_window"] >= th["min_avg_fps"], m["avg_fps_last_window"],
            f">= {th['min_avg_fps']}", "performance at the end of the run")
    else:
        add("perf_degradation", SOFT, False, None, f">= {3 * window / 60:.0f} min", "not evaluated: run too short")
    if loads:
        add("max_load_time", SOFT, m["max_load_time_s"] <= th["max_load_time_s"], m["max_load_time_s"],
            f"<= {th['max_load_time_s']} s")
    add("p99_frame_ms", HARD, m["frame_ms_p99"] <= th["max_p99_frame_ms"], m["frame_ms_p99"],
        f"<= {th['max_p99_frame_ms']} ms")
    if th.get("max_frame_ms", 0) > 0:
        over = [f for f in gameplay if f.ms > th["max_frame_ms"] and f.t - t0 >= th["warmup_s"]]
        add("max_frame_ms", HARD, not over, m["frame_ms_max"], f"no frame > {th['max_frame_ms']} ms",
            f"{len(over)} frame(s) above limit")
    if "avg_gc_alloc_bytes" in m:
        add("gc_alloc_per_frame", HARD, m["avg_gc_alloc_bytes"] <= th["max_avg_gc_alloc_bytes"],
            m["avg_gc_alloc_bytes"], f"<= {th['max_avg_gc_alloc_bytes']} B avg")
    m["thresholds_applied"] = {k: th[k] for k in ("min_avg_fps", "max_p99_frame_ms", "max_frame_ms", "warmup_s")}
    add("errors", HARD, len(res.errors) <= th["max_errors"], len(res.errors), f"<= {int(th['max_errors'])}")

    hard_failed = [c for c in res.checks if c.kind == HARD and not c.passed]
    soft_failed = [c for c in res.checks if c.kind == SOFT and not c.passed]
    if hard_failed:
        res.verdict = "FAIL"
        res.reasons += [f"{c.name}: {c.value} (limit {c.limit})" for c in hard_failed]
    elif soft_failed:
        res.verdict = "PASS_WITH_WARNINGS"
    else:
        res.verdict = "PASS"

    if tier_minutes:
        needed = tier_minutes * 60.0 * th["tier_tolerance"]
        m["requested_tier_min"] = tier_minutes
        if duration < needed:
            res.reasons.insert(0, f"run lasted {duration / 60:.1f} min; the {tier_minutes}-min long-run test "
                                  f"needs >= {needed / 60:.1f} min. Short runs never count as long-run results.")
            if res.verdict != "FAIL":
                res.verdict = "INCOMPLETE"
    return res


# ----------------------------------------------------------------------- thermal
NOMINAL_STATES = {"nominal", "pmset-nominal"}


def parse_thermal_log(text: str) -> List[Tuple[float, str]]:
    """Reads Tools/qa/macos_thermal_log.sh output: unix_s,source,state."""
    rows: List[Tuple[float, str]] = []
    for row in csv.DictReader(io.StringIO(text)):
        try:
            t = float(row["unix_s"])
        except (KeyError, TypeError, ValueError):
            continue
        state = (row.get("state") or "").strip()
        if (row.get("source") or "") == "pmset":
            # pmset reports "No ... warning level has been recorded" when nothing is limited
            low = state.lower()
            state = "pmset-nominal" if ("no thermal warning" in low and "no performance warning" in low) or not low \
                else "pmset-warning: " + state
        rows.append((t, state))
    return rows


def apply_thermal(res: Result, samples: List[Tuple[float, str]]) -> None:
    if not samples:
        res.metrics["thermal_samples"] = 0
        return
    hot = [(t, s) for t, s in samples if s.lower() not in NOMINAL_STATES]
    res.metrics["thermal_samples"] = len(samples)
    res.metrics["thermal_non_nominal_pct"] = round(100.0 * len(hot) / len(samples), 1)
    res.metrics["thermal_states_seen"] = sorted({s for _, s in samples})
    if hot:
        res.metrics["thermal_first_non_nominal_after_s"] = round(hot[0][0] - samples[0][0], 1)
        res.checks.append(Check("thermal_state", SOFT, False, f"{len(hot)}/{len(samples)} samples non-nominal",
                                "all nominal", "device throttled; compare FPS trend with these timestamps"))
        if res.verdict == "PASS":
            res.verdict = "PASS_WITH_WARNINGS"


# ------------------------------------------------------------------------ output
def to_markdown(res: Result, source: str = "") -> str:
    out = [f"# Performance run: {res.meta.get('scenario', source or 'unknown')}", ""]
    out.append(f"**Verdict: {res.verdict}**")
    out.append("")
    if res.meta:
        out.append("| Meta | Value |")
        out.append("|---|---|")
        for k, v in sorted(res.meta.items()):
            out.append(f"| {k} | {v} |")
        out.append("")
    if res.reasons:
        out.append("Reasons:")
        out += [f"- {r}" for r in res.reasons]
        out.append("")
    if res.checks:
        out.append("| Check | Kind | Result | Value | Limit | Note |")
        out.append("|---|---|---|---|---|---|")
        for c in res.checks:
            out.append(f"| {c.name} | {c.kind} | {'ok' if c.passed else 'MISSED'} | {c.value} | {c.limit} | {c.note} |")
        out.append("")
    if res.metrics:
        out.append("| Metric | Value |")
        out.append("|---|---|")
        for k, v in res.metrics.items():
            out.append(f"| {k} | {v} |")
        out.append("")
    if res.per_minute:
        out.append("| Minute | Avg FPS | 1 % low FPS | Frames |")
        out.append("|---|---|---|---|")
        for p in res.per_minute:
            out.append(f"| {p['minute']} | {p['avg_fps']} | {p['one_percent_low_fps']} | {p['frames']} |")
        out.append("")
    if res.load_times:
        out.append("| Load | Seconds |")
        out.append("|---|---|")
        out += [f"| {k} | {v:.2f} |" for k, v in res.load_times]
        out.append("")
    if res.errors:
        out.append("Errors:")
        out += [f"- {e}" for e in res.errors[:50]]
    return "\n".join(out) + "\n"


def to_json(res: Result) -> Dict[str, object]:
    return {"verdict": res.verdict, "meta": res.meta, "metrics": res.metrics,
            "checks": [c.__dict__ for c in res.checks], "per_minute": res.per_minute,
            "load_times": res.load_times, "errors": res.errors, "reasons": res.reasons}


EXIT_CODES = {"PASS": 0, "PASS_WITH_WARNINGS": 0, "FAIL": 1, "INCOMPLETE": 3, "INVALID": 4}


def main(argv: Optional[List[str]] = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("log", type=Path)
    ap.add_argument("--tier", type=int, choices=(10, 20, 30), default=None,
                    help="long-run tier in minutes; shorter runs become INCOMPLETE")
    ap.add_argument("--thresholds", type=Path, default=None)
    ap.add_argument("--thermal", type=Path, default=None, help="CSV from Tools/qa/macos_thermal_log.sh")
    ap.add_argument("--json", type=Path, default=None)
    ap.add_argument("--markdown", type=Path, default=None)
    args = ap.parse_args(argv)
    try:
        thresholds = None
        path = args.thresholds or Path(__file__).with_name("perf_thresholds.json")
        if path.is_file():
            thresholds = json.loads(path.read_text(encoding="utf-8"))
        log = parse_log(args.log.read_text(encoding="utf-8"))
        res = analyze(log, thresholds, args.tier)
        if args.thermal:
            apply_thermal(res, parse_thermal_log(args.thermal.read_text(encoding="utf-8")))
    except Exception as exc:  # noqa: BLE001
        print(f"perf_analyze: tool failure: {exc!r}", file=sys.stderr)
        return 2
    md = to_markdown(res, args.log.name)
    if args.json:
        args.json.write_text(json.dumps(to_json(res), indent=2), encoding="utf-8")
    if args.markdown:
        args.markdown.write_text(md, encoding="utf-8")
    print(md)
    return EXIT_CODES[res.verdict]


if __name__ == "__main__":
    sys.exit(main())
