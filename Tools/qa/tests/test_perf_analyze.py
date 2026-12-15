"""Unit tests for Tools/qa/perf_analyze.py (run: python3 -m unittest discover -s Tools/qa/tests)."""
import json
import math
import random
import subprocess
import sys
import tempfile
import unittest
from pathlib import Path

QA_DIR = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(QA_DIR))

import perf_analyze as pa  # noqa: E402


def synth(seconds, fps=45.0, jitter=0.05, mem_start=1500.0, mem_slope_per_min=0.0, seed=1,
          spikes=(), slow_windows=(), loads=(), errors=(), fps_end=None, header=True):
    """Builds a THB-PERF v1 log. spikes: [(t, ms)], slow_windows: [(t0, t1, ms)],
    loads: [(t, seconds, label)], errors: [t], fps_end: linear fps ramp to this value."""
    rng = random.Random(seed)
    lines = []
    if header:
        lines += ["# THB-PERF v1", "# scenario=synthetic", "# device=test"]
    lines.append("t_s,frame_ms,cpu_ms,gpu_ms,alloc_mb,reserved_mb,gc_mb,scene,marker")
    t = 0.0
    pending_spikes = sorted(spikes)
    pending_loads = sorted(loads)
    pending_errors = sorted(errors)
    while t < seconds:
        cur_fps = fps if fps_end is None else fps + (fps_end - fps) * (t / seconds)
        ms = 1000.0 / cur_fps * (1 + rng.uniform(-jitter, jitter))
        marker = ""
        for a, b, slow_ms in slow_windows:
            if a <= t < b:
                ms = slow_ms
        if pending_spikes and t >= pending_spikes[0][0]:
            ms = pending_spikes.pop(0)[1]
        if pending_errors and t >= pending_errors[0]:
            pending_errors.pop(0)
            marker = "error:NullReferenceException"
        if pending_loads and t >= pending_loads[0][0]:
            _, dur, label = pending_loads.pop(0)
            lines.append(f"{t + ms / 1000:.4f},{ms:.3f},,,,,,,load_begin:{label}")
            t += ms / 1000
            ms = dur * 1000.0
            marker = f"load_end:{label}"
        t += ms / 1000.0
        mem = mem_start + mem_slope_per_min * t / 60.0
        lines.append(f"{t:.4f},{ms:.3f},{ms * 0.6:.3f},{ms * 0.8:.3f},{mem * 0.6:.2f},{mem:.2f},{mem * 0.1:.2f},Bench,{marker}")
    return "\n".join(lines) + "\n"


def run(text, tier=None, **th):
    return pa.analyze(pa.parse_log(text), th or None, tier)


class StatsTests(unittest.TestCase):
    def test_percentile_interpolates(self):
        self.assertAlmostEqual(pa.percentile([10, 20, 30, 40], 50), 25.0)
        self.assertEqual(pa.percentile([5], 99), 5)
        self.assertTrue(math.isnan(pa.percentile([], 50)))

    def test_one_percent_low_uses_worst_frames(self):
        frames = [10.0] * 99 + [100.0]
        self.assertAlmostEqual(pa.one_percent_low_fps(frames), 10.0)
        self.assertAlmostEqual(pa.avg_fps([20.0, 20.0]), 50.0)

    def test_slope(self):
        self.assertAlmostEqual(pa.linear_slope([0, 1, 2], [1, 3, 5]), 2.0)
        self.assertEqual(pa.linear_slope([1], [1]), 0.0)


class ParseTests(unittest.TestCase):
    def test_metadata_and_columns(self):
        log = pa.parse_log(synth(5))
        self.assertEqual(log.meta["scenario"], "synthetic")
        self.assertEqual(log.meta["format"], "THB-PERF v1")
        self.assertGreater(len(log.frames), 100)

    def test_missing_required_column_raises(self):
        with self.assertRaises(ValueError):
            pa.parse_log("t_s,cpu_ms\n0.1,3\n")

    def test_malformed_rows_counted(self):
        text = "t_s,frame_ms\n" + "\n".join(f"{i * 0.02:.2f},20" for i in range(1, 200)) + "\nabc,xyz\n0.0,20\n"
        log = pa.parse_log(text)
        self.assertEqual(log.malformed_rows, 2)  # non-numeric + time going backwards

    def test_too_many_malformed_rows_is_invalid(self):
        text = "t_s,frame_ms\n" + "\n".join(f"{i * 0.02:.2f},20" for i in range(1, 100)) + "\n" + "x,y\n" * 5
        self.assertEqual(run(text).verdict, "INVALID")

    def test_empty_log_is_invalid(self):
        self.assertEqual(run("# THB-PERF v1\n").verdict, "INVALID")


class VerdictTests(unittest.TestCase):
    def test_healthy_short_run_passes_with_warning_for_unevaluated_trends(self):
        res = run(synth(90, fps=45))
        self.assertIn(res.verdict, ("PASS", "PASS_WITH_WARNINGS"))
        self.assertGreater(res.metrics["avg_fps"], 40)
        names = {c.name: c for c in res.checks}
        self.assertFalse(names["memory_slope"].passed)  # not evaluated -> soft miss, never silent pass
        self.assertEqual(names["memory_slope"].kind, "soft")

    def test_healthy_long_run_passes(self):
        res = run(synth(11 * 60, fps=45), tier=10)
        self.assertEqual(res.verdict, "PASS", res.reasons + [c.__dict__ for c in res.checks if not c.passed])

    def test_short_run_never_passes_long_run_tier(self):
        res = run(synth(5 * 60, fps=60), tier=10)
        self.assertEqual(res.verdict, "INCOMPLETE")
        self.assertIn("Short runs never count", res.reasons[0])

    def test_low_fps_fails(self):
        res = run(synth(90, fps=25))
        self.assertEqual(res.verdict, "FAIL")
        self.assertTrue(any(r.startswith("avg_fps") for r in res.reasons))

    def test_fail_beats_incomplete(self):
        self.assertEqual(run(synth(60, fps=20), tier=30).verdict, "FAIL")

    def test_headroom_below_40_only_warns(self):
        res = run(synth(90, fps=34, jitter=0.01))
        self.assertEqual(res.verdict, "PASS_WITH_WARNINGS")

    def test_sustained_drop_detected(self):
        res = run(synth(90, fps=45, slow_windows=[(30, 34, 50.0)]))
        self.assertEqual(res.verdict, "FAIL")
        self.assertGreaterEqual(res.metrics["sustained_drops"], 1)

    def test_short_dip_is_not_a_sustained_drop(self):
        res = run(synth(90, fps=45, slow_windows=[(30, 30.5, 50.0)]))
        self.assertEqual(res.metrics["sustained_drops"], 0)

    def test_hitches_after_warmup_fail(self):
        res = run(synth(120, fps=45, spikes=[(70, 250), (80, 300), (90, 400)]))
        self.assertEqual(res.metrics["hitches_after_warmup"], 3)
        self.assertEqual(res.verdict, "FAIL")

    def test_hitches_during_warmup_ignored(self):
        res = run(synth(120, fps=45, spikes=[(10, 250), (20, 300), (30, 400)]))
        self.assertEqual(res.metrics["hitches_after_warmup"], 0)

    def test_loading_frames_are_not_hitches_or_drops(self):
        res = run(synth(120, fps=45, loads=[(70, 6.0, "Lab")]))
        self.assertEqual(res.metrics["hitches_after_warmup"], 0)
        self.assertEqual(res.metrics["sustained_drops"], 0)
        self.assertEqual(len(res.load_times), 1)
        self.assertAlmostEqual(res.load_times[0][1], 6.0, delta=0.1)

    def test_slow_load_warns(self):
        res = run(synth(120, fps=45, loads=[(70, 20.0, "Lab")]))
        self.assertFalse({c.name: c for c in res.checks}["max_load_time"].passed)

    def test_unfinished_load_is_an_error(self):
        text = synth(90, fps=45) + "90.5,20,,,,,,,load_begin:Lab\n"
        res = run(text)
        self.assertEqual(res.verdict, "FAIL")
        self.assertTrue(any("never finished" in e for e in res.errors))

    def test_error_markers_fail(self):
        res = run(synth(90, fps=45, errors=[40]))
        self.assertEqual(res.verdict, "FAIL")
        self.assertEqual(res.metrics["errors"], 1)

    def test_unfinished_soak_run_fails(self):
        lines = synth(90, fps=45).splitlines()
        lines[4] = lines[4].rstrip(",") + ",soak_begin:tier=10:minutes=10" if lines[4].endswith(",") else lines[4]
        res = run("\n".join(lines) + "\n")
        self.assertEqual(res.verdict, "FAIL")
        self.assertTrue(any("no soak_end" in e for e in res.errors))

    def test_memory_leak_detected(self):
        res = run(synth(11 * 60, fps=45, mem_slope_per_min=8.0), tier=10)
        self.assertEqual(res.verdict, "FAIL")
        self.assertGreater(res.metrics["memory_slope_mb_per_min"], 7)

    def test_memory_peak_over_budget_fails(self):
        res = run(synth(90, fps=45, mem_start=5000))
        self.assertEqual(res.verdict, "FAIL")

    def test_thermal_degradation_warns_when_fps_stays_above_30(self):
        res = run(synth(11 * 60, fps=50, fps_end=38), tier=10)
        self.assertEqual(res.verdict, "PASS_WITH_WARNINGS")
        self.assertGreater(res.metrics["perf_degradation_pct"], 10)

    def test_thermal_degradation_below_30_fails_even_if_average_ok(self):
        res = run(synth(21 * 60, fps=50, fps_end=24), tier=20)
        self.assertEqual(res.verdict, "FAIL")
        self.assertIn("last_window_fps", " ".join(res.reasons))


class RequirementsTests(unittest.TestCase):
    """PERFORMANCE_REQUIREMENTS §10.2 via Tools/qa/perf_thresholds.json."""
    CONFIG = json.loads((QA_DIR / "perf_thresholds.json").read_text())

    def analyze(self, text):
        return pa.analyze(pa.parse_log(text), self.CONFIG)

    def test_scenario_overrides_are_applied(self):
        th = pa.resolve_thresholds(self.CONFIG, "BM-04:chase")
        self.assertEqual(th["min_avg_fps"], 33.0)
        self.assertEqual(th["warmup_s"], 10.0)
        self.assertEqual(pa.resolve_thresholds(self.CONFIG, "soak:A+B")["min_avg_fps"], 30.0)

    def test_bm01_needs_40_fps(self):
        text = synth(90, fps=36, jitter=0.01).replace("# scenario=synthetic", "# scenario=BM-01")
        res = self.analyze(text)
        self.assertEqual(res.verdict, "FAIL")
        text = synth(90, fps=36, jitter=0.01).replace("# scenario=synthetic", "# scenario=BM-04")
        self.assertNotEqual(self.analyze(text).verdict, "FAIL")

    def test_p99_above_budget_fails_even_with_good_average(self):
        res = run(synth(90, fps=50, slow_windows=[(20 + i * 5, 20 + i * 5 + 0.5, 40.0) for i in range(12)]))
        self.assertGreater(res.metrics["frame_ms_p99"], 33.3)
        self.assertIn("p99_frame_ms", " ".join(res.reasons))

    def test_bm06_no_frame_above_50ms(self):
        text = synth(90, fps=45, spikes=[(40, 60.0)]).replace("# scenario=synthetic", "# scenario=BM-06")
        res = self.analyze(text)
        self.assertEqual(res.verdict, "FAIL")
        self.assertIn("max_frame_ms", " ".join(res.reasons))

    def test_gc_allocation_per_frame(self):
        text = synth(90, fps=45).replace(",gc_mb,", ",gc_mb,gc_alloc_b,")
        lines = text.splitlines()
        out = []
        for line in lines:
            if line[:1].isdigit():
                parts = line.split(",")
                parts.insert(7, "4096")
                line = ",".join(parts)
            out.append(line)
        res = run("\n".join(out) + "\n")
        self.assertEqual(res.metrics["avg_gc_alloc_bytes"], 4096.0)
        self.assertEqual(res.verdict, "FAIL")


class ThermalTests(unittest.TestCase):
    def test_nominal_thermal_log_keeps_pass(self):
        res = run(synth(11 * 60, fps=45), tier=10)
        pa.apply_thermal(res, pa.parse_thermal_log("unix_s,source,state\n1,powermetrics,Nominal\n11,powermetrics,Nominal\n"))
        self.assertEqual(res.verdict, "PASS")
        self.assertEqual(res.metrics["thermal_non_nominal_pct"], 0.0)

    def test_throttling_is_reported_as_warning(self):
        res = run(synth(11 * 60, fps=45), tier=10)
        log = "unix_s,source,state\n100,powermetrics,Nominal\n400,powermetrics,Moderate\n410,powermetrics,Heavy\n"
        pa.apply_thermal(res, pa.parse_thermal_log(log))
        self.assertEqual(res.verdict, "PASS_WITH_WARNINGS")
        self.assertEqual(res.metrics["thermal_first_non_nominal_after_s"], 300.0)

    def test_pmset_text_is_normalised(self):
        rows = pa.parse_thermal_log("unix_s,source,state\n1,pmset,Note: No thermal warning level has been recorded "
                                    "Note: No performance warning level has been recorded\n2,pmset,CPU_Speed_Limit = 70\n")
        self.assertEqual(rows[0][1], "pmset-nominal")
        self.assertTrue(rows[1][1].startswith("pmset-warning"))


class CliTests(unittest.TestCase):
    def test_cli_exit_codes_and_outputs(self):
        with tempfile.TemporaryDirectory() as d:
            good = Path(d, "good.csv")
            good.write_text(synth(90, fps=45))
            out_json = Path(d, "r.json")
            r = subprocess.run([sys.executable, str(QA_DIR / "perf_analyze.py"), str(good), "--json", str(out_json)],
                               capture_output=True, text=True)
            self.assertEqual(r.returncode, 0, r.stderr)
            self.assertIn(json.loads(out_json.read_text())["verdict"], ("PASS", "PASS_WITH_WARNINGS"))
            r = subprocess.run([sys.executable, str(QA_DIR / "perf_analyze.py"), str(good), "--tier", "10"],
                               capture_output=True, text=True)
            self.assertEqual(r.returncode, 3)
            bad = Path(d, "bad.csv")
            bad.write_text(synth(90, fps=20))
            r = subprocess.run([sys.executable, str(QA_DIR / "perf_analyze.py"), str(bad)], capture_output=True, text=True)
            self.assertEqual(r.returncode, 1)
            broken = Path(d, "broken.csv")
            broken.write_text("foo,bar\n1,2\n")
            r = subprocess.run([sys.executable, str(QA_DIR / "perf_analyze.py"), str(broken)], capture_output=True, text=True)
            self.assertEqual(r.returncode, 2)


if __name__ == "__main__":
    unittest.main()
