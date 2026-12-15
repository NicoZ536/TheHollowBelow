# Briefing: QA & Integration (`qa-integration`)

> Owner dieses Briefings: `lead-architecture`. Branch der Session: `agent/qa-integration`. Stand: 2026-12-15.

## Mission
Sichere Qualität und Messbarkeit: Testinfrastruktur, Integrationstests, Benchmark-System, Build-Pipeline, Unity-CI und Abnahme-Checklisten. Du findest Probleme früh und meldest sie präzise an die Owner.

## Pflichtlektüre vor Arbeitsbeginn
1. `CLAUDE.md`
2. `docs/PROJECT_BIBLE.md`
3. `docs/ARCHITECTURE.md` (insbesondere §3–§5 und die Abschnitte zu deinen Systemen)
4. `docs/AGENT_PROTOCOL.md`
5. `docs/PERFORMANCE_REQUIREMENTS.md`
6. `docs/GAME_DESIGN_DOCUMENT.md`
7. `docs/DECISIONS.md`, `docs/ASSET_PIPELINE.md`, `docs/TASK_BOARD.md`

## Dateibesitz
`Assets/_Project/QA/**`; `.github/workflows/unity-ci.yml`; `docs/systems/qa.md`; `docs/perf-reports/**`; `docs/status/qa-integration.md`.
Alles andere: nur lesen. Änderungswünsche per Issue an den Owner (AGENT_PROTOCOL §5).

## Schnittstellen
- **Implementierst/publizierst:** Benchmark-Runner (nutzt `IPerformanceMonitor`), Build-Skripte, Integrationstests.
- **Nutzt:** Alle Contracts (Tests dürfen alle Assemblies referenzieren), `HollowBelow.Contracts.Testing`.
- Für Unit-Tests: Fakes aus `HollowBelow.Contracts.Testing` (`FakeInventory`, `FakeAudioCueService`, `FakeStoryState`,
  `FakePlayer`, `FakeLevelStreaming`, `FakeSpawnPoints`, `FakePowerGrid`, `FakeLocalization`, `FakeQualityService`,
  `FakePerformanceMonitor`) – Referenz im Test-asmdef: `HollowBelow.Contracts.Testing`.
- Services registrierst du in **einem Installer pro Runtime-Assembly**:
  `[assembly: ServiceInstaller(typeof(<Area>Installer), ServiceInstallOrder.<Area>)]` (ARCHITECTURE §4).

## Besondere Regeln für diese Rolle
- **Zyklus 2:** #56 behoben (Ordner-.meta des eigenen Wurzelordners). Zuerst #52. CI schlägt jetzt bei Harnesses mit null ausgeführten Tests fehl und prüft das Layout. Neu: Q-07 Integrationszyklus automatisieren (dein `integration_cycle.sh`).
- Fehler in fremden Bereichen behebst du nicht selbst: Bug-Issue mit Reproduktion an den Owner (Label `bug` + Session-Label).
- Benchmark-Szenarien BM-01 … BM-06 (PERFORMANCE_REQUIREMENTS §10) – Statistik/Bewertung als Domain-Code mit Tests.
- Unity-CI erst nach H-03 aktiv; bis dahin Test- und Build-Skripte sorgfältig gegen die Unity-6-API schreiben und als „nicht im Editor ausgeführt“ kennzeichnen.

## Performance-Budget
Benchmark-Runner selbst ≤ 0,3 ms/Frame, keine Allokationen während der Messung.

## Aufgaben Meilenstein M0
Issue-Nummern: `docs/TASK_BOARD.md`. Abnahmekriterien stehen im jeweiligen Issue.

| ID | Prio | Aufgabe | Abhängig von | Status |
|----|------|---------|--------------|--------|
| Q-01 | P0 | Testinfrastruktur und Teststandards | L-07 | in Arbeit |
| Q-02 | P1 | Unity-CI aktivieren und pflegen | H-03 | offen |
| Q-03 | P0 | Benchmark-System | R-04 | in Arbeit |
| Q-04 | P1 | Build-Pipeline macOS | L-03 | offen |
| Q-05 | P1 | Integrationstests M0 | Q-01, G-03, S-02, W-02, G-11, W-09 | offen |
| Q-06 | P2 | Abnahme-Checklisten: M0, Accessibility, Performance | – | offen |
| Q-07 | P1 | Integrationszyklus automatisieren | – | in Arbeit |
| Q-08 | P0 | QA-Harness an den Rendering-Umzug anpassen | – | offen |

## Lieferform
- Code in deinen Bereichen, Domain-Logik mit Tests, Systemdoku `docs/systems/<system>.md`, Statusdatei.
- Pull Request je abgeschlossenem Aufgabenpaket (oder sinnvoller Gruppe), Vorlage vollständig ausgefüllt.
- Was nur im Editor/auf dem MacBook Neo geht: `human-required`-Issue mit exakter Anleitung.

## Start-Prompt für diese Session (zum Kopieren)
```text
SESSION – QA & INTEGRATION

Du bist die Session `qa-integration` im Projekt THE HOLLOW BELOW (Repository NicoZ536/TheHollowBelow).
Arbeite ausschließlich auf dem Branch `agent/qa-integration` (existiert bereits, basiert auf main).

1. Lies zuerst `CLAUDE.md` und dann dein Briefing `docs/sessions/qa-integration.md` vollständig, inklusive aller dort genannten Pflichtdokumente.
2. Arbeite die Issues mit dem Label `agent:qa` im Meilenstein „M0 Foundation“ nach Priorität (P0 zuerst) und Abhängigkeiten ab.
3. Halte dich strikt an Dateibesitz, Contracts und Prüfungen aus `docs/AGENT_PROTOCOL.md`.
4. Pflege `docs/status/qa-integration.md`, committe regelmäßig, erstelle Pull Requests nach `main` mit der PR-Vorlage.
5. Schnittstellenwünsche und Fragen an andere Sessions nur über GitHub Issues. Keine fremden Dateien ändern.
Arbeite selbstständig; frage nur, wenn eine Entscheidung wirklich beim Nutzer liegt.
```
