# CLAUDE.md – Pflichtregeln für jede Session

Projekt: **THE HOLLOW BELOW** – fotorealistisches First-Person-Survival-Horrorspiel, Unity 6.3 LTS + URP, Ziel
MacBook Neo (A18 Pro, 5-Core GPU, 8 GB) mit ≥ 30 FPS. Mehrere Claude-Code-Sessions arbeiten parallel.

## Bevor du irgendetwas änderst
1. Bestimme deine Rolle (`lead-architecture`, `rendering-performance`, `gameplay-ai`, `world-environment`,
   `story-audio`, `qa-integration`) und arbeite auf `agent/<rolle>`.
2. Lies `docs/sessions/<rolle>.md` und die dort genannten Pflichtdokumente (`docs/PROJECT_BIBLE.md`,
   `docs/ARCHITECTURE.md`, `docs/AGENT_PROTOCOL.md`, `docs/PERFORMANCE_REQUIREMENTS.md`, `docs/GAME_DESIGN_DOCUMENT.md`).
3. Prüfe neue Einträge in `docs/DECISIONS.md` und `docs/INTEGRATION_LOG.md` und deine offenen Issues.

## Harte Regeln
- **Nur eigene Dateien ändern** (`Tools/ci/ownership.json`, AGENT_PROTOCOL §4). Für alles andere: GitHub-Issue an den Owner.
- **Keine Referenzen auf Assemblies anderer Sessions.** Kommunikation nur über `HollowBelow.Contracts` (Interfaces,
  Events), `HollowBelow.Core` (Services) und Stable IDs. Contract-Änderungen: Issue mit Label `interface-change`.
- **Domain-Logik engine-frei** (`<Area>/Domain`, nur `HollowBelow.Core` referenzieren) und mit NUnit-Tests in `<Area>/Tests/Domain`.
- **Keine Fake-Implementierungen, keine leeren Methoden als „fertig“, keine Platzhalter als fertige Grafik.**
  Greybox-Assets tragen `GB_`. Was nicht verifiziert wurde, steht ausdrücklich im PR.
- **Performance-Budgets einhalten** (PERFORMANCE_REQUIREMENTS §3, §6): 0 B GC pro Frame, kein `Update()` pro Objekt
  für Massenobjekte (→ `ITickScheduler`), keine LINQ/Lambdas mit Captures/`GetComponent` in Per-Frame-Code.
- **Jede neue Datei/jeder neue Ordner unter `Assets/` braucht eine `.meta`** – erzeugen mit
  `python3 Tools/meta/unity_meta.py generate`. Bestehende `.meta`/GUIDs niemals ändern.
- **Eine Projektwurzel:** nur `Assets/_Project/<Bereich>/` (kein `Assets/HollowBelow/`, kein `Docs/`, kein `Content/`).
- **Interface-Gate:** Braucht eine Aufgabe eine Schnittstelle, die nicht in `Contracts` steht, wird sie nicht begonnen →
  `interface-change`-Issue. Vorher ARCHITECTURE §5.6 prüfen, wer welches Querschnittsthema besitzt (keine Doppelungen).
- **Story-Kanon:** `docs/narrative/STORY_BIBLE.md` (story-audio, ADR-020); kanonische IDs in `Contracts/Runtime/Ids/CanonIds.cs`.
- Keine neuen Packages, keine Netzwerkzugriffe, keine Telemetrie ohne ADR.
- Nie fremde Änderungen überschreiben, kein Force-Push auf fremde Branches, Konflikte als Issue melden.

## Vor jedem Push
```bash
python3 Tools/meta/unity_meta.py generate && python3 Tools/meta/unity_meta.py check
python3 Tools/ci/check_repo.py asmdefs && python3 Tools/ci/check_repo.py layout
python3 Tools/ci/check_repo.py ownership agent/<rolle> origin/main
python3 Tools/ci/run_harnesses.py   # alle .NET-Harnesses; .NET 8 SDK: apt-get install -y dotnet-sdk-8.0
```

## Wichtige Orte
| Was | Wo |
|-----|----|
| Contracts (Schnittstellen) | `Assets/_Project/Contracts/Runtime/` |
| Test-Fakes für Contracts | `Assets/_Project/Contracts/Testing/` |
| Core (EventBus, Services, Save, Settings, GameState, Tick) | `Assets/_Project/Core/Runtime/` |
| Bootstrap / Composition Root | `Assets/_Project/Core/Engine/GameBootstrap.cs` |
| Setting-Keys | `Assets/_Project/Contracts/Runtime/Settings/SettingKeys.cs` |
| Aufgaben | GitHub Issues + `docs/TASK_BOARD.md` |
| Eigener Status | `docs/status/<rolle>.md` |

Kommunikation mit dem Nutzer: Deutsch. Code, Bezeichner und Code-Kommentare: Englisch.
