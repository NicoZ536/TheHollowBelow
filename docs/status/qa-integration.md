# Status: `qa-integration`

> Nur diese Session schreibt in diese Datei. Lead liest sie bei jedem Integrationszyklus.

## Aktuell
- #52 Angleichung an die Foundation: umgesetzt (main gemergt, Struktur `QA/Domain` + `QA/Tests/Domain`, QA_REPORT nach `docs/qa/`, Prozess an AGENT_PROTOCOL, `gen_missing_meta.py` durch `Tools/meta/unity_meta.py` ersetzt).
- Q-03 Benchmark: Domain (Statistik + Bewertung §10.2) getestet; Runner über `IPerformanceMonitor` geschrieben, **ungeprüft in Unity**.
- Integrationszyklen mit `Tools/qa/integration_cycle.sh`; Bericht `docs/qa/QA_REPORT.md`.

## Erledigt
- QA-Werkzeuge: Integrations-Check, Perf-Analyzer (THB-PERF v1, Langzeitstufen, Thermik), Integrationszyklus, Thermik-Logger – 55 Python-Tests grün.
- QA-Domain im gemeinsamen Harness: Tests grün (siehe QA_REPORT).
- Workflows `qa-static.yml` (ohne Lizenz) und `unity-ci.yml` (Lizenz-Gate, sonst sichtbar übersprungen).

## Blocker / benötigt von anderen
- #56 (Lead): `Assets/_Project/QA.meta` / Ownership-Check des eigenen Wurzelordners.
- R-04 `IPerformanceMonitor` (rendering-performance) – Voraussetzung für echte Benchmark-Läufe.
- world-environment: Zonen und Kamerapfad-Spawn-Points `bench.bm0N.pNN` für BM-01…BM-06.

## Benötigte Mensch-Schritte
- Unity-Lizenz-Secrets für GitHub Actions (`docs/qa/BUILD_AND_CI.md` §2).
- Erster Editor-Lauf: QA-Assemblies kompilieren, EditMode/PlayMode-Tests ausführen.
- Benchmarks und 10/20/30-min-Langzeittests auf dem MacBook Neo (`docs/qa/PERFORMANCE_TEST_PLAN.md`).

## Übergabe-Notizen
- Unity-seitiger QA-Code ist nur per Stub-Kompilierung (C#-Ebene) geprüft, nicht gegen die echte Unity-API.
