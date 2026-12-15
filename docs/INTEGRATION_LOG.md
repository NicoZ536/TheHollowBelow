# Integration Log

> Owner: `lead-architecture`. Chronologisch, neueste Einträge oben. Jeder Merge nach `main`, jede Integrationsstörung
> und jede Lead-Änderung an fremden Dateien wird hier festgehalten.
> Format: Datum – Ereignis – Branch/PR – Ergebnis – Prüfungen – offene Punkte.

## Verifikationsstand

| Bereich | Harness (.NET) | Unity-Compile | Unity-Tests | MacBook Neo |
|---------|----------------|---------------|-------------|-------------|
| Core/Runtime | ✅ kompiliert, 87 Tests grün (inkl. Contracts) | ⏳ H-01 | ⏳ H-03 | – |
| Core/Engine (Bootstrap, Loop-Driver, Log-Sink) | – (engine-abhängig) | ⏳ H-01 | ⏳ H-03 | ⏳ |
| Core/Editor (ProjectSettingsGuard) | – | ⏳ H-01 | – | – |
| Contracts + Contracts.Testing | ✅ gegen UnityEngine-Stubs | ⏳ H-01 | ⏳ H-03 | – |
| Packages/manifest.json Versionen | – | ⏳ H-01 (Auflösung prüfen) | – | – |

Legende: ✅ verifiziert · ⏳ ausstehend (Task) · ❌ fehlgeschlagen

---

## 2026-12-15 – Foundation gemergt, Sessions koordiniert, CI für Session-Harnesses (PR #49, PR #50)
- **PR #49** (Foundation) nach grüner CI (`Structure`, `Engine-free C#`) per Merge-Commit `4b8030e` auf `main`.
  Branches `agent/world-environment` und `agent/story-audio` auf main-Stand angelegt; `agent/gameplay-ai`,
  `agent/rendering-performance`, `agent/qa-integration` existierten bereits (nicht verändert).
- **Neuer Befund gameplay-ai** (3 Commits, ~7.700 Zeilen): Code in `Gameplay/Runtime` (liegt damit in `HollowBelow.Gameplay`),
  Tests in `Gameplay/Tests/Domain` ohne Test-asmdef, keine `.meta`, eigener Harness `Gameplay/DotNetHarness~`,
  eigene Checkpoint-Speicherung (Doppelung zu `ISaveService`).
- **Simulierter Gesamt-Merge** main + qa + rendering + gameplay: konfliktfrei; Harnesses 4/4 grün (87 + 56 + 40 + Gameplay-Runner);
  Meta-Check 74 Fehler (fehlende `.meta` bei gameplay/rendering); Assembly-Regeln 0 Fehler.
- **PR #50:** CI führt alle Session-Harnesses (`*Tests.csproj`) über `Tools/ci/run_harnesses.py` aus; Lead-Harness testet nur
  Core/Contracts; `.gitignore` deckt alle Harness-Build-Ausgaben ab.
- **Umgebungsbefund:** Der Git-LFS-Host ist aus Cloud-Sessions gesperrt – LFS-Binärdateien können von dort nicht gepusht werden
  (ein versehentlich mitcommitteter Harness-Build wurde dadurch abgewiesen und vor dem Push entfernt). Binär-Assets kommen
  ausschließlich vom Menschen (ASSET_PIPELINE §8).
- **Koordination:** Integrations-Issues #51 (rendering), #52 (qa), #53 (gameplay), #54 (world), #55 (story) angelegt; allen fünf
  Sessions wurde eine Nachricht mit Merge-Anweisung, Briefing, Prüfbefehlen und spezifischen Angleichungen zugestellt.
- **Entscheidung Journal/Dokumente:** Journal-Modell (gesammelte Dokument-IDs) bleibt bei gameplay-ai; Dokumentinhalte,
  Leseansicht und Lokalisierung liefert story-audio (S-07).

---

## 2026-12-15 – Parallelstart erkannt: qa-integration und rendering-performance vor der Foundation
- **Befund:** `agent/qa-integration` (2 Commits) und `agent/rendering-performance` (1 Commit) wurden vom leeren
  Initial-Commit aus begonnen, bevor Architektur und Protokoll existierten.
- **Konfliktanalyse (Test-Merge gegen die Foundation; nach Anpassung mergen beide Branches konfliktfrei):**
  - qa-integration: Add/Add-Konflikte bei `Assets/_Project/QA.meta`, `QA/Runtime` (zwei asmdefs in einem Ordner wären ein
    Unity-Fehler) und `.github/workflows/unity-ci.yml`. QA-Tooling (`Tools/qa`, `docs/qa`, `qa-static.yml`,
    `Tools/DotNetHarness/QA.Tests`, `docs/qa/QA_REPORT.md`) lag außerhalb der Besitzregeln.
  - rendering-performance: Code unter zweiter Wurzel `Assets/HollowBelow/Rendering/` ohne `.meta`-Dateien, eigene
    Test-Harness `Tools/RenderingCoreTests`.
- **Lösung durch Lead (Foundation angepasst, keine fremden Branches verändert):** QA-Gerüst und `unity-ci.yml` aus der
  Foundation entfernt (QA-Versionen werden übernommen); Besitzregeln um QA-Tooling und `Tools/RenderingCoreTests`
  erweitert; `.gitignore` erlaubt `Tools/**/*.csproj`.
- **Offene Angleichungen (Issues an die Sessions):** rendering-performance verschiebt nach `Assets/_Project/Rendering/`
  (engine-freie Teile nach `Rendering/Domain`), erzeugt `.meta`-Dateien und mergt main.
  qa-integration mergt main, verschiebt `docs/qa/QA_REPORT.md` nach `docs/qa/` und richtet Benchmark/Perf-Aufzeichnung an
  `IPerformanceMonitor` (R-04) aus; doppelte `FrameStatistics` (QA und Rendering) werden zusammengeführt.

---

## 2026-12-15 – Projektgrundlage (L-01, L-02, L-07)
- **Branch:** `agent/lead-architecture` → `main`, PR #49 (Merge durch Lead nach grüner `repo-checks`-CI).
- **Inhalt:** Unity-6.3-Projektgerüst (Manifest, ProjectVersion), Bereichsstruktur mit Owner-READMEs, 15 Assembly-Definitionen
  (inkl. Contracts.Testing; QA-Bereich bewusst ausgespart, s. u.), Core-Framework (EventBus, ServiceRegistry, Installer-Discovery, Log, StableIds, MiniJson,
  Save-System mit atomarem Schreiben und Backup-Fallback, Settings, GameStateMachine, TickScheduler), Unity-Hosting
  (GameBootstrap, GameLoopDriver, UnityLogSink, Save-Extensions), Editor-Guard für Projekteinstellungen, Contracts 0.1.0,
  Fakes für alle Contracts, Meta-Generator/-Prüfer, CI (repo-checks; `unity-ci.yml` gehört qa-integration), Issue-/PR-Vorlagen, alle Projektdokumente,
  Briefings und Statusvorlagen für sechs Sessions.
- **Prüfungen:** `dotnet test` (netstandard2.1/C# 9) 87/87 grün · Meta-Check 0 Fehler · Assembly-Regeln 0 Fehler
  (Negativtests: fremde Referenz und Domain→Contracts werden erkannt).
- **Nicht verifiziert:** Kompilierung der engine-abhängigen Teile in Unity (Core/Engine, Core/Editor) und die Auflösung
  der Paketversionen → H-01/L-03. Unity-CI (Workflow von qa-integration) ohne Lizenz-Secrets inaktiv → H-03.
- **Bekannte Annahmen:** MacBook-Neo-Display mit 60 Hz (nicht verifiziert); Paketversionen (Input System 1.14.0,
  AI Navigation 2.0.0, Test Framework 1.6.0, URP 17.3.0) ggf. vom Editor angepasst → resultierendes Manifest übernehmen.
