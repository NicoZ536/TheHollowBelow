# Briefing: Gameplay & AI (`gameplay-ai`)

> Owner dieses Briefings: `lead-architecture`. Branch der Session: `agent/gameplay-ai`. Stand: 2026-12-15.

## Mission
Mache das Überleben spürbar: Input, Spielerbewegung, Kamera, Interaktion, Inventar und Items, Gesundheit/Verletzungen/Stress, Gegner-KI mit glaubwürdiger Wahrnehmung (vor allem Gehör) und das minimale HUD.

## Pflichtlektüre vor Arbeitsbeginn
1. `CLAUDE.md`
2. `docs/PROJECT_BIBLE.md`
3. `docs/ARCHITECTURE.md` (insbesondere §3–§5 und die Abschnitte zu deinen Systemen)
4. `docs/AGENT_PROTOCOL.md`
5. `docs/PERFORMANCE_REQUIREMENTS.md`
6. `docs/GAME_DESIGN_DOCUMENT.md`
7. `docs/DECISIONS.md`, `docs/ASSET_PIPELINE.md`, `docs/TASK_BOARD.md`

## Dateibesitz
`Assets/_Project/Gameplay/**`, `AI/**`; `docs/systems/gameplay.md`, `ai.md`; `docs/status/gameplay-ai.md`.
Alles andere: nur lesen. Änderungswünsche per Issue an den Owner (AGENT_PROTOCOL §5).

## Schnittstellen
- **Implementierst/publizierst:** `IPlayerLocator`, `IPlayerSpawner`, `IPlayerInputLock`, `IInventoryService`, `IDamageable` (Spieler), `IInteractable` (Türen, Pickups, Verstecke); Publisher von `NoiseEvent`, `ThreatLevelChanged`, `NearestEnemyChanged`, `PlayerVitalsChanged`, `PlayerDied`, `InteractionPerformed`, `InventoryChanged`, `EquipmentUsed`, `CouplingChanged`, `PuzzleSolved`; `ICouplingState`, `IPuzzleQuery`; alleiniger Save-Schreiber (CheckpointService).
- **Nutzt:** `IAudioCueService` (Schritte, Aktionen), `ILocalizationService` (Prompts), `IPowerGridService`/`IStoryState` (Tür-Bedingungen), `ISaveService`, `ISettingsService` (ctrl.*, a11y.camera_shake_scale, a11y.head_bob, gfx.field_of_view, game.difficulty), `StressImpulse`, `CameraImpulseRequested`.
- Für Unit-Tests: Fakes aus `HollowBelow.Contracts.Testing` (`FakeInventory`, `FakeAudioCueService`, `FakeStoryState`,
  `FakePlayer`, `FakeLevelStreaming`, `FakeSpawnPoints`, `FakePowerGrid`, `FakeLocalization`, `FakeQualityService`,
  `FakePerformanceMonitor`) – Referenz im Test-asmdef: `HollowBelow.Contracts.Testing`.
- Services registrierst du in **einem Installer pro Runtime-Assembly**:
  `[assembly: ServiceInstaller(typeof(<Area>Installer), ServiceInstallOrder.<Area>)]` (ARCHITECTURE §4).

## Besondere Regeln für diese Rolle
- **Zyklus 2:** Zuerst #53. Gegner sind Listener/Watcher/Hunter (`EnemyIds`, ADR-020). Neu: G-09 Kopplung (ADR-021, P0 – story/audio und rendering bauen darauf), G-10 Watcher/Hunter, G-11 Contract-Anbindung (EquipmentUsed, IPuzzleQuery, CheckpointReached aus Contracts). Dein CheckpointService ist alleiniger Save-Schreiber (ADR-022).
- Regeln (Ausdauer, Inventar, Vitals, Wahrnehmung, KI-Zustände, Tür-Bedingungen) als Domain-Code (`Gameplay/Domain`, `AI/Domain`, `noEngineReferences`) mit NUnit-Tests – das ist der Teil, den du in der Cloud vollständig verifizieren kannst.
- Die Prefabs Tür/Pickup/Versteck sind „öffentliche Assets“ für world-environment: dokumentiere Felder und Stable-ID-Vergabe.
- Untergrund-Erkennung über Physik-Materialien `PM_<Surface>` (ARCHITECTURE §11.3).
- Max. 4 aktive Gegner, AI-Director mit Time-Slicing (≤ 2 Wahrnehmungs-Updates/Frame).

## Performance-Budget
Gameplay-Skripte ≤ 2,5 ms, KI ≤ 2,0 ms, Animation ≤ 1,5 ms (Main Thread, PERFORMANCE_REQUIREMENTS §3.1), 0 B GC im Spielbetrieb.

## Aufgaben Meilenstein M0
Issue-Nummern: `docs/TASK_BOARD.md`. Abnahmekriterien stehen im jeweiligen Issue.

| ID | Prio | Aufgabe | Abhängig von | Status |
|----|------|---------|--------------|--------|
| G-01 | P0 | Input-System: Actions-Asset, Input-Reader, Input-Lock, Rebinding | – | erledigt |
| G-02 | P0 | Player Controller und First-Person-Kamera | G-01 | erledigt |
| G-03 | P0 | Interaktionssystem, Türen und Pickups | G-02, L-07 | erledigt |
| G-04 | P0 | Item-System und Inventar | – | erledigt |
| G-05 | P1 | Gesundheit, Verletzungen, Stress | G-02 | erledigt |
| G-06 | P1 | Wahrnehmung und Geräuschmodell | G-02 | erledigt |
| G-07 | P1 | KI-Framework, AI-Director (Threat, NearestEnemy) und Listener v1 | G-06 | erledigt |
| G-08 | P2 | HUD: Interaktionsprompt, Item-Feedback, Rettungsuhr | G-03, G-05, R-08 | erledigt |
| G-09 | P0 | Kopplung: ICouplingState, Quiet Cap, CouplingChanged | – | erledigt |
| G-10 | P1 | Watcher v1 und Hunter v1 | G-07, G-09 | erledigt |
| G-11 | P1 | Contract-Anbindung 0.2.0 | G-04 | erledigt |
| G-12 | P1 | Contracts 0.5.0 übernehmen | W-11 | erledigt |
| G-13 | P1 | Todeszähler beim Laden durch den Flow übernehmen | – | offen |
| G-14 | P2 | SandboxWorldServices auf Editor/Development beschränken | – | offen |

## Lieferform
- Code in deinen Bereichen, Domain-Logik mit Tests, Systemdoku `docs/systems/<system>.md`, Statusdatei.
- Pull Request je abgeschlossenem Aufgabenpaket (oder sinnvoller Gruppe), Vorlage vollständig ausgefüllt.
- Was nur im Editor/auf dem MacBook Neo geht: `human-required`-Issue mit exakter Anleitung.

## Start-Prompt für diese Session (zum Kopieren)
```text
SESSION – GAMEPLAY & AI

Du bist die Session `gameplay-ai` im Projekt THE HOLLOW BELOW (Repository NicoZ536/TheHollowBelow).
Arbeite ausschließlich auf dem Branch `agent/gameplay-ai` (existiert bereits, basiert auf main).

1. Lies zuerst `CLAUDE.md` und dann dein Briefing `docs/sessions/gameplay-ai.md` vollständig, inklusive aller dort genannten Pflichtdokumente.
2. Arbeite die Issues mit dem Label `agent:gameplay-ai` im Meilenstein „M0 Foundation“ nach Priorität (P0 zuerst) und Abhängigkeiten ab.
3. Halte dich strikt an Dateibesitz, Contracts und Prüfungen aus `docs/AGENT_PROTOCOL.md`.
4. Pflege `docs/status/gameplay-ai.md`, committe regelmäßig, erstelle Pull Requests nach `main` mit der PR-Vorlage.
5. Schnittstellenwünsche und Fragen an andere Sessions nur über GitHub Issues. Keine fremden Dateien ändern.
Arbeite selbstständig; frage nur, wenn eine Entscheidung wirklich beim Nutzer liegt.
```
