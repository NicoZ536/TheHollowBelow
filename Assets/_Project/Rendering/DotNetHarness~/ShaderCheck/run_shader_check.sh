#!/usr/bin/env bash
# Offline HLSL validation of the Hollow Below shaders against the real URP 17.3 shader library,
# using glslang's HLSL front end (no Unity installation required).
#
# What it proves: every listed pass/variant parses, resolves every URP include, function and
# variable, and type-checks. What it does NOT prove: Metal/D3D code generation, Unity's own
# compiler warnings, or visual correctness – that needs the Unity editor.
#
# Toolchain shims (applied to a scratch COPY of the library, never to project files):
#   * glslang treats min16float/half as float, so duplicate half overloads are commented out (fixlib.py),
#   * one trailing semicolon in DebugMipmapStreamingMacros.hlsl is removed (FXC/DXC accept ';;').
set -euo pipefail
HERE="$(cd "$(dirname "$0")" && pwd)"
REPO="$(git -C "$HERE" rev-parse --show-toplevel)"
CACHE="${HB_SHADERCHECK_CACHE:-$HOME/.cache/hb-shadercheck}"
BRANCH="${URP_BRANCH:-6000.3/staging}"
command -v glslangValidator >/dev/null || { echo "Install glslang-tools (apt-get install glslang-tools)"; exit 2; }

if [ ! -d "$CACHE/graphics/.git" ]; then
  mkdir -p "$CACHE"
  GIT_LFS_SKIP_SMUDGE=1 git clone --depth 1 --branch "$BRANCH" --filter=blob:none --sparse https://github.com/Unity-Technologies/graphics "$CACHE/graphics"
  git -C "$CACHE/graphics" sparse-checkout set \
    Packages/com.unity.render-pipelines.core/ShaderLibrary Packages/com.unity.render-pipelines.core/Runtime/Utilities \
    Packages/com.unity.render-pipelines.universal/ShaderLibrary Packages/com.unity.render-pipelines.universal/Shaders \
    Packages/com.unity.render-pipelines.universal-config/Runtime
fi

INC="$HERE/inc/Packages"
# The scratch copy contains package asmdefs; remove it on exit so repo checks never see it.
trap 'rm -rf "$HERE/inc"' EXIT
rm -rf "$HERE/inc" && mkdir -p "$INC/com.unity.render-pipelines.core/Runtime" "$INC/com.unity.render-pipelines.universal"
G="$CACHE/graphics/Packages"
cp -r "$G/com.unity.render-pipelines.core/ShaderLibrary" "$INC/com.unity.render-pipelines.core/"
cp -r "$G/com.unity.render-pipelines.core/Runtime/Utilities" "$INC/com.unity.render-pipelines.core/Runtime/"
cp -r "$G/com.unity.render-pipelines.universal/ShaderLibrary" "$G/com.unity.render-pipelines.universal/Shaders" "$INC/com.unity.render-pipelines.universal/"
ln -sfn "$G/com.unity.render-pipelines.universal-config" "$INC/com.unity.render-pipelines.universal-config"

python3 - "$INC" <<'PY'
import sys, os
inc = sys.argv[1]
p = os.path.join(inc, 'com.unity.render-pipelines.core/ShaderLibrary/Macros.hlsl')
lines = open(p).read().split('\n'); out = []; i = 0
while i < len(lines):
    l = lines[i]
    if l.startswith('#define') and l.rstrip().endswith('\\'):
        block = [l]
        while lines[i].rstrip().endswith('\\'):
            i += 1; block.append(lines[i])
        i += 1
        body = [b.rstrip().rstrip('\\').rstrip() for b in block[1:]]
        body = [b for b in body if 'min16' not in b]
        if not body:
            out.append(block[0].rstrip().rstrip('\\').rstrip()); continue
        out.append(block[0].rstrip())
        for k, b in enumerate(body): out.append(b + (' \\' if k < len(body) - 1 else ''))
        continue
    out.append(l); i += 1
open(p, 'w').write('\n'.join(out))
p = os.path.join(inc, 'com.unity.render-pipelines.core/ShaderLibrary/DebugMipmapStreamingMacros.hlsl')
s = open(p).read().split('\n')
for i in range(4, 12):
    if s[i].rstrip().endswith(';') and not s[i].rstrip().endswith('\\'):
        s[i] = s[i].rstrip()[:-1]; break
open(p, 'w').write('\n'.join(s))
PY

R="$REPO/Assets/_Project/Rendering"
FAIL=0
run() {
  echo "=== $*"
  local out; out="$(python3 "$HERE/fixlib.py" "$@")"
  echo "$out" | grep -E "^(ok|FAIL|   |cannot)" || true
  if echo "$out" | grep -qE "^(FAIL|cannot)" || ! echo "$out" | grep -q "^ok"; then FAIL=1; fi
}
run "$R/Shaders/VolumetricBeam.shader"
run "$R/Shaders/VolumetricFog.shader"
run "$R/Shaders/VolumetricFog.shader" "_MAIN_LIGHT_SHADOWS_CASCADE"
run "$R/Shaders/Perception.shader"
run "$R/Shaders/Perception.shader" "_HB_PERCEPTION_HQ"
run "$R/Shaders/Perception.shader" "_HB_PERCEPTION_LQ"
run "$R/Calibration/Shaders/BenchmarkParticle.shader"
W="$R/Shaders/WeatheredLit.shader"
run "$W"
run "$W" "_NORMALMAP,_MASKMAP,_EMISSION"
run "$W" "_NORMALMAP,_MASKMAP,_HB_CONTACT_SHADOWS,_ADDITIONAL_LIGHT_SHADOWS,_MAIN_LIGHT_SHADOWS_CASCADE,_SHADOWS_SOFT_MEDIUM,_CLUSTER_LIGHT_LOOP,_SCREEN_SPACE_OCCLUSION,_LIGHT_COOKIES,_REFLECTION_PROBE_BLENDING,_REFLECTION_PROBE_BOX_PROJECTION,_REFLECTION_PROBE_ATLAS,_LIGHT_LAYERS"
run "$W" "_NORMALMAP,_MASKMAP,_HB_CONTACT_SHADOWS,_ADDITIONAL_LIGHTS,_ADDITIONAL_LIGHT_SHADOWS,_MAIN_LIGHT_SHADOWS,_SHADOWS_SOFT,_SCREEN_SPACE_OCCLUSION,DEBUG_DISPLAY,DYNAMICLIGHTMAP_ON,_FOG_FRAGMENT,FOG_EXP2"
run "$W" "_ALPHATEST_ON,LIGHTMAP_ON,SHADOWS_SHADOWMASK,_DBUFFER_MRT3,_HB_CONTACT_SHADOWS,_ADDITIONAL_LIGHTS_VERTEX,_MAIN_LIGHT_SHADOWS,LOD_FADE_CROSSFADE,_RECEIVE_SHADOWS_OFF"
exit $FAIL
