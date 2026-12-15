# Performance

**Owner-Session:** `rendering-performance` (Branch `agent/rendering-performance`)

Performance-Monitor (IPerformanceMonitor), Auto-Quality/Dynamic Resolution, Debug-Overlay.

Nur die Owner-Session ändert Dateien in diesem Ordner (siehe `docs/AGENT_PROTOCOL.md` §4, CI-geprüft).

Konventionen: `docs/ARCHITECTURE.md` §3 (Ordner/Assemblies), §5 (Kommunikation), `docs/ASSET_PIPELINE.md` (Assets).

Systemdoku: `docs/systems/performance.md`.

Struktur:
- `Runtime/` – `HollowBelow.Performance`: `PerformanceMonitor` (IPerformanceMonitor, 0 B GC/Frame), `FrameTimingSampler`,
  `PerformanceOverlay` (F3, nur Development/Editor)
- Regel-Logik (adaptiver Regler, Statistik) liegt engine-frei in `Rendering/Domain` (gleiche Session) und wird dort getestet.
