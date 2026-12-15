#!/usr/bin/env python3
"""Repository rule checks (run locally and in CI).

  python3 Tools/ci/check_repo.py asmdefs                     # assembly dependency rules
  python3 Tools/ci/check_repo.py ownership <branch> <base>   # changed files vs. owner of <branch>
  python3 Tools/ci/check_repo.py all [<branch> <base>]

Rules: docs/AGENT_PROTOCOL.md §4 (ownership) and docs/ARCHITECTURE.md §3 (assemblies).
"""
import fnmatch
import json
import os
import re
import subprocess
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
PROJECT = os.path.join(ROOT, "Assets", "_Project")
CONFIG = json.load(open(os.path.join(ROOT, "Tools", "ci", "ownership.json"), encoding="utf-8"))
NAME_RE = re.compile(r"^HollowBelow(\.[A-Z][A-Za-z0-9]*)+$")
ENGINE_NAMESPACE_RE = re.compile(r"^\s*using\s+(UnityEngine|UnityEditor)\b", re.M)


def area_owner_map():
    owners = {}
    for session, cfg in CONFIG["sessions"].items():
        for area in cfg.get("areas", []):
            owners[area] = session
    for area in CONFIG["asmdef_rules"]["lead_areas"]:
        owners[area] = "lead-architecture"
    return owners


def load_asmdefs():
    result = {}
    for directory, _, files in os.walk(os.path.join(ROOT, "Assets")):
        for f in files:
            if f.endswith(".asmdef"):
                path = os.path.join(directory, f)
                try:
                    data = json.load(open(path, encoding="utf-8"))
                except json.JSONDecodeError as error:
                    result[path] = {"_error": str(error)}
                    continue
                result[path] = data
    return result


def area_of(path):
    rel = os.path.relpath(path, PROJECT)
    return None if rel.startswith("..") else rel.split(os.sep)[0]


def check_asmdefs():
    errors = []
    owners = area_owner_map()
    asmdefs = load_asmdefs()
    name_to_area = {}
    names = {}
    for path, data in asmdefs.items():
        rel = os.path.relpath(path, ROOT)
        if "_error" in data:
            errors.append(f"{rel}: invalid JSON ({data['_error']})")
            continue
        name = data.get("name", "")
        if os.path.splitext(os.path.basename(path))[0] != name:
            errors.append(f"{rel}: file name must equal assembly name '{name}'")
        if not NAME_RE.match(name) and area_of(path) is not None:
            errors.append(f"{rel}: assembly name '{name}' must follow HollowBelow.<Area>[.<Part>]")
        if name in names:
            errors.append(f"{rel}: duplicate assembly name '{name}' (also {names[name]})")
        names[name] = rel
        name_to_area[name] = area_of(path)

    engine_free = {d.get("name"): bool(d.get("noEngineReferences")) for d in asmdefs.values() if "_error" not in d}
    shared = set(CONFIG["asmdef_rules"]["shared"])
    unrestricted = set(CONFIG["asmdef_rules"]["unrestricted_areas"])
    for path, data in asmdefs.items():
        if "_error" in data:
            continue
        rel = os.path.relpath(path, ROOT)
        area = area_of(path)
        if area is None:
            continue
        owner = owners.get(area)
        if owner is None:
            errors.append(f"{rel}: area '{area}' has no owner in Tools/ci/ownership.json")
            continue
        for ref in data.get("references", []):
            if ref.startswith("GUID:"):
                errors.append(f"{rel}: reference assemblies by name, not GUID ({ref})")
                continue
            if not ref.startswith("HollowBelow."):
                continue  # Unity / package assemblies
            if ref not in name_to_area:
                errors.append(f"{rel}: references unknown assembly '{ref}'")
                continue
            ref_area = name_to_area[ref]
            allowed = (
                ref in shared
                or ref_area == area
                or owners.get(ref_area) == owner
                or area in unrestricted
            )
            if area in CONFIG["asmdef_rules"]["lead_areas"] and ref not in shared and ref_area != area:
                allowed = False  # Core/Contracts must not depend on systems
            if not allowed:
                errors.append(f"{rel}: '{data['name']}' may not reference '{ref}' (other session's assembly; use Contracts)")
            if data.get("noEngineReferences") and not engine_free.get(ref, False):
                errors.append(f"{rel}: engine-free assembly '{data['name']}' may only reference engine-free assemblies (not '{ref}'); define a port interface in Domain and adapt it in Runtime")
        if data.get("noEngineReferences"):
            folder = os.path.dirname(path)
            for directory, _, files in os.walk(folder):
                for f in files:
                    if f.endswith(".cs") and ENGINE_NAMESPACE_RE.search(open(os.path.join(directory, f), encoding="utf-8").read()):
                        errors.append(f"{os.path.relpath(os.path.join(directory, f), ROOT)}: engine-free assembly uses UnityEngine/UnityEditor")
    for e in errors:
        print("ERROR", e)
    print(f"asmdef check: {len(asmdefs)} assemblies, {len(errors)} error(s).")
    return 1 if errors else 0


def changed_files(base):
    out = subprocess.run(["git", "diff", "--name-only", f"{base}...HEAD"], cwd=ROOT, capture_output=True, text=True, check=True)
    return [line for line in out.stdout.splitlines() if line.strip()]


def matches(path, pattern):
    if pattern == "**":
        return True
    if pattern.endswith("/**"):
        return path.startswith(pattern[:-3] + "/")
    return fnmatch.fnmatchcase(path, pattern)


def check_ownership(branch, base):
    session = None
    for name, cfg in CONFIG["sessions"].items():
        if cfg["branch"] == branch:
            session = name
    if session is None:
        print(f"ownership check: branch '{branch}' is not an agent branch; skipped.")
        return 0
    patterns = CONFIG["sessions"][session]["paths"]
    violations = []
    for path in changed_files(base):
        candidate = path[:-5] if path.endswith(".meta") else path
        if not any(matches(candidate, p) for p in patterns):
            violations.append(path)
    for v in violations:
        print(f"ERROR {session} may not modify '{v}' (see docs/AGENT_PROTOCOL.md §4; open an issue for the owner instead)")
    print(f"ownership check ({session}): {len(violations)} violation(s).")
    return 1 if violations else 0


def main(argv):
    if len(argv) < 2:
        print(__doc__)
        return 2
    command = argv[1]
    if command == "asmdefs":
        return check_asmdefs()
    if command == "ownership" and len(argv) == 4:
        return check_ownership(argv[2], argv[3])
    if command == "all":
        code = check_asmdefs()
        if len(argv) == 4:
            code |= check_ownership(argv[2], argv[3])
        return code
    print(__doc__)
    return 2


if __name__ == "__main__":
    sys.exit(main(sys.argv))
