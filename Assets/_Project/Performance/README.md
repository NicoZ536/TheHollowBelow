# Performance

**Owner-Session:** `rendering-performance` (Branch `agent/rendering-performance`)

Performance-Monitor (IPerformanceMonitor), Auto-Quality/Dynamic Resolution, Debug-Overlay.

Nur die Owner-Session ändert Dateien in diesem Ordner (siehe `docs/AGENT_PROTOCOL.md` §4, CI-geprüft).

Konventionen: `docs/ARCHITECTURE.md` §3 (Ordner/Assemblies), §5 (Kommunikation), `docs/ASSET_PIPELINE.md` (Assets).

Struktur:
- `Runtime/` – Assembly `HollowBelow.Performance` (Unity-Schicht, MonoBehaviours, Adapter)
- `Domain/` – optional, reine C#-Logik (asmdef mit `noEngineReferences: true`), wird im .NET-Harness kompiliert
- `Tests/Domain/` – engine-freie NUnit-Tests (Unity EditMode + .NET-Harness)
- `Tests/EditMode/`, `Tests/PlayMode/` – Unity-spezifische Tests
- `Editor/` – Editor-Tools (asmdef nur Editor-Plattform)
