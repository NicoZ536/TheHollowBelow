# System: QA – Testinfrastruktur, Benchmark, Build (Owner: `qa-integration`)

Stand: 2026-12-15. Status je Teil: **getestet (Harness)** = läuft in `dotnet test` ohne Unity; **ungeprüft in Unity** = gegen die Unity-6-API geschrieben, per Stub-Kompilierung auf C#-Ebene geprüft, aber nie im Editor ausgeführt.

## 1. Assemblies

| Assembly | Ordner | Engine | Inhalt | Status |
|---|---|---|---|---|
| `HollowBelow.QA.Domain` | `QA/Domain` | nein | `PerfLogWriter` (THB-PERF v1), `SoakPlan`/`SoakSession`, `BenchmarkCriteria`/`BenchmarkRunAccumulator`/`BenchmarkEvaluator` (§10.1/§10.2) | getestet (Harness) |
| `HollowBelow.QA.Tests.Domain` | `QA/Tests/Domain` | Editor | NUnit-Tests der Domain (laufen im gemeinsamen Harness `Tools/DotNetHarness/Tests` und als EditMode-Tests) | grün im Harness |
| `HollowBelow.QA.Runtime` | `QA/Runtime` | ja | `BenchmarkRunner` (CLI `-benchmark`), `BenchmarkScenario` (SO), `PerfRecorder`, `SoakRunner` (CLI `-thb-soak`). Define-Constraint `UNITY_EDITOR \|\| DEVELOPMENT_BUILD \|\| THB_QA` – nicht in Release-Builds ohne `THB_QA` | ungeprüft in Unity |
| `HollowBelow.QA.Editor` | `QA/Editor` | Editor | `CiBuild` (Q-04: Profile Development/Release, Mono/IL2CPP, Versionsstempel, `build_report.json`, Menü + Batchmode) | ungeprüft in Unity (nur gegen Editor-Stubs kompiliert) |
| `HollowBelow.QA.Tests.EditMode` | `QA/Tests/EditMode` | Editor | Projekt-Integrität: Build-Szenen, fehlende Skripte, Render-Pipeline je Quality-Level, Frame Timing Stats | ungeprüft in Unity |
| `HollowBelow.QA.Tests.PlayMode` | `QA/Tests/PlayMode` | ja | Q-01 `GameTestHost` (Boot/Shutdown, Fake-Austausch); Q-05 `BootIntegrationTests` (Dienst-Katalog §5.3 vollständig, Speichern/Laden über alle Systeme, Story-Trigger→Sequenz→Kapitel, Neustart nach Shutdown); PerfRecorder-Test | gegen UnityEngine-Referenzen kompiliert, ungeprüft in Unity |

Außerhalb von `Assets/`: `Tools/qa/` (Python: Integrations-Check, Perf-Analyzer, Integrationszyklus, Thermik-Logger), `Tools/DotNetHarness/QA.Tests` (sessionsübergreifende Akzeptanztests, z. B. gegen das Benchmark-System von rendering-performance), `.github/workflows/qa-static.yml`, `unity-ci.yml`, `docs/qa/`.

## 2. Teststandards (Q-01)

1. **Domain zuerst:** Regeln und Berechnungen gehören nach `<Area>/Domain` (engine-frei, nur `HollowBelow.Core`) und werden mit NUnit in `<Area>/Tests/Domain` getestet. Diese Tests laufen ohne Unity im Harness (`dotnet test Tools/DotNetHarness/Tests/HollowBelow.Pure.Tests.csproj`) und in Unity als EditMode-Tests.
2. **Fehlerfälle sind Pflicht:** je öffentlicher Operation mindestens ein Test für ungültige Eingabe, fehlende Abhängigkeit, Abbruch/Timeout. Beispiele: Tür ohne gültigen Schlüssel, beschädigter Speicherstand, Gegner verliert Ziel, Levelwechsel während Event, Grafikoption außerhalb des Bereichs.
3. **Fakes statt Unity:** Abhängigkeiten über Contracts; in Tests die Fakes aus `HollowBelow.Contracts.Testing` (`FakeInventory`, `FakePerformanceMonitor`, `FakeLevelStreaming`, …). Keine eigenen Ersatz-Fakes für Contracts bauen.
4. **Zeit und Zufall injizieren:** keine `Time.time`/`Random` in Domain-Code; Zeitpunkt als Parameter, Seeds explizit. Tests sind deterministisch und brauchen kein `WaitForSeconds`.
5. **PlayMode nur für Engine-Verhalten** (Physik, Szenen, Komponenten-Lebenszyklus). Boot/Shutdown und Fake-Austausch über `GameTestHost` (`QA/Tests/PlayMode/Support`): `[SetUp] GameTestHost.Boot()`, `[TearDown] GameTestHost.Shutdown()`, `using (GameTestHost.Replace<IFoo>(new FakeFoo())) { … }` – Beispiel `BootIntegrationTests.ContractCanBeReplacedByFakeAndRestored`. Testszenen heißen `QA_Test_<Thema>.unity`, liegen unter `Assets/_Project/QA/Tests/PlayMode/Scenes/` und werden nicht in die Build Settings aufgenommen.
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

## 6. Abnahme-Checklisten (Q-06)

Status: ✅ nachgewiesen · 🟡 teilweise / nur Harness · ⛔ offen · 👤 Mensch nötig. Nachweise stehen in `docs/qa/QA_REPORT.md` und `docs/qa/cycles/`.

### 6.1 M0 Foundation (PROJECT_BIBLE §Meilensteine)

Kriterium laut Bible: „Projekt öffnet ohne Fehler in Unity 6.3; Testszene: Spieler läuft, interagiert, wird von einem Gegner gehört; alle Tests grün.“

| # | Prüfpunkt | Nachweis | Status |
|---|---|---|---|
| M0-1 | Repo-Regeln: `unity_meta.py check`, `check_repo.py asmdefs/layout/ownership` ohne Fehler auf `main` | `integration_cycle.sh` | ✅ |
| M0-2 | Alle .NET-Harnesses grün (`run_harnesses.py`) | `integration_cycle.sh` | ✅ 8/8, 719 Tests (Zyklus 8) |
| M0-3 | Unity-6.3-Projekt öffnet ohne Fehler/Warnungen in der Konsole | Editor-Lauf | 👤 |
| M0-4 | Alle Assemblies kompilieren im Editor (inkl. Tests) | Editor / `unity-ci` | 👤 / ⛔ Lizenz |
| M0-5 | EditMode- und PlayMode-Tests grün (u. a. `BootIntegrationTests`, `ProjectIntegrityTests`) | Test Runner / `unity-ci` | 👤 / ⛔ |
| M0-6 | Boot: jeder Dienst aus ARCHITECTURE §5.3 registriert (`EveryCatalogServiceIsRegisteredAfterBoot`) | PlayMode | 🟡 statisch: alle Installer registrieren die Katalog-Dienste (inkl. `IEnemySpawnMarkers` seit W-11); Laufzeit 👤 |
| M0-7 | Speichern/Laden über alle registrierten Systeme ohne fehlgeschlagene Teilnehmer | PlayMode `SaveAndLoadSmokeAcrossAllRegisteredSystems` | 👤 |
| M0-8 | Testszene: Spieler läuft, interagiert (Tür/Item), ein Gegner hört ihn (Wahrnehmung → Zustand Investigate) | manuell im Editor, Greybox-Szene (#75) | 👤 |
| M0-9 | Fehlerfälle aus dem QA-Auftrag abgedeckt (Save, Tür, KI, Event, Inventar, Audio, Grafik) | QA-Harness | ✅ (Domain-Ebene) |
| M0-10 | Player-Build macOS arm64 startet bis ins Hauptmenü/die Testszene | `unity-ci` build + Gerät | ⛔ Lizenz / 👤 |

### 6.2 Barrierefreiheit (GAME_DESIGN_DOCUMENT §10)

Je Zeile: Option ist im Menü erreichbar, wird sofort wirksam, übersteht Neustart (`ISettingsService`), Standardwert laut GDD.

| # | Funktion | Setting-Key | Owner | Prüfung |
|---|---|---|---|---|
| A-1 | Untertitel an (Standard), Größe 0,75–2, Hintergrund, Sprechernamen | `a11y.subtitles_*`, `a11y.speaker_names` | story-audio | Untertitel bei jeder Sprachzeile; Größe/Opazität ändern sich live |
| A-2 | Geräusch-Untertitel mit Richtung; Kennzeichnung bei unzuverlässiger Kopplung | `a11y.sound_captions` | story-audio | jede gameplayrelevante SFX (Gegner, Türen) erzeugt Caption mit Richtung |
| A-3 | Mono-Audio, Dynamikumfang | `audio.mono`, `audio.dynamic_range` | story-audio | Stereo-Panning entfällt bei Mono; Lautheitsspitzen begrenzt |
| A-4 | Kamerawackeln-Skala, Head-Bob, Reduzierte Bewegung (erzwingt Motion Blur aus) | `a11y.camera_shake_scale`, `a11y.head_bob`, `a11y.reduce_motion`, `gfx.motion_blur` | gameplay-ai / rendering | Skala 0 → kein Wackeln; Reduce Motion → `gfx.motion_blur` wirkungslos |
| A-5 | Photosensitivität: weniger Blitz/Flackern, Warnhinweis beim Start | `a11y.reduce_flashing` | rendering, world, story | `FlickerDriver`, `TriggeredLightReaction` und Story-Blitze respektieren den Key; Warnhinweis erscheint vor dem ersten Gameplay |
| A-6 | Intensität der Wahrnehmungseffekte 0–1 | `a11y.distortion_intensity` | rendering | 0 → keine Verzerrung |
| A-7 | Farbfehlsichtigkeits-Modi | `a11y.color_blind_mode` | rendering | Hervorhebungen unterscheidbar in allen 3 Modi |
| A-8 | UI-Skalierung 0,8–1,5, kontrastreiche Prompts | `a11y.ui_scale`, `a11y.high_contrast_prompts` | rendering | keine abgeschnittenen Texte bei 1,5 |
| A-9 | Bildschirmleser in Menüs | `a11y.screen_reader_menus` | rendering | macOS VoiceOver liest Menüeinträge |
| A-10 | Halten→Umschalten, freie Tastenbelegung, Empfindlichkeit, Y-Invertierung | `ctrl.*` | gameplay-ai | jede Aktion umbelegbar, keine Doppelbelegung ohne Warnung |
| A-11 | FOV 60–100 | `gfx.field_of_view` | gameplay-ai | Werte außerhalb werden geklemmt |
| A-12 | Schwierigkeit jederzeit änderbar, „Story“-Modus | `game.difficulty` | gameplay-ai | Wechsel im Pausemenü wirkt sofort |
| A-13 | Überall pausierbar, keine Tastenhämmer-Sequenzen | – | alle | Pause während Cutscene, Verfolgung, Laden |

Automatisierbar (Domain-Tests je Owner): Bereichsgrenzen/Klemmen der Keys, Reduce-Motion-Vorrang vor `gfx.motion_blur`, Reduce-Flashing in `FlickerPattern`. Die übrigen Punkte erfordern einen manuellen Durchlauf (👤).

### 6.3 Performance (PERFORMANCE_REQUIREMENTS §2, §7, §9, §10)

| # | Prüfpunkt | Grenze | Werkzeug | Status |
|---|---|---|---|---|
| P-1 | BM-01, -02, -05, -08 Durchschnitt (Medium, Neo, ungebremst) | ≥ 40 FPS | `-benchmark` + `BenchmarkEvaluator` | 👤 |
| P-2 | BM-03, -04, -07 Durchschnitt | ≥ 33 FPS | dito | 👤 (BM-07 blockiert durch #84) |
| P-3 | P99-Frame-Zeit in allen Szenarien | ≤ 33,3 ms | dito | 👤 |
| P-4 | BM-06 Streaming: kein Frame > 50 ms | ≤ 50 ms | dito | 👤 |
| P-5 | Speicher-Peak (Footprint, Aktivitätsanzeige) | ≤ 3,0 GB | Aktivitätsanzeige + Report | 👤 |
| P-6 | GC-Allokation | Ø ≤ 1 KB/Frame, Ziel 0 | `IPerformanceMonitor` / Profiler | 👤 |
| P-7 | Langzeittest 10/20/30 min, Netzteil **und** Akku, ohne Einbruch unter 30 FPS im Lock | Stufenregel | `-thb-soak` + `perf_analyze.py --tier` + Thermik-Log | 👤 |
| P-8 | GPU-Zeit zu Testbeginn im 30-FPS-Lock | ≤ 25 ms | Metal Performance HUD / Instruments | 👤 |
| P-9 | Shader-Stalls: keine Hänger > 100 ms im zweiten Durchlauf | ≤ 2 | Perf-Log, Kalt/Warm-Vergleich | 👤 |
| P-10 | Ladezeit Start → Hauptmenü / Spielstand | ≤ 10 s / ≤ 15 s | Stoppuhr + Log-Marker | 👤 |
| P-11 | Kalibrierung empfiehlt ehrlich, reduziert bei < 30 FPS weiter, zeigt „Ziel unerreichbar“ | – | QA-Akzeptanztests | ✅ Domain, 👤 UI |
| P-12 | QA-Gegenmessung: Kalibrierungsprognose vs. 10-min-Soak | Abweichung ≤ 10 % | Soak + Benchmark-Report | 👤 |
