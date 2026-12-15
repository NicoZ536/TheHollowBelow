# THE HOLLOW BELOW – Technische Architektur

> Owner: `lead-architecture`. Verbindlich für alle Sessions. Version 1.1 (2026-12-15, Koordinationszyklus 2), Contracts-Version **0.7.0**.
> Änderungen an diesem Dokument nur durch den Lead; Vorschläge per Issue mit Label `interface-change` oder `architecture`.

## 1. Leitprinzipien

1. **Modular statt monolithisch.** Kein „GameManager“, der alles kennt. Jedes System ist eine eigene Assembly mit
   klar definierter Schnittstelle und eigenem Owner.
2. **Abhängigkeiten zeigen nach innen.** Systeme hängen von `Core` und `Contracts` ab – nie voneinander über
   Sessiongrenzen hinweg (CI-geprüft, §3.3).
3. **Explizit statt magisch.** Services werden in Installern explizit registriert; keine Reflection-basierte
   Feld-Injektion, keine Singletons pro System, kein `FindObjectOfType` zur Laufzeit.
4. **Daten in ScriptableObjects, Zustand in Klassen, Darstellung in MonoBehaviours.** Logik, die ohne Engine
   auskommt, liegt in reinen C#-Klassen (`Domain`) und ist ohne Unity testbar.
5. **Performance by design.** Keine Allokationen pro Frame im Spielbetrieb, zentrales Ticking, Time-Slicing für teure
   Systeme, Budgets pro System (PERFORMANCE_REQUIREMENTS §3).
6. **Jedes System einzeln testbar.** Abhängigkeiten über Interfaces; Tests erstellen ihren eigenen `ServiceRegistry`
   und `EventBus`.

## 2. Technologie-Stack

| Bereich | Entscheidung | ADR |
|---------|-------------|-----|
| Engine | Unity 6.3 LTS, Editor 6000.3.30f1 | ADR-001 |
| Plattformen | macOS arm64/Metal (Referenz), Windows x64/D3D12 ab M2 | ADR-031 |
| Rendering | URP 17.3, Forward+ Rendering Path | ADR-003, ADR-031 |
| Scripting | C# 9, .NET Standard 2.1 API, IL2CPP, Incremental GC | ADR-006 |
| Input | Input System 1.14 (Actions-Asset, Rebinding) | ADR-007 |
| KI-Navigation | AI Navigation 2.0 (NavMeshSurface) | ADR-008 |
| UI | UI Toolkit (Runtime) für Menüs/HUD | ADR-010 |
| Level-Streaming | Additive Szenen über `SceneManager.LoadSceneAsync`; Addressables vorerst nicht | ADR-011 |
| Speicherformat | Eigenes versioniertes JSON (`MiniJson`, `SaveJsonCodec`) | ADR-012 |
| Lokalisierung | Eigene String-Tabellen (kein Localization-Package) | ADR-013 |
| Tests | Unity Test Framework (NUnit) + .NET-Harness für engine-freien Code (.NET SDK 8.0.x via `global.json`) | ADR-005, ADR-032 |
| CI | GitHub Actions: repo-checks (immer), unity-ci via GameCI (wenn Lizenz-Secrets gesetzt) | ADR-009 |

Pakete sind in `Packages/manifest.json` abschließend aufgeführt. Neue Pakete nur per ADR (Interface-Change-Issue).

## 3. Projektstruktur und Assemblies

### 3.1 Verzeichnisse

```
/                         Repo-Root (Owner: lead)
├─ CLAUDE.md              Pflichtregeln für jede Session (wird automatisch geladen)
├─ global.json            .NET-SDK-Pin für alle Harnesses (lead, ADR-032)
├─ docs/                  Verbindliche Dokumentation (Root-Dokumente: lead)
│  ├─ systems/<system>.md Systemdesign je Owner-Session
│  ├─ status/<session>.md Status/Blocker/Übergaben je Session (nur Owner schreibt)
│  ├─ sessions/           Briefings je Session (lead)
│  ├─ narrative/          Story-Bibel im Detail (story-audio)
│  └─ perf-reports/       Benchmark-Auswertungen (qa-integration, rendering)
├─ Tools/                 CI-Skripte, Meta-Generator, .NET-Harness (lead)
├─ Packages/manifest.json (lead)
├─ ProjectSettings/       (lead; Ausnahmen siehe AGENT_PROTOCOL §4)
└─ Assets/
   ├─ _Project/
   │  ├─ Core/            lead       Framework + Unity-Hosting + Editor-Guard
   │  ├─ Contracts/       lead       Sessionsübergreifende Schnittstellen
   │  ├─ Flow/            lead       (ab Task L-04) Session-Flow: Neues Spiel, Laden, Tod, Zonenwechsel
   │  ├─ Rendering/       rendering-performance
   │  ├─ Performance/     rendering-performance
   │  ├─ UI/              rendering-performance
   │  ├─ Gameplay/        gameplay-ai
   │  ├─ AI/              gameplay-ai
   │  ├─ World/           world-environment
   │  ├─ Levels/          world-environment (nur Szenen/Daten)
   │  ├─ Environment/     world-environment (nur Prefabs/Materialien/Meshes)
   │  ├─ Story/           story-audio
   │  ├─ Audio/           story-audio
   │  └─ QA/              qa-integration
   └─ ThirdParty/         lead (nur registrierte Fremd-Assets)
```

Innerhalb eines Bereichs gilt die Unterstruktur `Runtime/`, `Domain/`, `Editor/`, `Tests/Domain/`, `Tests/EditMode/`,
`Tests/PlayMode/`, `Data/` (ScriptableObject-Instanzen), `Prefabs/`, `Art/` (bereichseigene Assets).

### 3.2 Assemblies

| Assembly | Ordner | Engine | Referenziert |
|----------|--------|--------|--------------|
| `HollowBelow.Core` | Core/Runtime | **nein** | – |
| `HollowBelow.Core.Engine` | Core/Engine | ja | Core |
| `HollowBelow.Core.Editor` | Core/Editor | Editor | – |
| `HollowBelow.Contracts` | Contracts/Runtime | ja (nur Vector3/Quaternion/Transform) | Core |
| `HollowBelow.Rendering` | Rendering/Runtime | ja | Core, Core.Engine, Contracts, URP |
| `HollowBelow.Performance` | Performance/Runtime | ja | Core, Core.Engine, Contracts, URP |
| `HollowBelow.UI` | UI/Runtime | ja | Core, Core.Engine, Contracts, InputSystem |
| `HollowBelow.Gameplay` | Gameplay/Runtime | ja | Core, Core.Engine, Contracts, InputSystem |
| `HollowBelow.AI` | AI/Runtime | ja | Core, Core.Engine, Contracts, AI.Navigation |
| `HollowBelow.World` | World/Runtime | ja | Core, Core.Engine, Contracts, AI.Navigation |
| `HollowBelow.Story` | Story/Runtime | ja | Core, Core.Engine, Contracts |
| `HollowBelow.Audio` | Audio/Runtime | ja | Core, Core.Engine, Contracts |
| `HollowBelow.QA.Runtime`, `HollowBelow.QA.Editor`, `HollowBelow.QA.Tests.*` | QA/… (angelegt von qa-integration) | ja | Core, Core.Engine, Contracts (+ alle für Integrationstests) |

Sessions dürfen in ihren Bereichen weitere Assemblies anlegen, Namensschema `HollowBelow.<Area>.<Teil>`
(z. B. `HollowBelow.AI.Domain`, `HollowBelow.Gameplay.EditModeTests`). Reine Logik-Assemblies (`*.Domain`) setzen
`noEngineReferences: true` und liegen im Ordner `<Area>/Domain/` – sie werden automatisch im .NET-Harness gebaut.
Domain-Assemblies referenzieren **nur** `HollowBelow.Core` (bzw. andere engine-freie Assemblies). Braucht Domain-Logik
einen Contract (z. B. Strom-Status für eine Tür), definiert sie ein eigenes kleines Port-Interface in `Domain`, das die
Runtime-Schicht mit dem Contract-Service verbindet (CI-geprüft).

### 3.3 Abhängigkeitsregeln (CI: `Tools/ci/check_repo.py asmdefs`)

```
             ┌──────────────── HollowBelow.Core (engine-frei) ────────────────┐
             │                         ▲                                      │
             │              HollowBelow.Contracts                              │
             │                         ▲                                      │
  Rendering/Performance/UI   Gameplay/AI   World   Story/Audio   QA(Tests: alles)
        (rendering)         (gameplay-ai) (world)  (story-audio)
```

- Erlaubt: eigene Assemblies, Assemblies anderer Bereiche **derselben Session**, `Core`, `Core.Engine`, `Contracts`,
  Unity-/Paket-Assemblies.
- Verboten: Referenzen auf Assemblies anderer Sessions; GUID-Referenzen in asmdefs; `UnityEngine`/`UnityEditor`
  in engine-freien Assemblies; Abhängigkeiten von `Core`/`Contracts` auf Systeme.
- Ausnahme: Testassemblies unter `QA/` dürfen alles referenzieren (Integrationstests).
- Asset-Referenzen (Prefab in Szene, Material auf Mesh) über Sessiongrenzen sind erlaubt, wenn das Ziel-Asset im
  Owner-Bereich als „öffentlich“ dokumentiert ist (`docs/systems/<system>.md`, Abschnitt „Öffentliche Assets“).

## 4. Composition Root, Services und Lebenszyklus

### 4.1 Bootstrap (`Core/Engine/GameBootstrap.cs`)

Läuft automatisch per `RuntimeInitializeOnLoadMethod(BeforeSceneLoad)` – es gibt **keine** Bootstrap-Szene, jede Szene
ist direkt im Editor spielbar.

1. Logging auf Unity-Konsole umleiten (`UnityLogSink`).
2. Core-Services registrieren: `IEventBus`, `ITickScheduler`, `IGameStateService`, `ISaveService`
   (`persistentDataPath/saves`), `ISettingsService` (`persistentDataPath/config`, sofort geladen).
3. Alle Installer finden (`[assembly: ServiceInstaller(typeof(X), order)]` in Assemblies `HollowBelow.*`) und in
   Reihenfolge ausführen.
4. `ServiceRegistry.InitializeAll()` – ruft `IInitializable.Initialize()` je Instanz einmal auf. Erst hier dürfen
   Services einander auflösen.
5. `[HollowBelow.Runtime]`-GameObject (DontDestroyOnLoad) mit `GameLoopDriver` erstellen.
6. Beim Beenden: Settings speichern, `DisposeAll()` in umgekehrter Reihenfolge.

Testharnesses definieren `HOLLOW_DISABLE_AUTO_BOOTSTRAP` oder bauen sich ihren eigenen `ServiceRegistry`.

### 4.2 Regeln für Services

- Ein Contract-Interface hat **genau einen** Owner und genau eine registrierte Implementierung (Doppelregistrierung
  wirft eine Exception).
- Auflösen: Plain-C#-Services im `Initialize()`; MonoBehaviours in `Awake`/`OnEnable` über `Game.Services` – Ergebnis
  cachen. Niemals in `Update`.
- Optionale Abhängigkeiten über `TryResolve` (z. B. Benchmark ohne Audio im Headless-Modus).
- Szenenobjekte, die global erreichbar sein müssen (z. B. Spieler), registrieren sich selbst in `OnEnable` und
  melden sich in `OnDisable` ab (`Unregister` prüft die Instanz).

### 4.3 Installer-Reihenfolge (`ServiceInstallOrder`)

| Band | Bereich | Band | Bereich |
|------|---------|------|---------|
| 0 | Core (implizit) | 350 | AI |
| 100 | Rendering | 400 | Story |
| 150 | Performance | 450 | Audio |
| 200 | World | 500 | UI |
| 300 | Gameplay | 900 | QA |

Installer registrieren nur. Querverdrahtung (Events abonnieren, andere Services auflösen) gehört in `Initialize()`.

### 4.4 Ticking

Systeme ohne eigenes GameObject implementieren `ITickable` und registrieren sich beim `ITickScheduler` (Phasen
EarlyUpdate, Update, LateUpdate, FixedUpdate; `order` innerhalb der Phase; optional `intervalSeconds` für
Time-Slicing, z. B. KI-Wahrnehmung mit 0,1 s). Viele gleichartige Objekte (Gegner, Lichter, Audioquellen) werden von
einem Manager-Tickable iteriert statt jedes mit eigenem `Update()`.

## 5. Kommunikation zwischen Systemen

| Mechanismus | Wann | Beispiel |
|-------------|------|----------|
| **Service-Interface** (Contracts) | Befehl oder Abfrage mit Antwort | `IInventoryService.TryRemove("item.fuse", 1)` |
| **Event** (struct, `IEventBus`) | Tatsache, die eingetreten ist; 0..n Empfänger | `NoiseEvent`, `StoryFlagChanged`, `PowerStateChanged` |
| **Stable ID** (string) | Verweis auf Daten eines anderen Systems | `"item.keycard_medical"`, `"sfx.door_metal_open"` |
| **Interface auf Komponente** | Physikalische Interaktion mit Objekten | `IInteractable`, `IDamageable` |
| **Asset-Referenz** | Prefab/Material eines anderen Bereichs in Szene platzieren | Gameplay-Tür-Prefab in Zonen-Szene |

### 5.1 Event-Konventionen
- `readonly struct`, Name im Präteritum/Partizip (`…Changed`, `…Activated`, `…Requested` für Wünsche ohne Antwort).
- Nur Daten, keine Referenzen auf veränderliche Objekte (Ausnahme: `Transform` als Follow-Ziel).
- Synchron, Main-Thread. Handler dürfen nicht werfen (werden gefangen + geloggt) und keine schweren Arbeiten tun.
- Abonnieren in `OnEnable`/`Initialize`, Token in `OnDisable`/`Dispose` freigeben.

### 5.2 Event-Katalog (Contracts 0.2.0)

| Event | Publisher (Owner) | Typische Empfänger |
|-------|-------------------|--------------------|
| `GameStateChanged` | Core (GameStateMachine) | alle |
| `SaveCompleted`, `LoadCompleted` | Core (SaveService) | UI, Flow |
| `SettingChanged` | Core (SettingsService) | alle Owner von Settings |
| `InteractionPerformed` | gameplay-ai | story-audio |
| `InventoryChanged` | gameplay-ai | UI (HUD), story-audio |
| `PlayerVitalsChanged`, `PlayerDied` | gameplay-ai | rendering (Effekte), audio, Flow |
| `StressImpulse` | story-audio, world, gameplay-ai | gameplay-ai (Vitals) |
| `PlayerSpawned`, `CameraImpulseRequested` | gameplay-ai / alle | world, audio / gameplay-ai |
| `NoiseEvent` | gameplay-ai, world, story-audio | gameplay-ai (Perception) |
| `ThreatLevelChanged` | gameplay-ai (AI-Director) | audio (Musik), rendering, UI |
| `StoryFlagChanged`, `StoryBeatReached`, `AutosaveRequested` | story-audio | world, Flow, audio |
| `StoryTriggerActivated` | world-environment | story-audio |
| `ZoneStateChanged` | world-environment | Flow, audio (Ambience), AI |
| `PowerStateChanged` | world-environment | gameplay-ai (Türen), rendering/world (Licht), audio |
| `QualityTierChanged` | rendering-performance | AI (Tick-Raten), audio (Voices), world (LOD) |
| `PerceptionDistortionRequested` | story-audio, gameplay-ai | rendering-performance |
| `HearingImpairmentRequested` | gameplay-ai, story-audio | story-audio (Audio) |
| `LanguageChanged` | story-audio | UI |
| `CouplingChanged` | gameplay-ai | story-audio (Phantome, Labels, Hum, Quiet-Cap-Mix), rendering, AI (Watcher) |
| `HumIntensityChanged` | world-environment | story-audio, gameplay-ai |
| `ChapterChanged` | story-audio | Flow, world, audio, gameplay-ai (CheckpointService) |
| `CheckpointReached` | world-environment (Trigger) | gameplay-ai (CheckpointService) |
| `PuzzleSolved` | gameplay-ai | story-audio, world |
| `EquipmentUsed` | gameplay-ai (Input) | story-audio (Feldrekorder, Funk) |
| `AudioZoneChanged` | world-environment | story-audio (Reverb, Room Tone, Ambience) |
| `PlayerRoomChanged` | world-environment | story-audio, gameplay-ai (Stress), QA |
| `ContentViewRequested` | gameplay-ai (Journal, Pickups) | story-audio (Leseansicht, Wiedergabe) |
| `AudioAnalysisChanged` | gameplay-ai (Analyse-Rätsel) | story-audio (Darstellung der Tonbandanalyse) |
| `SessionFlowFailed` | lead (Flow) | rendering (Menü-Fehlermeldung), QA |
| `NearestEnemyChanged` | gameplay-ai (AI-Director) | story-audio (Funkstörung Hunter, Musik), rendering |
| `EnemyStateChanged` | gameplay-ai | story-audio (Atem/Vokalisation, ADR-029), QA |
| `TensionPhaseChanged` | gameplay-ai (Spannungsmodell) | story-audio (HorrorDirector, Musik), rendering |

### 5.3 Service-Katalog (Contracts 0.2.0)

| Interface | Implementiert von | Genutzt von |
|-----------|------------------|-------------|
| `IEventBus`, `ITickScheduler`, `IGameStateService`, `ISaveService`, `ISettingsService` | lead (Core) | alle |
| `IInventoryService` / `IInventoryQuery` | gameplay-ai | story-audio, world |
| `IPlayerLocator`, `IPlayerSpawner`, `IPlayerInputLock` | gameplay-ai | world, story-audio, AI, Flow, UI |
| `IDamageable` (Komponente) | gameplay-ai | world (Gefahren), AI |
| `IInteractable` (Komponente) | gameplay-ai, story-audio, world | gameplay-ai (Interaktionssystem) |
| `IStoryState` | story-audio | world, gameplay-ai, Flow |
| `IAudioCueService` | story-audio | alle |
| `ILocalizationService` | story-audio | UI, gameplay-ai (Prompts) |
| `ILevelStreamingService`, `ISpawnPointRegistry`, `IPowerGridService` | world-environment | Flow, gameplay-ai, story-audio |
| `IQualityService` | rendering-performance | UI, QA |
| `IPerformanceMonitor` | rendering-performance | QA (Benchmark), UI (Overlay) |
| `ICouplingState` | gameplay-ai | story-audio, rendering, AI |
| `IHumField` | world-environment | gameplay-ai, story-audio |
| `IPuzzleQuery` | gameplay-ai | story-audio (Terminals), world, QA |
| `IWorldLayoutQuery` | world-environment | gameplay-ai (Türschlösser), story-audio, QA |
| `IEnemySpawnMarkers` | world-environment | gameplay-ai (Gegner-Spawns, Patrouillen) |
| `ISessionFlow` | lead (`HollowBelow.Flow`) | rendering (Hauptmenü/Pause: Neues Spiel, Fortsetzen, Laden, Menü), QA |

### 5.4 Stable IDs
Format: Kleinbuchstaben/Ziffern/Unterstrich, Segmente mit `.` getrennt, max. 96 Zeichen (`StableIds.IsValid`).
IDs sind Teil von Speicherständen: **ausgelieferte IDs werden nie umbenannt.** Kanonische, mehrfach genutzte IDs stehen als
Konstanten in `Contracts/Runtime/Ids/CanonIds.cs` (Zonen, Kapitel, Gegner, Untergründe) und `Contracts.Flow.SaveSlots`.

| Kategorie | Owner | Beispiel |
|-----------|-------|----------|
| `item.` | gameplay-ai | `item.keycard_clinical`, `item.field_recorder` |
| `enemy.` | gameplay-ai (Liste in `EnemyIds`) | `enemy.listener`, `enemy.watcher`, `enemy.hunter` |
| `flag.`, `counter.`, `beat.`, `doc.`, `log.` | story-audio | `flag.lotte_met`, `counter.orlik_tapes`, `doc.ch02_house_rules` |
| `sfx.`, `vo.`, `amb.`, `mus.`, `sub.` | story-audio | `sfx.footstep.metal_grate` |
| `ui.` (Lokalisierungs-Keys) | jeweiliger UI-Owner, Tabellen bei story-audio | `ui.interact.open_door` |
| `zone.`, `spawn.`, `grid.`, `trigger.`, `checkpoint.`, `audiozone.` | world-environment | `zone.z6_galleries`, `grid.z6_main`, `audiozone.z2_canteen` |
| `chapter.` | story-audio (Liste in `ChapterIds`) | `chapter.ch03_quiet_rooms` |
| `puzzle.` | gameplay-ai | `puzzle.z4_vox_patchbay` |
| `door.`, `pickup.`, `hide.` | gameplay-ai (Komponente), ID vergibt world beim Platzieren | `door.z3_quiet_room_2` |
| `surface.` | lead (Liste in `SurfaceIds`), Zuweisung world-environment | `surface.salt` |
| Setting-Keys (`gfx.`, `audio.`, `ctrl.`, `loc.`, `a11y.`, `game.`, `app.`) | lead (`SettingKeys`) | `a11y.reduce_flashing`, `app.content_warning_acknowledged` |

Lokalisierungs-Keys (`ui.*`, `hud.*`, `item.*.name` …) und Setting-Keys teilen sich **keine** Präfixe; story-audios Abdeckungstest prüft alle Text-Key-Literale.

### 5.5 Kapitel ↔ Zonen (ADR-020)
| Kapitel | Zone | Gegner-Einführung |
|---------|------|-------------------|
| `chapter.ch00_playback` | `zone.z0_studio` | – |
| `chapter.ch01_descent` | `zone.z1_headframe` | – |
| `chapter.ch02_room_tone` | `zone.z2_level1` | Listener |
| `chapter.ch03_quiet_rooms` | `zone.z3_clinical` | Watcher |
| `chapter.ch04_corpus` | `zone.z4_signal_lab` | – |
| `chapter.ch05_engram_k7` | `zone.z5_memory` (+ Rückkehr `z4`) | – |
| `chapter.ch06_galleries` | `zone.z6_galleries` | Hunter |
| `chapter.ch07_choir` | `zone.z7_choir` | alle |

### 5.6 Querschnitts-Zuständigkeiten, die Doppelungen verhindern
| Thema | Einziger Owner | Andere nutzen |
|-------|----------------|---------------|
| Speichern (wann/welcher Slot) | gameplay-ai CheckpointService (ADR-022) | `AutosaveRequested`, `CheckpointReached`; Flow lädt nur |
| Kopplung | gameplay-ai (ADR-021) | `ICouplingState`, `CouplingChanged` |
| Hum-Feld, Quiet Rooms | world-environment | `IHumField` |
| Rätsellogik | gameplay-ai (ADR-023) | `IPuzzleQuery`, `PuzzleSolved` |
| Terminals, Dokumentinhalte, Feldrekorder, Funk | story-audio (ADR-023/024) | `EquipmentUsed`, `IStoryState` |
| Dokument-Journal (gesammelte IDs) | gameplay-ai | Inhalte via `ILocalizationService` |
| Reale Gegner und Bedrohung | gameplay-ai AI-Director (ADR-025) | `ThreatLevelChanged`, `NearestEnemyChanged`, `EnemyStateChanged` |
| Spannungs-/Taktmodell | gameplay-ai (ADR-029) | `TensionPhaseChanged` |
| Phantome, Mehrdeutigkeit, Kreatur-Vokalisation | story-audio HorrorDirector/Audio (ADR-025, ADR-029) | – (keine `NoiseEvent`s) |
| Layout, Räume, Schlossdaten, Gegner-Marker | world-environment `FacilityLayout.json` (ADR-030) | `IWorldLayoutQuery`, `IEnemySpawnMarkers`, `PlayerRoomChanged` |
| Dokument-/Aufnahme-Anzeige | story-audio | gameplay-ai publiziert `ContentViewRequested` |
| Tonbandanalyse | Logik gameplay-ai, Darstellung story-audio (ADR-023) | `AudioAnalysisChanged` |
| Ambience (Zone/Raum) | story-audio (S-05, ADR-030) | world liefert Ambience-IDs als Daten |
| Laufzeit-Frame-Statistik | rendering-performance (`IPerformanceMonitor`) | QA konsumiert; QA-Offline-Analyse (Python) bleibt bei QA |
| Grafik-Einstellungen speichern | Core `ISettingsService` + `SettingKeys` | keine eigene Persistenz in Sessions |
| Zeitskala (`Time.timeScale`) | Core (`TimeScalePolicy`, angewendet in `GameBootstrap` bei `GameStateChanged`; #134) | Pause = `IGameStateService.TryTransition(Paused)`; niemand sonst schreibt `Time.timeScale` |
| JSON | Core `MiniJson` | keine Kopien in Sessions |

## 6. Spielzustand und Session-Flow

`GameState`: Boot, MainMenu, Loading, Playing, Paused, Cutscene, GameOver, Benchmark. Erlaubte Übergänge sind in
`GameStateMachine.Allowed` hinterlegt und getestet (jeder Zustand hat einen Ausgang).

Der **Session-Flow** (`Assets/_Project/Flow`, Owner lead; Domain `SessionFlowController` mit Tests, Adapter `SessionFlowService`,
Vertrag `Contracts.Flow.ISessionFlow`) orchestriert ausschließlich über Contracts:
- *Neues Spiel:* `ResetWorldState` → `Loading` → `RequestActivateZone(zone.z0_studio)` → Spawn an `spawn.z0_studio_start` → `Playing`.
- *Laden:* `Loading` → `ISaveService.Load(slot)` → Zone aus `LoadedZoneId` aktivieren → Spieler an Fallback-Spawn der Zone
  (`SessionFlowDefaults`) platzieren, die exakte Position stellt die Save-Sektion `player` von gameplay-ai wieder her → `Playing`.
- *Tod:* `PlayerDied` → `GameOver` (4 s) → Laden des neuesten Slots aus `checkpoint`/`autosave`, sonst neues Spiel.
- *Fehler* (Slot unlesbar, Zone-Timeout 60 s, Spawn unbekannt): zurück nach `MainMenu` + `SessionFlowFailed`.
- *Speichern:* nicht im Flow – ausschließlich CheckpointService von gameplay-ai (ADR-022).
- Slots: `Contracts.Flow.SaveSlots` (`autosave`, `checkpoint`, `slot_1` … `slot_5`); Settings separat (eigener Ordner).

## 7. Speichersystem

### 7.1 Semantik (`ISaveService`)
- Alles Persistente implementiert `ISaveable` (`SaveKey`, `SaveVersion`, `Capture`, `Restore`) und registriert sich,
  solange es existiert.
- **Register** → falls Daten im aktuellen Weltzustand: sofortiges `Restore` (gestreamte Objekte erhalten ihren Zustand).
- **Unregister** → vorher `Capture` in den Weltzustand (Zustand überlebt Zonen-Entladen).
- **Load** → alle registrierten Teilnehmer werden wiederhergestellt; ohne Daten erhalten sie `SaveSection.Empty`
  (Version 0) und setzen sich auf Standardwerte.
- Schreiben atomar: `tmp` → `bak` ← alter Stand → `json`. Laden in Reihenfolge Primary → Pending → Backup.
- Fehler einzelner Teilnehmer brechen den Vorgang nicht ab, sondern werden im Ergebnis gemeldet.

### 7.2 Dateiformat (Format 1)
```json
{"format":1,"gameVersion":"0.1.0","savedAtUtc":"2026-12-15T12:00:00.0000000Z","playtimeSeconds":812.4,
 "label":"Krankenstation – Station B","zoneId":"zone.z2_medical",
 "sections":{"player":{"version":1,"values":{"pos.x":{"t":"f","v":12.5},"flare_count":{"t":"i","v":2}}}}}
```
Typ-Tags: `i` int, `f` float, `b` bool, `s` string, `l` Stringliste. Schlüssel sortiert (deterministische Diffs).

### 7.3 Versionierung
- Teilnehmer erhöhen `SaveVersion` bei Layoutänderungen und migrieren in `Restore` anhand `reader.Version`.
- `SaveGame.CurrentFormatVersion` (Dateiformat) ändert nur der Lead; ältere Formate werden migriert, neuere abgelehnt.

## 8. Teststrategie

| Ebene | Ort | Ausführung | Pflicht |
|-------|-----|-----------|---------|
| Domain (engine-frei) | `<Area>/Tests/Domain` (+ Test-asmdef) | Session-Harness (`*Tests.csproj`, CI immer via `run_harnesses.py`) + Unity EditMode | für jede Domain-Logik |
| EditMode (Unity) | `<Area>/Tests/EditMode` | Unity-CI / Editor | für ScriptableObject-Validierung, Editor-Tools |
| PlayMode (Unity) | `<Area>/Tests/PlayMode` | Unity-CI / Editor | für Komponenten-Verhalten |
| Integration | `QA/Tests/PlayMode` | Unity-CI / Editor | Systemübergreifende Szenarien |
| Benchmark | `QA` Benchmark-Runner | MacBook Neo (manuell/automatisiert) | vor jedem Meilenstein |

Regeln: deterministische Tests (keine echte Zeit, kein Zufall ohne Seed), Tests laufen unabhängig voneinander,
keine Tests deaktivieren, um CI grün zu bekommen.

## 9. Contract-Changelog

| Version | Datum | Änderung | Breaking |
|---------|-------|----------|----------|
| 0.1.0 | 2026-12-15 | Erstveröffentlichung: Interaction, Inventory, Health, Perception, Player, Story, Audio, World, Rendering, Performance, Localization, Settings | – |
| 0.2.0 | 2026-12-15 | Story-Kanon (ADR-020): `Coupling` (ICouplingState, CouplingChanged, CouplingThresholds), `World.IHumField`/`HumIntensityChanged`/`AudioZoneChanged`, `Ids` (ZoneIds, ChapterIds, EnemyIds, SurfaceIds), `Story.ChapterChanged`, `Flow` (SaveSlots, CheckpointReached), `Puzzles` (IPuzzleQuery, PuzzleSolved), `Inventory.EquipmentUsed`, `Perception.NearestEnemyChanged`; Fakes FakeCouplingState, FakeHumField, FakePuzzles | nein (additiv) |
| 0.3.0 | 2026-12-15 | `Perception.EnemyBehaviourState`, `EnemyStateChanged`, `TensionPhase`, `TensionPhaseChanged` (ADR-029) | nein (additiv) |
| 0.4.0 | 2026-12-15 | `World.PlayerRoomChanged`, `World.IWorldLayoutQuery` + `FakeWorldLayout` (ADR-030, #76) | nein (additiv) |
| 0.7.0 | 2026-12-15 | `SettingKeys.ContentWarningAcknowledged` = `app.content_warning_acknowledged` (#134; neue Setting-Kategorie `app.`) | nein (additiv) |
| 0.6.0 | 2026-12-15 | `Flow.ISessionFlow`, `SessionFlowFailed`, `SessionFlowDefaults` (L-04); `Ids.GameLayers` (Layer-Indizes/-Namen, Kollisionsregel, L-05) | nein (additiv) |
| 0.5.0 | 2026-12-15 | `Story.ContentViewRequested`, `Puzzles.AudioAnalysisChanged` (#92), `World.IEnemySpawnMarkers`/`EnemySpawnMarker` + Fake, 9 neue `gfx.*`-SettingKeys (#87) | nein (additiv) |

## 10. Systemarchitektur je Modul

Jedes Modul dokumentiert der Owner in `docs/systems/<system>.md` (Design, Datenmodelle, öffentliche Assets, Budget,
Tests). Hier die verbindlichen Eckpunkte.

### 10.1 Input-System (gameplay-ai)
- Ein Actions-Asset `Gameplay/Input/HollowBelowControls.inputactions` mit Maps `Player`, `UI`, `Debug`.
- Gerätewechsel automatisch (Control Schemes `KeyboardMouse`, `Gamepad`); Rebinding persistiert über
  `SettingKeys.BindingOverrides`.
- `IPlayerInputLock` (Referenzzählung) sperrt Spieler-Input in Menüs/Cutscenes. UI-Map bleibt aktiv.
- Accessibility: Hold→Toggle (`ctrl.crouch_toggle`, `ctrl.sprint_toggle`, `ctrl.hold_to_press`).

### 10.2 Player Controller (gameplay-ai)
- `CharacterController`-basiert (keine Rigidbody-Physik für den Spieler), Zustände Gehen/Sprinten/Ducken/Verstecken/
  Lehnen, Ausdauer, Fallschaden.
- Kamera: eigene First-Person-Kamera (kein Cinemachine), Head-Bob/Sway abschaltbar, FOV aus Settings,
  `CameraImpulseRequested` skaliert mit `a11y.camera_shake_scale`.
- Schritte: Untergrund über Physik-Material (§11.3) → `NoiseEvent` + `IAudioCueService.Play("sfx.footstep.<surface>")`.
- Implementiert `IPlayerLocator`, `IPlayerSpawner`, `IPlayerInputLock`, `ISaveable("player")`.

### 10.3 Interaktionssystem (gameplay-ai)
- Ein SphereCast pro Frame (max. 2,0 m) aus der Kamera gegen Layer `Interactable`; Fokus-Wechsel nur bei Änderung.
- Ziel-Komponenten implementieren `IInteractable`; Prompt-Text via `ILocalizationService`.
- Hold-Interaktionen respektieren `ctrl.hold_to_press`. Ergebnis wird als `InteractionPerformed` publiziert.

### 10.4 Inventar und Item-System (gameplay-ai)
- `ItemDefinition` (ScriptableObject): `id` (Stable ID), Name-/Beschreibungs-Key, Kategorie (Key-Item, Verbrauchsgut,
  Werkzeug, Dokument), Stapelgröße, Icon, Inspect-Prefab, Use-Aktion.
- `ItemDatabase` (ScriptableObject) – Lookup per ID, Validierung (eindeutige IDs) als EditMode-Test.
- Inventarmodell als Domain-Klasse (8 Slots + unbegrenzte Key-Items, GDD §6.3); `IInventoryService`, `ISaveable("inventory")`.

### 10.5 Gesundheit, Verletzungen, Stress (gameplay-ai)
- `PlayerVitals` (Domain): Gesundheit 0–100, Verletzungen (`InjuryFlags`) mit Effekten (Blutung: Gesundheitsverlust +
  Spur; Fraktur: Hinken/kein Sprint; Gehirnerschütterung: Distortion + Hörbeeinträchtigung), Stress 0–1.
- Stress steigt durch `StressImpulse`, Dunkelheit, Gegnernähe; sinkt in sicheren Räumen/mit Medikamenten. Wirkung:
  `PerceptionDistortionRequested`, lauteres Atmen (`NoiseEvent Breathing`), Taschenlampen-Zittern.
- Implementiert `IDamageable` auf dem Spieler; publiziert `PlayerVitalsChanged` (gedrosselt, max. 10 Hz) und `PlayerDied`.

### 10.6 Gegner-KI (gameplay-ai)
- Pro Gegner: Hierarchischer Zustandsautomat (Idle/Patrol → Investigate → Search → Hunt → Lose Track) als
  Domain-Logik; NavMeshAgent für Bewegung; `EnemyArchetype` (ScriptableObject) für Sinne, Tempo, Verhalten.
- **AI-Director** (Tickable): verteilt Wahrnehmungs-Updates per Time-Slicing (max. 2 Gegner-Wahrnehmungen pro Frame),
  steuert Intensität/Pausen, publiziert `ThreatLevelChanged`.
- Budget: ≤ 2,0 ms Main Thread für alle KI zusammen (PERFORMANCE_REQUIREMENTS §3), max. 4 aktive Gegner gleichzeitig.
- Archetypen (ADR-020): `enemy.listener` (nur Gehör), `enemy.watcher` (Blick-/Kopplungswahrnehmung, bewegt sich außerhalb
  der Aufmerksamkeit), `enemy.hunter` (Sicht mit Licht + Gehör, prüft Türen/Verstecke). Publiziert zusätzlich `NearestEnemyChanged`.

### 10.7 Wahrnehmung und Geräusche (gameplay-ai)
- Hören: `NoiseEvent` wird gegen Gegner in Reichweite geprüft; Dämpfung durch Distanz und Okklusion (max. 1 Raycast
  pro Paar gegen `WorldStatic`, gecacht pro Event); Ergebnis: Verdachtswert.
- Sehen: Sichtkegel + Lichtstärke am Spieler (Taschenlampe an/aus, Licht-Proben) + Raycast; nur Hunter. Watcher: kennt die
  Position, wenn der Spieler sie ansieht (Kamera-Blickkegel) oder `Coupling01 ≥ CouplingThresholds.ChoirPerceivesPlayer`.
- Kalibrierungstabelle Noise-Radien in `docs/systems/ai.md`.

### 10.8 Beleuchtung (rendering-performance: Technik; world-environment: Platzierung)
- Gemischte Beleuchtung: gebackenes indirektes Licht (Adaptive Probe Volumes oder Lightmaps – ADR durch rendering bis
  M0-Ende), wenige Echtzeit-Schattenlichter (Taschenlampe immer, sonst ≤ 2 gleichzeitig sichtbar).
- `LightProfile`-Prefabs (rendering) definieren erlaubte Lichttypen/Schattenauflösung je Tier; world platziert nur diese.
- Flackern/Ausfall über `PowerStateChanged` und Licht-Controller (world), photosensitivitätssicher (`a11y.reduce_flashing`:
  keine Frequenzen 3–30 Hz mit hohem Kontrast).

### 10.9 Audio (story-audio)
- Alle Gameplay-Sounds über `IAudioCueService` (Pooling, Voice-Limit 32 real, Priorität, Mixer-Routing, Okklusion
  per Low-Pass über ≤ 1 Raycast/Quelle alle 100 ms).
- `AudioCueDefinition` (ScriptableObject): ID, Clips (Varianten), Volume/Pitch-Range, 2D/3D, Rolloff, Priorität, Gruppe.
- Mixer, Snapshots, Ducking, Okklusion, Reverb-Zonen: Audio-Architektur von story-audio (`docs/systems/audio.md`).
  Raumakustik über `AudioZoneChanged` (Volumen platziert world-environment).
- Musik/Ambience: Ambience bei `AudioZoneChanged`/`ZoneStateChanged`, Musikintensität bei `ThreatLevelChanged`/`NearestEnemyChanged`,
  Hum-Schicht aus `IHumField` und `CouplingChanged`. HorrorDirector (Phantome) nach ADR-025.

### 10.10 Story- und Event-System (story-audio)
- `StoryState` (Domain): Flags/Counter, `ISaveable("story")`, implementiert `IStoryState`.
- `StoryEventDefinition` (ScriptableObject): Auslöser (Trigger-ID, Interaktion, Flag-Bedingung, Beat), Bedingungen,
  Aktionsliste (Flag setzen, Item geben, Untertitel/VO, Distortion, Stress, Licht/Power-Befehl via Contract, Autosave).
- Sequenzen laufen als Tickable mit Input-Lock-Token; überspringbar wo sinnvoll. Untertitel-Renderer (UI Toolkit)
  gehört zu story-audio.
- Dokumente/Audio-Logs: `IInteractable`-Komponenten, Text in Lokalisierungstabellen.

### 10.11 Level-Streaming (world-environment)
- Jede Zone = eine additive Szene; Zonen, Räume, Verbindungen, Schlösser, Netze, Spawns und Budgets stehen in
  `FacilityLayout.json` (ADR-030, validiert durch `HollowBelow.World.Domain`). Persistente Szene ist nicht nötig.
- Streaming-Volumes laden Nachbarn vor (Preload), Türschleusen/Aufzüge kaschieren Ladezeiten; max. 3 Zonen geladen.
- Nach dem Entladen `Resources.UnloadUnusedAssets` asynchron, nur in ruhigen Momenten.
- Implementiert `ILevelStreamingService`, `ISpawnPointRegistry`, `IPowerGridService`.

### 10.12 Speicherstände
Siehe §7. Lead stellt Framework; jeder Owner implementiert `ISaveable` für seine Zustände. UI (rendering) baut
Lade-/Speichermenü über `ISaveService.GetSlotIds/TryGetSlotInfo`.

### 10.13 Grafikmenü (rendering-performance)
- Teil der UI-Shell (Optionen → Grafik). Schreibt ausschließlich `SettingKeys` (gfx.*, a11y.* mit Owner rendering).
- Änderungen wirken sofort (Vorschau), Bestätigung mit 15-s-Rücksetz-Dialog bei Auflösungs-/Tier-Änderungen.

### 10.14 Automatische Grafikoptimierung (rendering-performance)
- Erststart: Tier-Erkennung (Systemspeicher, GPU-Name, kurzer 8-s-Kalibrierungslauf in einer Benchmark-Kamera).
- Laufzeit: Dynamic-Resolution-Regler auf Basis der GPU-Frametime (FrameTimingManager), Hysterese, Grenzen je Tier;
  bei dauerhafter Überschreitung Vorschlag Tier-Wechsel. Regel-Logik als Domain-Klasse (testbar).

### 10.15 Performance-Monitoring (rendering-performance)
- `IPerformanceMonitor` über `ProfilerRecorder` (Main Thread, GC Alloc, Draw Calls, SetPass, Speicher) und
  `FrameTimingManager` (CPU/GPU). Ringpuffer 120 Frames, P95 ohne Allokation.
- Debug-Overlay (Taste F3 in Development-Builds), in Release-Builds vollständig entfernt (`#if DEVELOPMENT_BUILD || UNITY_EDITOR`).

### 10.16 Benchmark-System (qa-integration)
- Szenarien als `BenchmarkScenario` (ScriptableObject): Zone, Kamerapfad (Spline-Punkte), Dauer, Warm-up,
  aktivierte Systeme (KI an/aus), Ziel-Tier.
- Start per Hauptmenü (Development) oder Kommandozeile `-benchmark <scenario-id> [-tier Medium] [-quit]`.
- Ergebnis JSON+CSV nach `persistentDataPath/benchmarks/`: Avg/P95/P99/1%-Low Frametime, CPU/GPU, Speicher-Peak,
  GC-Allocs, Bewertung gegen Budgets. Berichte unter `docs/perf-reports/`.

### 10.17 Kopplung und Hum (gameplay-ai, world-environment, story-audio)
- `IHumField` (world): Hum-Volumen mit Präsenz 0–1, Quiet-Room-Volumen, globale Intensität (Story setzt sie, z. B. 0 nach dem Abschalten).
- `ICouplingState` (gameplay): `Coupling` ändert sich je Sekunde aus Hum-Präsenz, Quiet Cap, Quiet Room und Story-Floor
  (Kalibrierung von story-audio, `CouplingModel` als Referenz). Wird mit dem Spieler gespeichert.
- Wirkung: story-audio (Phantome ab 0,25, unzuverlässige Labels ab 0,5, Choir-Schicht), rendering (Effekte ab 0,5),
  AI (Watcher ab 0,75).

### 10.18 Accessibility (verteilt, Koordination lead)
Settings-Keys zentral in `SettingKeys` (Owner je Key dort vermerkt). Umfang: GDD §10. Jeder Owner setzt seine
Keys um; QA prüft per Checkliste.

## 11. Zentrale Projekteinstellungen

### 11.1 Layer (TagManager, Owner lead)
| Nr. | Layer | Verwendung |
|-----|-------|-----------|
| 0 | Default | – |
| 1 | TransparentFX | Unity |
| 2 | Ignore Raycast | Unity |
| 4 | Water | Wasserflächen |
| 5 | UI | Unity |
| 8 | Player | Spieler-Collider |
| 9 | Enemy | Gegner-Collider/Hitboxen |
| 10 | Interactable | Interaktions-Raycasts |
| 11 | WorldStatic | Statische Geometrie (Kollision, Sicht-/Audio-Okklusion) |
| 12 | WorldDynamic | Bewegliche Physikobjekte |
| 13 | Trigger | Trigger-Volumes (Story, Streaming, Ambience, Checkpoints) |
| 14 | FirstPersonView | Arme/Taschenlampe (eigener Render-Pass gegen Clipping) |

Tags werden nicht verwendet (außer Unity-Standard `MainCamera`). Identifikation über Komponenten/Interfaces.
Im Code ausschließlich `Contracts.Ids.GameLayers` verwenden (Indizes, Namen, Kollisionsregel) – keine String-Literale.

### 11.2 Physik und Zeit
Fixed Timestep 0,02 s (50 Hz), Maximum Allowed Timestep 0,0667 s, Auto-Sync-Transforms aus, Kollisionsmatrix:
`Trigger` kollidiert nur mit `Player`/`Enemy`; `FirstPersonView` mit nichts (`GameLayers.ShouldCollide`).

### 11.3 Untergründe und Akustikflächen (Surfaces)
Physik-Materialien `PM_<Surface>` (Owner world, `Environment/PhysicsMaterials/`) auf **allen** Collidern (Böden und Wände).
Liste und Ableitung: `Contracts.Ids.SurfaceIds` (`FromPhysicsMaterialName`, z. B. `PM_Metal_Grate` → `surface.metal_grate`;
unbekannt → `surface.concrete`), inkl. `salt`, `drywall`, `glass`, `shielded_wall`, `door`.
Gameplay leitet den Noise-Radius ab, Audio den Schritt-Cue `sfx.footstep.<surface>` und das Akustikmaterial für die Okklusion.

## 12. ScriptableObject-Richtlinien
- Für **Definitionen** (unveränderliche Daten zur Laufzeit). Laufzeitzustand nie in ScriptableObjects schreiben.
- Jedes Definitionsasset hat ein Stable-ID-Feld und eine `OnValidate`-Prüfung; Datenbanken validieren Eindeutigkeit
  per EditMode-Test.
- `CreateAssetMenu`-Pfad: `Hollow Below/<Bereich>/<Typ>`.

## 13. Coding-Standards (Kurzfassung)
- C# 9; Namespaces `HollowBelow.<Area>[.<Teil>]`; ein öffentlicher Typ pro Datei (Ausnahme: kleine zugehörige
  Structs/Enums in Contracts-Dateien).
- PascalCase für Typen/Member, `_camelCase` für private Felder, `[SerializeField] private` statt öffentlicher Felder.
- Keine LINQ, `foreach` über Interfaces, String-Verkettung, Lambdas mit Captures oder `GetComponent` in Per-Frame-Pfaden.
- Kein `async void` außer Unity-Event-Handlern; Unity-6-`Awaitable` für asynchrone Abläufe, abbrechbar über
  `destroyCancellationToken`.
- XML-Doku für alle öffentlichen Typen in Contracts und Domain.
- Fehlerbehandlung: ungültige Eingaben an Systemgrenzen prüfen (Stable IDs, Bereiche), Fehler loggen über
  `HollowBelow.Core.Logging.Log` mit Kanal; keine stillen `catch {}`.
- Keine Netzwerkzugriffe, keine Telemetrie, keine Hintergrund-Threads ohne ADR.
