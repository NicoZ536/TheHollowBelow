# Status: `rendering-performance`

> Nur diese Session schreibt in diese Datei. Lead liest sie bei jedem Integrationszyklus.

## Aktuell
- PR #90 gemergt (#51 erledigt). R-09 (#97) umgesetzt: neue `gfx.*`-Keys (Contracts 0.5.0) angebunden, PR offen.
- Nächste Aufgaben laut Lead: R-08 UI-Theme (#63), dann R-05, R-06.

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
- **R-09 (#97):** Custom-Profil (`gfx.custom_enabled` + Einzelwerte), Motion Blur (`gfx.motion_blur`, von `a11y.reduce_motion` übersteuert), Kalibrierungs-Fingerabdruck (`gfx.calibration_fingerprint`); `TODO(interface-change #87)` entfernt; Tests `ComposerTests.Custom_*`, `MotionBlur_*`, `CalibrationFingerprint_*`.
- **R-04:** `PerformanceMonitor` (IPerformanceMonitor, FrameTimingManager + ProfilerRecorder, 120-Frame-Fenster über Core `FrameTimeStatistics` (ADR-028), 0 B GC), F3-Overlay nur Development.
- Prüfungen: Rendering-Harness 84/84, Lead-Harness 106/106, Meta 0 Fehler, Assemblies 0 Fehler, Unity-Compile-Check (Stubs) grün bis auf
  6 erwartete Unity-6-API-Lücken, Shader-Check 31/31.

## Offen
- R-02 (Forward+ vs. Deferred+, FSR1 vs. STP) – braucht MacBook-Neo-Messung.
- R-05 Wahrnehmungseffekte, R-06 UI-Shell, R-07 LightProfile-Prefabs, R-08 UI-Theme – nicht begonnen.

## Blocker / benötigt von anderen
- Erledigt durch lead: Setting-Keys (#87, Contracts 0.5.0), Frame Timing Stats im Guard und ADR-031 Windows als Zweitplattform ab M2 (#88).
- **qa-integration:** QA-Akzeptanztests auf neuen Namespace `HollowBelow.Rendering.Domain` umstellen (Pfad `Rendering/Domain`).

## Benötigte Mensch-Schritte
- Siehe #89 (Anleitung).
- Unity 6.3: Projekt öffnen, Konsole prüfen, *Hollow Below/Rendering/Generate Pipeline Assets* ausführen, generierte Assets committen.
- MacBook Neo: Release-Build, *Run Calibration (Full)*, Ordner `calibration/<Zeitstempel>` übergeben (Neo-Profil kalibrieren).

## Übergabe-Notizen
- Öffentliche Komponenten: `HeroLight` (Taschenlampe), `ManagedLight` (jede Echtzeitlampe; Gameplay nutzt `GameplayEnabled/Intensity`),
  `VolumetricLight`, `VolumetricBeam`, `ParticleQualityScaler`, `DecalQualityScaler`, `WeatheringController` (eine pro Zone),
  Shader `HollowBelow/WeatheredLit` – Details `docs/systems/rendering.md` §7.
