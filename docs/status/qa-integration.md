# Status: `qa-integration`

> Nur diese Session schreibt in diese Datei. Lead liest sie bei jedem Integrationszyklus.

## Aktuell
- PR #106 gemergt (9961047). Q-01, Q-03–Q-07 geschlossen; offen: Q-02 (#44, wartet auf Lizenz-Secrets H-03) und #84 (Bestätigung story-audio).
- Q-01/Q-05: `GameTestHost` + `BootIntegrationTests` (PlayMode, ungeprüft in Unity). Q-04: `CiBuild` mit Profilen/Backend/Version/Report. Q-06: Checklisten in `docs/systems/qa.md` §6. BM-07 über `StoryTriggerActivated` lauffähig (#84).
- #52 Angleichung an die Foundation: umgesetzt (main gemergt, Struktur `QA/Domain` + `QA/Tests/Domain`, QA_REPORT nach `docs/qa/`, Prozess an AGENT_PROTOCOL, `gen_missing_meta.py` durch `Tools/meta/unity_meta.py` ersetzt).
- Q-03 Benchmark: Domain (Statistik + Bewertung §10.2) getestet; Runner über `IPerformanceMonitor` geschrieben, **ungeprüft in Unity**.
- Q-07: `Tools/qa/integration_cycle.sh` nutzt die CI-Prüfungen (Phase 1 je Branch wie PR-CI, Phase 2 Kandidat); Berichte unter `docs/qa/cycles/`, Zusammenfassung in `docs/qa/QA_REPORT.md`.
- ADR-028 umgesetzt: gemeinsame `FrameTimeStatistics`, BM-07/08, `ZoneIds`, Pfad-IDs `spawn.bench_bm<NN>_p<MM>`.

## Erledigt
- QA-Werkzeuge: Integrations-Check, Perf-Analyzer (THB-PERF v1, Langzeitstufen, Thermik), Integrationszyklus, Thermik-Logger – 55 Python-Tests grün.
- QA-Domain im gemeinsamen Harness: Tests grün (siehe QA_REPORT).
- Workflows `qa-static.yml` (ohne Lizenz) und `unity-ci.yml` (Lizenz-Gate, sonst sichtbar übersprungen).

## Blocker / benötigt von anderen
- R-04 `IPerformanceMonitor` (rendering-performance) – Voraussetzung für echte Benchmark-Läufe.
- world-environment: Zonen und Kamerapfad-Spawn-Points `spawn.bench_bm<NN>_p<MM>` (W-10, #73).
- BM-07: Startpunkt der Story-Sequenz (story-audio), BM-08: abzuschaltende Netz-IDs (world) – bis dahin nur per Szenario-Asset.

## Benötigte Mensch-Schritte
- Unity-Lizenz-Secrets für GitHub Actions (`docs/qa/BUILD_AND_CI.md` §2).
- Erster Editor-Lauf: QA-Assemblies kompilieren, EditMode/PlayMode-Tests ausführen.
- Benchmarks und 10/20/30-min-Langzeittests auf dem MacBook Neo (`docs/qa/PERFORMANCE_TEST_PLAN.md`).

## Übergabe-Notizen
- Unity-seitiger QA-Code ist nur per Stub-Kompilierung (C#-Ebene) geprüft, nicht gegen die echte Unity-API.
