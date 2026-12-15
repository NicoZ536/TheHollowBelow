# THE HOLLOW BELOW

Psychologisches First-Person-Survival-Horrorspiel. Unity 6.3 LTS (6000.3.30f1), Universal Render Pipeline, Metal,
nativ für Apple Silicon. Referenzgerät: MacBook Neo (A18 Pro, 5-Core GPU, 8 GB) mit ≥ 30 FPS.

> *„Adrian … sie ist hier. Lena ist hier. Bitte komm runter.“*

## Schnellstart

**Unity (Mensch):**
1. `git lfs install`, Repository klonen.
2. Unity Hub → Editor **6000.3.30f1** mit *Mac Build Support (IL2CPP)* installieren, Projektordner öffnen.
3. Menü **Hollow Below → Project → Apply Project Settings**, dann **Validate Project Settings**.
4. Beliebige Szene starten – der Bootstrap läuft automatisch (`[Core] Boot complete` im Log).

**Engine-freier Code (ohne Unity, z. B. in Cloud-Sessions):**
```bash
dotnet test Tools/DotNetHarness/Tests/HollowBelow.Pure.Tests.csproj
python3 Tools/meta/unity_meta.py check
python3 Tools/ci/check_repo.py asmdefs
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

## Repository-Struktur
```
Assets/_Project/   Spielinhalte je Bereich (Core, Contracts, Rendering, Performance, UI, Gameplay, AI,
                   World, Levels, Environment, Story, Audio, QA) – jeweils mit README und Owner
Assets/ThirdParty/ Registrierte Fremd-Assets
Packages/          Paketmanifest (URP, Input System, AI Navigation, Test Framework)
ProjectSettings/   Projekteinstellungen (ab erstem Editor-Start vollständig)
Tools/             Meta-Generator, CI-Prüfungen, .NET-Harness
docs/              Projektdokumentation
```
