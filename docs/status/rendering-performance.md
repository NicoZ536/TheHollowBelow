# Status: `rendering-performance`

> Nur diese Session schreibt in diese Datei. Lead liest sie bei jedem Integrationszyklus.

## Aktuell
- PR #90, #103 (R-09) und #113 (nur R-08) gemergt. **Neuer PR:** R-05, R-07, R-02 (Werkzeuge), R-06 + R-10 (Menüs über
  `ISessionFlow`, Test mit Fake-Flow), `PlayerVitalsChanged` als Eingang der Wahrnehmungseffekte. origin/main eingemergt.
- Keine Messwerte vorhanden (weder Unity noch MacBook Neo in der Cloud-Session).

## Erledigt
- **#51:** zweite Wurzel aufgelöst, Struktur `Assets/_Project/Rendering|Performance|UI`, Harnesses unter `DotNetHarness~`.
- **R-01:** Pipeline-Generator (5 Profil-Templates, 4 SSAO-Renderer + 2 Evaluations-Renderer, Decals, Contact Shadows, Volumetric Fog,
  Perception, visuelles Profil, Config, Graphics-/QualitySettings), Tier-Werte gegen PERFORMANCE_REQUIREMENTS §4 getestet.
- **R-03:** `QualityService`, Tier↔Profil, adaptive Qualität, „Ziel unerreichbar“, Kalibrierungs-Benchmark mit Validierungsplan.
- **R-04:** `PerformanceMonitor` (0 B GC), F3-Overlay (Development).
- **R-09 (#97):** Custom-Profil, Motion Blur, Kalibrierungs-Fingerabdruck.
- **R-08 (#63, PR #113 gemergt):** UI-Theme: Tokens (generiert), Komponentenklassen, Hochkontrast + Protan/Deutan/Tritan-Varianten (WCAG-Kontrast
  und CVD-Unterscheidbarkeit getestet), UI-Skalierung, `UiThemeService`, `ThemedDocument`; `docs/systems/ui.md`.
- **R-05 (#17):** `PerceptionEffectMixer` (alle `DistortionKind`, Kopplungsstufen, a11y-Regeln, allokationsfrei),
  `PerceptionEffectsService` (3 Volumes), `PerceptionFeature` + Shader (Blur/Doppelbild/Glitch), GPU-Kosten analysiert (rendering.md §5).
- **R-07 (#19):** `LightFixtureCatalog` (14 `LP_*`-Prefabs), `LightingRules` (Slots je Tier, Punktlicht = 3 Slots, Raumlimits),
  `FlashlightSpec`, Mapping aller 38 World-Lichtprofile (Test gegen `FacilityLayout.json`), Prefab-Generator, `HollowBelowFog`-Volume,
  `ManagedLight` übernimmt direkte Schreibzugriffe von world. Übergaben #123 (world), #124 (gameplay).
- **R-02 (#14, Werkzeuge):** Versuchsplan/Entscheidungsregeln/ADR-Entwurf (engine-frei, getestet), Korridorszene 8/16/32 Lichter,
  Runner (Menü + `-hb-r02 -hb-quit`), Messplan `docs/perf-reports/rendering-r02-plan.md`. Befund: WeatheredLit hat keinen GBuffer-Pass.
- **R-10 (#110):** Menüs nur über `ISessionFlow` (`ShellController` + `SessionFlowPort`), Fehlerhinweis bei `SessionFlowFailed`, Tests mit Fake-`ISessionFlow` und Quellcode-Prüfung „kein `ISaveService.Load`“.
- **R-06 (#18):** UI-Shell: Warnung, Hauptmenü, Pause, Optionen (aus `SettingKeys.All` generiert, alle Keys bedienbar – getestet),
  Laden, Bestätigungen, Gamepad-/Tastatur-Navigation, Input-Lock, Cursor, `timeScale` in Pause; Texte EN/DE + `ui_shell.tsv`.
- Prüfungen: Rendering-Harness 140/140, UI-Harness 34/34, alle 8 Harness-Projekte grün, Meta/Assemblies/Layout/Ownership
  0 Fehler, Offline-Compile-Check (Runtime/Calibration/Performance/UI) grün bis auf gelistete Unity-6-API-Lücken, Shader-Check 34/34.

## Offen
- **R-02:** Messung auf dem MacBook Neo (#129) → danach ADR-003-Vorschlag mit Werten an lead.
- **R-06:** PlayMode-Test für den Menüfluss, sobald Unity-CI verfügbar ist; Bildschirmleser-Ausgabe; Warnung nur beim ersten Start (#134).
- Editor-Code (Wizard, Generatoren) ist nicht offline kompilierbar (keine UnityEditor-Referenzen) – erste Prüfung im Editor (#89).

## Blocker / benötigt von anderen
- **lead:** #134 (Setting-Key `ui.content_warning_acknowledged`, Zuständigkeit Pause/`timeScale` in ARCHITECTURE §5.6).
- **story-audio:** #135 (`ui_shell.tsv` übernehmen, Inhaltswarnung prüfen).
- **world-environment:** #123 (LP_-Prefabs platzieren, Profilintensität als Faktor, `HollowBelowFog` je Raum).
- **gameplay-ai:** #124 (Taschenlampe `LP_Flashlight`).
- **qa-integration:** QA-Akzeptanztests auf Namespace `HollowBelow.Rendering.Domain` (Pfad `Rendering/Domain`).

## Benötigte Mensch-Schritte
- #89: Generatoren im Editor ausführen (Pipeline-Assets, LightProfile-Prefabs, Theme-Assets), „Strip Unused Post Processing Variants“ aus,
  Sichtprüfung der Shell, Kalibrierung auf dem MacBook Neo.
- #129: R-02-Messung (Release-Build, `open "<Spiel>.app" --args -hb-r02 -hb-quit`).

## Übergabe-Notizen
- Öffentliche Komponenten/Assets: `HeroLight`, `ManagedLight`, `VolumetricLight`, `VolumetricBeam`, `ParticleQualityScaler`,
  `DecalQualityScaler`, `WeatheringController`, `LP_*`-Prefabs, Volume-Komponente `HollowBelowFog`, Shader `HollowBelow/WeatheredLit`
  (rendering.md §7); UI: `HollowBelowTheme.tss`, `HB_PanelSettings`, `ThemedDocument`, `hb-*`-Klassen (ui.md §2).
- Wahrnehmungseffekte: nur über `PerceptionDistortionRequested`/`CouplingChanged` auslösen (rendering.md §5).
