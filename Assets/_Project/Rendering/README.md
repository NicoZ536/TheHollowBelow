# Rendering

**Owner-Session:** `rendering-performance` (Branch `agent/rendering-performance`)

URP-Assets, Quality-Tiers, Renderer-Features, Post-Processing, Master-Shader/Materialien, Perception-Distortion-Effekte.

Nur die Owner-Session ändert Dateien in diesem Ordner (siehe `docs/AGENT_PROTOCOL.md` §4, CI-geprüft).

Konventionen: `docs/ARCHITECTURE.md` §3 (Ordner/Assemblies), §5 (Kommunikation), `docs/ASSET_PIPELINE.md` (Assets).

Systemdoku: `docs/systems/rendering.md` (Profile, Technik, öffentliche Komponenten, visuelles Profil) und
`docs/systems/performance.md` (adaptive Qualität, Kalibrierung).

Struktur:
- `Domain/` – `HollowBelow.Rendering.Domain` (engine-frei): Profile, Validator, Composer, Qualitätsleiter, adaptiver Regler,
  Kalibrierungs-Empfehlung, Hardware-/Speicherplanung, Statistik
- `Runtime/` – `HollowBelow.Rendering`: `QualityService` (IQualityService), URP-Applier, Kamera-Hook, Lichtbudget,
  Volumetrik, Contact Shadows, Weathering, Partikel-/Decal-Skalierung
- `Calibration/` – `HollowBelow.Rendering.Calibration`: Kalibrierungs-Benchmark (prozedurale Szene, Runner, Berichte)
- `Editor/` – `HollowBelow.Rendering.Editor`: Generator *Hollow Below/Rendering/Generate Pipeline Assets*, Material-Inspector, Menüs
- `Shaders/` – `HollowBelow/WeatheredLit`, `Hidden/HollowBelow/VolumetricFog`, `HollowBelow/VolumetricBeam`
- `Data/` – vom Generator erzeugte Assets (Templates, Renderer, Volume-Profil, `Resources/HollowBelowRenderingConfig`)
- `Tests/Domain/` – NUnit-Tests (Unity EditMode + Harness)
- `DotNetHarness~/` – `RenderingTests.csproj` (CI), `ShaderCheck/` (HLSL gegen URP 17.3), `UnityCompileCheck/` (Unity-Schicht offline kompilieren)
