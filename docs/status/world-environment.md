# Status: `world-environment`

> Nur diese Session schreibt in diese Datei. Lead liest sie bei jedem Integrationszyklus.

## Aktuell
- W-13 (#130): Lichter aus LP_-Prefabs mit relativer Intensität, Fixture-Daten je Lichtprofil, Raumlicht-Planer + Regeln (max. 2 Schattenleuchten/Raum, ≤ 16 aktive Lichter sichtbar), HollowBelowFog-Volumes je Raum + Basis-Volume je Zone. #116 erledigt (PR #120).
- W-12 (#109): Layer über GameLayers. W-11 (#98): `IEnemySpawnMarkers` mit Markern/Routen für z2, z3, z6; Greybox-Generator mit NavMeshSurface-Bake, Routen-Gizmos und Versteck-Sockeln (W-03/W-04/W-05 Generator-Reife). PR folgt.
- PR #77 offen (W-01, W-02, W-03, W-04/W-05 Layoutdaten, W-06, W-07, W-08, W-09, W-10). Contracts 0.4.0 eingearbeitet; Lead-Review (ADR-030) umgesetzt: Harness committet, Ambience nur als Daten, PlayerRoomChanged aus Contracts, IWorldLayoutQuery registriert.
- Layout auf ADR-020 ausgerichtet: 8 Kanon-Zonen, Ebenen −540 bis −620 m, Orte/Trigger aus `LEVEL_NARRATIVE_BEATS.md`.

## Erledigt
- `FacilityLayout.json`: 81 Räume, 87 Verbindungen, 5 Stromnetze, 38 Lichtprofile, 37 Spawns (davon 19 Benchmark-Pfadpunkte), 11 Checkpoints, 41 Trigger, Hum-Präsenz, Audio-Zonen und Oberflächen je Raum; alle 12 Bereiche des Welt-Auftrags enthalten.
- `HollowBelow.World.Domain`: Parser, Validator (Geometrie, Türen, Treppen, Soft-Locks, Ruheräume), Progressions-Solver, Streaming-Planer (max. 3 Zonen), Treppenplaner, Greybox-Geometrie, Flackermuster.
- Runtime: `WorldLayoutQuery` (IWorldLayoutQuery), `HumFieldService` (IHumField, ISaveable), `CheckpointVolume`, `AudioZoneChanged`, `LevelStreamingService`, `PowerGridService` (ISaveable), `SpawnPointRegistry`, `StoryTriggerVolume` + `TriggerMemory` (ISaveable), Licht-Controller, `PowerSwitch`, `WorldInstaller`.
- Editor: Greybox-Generator (GB_, inkl. Checkpoints und PM_-Zuweisung), PM_-Bibliothek für alle SurfaceIds, Layout-Validierung, Szenen-Audit, Build-Settings-Helfer.
- Tests: 67 Domain (Unity + .NET-Harness `World/Tests/DotNetHarness~`), 20 EditMode.
- Doku: `docs/systems/world.md` (System, Schnittstellen, Pipeline, Asset-Liste), `World/Documentation~/LEVEL_DESIGN.md`, Karten.

## Blocker / benötigt von anderen
- gameplay-ai: Tür-Prefabs mit Layout-IDs, Hide-Prefabs, Bestätigung Spawn-Archetypen.
- story-audio: Bestätigung der Zimmerbelegungen (Malik 01, Tell 08) und des Probenlabors; Übernahme der Ambience-IDs je Zone/Raum (Daten in docs/systems/world.md §6.4).
- rendering-performance: Mapping Lichtprofil → LightProfile-Prefab/Volume.

## Benötigte Mensch-Schritte
- Unity (#75): *Hollow Below → World → Validate Facility Layout*, *Create Surface Physics Materials*, *Generate Blockout Scenes*, *Add World Scenes To Build Settings*; Licht/NavMesh/Occlusion backen; EditMode-Tests ausführen (Code ist nicht im Editor kompiliert).

## Übergabe-Notizen
- Layout ist die einzige Datenquelle; nach jeder Änderung Tests + `python3 "Assets/_Project/World/Tools~/render_layout_map.py"`.
