#!/usr/bin/env bash
# Offline compile check of the Unity-facing QA code against UnityEngine 2021.3 reference assemblies.
# Errors caused by Unity 6 APIs missing in 2021.3 are expected and listed; any other error fails.
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
if [ ! -d "$HERE/refs/lib" ]; then
  curl -sSL -o "$HERE/ue.nupkg" https://api.nuget.org/v3-flatcontainer/unityengine.modules/2021.3.33/unityengine.modules.2021.3.33.nupkg
  mkdir -p "$HERE/refs" && unzip -q -o "$HERE/ue.nupkg" -d "$HERE/refs" && rm "$HERE/ue.nupkg"
  # nupkg entries carry no unix permissions; unzip on the GitHub runner extracts them as mode 000 (unreadable).
  chmod -R u+rwX,go+rX "$HERE/refs"
fi
REFDIR="$HERE/refs/lib/netstandard2.0"
COUNT=$(find "$REFDIR" -maxdepth 1 -name 'UnityEngine*.dll' 2>/dev/null | wc -l)
echo "UnityEngine reference assemblies: $COUNT in $REFDIR"
if [ "$COUNT" -lt 10 ]; then echo "QA UNITY COMPILE CHECK: UnityEngine references missing - download/unzip failed"; exit 1; fi
{
  echo '<Project><ItemGroup>'
  for dll in "$REFDIR"/UnityEngine*.dll; do
    name=$(basename "$dll" .dll)
    echo "  <Reference Include=\"$name\"><HintPath>$dll</HintPath><Private>false</Private></Reference>"
  done
  echo '</ItemGroup></Project>'
} > "$HERE/refs/UnityRefs.props"
# Unity 6 APIs absent from the 2021.3 references (not defects):
EXPECTED='refreshRateRatio'
OUT="$(cd "$HERE" && dotnet build -nologo 2>&1 || true)"
ERRORS="$(echo "$OUT" | grep -E ' error ' | sed 's|^.*/Assets/|Assets/|; s| \[.*||' | sort -u || true)"
echo "$ERRORS" | grep -E "$EXPECTED" | sed 's|^|expected (Unity 6 API): |' || true
UNEXPECTED="$(echo "$ERRORS" | grep -vE "$EXPECTED" | grep -E ' error ' || true)"
if [ -n "$UNEXPECTED" ]; then
  echo "$UNEXPECTED" | head -20
  echo "--- MSBuild reference diagnostics:"
  echo "$OUT" | grep -E "warning MSB|MSB3245|MSB3243|Could not resolve" | sort -u | head -20 || true
  (cd "$HERE" && echo "sdk: $(dotnet --version)")
  head -c 400 "$HERE/refs/UnityRefs.props"; echo
  ls -la "$REFDIR/UnityEngine.CoreModule.dll" || true
  head -c 4 "$REFDIR/UnityEngine.CoreModule.dll" | od -c | head -1 || true
  (cd "$HERE" && dotnet build -nologo -v:n 2>&1 | grep -iE "CoreModule|ResolveAssemblyReference|primary reference" | head -15) || true
  echo "QA UNITY COMPILE CHECK FAILED"; exit 1
fi
if ! echo "$OUT" | grep -qE ' error |Build succeeded'; then echo "$OUT" | tail -20; echo "QA UNITY COMPILE CHECK: build did not run"; exit 1; fi
echo "QA UNITY COMPILE CHECK OK (UnityEngine 2021.3 refs; only expected Unity-6-API gaps; UnityEditor code not covered)"
