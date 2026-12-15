# Task Board

> Owner: `lead-architecture`. Primär sind die **GitHub Issues**; dieses Board ist die Lead-Übersicht.
> Stand: 2026-12-15, **Koordinationszyklus 5**. Sessions ändern diese Datei nicht.

## Meilensteine

| Meilenstein | Ziel | Status |
|-------------|------|--------|
| **M0 Foundation** | Gerüst, Core, Contracts, CI, Grundsysteme mit Tests, Editor-Verifikation | **aktiv** |
| M1 Vertical Slice | CH00–CH02 (Studio, Wald/Fördergerüst, Ebene −1) in Zielqualität, ≥ 30 FPS auf MacBook Neo | geplant |
| M2 Content Alpha | Alle Kapitel CH00–CH07, alle Gegner, vier Enden | geplant |
| M3 Beta | Feinschliff, Lokalisierung, Accessibility, Performance-Pass | geplant |
| M4 Release Candidate | Signierter, notarisierter Build | geplant |

## Session-Status (Zyklus 5, Abschluss der Offline-Phase)

| Session | Gemergte PRs | Fertig (Code) | Offen – nur mit Unity/Hardware | Nächste Priorität |
|---------|--------------|---------------|--------------------------------|-------------------|
| lead-architecture | #49 … #137 | L-01, L-02, L-04, L-05, L-07–L-14 | L-03 Bootstrap im Editor (nach H-01) | L-03, dann M1-Planung |
| rendering-performance | #90, #103, #113, #136, #139 | R-01–R-10 (R-02: Werkzeuge) | #89 Pipeline-Assets und Kalibrierung, #129 R-02-Messung | #129, ADR-003 mit Messwerten |
| gameplay-ai | #93, #112, #115, #132 | G-01–G-15 | Sandbox-Szene im Editor | M1-Inhalte |
| world-environment | #77, #107, #120, #133 | W-01–W-13 | #75 Szenen, Bakes, EditMode-Tests | #75 |
| story-audio | #91, #105, #122, #128, #138 | S-01–S-12 | #127 Inhaltsimport, AudioMixer, Messung | #127 |
| qa-integration | #106 | Q-01, Q-03–Q-08 | Q-02 Unity-CI (wartet auf H-03) | Q-02 |
| human | – | – | **H-01 Unity-Erststart**, H-02 LFS, H-03 CI-Lizenz, H-04 (OPEN-01–07), H-05 Neo-Baseline | H-01 |

**main nach Zyklus 5:** Contracts 0.7.0, 8/8 Harnesses, **794 Tests** grün, 47 Assemblies, Struktur fehlerfrei. Unity-Compile, Editor-Generatoren und alle Messungen auf dem MacBook Neo sind **nicht verifiziert** (H-01, H-05).

## Schnittstellen-Status (Interface-Gate, ADR-027)

Alle für M0/M1 nötigen sessionsübergreifenden Abhängigkeiten sind seit **Contracts 0.7.0** definiert (0.7.0: Setting-Key Inhaltswarnung, Zeitskala beim Core; 0.6.0: Session-Flow, Layer; 0.3.0: Gegnerzustände, Spannungsphase – ADR-029; 0.4.0: Räume, Layout-Abfrage – ADR-030; 0.5.0: Inhaltsanzeige, Tonbandanalyse, Gegner-Marker, gfx-Keys) – keine Aufgabe ist
interface-gesperrt. Neue Abhängigkeiten → `interface-change`-Issue, Aufgabe ruht bis zum Vertrag.

| Abhängigkeit | Vertrag | Liefert → Nutzt |
|--------------|---------|-----------------|
| Kopplung | `ICouplingState`, `CouplingChanged`, `CouplingThresholds` | gameplay → story, rendering, AI |
| Hum-Feld / Quiet Rooms | `IHumField`, `HumIntensityChanged` | world → gameplay, story |
| Zonen / Kapitel / Gegner / Flächen | `ZoneIds`, `ChapterIds`, `EnemyIds`, `SurfaceIds` | lead → alle |
| Speichern | `SaveSlots`, `CheckpointReached`, `AutosaveRequested` | gameplay (einziger Schreiber) ← world, story; Flow lädt |
| Rätsel ↔ Terminals | `IPuzzleQuery`, `PuzzleSolved` | gameplay → story, world |
| Feldrekorder / Funk | `EquipmentUsed` | gameplay (Input) → story |
| Raumakustik | `AudioZoneChanged` | world → story |
| Gegnernähe (Hunter-Funk, Musik) | `NearestEnemyChanged` | gameplay → story, rendering |
| Gegnerzustände (Atem/Vokalisation) | `EnemyStateChanged` | gameplay → story |
| Spannungsphase (einziger Taktgeber) | `TensionPhaseChanged` | gameplay → story, rendering |
| Räume, Schlossdaten | `PlayerRoomChanged`, `IWorldLayoutQuery` | world → gameplay, story, QA |
| Gegner-Spawns, Patrouillen | `IEnemySpawnMarkers` | world → gameplay |
| Session-Flow (Menüs) | `ISessionFlow`, `SessionFlowFailed` | lead → rendering (UI), QA |
| Layer, Kollisionen | `GameLayers` | lead → alle |
| Dokument-/Aufnahme-Anzeige, Tonbandanalyse | `ContentViewRequested`, `AudioAnalysisChanged` | gameplay → story |
| UI-Stil | R-08 UI-Theme (öffentliches Asset) | rendering → gameplay (HUD), story (Untertitel/Terminals) – Struktur darf vorher entstehen |

## Sofort startbar (Abhängigkeiten erfüllt)

- **human:** H-01 [#8](https://github.com/NicoZ536/TheHollowBelow/issues/8) (P0), H-02 [#9](https://github.com/NicoZ536/TheHollowBelow/issues/9) (P1), H-03 [#10](https://github.com/NicoZ536/TheHollowBelow/issues/10) (P0), H-04 [#11](https://github.com/NicoZ536/TheHollowBelow/issues/11) (P1), H-05 [#12](https://github.com/NicoZ536/TheHollowBelow/issues/12) (P1)

**Integrations-Issues #51–#55:** erledigt.

## Aufgaben je Session

### Lead Architecture (`lead-architecture`, Label `agent:lead`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status | Notiz |
|----|-------|------|---------|--------------|--------|-------|
| L-03 | [#3](https://github.com/NicoZ536/TheHollowBelow/issues/3) | P0 | Editor-Verifikation des Bootstraps auswerten und Compile-Fehler beheben | H-01 [#8](https://github.com/NicoZ536/TheHollowBelow/issues/8) | ⏳ wartet auf Abhängigkeit |  |
| L-06 | [#6](https://github.com/NicoZ536/TheHollowBelow/issues/6) | P1 | M0-Integrationszyklus: PR-Reviews, Merges, Konfliktlösung | L-02 [#2](https://github.com/NicoZ536/TheHollowBelow/issues/2) | 🔧 in Arbeit (Branch) | Zyklus 2 abgeschlossen |
| L-01 | [#1](https://github.com/NicoZ536/TheHollowBelow/issues/1) | P0 | Projektgrundlage: Core, Contracts, CI, Dokumentation | – | ✅ erledigt | Issue geschlossen |
| L-02 | [#2](https://github.com/NicoZ536/TheHollowBelow/issues/2) | P0 | GitHub-Koordination: Labels, Milestones, Issues, Agent-Branches | L-01 [#1](https://github.com/NicoZ536/TheHollowBelow/issues/1) | ✅ erledigt | Issue geschlossen |
| L-07 | [#7](https://github.com/NicoZ536/TheHollowBelow/issues/7) | P0 | Contracts.Testing: Fakes für alle Contract-Interfaces | L-01 [#1](https://github.com/NicoZ536/TheHollowBelow/issues/1) | ✅ erledigt | Issue geschlossen |
| L-08 | [#61](https://github.com/NicoZ536/TheHollowBelow/issues/61) | P0 | Contracts 0.2.0, ADR-020–027, Layout-Check, Harness-Fix | – | ✅ erledigt | Issue geschlossen |
| L-04 | [#4](https://github.com/NicoZ536/TheHollowBelow/issues/4) | P1 | Session-Flow: Neues Spiel, Laden, Tod → Checkpoint (lädt nur, ADR-022) | L-07 [#7](https://github.com/NicoZ536/TheHollowBelow/issues/7) | ✅ erledigt | Flow + ISessionFlow (Contracts 0.6.0), 17 Tests |
| L-05 | [#5](https://github.com/NicoZ536/TheHollowBelow/issues/5) | P1 | Layer, Physik-Matrix und Zeit-Einstellungen per Editor-Tool | L-03 [#3](https://github.com/NicoZ536/TheHollowBelow/issues/3) | ✅ erledigt | Guard: Layer/Matrix/Timestep; Unity-Lauf mit H-01 |
| L-09 | [#62](https://github.com/NicoZ536/TheHollowBelow/issues/62) | P1 | Kanon-Abgleich nach Story-Überführung | S-01 [#35](https://github.com/NicoZ536/TheHollowBelow/issues/35) | ✅ erledigt | Kanon konsistent (INTEGRATION_LOG Zyklus 4) |
| L-10 | [#72](https://github.com/NicoZ536/TheHollowBelow/issues/72) | P1 | Gemeinsame Frame-Statistik im Core (ADR-028) | – | ✅ erledigt | Issue geschlossen |
| L-12 | [#100](https://github.com/NicoZ536/TheHollowBelow/issues/100) | P1 | Contracts 0.5.0 (#87, #88, #92, IEnemySpawnMarkers) und ADR-031 | – | ✅ erledigt | Issue geschlossen |
| L-13 | [#111](https://github.com/NicoZ536/TheHollowBelow/issues/111) | P1 | Session-Flow, Guard-Erweiterungen, Kanon-Abgleich (Zyklus 4) | – | ✅ erledigt | Issue geschlossen |
| L-14 | [#118](https://github.com/NicoZ536/TheHollowBelow/issues/118) | P1 | Konsistenz-Audit und SDK-Pin (ADR-032) | – | ✅ erledigt | Issue geschlossen |
| L-11 | [#99](https://github.com/NicoZ536/TheHollowBelow/issues/99) | P2 | Windows-Zweitplattform vorbereiten (ADR-031) | – | ✅ erledigt | Guard D3D12 fertig; Build-Profil mit Q-04 |

### Rendering & Performance (`rendering-performance`, Label `agent:rendering`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status | Notiz |
|----|-------|------|---------|--------------|--------|-------|
| R-01 | [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13) | P0 | URP-Assets und Quality-Tiers per Editor-Generator | – | ✅ erledigt | PR #90/#136; Editor-Lauf #89 |
| R-04 | [#16](https://github.com/NicoZ536/TheHollowBelow/issues/16) | P0 | IPerformanceMonitor und Debug-Overlay | – | ✅ erledigt | PR #90 |
| R-02 | [#14](https://github.com/NicoZ536/TheHollowBelow/issues/14) | P1 | Rendering-Path- und Upscaler-Evaluation (ADR-003) | R-01 [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13), Q-03 [#45](https://github.com/NicoZ536/TheHollowBelow/issues/45) | ✅ erledigt | Werkzeuge PR #136; Messung #129 (Mensch) |
| R-03 | [#15](https://github.com/NicoZ536/TheHollowBelow/issues/15) | P1 | IQualityService und automatische Grafikoptimierung | R-01 [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13) | ✅ erledigt | PR #90/#103 |
| R-05 | [#17](https://github.com/NicoZ536/TheHollowBelow/issues/17) | P1 | Wahrnehmungseffekte: Distortion-Requests und Kopplungsstufen | R-01 [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13) | ✅ erledigt | PR #136 |
| R-06 | [#18](https://github.com/NicoZ536/TheHollowBelow/issues/18) | P1 | UI-Shell: Hauptmenü, Pause, Optionen, Laden/Speichern | G-01 [#20](https://github.com/NicoZ536/TheHollowBelow/issues/20) | ✅ erledigt | PR #139 |
| R-08 | [#63](https://github.com/NicoZ536/TheHollowBelow/issues/63) | P1 | UI-Theme als öffentliches Asset | – | ✅ erledigt | PR #113 |
| R-09 | [#97](https://github.com/NicoZ536/TheHollowBelow/issues/97) | P1 | Neue gfx.*-Keys (#87) anbinden | – | ✅ erledigt | PR #103 |
| R-10 | [#110](https://github.com/NicoZ536/TheHollowBelow/issues/110) | P1 | Menüs an ISessionFlow anbinden | R-06 [#18](https://github.com/NicoZ536/TheHollowBelow/issues/18) | ✅ erledigt | PR #139 |
| R-07 | [#19](https://github.com/NicoZ536/TheHollowBelow/issues/19) | P2 | Licht-Richtlinien und LightProfile-Prefabs | R-01 [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13) | ✅ erledigt | PR #136 |

### Gameplay & AI (`gameplay-ai`, Label `agent:gameplay-ai`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status | Notiz |
|----|-------|------|---------|--------------|--------|-------|
| G-01 | [#20](https://github.com/NicoZ536/TheHollowBelow/issues/20) | P0 | Input-System: Actions-Asset, Input-Reader, Input-Lock, Rebinding | – | ✅ erledigt | Issue geschlossen |
| G-02 | [#21](https://github.com/NicoZ536/TheHollowBelow/issues/21) | P0 | Player Controller und First-Person-Kamera | G-01 [#20](https://github.com/NicoZ536/TheHollowBelow/issues/20) | ✅ erledigt | Issue geschlossen |
| G-03 | [#22](https://github.com/NicoZ536/TheHollowBelow/issues/22) | P0 | Interaktionssystem, Türen und Pickups | G-02 [#21](https://github.com/NicoZ536/TheHollowBelow/issues/21), L-07 [#7](https://github.com/NicoZ536/TheHollowBelow/issues/7) | ✅ erledigt | Issue geschlossen |
| G-04 | [#23](https://github.com/NicoZ536/TheHollowBelow/issues/23) | P0 | Item-System und Inventar | – | ✅ erledigt | Issue geschlossen |
| G-09 | [#64](https://github.com/NicoZ536/TheHollowBelow/issues/64) | P0 | Kopplung: ICouplingState, Quiet Cap, CouplingChanged | – | ✅ erledigt | Issue geschlossen |
| G-05 | [#24](https://github.com/NicoZ536/TheHollowBelow/issues/24) | P1 | Gesundheit, Verletzungen, Stress | G-02 [#21](https://github.com/NicoZ536/TheHollowBelow/issues/21) | ✅ erledigt | Issue geschlossen |
| G-06 | [#25](https://github.com/NicoZ536/TheHollowBelow/issues/25) | P1 | Wahrnehmung und Geräuschmodell | G-02 [#21](https://github.com/NicoZ536/TheHollowBelow/issues/21) | ✅ erledigt | Issue geschlossen |
| G-07 | [#26](https://github.com/NicoZ536/TheHollowBelow/issues/26) | P1 | KI-Framework, AI-Director (Threat, NearestEnemy) und Listener v1 | G-06 [#25](https://github.com/NicoZ536/TheHollowBelow/issues/25) | ✅ erledigt | AI-Core laut Session fertig, 9 Zustände in Arbeit |
| G-10 | [#65](https://github.com/NicoZ536/TheHollowBelow/issues/65) | P1 | Watcher v1 und Hunter v1 | G-07 [#26](https://github.com/NicoZ536/TheHollowBelow/issues/26), G-09 [#64](https://github.com/NicoZ536/TheHollowBelow/issues/64) | ✅ erledigt | Issue geschlossen |
| G-11 | [#66](https://github.com/NicoZ536/TheHollowBelow/issues/66) | P1 | Contract-Anbindung 0.2.0 | G-04 [#23](https://github.com/NicoZ536/TheHollowBelow/issues/23) | ✅ erledigt | Issue geschlossen |
| G-12 | [#95](https://github.com/NicoZ536/TheHollowBelow/issues/95) | P1 | Contracts 0.5.0 übernehmen | W-11 [#98](https://github.com/NicoZ536/TheHollowBelow/issues/98) | ✅ erledigt | PR #112 |
| G-13 | [#108](https://github.com/NicoZ536/TheHollowBelow/issues/108) | P1 | Todeszähler beim Laden durch den Flow übernehmen | – | ✅ erledigt | Issue geschlossen |
| G-15 | [#131](https://github.com/NicoZ536/TheHollowBelow/issues/131) | P1 | Taschenlampe nach LP_Flashlight-Spezifikation (#124) | – | ✅ erledigt | Issue geschlossen |
| G-08 | [#27](https://github.com/NicoZ536/TheHollowBelow/issues/27) | P2 | HUD: Interaktionsprompt, Item-Feedback, Rettungsuhr | G-03 [#22](https://github.com/NicoZ536/TheHollowBelow/issues/22), G-05 [#24](https://github.com/NicoZ536/TheHollowBelow/issues/24), R-08 [#63](https://github.com/NicoZ536/TheHollowBelow/issues/63) | ✅ erledigt | PR #112 |
| G-14 | [#117](https://github.com/NicoZ536/TheHollowBelow/issues/117) | P2 | SandboxWorldServices auf Editor/Development beschränken | – | ✅ erledigt | Issue geschlossen |

### World & Environment (`world-environment`, Label `agent:world`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status | Notiz |
|----|-------|------|---------|--------------|--------|-------|
| W-01 | [#28](https://github.com/NicoZ536/TheHollowBelow/issues/28) | P0 | Zonen-Framework und Level-Streaming | – | ✅ erledigt | PR #77, ADR-030 |
| W-02 | [#29](https://github.com/NicoZ536/TheHollowBelow/issues/29) | P0 | Spawnpunkte, Stromnetz, Story-Trigger | – | ✅ erledigt | PR #77 gemergt |
| W-08 | [#67](https://github.com/NicoZ536/TheHollowBelow/issues/67) | P0 | IHumField: Hum- und Quiet-Room-Volumen | – | ✅ erledigt | PR #77 gemergt |
| W-03 | [#30](https://github.com/NicoZ536/TheHollowBelow/issues/30) | P1 | Modular-Kit-Spezifikation und datengetriebener Level-Builder | – | ✅ erledigt | PR #107 (Generator-Lauf #75) |
| W-04 | [#31](https://github.com/NicoZ536/TheHollowBelow/issues/31) | P1 | Greybox CH00–CH02: z0_studio, z1_headframe (Wald), z2_level1 | W-01 [#28](https://github.com/NicoZ536/TheHollowBelow/issues/28), W-03 [#30](https://github.com/NicoZ536/TheHollowBelow/issues/30) | ✅ erledigt | PR #107 Generator; Szenen-Erzeugung #75 |
| W-06 | [#33](https://github.com/NicoZ536/TheHollowBelow/issues/33) | P1 | Welt-Licht-Controller (Strom, Flackern, Photosensitivität) | W-02 [#29](https://github.com/NicoZ536/TheHollowBelow/issues/29), R-07 [#19](https://github.com/NicoZ536/TheHollowBelow/issues/19) | ✅ erledigt | PR #77 gemergt |
| W-09 | [#68](https://github.com/NicoZ536/TheHollowBelow/issues/68) | P1 | Trigger und Flächen: Checkpoints, Audio-Zonen, Physik-Materialien | W-03 [#30](https://github.com/NicoZ536/TheHollowBelow/issues/30) | ✅ erledigt | PR #77 gemergt |
| W-11 | [#98](https://github.com/NicoZ536/TheHollowBelow/issues/98) | P1 | IEnemySpawnMarkers implementieren | – | ✅ erledigt | PR #107 |
| W-13 | [#130](https://github.com/NicoZ536/TheHollowBelow/issues/130) | P1 | Lichtprofile und Nebel nach Rendering-Richtlinien (#123) | – | ✅ erledigt | Issue geschlossen |
| W-05 | [#32](https://github.com/NicoZ536/TheHollowBelow/issues/32) | P2 | Greybox CH03: z3_clinical inkl. Quiet Rooms | W-03 [#30](https://github.com/NicoZ536/TheHollowBelow/issues/30), W-08 [#67](https://github.com/NicoZ536/TheHollowBelow/issues/67) | ✅ erledigt | PR #107; Szenen-Erzeugung #75 |
| W-07 | [#34](https://github.com/NicoZ536/TheHollowBelow/issues/34) | P2 | Environment-Art-Plan je Zone | – | ✅ erledigt | PR #77 gemergt |
| W-10 | [#73](https://github.com/NicoZ536/TheHollowBelow/issues/73) | P2 | Benchmark-Kamerapfade | W-04 [#31](https://github.com/NicoZ536/TheHollowBelow/issues/31) | ✅ erledigt | PR #77 gemergt |
| W-12 | [#109](https://github.com/NicoZ536/TheHollowBelow/issues/109) | P2 | Layer-Konstanten aus Contracts verwenden | – | ✅ erledigt | Issue geschlossen |

### Story & Audio (`story-audio`, Label `agent:story-audio`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status | Notiz |
|----|-------|------|---------|--------------|--------|-------|
| S-01 | [#35](https://github.com/NicoZ536/TheHollowBelow/issues/35) | P0 | Story-Kanon überführen: docs/narrative, Stable IDs, Skripte CH03–CH07 | – | ✅ erledigt | Issue geschlossen |
| S-02 | [#36](https://github.com/NicoZ536/TheHollowBelow/issues/36) | P0 | Story-State und Story-Event-System | L-07 [#7](https://github.com/NicoZ536/TheHollowBelow/issues/7) | ✅ erledigt | Issue geschlossen |
| S-03 | [#37](https://github.com/NicoZ536/TheHollowBelow/issues/37) | P0 | Lokalisierung (de/en) | – | ✅ erledigt | Issue geschlossen |
| S-04 | [#38](https://github.com/NicoZ536/TheHollowBelow/issues/38) | P0 | Audio-Framework: IAudioCueService, Mixer, Snapshots | – | ✅ erledigt | Issue geschlossen |
| S-05 | [#39](https://github.com/NicoZ536/TheHollowBelow/issues/39) | P1 | Musik- und Ambience-System mit Leitmotiven | S-04 [#38](https://github.com/NicoZ536/TheHollowBelow/issues/38) | ✅ erledigt | Issue geschlossen |
| S-06 | [#40](https://github.com/NicoZ536/TheHollowBelow/issues/40) | P1 | Untertitel und Geräusch-Untertitel | S-03 [#37](https://github.com/NicoZ536/TheHollowBelow/issues/37), R-08 [#63](https://github.com/NicoZ536/TheHollowBelow/issues/63) | ✅ erledigt | Issue geschlossen |
| S-07 | [#41](https://github.com/NicoZ536/TheHollowBelow/issues/41) | P1 | Dokumente, Audio-Logs und Terminals | S-02 [#36](https://github.com/NicoZ536/TheHollowBelow/issues/36), S-03 [#37](https://github.com/NicoZ536/TheHollowBelow/issues/37), R-08 [#63](https://github.com/NicoZ536/TheHollowBelow/issues/63) | ✅ erledigt | Issue geschlossen |
| S-09 | [#69](https://github.com/NicoZ536/TheHollowBelow/issues/69) | P1 | HorrorDirector integrieren (ADR-025) | S-04 [#38](https://github.com/NicoZ536/TheHollowBelow/issues/38) | ✅ erledigt | Issue geschlossen |
| S-10 | [#70](https://github.com/NicoZ536/TheHollowBelow/issues/70) | P1 | Feldrekorder und Funkgerät (ADR-024) | S-04 [#38](https://github.com/NicoZ536/TheHollowBelow/issues/38) | ✅ erledigt | Issue geschlossen |
| S-11 | [#96](https://github.com/NicoZ536/TheHollowBelow/issues/96) | P1 | ContentViewRequested und AudioAnalysisChanged konsumieren | S-07 [#41](https://github.com/NicoZ536/TheHollowBelow/issues/41) | ✅ erledigt | Issue geschlossen |
| S-12 | [#125](https://github.com/NicoZ536/TheHollowBelow/issues/125) | P1 | Fehlende UI-Lokalisierungs-Keys und Key-Abdeckungstest | – | ✅ erledigt | PR #128, #138 |
| S-08 | [#42](https://github.com/NicoZ536/TheHollowBelow/issues/42) | P2 | Audio-Asset-Liste und Beschaffungsplan | – | ✅ erledigt | Issue geschlossen |

### QA & Integration (`qa-integration`, Label `agent:qa`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status | Notiz |
|----|-------|------|---------|--------------|--------|-------|
| Q-02 | [#44](https://github.com/NicoZ536/TheHollowBelow/issues/44) | P1 | Unity-CI aktivieren und pflegen | H-03 [#10](https://github.com/NicoZ536/TheHollowBelow/issues/10) | ⏳ wartet auf Abhängigkeit |  |
| Q-01 | [#43](https://github.com/NicoZ536/TheHollowBelow/issues/43) | P0 | Testinfrastruktur und Teststandards | L-07 [#7](https://github.com/NicoZ536/TheHollowBelow/issues/7) | ✅ erledigt | Issue geschlossen |
| Q-03 | [#45](https://github.com/NicoZ536/TheHollowBelow/issues/45) | P0 | Benchmark-System | R-04 [#16](https://github.com/NicoZ536/TheHollowBelow/issues/16) | ✅ erledigt | Issue geschlossen |
| Q-08 | [#94](https://github.com/NicoZ536/TheHollowBelow/issues/94) | P0 | QA-Harness an den Rendering-Umzug anpassen | – | ✅ erledigt | Issue geschlossen |
| Q-04 | [#46](https://github.com/NicoZ536/TheHollowBelow/issues/46) | P1 | Build-Pipeline macOS | L-03 [#3](https://github.com/NicoZ536/TheHollowBelow/issues/3) | ✅ erledigt | Issue geschlossen |
| Q-05 | [#47](https://github.com/NicoZ536/TheHollowBelow/issues/47) | P1 | Integrationstests M0 | Q-01 [#43](https://github.com/NicoZ536/TheHollowBelow/issues/43), G-03 [#22](https://github.com/NicoZ536/TheHollowBelow/issues/22), S-02 [#36](https://github.com/NicoZ536/TheHollowBelow/issues/36), W-02 [#29](https://github.com/NicoZ536/TheHollowBelow/issues/29), G-11 [#66](https://github.com/NicoZ536/TheHollowBelow/issues/66), W-09 [#68](https://github.com/NicoZ536/TheHollowBelow/issues/68) | ✅ erledigt | Issue geschlossen |
| Q-07 | [#71](https://github.com/NicoZ536/TheHollowBelow/issues/71) | P1 | Integrationszyklus automatisieren | – | ✅ erledigt | Issue geschlossen |
| Q-06 | [#48](https://github.com/NicoZ536/TheHollowBelow/issues/48) | P2 | Abnahme-Checklisten: M0, Accessibility, Performance | – | ✅ erledigt | Issue geschlossen |

### Mensch (Editor/Gerät) (`human`, Label `human-required`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status | Notiz |
|----|-------|------|---------|--------------|--------|-------|
| H-01 | [#8](https://github.com/NicoZ536/TheHollowBelow/issues/8) | P0 | Unity 6.3 LTS installieren und Projekt zum ersten Mal öffnen | L-01 [#1](https://github.com/NicoZ536/TheHollowBelow/issues/1) | 🟢 startbar |  |
| H-03 | [#10](https://github.com/NicoZ536/TheHollowBelow/issues/10) | P0 | Unity-Lizenz-Secrets für CI hinterlegen | – | 🟢 startbar |  |
| H-02 | [#9](https://github.com/NicoZ536/TheHollowBelow/issues/9) | P1 | Git LFS einrichten und Kontingent prüfen | – | 🟢 startbar |  |
| H-04 | [#11](https://github.com/NicoZ536/TheHollowBelow/issues/11) | P1 | Offene Entscheidungen OPEN-01 … OPEN-05 treffen | – | 🟢 startbar |  |
| H-05 | [#12](https://github.com/NicoZ536/TheHollowBelow/issues/12) | P1 | Baseline-Messung auf dem MacBook Neo | R-02 [#14](https://github.com/NicoZ536/TheHollowBelow/issues/14), Q-03 [#45](https://github.com/NicoZ536/TheHollowBelow/issues/45) | 🟢 startbar |  |

## Pflege

- Lead aktualisiert dieses Board in jedem Koordinationszyklus (L-06) anhand von Issues, PRs, Statusdateien und Merge-Simulation.
- Neue Aufgaben entstehen als Issue (Vorlage „Aufgabe“) mit Session-Label, Priorität und Meilenstein.
