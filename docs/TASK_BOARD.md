# Task Board

> Owner: `lead-architecture`. Primär sind die **GitHub Issues**; dieses Board ist die Lead-Übersicht.
> Stand: 2026-12-15, **Koordinationszyklus 2**. Sessions ändern diese Datei nicht.

## Meilensteine

| Meilenstein | Ziel | Status |
|-------------|------|--------|
| **M0 Foundation** | Gerüst, Core, Contracts, CI, Grundsysteme mit Tests, Editor-Verifikation | **aktiv** |
| M1 Vertical Slice | CH00–CH02 (Studio, Wald/Fördergerüst, Ebene −1) in Zielqualität, ≥ 30 FPS auf MacBook Neo | geplant |
| M2 Content Alpha | Alle Kapitel CH00–CH07, alle Gegner, vier Enden | geplant |
| M3 Beta | Feinschliff, Lokalisierung, Accessibility, Performance-Pass | geplant |
| M4 Release Candidate | Signierter, notarisierter Build | geplant |

## Session-Status (Zyklus 2)

| Session | Branch-Stand | Basis main? | Fertig | Blockiert durch | Nächste Priorität |
|---------|--------------|-------------|--------|-----------------|-------------------|
| lead-architecture | auf main | ja | L-01, L-02, L-07, L-08, L-10 | H-01 (Unity-Verifikation) | L-06 Integration, L-04 Session-Flow |
| rendering-performance | 4 Commits, alles unter `Assets/HollowBelow/` | **nein** | – (R-01/R-03/R-04 weit, Kalibrierungs-Benchmark, Shader-/Compile-Checks) | **eigene Strukturfehler:** doppelter Assembly-Name, zweite Wurzel (61 Dateien), 74 fehlende .meta | **#51** (Merge-Blocker), dann R-04/R-03, R-08 |
| gameplay-ai | 6 Commits, main gemergt, Domain-Assemblies | ja | – (G-02–G-05, G-07 inkl. Listener/Watcher/Hunter weit; 101 Tests) | – | PR nach main, dann G-09 Kopplung, G-11 |
| world-environment | PR #77: FacilityLayout (8 Zonen, 81 Räume), Streaming, Strom, Trigger, Greybox-Generator | nein (mergt konfliktfrei) | – (W-01/W-02/W-06/W-07 weit) | PR #77: Harness fehlt (CI rot), doppelte Ambience entfernen, Contracts 0.4.0 übernehmen | PR #77 fertigstellen, dann W-08 Hum-Feld (P0) |
| story-audio | 2 Commits auf `agent/story-audio`, main gemergt, Kanon in docs/narrative | ja | Story-Bibel (ADR-020) | fehlendes Harness-Projekt (#59) – 96 Tests laufen in keiner CI | Harness, PR nach main, S-02/S-04/S-09/S-10 |
| qa-integration | 5 Commits, main gemergt; 70 Tests | ja | – (Q-01/Q-03 weit, Zyklus-2-Bericht) | 2 versehentlich geänderte Lead-Dateien zurücknehmen | PR nach main, Q-07, Q-03 nach ADR-028 |
| human | – | – | – | – | **H-01 Unity-Erststart**, H-03 CI-Lizenz, H-04 Entscheidungen inkl. OPEN-06 Story-Kanon |

**Gesamt-Merge-Simulation (Zyklus 2, 14:00 UTC):** main + Lead-Änderungen + alle gepushten Session-Branches mergen **konfliktfrei**.
4/4 Harnesses grün: **333 Tests** (Lead 104, Gameplay 101, QA 70, Rendering 58); Story/Audio (96 Tests laut QA) ohne Harness →
CI rot bis #59 erledigt. Merge-Blocker nur noch rendering-performance (#51): doppelter Assembly-Name `HollowBelow.Rendering`,
zweite Wurzel `Assets/HollowBelow/`, 74 fehlende `.meta`.

## Schnittstellen-Status (Interface-Gate, ADR-027)

Alle für M0/M1 nötigen sessionsübergreifenden Abhängigkeiten sind seit **Contracts 0.4.0** definiert (0.3.0: Gegnerzustände, Spannungsphase – ADR-029; 0.4.0: Räume, Layout-Abfrage – ADR-030) – keine Aufgabe ist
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
| UI-Stil | R-08 UI-Theme (öffentliches Asset) | rendering → gameplay (HUD), story (Untertitel/Terminals) – Struktur darf vorher entstehen |

## Sofort startbar (Abhängigkeiten erfüllt)

- **lead-architecture:** L-04 [#4](https://github.com/NicoZ536/TheHollowBelow/issues/4) (P1)
- **rendering-performance:** R-08 [#63](https://github.com/NicoZ536/TheHollowBelow/issues/63) (P1)
- **gameplay-ai:** G-01 [#20](https://github.com/NicoZ536/TheHollowBelow/issues/20) (P0), G-09 [#64](https://github.com/NicoZ536/TheHollowBelow/issues/64) (P0)
- **world-environment:** W-03 [#30](https://github.com/NicoZ536/TheHollowBelow/issues/30) (P1), W-08 [#67](https://github.com/NicoZ536/TheHollowBelow/issues/67) (P0)
- **story-audio:** S-03 [#37](https://github.com/NicoZ536/TheHollowBelow/issues/37) (P0), S-08 [#42](https://github.com/NicoZ536/TheHollowBelow/issues/42) (P2)
- **qa-integration:** Q-06 [#48](https://github.com/NicoZ536/TheHollowBelow/issues/48) (P2), Q-07 [#71](https://github.com/NicoZ536/TheHollowBelow/issues/71) (P1)
- **human:** H-01 [#8](https://github.com/NicoZ536/TheHollowBelow/issues/8) (P0), H-02 [#9](https://github.com/NicoZ536/TheHollowBelow/issues/9) (P1), H-03 [#10](https://github.com/NicoZ536/TheHollowBelow/issues/10) (P0), H-04 [#11](https://github.com/NicoZ536/TheHollowBelow/issues/11) (P1)

**Vor allem anderen (P0):** Integrations-Issues [#51](https://github.com/NicoZ536/TheHollowBelow/issues/51) (rendering-performance), [#52](https://github.com/NicoZ536/TheHollowBelow/issues/52) (qa-integration), [#53](https://github.com/NicoZ536/TheHollowBelow/issues/53) (gameplay-ai), [#54](https://github.com/NicoZ536/TheHollowBelow/issues/54) (world-environment), [#55](https://github.com/NicoZ536/TheHollowBelow/issues/55) (story-audio).

## Aufgaben je Session

### Lead Architecture (`lead-architecture`, Label `agent:lead`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status | Notiz |
|----|-------|------|---------|--------------|--------|-------|
| L-03 | [#3](https://github.com/NicoZ536/TheHollowBelow/issues/3) | P0 | Editor-Verifikation des Bootstraps auswerten und Compile-Fehler beheben | H-01 [#8](https://github.com/NicoZ536/TheHollowBelow/issues/8) | ⏳ wartet auf Abhängigkeit |  |
| L-04 | [#4](https://github.com/NicoZ536/TheHollowBelow/issues/4) | P1 | Session-Flow: Neues Spiel, Laden, Tod → Checkpoint (lädt nur, ADR-022) | L-07 [#7](https://github.com/NicoZ536/TheHollowBelow/issues/7) | 🟢 startbar |  |
| L-05 | [#5](https://github.com/NicoZ536/TheHollowBelow/issues/5) | P1 | Layer, Physik-Matrix und Zeit-Einstellungen per Editor-Tool | L-03 [#3](https://github.com/NicoZ536/TheHollowBelow/issues/3) | ⏳ wartet auf Abhängigkeit |  |
| L-06 | [#6](https://github.com/NicoZ536/TheHollowBelow/issues/6) | P1 | M0-Integrationszyklus: PR-Reviews, Merges, Konfliktlösung | L-02 [#2](https://github.com/NicoZ536/TheHollowBelow/issues/2) | 🔧 in Arbeit (Branch) | Zyklus 2 abgeschlossen |
| L-09 | [#62](https://github.com/NicoZ536/TheHollowBelow/issues/62) | P1 | Kanon-Abgleich nach Story-Überführung | S-01 [#35](https://github.com/NicoZ536/TheHollowBelow/issues/35) | ⏳ wartet auf Abhängigkeit |  |
| L-01 | [#1](https://github.com/NicoZ536/TheHollowBelow/issues/1) | P0 | Projektgrundlage: Core, Contracts, CI, Dokumentation | – | ✅ erledigt |  |
| L-02 | [#2](https://github.com/NicoZ536/TheHollowBelow/issues/2) | P0 | GitHub-Koordination: Labels, Milestones, Issues, Agent-Branches | L-01 [#1](https://github.com/NicoZ536/TheHollowBelow/issues/1) | ✅ erledigt |  |
| L-07 | [#7](https://github.com/NicoZ536/TheHollowBelow/issues/7) | P0 | Contracts.Testing: Fakes für alle Contract-Interfaces | L-01 [#1](https://github.com/NicoZ536/TheHollowBelow/issues/1) | ✅ erledigt |  |
| L-08 | [#61](https://github.com/NicoZ536/TheHollowBelow/issues/61) | P0 | Contracts 0.2.0, ADR-020–027, Layout-Check, Harness-Fix | – | ✅ erledigt |  |
| L-10 | [#72](https://github.com/NicoZ536/TheHollowBelow/issues/72) | P1 | Gemeinsame Frame-Statistik im Core (ADR-028) | – | ✅ erledigt |  |

### Rendering & Performance (`rendering-performance`, Label `agent:rendering`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status | Notiz |
|----|-------|------|---------|--------------|--------|-------|
| R-01 | [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13) | P0 | URP-Assets und Quality-Tiers per Editor-Generator | – | 🔧 in Arbeit (Branch) | UrpSettingsApplier auf Branch, Umzug nötig (#51) |
| R-04 | [#16](https://github.com/NicoZ536/TheHollowBelow/issues/16) | P0 | IPerformanceMonitor und Debug-Overlay | – | 🔧 in Arbeit (Branch) | FrameTimingSampler/PerformanceOverlay auf Branch |
| R-02 | [#14](https://github.com/NicoZ536/TheHollowBelow/issues/14) | P1 | Rendering-Path- und Upscaler-Evaluation (ADR-003) | R-01 [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13), Q-03 [#45](https://github.com/NicoZ536/TheHollowBelow/issues/45) | ⏳ wartet auf Abhängigkeit |  |
| R-03 | [#15](https://github.com/NicoZ536/TheHollowBelow/issues/15) | P1 | IQualityService und automatische Grafikoptimierung | R-01 [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13) | 🔧 in Arbeit (Branch) | GraphicsSettingsService/Adaptive auf Branch; muss ISettingsService + QualityTier nutzen |
| R-05 | [#17](https://github.com/NicoZ536/TheHollowBelow/issues/17) | P1 | Wahrnehmungseffekte: Distortion-Requests und Kopplungsstufen | R-01 [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13) | ⏳ wartet auf Abhängigkeit |  |
| R-06 | [#18](https://github.com/NicoZ536/TheHollowBelow/issues/18) | P1 | UI-Shell: Hauptmenü, Pause, Optionen, Laden/Speichern | G-01 [#20](https://github.com/NicoZ536/TheHollowBelow/issues/20) | ⏳ wartet auf Abhängigkeit |  |
| R-08 | [#63](https://github.com/NicoZ536/TheHollowBelow/issues/63) | P1 | UI-Theme als öffentliches Asset | – | 🟢 startbar |  |
| R-07 | [#19](https://github.com/NicoZ536/TheHollowBelow/issues/19) | P2 | Licht-Richtlinien und LightProfile-Prefabs | R-01 [#13](https://github.com/NicoZ536/TheHollowBelow/issues/13) | ⏳ wartet auf Abhängigkeit |  |

### Gameplay & AI (`gameplay-ai`, Label `agent:gameplay-ai`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status | Notiz |
|----|-------|------|---------|--------------|--------|-------|
| G-01 | [#20](https://github.com/NicoZ536/TheHollowBelow/issues/20) | P0 | Input-System: Actions-Asset, Input-Reader, Input-Lock, Rebinding | – | 🟢 startbar |  |
| G-02 | [#21](https://github.com/NicoZ536/TheHollowBelow/issues/21) | P0 | Player Controller und First-Person-Kamera | G-01 [#20](https://github.com/NicoZ536/TheHollowBelow/issues/20) | 🔧 in Arbeit (Branch) | PlayerMovementModel/CameraMotion auf Branch (77 Tests grün) |
| G-03 | [#22](https://github.com/NicoZ536/TheHollowBelow/issues/22) | P0 | Interaktionssystem, Türen und Pickups | G-02 [#21](https://github.com/NicoZ536/TheHollowBelow/issues/21), L-07 [#7](https://github.com/NicoZ536/TheHollowBelow/issues/7) | 🔧 in Arbeit (Branch) | InteractionSystem, Türen, Verstecke auf Branch |
| G-04 | [#23](https://github.com/NicoZ536/TheHollowBelow/issues/23) | P0 | Item-System und Inventar | – | 🔧 in Arbeit (Branch) | Inventar-Domain auf Branch |
| G-09 | [#64](https://github.com/NicoZ536/TheHollowBelow/issues/64) | P0 | Kopplung: ICouplingState, Quiet Cap, CouplingChanged | – | 🟢 startbar |  |
| G-05 | [#24](https://github.com/NicoZ536/TheHollowBelow/issues/24) | P1 | Gesundheit, Verletzungen, Stress | G-02 [#21](https://github.com/NicoZ536/TheHollowBelow/issues/21) | 🔧 in Arbeit (Branch) | PlayerVitals auf Branch |
| G-06 | [#25](https://github.com/NicoZ536/TheHollowBelow/issues/25) | P1 | Wahrnehmung und Geräuschmodell | G-02 [#21](https://github.com/NicoZ536/TheHollowBelow/issues/21) | ⏳ wartet auf Abhängigkeit |  |
| G-07 | [#26](https://github.com/NicoZ536/TheHollowBelow/issues/26) | P1 | KI-Framework, AI-Director (Threat, NearestEnemy) und Listener v1 | G-06 [#25](https://github.com/NicoZ536/TheHollowBelow/issues/25) | 🔧 in Arbeit (Branch) | AI-Core laut Session fertig, 9 Zustände in Arbeit |
| G-10 | [#65](https://github.com/NicoZ536/TheHollowBelow/issues/65) | P1 | Watcher v1 und Hunter v1 | G-07 [#26](https://github.com/NicoZ536/TheHollowBelow/issues/26), G-09 [#64](https://github.com/NicoZ536/TheHollowBelow/issues/64) | ⏳ wartet auf Abhängigkeit |  |
| G-11 | [#66](https://github.com/NicoZ536/TheHollowBelow/issues/66) | P1 | Contract-Anbindung 0.2.0 | G-04 [#23](https://github.com/NicoZ536/TheHollowBelow/issues/23) | ⏳ wartet auf Abhängigkeit |  |
| G-08 | [#27](https://github.com/NicoZ536/TheHollowBelow/issues/27) | P2 | HUD: Interaktionsprompt, Item-Feedback, Rettungsuhr | G-03 [#22](https://github.com/NicoZ536/TheHollowBelow/issues/22), G-05 [#24](https://github.com/NicoZ536/TheHollowBelow/issues/24), R-08 [#63](https://github.com/NicoZ536/TheHollowBelow/issues/63) | ⏳ wartet auf Abhängigkeit |  |

### World & Environment (`world-environment`, Label `agent:world`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status | Notiz |
|----|-------|------|---------|--------------|--------|-------|
| W-01 | [#28](https://github.com/NicoZ536/TheHollowBelow/issues/28) | P0 | Zonen-Framework und Level-Streaming | – | 🔧 in Arbeit (Branch) | PR #77 (FacilityLayout.json statt ZoneDefinition-SO, ADR-030) |
| W-02 | [#29](https://github.com/NicoZ536/TheHollowBelow/issues/29) | P0 | Spawnpunkte, Stromnetz, Story-Trigger | – | 🔧 in Arbeit (Branch) | PR #77 |
| W-08 | [#67](https://github.com/NicoZ536/TheHollowBelow/issues/67) | P0 | IHumField: Hum- und Quiet-Room-Volumen | – | 🟢 startbar |  |
| W-03 | [#30](https://github.com/NicoZ536/TheHollowBelow/issues/30) | P1 | Modular-Kit-Spezifikation und datengetriebener Level-Builder | – | 🟢 startbar |  |
| W-04 | [#31](https://github.com/NicoZ536/TheHollowBelow/issues/31) | P1 | Greybox CH00–CH02: z0_studio, z1_headframe (Wald), z2_level1 | W-01 [#28](https://github.com/NicoZ536/TheHollowBelow/issues/28), W-03 [#30](https://github.com/NicoZ536/TheHollowBelow/issues/30) | ⏳ wartet auf Abhängigkeit |  |
| W-06 | [#33](https://github.com/NicoZ536/TheHollowBelow/issues/33) | P1 | Welt-Licht-Controller (Strom, Flackern, Photosensitivität) | W-02 [#29](https://github.com/NicoZ536/TheHollowBelow/issues/29), R-07 [#19](https://github.com/NicoZ536/TheHollowBelow/issues/19) | 🔧 in Arbeit (Branch) | PR #77 (photosensitiv-sichere Flackermuster) |
| W-09 | [#68](https://github.com/NicoZ536/TheHollowBelow/issues/68) | P1 | Trigger und Flächen: Checkpoints, Audio-Zonen, Physik-Materialien | W-03 [#30](https://github.com/NicoZ536/TheHollowBelow/issues/30) | ⏳ wartet auf Abhängigkeit |  |
| W-05 | [#32](https://github.com/NicoZ536/TheHollowBelow/issues/32) | P2 | Greybox CH03: z3_clinical inkl. Quiet Rooms | W-03 [#30](https://github.com/NicoZ536/TheHollowBelow/issues/30), W-08 [#67](https://github.com/NicoZ536/TheHollowBelow/issues/67) | ⏳ wartet auf Abhängigkeit |  |
| W-07 | [#34](https://github.com/NicoZ536/TheHollowBelow/issues/34) | P2 | Environment-Art-Plan je Zone | – | 🔧 in Arbeit (Branch) | PR #77 (Asset-Liste in docs/systems/world.md) |
| W-10 | [#73](https://github.com/NicoZ536/TheHollowBelow/issues/73) | P2 | Benchmark-Kamerapfade | W-04 [#31](https://github.com/NicoZ536/TheHollowBelow/issues/31) | ⏳ wartet auf Abhängigkeit |  |

### Story & Audio (`story-audio`, Label `agent:story-audio`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status | Notiz |
|----|-------|------|---------|--------------|--------|-------|
| S-01 | [#35](https://github.com/NicoZ536/TheHollowBelow/issues/35) | P0 | Story-Kanon überführen: docs/narrative, Stable IDs, Skripte CH03–CH07 | – | 🔧 in Arbeit (Branch) | Bibel + CH00–CH02 auf Branch claude/dreamy-hawking-8qq94b |
| S-02 | [#36](https://github.com/NicoZ536/TheHollowBelow/issues/36) | P0 | Story-State und Story-Event-System | L-07 [#7](https://github.com/NicoZ536/TheHollowBelow/issues/7) | 🔧 in Arbeit (Branch) | NarrativeState/DialogueRunner auf Branch |
| S-03 | [#37](https://github.com/NicoZ536/TheHollowBelow/issues/37) | P0 | Lokalisierung (de/en) | – | 🟢 startbar |  |
| S-04 | [#38](https://github.com/NicoZ536/TheHollowBelow/issues/38) | P0 | Audio-Framework: IAudioCueService, Mixer, Snapshots | – | 🔧 in Arbeit (Branch) | Audio-Core (Attenuation, Occlusion, Ducking, Music-SM) auf Branch, 92 Tests |
| S-05 | [#39](https://github.com/NicoZ536/TheHollowBelow/issues/39) | P1 | Musik- und Ambience-System mit Leitmotiven | S-04 [#38](https://github.com/NicoZ536/TheHollowBelow/issues/38) | ⏳ wartet auf Abhängigkeit |  |
| S-06 | [#40](https://github.com/NicoZ536/TheHollowBelow/issues/40) | P1 | Untertitel und Geräusch-Untertitel | S-03 [#37](https://github.com/NicoZ536/TheHollowBelow/issues/37), R-08 [#63](https://github.com/NicoZ536/TheHollowBelow/issues/63) | ⏳ wartet auf Abhängigkeit |  |
| S-07 | [#41](https://github.com/NicoZ536/TheHollowBelow/issues/41) | P1 | Dokumente, Audio-Logs und Terminals | S-02 [#36](https://github.com/NicoZ536/TheHollowBelow/issues/36), S-03 [#37](https://github.com/NicoZ536/TheHollowBelow/issues/37), R-08 [#63](https://github.com/NicoZ536/TheHollowBelow/issues/63) | ⏳ wartet auf Abhängigkeit |  |
| S-09 | [#69](https://github.com/NicoZ536/TheHollowBelow/issues/69) | P1 | HorrorDirector integrieren (ADR-025) | S-04 [#38](https://github.com/NicoZ536/TheHollowBelow/issues/38) | ⏳ wartet auf Abhängigkeit |  |
| S-10 | [#70](https://github.com/NicoZ536/TheHollowBelow/issues/70) | P1 | Feldrekorder und Funkgerät (ADR-024) | S-04 [#38](https://github.com/NicoZ536/TheHollowBelow/issues/38) | ⏳ wartet auf Abhängigkeit |  |
| S-08 | [#42](https://github.com/NicoZ536/TheHollowBelow/issues/42) | P2 | Audio-Asset-Liste und Beschaffungsplan | – | 🟢 startbar |  |

### QA & Integration (`qa-integration`, Label `agent:qa`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status | Notiz |
|----|-------|------|---------|--------------|--------|-------|
| Q-01 | [#43](https://github.com/NicoZ536/TheHollowBelow/issues/43) | P0 | Testinfrastruktur und Teststandards | L-07 [#7](https://github.com/NicoZ536/TheHollowBelow/issues/7) | 🔧 in Arbeit (Branch) | QA-Testinfrastruktur auf Branch |
| Q-03 | [#45](https://github.com/NicoZ536/TheHollowBelow/issues/45) | P0 | Benchmark-System | R-04 [#16](https://github.com/NicoZ536/TheHollowBelow/issues/16) | 🔧 in Arbeit (Branch) | Perf-Analyzer/Soak-Runner auf Branch; auf IPerformanceMonitor ausrichten |
| Q-02 | [#44](https://github.com/NicoZ536/TheHollowBelow/issues/44) | P1 | Unity-CI aktivieren und pflegen | H-03 [#10](https://github.com/NicoZ536/TheHollowBelow/issues/10) | ⏳ wartet auf Abhängigkeit |  |
| Q-04 | [#46](https://github.com/NicoZ536/TheHollowBelow/issues/46) | P1 | Build-Pipeline macOS | L-03 [#3](https://github.com/NicoZ536/TheHollowBelow/issues/3) | ⏳ wartet auf Abhängigkeit |  |
| Q-05 | [#47](https://github.com/NicoZ536/TheHollowBelow/issues/47) | P1 | Integrationstests M0 | Q-01 [#43](https://github.com/NicoZ536/TheHollowBelow/issues/43), G-03 [#22](https://github.com/NicoZ536/TheHollowBelow/issues/22), S-02 [#36](https://github.com/NicoZ536/TheHollowBelow/issues/36), W-02 [#29](https://github.com/NicoZ536/TheHollowBelow/issues/29), G-11 [#66](https://github.com/NicoZ536/TheHollowBelow/issues/66), W-09 [#68](https://github.com/NicoZ536/TheHollowBelow/issues/68) | ⏳ wartet auf Abhängigkeit |  |
| Q-07 | [#71](https://github.com/NicoZ536/TheHollowBelow/issues/71) | P1 | Integrationszyklus automatisieren | – | 🟢 startbar |  |
| Q-06 | [#48](https://github.com/NicoZ536/TheHollowBelow/issues/48) | P2 | Abnahme-Checklisten: M0, Accessibility, Performance | – | 🟢 startbar |  |

### Mensch (Editor/Gerät) (`human`, Label `human-required`)

| ID | Issue | Prio | Aufgabe | Abhängig von | Status | Notiz |
|----|-------|------|---------|--------------|--------|-------|
| H-01 | [#8](https://github.com/NicoZ536/TheHollowBelow/issues/8) | P0 | Unity 6.3 LTS installieren und Projekt zum ersten Mal öffnen | L-01 [#1](https://github.com/NicoZ536/TheHollowBelow/issues/1) | 🟢 startbar |  |
| H-03 | [#10](https://github.com/NicoZ536/TheHollowBelow/issues/10) | P0 | Unity-Lizenz-Secrets für CI hinterlegen | – | 🟢 startbar |  |
| H-02 | [#9](https://github.com/NicoZ536/TheHollowBelow/issues/9) | P1 | Git LFS einrichten und Kontingent prüfen | – | 🟢 startbar |  |
| H-04 | [#11](https://github.com/NicoZ536/TheHollowBelow/issues/11) | P1 | Offene Entscheidungen OPEN-01 … OPEN-05 treffen | – | 🟢 startbar |  |
| H-05 | [#12](https://github.com/NicoZ536/TheHollowBelow/issues/12) | P1 | Baseline-Messung auf dem MacBook Neo | R-02 [#14](https://github.com/NicoZ536/TheHollowBelow/issues/14), Q-03 [#45](https://github.com/NicoZ536/TheHollowBelow/issues/45) | ⏳ wartet auf Abhängigkeit |  |

## Pflege

- Lead aktualisiert dieses Board in jedem Koordinationszyklus (L-06) anhand von Issues, PRs, Statusdateien und Merge-Simulation.
- Neue Aufgaben entstehen als Issue (Vorlage „Aufgabe“) mit Session-Label, Priorität und Meilenstein.
