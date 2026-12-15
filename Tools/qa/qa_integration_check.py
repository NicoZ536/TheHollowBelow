#!/usr/bin/env python3
"""THE HOLLOW BELOW - static integration checks (Owner: qa-integration, Session 6).

Runs without a Unity editor or licence. It checks the repository for problems
that typically appear when several branches are merged:

  META-MISSING     asset/folder under Assets/ without a .meta file      (error)
  META-ORPHAN      .meta file whose asset no longer exists              (error)
  GUID-DUPLICATE   two .meta files share one GUID                       (error)
  GUID-INVALID     .meta without a valid 32-hex GUID                    (error)
  REF-UNRESOLVED   YAML asset references a GUID not present in the repo (warning;
                   may be a package asset, which lives outside the repo)
  ASMDEF-PARSE     .asmdef is not valid JSON                            (error)
  ASMDEF-DUPNAME   two .asmdef files declare the same assembly name     (error)
  ASMDEF-REF       .asmdef references an unknown project assembly       (warning,
                   unknown names may be package assemblies)
  ASMDEF-CYCLE     cyclic assembly references                           (error)
  ASMDEF-LAYER     reference violates a layering rule in qa_rules.json  (error)
  CS-NO-ASMDEF     .cs under Assets/_Project outside any asmdef         (warning)
  CS-DUPTYPE       same namespace+type declared in two files            (error)
  SYSTEM-DUPLICATE core service re-implemented outside its owner folder (warning)
  CONFLICT-MARKER  leftover merge conflict markers                      (error)
  LFS-MISSING      binary/large file not routed through Git LFS         (error)
  SCENE-MISSING    EditorBuildSettings lists a scene that does not exist (error)
  PROJECT-VERSION  ProjectSettings/ProjectVersion.txt missing/unreadable (error)

Exit code: 0 = no errors, 1 = errors found, 2 = tool failure.
Usage:  python3 Tools/qa/qa_integration_check.py [--root .] [--json out.json]
        [--markdown out.md] [--strict]   (--strict turns warnings into errors)
"""
from __future__ import annotations

import argparse
import json
import os
import re
import subprocess
import sys
from dataclasses import dataclass, asdict, field
from pathlib import Path
from typing import Dict, Iterable, List, Optional, Set, Tuple

GUID_RE = re.compile(r"^guid:\s*([0-9a-fA-F]{32})\s*$", re.MULTILINE)
REF_GUID_RE = re.compile(r"guid:\s*([0-9a-fA-F]{32})")
CONFLICT_RE = re.compile(r"^(<<<<<<< |>>>>>>> |=======$)", re.MULTILINE)
NAMESPACE_RE = re.compile(r"\bnamespace\s+([A-Za-z_][\w.]*)")
TYPE_RE = re.compile(
    r"(?<![\w.])(?:(?:public|internal|private|protected|static|sealed|abstract|partial|readonly|unsafe|new|ref|file)\s+)*"
    r"\b(class|struct|interface|enum|record)\s+(?:(?:class|struct)\s+)?([A-Za-z_]\w*)"
)
CS_KEYWORDS = {"class", "struct", "interface", "enum", "record", "where", "new"}
PARTIAL_RE = re.compile(r"\bpartial\b")

# Unity built-in GUIDs (default resources / extra resources / builtin shaders).
BUILTIN_GUIDS = {
    "0000000000000000e000000000000000",
    "0000000000000000f000000000000000",
    "0000000000000000d000000000000000",
    "0000000000000000c000000000000000",
    "0000000000000000a000000000000000",
    "00000000000000000000000000000000",
}

YAML_ASSET_EXT = {
    ".unity", ".prefab", ".asset", ".mat", ".controller", ".overridecontroller",
    ".anim", ".mixer", ".playable", ".physicmaterial", ".lighting", ".signal",
    ".terrainlayer", ".spriteatlasv2", ".mask",
}
TEXT_EXT_FOR_CONFLICTS = {
    ".cs", ".md", ".json", ".yml", ".yaml", ".asmdef", ".asmref", ".py", ".shader",
    ".hlsl", ".cginc", ".uss", ".uxml", ".txt", ".csv", ".inputactions", ".meta",
} | YAML_ASSET_EXT
BINARY_EXT = {
    ".fbx", ".obj", ".blend", ".glb", ".gltf", ".abc", ".png", ".jpg", ".jpeg", ".tga",
    ".tif", ".tiff", ".psd", ".exr", ".hdr", ".wav", ".ogg", ".mp3", ".aif", ".aiff",
    ".flac", ".mp4", ".mov", ".webm", ".ttf", ".otf", ".bank", ".dll", ".so", ".dylib",
    ".bytes", ".cubemap", ".zip", ".7z", ".unitypackage",
}
SKIP_DIRS = {".git", "Library", "Temp", "Obj", "obj", "bin", "Build", "Builds", "Logs",
             "UserSettings", "node_modules", "__pycache__", "TestResults", ".vs", ".idea"}

DEFAULT_RULES = {
    "large_file_mb": 5,
    # Assembly layering. Keys/values are regexes matched against assembly names.
    "forbidden_references": [],
    # Core services that must exist only once; regex on type name -> allowed path prefixes.
    "single_owner_types": {},
    # Paths (prefix) whose .cs files are exempt from CS-NO-ASMDEF.
    "cs_without_asmdef_allowed": ["Assets/Editor/", "Assets/ThirdParty/", "Assets/Plugins/"],
}


@dataclass
class Finding:
    code: str
    severity: str  # "error" | "warning"
    path: str
    message: str


@dataclass
class Report:
    root: str
    findings: List[Finding] = field(default_factory=list)
    stats: Dict[str, int] = field(default_factory=dict)

    def add(self, code: str, severity: str, path: str, message: str) -> None:
        self.findings.append(Finding(code, severity, path, message))

    @property
    def errors(self) -> List[Finding]:
        return [f for f in self.findings if f.severity == "error"]

    @property
    def warnings(self) -> List[Finding]:
        return [f for f in self.findings if f.severity == "warning"]


def rel(root: Path, p: Path) -> str:
    return p.relative_to(root).as_posix()


def walk_files(base: Path) -> Iterable[Path]:
    for dirpath, dirnames, filenames in os.walk(base):
        # Unity ignores hidden folders and folders ending in "~" (e.g. DotNetHarness~): skip them as well.
        dirnames[:] = sorted(d for d in dirnames if d not in SKIP_DIRS and not is_unity_hidden(d))
        for name in sorted(filenames):
            yield Path(dirpath) / name


def is_unity_hidden(name: str) -> bool:
    """Unity ignores these and creates no .meta for them."""
    return (name.startswith(".") or name.endswith("~") or name.lower() == "cvs"
            or name.endswith(".tmp"))


def load_rules(root: Path, explicit: Optional[Path]) -> dict:
    rules = dict(DEFAULT_RULES)
    path = explicit or (root / "Tools" / "qa" / "qa_rules.json")
    if path.is_file():
        with path.open(encoding="utf-8") as fh:
            rules.update(json.load(fh))
    return rules


# --------------------------------------------------------------------------- meta
def check_meta(root: Path, report: Report) -> Dict[str, str]:
    """Returns guid -> asset path for all .meta files under Assets/."""
    assets = root / "Assets"
    guid_to_path: Dict[str, str] = {}
    if not assets.is_dir():
        report.stats["meta_files"] = 0
        return guid_to_path

    meta_count = 0
    for dirpath, dirnames, filenames in os.walk(assets):
        dirnames[:] = sorted(d for d in dirnames if not is_unity_hidden(d) and d not in SKIP_DIRS)
        current = Path(dirpath)
        names = set(filenames)
        # Folders need .meta too (except Assets/ itself).
        for d in dirnames:
            if f"{d}.meta" not in names:
                report.add("META-MISSING", "error", rel(root, current / d), "folder has no .meta file")
        for name in sorted(filenames):
            if is_unity_hidden(name):
                continue
            p = current / name
            if name.endswith(".meta"):
                meta_count += 1
                target = current / name[:-5]
                if not target.exists():
                    report.add("META-ORPHAN", "error", rel(root, p), "asset for this .meta does not exist")
                text = p.read_text(encoding="utf-8", errors="replace")
                m = GUID_RE.search(text)
                if not m:
                    report.add("GUID-INVALID", "error", rel(root, p), "no valid 32-hex guid line")
                    continue
                guid = m.group(1).lower()
                if guid in guid_to_path:
                    report.add("GUID-DUPLICATE", "error", rel(root, p),
                               f"guid {guid} also used by {guid_to_path[guid]}.meta")
                else:
                    guid_to_path[guid] = rel(root, target)
            elif f"{name}.meta" not in names:
                report.add("META-MISSING", "error", rel(root, p), "file has no .meta file")
    report.stats["meta_files"] = meta_count
    return guid_to_path


def check_yaml_refs(root: Path, report: Report, guids: Dict[str, str]) -> None:
    assets = root / "Assets"
    if not assets.is_dir():
        return
    checked = 0
    for p in walk_files(assets):
        if p.suffix.lower() not in YAML_ASSET_EXT:
            continue
        try:
            with p.open("rb") as fh:
                head = fh.read(16)
        except OSError:
            continue
        if not head.startswith(b"%YAML"):
            continue  # binary-serialized or LFS pointer
        checked += 1
        text = p.read_text(encoding="utf-8", errors="replace")
        missing = sorted({g.lower() for g in REF_GUID_RE.findall(text)} - set(guids) - BUILTIN_GUIDS)
        for g in missing:
            report.add("REF-UNRESOLVED", "warning", rel(root, p),
                       f"references guid {g} not found in Assets/ (missing asset or package asset)")
    report.stats["yaml_assets_checked"] = checked


# ------------------------------------------------------------------------- asmdef
@dataclass
class Asmdef:
    name: str
    path: str
    directory: str
    guid: Optional[str]
    references: List[str]


def load_asmdefs(root: Path, report: Report) -> List[Asmdef]:
    result: List[Asmdef] = []
    for p in walk_files(root / "Assets") if (root / "Assets").is_dir() else []:
        if p.suffix != ".asmdef":
            continue
        try:
            data = json.loads(p.read_text(encoding="utf-8-sig"))
        except (json.JSONDecodeError, UnicodeDecodeError) as exc:
            report.add("ASMDEF-PARSE", "error", rel(root, p), f"invalid JSON: {exc}")
            continue
        guid = None
        meta = p.with_name(p.name + ".meta")
        if meta.is_file():
            m = GUID_RE.search(meta.read_text(encoding="utf-8", errors="replace"))
            guid = m.group(1).lower() if m else None
        name = data.get("name")
        if not isinstance(name, str) or not name:
            report.add("ASMDEF-PARSE", "error", rel(root, p), "missing 'name'")
            continue
        result.append(Asmdef(name, rel(root, p), rel(root, p.parent), guid,
                             [r for r in data.get("references", []) if isinstance(r, str)]))
    return result


def check_asmdefs(root: Path, report: Report, rules: dict) -> List[Asmdef]:
    asmdefs = load_asmdefs(root, report)
    report.stats["asmdefs"] = len(asmdefs)
    by_name: Dict[str, Asmdef] = {}
    by_guid: Dict[str, Asmdef] = {}
    for a in asmdefs:
        if a.name in by_name:
            report.add("ASMDEF-DUPNAME", "error", a.path, f"assembly name '{a.name}' also in {by_name[a.name].path}")
        by_name[a.name] = a
        if a.guid:
            by_guid[a.guid] = a

    graph: Dict[str, List[str]] = {}
    for a in asmdefs:
        resolved: List[str] = []
        for ref in a.references:
            target: Optional[Asmdef] = None
            if ref.startswith("GUID:"):
                target = by_guid.get(ref[5:].lower())
            else:
                target = by_name.get(ref)
            if target is None:
                if not (ref.startswith("Unity") or ref.startswith("UnityEngine") or ref.startswith("UnityEditor")):
                    report.add("ASMDEF-REF", "warning", a.path,
                               f"reference '{ref}' is not a project assembly (package assembly or typo?)")
                continue
            resolved.append(target.name)
            for rule in rules.get("forbidden_references", []):
                if re.fullmatch(rule["from"], a.name) and re.fullmatch(rule["to"], target.name):
                    report.add("ASMDEF-LAYER", "error", a.path,
                               f"{a.name} -> {target.name} violates rule: {rule.get('reason', 'layering')}")
        graph[a.name] = resolved

    for cycle in find_cycles(graph):
        report.add("ASMDEF-CYCLE", "error", by_name[cycle[0]].path, "cycle: " + " -> ".join(cycle + [cycle[0]]))
    return asmdefs


def find_cycles(graph: Dict[str, List[str]]) -> List[List[str]]:
    """Tarjan SCC; every SCC with >1 node (or a self loop) is reported once."""
    index: Dict[str, int] = {}
    low: Dict[str, int] = {}
    stack: List[str] = []
    on_stack: Set[str] = set()
    cycles: List[List[str]] = []
    counter = [0]

    def strong(v: str) -> None:
        index[v] = low[v] = counter[0]
        counter[0] += 1
        stack.append(v)
        on_stack.add(v)
        for w in graph.get(v, []):
            if w not in index:
                strong(w)
                low[v] = min(low[v], low[w])
            elif w in on_stack:
                low[v] = min(low[v], index[w])
        if low[v] == index[v]:
            comp: List[str] = []
            while True:
                w = stack.pop()
                on_stack.discard(w)
                comp.append(w)
                if w == v:
                    break
            if len(comp) > 1 or v in graph.get(v, []):
                cycles.append(sorted(comp))

    sys.setrecursionlimit(max(1000, len(graph) * 4 + 100))
    for node in sorted(graph):
        if node not in index:
            strong(node)
    return cycles


# ----------------------------------------------------------------------------- C#
def strip_comments_and_strings(src: str) -> str:
    src = re.sub(r"/\*.*?\*/", " ", src, flags=re.DOTALL)
    src = re.sub(r"//[^\n]*", " ", src)
    src = re.sub(r'@"(?:[^"]|"")*"', '""', src)
    src = re.sub(r'"(?:\\.|[^"\\\n])*"', '""', src)
    return src


def brace_depths(src: str):
    """Returns f(pos) -> number of open braces before pos (comments/strings already stripped)."""
    prefix = [0] * (len(src) + 1)
    depth = 0
    for i, ch in enumerate(src):
        prefix[i] = depth
        if ch == "{":
            depth += 1
        elif ch == "}":
            depth -= 1
    prefix[len(src)] = depth
    return lambda pos: prefix[pos]


def check_csharp(root: Path, report: Report, rules: dict, asmdefs: List[Asmdef]) -> None:
    project = root / "Assets" / "_Project"
    asm_dirs = sorted((a.directory + "/" for a in asmdefs), key=len, reverse=True)
    asmref_dirs: List[str] = []
    if (root / "Assets").is_dir():
        asmref_dirs = [rel(root, p.parent) + "/" for p in walk_files(root / "Assets") if p.suffix == ".asmref"]
    allowed = tuple(rules.get("cs_without_asmdef_allowed", []))
    single_owner: Dict[str, List[str]] = rules.get("single_owner_types", {})

    declared: Dict[Tuple[str, str], List[Tuple[str, bool]]] = {}
    cs_files = [p for p in walk_files(root / "Assets")] if (root / "Assets").is_dir() else []
    count = 0
    for p in cs_files:
        if p.suffix != ".cs":
            continue
        count += 1
        r = rel(root, p)
        if p.is_relative_to(project):
            owner = next((d for d in asm_dirs + asmref_dirs if r.startswith(d)), None)
            if owner is None and not r.startswith(allowed):
                report.add("CS-NO-ASMDEF", "warning", r, "compiles into Assembly-CSharp (no asmdef above it)")
        src = strip_comments_and_strings(p.read_text(encoding="utf-8-sig", errors="replace"))
        depth_at = brace_depths(src)
        namespaces = []  # (position, name, depth of its members)
        for m in NAMESPACE_RE.finditer(src):
            rest = src[m.end():m.end() + 40].lstrip()
            member_depth = depth_at(m.start()) + (1 if rest.startswith("{") else 0)
            namespaces.append((m.start(), m.group(1), member_depth))
        for m in TYPE_RE.finditer(src):
            name = m.group(2)
            if name in CS_KEYWORDS:
                continue
            enclosing = next((x for x in reversed(namespaces) if x[0] < m.start()), (0, "<global>", 0))
            ns = enclosing[1]
            if depth_at(m.start()) != enclosing[2]:
                continue  # nested type: its full name includes the outer type
            declared.setdefault((ns, name), []).append((r, bool(PARTIAL_RE.search(m.group(0)))))
            for pattern, owners in single_owner.items():
                if re.fullmatch(pattern, name) and not any(r.startswith(o) for o in owners):
                    report.add("SYSTEM-DUPLICATE", "warning", r,
                               f"type '{name}' matches core service pattern '{pattern}' "
                               f"but lives outside {owners}; reuse the existing service instead of a parallel one")
    for (ns, name), places in sorted(declared.items()):
        files = sorted({f for f, _ in places})
        if len(files) > 1 and not all(partial for _, partial in places):
            report.add("CS-DUPTYPE", "error", files[0], f"{ns}.{name} also declared in {', '.join(files[1:])}")
    report.stats["cs_files"] = count


# ---------------------------------------------------------------------- conflicts
def check_conflict_markers(root: Path, report: Report) -> None:
    for p in walk_files(root):
        if p.suffix.lower() not in TEXT_EXT_FOR_CONFLICTS:
            continue
        try:
            text = p.read_text(encoding="utf-8", errors="replace")
        except OSError:
            continue
        if "<<<<<<< " in text and CONFLICT_RE.search(text):
            report.add("CONFLICT-MARKER", "error", rel(root, p), "contains merge conflict markers")


# ---------------------------------------------------------------------------- LFS
def git_tracked(root: Path) -> Optional[List[str]]:
    try:
        out = subprocess.run(["git", "-C", str(root), "ls-files", "-z"], capture_output=True, check=True)
    except (OSError, subprocess.CalledProcessError):
        return None
    return [x for x in out.stdout.decode("utf-8", "replace").split("\0") if x]


def lfs_filter_map(root: Path, paths: List[str]) -> Dict[str, str]:
    result: Dict[str, str] = {}
    chunk = 500
    for i in range(0, len(paths), chunk):
        part = paths[i:i + chunk]
        try:
            out = subprocess.run(["git", "-C", str(root), "check-attr", "-z", "filter", "--"] + part,
                                 capture_output=True, check=True)
        except (OSError, subprocess.CalledProcessError):
            return result
        fields = out.stdout.decode("utf-8", "replace").split("\0")
        for j in range(0, len(fields) - 2, 3):
            result[fields[j]] = fields[j + 2]
    return result


def check_lfs(root: Path, report: Report, rules: dict) -> None:
    tracked = git_tracked(root)
    if tracked is None:
        report.add("LFS-MISSING", "warning", ".", "not a git checkout; LFS check skipped")
        return
    limit = int(rules.get("large_file_mb", 5)) * 1024 * 1024
    candidates = []
    for r in tracked:
        p = root / r
        if not p.is_file():
            continue
        if p.suffix.lower() in BINARY_EXT or p.stat().st_size > limit:
            candidates.append(r)
    filters = lfs_filter_map(root, candidates)
    for r in candidates:
        p = root / r
        if filters.get(r) == "lfs":
            # The attribute routes the blob through LFS on commit; the working tree may hold
            # either the smudged file or a pointer, both are fine.
            continue
        size_mb = p.stat().st_size / 1024 / 1024
        report.add("LFS-MISSING", "error", r,
                   f"binary/large file ({size_mb:.1f} MB) is not routed through Git LFS (.gitattributes)")
    report.stats["lfs_candidates"] = len(candidates)


# ------------------------------------------------------------------------- scenes
def check_project_settings(root: Path, report: Report, guids: Dict[str, str]) -> None:
    pv = root / "ProjectSettings" / "ProjectVersion.txt"
    if (root / "Assets").is_dir() or (root / "ProjectSettings").is_dir():
        if not pv.is_file():
            report.add("PROJECT-VERSION", "error", "ProjectSettings/ProjectVersion.txt", "missing")
        else:
            m = re.search(r"m_EditorVersion:\s*(\S+)", pv.read_text(encoding="utf-8", errors="replace"))
            if not m:
                report.add("PROJECT-VERSION", "error", rel(root, pv), "no m_EditorVersion entry")
            else:
                report.stats["unity_version"] = m.group(1)  # type: ignore[assignment]
    ebs = root / "ProjectSettings" / "EditorBuildSettings.asset"
    if not ebs.is_file():
        return
    text = ebs.read_text(encoding="utf-8", errors="replace")
    scenes = re.findall(r"-\s*enabled:\s*(\d)\s*\n\s*path:\s*(.+?)\s*\n\s*guid:\s*([0-9a-fA-F]{32})", text)
    report.stats["build_scenes"] = len(scenes)
    for enabled, path, guid in scenes:
        if not (root / path).is_file():
            report.add("SCENE-MISSING", "error", path, "listed in EditorBuildSettings but file does not exist")
        elif guids and guid.lower() in guids and guids[guid.lower()] != path:
            report.add("SCENE-MISSING", "error", path,
                       f"guid {guid} in EditorBuildSettings belongs to {guids[guid.lower()]}")


# ------------------------------------------------------------------------- output
def run(root: Path, rules_path: Optional[Path] = None) -> Report:
    report = Report(root=str(root))
    rules = load_rules(root, rules_path)
    guids = check_meta(root, report)
    check_yaml_refs(root, report, guids)
    asmdefs = check_asmdefs(root, report, rules)
    check_csharp(root, report, rules, asmdefs)
    check_conflict_markers(root, report)
    check_lfs(root, report, rules)
    check_project_settings(root, report, guids)
    return report


def to_markdown(report: Report) -> str:
    lines = ["# QA integration check", ""]
    lines.append(f"Errors: **{len(report.errors)}**, warnings: **{len(report.warnings)}**")
    lines.append("")
    if report.stats:
        lines.append("| Statistic | Value |")
        lines.append("|---|---|")
        for k, v in sorted(report.stats.items()):
            lines.append(f"| {k} | {v} |")
        lines.append("")
    if report.findings:
        lines.append("| Severity | Code | Path | Message |")
        lines.append("|---|---|---|---|")
        for f in sorted(report.findings, key=lambda f: (f.severity != "error", f.code, f.path)):
            msg = f.message.replace("|", "\\|")
            lines.append(f"| {f.severity} | {f.code} | `{f.path}` | {msg} |")
    else:
        lines.append("No findings.")
    return "\n".join(lines) + "\n"


def main(argv: Optional[List[str]] = None) -> int:
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--root", default=".", type=Path)
    ap.add_argument("--rules", type=Path, default=None)
    ap.add_argument("--json", type=Path, default=None)
    ap.add_argument("--markdown", type=Path, default=None)
    ap.add_argument("--strict", action="store_true", help="treat warnings as errors")
    args = ap.parse_args(argv)
    root = args.root.resolve()
    try:
        report = run(root, args.rules)
    except Exception as exc:  # noqa: BLE001 - report tool failure distinctly from findings
        print(f"qa_integration_check: tool failure: {exc!r}", file=sys.stderr)
        return 2
    if args.strict:
        for f in report.findings:
            f.severity = "error"
    if args.json:
        args.json.write_text(json.dumps({"root": report.root, "stats": report.stats,
                                         "findings": [asdict(f) for f in report.findings]}, indent=2),
                             encoding="utf-8")
    md = to_markdown(report)
    if args.markdown:
        args.markdown.write_text(md, encoding="utf-8")
    for f in sorted(report.findings, key=lambda f: (f.severity != "error", f.code, f.path)):
        print(f"{f.severity.upper():7} {f.code:17} {f.path}: {f.message}")
    print(f"\n{len(report.errors)} error(s), {len(report.warnings)} warning(s); stats={report.stats}")
    return 1 if report.errors else 0


if __name__ == "__main__":
    sys.exit(main())
