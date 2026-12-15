# Status: `rendering-performance`

> Nur diese Session schreibt in diese Datei. Lead liest sie bei jedem Integrationszyklus.

## Aktuell
- #51 Angleichung an die Foundation abgeschlossen (Branch gemergt mit `main` @ 51d487a, PR offen).
- R-01/R-03/R-04 im Code umgesetzt; Editor-/Geräte-Verifikation ausstehend (siehe Mensch-Schritte).

## Erledigt
- **#51:** zweite Wurzel `Assets/HollowBelow/` aufgelöst → `Assets/_Project/Rendering/{Domain,Runtime,Calibration,Editor,Shaders,Tests,Data}`,
  `Assets/_Project/Performance/Runtime`; `Docs/Rendering` → `docs/systems/rendering.md`, `performance.md`; `Tools/ShaderCheck`,
  `Tools/UnityCompileCheck`, `Tools/RenderingCoreTests` → `Rendering/DotNetHarness~/`; `.meta` erzeugt; PlayerPrefs entfernt
  (nur `ISettingsService` + `SettingKeys`); kein `Find*`/`Camera.main`/Singleton-Service mehr.
- **R-01:** Generator *Hollow Below/Rendering/Generate Pipeline Assets* (5 Profil-Templates mit Tier-Schattenauflösungen, 4 SSAO-Renderer,
  Decals, Contact Shadows, Volumetric Fog, visuelles Profil, Config, GraphicsSettings/QualitySettings-Zuordnung, idempotent);
  Tier-Werte per Test gegen PERFORMANCE_REQUIREMENTS §4 geprüft.
- **R-03:** `QualityService` (IQualityService, QualityTierChanged, SettingChanged/GameStateChanged), Tier↔Profil (MacBook Neo Optimized =
  Tier Medium auf Neo), adaptive Qualität mit Hysterese/Haltezeiten/gelernten Kosten/Anti-Oszillation, **Signal „Ziel unerreichbar“** (#57),
  Kalibrierungs-Benchmark mit **Validierungsplan inkl. weiterer Neo-Reduktionsstufen** (#57), kein Soak (ADR-028).
- **R-04:** `PerformanceMonitor` (IPerformanceMonitor, FrameTimingManager + ProfilerRecorder, 120-Frame-Fenster, 0 B GC), F3-Overlay nur Development.
- Prüfungen: Rendering-Harness 77/77, Lead-Harness 87/87, Meta 0 Fehler, Assemblies 0 Fehler, Unity-Compile-Check (Stubs) grün bis auf
  6 erwartete Unity-6-API-Lücken, Shader-Check 31/31.

## Offen
- ADR-028: Fenster-/Benchmark-Statistik auf `Core.Diagnostics.FrameTimeStatistics` umstellen, sobald auf `main` (TODO im Code).
- R-02 (Forward+ vs. Deferred+, FSR1 vs. STP) – braucht MacBook-Neo-Messung.
- R-05 Wahrnehmungseffekte, R-06 UI-Shell, R-07 LightProfile-Prefabs, R-08 UI-Theme – nicht begonnen.

## Blocker / benötigt von anderen
- **lead:** neue Setting-Keys für Custom-Profil, Motion Blur und Kalibrierungs-Merker – #87.
- **lead:** `PlayerSettings.enableFrameTimingStats = true` im ProjectSettingsGuard (ohne GPU-Timings nur Fallback) – #88.
- **lead:** Entscheidung Windows-Unterstützung (Nutzerauftrag) vs. ADR-002 (nur macOS/Metal) – #88.
- **qa-integration:** QA-Akzeptanztests auf neuen Namespace `HollowBelow.Rendering.Domain` umstellen (Pfad `Rendering/Domain`).

## Benötigte Mensch-Schritte
- Siehe #89 (Anleitung).
- Unity 6.3: Projekt öffnen, Konsole prüfen, *Hollow Below/Rendering/Generate Pipeline Assets* ausführen, generierte Assets committen.
- MacBook Neo: Release-Build, *Run Calibration (Full)*, Ordner `calibration/<Zeitstempel>` übergeben (Neo-Profil kalibrieren).

## Übergabe-Notizen
- Öffentliche Komponenten: `HeroLight` (Taschenlampe), `ManagedLight` (jede Echtzeitlampe; Gameplay nutzt `GameplayEnabled/Intensity`),
  `VolumetricLight`, `VolumetricBeam`, `ParticleQualityScaler`, `DecalQualityScaler`, `WeatheringController` (eine pro Zone),
  Shader `HollowBelow/WeatheredLit` – Details `docs/systems/rendering.md` §7.
