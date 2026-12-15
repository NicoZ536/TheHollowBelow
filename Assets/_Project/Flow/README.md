# Flow

**Owner-Session:** `lead-architecture`

Session-Flow (ARCHITECTURE §6, ADR-022): neues Spiel, Laden, Tod → Checkpoint, zurück ins Menü. Implementiert `Contracts.Flow.ISessionFlow`.
Schreibt **keine** Spielstände (alleiniger Schreiber: CheckpointService von gameplay-ai).

- `Domain/` – `SessionFlowController` (engine-frei, getestet)
- `Runtime/` – `SessionFlowService` (Adapter auf Contracts) + `FlowInstaller`
- `Tests/Domain/` – NUnit-Tests (laufen im Lead-Harness)
