# THE HOLLOW BELOW

Psychologisches First-Person-Survival-Horrorspiel. Unity 6.3 LTS (6000.3.30f1), Universal Render Pipeline. Referenzplattform
macOS/Apple Silicon mit Metal – MacBook Neo (A18 Pro, 5-Core GPU, 8 GB) mit ≥ 30 FPS; Zweitplattform Windows/D3D12 ab M2.

> *„Come down, and I'll play you what you heard.“*

## Schnellstart

**Unity (Mensch):**
1. `git lfs install`, Repository klonen.
2. Unity Hub → Editor **6000.3.30f1** mit *Mac Build Support (IL2CPP)* installieren, Projektordner öffnen.
3. Menü **Hollow Below → Project → Apply Project Settings**, dann **Validate Project Settings**.
4. Beliebige Szene starten – der Bootstrap läuft automatisch (`[Core] Boot complete` im Log).

**Engine-freier Code (ohne Unity, z. B. in Cloud-Sessions; .NET SDK 8.0.x laut `global.json`):**
```bash
python3 Tools/ci/run_harnesses.py          # alle .NET-Harnesses der Sessions (Lead, Gameplay, Rendering, UI, Story/Audio, World, QA)
python3 Tools/meta/unity_meta.py check     # .meta-Dateien
python3 Tools/ci/check_repo.py asmdefs     # Assembly-Abhängigkeitsregeln
python3 Tools/ci/check_repo.py layout      # eine Projektwurzel, keine Groß-/Kleinschreibungs-Kollisionen
```

## Dokumentation
| Dokument | Inhalt |
|----------|--------|
| [CLAUDE.md](CLAUDE.md) | Pflichtregeln für alle Agent-Sessions |
| [docs/PROJECT_BIBLE.md](docs/PROJECT_BIBLE.md) | Vision, Säulen, Scope, Meilensteine |
| [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md) | Technische Architektur, Assemblies, Contracts, Systeme |
| [docs/AGENT_PROTOCOL.md](docs/AGENT_PROTOCOL.md) | Zusammenarbeit, Branches, Dateibesitz, Prozesse |
| [docs/TASK_BOARD.md](docs/TASK_BOARD.md) | Aufgaben und Meilensteine (mit GitHub Issues) |
| [docs/DECISIONS.md](docs/DECISIONS.md) | Architekturentscheidungen (ADR) und offene Fragen |
| [docs/INTEGRATION_LOG.md](docs/INTEGRATION_LOG.md) | Integrationen, Merges, Probleme |
| [docs/PERFORMANCE_REQUIREMENTS.md](docs/PERFORMANCE_REQUIREMENTS.md) | Budgets, Quality-Tiers, Messmethodik |
| [docs/ASSET_PIPELINE.md](docs/ASSET_PIPELINE.md) | Asset-Regeln, Budgets, Lizenzregister |
| [docs/GAME_DESIGN_DOCUMENT.md](docs/GAME_DESIGN_DOCUMENT.md) | Story, Zonen, Mechaniken, Gegner, Barrierefreiheit |
| [docs/sessions/](docs/sessions/) | Briefings und Start-Prompts je Session |
| [docs/narrative/](docs/narrative/) | Story-Kanon (Story-Bibel, Kapitel, Skriptformat, Level-Beats) |
| [docs/systems/](docs/systems/) | Systemdokumentation je Owner-Session |
| [docs/status/](docs/status/) | Aktueller Stand je Session |
| [docs/qa/](docs/qa/) | Testplan, Benchmarks, Integrationszyklen (QA) |

## Repository-Struktur
```
Assets/_Project/   Spielinhalte je Bereich (Core, Contracts, Flow, Rendering, Performance, UI, Gameplay, AI,
                   World, Levels, Environment, Story, Audio, QA) – jeweils mit README und Owner
Assets/ThirdParty/ Registrierte Fremd-Assets
Packages/          Paketmanifest (URP, Input System, AI Navigation, Test Framework)
ProjectSettings/   Projekteinstellungen (ab erstem Editor-Start vollständig)
Tools/             Meta-Generator, CI-Prüfungen, .NET-Harness
docs/              Projektdokumentation
```
