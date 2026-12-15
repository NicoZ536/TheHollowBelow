# QA_REPORT – THE HOLLOW BELOW

Owner: Session 6 (QA & Integration). Neueste Zyklen oben. Prozess: `docs/qa/INTEGRATION_PROCESS.md`, Testplan: `docs/qa/TEST_PLAN.md`, Performance: `docs/qa/PERFORMANCE_TEST_PLAN.md`, Build/CI: `docs/qa/BUILD_AND_CI.md`.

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
