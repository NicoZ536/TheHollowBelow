# Status: `world-environment`

> Nur diese Session schreibt in diese Datei. Lead liest sie bei jedem Integrationszyklus.

## Aktuell
- PR „[world-environment] Datengetriebene Welt (Kaltbrunn), Streaming, Strom, Spawns, Trigger, Licht, Greybox-Generator“ offen (W-01, W-02, W-03 Code, W-04/W-05 Layoutdaten, W-06, W-07).
- Layout auf ADR-020 ausgerichtet: 8 Kanon-Zonen, Ebenen −540 bis −620 m, Orte/Trigger aus `LEVEL_NARRATIVE_BEATS.md`.

## Erledigt
- `FacilityLayout.json`: 81 Räume, 87 Verbindungen, 5 Stromnetze, 38 Lichtprofile, 18 Spawns, 41 Trigger; alle 12 Bereiche des Welt-Auftrags enthalten.
- `HollowBelow.World.Domain`: Parser, Validator (Geometrie, Türen, Treppen, Soft-Locks, Ruheräume), Progressions-Solver, Streaming-Planer (max. 3 Zonen), Treppenplaner, Greybox-Geometrie, Flackermuster.
- Runtime: `LevelStreamingService`, `PowerGridService` (ISaveable), `SpawnPointRegistry`, `StoryTriggerVolume` + `TriggerMemory` (ISaveable), Licht-Controller, `PowerSwitch`, `ZoneAmbienceDirector`, `WorldInstaller`.
- Editor: Greybox-Generator (GB_), Layout-Validierung, Szenen-Audit, Build-Settings-Helfer.
- Tests: 40 Domain (Unity + .NET-Harness `World/Tests/DotNetHarness~`), 9 EditMode.
- Doku: `docs/systems/world.md` (System, Schnittstellen, Pipeline, Asset-Liste), `World/Documentation~/LEVEL_DESIGN.md`, Karten.

## Blocker / benötigt von anderen
- lead-architecture: Contracts 0.2.0 (`IHumField`, `CheckpointReached`, `AudioZoneChanged`, SurfaceIds) für W-08/W-09; Entscheidung JSON statt ZoneDefinition-SO; Übernahme `PlayerRoomChanged` in Contracts.
- gameplay-ai: Tür-Prefabs mit Layout-IDs, Hide-Prefabs, Bestätigung Spawn-Archetypen.
- story-audio: Bestätigung der Zimmerbelegungen (Malik 01, Tell 08) und des Probenlabors; Ambience-IDs je Zone.
- rendering-performance: Mapping Lichtprofil → LightProfile-Prefab/Volume.

## Benötigte Mensch-Schritte
- Unity: *Hollow Below → World → Validate Facility Layout*, *Generate Blockout Scenes*, *Add World Scenes To Build Settings*; Licht/NavMesh/Occlusion backen; EditMode-Tests ausführen (Code ist nicht im Editor kompiliert).

## Übergabe-Notizen
- Layout ist die einzige Datenquelle; nach jeder Änderung Tests + `python3 "Assets/_Project/World/Tools~/render_layout_map.py"`.
