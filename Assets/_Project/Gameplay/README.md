# Gameplay

**Owner-Session:** `gameplay-ai` (Branch `agent/gameplay-ai`)

Input, Player Controller, Kamera, Interaktion, Inventar, Items, Gesundheit/Verletzungen/Stress, HUD.

Nur die Owner-Session ändert Dateien in diesem Ordner (siehe `docs/AGENT_PROTOCOL.md` §4, CI-geprüft).

Konventionen: `docs/ARCHITECTURE.md` §3 (Ordner/Assemblies), §5 (Kommunikation), `docs/ASSET_PIPELINE.md` (Assets).

Struktur:
- `Runtime/` – Assembly `HollowBelow.Gameplay` (Unity-Schicht, MonoBehaviours, Adapter)
- `Domain/` – optional, reine C#-Logik (asmdef mit `noEngineReferences: true`), wird im .NET-Harness kompiliert
- `Tests/Domain/` – engine-freie NUnit-Tests (Unity EditMode + .NET-Harness)
- `Tests/EditMode/`, `Tests/PlayMode/` – Unity-spezifische Tests
- `Editor/` – Editor-Tools (asmdef nur Editor-Plattform)
