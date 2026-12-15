# System: World & Environment (`world-environment`)

**Owner:** world-environment · **Branch:** `agent/world-environment` · **Contracts:** 0.4.0
**Kanon:** ADR-020 … ADR-030 (Grube Kaltbrunn, Zonen `z0_studio` … `z7_choir`), `STORY_BIBLE.md` §3/§6, `LEVEL_NARRATIVE_BEATS.md` (story-audio)

Weiterführend (im eigenen Bereich, von Unity ignoriert):
- Leveldesign und Environmental Storytelling je Zone: [`Assets/_Project/World/Documentation~/LEVEL_DESIGN.md`](../../Assets/_Project/World/Documentation~/LEVEL_DESIGN.md)
- Greybox-Pläne je Ebene: [`Assets/_Project/World/Documentation~/maps/`](../../Assets/_Project/World/Documentation~/maps/)

---

## 1. Überblick

| Baustein | Ort | Zweck |
|---|---|---|
| `FacilityLayout.json` | `World/Resources/World/` | **Einzige Datenquelle** der Welt: Zonen, Räume (Rechteck, Boden, Höhe, Bereich, Licht, Tags, Gewährungen), Verbindungen (Typ, Schloss, Rückrichtung), Stromnetze, Lichtprofile, Spawns, Trigger |
| `HollowBelow.World.Domain` | `World/Domain/` | Engine-frei: Parser, Validator, Progressions-Solver, Zonen-Graph, Streaming-Planer, Treppenplaner, Greybox-Geometrie, Flackermuster |
| `HollowBelow.World` | `World/Runtime/` | Unity-Schicht: Services (Streaming, Strom, Hum-Feld, Spawns, Layout-Abfrage, Trigger-Gedächtnis, Flicker-Treiber) und Komponenten |
| `HollowBelow.World.Editor` | `World/Editor/` | Greybox-Generator, Layout-Validierung, Szenen-Audit, Build-Settings-Helfer |
| Tests | `World/Tests/Domain` (Unity + .NET-Harness), `World/Tests/EditMode` (Unity) | 67 Domain- und 20 Service-Tests |
| Harness | `World/Tests/DotNetHarness~/WorldDomainTests.csproj` | `dotnet test` außerhalb Unity, von `Tools/ci/run_harnesses.py` gefunden |

**Abweichung von ARCHITECTURE §10.11 – entschieden in ADR-030 (akzeptiert):** Statt je Zone einer `ZoneDefinition`-ScriptableObject-Instanz liegen die Zonendaten (ID, Szene, Nachbarn implizit über Verbindungen, Ambience-ID, Speicherbudget) in `FacilityLayout.json`. Grund: Cloud-Sessions können keine `.asset`-Instanzen zuverlässig erzeugen, die JSON-Datei ist diff- und reviewbar und wird vollständig automatisch validiert.

## 2. Zonen, Bereiche und Szenen

| Zone | Kapitel | Szene (Kunst / Greybox) | Netz | Ambience | Budget |
|---|---|---|---|---|---|
| `zone.z0_studio` | CH00 | `Z0_Studio` / `GB_Z0_Studio` | – | `amb.z0_studio_night` | 220 MB |
| `zone.z1_headframe` | CH01 | `Z1_Headframe` / `GB_Z1_Headframe` | `grid.surface` | `amb.z1_sleet_wind` | 380 MB |
| `zone.z2_level1` | CH02 | `Z2_Level1` / `GB_Z2_Level1` | `grid.lab_main` | `amb.z2_room_tone` | 360 MB |
| `zone.z3_clinical` | CH03 | `Z3_Clinical` / `GB_Z3_Clinical` | `grid.lab_main` | `amb.z3_clinic_hum` | 360 MB |
| `zone.z4_signal_lab` | CH04 | `Z4_SignalLab` / `GB_Z4_SignalLab` | `grid.lab_main` | `amb.z4_server_hum` | 340 MB |
| `zone.z5_memory` | CH05 | `Z5_Memory` / `GB_Z5_Memory` | – | `amb.z5_memory` | 220 MB |
| `zone.z6_galleries` | CH06 | `Z6_Galleries` / `GB_Z6_Galleries` | `grid.galleries` | `amb.z6_galleries` | 400 MB |
| `zone.z7_choir` | CH07 | `Z7_Choir` / `GB_Z7_Choir` | `grid.array` | `amb.z7_choir` | 380 MB |

Budget = geschätzter residenter Zoneninhalt (Meshes, gestreamte Mips, Lightmaps/Probes, Audio-Banks). Planung: aktive Zone + 2 Nachbarn ≤ 1.100 MB (PERFORMANCE_REQUIREMENTS §5: max. 3 Zonen, 3,0 GB Footprint). Wird nach der ersten Art-Szene gemessen und korrigiert.

**Bereiche des Welt-Auftrags** (Raumfeld `area` in den Daten, Test `ShippedLayout_CoversAllTwelveDesignAreas`):

| # | Bereich | Räume (Zone) |
|---|---|---|
| 1 | Äußerer Wald und Zugang | Forstweg, Zaun, Wachhäuschen, Zechenplatz, Schachthalle, Kaue (z1) |
| 2 | Sicherheitsschleuse | Füllort, Drehkreuzschleuse, Sicherheitsspinde (z2); Klinikschleuse (z3); Wetterschleuse (z6) |
| 3 | Empfang und Verwaltung | Empfang, Verwaltung, Flur A, Treppenschacht (z2) |
| 4 | Medizinische Station | Schwesternstation, Probandenflur, S01–S11, Observation, Quiet Rooms, Behandlung, Diensttreppe (z3) |
| 5 | Mitarbeiterunterkünfte | Quartiere 01–08, Waschraum, Kantine, Küche, Kühlraum (z2) |
| 6 | Forschungsabteilung | Lobby, Laborachse, VOX-Labor, Oseis Büro, Array-Steuerung (z4) |
| 7 | Biologisches Labor | Probenlabor, Tiefkühllager (z3) |
| 8 | Archiv | Patientenakten (z3), Korpus-Archiv (z4) |
| 9 | Technische Versorgung | Umspannwerk/Hauptlüfter, Array-Hauptschalter, Wasserhaltung (z6) |
| 10 | Wartungstunnel | Blindschacht-Station (z4), Füllort −600, Nordstrecke, Alte Strecke, Querschlag, Förderhalle, Solebecken (z6) |
| 11 | Hochsicherheitsbereich | Schleuse INSCRIPTION, Serverhalle, Abrufkabine (z4); Sicherheitsposten (z6) |
| 12 | Tiefster Forschungsbereich | Abstiegsrampe (z6), Rampenfuß, Resonance Chamber, Zentrum, VOX-Relais (z7) |

Koordinaten: Schachtachse im Ursprung, Ebenen −540 / −560 / −575 / −600 / −620 m (Kanon). Studio und Erinnerungsräume liegen abseits (x ≈ −1000), erreichbar nur über Szenenübergänge (`transition.*`).

## 3. Datenformat `FacilityLayout.json` (Schema 1)

```jsonc
{ "schema": 1, "startRoom": "room.z0_studio_main", "goalRoom": "room.z7_center",
  "zones":   [{ "id": "zone.z3_clinical", "chapter": "CH03", "scenePrefix": "Z3_Clinical", "grid": "grid.lab_main",
                "ambience": "amb.z3_clinic_hum", "memoryBudgetMB": 360 }],
  "rooms":   [{ "id": "room.z3_quiet_room_2", "zone": "zone.z3_clinical", "area": 4, "type": "chamber",
                "floor": -560, "height": 3, "rect": [93, 16, 101, 24], "light": "lighting.quiet_room",
                "tags": ["critical", "safe_room", "save_point", "quiet_room"],
                "grants": { "items": ["item.quiet_cap"], "flags": ["flag.lotte_met"], "requires": { "flags": [] } } }],
  "connections": [{ "id": "door.z3_service_stair", "a": "room.z3_subject_corridor", "b": "room.z3_service_stair",
                "type": "security_door", "lock": { "flags": ["flag.lotte_met"] }, "reverse": "same", "tags": ["critical"] }],
  "powerGrids": [{ "id": "grid.lab_main", "initiallyPowered": false }],
  "lightingProfiles": [{ "id": "lighting.quiet_room", "powered": { "color": "#F2EEE6", "intensity": 0.9, "flicker": "none" },
                "unpowered": { "color": "#F2EEE6", "intensity": 0.6, "flicker": "none" }, "fog": 0.0, "behavior": "quiet_room",
                "fixture": "CeilingPanel" }],
  "spawns":  [{ "id": "spawn.z3_watcher_2", "room": "room.z3_subject_corridor", "kind": "enemy", "archetype": "enemy.watcher",
                "position": [80, -560, 32], "yaw": 270, "route": "route.z3_subject_wing" }],
  "routes":  [{ "id": "route.z3_subject_wing", "zone": "zone.z3_clinical", "loop": false, "points": [[51, -560, 34], [60, -560, 32], [78, -560, 32], [102, -560, 32]] }],
  "triggers":[{ "id": "trigger.l2_quiet_room_2", "room": "room.z3_quiet_room_2", "kind": "story" }] }
```

- Einheiten Meter; `rect = [x0, z0, x1, z1]`, x = Ost, z = Nord; `floor` = Welt-Y des Bodens.
- Verbindungstypen: `door`, `double_door`, `security_door`, `blast_door`, `airlock_door`, `vault_door`, `cell_door`, `swing_door`, `roller_door`, `hidden_door`, `bulkhead`, `gate`, `opening`, `breach`, `stairs`, `ladder`, `hatch`, `vent`, `elevator`, `transition`. Öffnungsbreiten/-höhen: `ConnectionTypes` (Domain).
- `reverse`: `same` (Standard), `never` (Point of no Return), `after_traverse` (Abkürzung, von der anderen Seite verriegelt), oder ein eigenes Schloss-Objekt.
- Tags: `critical`, `optional`, `alternate`, `shortcut`, `safe_room`, `save_point`, `quiet_room`, `hiding`, `enemy_patrol`, `story`, `scare`, `tension`, `chase`, `wet`, `vertical`, `point_of_no_return`, `finale`, `resources`, `hub`.
- IDs: Stable IDs (`StableIds`), Kategorien `zone`, `room`, `door|gate|path|lift|hatch|breach|transition`, `grid`, `spawn`, `trigger`, `lighting`, `item`, `flag`, `amb`.
- Trigger-IDs folgen dem Manifest von story-audio: `trg_<level>_<name>` ⇒ `trigger.<level>_<name>` (Test `ShippedLayout_TriggerIdsFollowTheStoryLevelKeys`).

**Validierung** (`LayoutValidator`, Fehler brechen Tests und den Generator ab):
IDs/Kategorien/Duplikate · Referenzen · Rechtecke/Höhen · 3D-Überschneidungen aller Räume · Türen nur in gemeinsamen Wänden mit ausreichender Länge und lichter Höhe · Schächte/Aufzüge nur bei überlappenden Grundrissen auf verschiedenen Ebenen · begehbare Treppen in jedem Treppenschacht (≤ 35°, Kopffreiheit an Türen) · Erreichbarkeit aller Räume · Soft-Locks (Ziel erreichbar, jede Gewährung erhältlich, kein Schlüssel hinter seinem Schloss) · jedes Schloss-Item/Flag wird irgendwo gewährt · Ruheraum in jeder Zone oder Nachbarzone · Ruheräume vor Stromrückkehr beleuchtet · keine Gegner-Spawns in Ruheräumen.

## 4. Runtime-Systeme

| Service / Komponente | Contract | Verhalten |
|---|---|---|
| `LevelStreamingService` | `ILevelStreamingService` | Ortet den Spieler alle 0,2 s über die Raumvolumen des Layouts (`IPlayerLocator`, keine Trigger-Collider nötig), veröffentlicht `PlayerRoomChanged` (Contract) und aktiviert die Zone. `StreamingPlanner` hält aktive Zone + nächstgelegene erreichbare Nachbarn (Distanz Spieler → Verbindung; Points of no Return nicht rückwärts) innerhalb von 3 Zonen / 1.100 MB. Eine Szenenoperation zugleich, Entladen vor Laden. Szene `{prefix}`, sonst `GB_{prefix}`. `ZoneStateChanged`: Unloaded → Loading → Loaded → Active. |
| `ZoneSceneRoot` | – | Wurzel jeder Zonenszene; schaltet teure Inhalte (Echtzeitlichter, VFX, Emitter) nur in der aktiven Zone ein. Statische Geometrie bleibt sichtbar (keine Löcher durch offene Türen). |
| `PowerGridService` | `IPowerGridService`, `ISaveable("world.power")` | Netze aus dem Layout; speichert nur Abweichungen vom Startzustand; `PowerStateChanged` bei jeder wirksamen Änderung, auch beim Laden/Neues Spiel. |
| `SpawnPointRegistry`, `SpawnPoint` | `ISpawnPointRegistry` | Exakte Transforms aus geladenen Szenen; Fallback auf Raummitte aus dem Layout, damit der Session-Flow beim Laden zuerst die Zone streamen kann (`TryGetZoneOfSpawn`). |
| `StoryTriggerVolume`, `TriggerMemory` | publiziert `StoryTriggerActivated`; `ISaveable("world.triggers")` | Einmalig/wiederholbar, Verweilzeit, Pflicht-/Sperr-Flags (`IStoryState`). Einmalige Trigger bleiben nach dem Laden verbraucht. Spielererkennung über `IPlayerLocator.PlayerRoot`. |
| `HumFieldService`, `HumVolumeComponent` | `IHumField`, `ISaveable("world.hum")`, publiziert `HumIntensityChanged` | Hum-Präsenz und Quiet Rooms, §5a. |
| `CheckpointVolume` | publiziert `CheckpointReached` | Checkpoint-Trigger, §5b. |
| (in `LevelStreamingService`) | publiziert `PlayerRoomChanged` und `AudioZoneChanged` (Contracts) | Akustische Zone des Raums an der Augenposition, §5b. |
| `PoweredLightGroup` | nutzt `IPowerGridService`, `PowerStateChanged` | Hauptlichter + Emission bei Strom, Notlichter ohne Strom. |
| `FaultyLight`, `FlickerDriver` | nutzt `ISettingsService` (`a11y.reduce_flashing`) | Ein Tick für alle defekten Leuchten, Distanz-Culling 30 m, allokationsfrei; `FlickerPattern` (Domain) deterministisch, photosensitiv-sicher. |
| `TriggeredLightReaction` | `StoryTriggerActivated` | Licht-Schockmomente (Blackout, Surge, Chase) auf eine Lichtgruppe, danach Rückkehr zum echten Stromzustand. |
| `PowerSwitch` | `IInteractable` | Schalter/Maschinen (Owner world laut Contract): Schalten mit Flag-Bedingungen, `NoiseEvent` (Maschine, 25 m), Sound über `IAudioCueService`. |
| `WorldLayoutQuery` | `IWorldLayoutQuery` (ADR-030) | Schlösser je Verbindungs-ID (Items, Flags, Netze) und Raum/Zone an einer Position, allokationsfrei. |
| `EnemySpawnMarkerService`, `PatrolRouteMarker` | `IEnemySpawnMarkers` | Gegnermarker und Routen, §5c. |
| `RoomMarker` | – | Kennzeichnet Raumwurzeln in Szenen (ID, Lichtprofil, Nebeldichte, Greybox-Status) für Tools und rendering. |

Installer: `WorldInstaller` (`ServiceInstallOrder.World`), lädt das Layout aus `Resources/World/FacilityLayout`.

## 5. Strom

| Netz | Start | Versorgt | Umschalten |
|---|---|---|---|
| `grid.surface` | an | Oberfläche | – |
| `grid.lift` | an | Förderkorb, Blindschacht | – |
| `grid.lab_main` | **aus** | Ebenen −1 bis −3 (Hauptlicht, Lüftung) | Umspannwerk −600 m (Gewährung im Layout); Abstiegsrampe verlangt es |
| `grid.galleries` | an | Grubenbeleuchtung −600 m | – |
| `grid.array` | an | Hum / Resonance Chamber | nur Finale (`cut_hum`, story-audio löst über `IPowerGridService` aus) |

## 5a. Hum-Feld und Quiet Rooms (`IHumField`, W-08)

Implementierung: `HumFieldService` (Runtime) auf `HumField` (Domain). Abfragen `GetPresence`/`IsQuietRoom` iterieren ein festes Array (keine Allokation, ~80 Volumen, deutlich unter 0,01 ms) und dürfen jeden Frame laufen. `SetGlobalIntensity` (story-audio: Long Tone, Enden) klemmt auf 0..1 und publiziert `HumIntensityChanged`; die globale Intensität wird in der Save-Sektion `world.hum` gespeichert und nach Laden/Neues Spiel immer neu publiziert.

**Platzierungsregeln**
1. Jeder Raum ist ein Feldvolumen (Boden bis Decke) mit der Präsenz seiner Zone oder einem Raumwert (`"hum"` im Layout). Außerhalb eines Volumens klingt die Präsenz linear über 3 m ab (Abklingkante): das Feld dringt leicht durch Türen und Wände, Übergänge sind weich.
2. Räume mit Tag `quiet_room` sind geschirmt: Präsenz exakt 0, unabhängig von Nachbarn. Validator erzwingt `hum` 0 und Wandoberfläche `surface.shielded_wall`.
3. Zusätzliche Volumen (Wandler-Arrays mit höherer Präsenz, weitere geschirmte Kabinen) als `HumVolumeComponent` in der Zonenszene; achsparallel, eindeutige ID `hum.<zone>_<name>`.
4. Präsenz steigt mit der Tiefe (Test `Presence_RisesWithDepth`); Oberfläche, Studio und Erinnerung haben 0 (die erste Hörbarkeit bei −300 m gehört zur Korbfahrt-Sequenz von story-audio).

| Zone | Standard-Präsenz |
|---|---|
| `zone.z0_studio` | 0.00 |
| `zone.z1_headframe` | 0.00 |
| `zone.z2_level1` | 0.35 |
| `zone.z3_clinical` | 0.50 |
| `zone.z4_signal_lab` | 0.60 |
| `zone.z5_memory` | 0.00 |
| `zone.z6_galleries` | 0.70 |
| `zone.z7_choir` | 1.00 |

Raumwerte: `room.z1_shaft_hall` 0.05, `room.z2_lift_landing` 0.25, `room.z4_array_control` 0.85, `room.z4_server_hall` 0.50, `room.z4_recall_booth` 0.75, `room.z6_weather_lock` 0.45, `room.z6_array_breaker` 0.90, `room.z6_old_drift` 0.55, `room.z6_drift_cross` 0.55, `room.z6_pump_station` 0.55, `room.z6_descent_ramp` 0.85, `room.z7_ramp_bottom` 0.90, `room.z7_vox_relay` 0.80.

## 5b. Audio-Zonen, Checkpoints, Oberflächen, Benchmark-Pfade (W-09, W-10)

**Audio-Zonen** (`AudioZoneChanged`): Der `LevelStreamingService` ortet die Augenposition des Spielers (Audio-Listener) und publiziert beim Wechsel der akustischen Zone. Standard-ID = Raum-ID mit Kategorie `audiozone`; gleichartige Räume teilen eine ID (Probandenzimmer, Quartiere). Vollständige Liste:

| Zone | Audio-Zonen-IDs |
|---|---|
| `zone.z0_studio` | `audiozone.z0_studio_stairs`, `audiozone.z0_studio_main`, `audiozone.z0_studio_booth`, `audiozone.z0_studio_kitchen` |
| `zone.z1_headframe` | `audiozone.z1_forest_road`, `audiozone.z1_fence`, `audiozone.z1_guard_hut`, `audiozone.z1_yard`, `audiozone.z1_shaft_hall`, `audiozone.z1_lamp_room` |
| `zone.z2_level1` | `audiozone.z2_lift_landing`, `audiozone.z2_checkpoint`, `audiozone.z2_security_locker`, `audiozone.z2_reception`, `audiozone.z2_admin_office`, `audiozone.z2_corridor_a`, `audiozone.z2_quarters_room`, `audiozone.z2_washroom`, `audiozone.z2_canteen`, `audiozone.z2_kitchen`, `audiozone.z2_cold_store`, `audiozone.z2_stairwell` |
| `zone.z3_clinical` | `audiozone.z3_airlock`, `audiozone.z3_nurse_station`, `audiozone.z3_subject_corridor`, `audiozone.z3_subject_room`, `audiozone.z3_observation`, `audiozone.z3_quiet_room_1`, `audiozone.z3_quiet_room_2`, `audiozone.z3_treatment`, `audiozone.z3_records`, `audiozone.z3_bio_lab`, `audiozone.z3_cold_storage`, `audiozone.z3_service_stair` |
| `zone.z4_signal_lab` | `audiozone.z4_lobby`, `audiozone.z4_corridor`, `audiozone.z4_vox_lab`, `audiozone.z4_corpus_archive`, `audiozone.z4_osei_office`, `audiozone.z4_array_control`, `audiozone.z4_shaft_station`, `audiozone.z4_security_gate`, `audiozone.z4_server_hall`, `audiozone.z4_recall_booth` |
| `zone.z5_memory` | `audiozone.z5_fire_hallway`, `audiozone.z5_fire_living`, `audiozone.z5_lab_2020`, `audiozone.z5_chapel` |
| `zone.z6_galleries` | `audiozone.z6_shaft_bottom`, `audiozone.z6_weather_lock`, `audiozone.z6_gallery_north`, `audiozone.z6_security_post`, `audiozone.z6_substation`, `audiozone.z6_array_breaker`, `audiozone.z6_conveyor_hall`, `audiozone.z6_brine_pool`, `audiozone.z6_old_drift`, `audiozone.z6_drift_cross`, `audiozone.z6_pump_station`, `audiozone.z6_descent_ramp` |
| `zone.z7_choir` | `audiozone.z7_ramp_bottom`, `audiozone.z7_resonance_chamber`, `audiozone.z7_center`, `audiozone.z7_vox_relay` |

**Checkpoints** (`CheckpointReached`, Volumen `CheckpointVolume`, Entscheidung über das Speichern trifft der CheckpointService von gameplay-ai):

| ID | Raum | forceSave |
|---|---|---|
| `checkpoint.z0_studio_start` | `room.z0_studio_main` | ja |
| `checkpoint.z1_shaft_hall` | `room.z1_shaft_hall` | ja |
| `checkpoint.z2_lift_landing` | `room.z2_lift_landing` | ja |
| `checkpoint.z2_canteen_exit` | `room.z2_corridor_a` | nein |
| `checkpoint.z3_airlock` | `room.z3_airlock` | ja |
| `checkpoint.z3_quiet_room_2` | `room.z3_quiet_room_2` | nein |
| `checkpoint.z4_lobby` | `room.z4_lobby` | ja |
| `checkpoint.z4_recall_return` | `room.z4_recall_booth` | ja |
| `checkpoint.z6_weather_lock` | `room.z6_weather_lock` | ja |
| `checkpoint.z6_before_chase` | `room.z6_gallery_north` | ja |
| `checkpoint.z7_ramp_bottom` | `room.z7_ramp_bottom` | ja |

**Oberflächen** (`SurfaceIds`, Physik-Materialien `PM_<Surface>`): *Hollow Below → World → Create Surface Physics Materials* legt für alle 16 SurfaceIds ein `PM_`-Asset in `Environment/Physics/` an (idempotent). Der Greybox-Generator weist Böden, Wänden/Decken, Treppen (`PM_Metal_Grate`) und Türrahmen (`PM_Door`) das Material zu. Standard je Raumtyp in `SurfaceDefaults` (Domain), Raum-Abweichungen im Layout (`"surface": { "floor", "wall" }`). Beispiele: Flur A Teppich (Listener: leise Route), Kantine Fliese (laut), Förderhalle Gitterrost, Solebecken `surface.water_shallow`, Salzstrecken `surface.salt`, Quiet Rooms `surface.shielded_wall`.

**Benchmark-Kamerapfade** (`spawn.bench_bm<NN>_p<MM>`, Typ `benchmark`, exakte Position + Blickrichtung; Yaw 0 = Nord, 90 = Ost; y = Boden, die Kamerahöhe setzt der Benchmark-Runner):

- **BM-08** (Taschenlampen-Korridor, `zone.z2_level1`, Flur A): Netz **`grid.lab_main`** muss aus sein (Startzustand). Für BM-01/02/06/07 schaltet der Runner es mit `IPowerGridService.SetPowered("grid.lab_main", true)` ein – zulässig ohne Umspannwerk-Fortschritt, der Service prüft keine Story-Bedingungen (die Bedingung steht nur im Layout für Türen/Solver).
- **BM-07** (Watcher-Einführung, Story-Sequenz): Startpunkt `spawn.bench_bm07_p00` im Observationsraum; die Kamerafahrt selbst steuert die Story-Sequenz.

| ID | Raum | Position (x, y, z) | Blick (Yaw) |
|---|---|---|---|
| `spawn.bench_bm01_p01` | `room.z2_reception` | 0, -540, 10 | 0° |
| `spawn.bench_bm01_p02` | `room.z2_corridor_a` | -6, -540, 20 | 270° |
| `spawn.bench_bm01_p03` | `room.z2_corridor_a` | -20, -540, 20 | 270° |
| `spawn.bench_bm01_p04` | `room.z2_canteen` | -18, -540, 12 | 225° |
| `spawn.bench_bm01_p05` | `room.z2_canteen` | -27, -540, 5 | 180° |
| `spawn.bench_bm02_p01` | `room.z3_nurse_station` | 51, -560, 34 | 90° |
| `spawn.bench_bm02_p02` | `room.z3_subject_corridor` | 66, -560, 32 | 90° |
| `spawn.bench_bm02_p03` | `room.z3_subject_04` | 78, -560, 37 | 0° |
| `spawn.bench_bm02_p04` | `room.z3_subject_corridor` | 90, -560, 32 | 90° |
| `spawn.bench_bm02_p05` | `room.z3_observation` | 90, -560, 27 | 90° |
| `spawn.bench_bm05_p01` | `room.z1_forest_road` | 0, 0, -150 | 0° |
| `spawn.bench_bm05_p02` | `room.z1_forest_road` | 5, 0, -110 | 0° |
| `spawn.bench_bm05_p03` | `room.z1_fence` | 0, 0, -90 | 0° |
| `spawn.bench_bm05_p04` | `room.z1_yard` | -10, 0, -60 | 30° |
| `spawn.bench_bm05_p05` | `room.z1_yard` | 15, 0, -30 | 300° |
| `spawn.bench_bm07_p00` | `room.z3_observation` | 90, -560, 26 | 0° |
| `spawn.bench_bm08_p01` | `room.z2_corridor_a` | 28, -540, 20 | 270° |
| `spawn.bench_bm08_p02` | `room.z2_corridor_a` | 10, -540, 20 | 270° |
| `spawn.bench_bm08_p03` | `room.z2_corridor_a` | -10, -540, 20 | 270° |
| `spawn.bench_bm08_p04` | `room.z2_corridor_a` | -28, -540, 20 | 270° |

## 5c. Gegner-Spawnmarker und Patrouillenrouten (`IEnemySpawnMarkers`, W-11)

`EnemySpawnMarkerService` liest Gegner-Spawns (`kind: enemy`, Archetyp aus `EnemyIds`, exakte Position + Yaw, optionale Route) und Routen (`routes`) aus dem Layout und stellt sie je Zone allokationsfrei bereit (`GetMarkers`, `GetPatrolRoute`; Schleifen-Routen enden wieder am Startpunkt). gameplay-ai spawnt bei `ZoneStateChanged` und entscheidet über Aktivierung und Budget (≤ 4 aktiv).

Validierung: Archetyp ∈ `EnemyIds`, Position im Raum, Route existiert und liegt in derselben Zone, jeder Wegpunkt liegt in einem Raum der Zone, aufeinanderfolgende Wegpunkte liegen im selben Raum oder in Räumen mit Tür/Öffnung dazwischen (keine Wege durch Wände). ID-Schema `spawn.<zone>_<archetyp>_<n>`, Routen `route.<zone>_<name>`.

| Marker | Archetyp | Raum | Position (x, y, z) | Yaw | Route |
|---|---|---|---|---|---|
| `spawn.z2_listener_1` | `enemy.listener` | `room.z2_canteen` | -24, -540, 8 | 90° | `route.z2_canteen_round` |
| `spawn.z2_listener_2` | `enemy.listener` | `room.z2_corridor_a` | -20, -540, 20 | 90° | `route.z2_corridor_a_sweep` |
| `spawn.z3_watcher_1` | `enemy.watcher` | `room.z3_observation` | 90, -560, 27 | 0° | – (stationär/jagend) |
| `spawn.z3_watcher_2` | `enemy.watcher` | `room.z3_subject_corridor` | 80, -560, 32 | 270° | `route.z3_subject_wing` |
| `spawn.z6_hunter_1` | `enemy.hunter` | `room.z6_gallery_north` | 180, -600, 11 | 90° | `route.z6_gallery_loop` |
| `spawn.z6_hunter_2` | `enemy.hunter` | `room.z6_conveyor_hall` | 215, -600, 0 | 270° | – (stationär/jagend) |

| Route | Zone | Art | Wegpunkte (x, z; y = Boden) |
|---|---|---|---|
| `route.z2_canteen_round` | `zone.z2_level1` | Schleife | (-28, 4) → (-16, 4) → (-16, 16) → (-28, 16) |
| `route.z2_corridor_a_sweep` | `zone.z2_level1` | hin und zurück | (-28, 20) → (-10, 20) → (0, 20) → (14, 20) → (28, 20) |
| `route.z3_subject_wing` | `zone.z3_clinical` | hin und zurück | (51, 34) → (60, 32) → (78, 32) → (102, 32) |
| `route.z6_gallery_loop` | `zone.z6_galleries` | Schleife | (162, 11) → (198, 11) → (206, 4) → (190, -4) → (185, 11) |

Platzierung nach LEVEL_NARRATIVE_BEATS: Listener (Teo) in Kantine und Flur A (CH02), Watcher (Ines) im Observationsraum und auf dem Probandenflur (CH03), Hunter (Tell) auf Nordstrecke und in der Förderhalle (CH06). Im Greybox-Generator werden Routen als `PatrolRouteMarker` (Gizmo) gezeichnet; auf den Karten als rote gestrichelte Linien.

## 6. Schnittstellen zu anderen Sessions (Vereinbarungsvorschläge)

Kanal laut AGENT_PROTOCOL: GitHub-Issues. Die folgenden Punkte gehen als Issues an die Owner; bis zur Bestätigung gelten sie als Vorschlag.

### 6.1 Türen und Interaktionsobjekte (gameplay-ai)
- Jede Verbindung im Layout hat eine Stable ID (`door.*`, `gate.*`, `hatch.*` …). Die Tür-Prefabs von gameplay-ai tragen **dieselbe ID** als `IInteractable.InteractableId`.
- world platziert die Prefabs in den Zonenszenen am `DoorSocket` des jeweiligen Rahmens (Generator legt Sockets an; Vorwärtsachse zeigt von Raum `a` nach `b`). Scharnier-Pivot laut ASSET_PIPELINE §4.
- Schlösser (Item/Flag/Strom) stehen im Layout. Vorschlag: Tür-Komponente liest ihr Schloss über einen kleinen Contract `IWorldLayoutQuery.TryGetLock(doorId, …)` (Interface-Change-Issue), damit Progressionslogik nicht doppelt gepflegt wird.
- Öffnungsmaße: `ConnectionTypes.OpeningWidth/Height` (z. B. Tür 1,0 × 2,1 m, Sicherheitstür 1,4 m, Schutztor 3,0 × 2,8 m).
- Verstecke (`hiding`-Tag) sind Raumangaben; die Hide-Interaktion (Spind, Bett, Kühlraumregal) liefert gameplay-ai als Prefab, world setzt sie.

### 6.2 Trigger und Horror-Events (story-audio, gameplay-ai)
- world besitzt Trigger-Volumen (`StoryTriggerVolume`) und publiziert `StoryTriggerActivated(triggerId)`; story-audio mappt IDs auf Sequenzen. Liste: `triggers` im Layout (41 IDs, aus `LEVEL_NARRATIVE_BEATS`).
- Zeitgesteuerte Trigger ohne Ort (z. B. `trg_lift_depth_300` während der Korbfahrt) löst die jeweilige Sequenz selbst aus.
- Umwelt-Reaktionen (Licht-Blackout, Surge, „Licht geht voraus“) hängen world-seitig an denselben IDs (`TriggeredLightReaction`) – keine zweite Ereigniskette.
- Gameplay-Trigger: `CheckpointReached` (Checkpoint-Volumen) und `AudioZoneChanged` (Raumortung) siehe §5b.

### 6.3 Gegner-Spawns (gameplay-ai)
- `IEnemySpawnMarkers` (§5c): Marker und Patrouillenrouten; gameplay-ai entscheidet über Aktivierung und Anzahl (≤ 4 aktiv).
- world liefert NavMesh: `NavMeshSurface` (sammelt Physik-Collider der Zone) an jeder Greybox-Zonenwurzel, gebacken beim Generieren bzw. per *Bake NavMesh In Open Scenes*; `enemy_patrol`-Tags markieren Patrouillenräume.

### 6.4 Audio-Zonen und Ambience (story-audio)
- **Ambience spielt ausschließlich story-audio (ADR-030).** world liefert nur Daten: Zonen-Ambience (§2, Feld `ambience` der Zone) und Raum-Ambience für markante Räume (Feld `ambience` des Raums, unten). story-audio liest sie aus dieser Doku bzw. reagiert auf `ZoneStateChanged`, `PlayerRoomChanged`, `AudioZoneChanged`.
- Raumakustik gehört story-audio: der `AmbienceDirector` blendet bei `AudioZoneChanged` auf das kalibrierte Preset je `audiozone.*`. Der Greybox-Generator setzt **keine** `AudioReverbZone`s mehr (#116); nur mit dem Editor-Schalter *Preview Reverb In Greybox* entstehen `EditorOnly`-markierte Vorschau-Zonen, die nicht in Builds gelangen.
- Audio-Zonen-IDs: §5b. Hum: `IHumField` (§5a).

| Raum | Raum-Ambience (zusätzlich zur Zonen-Ambience) |
|---|---|
| `room.z0_studio_booth` | `amb.z0_booth_silence` |
| `room.z1_shaft_hall` | `amb.z1_shaft_wind` |
| `room.z1_lamp_room` | `amb.z1_chains_creak` |
| `room.z2_washroom` | `amb.z2_washroom_drip` |
| `room.z2_canteen` | `amb.z2_canteen_fridge` |
| `room.z2_kitchen` | `amb.z2_kitchen_drip` |
| `room.z3_observation` | `amb.z3_monitor_hiss` |
| `room.z3_quiet_room_1` | `amb.z3_quiet_room_silence` |
| `room.z3_quiet_room_2` | `amb.z3_quiet_room_silence` |
| `room.z3_cold_storage` | `amb.z3_freezer_alarm` |
| `room.z4_corpus_archive` | `amb.z4_drive_whir` |
| `room.z4_array_control` | `amb.z4_array_hum_near` |
| `room.z4_server_hall` | `amb.z4_server_fans` |
| `room.z6_substation` | `amb.z6_transformer_main_fan` |
| `room.z6_array_breaker` | `amb.z6_arc_crackle` |
| `room.z6_conveyor_hall` | `amb.z6_conveyor_hall` |
| `room.z6_brine_pool` | `amb.z6_brine_drip` |
| `room.z6_pump_station` | `amb.z6_pump_running` |
| `room.z7_center` | `amb.z7_choir_circle` |

### 6.5 Beleuchtung (rendering-performance, Lichtrichtlinie #123, W-13 #130)
- **Nur LightProfile-Prefabs:** Jedes Lichtprofil im Layout nennt sein Prefab (`fixture`, z. B. `CeilingFluorescent` → `Rendering/Prefabs/LightProfiles/LP_CeilingFluorescent.prefab`) und optional ein zweites (`fixtureSecondary`: Notlicht bei Netz aus, bzw. Akzentlicht in Zonen ohne Netz). Die Zuordnung spiegelt `Rendering/Domain/Lighting/LightingProfileMap.cs`; rendering prüft die Übereinstimmung per Test. Profile ohne `fixture` sind **ambient-only** (`lighting.dark`, `lighting.exterior_sleet_night`, `lighting.sourceless`): keine platzierten Lichter.
- **Relative Intensität:** `Light.intensity = Prefab-Intensität × Profil-intensity`. Die Profilwerte (0,25–3,0) sind Faktoren, keine absoluten URP-Werte.
- **Platzierung** (`RoomLightingPlanner`, engine-frei): je Raum höchstens 4 Hauptleuchten im Raster (Abstand je Fixture: Leuchtstoff 12 m, Panel/Hallenstrahler 14 m, Fluter 20 m, sonst 10 m), plus ein Not-/Akzentlicht. Farbe, Flackern (`FaultyLight`) und Strom (`PoweredLightGroup`) bleiben world.
- **Regeln** (`WorldLightingRules`, gespiegelt aus Renderings `LightingRules`, im Validator und in Domain-Tests): max. 2 schattenfähige Leuchten pro Raum (weitere Instanzen werden auf „keine Schatten“ gesetzt), max. 16 gleichzeitig aktive Echtzeitlichter in einem Raum plus den Räumen hinter seinen Öffnungen (Haupt- und Notlicht zählen bei Netz-Zonen nicht doppelt), nur bekannte Fixture-Arten.
- **Nebel:** je Raum ein lokales Volume (Box-Collider über den Raum, Blend 1 m) mit `HollowBelowFog`, `density` = `fog` des Profils (Quiet Rooms 0), plus je Zonenszene ein globales Basis-Volume (kleinste Raumdichte der Zone). Profile werden je Dichte geteilt (`Environment/Greybox/Fog/GB_VP_Fog_<dichte>.asset`). `HollowBelowFog` gehört rendering; der Generator sucht den Typ per Namen (keine Assembly-Referenz auf rendering).
- Fehlen die `LP_`-Prefabs noch (rendering-Menü *Generate LightProfile Prefabs*, #89), setzt der Generator schattenlose `GB_FallbackLight`s mit derselben relativen Intensität und meldet die fehlenden Prefabs.

### 6.6 Contract-Entscheidungen (ADR-030, Contracts 0.4.0)
- `PlayerRoomChanged` liegt in `HollowBelow.Contracts.World`; world publiziert ihn.
- `IWorldLayoutQuery` (Schlösser je Verbindung, Raum an Position) ist implementiert und registriert; Tür-Prefabs von gameplay-ai lesen ihre Schlösser darüber.
- `FacilityLayout.json` ersetzt die `ZoneDefinition`-ScriptableObjects.

## 7. Asset-Pipeline der Welt

### 7.1 Ordner

```
Assets/_Project/
├─ World/      Code, Daten (Resources/World/FacilityLayout.json), Tests, Editor, Documentation~, Tools~
├─ Levels/     Zonenszenen: Levels/Zones/Z3_Clinical.unity …, Greybox: Levels/Greybox/GB_Z3_Clinical.unity
└─ Environment/
   ├─ Kits/<Kit>/Meshes|Materials|Textures|Prefabs     Modulare Raumsegmente (Wand, Boden, Decke, Tür-, Ecken-, Übergangsmodule)
   ├─ Props/<Bereich>/…                                 Props (SM_/PF_), je Bereich
   ├─ Decals/                                           M_Decal_*, T_Decal_* (Atlas)
   ├─ Materials/Shared/                                 M_Env_* (Trim-Sheets, Tiling), MI_*-Varianten
   ├─ Physics/                                          PM_* Physik-Oberflächen (W-09)
   ├─ Lighting/                                         platzierte LightProfile-Instanzen, Reflection-/Probe-Setups je Zone
   └─ Greybox/Materials/                                GB_M_* (vom Generator)
```

### 7.2 Szenenaufbau je Zone
- Eine Szene je Zone (owner world); Hierarchie: `ZoneRoot` (`ZoneSceneRoot`) → `Geometry/<room.id>` (`RoomMarker`) → `Props`, `Lights (active zone only)`, `Doors` (Sockets + Prefabs von gameplay), `Markers` (Spawns, Trigger), `Audio` (Reverb, Emitter), `NavMesh`.
- Keine Riesenszenen: Räume als Prefab-Gruppen (`PF_Room_<raum>`), Kits als Prefabs; Szene enthält überwiegend Prefab-Instanzen.
- Licht: gebacken/gemischt (ADR durch rendering), Echtzeit nur Taschenlampe + ≤ 2 Schattenlichter; Light-Probe-Gruppen je Raum, Reflection Probes in Räumen mit nassen Böden/Glas.
- Occlusion Culling: Wände/Decken `OccluderStatic`, Props `OccludeeStatic`, Bake je Zonenszene; Türen als Portale (Occlusion Portal an Schleusen und Schutztoren).
- Mesh-Combining nur für statische, nicht interaktive Kleinteil-Cluster derselben Materialien (z. B. Regalinhalte, Rohrbündel); GPU-Instancing für wiederholte Props (Stühle, Betten, Server-Racks, Lichterketten-Birnen).
- Layer (W-12, `Contracts.Ids.GameLayers`, keine Layer-Strings im World-Code): Greybox-/Kit-Geometrie `WorldStatic`, Trigger-/Checkpoint-Volumen `Trigger` (setzen sich in `Awake` selbst), Schalter/Maschinen `Interactable`.
- Collider: Box/Kapsel oder `UCX_`-Low-Poly; nie Render-Mesh als MeshCollider für Props; Wände/Böden: Box-Collider je Modul.

### 7.3 Modulares Kit (Raster laut ASSET_PIPELINE §4)
Raster 0,25 m; Wandmodule 1/2/4 m; Raumhöhen 2,8–3,6 m (Labor 4 m, Hallen 6–12 m); Türöffnung 1,0 × 2,1 m (weitere Maße `ConnectionTypes`); Korridore 2,0–4,0 m; Wandstärke im Layout 2 × 0,2 m. Pivot Ecke/Boden. Jedes Kit enthält: Wand gerade (1/2/4 m), Wand mit Türöffnung (1,0/1,4/1,8/3,0 m), Innen-/Außenecke, Sockel-/Kopfleiste (Trim), Boden 2 × 2 m, Decke 2 × 2 m (mit/ohne Leuchtenausschnitt), Übergang zum Nachbar-Kit, Kabeltrasse, Rohrführung.

### 7.4 LOD und Budgets
LODGroup ab 2.000 Dreiecken, 50 % je Stufe, Cull ≤ 2 % (Kleinteile 4 %); Texel-Dichte 512 px/m (Held-Props 1024, Decken 256); ≤ 3 Materialien je Mesh; ≤ 150 Materialien je Zone; ≤ 40 sichtbare Decals; Content je Frame laut PERFORMANCE_REQUIREMENTS §6 (≤ 1.200 Draw Calls, ≤ 1,5 Mio. Dreiecke, ≤ 16 Echtzeitlichter).

### 7.5 Greybox-Workflow (W-03)
1. Layout in `FacilityLayout.json` ändern.
2. Edit-Mode-Tests / `dotnet test "Assets/_Project/World/Tests/DotNetHarness~/WorldDomainTests.csproj"` → keine Fehler.
3. Unity: *Hollow Below → World → Validate Facility Layout*, *Create Surface Physics Materials*, dann *Generate Blockout Scenes* (idempotent, überschreibt nur `GB_*`-Szenen, backt das NavMesh je Zone), *Add World Scenes To Build Settings*.
4. Licht und Occlusion backen (human-required #75); NavMesh nach Layoutänderungen mit *Bake NavMesh In Open Scenes* erneuern.
5. Karten neu erzeugen: `python3 "Assets/_Project/World/Tools~/render_layout_map.py"`.
6. Art-Szene `{prefix}` ersetzt die Greybox schrittweise; *Audit Open Scenes Against Layout* vor jedem PR.

Der Generator erzeugt (idempotent: Szenen werden am selben Pfad überschrieben, GUIDs bleiben; Materialien und `PM_` werden wiederverwendet): `NavMeshSurface` mit gebackenem NavMesh (`NavMesh_GB_Z*.asset` neben der Szene), `PatrolRouteMarker` je Route, `HideSocket`s in Räumen mit Tag `hiding` (Einbauort für die Versteck-Prefabs von gameplay-ai), Böden/Decken/Wände mit Türöffnungen, begehbare Zwischenpodest-Treppen, farbcodierte Türrahmen (grün offen, rot verschlossen, orange Einweg) mit `DoorSocket`, Schacht-/Aufzugsmarker, `SpawnPoint`s, `StoryTriggerVolume`s, optional `EditorOnly`-Hallvorschau (Standard aus, #116), Lichter aus den Lichtprofilen (`PoweredLightGroup`, `FaultyLight`). Alles trägt `GB_` und ist **keine** fertige Grafik.

## 8. Asset-Liste je Zone (W-07)

Priorität: **A** = für Vertical Slice CH01–CH03 nötig, **B** = für Spielbarkeit aller Kapitel, **C** = Ausschmückung. Quellenvorschläge: **CC0** = Poly Haven / ambientCG (Texturen, HDRIs, einige Modelle; Lizenz CC0, Herkunft in `Assets/ThirdParty/README.md` registrieren lassen), **Scan** = eigene Fotogrammetrie/Fotos, **Blender** = eigene Modellierung (Aufgaben §8.10). Keine Assets aus anderen Spielen, keine Marktplatz-Assets ohne Freigabe (OPEN-03, lead/human).

### 8.1 Materialien und Texturen (geteilt)

| Material (M_Env_*) | Verwendung | Quelle | Textur |
|---|---|---|---|
| Salt_Rock_Raw / _Wet / _Crystal | Stollen, Kavernen, Füllorte | Scan (Salzbergwerk-Fotos) + CC0 Rock als Basis | 2048² Tiling + Detail-Normal |
| Salt_Whitewash | verputzte Füllort-Wände | CC0 Plaster + Salzausblühungs-Maske | 2048² |
| Concrete_Board_Formed / _Stained | Schachthalle, Rampen, Sockel | CC0 | 2048² |
| Shotcrete_Wet | Blindschacht, Rampen | CC0 | 2048² |
| Steel_Painted_Worn (Gelb, Grün, Grau) | Fördergerüst, Geländer, Schaltschränke | CC0 + Trim | Trim-Sheet 2048² |
| Steel_Grating | Laufstege, Förderhalle | CC0 (Alpha) | 1024² |
| Rust_Heavy / _Light | Gerüst, Gleise, Grubenbahn | CC0 | 2048² |
| Timber_Mine_Support | Holzausbau Alte Strecke | CC0 Wood + Scan | 2048² |
| Drywall_Painted (Mint, Weiß, Grau) | Klinik, Signal Lab, Quartiere | CC0 | 1024² + Schmutz-MI |
| Vinyl_Sheet_Coved | Klinikboden mit Hohlkehle | CC0 Linoleum | 1024² |
| Carpet_Tile_Office | Flur A, Verwaltung, Quartiere | CC0 | 1024² |
| Tile_Ceramic_Canteen / _Washroom | Kantine, Küche, Waschraum | CC0 | 1024² |
| Terrazzo_Lobby | Empfang, Signal-Lab-Lobby | CC0 | 2048² |
| Ceiling_Grid_Tile (+ _WaterDamaged) | abgehängte Decken | CC0 + Blender | 1024² |
| Acoustic_Foam / MuMetal_Panel | Quiet Rooms, VOX-Kabine, Studio | Blender + CC0 | 1024² |
| Glass_Wired / Glass_Clean / Glass_Dirty | Türfenster, Observation, Lobby | Shader (rendering) + Schmutzmaske | 512² |
| Stainless_Brushed | Küche, Labor, Kabinen | CC0 | 1024² |
| Rubber_Mat_Ribbed | Schleuse, Korb | CC0 | 1024² |
| Asphalt_Wet / Forest_Floor_Mud / Moss | Oberfläche | CC0 | 2048² |
| Brick_Altbau / Wallpaper_Old | Studio-Treppenhaus, Erinnerung | CC0 + Scan | 1024² |

Decals (Atlas `T_Decal_Env_*`): Wasserfahnen, Salzausblühungen, Rostläufe, Schmutzkanten (Boden/Wand), Schuh-/Stiefelabdrücke (nass, Matsch, barfuß), Schleifspuren, Kratzspuren (Türinnenseite), Blut (Tropfen, Wischspur, Hand – nur an begründeten Orten), Klebeband-Markierungen (Ines), Kreidepfeile/Kreidemarkierungen (Lotte, Steiger), Warnschilder (ARBITER-Siegel, „Betreten verboten“, Bergbau-Sicherheitszeichen), Kabelbinder-/Bohrlöcher.

### 8.2 z0_studio (CH00)
| Asset | Prio | Budget | Quelle |
|---|---|---|---|
| Kit Altbau (Wand, Tür, Fenster mit Laibung, Treppe Holz, Geländer) | B | Kit 0,5–4 k | Blender |
| Studio-Schreibtisch, Bürostuhl, 2 Monitore, Studiomonitore + Stative, Audio-Interface, Kopfhörer (Held-Prop) | B | 1–8 k / HP 10–20 k | Blender |
| Anrufbeantworter (Held-Prop, LED, Kassette) | A | 10 k | Blender |
| Pinnwand + Papier-Atlas (Zeitungsausschnitt, Haftnotizen) | B | < 1 k | Blender + Textur-Atlas |
| Sprecherkabine (Akustikschaum, Mikrofon, Poppschutz, Notenpult) | B | 1–8 k | Blender |
| Küchenzeile, Obstschale, Brief (Held-Prop) | C | 1–8 k | Blender |

### 8.3 z1_headframe (CH01)
| Asset | Prio | Budget | Quelle |
|---|---|---|---|
| Fördergerüst (Stahlfachwerk ~40 m, Seilscheiben, Seile) – Hero-Struktur mit LOD + Impostor | A | 30–60 k LOD0 | Blender (Referenz: reale Doppelstreben-Fördergerüste) |
| Schachthalle-Kit (Stahlträger, Wellblech, Fensterband, Rolltor) | A | Kit | Blender |
| Förderkorb (Gitter, Haltestange, Notruftelefon, Schachttor) – Interior für Set-Piece | A | 15 k | Blender |
| Bedienpult mit Zifferneingabe (Held-Prop) | A | 10 k | Blender |
| Maschendrahtzaun + Pfosten + Stacheldraht (modular, Alpha) inkl. aufgeschnittenes Segment | A | < 1 k / Segment | Blender |
| Wachhäuschen (Container) + Interior (Radiator, Thermoskanne, Logbuch, Monitore) | B | 8 k | Blender |
| Lampenstube: Kleiderkörbe an Ketten (instanziert), Lampenregal, Spinde | B | < 1 k je Instanz | Blender |
| Wald: Fichte/Buche (3 Varianten + LOD/Billboard), Unterholz, Steine, Baumstümpfe | A | 2–8 k | CC0/SpeedTree-frei (Blender + CC0 Rinde) |
| Auto (Kombi, Scheibenwischer animiert), Geländewagen-Spuren-Decals | B | 15 k | Blender |
| Paletten, Salzhaufen mit Plane, Container mit Aldane-Logo | C | 1–4 k | Blender |
| VFX: Schneeregen, Atemhauch, Dampf aus Lüftungsöffnung | A | Partikel ≤ 2.000 | rendering/VFX |

### 8.4 z2_level1 (CH02)
| Asset | Prio | Budget | Quelle |
|---|---|---|---|
| Kit Füllort (Salzwand verputzt, Stahlbogenausbau, Gitter) | A | Kit | Blender + Scan |
| Kit Aldane-Innenausbau (Trockenbau, Glastrennwand, Rasterdecke, Teppich/Fliese) | A | Kit | Blender |
| Drehkreuze + Badge-Leser (eines verbogen), Röntgengerät, Ablageschalen | A | 4–8 k | Blender |
| Stahlspinde (Variante offen/aufgebrochen), Funkgerät + Ladegerät (Held-Prop) | A | 2 k / HP 10 k | Blender |
| Empfangstresen, Besucherbuch (HP), Terminal, Postfächer, Kunstpflanze | A | 1–8 k | Blender |
| Lichtdecke (Leuchtfelder mit Diffusor, verschmutzt) | A | 1 k / Modul | Blender |
| Getränkeautomat (Licht, Geräusch), Wandlautsprecher | A | 4 k | Blender |
| Quartier-Set: Bett, Schrank (Versteck), Schreibtisch, Stuhl, Regal; Personalisierungs-Props (Fotos, Poster, Wäsche, Puzzle, Handy, Energy-Drinks, Werkzeugkoffer, Lötkolben, Diktiergerät) | A | 1–4 k | Blender |
| Kantine: Tische, Stühle (instanziert), Tabletts mit verdorbenem Essen (Atlas), Ausgabetresen, Säulen | A | 1–4 k | Blender |
| Großküche: Herd, Arbeitsflächen Edelstahl, Konserven (frisch/alt), Kühlraumregale | B | 2–8 k | Blender |
| Waschraum: Waschbecken, Spiegel mit Klebeband, Kabinen | C | 2 k | Blender |
| Treppenschacht-Kit (Stahltreppe, Podest, Geländer, Notausgangsleuchte) | A | Kit | Blender |

### 8.5 z3_clinical (CH03)
| Asset | Prio | Budget | Quelle |
|---|---|---|---|
| Kit Klinik (Wände mint, Hohlkehle, Handlauf, Drahtglas-Türfenster) | A | Kit | Blender |
| Klinikschleuse mit Pegelanzeige (VU-Balken, emissiv), Gummidichtungen | A | 6 k | Blender |
| Schwesternstation: Tresen, Terminal, Medikamentenwagen, Infusionsständer, Rollstuhl (umgestürzt) | A | 2–8 k | Blender |
| Probandenzimmer-Set: Bett mit Fixiergurten (in Folie), Fernseher, Nachttisch, Wandzeichnung brennende Wohnung (Decal), Lüftungsgitter (S02, abschraubbar) | A | 1–6 k | Blender |
| Teos Stimmgabeln (Set), Kassettenrekorder; Ines' Klebeband-Decals; Benedikts Walkman | A | < 1 k / HP | Blender |
| Observationsraum: Monitorwand (Render-Texture-tauglich, mit rendering), Einwegspiegel | A | 8 k | Blender |
| MEG-Kammer (Quiet Room): Mu-Metall-Paneele, Tresortür doppelt, MEG-Helm über Liegestuhl, Schlafsack/Vorräte (QR2) | A | 15–25 k | Blender |
| Behandlungsraum: Abrufstuhl mit Kopfstütze, Kopfhörer, Monitor | B | 15 k | Blender |
| Aktenraum: Hängeregistratur, Ordner (instanziert), Leselampe | B | 1–4 k | Blender |
| Probenlabor: Zentrifugen, Probenständer, Kühl-/Tiefkühlgeräte (−80 °C), Sicherheitswerkbank, UV-Röhren | B | 2–8 k | Blender |

### 8.6 z4_signal_lab (CH04)
| Asset | Prio | Budget | Quelle |
|---|---|---|---|
| Kit Signal Lab (Glas, Edelstahl, Doppelboden, Kabelpritschen) | B | Kit | Blender |
| VOX-Lesekabine (Spiegel der Studio-Kabine), VOX-Konsole, Eck-Lautsprecher | B | 8–15 k | Blender |
| Korpus-Archiv: Festplattenregale (instanziert), Wellenform-Ausdrucke (Atlas) | B | 1–4 k | Blender |
| Serverhalle: Racks (GPU-Instancing, LOD), Kaltgang-Einhausung, Rack 9 offen (HP) | B | 4 k / Rack | Blender |
| Array-Steuerung: Großbildschirm, Pulte | B | 8 k | Blender |
| Hochsicherheitsschleuse: Kartenleser, Flutlicht, ARBITER-Beschilderung | B | 4 k | Blender |
| Abrufkabine: Stuhl unter Haube, Drucker | B | 12 k | Blender |
| Blindschacht-Station: Korb, Grubentelefon, Seilfahrtordnung (Schild) | B | 8 k | Blender |

### 8.7 z5_memory (CH05)
| Asset | Prio | Budget | Quelle |
|---|---|---|---|
| Wohnung 2017: Flur/Wohnzimmer-Kit, Tapete (sichtbar kachelnd), Möbel ohne Feindetail, Fernseher | B | 1–4 k | Blender |
| Labor 2020: Variante des Behandlungsraums (sauber, neu) | B | – (Wiederverwendung) | Material-Varianten |
| Kapelle: Bänke, Klavier (nur Kollision/Akustik), Rauch-/Feuer-VFX für Wohnung | C | 2 k | Blender |

### 8.8 z6_galleries (CH06)
| Asset | Prio | Budget | Quelle |
|---|---|---|---|
| Kit Salzstrecke (gekrümmte Module 4 × 4 m, Firste, Stöße, Sohle mit Fahrspuren) | B | Kit | Blender + Scan |
| Lichterketten an der Firste (Birnen instanziert, emissiv) | B | < 0,5 k | Blender |
| Wettertüren (Stahl, schwer) | B | 6 k | Blender |
| Umspannwerk: Transformatoren, Schaltschränke, Hauptgrubenlüfter (Rotor animiert) | B | 8–20 k | Blender |
| Array-Hauptschalter (Schrank beschädigt), Oseis Leiche (Charakter-Asset gameplay/story) | B | 8 k | Blender |
| Förderhalle: Bandanlage (modular), Bunkertrichter, Laufstege, Treppen | B | Kit | Blender |
| Solebecken (Wasser-Shader rendering), Salzkristall-Cluster | C | 2–6 k | Blender |
| Alte Strecke: Holzausbau-Rahmen (instanziert), Grubenbahngleise, Hunt (Förderwagen), Holzwettertür | B | 1–4 k | Blender |
| Pumpenkammer: Kreiselpumpen, Rohre, Sumpfgitter | C | 4–8 k | Blender |
| Sicherheitsposten: Pult, Monitore, Funkgerät-Ladestation | B | 4 k | Blender |
| Abstiegsrampe (breit, Leitplanken, Reflektoren) | B | Kit | Blender |

### 8.9 z7_choir (CH07)
| Asset | Prio | Budget | Quelle |
|---|---|---|---|
| Kaverne (Hero-Mesh in Segmenten, Kristallflächen, LOD) | B | 60–120 k gesamt | Blender + Scan |
| Wandler-Arrays auf Stativen (instanziert), Kabelbündel | B | 2–4 k | Blender |
| Zentrum: Verkabelungsgestell für Saal, Stühle/Haltegestelle der Elf | B | 8 k | Blender |
| VOX-Relaisstation (Container-Interior) | C | 8 k | Blender |

### 8.10 Blender-Modellierungsaufgaben (Spezifikation)

Für jede Aufgabe gilt: Maßstab 1 m, Y-up-Export (FBX, „Apply Transform“), Pivot laut ASSET_PIPELINE §4, UV0 ohne Überlappung für Unikate / Trim-UVs für Kits, UV1 für Lightmaps, LODs als `_LOD0.._LOD2`, Collider `UCX_`, Namen nach §3, Texturen 512 px/m.

| # | Aufgabe | Referenz | Abnahme |
|---|---|---|---|
| B-01 | Kit Salzstrecke (gerade 4 m, Kurve 15°/30°, T-Kreuzung, Querschlag-Anschluss, Ende) | Fotos Salzbergwerk (Firste, Stöße, Bohrlöcher) | Nahtlos auf 0,25-m-Raster, ≤ 4 k je Modul |
| B-02 | Fördergerüst + Schachthalle | reale Fördergerüste (Doppelstrebe) | LOD0 ≤ 60 k, Impostor für Fernsicht |
| B-03 | Förderkorb (Interior, 2 Etagen) | Personenkorb Schachtförderung | ≤ 15 k, Türgitter animierbar |
| B-04 | Kit Aldane-Innenausbau (Trockenbau, Glas, Rasterdecke) | Labor-/Bürobau 2015 | Kit-Regeln §7.3 |
| B-05 | Kit Klinik + MEG-Kammer | MEG-Labore (geschirmte Räume) | Tresortür mit Scharnier-Pivot |
| B-06 | Quartier-Set + Personalisierungs-Atlas | – | 1 Material je Set |
| B-07 | Kantine/Küche-Set | Werkskantine | Instancing-tauglich |
| B-08 | Server-Rack + Racks-Reihe | Rechenzentrum | ≤ 4 k, LOD2 als Box |
| B-09 | Bandanlage + Bunker + Laufstege | Salzförderung untertage | modular 2/4 m |
| B-10 | Kaverne Resonance Chamber | Abbaukammern Salz | segmentiert für Culling |

## 9. Offene Punkte und Abhängigkeiten
- **Contracts 0.2.0** umgesetzt: `IHumField`/`HumIntensityChanged` (§5a), `AudioZoneChanged`, `CheckpointReached`, `SurfaceIds`/`PM_` (§5b). Die `PM_`-Assets entstehen per Editor-Menü (kein Editor in der Cloud-Session).
- **Unity-Editor nicht verfügbar** in Cloud-Sessions: Generator, Szenen, Bakes und Unity-Kompilierung → human-required-Issue (Abschnitt 7.5). Code ist gegen Contracts/Core und Unity-API-Stubs kompiliert und getestet, nicht im Editor.
- **Kanon-Details** (Zimmerbelegung Malik/Tell, Probenlabor-Dokumente) als Vorschlag an story-audio.
