# System: QA – Testinfrastruktur, Benchmark, Build (Owner: `qa-integration`)

Stand: 2026-12-15. Status je Teil: **getestet (Harness)** = läuft in `dotnet test` ohne Unity; **ungeprüft in Unity** = gegen die Unity-6-API geschrieben, per Stub-Kompilierung auf C#-Ebene geprüft, aber nie im Editor ausgeführt.

## 1. Assemblies

| Assembly | Ordner | Engine | Inhalt | Status |
|---|---|---|---|---|
| `HollowBelow.QA.Domain` | `QA/Domain` | nein | `PerfLogWriter` (THB-PERF v1), `SoakPlan`/`SoakSession`, `BenchmarkCriteria`/`BenchmarkRunAccumulator`/`BenchmarkEvaluator` (§10.1/§10.2) | getestet (Harness) |
| `HollowBelow.QA.Tests.Domain` | `QA/Tests/Domain` | Editor | NUnit-Tests der Domain (laufen im gemeinsamen Harness `Tools/DotNetHarness/Tests` und als EditMode-Tests) | grün im Harness |
| `HollowBelow.QA.Runtime` | `QA/Runtime` | ja | `BenchmarkRunner` (CLI `-benchmark`), `BenchmarkScenario` (SO), `PerfRecorder`, `SoakRunner` (CLI `-thb-soak`). Define-Constraint `UNITY_EDITOR \|\| DEVELOPMENT_BUILD \|\| THB_QA` – nicht in Release-Builds ohne `THB_QA` | ungeprüft in Unity |
| `HollowBelow.QA.Editor` | `QA/Editor` | Editor | `CiBuild` (Batchmode-Build, macOS arm64 / Windows x64) | ungeprüft in Unity |
| `HollowBelow.QA.Tests.EditMode` | `QA/Tests/EditMode` | Editor | Projekt-Integrität: Build-Szenen, fehlende Skripte, Render-Pipeline je Quality-Level, Frame Timing Stats | ungeprüft in Unity |
| `HollowBelow.QA.Tests.PlayMode` | `QA/Tests/PlayMode` | ja | PerfRecorder-Test | ungeprüft in Unity |

Außerhalb von `Assets/`: `Tools/qa/` (Python: Integrations-Check, Perf-Analyzer, Integrationszyklus, Thermik-Logger), `Tools/DotNetHarness/QA.Tests` (sessionsübergreifende Akzeptanztests, z. B. gegen das Benchmark-System von rendering-performance), `.github/workflows/qa-static.yml`, `unity-ci.yml`, `docs/qa/`.

## 2. Teststandards (Q-01)

1. **Domain zuerst:** Regeln und Berechnungen gehören nach `<Area>/Domain` (engine-frei, nur `HollowBelow.Core`) und werden mit NUnit in `<Area>/Tests/Domain` getestet. Diese Tests laufen ohne Unity im Harness (`dotnet test Tools/DotNetHarness/Tests/HollowBelow.Pure.Tests.csproj`) und in Unity als EditMode-Tests.
2. **Fehlerfälle sind Pflicht:** je öffentlicher Operation mindestens ein Test für ungültige Eingabe, fehlende Abhängigkeit, Abbruch/Timeout. Beispiele: Tür ohne gültigen Schlüssel, beschädigter Speicherstand, Gegner verliert Ziel, Levelwechsel während Event, Grafikoption außerhalb des Bereichs.
3. **Fakes statt Unity:** Abhängigkeiten über Contracts; in Tests die Fakes aus `HollowBelow.Contracts.Testing` (`FakeInventory`, `FakePerformanceMonitor`, `FakeLevelStreaming`, …). Keine eigenen Ersatz-Fakes für Contracts bauen.
4. **Zeit und Zufall injizieren:** keine `Time.time`/`Random` in Domain-Code; Zeitpunkt als Parameter, Seeds explizit. Tests sind deterministisch und brauchen kein `WaitForSeconds`.
5. **PlayMode nur für Engine-Verhalten** (Physik, Szenen, Komponenten-Lebenszyklus). Testszenen heißen `QA_Test_<Thema>.unity`, liegen unter `Assets/_Project/QA/Tests/PlayMode/Scenes/` und werden nicht in die Build Settings aufgenommen.
6. **Benennung:** `<Verhalten>_<Bedingung>` oder Satzform (`DoorStaysClosedWithoutValidKey`). Eine Assertion-Idee pro Test.
7. **Keine Tests deaktivieren**, um grün zu werden. Bekannte Fehler: Issue + Test bleibt rot oder bekommt `[Ignore("#<issue>")]` mit Issue-Nummer.
8. **Ungeprüft kennzeichnen:** Was nur im Editor oder auf dem MacBook Neo prüfbar ist, steht im PR als ungeprüft und bekommt ein `human-required`-Issue.

## 3. Benchmark (Q-03)

- Szenarien BM-01…BM-08 laut PERFORMANCE_REQUIREMENTS §10.1; Bewertung §10.2 in `BenchmarkEvaluator` (Median aus 3 Läufen, Speicher-Peak und Max-Frame als Maximum). Verdikt `Incomplete`, wenn weniger als 3 gültige Läufe oder verkürzte Zeiten – nie `Pass`.
- Metriken ausschließlich über `IPerformanceMonitor` (rendering-performance, R-04); Statistik mit der gemeinsamen `HollowBelow.Core.Diagnostics.FrameTimeStatistics` (ADR-028). Fehlt der Dienst, bricht der Runner mit Exit-Code 2 ab.
- Zonen über `ILevelStreamingService`, Kamerapfad über Spawn-Points `spawn.bench_bm<NN>_p<MM>` (`ISpawnPointRegistry`), Eingaben gesperrt über `IPlayerInputLock`, Tier über `IQualityService` (Auto-Qualität während der Messung aus).
- Budget: keine Allokation während der Messung (vorallozierte Puffer, CSV/JSON erst nach dem Lauf); Ziel ≤ 0,3 ms/Frame – **nicht gemessen**, da kein Unity-Lauf.
- Ausgabe: `<out>/<id>_<utc>.json` (THB-BENCH v1) und je Lauf eine THB-PERF-v1-CSV. Anleitung für das MacBook Neo: `docs/qa/PERFORMANCE_TEST_PLAN.md`.

## 4. Langzeittest

`-thb-soak 10|20|30` rotiert die Zonen BM-01…05, protokolliert jeden Frame (`PerfRecorder`) und endet mit `soak_end`. Auswertung mit `Tools/qa/perf_analyze.py --tier <min>` (kurze oder abgebrochene Läufe: nie `PASS`).

## 5. Offene Abhängigkeiten

| Benötigt | Von | Issue |
|---|---|---|
| `IPerformanceMonitor`-Implementierung (R-04) | rendering-performance | #16 |
| `ILevelStreamingService`, Zonen, Spawn-Points `bench.*` | world-environment | siehe QA_REPORT |
| Unity-CI mit Lizenz (H-03) | Mensch | #10 |
