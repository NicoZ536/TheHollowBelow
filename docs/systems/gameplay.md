# Gameplay-Systeme (`gameplay-ai`)

> Owner: `gameplay-ai` · Code: `Assets/_Project/Gameplay/` · Stand: Contracts 0.5.0 · Tests: `Gameplay/Tests/Domain`, `Gameplay/Tests/Contracts`

## 1. Zweck
Spielerbewegung, Kamera, Taschenlampe, Gesundheit/Verletzungen/Stress, Kopplung, Interaktion, Inventar/Items/Ausrüstung,
Türen/Behälter/Verstecke, Dokument-Journal und Wissen, Rätsellogik, Schwierigkeitsgrade, Speichern (Checkpoints, manuelle
Saves, Fortschritt).

## 2. Architektur

### 2.1 Schichten und Assemblies
| Assembly | Ordner | Engine | Inhalt |
|----------|--------|--------|--------|
| `HollowBelow.Gameplay.Domain` | `Gameplay/Domain` | nein (`noEngineReferences`) | Alle Regeln (Modelle, Rätsel, Checkpoints). Nur `HollowBelow.Core`. |
| `HollowBelow.Gameplay` | `Gameplay/Runtime` | ja | MonoBehaviours, Installer, Contract-Adapter, Input |
| `HollowBelow.Gameplay.Editor` | `Gameplay/Editor` | Editor | Player-Rig-Prefab und Graybox-Testszene |
| `HollowBelow.Gameplay.Tests` | `Gameplay/Tests/Domain` | Test | Domain-Tests (Unity EditMode + .NET-Harness) |
| `HollowBelow.Gameplay.ContractTests` | `Gameplay/Tests/Contracts` | Test | Paritätstests Domain-Spiegel ↔ Contracts |

**Ports statt Contract-Referenzen (ARCHITECTURE §3.2):** Domain-Code darf Contracts nicht referenzieren. `Domain/Common/DomainPorts.cs`
spiegelt die benötigten Contract-Typen 1:1 (`PromptInfo`, `IItemStore`, `DamageSpec`, `NoiseSignal`, `ThreatTier`, `IPowerPort`,
`IFlagPort` …) und definiert Domain-Events (`NoiseEmitted`, `StressRaised`, `ItemsChanged`, `VitalsUpdated`, `PlayerKilled`,
`CameraShakeRequested`, `HearingDamaged`, `InteractionDone`, `StoryTriggerRaised`, `ThreatTierChanged`, `CouplingUpdated`,
`PuzzleCompleted`). `Runtime/Bridging/ContractEventBridge` publiziert sie als Contract-Events; `ContractMapping` konvertiert
Werte. Die Gleichheit der Enum-Werte, Slot-IDs, Setting-Keys und Schwellen prüft `ContractParityTests` in CI.
Mathematik: `Vec2`/`Vec3`/`MathX` (Unity-Semantik, engine-frei).

### 2.2 Services (Installer `GameplayInstaller`, `ServiceInstallOrder.Gameplay`)
| Contract / Typ | Implementierung | Anmerkung |
|---|---|---|
| `IInventoryService` | `InventoryService` → Domain `Inventory` | 8 Slots + Key-Items ohne Slot, Stapel, `ISaveable("inventory")` |
| `IPlayerLocator`, `IPlayerSpawner` | `PlayerRegistry` | Player-Rig registriert sich selbst; Spawn = aktivieren + teleportieren + `PlayerSpawned` |
| `IPlayerInputLock` | `InputLockService` → Domain `PlayerInputLock` | Referenzzählung, idempotente Tokens |
| `ICouplingState` | `CouplingService` → Domain `CouplingModel` | 10 Hz, `IHumField` am Kopf des Spielers, `ISaveable("player.coupling")` |
| `IPuzzleQuery` | `PuzzleQueryService` → `PuzzleRegistry` | `PuzzleSolved` nur bei Lösung im Spiel |
| `IDamageable` (Spieler) | `PlayerController` → `PlayerVitals` | |
| Domain | `ItemCatalog`, `ItemUseService`, `DifficultyService`, `DocumentJournal`, `KnowledgeLog`, `OpenableRegistry`, `HidingSpotRegistry`, `PuzzleRegistry`, `GameplaySession` (Checkpoints, Tick), `OpenableAnimator`, `InteractionFocusService` | |

Publiziert: `NoiseEvent`, `InteractionPerformed`, `InventoryChanged`, `PlayerVitalsChanged`, `PlayerDied`, `StressImpulse`,
`CameraImpulseRequested`, `HearingImpairmentRequested`, `CouplingChanged`, `PuzzleSolved`, `StoryTriggerActivated`
(Rätsel-Outcomes), `EquipmentUsed`, `PlayerSpawned`, `Story.ContentViewRequested` (Dokument/Aufnahme öffnen; Domain-Port
`IContentPresenter`), `Puzzles.AudioAnalysisChanged` (Tonbandstation). Konsumiert: `AutosaveRequested`, `StoryBeatReached`, `ChapterChanged`,
`Flow.CheckpointReached`, `StressImpulse`, `SettingChanged`, `CameraImpulseRequested`, `LoadCompleted`.

### 2.3 Spieler (`Runtime/Player`)
- **`PlayerController`** (CharacterController, ein Update für den ganzen Spieler): `PlayerMovementModel` (Stand/Hocken,
  Schleichen/Gehen/Sprint, Ausdauer + Erschöpfung, Sprung, schrittbasierte Geräusche), Untergrund per Physik-Material
  `PM_<Surface>` → `SurfaceAcoustics` (Lautstärkefaktor, Cue `sfx.footstep.<surface>`), Fallschaden, Schnellheilung (H),
  Taschenlampe (F, leere Batterie wird automatisch gewechselt), `ISaveable("player")`, Modi Free/Hiding/Seated/Inspecting/Dead.
- **`PlayerCameraRig`**: Look (Klemmung, Invert), Head-Bob synchron zu Schritten, Atmen, Hinken, Gehirnerschütterungs-Sway,
  Landedip, Shakes aus `CameraImpulseRequested` (max. 2,5°), FOV aus Settings, Anker für Verstecke/Sitzplätze, Todes-Kollaps.
  Komfort: `a11y.head_bob` aus → kein Bob; `a11y.reduce_motion` → 35 %; `a11y.camera_shake_scale` skaliert Shakes.
- **`FlashlightController`**: Lichtstärke aus `FlashlightModel` (Akku, Flackern < 15 %, Störung, Zwangsausfall), Trägheit,
  Stress-Zittern. Steuerung nur über `Light.enabled`/`Light.intensity` (keine Code-Abhängigkeit zu Rendering).
- **Taschenlampe nach Rendering-Spezifikation #124 (G-15):**
  - Licht: `LP_Flashlight` (`Rendering/Prefabs/LightProfiles/`) wird vom Sandbox-Builder als verschachtelte Prefab-Instanz
    per Pfad eingesetzt; fehlt es (noch nicht im Editor generiert), baut der Builder einen Spot mit denselben Werten:
    55° (innen 24,75°), 18 m, 5600 K, Intensität 3,2, weiche Schatten, Near Plane 0,08 m.
  - Volle Akkuladung = die am Licht hinterlegte Intensität (`_baseFromLight`, LP_Flashlight: 3,2).
  - **Montage relativ zur Kamera:** 0,18 m rechts, 0,12 m unten, 0,25 m vor (`_mountOffset` = (0,18; −0,12; 0,25),
    Kamera-Lokalraum); Rotation folgt der Kamera mit Trägheit (`_followSharpness` 14) und Stress-Zittern (max. 0,8°).
  - **Akku:** unter 15 % Ladung dimmt das Licht linear, aber nie unter 15 % der Intensität (`MinimumDimIntensity`);
    bei 0 % sofort aus.
  - **Photosensitivität:** Automatische Ein/Aus-Wechsel (Flacker-Aussetzer, Störungen, Zwangsausfall) und Spielerschalten
    teilen sich ein Fenster von höchstens 3 sichtbaren Umschaltungen pro gleitender Sekunde; weitere Wünsche werden
    nachgeholt, sobald das Fenster es erlaubt (≤ 1 s). Nur leerer Akku schaltet sofort aus. Mit
    `a11y.reduce_flashing` erzeugen Flackern und Störung keine Aussetzer mehr, nur Dimmen (≥ 15 %).
  - Tests: `FlashlightAndDifficultyTests` (Untergrenze, ≤ 3 Umschaltungen/s unter starker Störung, Reduce Flashing,
    Spieler-Mashing, leerer Akku).
- **Bewegungswerte (Standard):** Gehen 1,85 m/s, Schleichen 1,05, Hocken 1,15, Hocken+Schleichen 0,7, Sprint 4,1;
  rückwärts ×0,7, seitlich ×0,85; Sprint ≈ 9 s; Sprunghöhe 0,42 m. Alles im Inspector (`MovementConfig`).

### 2.4 Gesundheit, Verletzungen, Stress (`PlayerVitals`)
| Verletzung | Auslöser | Wirkung | Behandlung |
|---|---|---|---|
| Blutung | Biss/Schnitt | 0,9 HP/s × Schwere × Schwierigkeit; leichte stoppen nach 25 s; Spur bleibt länger frisch (KI) | Bandage, Medkit |
| Fraktur | Sturz ≥ 22, Quetschung ≥ 18 | Hinken, −32 % Tempo, kein Sprint/Sprung | Schiene (dauerhaft), Schmerzmittel (150 s) |
| Gehirnerschütterung | stumpf ≥ 18, Sturz ≥ 35, Strom | Kamera-Sway, Hörbeeinträchtigung | Zeit |
| Verbrennung | Feuer/Strom | Ausdauer-Regeneration −25 % | Zeit |

Stress 0–1: Impulse (`StressImpulse`), Schaden; entspannt sich zu einer Grundlinie aus Verletzungen/Gesundheit. Hoher Stress
macht Atmen in Verstecken hörbar. Regeneration bis 60 % (Story) / 35 % (Standard) / keine (Schwer).

### 2.5 Kopplung (ADR-021)
`CouplingModel`: +0,025/min bei voller Hum-Präsenz, Quiet Cap ×0,15, −0,08/min im Quiet Room, nie unter Story-Floor
(`SetStoryFloor`). `CouplingChanged` bei Änderung ≥ 0,01 oder Dämpfungswechsel, max. 10 Hz. Kalibrierung übernommen aus dem
Referenzmodell von story-audio. Quiet Cap: `item.quiet_cap` benutzen = auf-/absetzen.

### 2.6 Interaktion
Ein `SphereCastNonAlloc` (r = 0,12 m, 2,0 m) pro Frame gegen Layer `Interactable`, Sichtprüfung gegen WorldStatic/Dynamic,
gecachte Collider→`IInteractable`-Zuordnung, Auswahl nach Blickwinkel/Distanz mit Hysterese. Halte-Interaktionen
respektieren `ctrl.hold_to_press`. HUD liest `IInteractionFocusQuery` (Prompt + Halte-Fortschritt).

### 2.7 Inventar, Items, Ausrüstung
- Kategorien: Schlüssel, Dokument, Medizin, Batterie, Werkzeug, Quest, Verbrauch, Rätsel. Schlüssel/Werkzeuge/Dokumente/Quest
  belegen keinen Slot.
- `ItemDefinitionAsset` (`Hollow Below/Gameplay/Item Definition`) und `ItemDatabaseAsset` (Validierung eindeutiger IDs);
  `GameplayContentLoader` (auf dem Player-Rig) registriert sie; Basis-Items in `BaseItems`.
- Benutzen: Medizin (nur wenn wirksam, sonst nicht verbraucht), Batterie, Dokument/Aufnahme öffnen
  (`Contracts.Story.ContentViewRequested`, story-audio zeigt/spielt), Untersuchen (`ItemInspector`, Layer FirstPersonView), Quiet Cap, Gerät wählen.
- Geräte (ADR-024): `item.field_recorder`, `item.radio` → `EquipmentController` publiziert `EquipmentUsed`
  (R = Primary, T = Secondary, Q = Toggle, G = Gerät wechseln; Gamepad: Steuerkreuz rechts/links/unten, LB).

### 2.8 Rätsel (ADR-023, Logik bei gameplay-ai)
| Rätsel | Domain | Gerät (Runtime) | Aktionen (`PuzzleControlInteractable._action`) |
|---|---|---|---|
| Sicherungskasten | `FuseBoxPuzzle` | `FuseBoxBehaviour` | 0 alte Sicherung ziehen, 1 einsetzen, 2 Hauptschalter (unvollständig → Funken, Lärm 10 m) |
| Stromverteilung | `PowerRoutingPuzzle` | `PowerPanelBehaviour` | 0 Kreis schalten, 1 Generator starten (Überlast → Lärm 18 m, Abkühlung) |
| Zahlenschloss | `CodeLockPuzzle` | `KeypadBehaviour` | 0 Ziffer, 1 Löschen, 2 Bestätigen; Codefragmente = Wissens-IDs; Sperre auf Schwer |
| Tonbandanalyse | `AudioAnalysisPuzzle` | `AudioStationBehaviour` | 0 Tempo, 1 Filter, 2 rückwärts, 3 markieren; `Contracts.Puzzles.AudioAnalysisChanged` (Klarheit) |
| Mechanische Reparatur | `MechanicalRepairPuzzle` | `RepairBehaviour` | 0 aktuellen Schritt ausführen (Halten, Werkzeug/Teil) |
| Zugangskontrolle | `AccessControlPuzzle` | `CardReaderBehaviour` | 0 Karte (Stufe ≥ gefordert, Strom), 1 Kurzschließen (Drahtschneider + Kupferdraht, Lärm) |

Outcomes (`PuzzleOutcome`): Netze an/aus (`IPowerGridService`), Türen entsperren/öffnen, Story-Flags, Wissen, Story-Trigger.
Terminals gehören story-audio (ADR-023); deren Flags öffnen Türen über `IWorldLayoutQuery`-Flag-Anforderungen.

### 2.9 Speichern (ADR-022)
`CheckpointService` ist alleiniger Schreiber: `autosave` (AutosaveRequested, Story-Beats, Kapitelwechsel), `checkpoint`
(`Flow.CheckpointReached`, vor Verfolgungen), `slot_1`…`slot_5` (Speicherpunkte; Schwer verbraucht `item.tape_reel`).
Speichern nur ohne Bedrohung (< Searching), lebender, freier Spieler, kein Streaming; Anfragen warten bis es sicher ist.
Laden übernimmt ausschließlich der Session-Flow (lead, G-13); der CheckpointService reagiert nur auf `LoadCompleted`
(Todeszähler bleibt nach dem Neuladen nach einem Tod erhalten, ausstehende Saves verfallen). Mindestabstand Autosave 60/90/180 s (Story/Standard/Schwer), Beats/Kapitel/erzwungene Checkpoints ignorieren ihn.
Formatversionierung: jede Sektion hat `SaveVersion`; `Restore` toleriert fehlende Schlüssel und unbekannte Items.
Gespeicherte Sektionen: `player`, `player.vitals`, `player.flashlight`, `player.coupling`, `inventory`, `journal`,
`knowledge`, `progression`, `openable.<id>`, `pickup.<id>`, `container.<id>`, `puzzle.<id>`, `horror`.

### 2.10 Schwierigkeitsgrade
| | Story | Standard | Schwer |
|---|---|---|---|
| Schaden | ×0,6 | ×1 | ×1,35 |
| Regeneration bis | 60 % | 35 % | – |
| Gegner-Wahrnehmung / Tempo | ×0,75 / ×0,9 | ×1 / ×1 | ×1,2 / ×1,06 |
| Suchdauer | ×0,7 | ×1 | ×1,4 |
| Verstecke ungesehen prüfen | 30 % | 50 % | 70 % |
| Manuelles Speichern | frei | frei | kostet Tonband |
| Keypad-Sperre | – | – | 20 s nach 3 Fehlern |

Startwert aus `game.difficulty`; der Spielstand speichert seinen Schwierigkeitsgrad.

### 2.11 HUD (G-08, GDD §8)
UI Toolkit, minimal: Interaktionspunkt in der Bildmitte (heller bei Fokus), eine kurze Prompt-Zeile mit Tastenhinweis
(`PlayerInputReader.BindingLabel`, Gerätewechsel) und Halte-Fortschritt, Blockiergrund darunter; **Rettungsuhr** auf
Taste V / Gamepad rechter Stick (Druck zeigt 5 s, erneuter Druck blendet aus, Halten zeigt dauerhaft; neue Verletzung zeigt
sie 3 s automatisch): Puls (62 bpm Ruhe + Stress/Verletzung/Anstrengung, geglättet), Zustand (stabil/verletzt/kritisch),
Verletzungen, Ausdauer; kurzes Item-Feedback (max. 3 Einträge, gleiche Items zusammengefasst, 2,8 s) und dezente
Speicheranzeige. Kein HUD in Cutscenes/Tod/Untersuchen. Logik: Domain `HudModel` (getestet); Ansicht `GameplayHud`
(UIDocument auf dem Player-Rig). **Styling nur über das gemeinsame UI-Theme (R-08, `docs/systems/ui.md`):** Klassen
`hb-prompt`, `hb-prompt__key`, `hb-meter`/`hb-meter__fill` (`--safe` Ausdauer, `--warning` Kopplung), `hb-panel`
`hb-panel--elevated` (Uhr), `hb-text-title/body/caption`, `hb-text-safe/warning/danger` (Zustand, Warnungen); inline nur
Positionen. `a11y.ui_scale`, `a11y.high_contrast_prompts`, Farbfehlsichtigkeit und reduzierte Bewegung setzt der
Theme-Service über `ThemedDocument` (vom Builder per Typname hinzugefügt; keine Assembly-Referenz). PanelSettings:
`UI/Theme/HB_PanelSettings.asset`, sonst `GB_HudPanelSettings` mit `HollowBelowTheme.tss`. Texte: `hud.watch.*`,
`hud.toast.*` (Lokalisierung story-audio).
Akku-Anzeige als Leuchtring an der Taschenlampe (GDD) ist ein Art-Asset und noch offen.

## 3. Öffentliche Assets (für world-environment / story-audio)
Alle Collider interaktiver Objekte auf Layer **Interactable**, Geometrie auf **WorldStatic** (Indizes ausschließlich aus `Contracts.Ids.GameLayers`). Stable IDs Pflicht,
sobald gespeichert wird.

| Komponente | Pflichtfelder | ID-Kategorie |
|---|---|---|
| `OpenableInteractable` (Tür/Luke/Schublade/Schrank) | `_id`, `_kind`, `_moving`, `_openAngle` bzw. `_slide`; Schloss aus dem FacilityLayout über die Verbindungs-ID (= `_id`, oder abweichend `_connectionId`, ADR-030); ohne Layout-Eintrag gelten `_lock/_keyItemId/_powerGridId`; optional `NavMeshObstacle`, `_cuePrefix` | `door.*`, `drawer.*` |
| `PickupInteractable` | `_id`, `_itemId`, `_count` | `pickup.*` |
| `DocumentInteractable` | `_contentId` (`doc.*`/`vo.*`), `_unlocksKnowledge` | – |
| `SearchableInteractable` (Leiche/Spind) | `_id`, `_isBody`, `_contents`, `_unlocksKnowledge` | `container.*` |
| `HidingSpotInteractable` | `_id`, `_viewAnchor`, `_exitPoint`, `_searchPoint` (Weltpositionen) | `hide.*` |
| `SeatInteractable` | `_viewAnchor`, `_standPoint` | – |
| `InspectableInteractable` | `_inspectPrefab`, Lokalisierungs-Keys, optional `_revealsKnowledge` | – |
| `SavePointInteractable` | `_id` | `savepoint.*` |
| `CheckpointTrigger` (Layer Triggers) | `_checkpointId`, `_forceSave` | `checkpoint.<zone>_<name>` |
| Rätselgeräte + `PuzzleControlInteractable` | `_puzzleId`, `_outcome`, Geräte-Felder; Controls: `_puzzle`, `_action`, `_index` | `puzzle.*` |
| Player-Rig `GB_PlayerRig.prefab` | per Editor-Menü erzeugt, gehört in die persistente Szene | – |

Audio-Cue-Präfixe (story-audio liefert die Cues): `sfx.door_*_{open,close,rattle,unlock,force,break,no_power}`,
`sfx.footstep.<surface>`, `sfx.flashlight_click`, `sfx.flashlight_battery`, `sfx.item_pickup`, `sfx.item_use_medical`,
`sfx.paper_pickup`, `sfx.search_body`, `sfx.search_container`, `sfx.locker_{enter,exit}`, `sfx.save_point_{confirm,deny}`,
`sfx.<puzzle>_<feedback>`. Fehlende Cues sind stumm (kein Fehler).

## 4. Input (ARCHITECTURE §10.1)
`Gameplay/Input/HollowBelowControls.inputactions` (Maps Player/UI/Debug, Schemata KeyboardMouse/Gamepad), erzeugt durch
`DotNetHarness~/tools/generate_controls.py` (stabile GUIDs). `PlayerInputReader`: Player-Map gesperrt bei Input-Lock,
UI-Map bleibt aktiv; Maus 0,075°/Count, Stick 160°/s mit quadratischer Kurve; Rebinding mit Persistenz in
`ctrl.binding_overrides`; Hold/Toggle für Hocken/Sprint.

## 5. Performance
- Ein `Update` für den Spieler, Türen/Schubladen über einen gemeinsamen `ITickable` (`OpenableAnimator`), Rätsel-Ticks 10 Hz,
  Kopplung 10 Hz. Interaktion: 1 SphereCast + ≤ 8 Linecasts/Frame, keine Allokationen im Frame (NonAlloc-Puffer, gecachte
  Lookups, keine LINQ/Captures im Tick). Budget ≤ 2,5 ms (Gameplay) – **noch nicht auf dem MacBook Neo gemessen**.

## 6. Tests
- `.NET-Harness` (`Gameplay/DotNetHarness~/GameplayAI.Tests.csproj`, CI): Bewegung, Kamera/Komfort, Vitals, Taschenlampe,
  Schwierigkeit, Inventar/Items/Ausrüstung, Interaktion/Input-Lock, Türen/Verstecke, Journal/Behälter, alle Rätsel,
  Checkpoints/Slots, Kopplung, Untergründe.
- `ContractParity`-Harness (CI): Domain-Spiegel ↔ Contracts.
- `EngineCheck` (lokal, nicht CI): kompiliert die Unity-Schicht gegen Unity-Referenz-Assemblies (2021.1) + Input-System-Stubs.
- Unity EditMode/PlayMode: **noch nicht in Unity ausgeführt** (keine Unity-Lizenz in der Cloud, OPEN-04).

## 7. Bekannte Einschränkungen
- HUD in Unity nicht gesichtet; Lokalisierungs-Keys `hud.*` müssen in den Tabellen von story-audio ergänzt werden.
- Animationen/Arme der Spielfigur fehlen (Art-Pipeline); Kamera und Taschenlampe sind prozedural.
- `IWorldLayoutQuery`: pro Verbindung wird nur die erste Item- und Netz-Anforderung unterstützt (Warnung im Log).
- Die Graybox-Testszene wird per Menü erzeugt (nicht eingecheckt), Testtüren am Außenrand führen ins Leere. Ihr Ersatz-Stromnetz `SandboxWorldServices` existiert nur in Editor- und Development-Builds (G-14).
