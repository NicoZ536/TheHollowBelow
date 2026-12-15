# Projekteinrichtung Rendering

## Voraussetzungen

* Unity **6.3 LTS** (6000.3.x) – siehe Annahmen in [README.md](README.md)
* Pakete: `com.unity.render-pipelines.universal` (17.3.x, bringt Core RP mit), `com.unity.test-framework` (für die EditMode-Tests)
* Optional: Input System – der Overlay-Hotkey F3 nutzt nur den Legacy Input Manager; ohne ihn `PerformanceOverlay.Visible` per Code/Debug-Menü setzen.

## Automatisch: Setup-Wizard

`Tools ▸ Hollow Below ▸ Rendering ▸ Setup Project Rendering` – idempotent, zeigt alle Änderungen
vor dem Anwenden und legt an bzw. aktualisiert:

* `Assets/HollowBelow/Rendering/Generated/HB_URP.asset` mit Rendererliste:
  `0 HB_Renderer_AOHigh` (SSAO High, DBuffer-Decals), `1 HB_Renderer_AOMedium`, `2 HB_Renderer_AOLow`
  (halbe Auflösung), `3 HB_Renderer_AOOff`; alle Forward+, Depth Priming aus, mit Decals,
  `HB Contact Shadows`, `HB Volumetric Fog`
* URP-Einstellungen: HDR, Soft Shadows, Additional Light Shadows, Reflection Probe Blending + Box
  Projection, LOD Cross-Fade, Light Cookies, Schatten-Tiers 256/512/1024, SRP Batcher, GPU Resident Drawer
* `HB_VisualProfile.asset` als Pipeline-Default-Volume
* `Resources/HollowBelowRenderingConfig.asset` (Laufzeitkonfiguration, Adaptive-Parameter)
* Shared Materials (Beam, Benchmark-Partikel, Varianten-Keep-Alive für WeatheredLit) und die Weathering-Rauschtextur
* Graphics Settings Default-Pipeline und Render Pipeline **aller** Quality-Level = `HB_URP`
* Player Settings: Linear Color Space, macOS nur Metal, Windows D3D12 → D3D11, **Frame Timing Stats an**

## Manuell (nicht automatisierbar oder Entscheidung anderer Sessions)

| Schritt | Wo | Warum |
|---|---|---|
| BatchRendererGroup-Varianten „Keep All“ | Project Settings ▸ Graphics ▸ URP Global Settings | Pflicht für den GPU Resident Drawer in Builds |
| Static Batching deaktivieren | Player Settings ▸ Other | Statisch gebatchte Objekte umgehen den GPU Resident Drawer |
| GPU Skinning (Mesh Deformation: GPU/Batched) | Player Settings ▸ Other | Gegner-Skinning auf der GPU |
| Occlusion Culling backen | Window ▸ Rendering ▸ Occlusion Culling, pro Level | Kameras nutzen `useOcclusionCulling` |
| Light Probes / APV und Reflection Probes backen | Pro Level | Siehe VISUAL_STYLE_GUIDE Abschnitt 2 |
| LOD Groups für alle Requisiten > 500 Tris | Art-Pipeline | LOD-Bias je Profil 0,6–2,0 |
| Shader-Varianten-Sammlung / PSO-Warmup | Nach Content-Lock | Reduziert die im Benchmark gemessenen Kompilier-Hitches |
| Projektweite Quality-Level-Struktur | Architektur-Session | Der Service benötigt nur ein Level; Profile sind eigene Datenobjekte |

## Prüfen ohne Unity (CI / Cloud)

```bash
dotnet test Tools/RenderingCoreTests            # 58 Unit-Tests der Kernlogik
Tools/UnityCompileCheck/run_compile_check.sh    # C#-Compile-Check Runtime + Benchmark
Tools/ShaderCheck/run_shader_check.sh           # HLSL-Check gegen URP 17.3 (benötigt glslang-tools)
```

## In Unity prüfen

1. Window ▸ General ▸ Test Runner ▸ EditMode ▸ `HollowBelow.Rendering.Tests.EditMode` ausführen.
2. Play Mode: Overlay einschalten, Profile durchschalten (sofortige Wirkung prüfen).
3. `Run Benchmark (Quick)` im Play Mode als Rauchtest; echte Werte nur aus Release-Builds.
