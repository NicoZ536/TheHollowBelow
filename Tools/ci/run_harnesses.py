#!/usr/bin/env python3
"""Builds and runs every .NET test harness in the repository (CI job `pure-tests`).

Discovered projects: Tools/**/*Tests.csproj and Assets/**/DotNetHarness~/**/*Tests.csproj (folders ending in "~" are
ignored by Unity). Each session may own one harness for its engine-free code (AGENT_PROTOCOL §8).
Exit code is non-zero if any project fails to build or has failing tests.
"""
import glob
import os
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


def main():
    projects = discover()
    if not projects:
        print("no harness projects found")
        return 1
    failures = []
    for project in projects:
        print(f"::group::dotnet test {project}", flush=True)
        result = subprocess.run(["dotnet", "test", project, "--nologo"], cwd=ROOT)
        print("::endgroup::", flush=True)
        status = "OK" if result.returncode == 0 else "FAILED"
        print(f"{status}: {project}", flush=True)
        if result.returncode != 0:
            failures.append(project)
    print(f"\n{len(projects) - len(failures)}/{len(projects)} harness project(s) passed.")
    for f in failures:
        print(f"FAILED: {f}")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
