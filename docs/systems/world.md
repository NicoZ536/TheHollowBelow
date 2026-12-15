# System: World & Environment (`world-environment`)

**Owner:** world-environment · **Branch:** `agent/world-environment` · **Contracts:** 0.1.0 (0.2.0 angekündigt, siehe §9)
**Kanon:** ADR-020 (Grube Kaltbrunn, Zonen `z0_studio` … `z7_choir`), `STORY_BIBLE.md` §3/§6, `LEVEL_NARRATIVE_BEATS.md` (story-audio)

Weiterführend (im eigenen Bereich, von Unity ignoriert):
- Leveldesign und Environmental Storytelling je Zone: [`Assets/_Project/World/Documentation~/LEVEL_DESIGN.md`](../../Assets/_Project/World/Documentation~/LEVEL_DESIGN.md)
- Greybox-Pläne je Ebene: [`Assets/_Project/World/Documentation~/maps/`](../../Assets/_Project/World/Documentation~/maps/)

---

## 1. Überblick

| Baustein | Ort | Zweck |
|---|---|---|
| `FacilityLayout.json` | `World/Resources/World/` | **Einzige Datenquelle** der Welt: Zonen, Räume (Rechteck, Boden, Höhe, Bereich, Licht, Tags, Gewährungen), Verbindungen (Typ, Schloss, Rückrichtung), Stromnetze, Lichtprofile, Spawns, Trigger |
| `HollowBelow.World.Domain` | `World/Domain/` | Engine-frei: Parser, Validator, Progressions-Solver, Zonen-Graph, Streaming-Planer, Treppenplaner, Greybox-Geometrie, Flackermuster |
| `HollowBelow.World` | `World/Runtime/` | Unity-Schicht: Services (Streaming, Strom, Spawns, Trigger-Gedächtnis, Flicker-Treiber, Zonen-Ambience) und Komponenten |
| `HollowBelow.World.Editor` | `World/Editor/` | Greybox-Generator, Layout-Validierung, Szenen-Audit, Build-Settings-Helfer |
| Tests | `World/Tests/Domain` (Unity + .NET-Harness), `World/Tests/EditMode` (Unity) | 40 Domain- und 9 Service-Tests |
| Harness | `World/Tests/DotNetHarness~/WorldDomainTests.csproj` | `dotnet test` außerhalb Unity, von `Tools/ci/run_harnesses.py` gefunden |

**Abweichung von ARCHITECTURE §10.11 (begründet):** Statt je Zone einer `ZoneDefinition`-ScriptableObject-Instanz liegen die Zonendaten (ID, Szene, Nachbarn implizit über Verbindungen, Ambience-ID, Speicherbudget) in `FacilityLayout.json`. Grund: Cloud-Sessions können keine `.asset`-Instanzen zuverlässig erzeugen, die JSON-Datei ist diff- und reviewbar und wird vollständig automatisch validiert. Ein SO-Wrapper kann ergänzt werden, falls Designer im Inspector arbeiten sollen (Vorschlag an lead per Issue).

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
                "unpowered": { "color": "#F2EEE6", "intensity": 0.6, "flicker": "none" }, "fog": 0.0, "behavior": "quiet_room" }],
  "spawns":  [{ "id": "spawn.z3_watcher_observation", "room": "room.z3_observation", "kind": "enemy", "archetype": "watcher" }],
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
| `LevelStreamingService` | `ILevelStreamingService` | Ortet den Spieler alle 0,2 s über die Raumvolumen des Layouts (`IPlayerLocator`, keine Trigger-Collider nötig), veröffentlicht `PlayerRoomChanged` und aktiviert die Zone. `StreamingPlanner` hält aktive Zone + nächstgelegene erreichbare Nachbarn (Distanz Spieler → Verbindung; Points of no Return nicht rückwärts) innerhalb von 3 Zonen / 1.100 MB. Eine Szenenoperation zugleich, Entladen vor Laden. Szene `{prefix}`, sonst `GB_{prefix}`. `ZoneStateChanged`: Unloaded → Loading → Loaded → Active. |
| `ZoneSceneRoot` | – | Wurzel jeder Zonenszene; schaltet teure Inhalte (Echtzeitlichter, VFX, Emitter) nur in der aktiven Zone ein. Statische Geometrie bleibt sichtbar (keine Löcher durch offene Türen). |
| `PowerGridService` | `IPowerGridService`, `ISaveable("world.power")` | Netze aus dem Layout; speichert nur Abweichungen vom Startzustand; `PowerStateChanged` bei jeder wirksamen Änderung, auch beim Laden/Neues Spiel. |
| `SpawnPointRegistry`, `SpawnPoint` | `ISpawnPointRegistry` | Exakte Transforms aus geladenen Szenen; Fallback auf Raummitte aus dem Layout, damit der Session-Flow beim Laden zuerst die Zone streamen kann (`TryGetZoneOfSpawn`). |
| `StoryTriggerVolume`, `TriggerMemory` | publiziert `StoryTriggerActivated`; `ISaveable("world.triggers")` | Einmalig/wiederholbar, Verweilzeit, Pflicht-/Sperr-Flags (`IStoryState`). Einmalige Trigger bleiben nach dem Laden verbraucht. Spielererkennung über `IPlayerLocator.PlayerRoot`. |
| `PoweredLightGroup` | nutzt `IPowerGridService`, `PowerStateChanged` | Hauptlichter + Emission bei Strom, Notlichter ohne Strom. |
| `FaultyLight`, `FlickerDriver` | nutzt `ISettingsService` (`a11y.reduce_flashing`) | Ein Tick für alle defekten Leuchten, Distanz-Culling 30 m, allokationsfrei; `FlickerPattern` (Domain) deterministisch, photosensitiv-sicher. |
| `TriggeredLightReaction` | `StoryTriggerActivated` | Licht-Schockmomente (Blackout, Surge, Chase) auf eine Lichtgruppe, danach Rückkehr zum echten Stromzustand. |
| `PowerSwitch` | `IInteractable` | Schalter/Maschinen (Owner world laut Contract): Schalten mit Flag-Bedingungen, `NoiseEvent` (Maschine, 25 m), Sound über `IAudioCueService`. |
| `ZoneAmbienceDirector` | `IAudioCueService`, `ZoneStateChanged` | Spielt die Zonen-Ambience (`amb.*`) mit Überblendung. Inaktiv ohne Audio-Service. story-audio kann ihn ersetzen (§6). |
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
- Gameplay-Trigger (Checkpoint, Audio-Zone) folgen mit Contracts 0.2.0 (`CheckpointReached`, `AudioZoneChanged`, W-09 #68).

### 6.3 Gegner-Spawns (gameplay-ai)
- Marker `spawn.*` mit `kind: enemy` und `archetype` (listener, watcher, hunter) in den Räumen laut Manifest; gameplay-ai entscheidet über Aktivierung, Routen, Anzahl (≤ 4 aktiv).
- world liefert NavMesh (NavMeshSurface je Zonenszene, Bake per human-required-Issue) und `enemy_patrol`-Tags als Hinweis auf Patrouillenräume.

### 6.4 Audio-Zonen (story-audio)
- Zonen-Ambience-ID je Zone (§2). Raumakustik: `AudioReverbZone` je Raum mit Preset aus dem Raumtyp (Generator, `ReverbFor`). Story-audio kann Presets/Mixer-Snapshots überschreiben.
- Audio-Zonen-IDs je Raum (W-09): Vorschlag `audiozone.<zone>_<raumtyp>` sobald `AudioZoneChanged` in Contracts 0.2.0 existiert; bis dahin liefert `PlayerRoomChanged` (world-Event) Raum- und Zonen-ID.
- Quiet Rooms (`quiet_room`-Tag): Volumen für `IHumField` (W-08 #67), sobald der Contract veröffentlicht ist.

### 6.5 Beleuchtungszonen (rendering-performance)
- rendering besitzt Technik (URP-Asset, LightProfile-Prefabs, Post, Volumes-Profile); world platziert nur erlaubte Lichttypen.
- Lichtprofile im Layout (`lightingProfiles`, 38 Stück) definieren Farbe/Intensität/Flackern mit und ohne Strom, Nebeldichte und Sonderverhalten. Bitte an rendering: Mapping Profil → LightProfile-Prefab + lokales Volume (Nebel) bestätigen; `RoomMarker.FogDensity` liefert den Wert je Raum.
- Budgetregeln §8.

### 6.6 Neue Contract-Vorschläge (lead-architecture, interface-change)
1. `PlayerRoomChanged(previousRoomId, roomId, zoneId)` nach `HollowBelow.Contracts.World` übernehmen (derzeit in `HollowBelow.World`).
2. `IWorldLayoutQuery` (Schloss einer Tür, Raum an Position, Zone eines Spawns).
3. Bestätigung, dass `FacilityLayout.json` die `ZoneDefinition`-SOs ersetzt (§1).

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
- Collider: Box/Kapsel oder `UCX_`-Low-Poly; nie Render-Mesh als MeshCollider für Props; Wände/Böden: Box-Collider je Modul.

### 7.3 Modulares Kit (Raster laut ASSET_PIPELINE §4)
Raster 0,25 m; Wandmodule 1/2/4 m; Raumhöhen 2,8–3,6 m (Labor 4 m, Hallen 6–12 m); Türöffnung 1,0 × 2,1 m (weitere Maße `ConnectionTypes`); Korridore 2,0–4,0 m; Wandstärke im Layout 2 × 0,2 m. Pivot Ecke/Boden. Jedes Kit enthält: Wand gerade (1/2/4 m), Wand mit Türöffnung (1,0/1,4/1,8/3,0 m), Innen-/Außenecke, Sockel-/Kopfleiste (Trim), Boden 2 × 2 m, Decke 2 × 2 m (mit/ohne Leuchtenausschnitt), Übergang zum Nachbar-Kit, Kabeltrasse, Rohrführung.

### 7.4 LOD und Budgets
LODGroup ab 2.000 Dreiecken, 50 % je Stufe, Cull ≤ 2 % (Kleinteile 4 %); Texel-Dichte 512 px/m (Held-Props 1024, Decken 256); ≤ 3 Materialien je Mesh; ≤ 150 Materialien je Zone; ≤ 40 sichtbare Decals; Content je Frame laut PERFORMANCE_REQUIREMENTS §6 (≤ 1.200 Draw Calls, ≤ 1,5 Mio. Dreiecke, ≤ 16 Echtzeitlichter).

### 7.5 Greybox-Workflow (W-03)
1. Layout in `FacilityLayout.json` ändern.
2. Edit-Mode-Tests / `dotnet test "Assets/_Project/World/Tests/DotNetHarness~/WorldDomainTests.csproj"` → keine Fehler.
3. Unity: *Hollow Below → World → Validate Facility Layout*, dann *Generate Blockout Scenes* (idempotent, überschreibt nur `GB_*`-Szenen), *Add World Scenes To Build Settings*.
4. Licht/NavMesh/Occlusion backen (human-required-Issue).
5. Karten neu erzeugen: `python3 "Assets/_Project/World/Tools~/render_layout_map.py"`.
6. Art-Szene `{prefix}` ersetzt die Greybox schrittweise; *Audit Open Scenes Against Layout* vor jedem PR.

Der Generator erzeugt: Böden/Decken/Wände mit Türöffnungen, begehbare Zwischenpodest-Treppen, farbcodierte Türrahmen (grün offen, rot verschlossen, orange Einweg) mit `DoorSocket`, Schacht-/Aufzugsmarker, `SpawnPoint`s, `StoryTriggerVolume`s, `AudioReverbZone`s, Lichter aus den Lichtprofilen (`PoweredLightGroup`, `FaultyLight`). Alles trägt `GB_` und ist **keine** fertige Grafik.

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
- **Contracts 0.2.0** (angekündigt von lead, ADR-020 ff.): `IHumField` (W-08 #67), `CheckpointReached`/`AudioZoneChanged`, SurfaceIds/PM_ (W-09 #68). Daten sind vorbereitet (`quiet_room`-Tags, Checkpoint-Spawns, Ambience je Zone); Implementierung folgt nach Veröffentlichung.
- **Unity-Editor nicht verfügbar** in Cloud-Sessions: Generator, Szenen, Bakes und Unity-Kompilierung → human-required-Issue (Abschnitt 7.5). Code ist gegen Contracts/Core und Unity-API-Stubs kompiliert und getestet, nicht im Editor.
- **Kanon-Details** (Zimmerbelegung Malik/Tell, Probenlabor-Dokumente) als Vorschlag an story-audio.
