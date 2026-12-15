// THE HOLLOW BELOW – procedural surface ageing shared by all WeatheredLit materials.
// One art-directed model for dirt, rust, water streaks/discolouration and moisture so the whole
// game ages consistently (docs/systems/rendering.md, "Visual profile"). Global state comes from the
// WeatheringController component; per-material amounts from the material.
#ifndef HB_WEATHERING_INCLUDED
#define HB_WEATHERING_INCLUDED

TEXTURE2D(_HB_WeatheringNoise); SAMPLER(sampler_HB_WeatheringNoise);
float4 _HB_WeatheringGlobal;   // x global wetness 0..1, y global dirt multiplier, z water line (world Y), w damp band height (m)
float4 _HB_WeatheringGlobal2;  // x puddle coverage 0..1, y streak multiplier, z detail sample (1 = two noise taps), w enabled

// Physically motivated wet-surface response (porous darkening + smoothness increase,
// standing water flattens normals and replaces specular with water's F0).
void HB_ApplyWeathering(inout SurfaceData s, float3 positionWS, half3 geomNormalWS, half cavityMask)
{
    if (_HB_WeatheringGlobal2.w < 0.5 || _Weathering <= 0.001)
        return;

    float scale = _WeatheringScale;
    half3 an = abs(geomNormalWS);
    half up = saturate(geomNormalWS.y);
    // Single-projection "triplanar lite": pick the dominant axis (1 fetch instead of 3).
    float2 projUV = (an.y > max(an.x, an.z)) ? positionWS.xz : ((an.x > an.z) ? positionWS.zy : positionWS.xy);
    half noise = SAMPLE_TEXTURE2D(_HB_WeatheringNoise, sampler_HB_WeatheringNoise, projUV * scale).r;
    half detail = noise;
    if (_HB_WeatheringGlobal2.z > 0.5)
        detail = SAMPLE_TEXTURE2D(_HB_WeatheringNoise, sampler_HB_WeatheringNoise, projUV * scale * 3.7 + 0.31).r;

    // ---- dirt / grime: cavities, occluded areas and upward faces collect it
    half dirtPotential = cavityMask * 1.1 + (1.0 - s.occlusion) * 0.8 + up * 0.35;
    half dirt = saturate(dirtPotential * noise - (1.0 - saturate(_DirtAmount * _HB_WeatheringGlobal.y)));
    dirt = smoothstep(0.0, 0.55, dirt) * _Weathering;
    s.albedo = lerp(s.albedo, _DirtColor.rgb * (0.65 + 0.35 * detail), dirt * 0.85);
    s.smoothness = lerp(s.smoothness, s.smoothness * 0.3, dirt);
    s.occlusion *= lerp(1.0, 0.85, dirt);

    // ---- rust: only on metal, starting in cavities and edges marked in the weathering mask
    half rust = saturate(s.metallic * (cavityMask * 0.8 + noise * 0.7 + (1.0 - up) * 0.1) - (1.0 - _RustAmount));
    rust = smoothstep(0.05, 0.45, rust) * _Weathering;
    half3 rustAlbedo = _RustColor.rgb * lerp(0.55, 1.2, detail);
    s.albedo = lerp(s.albedo, rustAlbedo, rust);
    s.metallic = lerp(s.metallic, 0.0, rust);
    s.smoothness = lerp(s.smoothness, 0.15 + 0.1 * detail, rust);

    // ---- vertical water streaks / discolouration on walls
    half wall = 1.0 - smoothstep(0.3, 0.7, an.y);
    float2 streakUV = float2((an.x > an.z ? positionWS.z : positionWS.x) * scale * 4.0, positionWS.y * scale * 0.2);
    half streakNoise = SAMPLE_TEXTURE2D(_HB_WeatheringNoise, sampler_HB_WeatheringNoise, streakUV).r;
    half streak = saturate((streakNoise - 0.55) * 3.0) * wall * _StreakAmount * _HB_WeatheringGlobal2.y * _Weathering;
    s.albedo = lerp(s.albedo, s.albedo * half3(0.72, 0.70, 0.60), streak);
    s.smoothness = lerp(s.smoothness, saturate(s.smoothness + 0.15), streak * 0.5);

    // ---- moisture: global wetness, rising damp below the water line, puddles on floors
    half dampBand = saturate(1.0 - (positionWS.y - _HB_WeatheringGlobal.z) / max(_HB_WeatheringGlobal.w, 1e-3));
    half wet = saturate(max(_HB_WeatheringGlobal.x, dampBand) * _WetnessResponse);
    half dielectric = 1.0 - s.metallic;
    half darken = lerp(1.0, lerp(0.85, 0.45, _Porosity), wet * dielectric);
    s.albedo *= darken;
    s.smoothness = lerp(s.smoothness, max(s.smoothness, lerp(0.75, 0.55, _Porosity)), wet);

    half floorMask = smoothstep(0.85, 0.97, up);
    half puddle = floorMask * saturate((_HB_WeatheringGlobal2.x - noise) * 6.0) * wet;
    s.smoothness = lerp(s.smoothness, 0.95, puddle);
    s.metallic = lerp(s.metallic, 0.0, puddle);
    s.normalTS = normalize(lerp(s.normalTS, half3(0.0, 0.0, 1.0), puddle));
}

#endif // HB_WEATHERING_INCLUDED
