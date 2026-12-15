#!/usr/bin/env bash
# Compiles Rendering Runtime/Calibration + Performance Runtime (+ real Core/Contracts) against UnityEngine 2021.3
# reference assemblies and URP 17.3 signature stubs.
# The 2021.3 references lack a few Unity 6 APIs; those errors are expected and listed below.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
if [ ! -d "$HERE/refs/lib" ]; then
  curl -sSL -o "$HERE/ue.nupkg" https://api.nuget.org/v3-flatcontainer/unityengine.modules/2021.3.33/unityengine.modules.2021.3.33.nupkg
  mkdir -p "$HERE/refs" && unzip -q -o "$HERE/ue.nupkg" -d "$HERE/refs" && rm "$HERE/ue.nupkg"
fi
# Unity 6 APIs that do not exist in the 2021.3 reference assemblies (expected, not defects):
EXPECTED='cpuMainThreadFrameTime|cpuMainThreadPresentWaitTime|cpuRenderThreadFrameTime|refreshRateRatio|globalTextureMipmapLimit|realtimeSinceStartupAsDouble'
OUT="$(cd "$HERE" && dotnet build -nologo 2>&1 || true)"
ERRORS="$(echo "$OUT" | grep -E ' error ' | sort -u || true)"
UNEXPECTED="$(echo "$ERRORS" | grep -vE "$EXPECTED" | grep -E ' error ' || true)"
echo "$ERRORS" | grep -E "$EXPECTED" | sed 's|^.*/Assets/|Assets/|; s| \[.*||' | sed 's|^|expected (Unity 6 API): |' || true
if [ -n "$UNEXPECTED" ]; then echo "$UNEXPECTED"; echo "COMPILE CHECK FAILED"; exit 1; fi
echo "COMPILE CHECK OK (only expected Unity-6-API gaps)"
