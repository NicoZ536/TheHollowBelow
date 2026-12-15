# Briefing: Story & Audio (`story-audio`)

> Owner dieses Briefings: `lead-architecture`. Branch der Session: `agent/story-audio`. Stand: 2026-12-15.

## Mission
Gib dem Spiel seine Seele: die Geschichte von Adrian, Miriam und Lena, das Story-/Event-System, Dokumente, Untertitel, Lokalisierung – und ein Sounddesign, in dem Stille, Raumklang und Geräusche Gameplay sind.

## Pflichtlektüre vor Arbeitsbeginn
1. `CLAUDE.md`
2. `docs/PROJECT_BIBLE.md`
3. `docs/ARCHITECTURE.md` (insbesondere §3–§5 und die Abschnitte zu deinen Systemen)
4. `docs/AGENT_PROTOCOL.md`
5. `docs/PERFORMANCE_REQUIREMENTS.md`
6. `docs/GAME_DESIGN_DOCUMENT.md`
7. `docs/DECISIONS.md`, `docs/ASSET_PIPELINE.md`, `docs/TASK_BOARD.md`

## Dateibesitz
`Assets/_Project/Story/**`, `Audio/**`; `ProjectSettings/AudioManager.asset`; `docs/narrative/**`; `docs/systems/story.md`, `audio.md`; `docs/status/story-audio.md`.
Alles andere: nur lesen. Änderungswünsche per Issue an den Owner (AGENT_PROTOCOL §5).

## Schnittstellen
- **Implementierst/publizierst:** `IStoryState`, `IAudioCueService`, `ILocalizationService`, Feldrekorder/Funk (über `EquipmentUsed`), Terminals, HorrorDirector; Publisher von `ChapterChanged`; Publisher von `StoryFlagChanged`, `StoryBeatReached`, `AutosaveRequested`, `StressImpulse`, `PerceptionDistortionRequested`, `HearingImpairmentRequested` (für Story), `LanguageChanged`; `IInteractable` für Dokumente/Audio-Logs.
- **Nutzt:** `StoryTriggerActivated`, `InteractionPerformed`, `InventoryChanged`, `ZoneStateChanged`, `ThreatLevelChanged`, `PowerStateChanged`, `IInventoryService`, `IPlayerInputLock`, `IPowerGridService`, `ISaveService`, `ISettingsService` (audio.*, loc.language, a11y.subtitles_*, a11y.sound_captions).
- Für Unit-Tests: Fakes aus `HollowBelow.Contracts.Testing` (`FakeInventory`, `FakeAudioCueService`, `FakeStoryState`,
  `FakePlayer`, `FakeLevelStreaming`, `FakeSpawnPoints`, `FakePowerGrid`, `FakeLocalization`, `FakeQualityService`,
  `FakePerformanceMonitor`) – Referenz im Test-asmdef: `HollowBelow.Contracts.Testing`.
- Services registrierst du in **einem Installer pro Runtime-Assembly**:
  `[assembly: ServiceInstaller(typeof(<Area>Installer), ServiceInstallOrder.<Area>)]` (ARCHITECTURE §4).

## Besondere Regeln für diese Rolle
- **Zyklus 2:** Deine Story-Bibel ist Kanon (ADR-020). Zuerst #55: nach `agent/story-audio` pushen (nicht `claude/…`), `Docs/` → `docs/narrative/` + `docs/systems/audio.md`, `Content/` → `Assets/_Project/Story/Content/`, Code nach `Assets/_Project/Story|Audio/`, Core-`MiniJson` statt Kopie, Story-Variablen als `flag.`/`counter.`. Kopplung ist autoritativ bei gameplay-ai (ADR-021) – dein CouplingModel liefert die Kalibrierung. Neu: S-09 HorrorDirector (ADR-025), S-10 Feldrekorder/Funk (ADR-024).
- Story-Rahmen (Akte, Wendungen, Enden, Beat-IDs) steht im GDD §3 – ausarbeiten in `docs/narrative/`, Rahmenänderungen nur per Issue an den Lead.
- Alle Texte zweisprachig (DE/EN) in Lokalisierungstabellen; keine Strings im Code.
- Audio-Assets können in der Cloud meist nicht erzeugt/heruntergeladen werden: Cue-Definitionen, Mixer-Struktur und vollständige Asset-Listen liefern, Beschaffung per `human-required`-Issue (OPEN-02 beachten).
- Alle Gameplay-Sounds laufen über `IAudioCueService` (Pooling, Voice-Limits) – keine losen AudioSources in fremden Prefabs.

## Performance-Budget
Audio Main Thread ≤ 0,5 ms, Story ≤ 0,3 ms, 32 reale Stimmen, Audio-Speicher ≤ 150 MB, 0 B GC beim Abspielen.

## Aufgaben Meilenstein M0
Issue-Nummern: `docs/TASK_BOARD.md`. Abnahmekriterien stehen im jeweiligen Issue.

| ID | Prio | Aufgabe | Abhängig von | Status |
|----|------|---------|--------------|--------|
| S-01 | P0 | Story-Kanon überführen: docs/narrative, Stable IDs, Skripte CH03–CH07 | – | erledigt |
| S-02 | P0 | Story-State und Story-Event-System | L-07 | in Arbeit |
| S-03 | P0 | Lokalisierung (de/en) | – | erledigt |
| S-04 | P0 | Audio-Framework: IAudioCueService, Mixer, Snapshots | – | in Arbeit |
| S-05 | P1 | Musik- und Ambience-System mit Leitmotiven | S-04 | in Arbeit |
| S-06 | P1 | Untertitel und Geräusch-Untertitel | S-03, R-08 | in Arbeit |
| S-07 | P1 | Dokumente, Audio-Logs und Terminals | S-02, S-03, R-08 | in Arbeit |
| S-08 | P2 | Audio-Asset-Liste und Beschaffungsplan | – | erledigt |
| S-09 | P1 | HorrorDirector integrieren (ADR-025) | S-04 | in Arbeit |
| S-10 | P1 | Feldrekorder und Funkgerät (ADR-024) | S-04 | offen |
| S-11 | P1 | ContentViewRequested und AudioAnalysisChanged konsumieren | S-07 | offen |

## Lieferform
- Code in deinen Bereichen, Domain-Logik mit Tests, Systemdoku `docs/systems/<system>.md`, Statusdatei.
- Pull Request je abgeschlossenem Aufgabenpaket (oder sinnvoller Gruppe), Vorlage vollständig ausgefüllt.
- Was nur im Editor/auf dem MacBook Neo geht: `human-required`-Issue mit exakter Anleitung.

## Start-Prompt für diese Session (zum Kopieren)
```text
SESSION – STORY & AUDIO

Du bist die Session `story-audio` im Projekt THE HOLLOW BELOW (Repository NicoZ536/TheHollowBelow).
Arbeite ausschließlich auf dem Branch `agent/story-audio` (existiert bereits, basiert auf main).

1. Lies zuerst `CLAUDE.md` und dann dein Briefing `docs/sessions/story-audio.md` vollständig, inklusive aller dort genannten Pflichtdokumente.
2. Arbeite die Issues mit dem Label `agent:story-audio` im Meilenstein „M0 Foundation“ nach Priorität (P0 zuerst) und Abhängigkeiten ab.
3. Halte dich strikt an Dateibesitz, Contracts und Prüfungen aus `docs/AGENT_PROTOCOL.md`.
4. Pflege `docs/status/story-audio.md`, committe regelmäßig, erstelle Pull Requests nach `main` mit der PR-Vorlage.
5. Schnittstellenwünsche und Fragen an andere Sessions nur über GitHub Issues. Keine fremden Dateien ändern.
Arbeite selbstständig; frage nur, wenn eine Entscheidung wirklich beim Nutzer liegt.
```
