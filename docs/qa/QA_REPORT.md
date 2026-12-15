# QA_REPORT – THE HOLLOW BELOW

Owner: Session 6 (QA & Integration). Neueste Zyklen oben. Prozess: `docs/qa/INTEGRATION_PROCESS.md`, Testplan: `docs/qa/TEST_PLAN.md`, Performance: `docs/qa/PERFORMANCE_TEST_PLAN.md`, Build/CI: `docs/qa/BUILD_AND_CI.md`.

---

## Integrationszyklus 8 – 2026-12-15 22:18 UTC (Abschluss M0-QA)

Bericht: [`cycles/2026-12-15T2218Z.md`](cycles/2026-12-15T2218Z.md). **Alle CI- und QA-Prüfungen grün** auf main + QA: meta, asmdefs, layout, ownership 0, `run_harnesses.py` **8/8 mit 719 Tests** (Gameplay/AI 134 + Contract-Parität 9, Rendering 110, Story/Audio 144, UI 6, World 62, QA 127, Core/Contracts 127), QA-Integrations-Check 0, Unity-Compile-Check grün – lokal und in GitHub (PR #106: `qa-static`, Struktur, Harnesses grün; Unity-Jobs mangels Lizenz sichtbar übersprungen).

Seit Zyklus 7:
- #104 (Audio-NaN) behoben durch PR #105, nachgetestet, geschlossen. #103 (Rendering R-09) gemergt.
- PR #106 (`agent/qa-integration` → main) eröffnet.
- Q-01 `GameTestHost` + Q-05 `BootIntegrationTests` (Dienstkatalog §5.3, Speichern/Laden über alle Systeme, Story-Trigger → Sequenz → Kapitel, Neustart) – PlayMode, gegen UnityEngine-Referenzen kompiliert, **nicht im Editor ausgeführt**.
- Q-04 `CiBuild`: Profile Development/Release, Mono/IL2CPP, Architektur, Versionsstempel, `build_report.json`, Menü + Batchmode – nur gegen Editor-Stubs kompiliert.
- Q-06 Abnahme-Checklisten M0/Barrierefreiheit/Performance in `docs/systems/qa.md` §6.
- BM-07 lauffähig über `StoryTriggerActivated` + Zurücksetzen des Played-Flags (#84 wartet auf Bestätigung der Flag-Benennung durch story-audio).
- CI-Korrekturen: Unity-Compile-Check im Runner (nupkg ohne Dateirechte entpackt → `chmod`; .NET-8-SDK fixiert), QA-Schichtregel für `Core.Editor` an ARCHITECTURE angeglichen.

### Endstand QA-Auftrag

| Auftragsteil | Stand |
|---|---|
| 1/2 Integration & PR-Prüfung | 8 Zyklen, Befunde #56–#60, #79, #80, #84, #94, #104 an die Owner; alle außer #84 erledigt und nachgetestet |
| 3 Automatisierte Tests inkl. Fehlerfälle | Domain-Ebene vollständig für die genannten Fehlerfälle (Save, Tür, KI, Event, Inventar, Audio, Grafik, Benchmark); Unity-Ebene geschrieben, **ungeprüft** |
| 4 Performance-Validierung | Testplan, Runner (BM-01…08), Analyzer mit Schwellwerten §10.2 – **keine Messung**, Hardware nötig |
| 5 Langzeittest 10/20/30 min | Soak-Runner, Stufenregel, Thermik-Logger – **keine Messung** |
| 6 Benchmark-System prüfen | Kalibrierung per Akzeptanztests geprüft (ehrlich, reduziert weiter, „Ziel unerreichbar“) |
| 7 Build-System | Workflows + `CiBuild`; **kein Build** (Unity-Lizenz-Secrets fehlen) |
| 8 Qualitätsbericht | dieser Bericht + `cycles/` |

**Das Spiel ist weiterhin nicht nachweislich startbar.** Es fehlen: Unity-Editor-Lauf (Kompilierung, EditMode/PlayMode), Szenen (Greybox-Generator, #75), Player-Build (Lizenz-Secrets, `docs/qa/BUILD_AND_CI.md` §2) und alle Messungen auf dem MacBook Neo.

---

## Integrationszyklus 7 – 2026-12-15 15:55 UTC

Bericht: [`cycles/2026-12-15T1544Z.md`](cycles/2026-12-15T1544Z.md). Keine neuen Commits auf main seit Zyklus 6; offen: rendering-PR #103 (Zyklus 6 grün).

Neue QA-Fehlerfalltests (20): Inventar 9/9 grün, Grafikoptionen 4/4 grün (Klemmen mit Warnung, NaN/Infinity, idempotent, beliebige Nutzeroptionen gültig), Audio-Cues 4/7 – **3 rot: `CueManifest.Parse` akzeptiert `NaN`/`Infinity` als Distanz und Lautstärke (Bug #104, story-audio)**. Die Tests bleiben bewusst rot, bis die Korrektur auf main ist; dadurch ist `run_harnesses.py` auf dem Kandidaten **rot** (QA.Tests: 3 von 127 fehlgeschlagen). Alle anderen Harnesses grün.

---

## Integrationszyklus 6 – 2026-12-15 15:10 UTC

Bericht: [`cycles/2026-12-15T1509Z.md`](cycles/2026-12-15T1509Z.md). Alle CI- und QA-Prüfungen grün auf main + QA (main inkl. Contracts 0.5.0, ADR-031; rendering @ aa78b1c ebenfalls grün).

Neu: **29 QA-Fehlerfalltests** gegen die gelieferten Systeme (Auftrag §3), alle grün:
- Speicherstand beschädigt (`SaveFaultTests`, 14): alle Kopien kaputt → kontrollierter Fehlschlag mit Grund, laufender Spielstand bleibt; nur Primärkopie kaputt → Backup; Teilnehmer wirft → andere werden geladen; ungültige Slot-IDs abgewiesen.
- Tür ohne gültigen Schlüssel (`DoorFaultTests`, 6): bleibt zu und verschlossen, falscher Schlüssel wird nicht verbraucht, kein Absturz ohne Inventar, entsperrter Zustand übersteht Speichern/Laden.
- Gegner verliert Ziel (`EnemyAiFaultTests`, 4): Ziel verschwindet bei Levelwechsel → Gegner beruhigt sich ohne Exception und erkennt den Spieler nach Rückkehr wieder; unerreichbare letzte Position blockiert nicht.
- Levelwechsel während eines Events (`StoryEventFaultTests`, 5): Abbruch bei offener Wahl wendet keinen Zweig an, späte Wahl wirkungslos, Speichern mitten im Event verlustfrei.

Kein Fehler in den Systemen gefunden. Einschränkung: alles auf Domain-Ebene (engine-frei); die Unity-Laufzeitschicht (Trigger, Szenenwechsel, NavMesh) ist ungeprüft.

---

## Integrationszyklus 5 – 2026-12-15 14:28 UTC

Bericht: [`cycles/2026-12-15T1428Z.md`](cycles/2026-12-15T1428Z.md). **Erstmals alle CI- und QA-Prüfungen auf dem Gesamtstand grün** (main + QA): meta, asmdefs, layout, ownership 0, `run_harnesses.py` 7/7 mit 564 Tests (Gameplay/AI 123 + Contract-Parität 6, Rendering 78, Story/Audio 120, World 53, QA 78, Core/Contracts 106), QA-Integrations-Check 0, Unity-Compile-Check (UnityEngine-2021.3-Referenzen) OK.

Alle Feature-Branches (rendering, story-audio, world, gameplay-ai) sind über PRs #90, #91 u. a. auf `main`. Geschlossen nach Nachtest: #57 (Benchmark-Anforderungen Rendering erfüllt), #79, #80. Offen: #84 (BM-07 Story-Trigger).

Neue QA-Akzeptanztests gegen das Kalibrierungs-System: weitere Reduktion nach fehlgeschlagener Validierung auf dem Neo (`ValidationPlan`), ehrliches Signal „Ziel unerreichbar“ inklusive Erholung, Neo-Reserve = Planungsziel 25 ms. Ein bestehender QA-Test (40 FPS auf Neo) war gegen die Spezifikation zu großzügig und wurde auf das Planungsziel (≤ 25 ms P95) korrigiert.

**Was weiterhin nicht geprüft ist:** Kompilierung im Unity-Editor 6.3, EditMode/PlayMode-Tests, Player-Builds (keine Lizenz-Secrets), jede Messung auf dem MacBook Neo, Szenen (werden laut world-environment erst im Editor per Greybox-Generator erzeugt, #75 human-required). **Das Spiel ist damit weiterhin nicht nachweislich startbar.**

---

## Integrationszyklus 4 – 2026-12-15 14:05 UTC

Vollständiger Bericht (Q-07, Prüfungen wie CI): [`cycles/2026-12-15T1405Z.md`](cycles/2026-12-15T1405Z.md). **Spiel weiterhin nicht startbar**, kein Unity-Lauf.

| Branch | Ergebnis (Merge mit main, wie PR-CI) | Issue |
|---|---|---|
| `agent/qa-integration` | alle CI-Prüfungen grün (meta, asmdefs, layout, ownership 0, Harness) | – |
| `agent/gameplay-ai` @ 8f70b07 | verwaiste `Gameplay/Runtime/Puzzles.meta`; Rest grün, 115 Tests | #79 |
| `agent/rendering-performance` @ 5dc25da | meta, asmdefs, layout, ownership rot (zweite Wurzel, doppelte Assembly) | #51, #57 |
| `agent/story-audio` @ 498c2bd | `run_harnesses`: Story/Audio-Tests ohne Harness | #59 |
| `agent/world-environment` @ ba6c73b | `run_harnesses`: World-Tests ohne Harness | #80 |

Umgesetzt aus Lead-Koordination (PR #74, ADR-028): gemeinsame `Core.Diagnostics.FrameTimeStatistics` statt QA-Kopie; BM-07/BM-08 in `BenchmarkCriteria`, `perf_thresholds.json`, Runner (BM-07/08 nur mit Szenario-Asset, sonst klarer Abbruch); Zonen über `Contracts.Ids.ZoneIds`; Kamerapfade `spawn.bench_bm<NN>_p<MM>`. #56 (Lead) behoben, Ownership-Check auf dem QA-Branch jetzt 0 Verstöße.

---

## Integrationszyklus 3 – 2026-12-15 14:00 UTC

**Spiel weiterhin nicht startbar** (keine Szene, kein Build, kein Unity-Lauf).

| Branch | Commit | Merge | Prüfung | Ergebnis |
|---|---|---|---|---|
| `main` | 51d487a | in QA gemergt | – | PR #50 (alle Session-Harnesses in CI) |
| `agent/gameplay-ai` | a97df6e | konfliktfrei | meta/asmdef/Besitz 0 Befunde; Harness **114/114** | #58 nachgetestet und geschlossen |
| `agent/story-audio` | 5961c24 | konfliktfrei | meta/asmdef/Besitz 0 Befunde | Tests weiterhin ohne CI-Harness (#59 offen) |
| `agent/rendering-performance` | 67fdb5e | konfliktfrei | 74× `.meta` fehlt, doppelte Assembly `HollowBelow.Rendering`, 61 Dateien außerhalb des Besitzes; Harness 58/58, QA-Akzeptanz 11/11 | **Blocker**; neu: eigener Benchmark-Runner mit Soak überschneidet sich mit Q-03 (#57, Kommentar) |
| `agent/world-environment` | = main | – | – | keine Arbeit gepusht |

`run_harnesses.py` auf dem Kandidaten: 4/4 grün (GameplayAI 114, QA 69 + 1 übersprungen, Core/Contracts 87, Rendering 58).

Neu in QA:
- `Tools/qa/unity_compile_check`: Unity-seitiger QA-Code + Core + Contracts gegen **UnityEngine-2021.3-Referenzassemblies** (NuGet) kompiliert – OK, einzige Lücke `Resolution.refreshRateRatio` (Unity-6-API, erwartet). Negativprobe (eingeschleuster Fehler) schlägt korrekt fehl. Nicht abgedeckt: UnityEditor-Code (`CiBuild`, EditMode-Tests) und Abweichungen zwischen 2021.3 und 6.3. Läuft jetzt in `qa-static`.
- Korrektur eigener Fehler: Commit 88a6baa hatte durch ein Suchen/Ersetzen `docs/AGENT_PROTOCOL.md` und `docs/INTEGRATION_LOG.md` (Lead-Dateien) verändert. Beide auf den Stand von `main` zurückgesetzt.

---

## Integrationszyklus 2 – 2026-12-15 13:50 UTC

### Gesamtbewertung

**Das Spiel ist weiterhin nicht startbar.** Die Projektbasis (Foundation, PR #49: Unity 6.3-Projekt, Core, Contracts 0.1.0, CI, Dokumente) ist auf `main`; es gibt aber noch keine Szene, keinen Player-Build und keinen Unity-Lauf. Alle Ergebnisse unten stammen aus .NET-Harnesses und statischen Prüfungen – **nichts davon wurde im Unity-Editor oder auf dem MacBook Neo ausgeführt.**

### Geprüfte Stände (Kandidat = `agent/qa-integration` + alle `agent/*`)

| Branch | Commit | Merge | Stand gegenüber main | Ergebnis |
|---|---|---|---|---|
| `agent/qa-integration` | 88a6baa+ | Basis | main gemergt | Prüfungen grün bis auf #56 |
| `agent/lead-architecture` | 51d487a | konfliktfrei | aktuell | Harness-Umbau `efcca4c` (s. INT-2-04) |
| `agent/rendering-performance` | 68194dc | konfliktfrei | 7 Commits hinter main | **Blocker** (INT-2-01) |
| `agent/gameplay-ai` | f7e93dd | konfliktfrei | 7 Commits hinter main | **Blocker** (INT-2-02) |
| `agent/story-audio` | 87a6831 | konfliktfrei | 3 Commits hinter main | Struktur korrekt; Tests ohne CI (INT-2-03) |
| `agent/world-environment` | = main | – | – | noch keine eigene Arbeit |

### Erfolgreiche Tests (Kandidat)

| Suite | Ergebnis |
|---|---|
| `Tools/ci/run_harnesses.py` (4 Projekte: Gameplay/AI, QA, Core/Contracts, Rendering) | 4/4 grün – QA 69 (+1 übersprungen), Core/Contracts 87, Rendering 58, Gameplay/AI grün |
| QA-Behelfslauf Story/Audio-Domain-Tests (nicht in CI) | 96/96 grün |
| QA-Akzeptanztests Benchmark (Rendering) | 11/11 grün |
| QA-Konsistenz Python-Schwellwerte ↔ C#-Kriterien ↔ `FrameBudget`-Contract | 8/8 grün |
| QA-Werkzeuge (Python) | 55/55 grün |
| `unity_meta.py check`, `check_repo.py asmdefs` (QA-Branch) | 0 Fehler |
| QA-Runtime-Code: Stub-Kompilierung (C#-Ebene) gegen Core + Contracts | übersetzt; **echte Unity-API ungeprüft** |
| GitHub `qa-static` @ 88a6baa | grün |

### Fehlgeschlagene Prüfungen

| Prüfung | Befund |
|---|---|
| `qa_integration_check.py` auf Kandidat | 130 Fehler: 128× fehlende `.meta` (Rendering 58, Gameplay 48, AI 22), 1× doppelter Assembly-Name `HollowBelow.Rendering`, 1× fehlende `Assets/HollowBelow.meta`; Warnungen: 3 AI-Testdateien ohne asmdef, paralleler Einstellungsdienst Rendering |
| `check_repo.py ownership` (QA-Branch) | 1 Verstoß: `Assets/_Project/QA.meta` → Issue #56 an Lead |

### Nicht ausgeführt

| Was | Grund |
|---|---|
| Unity-Kompilierung, EditMode-/PlayMode-Tests, Player-Builds | keine Unity-Lizenz-Secrets in GitHub (Mensch-Aufgabe H-03 / #10); kein Editor in Cloud-Sessions. `unity-ci` @ 88a6baa: Preflight grün, `tests`/`build` **übersprungen** (seit diesem Zyklus zusätzlich Warnung „Unity CI not executed“) |
| Benchmarks BM-01…06, Langzeit 10/20/30 min | keine Szenen/Zonen, kein `IPerformanceMonitor` (R-04), kein Build, keine Hardware |

### Integrationsprobleme (Issues an die Owner)

| ID | Grad | Owner | Befund | Issue |
|---|---|---|---|---|
| INT-2-01 | Blocker | rendering | zweite Wurzel `Assets/HollowBelow/`; doppelter Assembly-Name `HollowBelow.Rendering` → Unity-Compile-Fehler nach Merge; 58 `.meta` fehlen; Persistenz über PlayerPrefs statt `ISettingsService`; keine `IQualityService`/`IPerformanceMonitor`-Implementierung; Benchmark: Signal „Ziel unerreichbar“ und Neo-Reduktion nach fehlgeschlagener Validierung fehlen | #51 (Lead), #57 (QA) |
| INT-2-02 | Blocker | gameplay-ai | `Gameplay/Tests/Domain` und `AI/Tests/Domain` ohne Test-asmdef → Compile-Fehler in Assembly-CSharp; 70 `.meta` fehlen; Checkpoints parallel zu `ISaveService` | #53 (Lead), #58 (QA) |
| INT-2-03 | Hoch | story-audio / lead | 96 Domain-Tests laufen in keiner CI (kein Harness-Projekt seit `efcca4c`) | #59 |
| INT-2-04 | Hoch | qa (erledigt) | QA-Domain-Tests liefen nach `efcca4c` ebenfalls nirgends mehr → in `Tools/DotNetHarness/QA.Tests` aufgenommen | – |
| INT-2-05 | Mittel | lead / world | PERFORMANCE_REQUIREMENTS §10.1 deckt Auftrag E (Story-Sequenz) und A (nur Taschenlampe) nicht ab; Kamerapfad-Spawn-Points für Benchmarks fehlen | #60 |
| INT-2-06 | Mittel | lead | Ownership-Check lehnt `Assets/_Project/QA.meta` ab | #56 |
| INT-1-01…03 | Blocker | rendering | aus Zyklus 1, weiterhin offen (jetzt Teil von #51/#57) | – |
| INT-1-05 | – | – | Workflow-Doppelung geklärt: Lead hat seine `unity-ci.yml` entfernt; QA besitzt `unity-ci.yml`, `qa-*.yml` | erledigt |

### Status je System (nach `docs/qa/INTEGRATION_PROCESS.md` §3)

| System | Zustand |
|---|---|
| Core (EventBus, Services, Save, Settings, GameState, Tick) | getestet (Harness) – Lead-Tests; QA-Fehlerfalltests (beschädigter Speicherstand, Levelwechsel während Event) **noch nicht geschrieben** |
| Contracts 0.1.0 + Fakes | getestet (Harness) |
| Player Controller, Interaktion, Inventar | implementiert auf `agent/gameplay-ai`, nicht auf Foundation angeglichen, Contracts noch nicht implementiert – ungeprüft in Unity |
| Gegner-KI | wie oben |
| Story-Events, Audio-Trigger | Domain implementiert, Tests grün (nur QA-Behelfslauf), nicht auf main |
| Welt/Level, Scene Loading, Zonen | fehlt |
| Grafikprofile, adaptive Qualität, Benchmark-Empfehlung | getestet (Harness), Struktur-Blocker, Contracts nicht implementiert |
| QA-Benchmark (Q-03) | Domain getestet (Harness); Runner ungeprüft in Unity; abhängig von R-04 |
| QA-Langzeittest | Domain getestet; Runner ungeprüft in Unity; abhängig von Zonen |

### Build- und Plattformstatus

Unverändert: **kein Build, keine Plattform getestet.** `unity-ci` ist bereit, wartet auf Lizenz-Secrets.

### Nächste QA-Schritte

1. Nachtest von #51/#53/#57/#58 nach Korrektur-Pushes.
2. Fehlerfalltests gegen Core (Save: beschädigter Stand/Backup/Abbruch beim Schreiben; EventBus: Handler-Exception, Abmelden während Publish) im QA-Harness.
3. Fehlerfalltests gegen Gameplay/AI/Story, sobald die Contracts implementiert sind.
4. Q-01: Beispiel-PlayMode-Test mit Boot/Shutdown und Fake-Austausch; Q-04: macOS-Build-Profile (IL2CPP/Development/Release, Versionsstempel).

---

## Integrationszyklus 1 – 2026-12-15 13:30 UTC

### Gesamtbewertung

**Das Spiel ist nicht startbar und nicht spielbar.** Es existiert noch kein Unity-Projekt auf `origin` (kein `ProjectSettings/`, kein `Packages/manifest.json`, keine Szene). Von fünf Feature-Sessions hat eine (Graphics) einen ersten Stand gepusht; Lead Architecture, Gameplay/KI, Welt/Level und Story/Audio haben noch nichts gepusht. Projekt-Dokumente (`PROJECT_BIBLE.md`, `ARCHITECTURE.md`, `AGENT_PROTOCOL.md`, `TASK_BOARD.md`, `DECISIONS.md`, `INTEGRATION_LOG.md`, `PERFORMANCE_REQUIREMENTS.md`) existieren auf `origin` noch nicht; QA arbeitet bis dahin mit den Vorgaben aus dem Projektauftrag und markiert abhängige Werte als vorläufig.

### Geprüfte Stände

| Branch | Commit | Ergebnis |
|---|---|---|
| `agent/qa-integration` (QA) | siehe Branch | statische Checks grün bis auf erwartete Lücken (fehlende Projekt-Basis von Session 1) |
| `agent/rendering-performance` (Graphics) | `550aceb` | mergt konfliktfrei; 56/56 eigene Tests grün; 11/11 QA-Akzeptanztests grün; **3 Blocker** (s. u.) |
| Lead Architecture, Gameplay/KI, Welt/Level, Story/Audio | – | nichts gepusht |

### Erfolgreiche Tests

| Suite | Ebene | Ergebnis |
|---|---|---|
| QA-Werkzeuge (`Tools/qa/tests`) | Python | 50/50 grün (Perf-Analyzer 31, Integrations-Check 19) |
| QA-C#-Kern (`Tools/DotNetHarness/QA.Tests`, nur QA-Branch) | .NET 8 / NUnit | 29/29 grün, 1 übersprungen (Gegenprobe läuft nur mit `THB_QA_ARTIFACTS`, in CI aktiv) |
| QA-C#-Kern + Akzeptanztests auf Kandidat QA+Rendering | .NET 8 / NUnit | 40/40 grün, 1 übersprungen |
| Rendering-Core (`Tools/RenderingCoreTests`, Graphics) | .NET 8 / NUnit | 56/56 grün |
| C#-Log → Python-Analyzer Gegenprobe | .NET + Python | grün (40,0 FPS, Ladezeit 3,00 s, 0 Hänger – wie erwartet) |
| GitHub-Workflows (`actionlint`) | statisch | keine Befunde |

### Fehlgeschlagene Tests

| Suite | Befund |
|---|---|
| Integrations-Check auf Kandidat QA+Rendering | 28 Fehler: 26× `META-MISSING` (Rendering), 1× `META-MISSING` `Assets/_Project` (kommt mit Session 1), 1× `PROJECT-VERSION` fehlt (kommt mit Session 1) |

### Nicht ausgeführt (kein Ergebnis, kein Bestehen)

| Was | Grund |
|---|---|
| Unity-Kompilierung, EditMode-/PlayMode-Tests | kein Unity-Projekt auf `origin`; in dieser Cloud-Umgebung kein Unity-Editor; in GitHub Actions keine Lizenz-Secrets hinterlegt |
| Player-Builds macOS / Windows | wie oben |
| Alle Performance-Messungen (Szenen A–E, Langzeit 10/20/30 min) | keine Szenen, kein Build, keine Hardware in dieser Umgebung |
| Unity-seitiger QA-Code (`PerfRecorder`, `SoakRunner`, `CiBuild`, EditMode-/PlayMode-Tests) | **nie kompiliert** – geschrieben gegen die Unity-6-API, muss beim ersten Unity-Lauf verifiziert werden |

### Integrationsprobleme

| ID | Grad | Branch | Befund | Zuständig | Status |
|---|---|---|---|---|---|
| INT-1-01 | Blocker | rendering-performance | Code liegt unter `Assets/HollowBelow/Rendering/`, Architektur von Session 1 sieht `Assets/_Project/<Bereich>/` vor (Ordner `Assets/_Project/Rendering` ist dort angelegt) → zwei Projektwurzeln | Graphics + Session 1 | gemeldet 13:27 |
| INT-1-02 | Blocker | rendering-performance | 26 fehlende `.meta`-Dateien → GUIDs würden je Rechner neu vergeben, Referenzen brechen zwischen Branches | Graphics | gemeldet 13:27 |
| INT-1-03 | Blocker | rendering-performance | `Tools/RenderingCoreTests/*.csproj` außerhalb `Tools/DotNetHarness/`: Session 1s `.gitignore` ignoriert `*.csproj` außerhalb davon → neue Projektdateien würden nach dem Merge still ignoriert | Graphics | gemeldet 13:27 |
| INT-1-04 | Mittel | rendering ↔ QA | Zwei `FrameStatistics`-Klassen (Rendering.Core, QA.Perf). Bewusst: QA misst unabhängig vom zu prüfenden System. Definitionen (1 %-Low = Mittel der langsamsten ⌊1 %⌋ Frames, lineare Perzentile) angeglichen und per Akzeptanztest BM-9 abgesichert. | QA | erledigt |
| INT-1-05 | Info | QA | Session 1 plant ebenfalls `.github/workflows/`; Abstimmung angefragt, um doppelte Workflows zu vermeiden | QA + Session 1 | angefragt 13:15 |
| INT-1-06 | Info | alle | `Assets/_Project/QA.meta` und QA-Unterordner-`.meta` von QA erzeugt; `Assets/_Project.meta` bewusst nicht, um Add/Add-Konflikte mit Session 1 zu vermeiden | QA | – |

### Bekannte Bugs

| ID | System | Beschreibung | Status |
|---|---|---|---|
| – | – | Ohne lauffähiges Projekt keine Laufzeit-Bugs feststellbar | – |

### Offene Anforderungen (nicht fertig, nicht als fertig zu werten)

| System | Zustand | Was fehlt |
|---|---|---|
| Core (Save, Settings, Events, Services, Flow) | fehlt auf `origin` | Push von Session 1 |
| Contracts | fehlt auf `origin` | Push von Session 1 |
| Player Controller, Interaktion, Inventar, Gegner-KI | fehlt | Push Gameplay/KI |
| Level, Scene Loading, Bench-Szenen A–E | fehlt | Push Welt/Level |
| Eventsystem (Story), Audio-Trigger | fehlt | Push Story/Audio |
| Grafikprofile, adaptive Qualität, Benchmark-Logik | getestet (Harness) | Unity-Anbindung, Persistenz, UI |
| Benchmark-Ablauf | fehlt | Unity-Runner, Validierungsablauf, weitere Reduktion nach fehlgeschlagener Validierung (Neo: `fallbackOrder` leer), öffentliches Signal „Ziel unerreichbar“ |
| QA-Messwerkzeuge | getestet (Harness/Python), Unity-Teil ungeprüft in Unity | Unity-Lauf |

### Performanceprobleme

Keine Messdaten. Es liegt **kein** Performance-Ergebnis vor – weder kurz noch Langzeit.

### Build-Status

| Workflow | Status |
|---|---|
| `qa-static` | auf `agent/qa-integration` eingerichtet; Ergebnis des ersten GitHub-Laufs siehe Actions-Tab |
| `unity-ci` | Jobs werden übersprungen (kein Unity-Projekt, keine Lizenz-Secrets) → **kein Build-Status** |

### Plattformstatus

| Plattform | Status |
|---|---|
| macOS Apple Silicon | kein Build. Pipeline vorbereitet (Mono-Build mit arm64-Prüfung); IL2CPP/Signierung/Notarisierung brauchen einen Mac-Host |
| Windows x64 | kein Build. Pipeline vorbereitet (Mono-Build mit x86-64-Prüfung) |
| MacBook Neo (Referenz) | nicht getestet |

### Offene Aufgaben QA (nächster Zyklus)

1. Nach Push von Session 1: Core/Contracts in den Harness aufnehmen, Akzeptanz- und Fehlerfalltests für Save (beschädigter Speicherstand), Events (Levelwechsel während Event), Settings, Scene Loading schreiben; `qa_rules.json` mit der Assembly-Liste aus `ARCHITECTURE.md` abgleichen; Schwellwerte aus `PERFORMANCE_REQUIREMENTS.md` in `perf_thresholds.json` übernehmen.
2. Graphics-Korrekturen INT-1-01…03 nachtesten.
3. Gameplay/KI, Welt/Level, Story/Audio reviewen, sobald gepusht.
4. Unity-Lizenz-Secrets: durch den Projektinhaber einzurichten (`docs/qa/BUILD_AND_CI.md` §2), sonst bleibt jeder Unity-Status „nicht ausgeführt“.
