#!/usr/bin/env python3
"""Builds and runs every .NET test harness in the repository (CI job `pure-tests`).

Discovered projects: Tools/**/*Tests.csproj and Assets/**/DotNetHarness~/**/*Tests.csproj (folders ending in "~" are
ignored by Unity). Each session may own one harness for its engine-free code (AGENT_PROTOCOL §8).
Exit code is non-zero if any project fails to build, has failing tests, runs zero tests (no silent green), or if an
area has engine-free tests (Assets/_Project/<Area>/Tests/Domain) that no harness project compiles (issue #59).
Projects using NUnitLite as console runner (OutputType Exe) are executed with `dotnet run`; others with `dotnet test`.
"""
import glob
import json
import os
import re
import subprocess
import sys

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))


def discover():
    patterns = ["Tools/**/*Tests.csproj", "Assets/**/DotNetHarness~/**/*Tests.csproj"]
    found = set()
    for pattern in patterns:
        for path in glob.glob(os.path.join(ROOT, pattern), recursive=True):
            if os.sep + "bin" + os.sep not in path and os.sep + "obj" + os.sep not in path:
                found.add(os.path.relpath(path, ROOT))
    return sorted(found)


def is_console_runner(project):
    text = open(os.path.join(ROOT, project), encoding="utf-8").read()
    return bool(re.search(r"<OutputType>\s*Exe\s*</OutputType>", text, re.I)) or "NUnitLite" in text


def run(project):
    """Returns (ok, summary). Output is streamed to the log."""
    if is_console_runner(project):
        cmd = ["dotnet", "run", "--project", project, "--", "--noresult"]
        count_re = re.compile(r"Test Count:\s*(\d+),\s*Passed:\s*(\d+),\s*Failed:\s*(\d+)")
    else:
        cmd = ["dotnet", "test", project, "--nologo"]
        count_re = re.compile(r"Failed:\s*(\d+),\s*Passed:\s*(\d+),\s*Skipped:\s*\d+,\s*Total:\s*(\d+)")
    result = subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True)
    output = result.stdout + result.stderr
    print(output, flush=True)
    matches = count_re.findall(output)
    if is_console_runner(project):
        total = sum(int(m[0]) for m in matches)
        failed = sum(int(m[2]) for m in matches)
    else:
        total = sum(int(m[2]) for m in matches)
        failed = sum(int(m[0]) for m in matches)
    if result.returncode != 0 or failed > 0:
        return False, f"exit {result.returncode}, {failed} failed of {total}"
    if total == 0:
        return False, "no tests were executed (check runner/adapter)"
    return True, f"{total} tests passed"


def compiled_files(project):
    """Exact Compile items as evaluated by MSBuild (handles relative paths, properties, Directory.Build.props).
    Returns None if the SDK cannot evaluate the project (caller falls back to text matching)."""
    result = subprocess.run(["dotnet", "msbuild", project, "-getItem:Compile", "-nologo"], cwd=ROOT,
                            capture_output=True, text=True)
    if result.returncode != 0:
        return None
    try:
        items = json.loads(result.stdout)["Items"].get("Compile", [])
    except (ValueError, KeyError):
        return None
    return {os.path.normcase(os.path.abspath(i["FullPath"])) for i in items}


def uncovered_test_areas(projects):
    """Areas with Tests/Domain/*.cs files that no harness project compiles."""
    covered = set()
    fallback_texts = []
    for p in projects:
        files = compiled_files(p)
        if files is None:
            fallback_texts.append(open(os.path.join(ROOT, p), encoding="utf-8").read())
        else:
            covered |= files
    uncovered = set()
    pattern = os.path.join(ROOT, "Assets", "_Project", "*", "Tests", "Domain", "**", "*.cs")
    for path in glob.glob(pattern, recursive=True):
        area = os.path.relpath(path, os.path.join(ROOT, "Assets", "_Project")).split(os.sep)[0]
        if os.path.normcase(os.path.abspath(path)) in covered:
            continue
        if any(f"{area}/Tests" in t for t in fallback_texts):
            continue
        uncovered.add(area)
    return sorted(uncovered)


def main():
    projects = discover()
    if not projects:
        print("no harness projects found")
        return 1
    failures = []
    for area in uncovered_test_areas(projects):
        print(f"FAILED: Assets/_Project/{area}/Tests/Domain is not compiled by any harness project (add a *Tests.csproj, see AGENT_PROTOCOL §8)")
        failures.append(f"coverage:{area}")
    for project in projects:
        print(f"::group::{project}", flush=True)
        ok, summary = run(project)
        print("::endgroup::", flush=True)
        print(f"{'OK' if ok else 'FAILED'}: {project} ({summary})", flush=True)
        if not ok:
            failures.append(project)
    print(f"\n{len([p for p in projects if p not in failures])}/{len(projects)} harness project(s) passed.")
    for f in failures:
        print(f"FAILED: {f}")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
