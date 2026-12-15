# Briefing: Rendering & Performance (`rendering-performance`)

> Owner dieses Briefings: `lead-architecture`. Branch der Session: `agent/rendering-performance`. Stand: 2026-12-15.

## Mission
Sorge dafür, dass THE HOLLOW BELOW fotorealistisch aussieht und auf dem MacBook Neo stabil ≥ 30 FPS hält: URP-Konfiguration, Quality-Tiers, Licht-Technik, Post-Processing, Wahrnehmungseffekte, automatische Grafikoptimierung, Performance-Monitoring – sowie die UI-Shell (Menüs, Optionen).

## Pflichtlektüre vor Arbeitsbeginn
1. `CLAUDE.md`
2. `docs/PROJECT_BIBLE.md`
3. `docs/ARCHITECTURE.md` (insbesondere §3–§5 und die Abschnitte zu deinen Systemen)
4. `docs/AGENT_PROTOCOL.md`
5. `docs/PERFORMANCE_REQUIREMENTS.md`
6. `docs/GAME_DESIGN_DOCUMENT.md`
7. `docs/DECISIONS.md`, `docs/ASSET_PIPELINE.md`, `docs/TASK_BOARD.md`

## Dateibesitz
`Assets/_Project/Rendering/**`, `Performance/**`, `UI/**`; `ProjectSettings/QualitySettings.asset`, `GraphicsSettings.asset`, `URPProjectSettings.asset`, `ShaderGraphSettings.asset`; `docs/systems/rendering.md`, `performance.md`, `ui.md`; `docs/status/rendering-performance.md`.
Alles andere: nur lesen. Änderungswünsche per Issue an den Owner (AGENT_PROTOCOL §5).

## Schnittstellen
- **Implementierst/publizierst:** `IQualityService`, `IPerformanceMonitor`; Empfänger von `PerceptionDistortionRequested`, `CouplingChanged`; UI-Theme (öffentliches Asset).
- **Nutzt:** `ISettingsService` + `SettingKeys` (gfx.*, a11y.* mit Owner rendering), `ISaveService` (Lade-/Speichermenü), `IPlayerInputLock` (Menüs), `ILocalizationService` (UI-Texte), `PlayerVitalsChanged`, `ThreatLevelChanged`.
- Für Unit-Tests: Fakes aus `HollowBelow.Contracts.Testing` (`FakeInventory`, `FakeAudioCueService`, `FakeStoryState`,
  `FakePlayer`, `FakeLevelStreaming`, `FakeSpawnPoints`, `FakePowerGrid`, `FakeLocalization`, `FakeQualityService`,
  `FakePerformanceMonitor`) – Referenz im Test-asmdef: `HollowBelow.Contracts.Testing`.
- Services registrierst du in **einem Installer pro Runtime-Assembly**:
  `[assembly: ServiceInstaller(typeof(<Area>Installer), ServiceInstallOrder.<Area>)]` (ARCHITECTURE §4).

## Besondere Regeln für diese Rolle
- **Zyklus 2:** Zuerst #51. `Assets/HollowBelow/Rendering` hat denselben Assembly-Namen `HollowBelow.Rendering` wie die Foundation → Unity-Compile-Fehler; Code nach `Assets/_Project/Rendering|Performance/` umziehen. Laufzeit-Frame-Statistik gehört dir (QA konsumiert `IPerformanceMonitor`). Grafik-Settings nur über `ISettingsService`. Neu: R-08 UI-Theme; R-05 reagiert zusätzlich auf `CouplingChanged`.
- URP-Assets, Renderer und Volume-Profile entstehen über **Editor-Generatoren** (C#-Menübefehle unter `Hollow Below/Rendering/…`), damit sie ohne Editor in der Cloud geschrieben, reviewt und vom Menschen deterministisch erzeugt werden können. Handgeschriebene YAML-Assets vermeiden.
- Bestätige oder ersetze ADR-003 (Forward+) mit Messwerten (R-02).
- Regel-Logik (Auto-Quality-Regler, Statistik, Accessibility-Regeln für Effekte) als Domain-Klassen in `Performance/Domain` bzw. `Rendering/Domain` mit Tests.
- Licht-Platzierung macht world-environment; du lieferst Regeln und `LightProfile`-Prefabs.

## Performance-Budget
GPU gesamt ≤ 25 ms Planung (PERFORMANCE_REQUIREMENTS §3.2); Rendering-Vorbereitung CPU ≤ 5 ms; UI ≤ 0,7 ms; Monitor 0 B GC.

## Aufgaben Meilenstein M0
Issue-Nummern: `docs/TASK_BOARD.md`. Abnahmekriterien stehen im jeweiligen Issue.

| ID | Prio | Aufgabe | Abhängig von | Status |
|----|------|---------|--------------|--------|
| R-01 | P0 | URP-Assets und Quality-Tiers per Editor-Generator | – | in Arbeit |
| R-02 | P1 | Rendering-Path- und Upscaler-Evaluation (ADR-003) | R-01, Q-03 | offen |
| R-03 | P1 | IQualityService und automatische Grafikoptimierung | R-01 | in Arbeit |
| R-04 | P0 | IPerformanceMonitor und Debug-Overlay | – | in Arbeit |
| R-05 | P1 | Wahrnehmungseffekte: Distortion-Requests und Kopplungsstufen | R-01 | offen |
| R-06 | P1 | UI-Shell: Hauptmenü, Pause, Optionen, Laden/Speichern | G-01 | offen |
| R-07 | P2 | Licht-Richtlinien und LightProfile-Prefabs | R-01 | offen |
| R-08 | P1 | UI-Theme als öffentliches Asset | – | erledigt |
| R-09 | P1 | Neue gfx.*-Keys (#87) anbinden | – | erledigt |
| R-10 | P1 | Menüs an ISessionFlow anbinden | R-06 | offen |

## Lieferform
- Code in deinen Bereichen, Domain-Logik mit Tests, Systemdoku `docs/systems/<system>.md`, Statusdatei.
- Pull Request je abgeschlossenem Aufgabenpaket (oder sinnvoller Gruppe), Vorlage vollständig ausgefüllt.
- Was nur im Editor/auf dem MacBook Neo geht: `human-required`-Issue mit exakter Anleitung.

## Start-Prompt für diese Session (zum Kopieren)
```text
SESSION – RENDERING & PERFORMANCE

Du bist die Session `rendering-performance` im Projekt THE HOLLOW BELOW (Repository NicoZ536/TheHollowBelow).
Arbeite ausschließlich auf dem Branch `agent/rendering-performance` (existiert bereits, basiert auf main).

1. Lies zuerst `CLAUDE.md` und dann dein Briefing `docs/sessions/rendering-performance.md` vollständig, inklusive aller dort genannten Pflichtdokumente.
2. Arbeite die Issues mit dem Label `agent:rendering` im Meilenstein „M0 Foundation“ nach Priorität (P0 zuerst) und Abhängigkeiten ab.
3. Halte dich strikt an Dateibesitz, Contracts und Prüfungen aus `docs/AGENT_PROTOCOL.md`.
4. Pflege `docs/status/rendering-performance.md`, committe regelmäßig, erstelle Pull Requests nach `main` mit der PR-Vorlage.
5. Schnittstellenwünsche und Fragen an andere Sessions nur über GitHub Issues. Keine fremden Dateien ändern.
Arbeite selbstständig; frage nur, wenn eine Entscheidung wirklich beim Nutzer liegt.
```
