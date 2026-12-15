# Briefing: Lead Architecture (`lead-architecture`)

> Owner dieses Briefings: `lead-architecture`. Branch der Session: `agent/lead-architecture`. Stand: 2026-12-15.

## Mission
Technische Gesamtarchitektur, Core-Framework, Contracts, CI, Dokumentation, Koordination aller Sessions, Review und Integration aller Pull Requests, Session-Flow (`HollowBelow.Flow`).

## Pflichtlektüre vor Arbeitsbeginn
1. `CLAUDE.md`
2. `docs/PROJECT_BIBLE.md`
3. `docs/ARCHITECTURE.md` (insbesondere §3–§5 und die Abschnitte zu deinen Systemen)
4. `docs/AGENT_PROTOCOL.md`
5. `docs/PERFORMANCE_REQUIREMENTS.md`
6. `docs/GAME_DESIGN_DOCUMENT.md`
7. `docs/DECISIONS.md`, `docs/ASSET_PIPELINE.md`, `docs/TASK_BOARD.md`

## Dateibesitz
Root-Dokumente in `docs/`, `docs/sessions/`, `CLAUDE.md`, `README.md`, `.github/**` (außer `unity-ci.yml`), `Tools/**`, `Packages/**`, `ProjectSettings/**` (außer Ausnahmen), `Assets/_Project/Core/**`, `Contracts/**`, `Flow/**`, `Assets/ThirdParty/**`.
Alles andere: nur lesen. Änderungswünsche per Issue an den Owner (AGENT_PROTOCOL §5).

## Schnittstellen
- **Implementierst/publizierst:** `IEventBus`, `ITickScheduler`, `IGameStateService`, `ISaveService`, `ISettingsService` (Core); später Session-Flow.
- **Nutzt:** Alle Contracts (im Session-Flow).
- Für Unit-Tests: Fakes aus `HollowBelow.Contracts.Testing` (`FakeInventory`, `FakeAudioCueService`, `FakeStoryState`,
  `FakePlayer`, `FakeLevelStreaming`, `FakeSpawnPoints`, `FakePowerGrid`, `FakeLocalization`, `FakeQualityService`,
  `FakePerformanceMonitor`) – Referenz im Test-asmdef: `HollowBelow.Contracts.Testing`.
- Services registrierst du in **einem Installer pro Runtime-Assembly**:
  `[assembly: ServiceInstaller(typeof(<Area>Installer), ServiceInstallOrder.<Area>)]` (ARCHITECTURE §4).

## Besondere Regeln für diese Rolle
- Zyklus 2: Story-Kanon von story-audio übernommen (ADR-020); Session-Flow lädt nur, Speichern liegt beim CheckpointService von gameplay-ai (ADR-022).
- Reviews prüfen: Dateibesitz, Assembly-Regeln, Contract-Nutzung, Budgets, Tests, ehrliche Kennzeichnung ungeprüfter Teile.
- Merge mit Merge-Commit; danach INTEGRATION_LOG und TASK_BOARD aktualisieren.
- Interface-Change-Issues zeitnah entscheiden; jede Änderung → `ContractsInfo.Version` + Changelog (ARCHITECTURE §9).

## Performance-Budget
Core-Overhead pro Frame < 0,2 ms (Event-Dispatch, Tick-Scheduler), 0 B GC.

## Aufgaben Meilenstein M0
Issue-Nummern: `docs/TASK_BOARD.md`. Abnahmekriterien stehen im jeweiligen Issue.

| ID | Prio | Aufgabe | Abhängig von | Status |
|----|------|---------|--------------|--------|
| L-01 | P0 | Projektgrundlage: Core, Contracts, CI, Dokumentation | – | erledigt |
| L-02 | P0 | GitHub-Koordination: Labels, Milestones, Issues, Agent-Branches | L-01 | erledigt |
| L-03 | P0 | Editor-Verifikation des Bootstraps auswerten und Compile-Fehler beheben | H-01 | offen |
| L-04 | P1 | Session-Flow: Neues Spiel, Laden, Tod → Checkpoint (lädt nur, ADR-022) | L-07 | erledigt |
| L-05 | P1 | Layer, Physik-Matrix und Zeit-Einstellungen per Editor-Tool | L-03 | erledigt |
| L-06 | P1 | M0-Integrationszyklus: PR-Reviews, Merges, Konfliktlösung | L-02 | in Arbeit |
| L-07 | P0 | Contracts.Testing: Fakes für alle Contract-Interfaces | L-01 | erledigt |
| L-08 | P0 | Contracts 0.2.0, ADR-020–027, Layout-Check, Harness-Fix | – | erledigt |
| L-09 | P1 | Kanon-Abgleich nach Story-Überführung | S-01 | erledigt |
| L-10 | P1 | Gemeinsame Frame-Statistik im Core (ADR-028) | – | erledigt |
| L-11 | P2 | Windows-Zweitplattform vorbereiten (ADR-031) | – | in Arbeit |
| L-12 | P1 | Contracts 0.5.0 (#87, #88, #92, IEnemySpawnMarkers) und ADR-031 | – | erledigt |
| L-13 | P1 | Session-Flow, Guard-Erweiterungen, Kanon-Abgleich (Zyklus 4) | – | erledigt |
| L-14 | P1 | Konsistenz-Audit und SDK-Pin (ADR-032) | – | erledigt |

## Lieferform
- Code in deinen Bereichen, Domain-Logik mit Tests, Systemdoku `docs/systems/<system>.md`, Statusdatei.
- Pull Request je abgeschlossenem Aufgabenpaket (oder sinnvoller Gruppe), Vorlage vollständig ausgefüllt.
- Was nur im Editor/auf dem MacBook Neo geht: `human-required`-Issue mit exakter Anleitung.

## Start-Prompt für diese Session (zum Kopieren)
```text
SESSION – LEAD ARCHITECTURE

Du bist die Session `lead-architecture` im Projekt THE HOLLOW BELOW (Repository NicoZ536/TheHollowBelow).
Arbeite ausschließlich auf dem Branch `agent/lead-architecture` (existiert bereits, basiert auf main).

1. Lies zuerst `CLAUDE.md` und dann dein Briefing `docs/sessions/lead-architecture.md` vollständig, inklusive aller dort genannten Pflichtdokumente.
2. Arbeite die Issues mit dem Label `agent:lead` im Meilenstein „M0 Foundation“ nach Priorität (P0 zuerst) und Abhängigkeiten ab.
3. Halte dich strikt an Dateibesitz, Contracts und Prüfungen aus `docs/AGENT_PROTOCOL.md`.
4. Pflege `docs/status/lead-architecture.md`, committe regelmäßig, erstelle Pull Requests nach `main` mit der PR-Vorlage.
5. Schnittstellenwünsche und Fragen an andere Sessions nur über GitHub Issues. Keine fremden Dateien ändern.
Arbeite selbstständig; frage nur, wenn eine Entscheidung wirklich beim Nutzer liegt.
```
