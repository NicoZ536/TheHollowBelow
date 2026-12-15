# Status: `gameplay-ai`

> Nur diese Session schreibt in diese Datei. Lead liest sie bei jedem Integrationszyklus.

## Aktuell
- #112/#115 gemergt (G-12, G-08, G-13, G-14). G-15 (#131) Taschenlampe nach Rendering-Spec im PR. Danach: Unity-Sichtung und Messungen auf dem MacBook Neo (human-required).

## Erledigt
- G-01 Input: Actions-Asset (Player/UI/Debug, Tastatur+Maus/Gamepad, generiert), `PlayerInputReader`, Rebinding + Persistenz, Input-Lock.
- G-02 Player Controller + Kamera (Head-Bob/Shake/FOV/Komfort), Taschenlampe, Fallschaden, Untergründe `PM_<Surface>`.
- G-03 Interaktion (SphereCast, Hold/Press, Accessibility), Türen/Schubladen (Schlüssel/Verklemmt/Barrikade/Versiegelt/Strom/Layout-Locks), Pickups, Dokumente, Leichen/Behälter, Verstecke, Sitzplätze, Untersuchen.
- G-04 Items/Inventar (8 Slots + Key-Items, ItemDefinition/ItemDatabase-Assets, Benutzen), Ausrüstung (`EquipmentUsed`), Quiet Cap.
- G-05 Gesundheit/Verletzungen/Stress.
- G-06 Wahrnehmung/Geräuschmodell (Kalibrierung `docs/systems/ai.md` §3).
- G-07/G-10 KI-Framework, AI-Director (Time-Slicing, Threat, NearestEnemy), Listener/Watcher/Hunter v1, Story-Reaktionen.
- G-09 Kopplung (`ICouplingState`, `CouplingChanged`, Quiet Cap, Story-Floor, gespeichert).
- G-11 Contract-Anbindung 0.2.0–0.4.0 (SaveSlots, Flow.CheckpointReached, ChapterChanged, IPuzzleQuery/PuzzleSolved, TensionPhaseChanged, EnemyStateChanged inkl. Listen, IWorldLayoutQuery).
- Rätselsystem (Sicherungskasten, Stromverteilung, Keypad, Tonbandanalyse, Reparatur, Kartenleser), Checkpoints/Speichern (ADR-022), Schwierigkeitsgrade, Spannungsmodell + Welt-Horrorereignisse.
- #53/#58: Branch angeglichen, Test-asmdefs, `.meta` vollständig.
- PR #93 gemergt (G-01..G-07, G-09..G-11).
- G-12: `ContentViewRequested`/`AudioAnalysisChanged` als Contracts (keine lokalen Duplikate), Spawns über `IEnemySpawnMarkers` (getestet mit `FakeEnemySpawnMarkers`).
- G-13: Lade-Logik entfernt (Session-Flow lädt), Todeszähler wird nach Tod + LoadCompleted übernommen; Layer über `GameLayers`.
- G-15: Taschenlampe nach #124 (LP_Flashlight bzw. Spec-Spot, Montage 0,18/−0,12/0,25 m, Untergrenze 15 %, max. 3 Umschaltungen/s, `a11y.reduce_flashing`), Domain-Tests.
- G-14: `SandboxWorldServices` (Ersatz-Stromnetz für Testszenen) nur in Editor- und Development-Builds.
- G-08: HUD (Prompt mit Halte-Fortschritt, Rettungsuhr mit Vitalwerten, Item-Feedback, Speicheranzeige), gestylt mit dem UI-Theme R-08 (a11y über ThemedDocument).

## Blocker / benötigt von anderen
- story-audio: Lokalisierungs-Keys `hud.watch.*`, `hud.toast.*`, `ui.interact.*`; Cues laut `docs/systems/gameplay.md` §3 / `ai.md` §4.
- world-environment: `IEnemySpawnMarkers` (W-11, #98).
- world-environment: `IHumField`, `IWorldLayoutQuery`, `IPowerGridService` registrieren; Physik-Materialien `PM_<Surface>`; Lichtproben backen.
- lead: INTEGRATION_LOG-Eintrag (Datei gehört lead) – Text unten.

## Benötigte Mensch-Schritte
- In Unity: `Hollow Below/Gameplay/Build Gameplay Test Scene` ausführen, Play drücken, Checkliste aus dem PR durchgehen
  (Unity-Compile, EditMode-Tests, Bewegungsgefühl, KI-Verhalten). Profiler auf dem MacBook Neo: `AISystem.Tick` ≤ 2 ms bei 4 Gegnern.

## Übergabe-Notizen
- Domain engine-frei (`Gameplay/Domain`, `AI/Domain`), Contract-Typen werden über Ports gespiegelt; Parität in CI (`ContractParity`).
- `EngineCheck` (lokal): `dotnet build "Assets/_Project/Gameplay/DotNetHarness~/EngineCheck/GameplayAI.EngineCheck.csproj"` kompiliert die Unity-Schicht gegen Unity-Referenzen.
- Vorschlag INTEGRATION_LOG: „gameplay-ai liefert Gameplay- und KI-Systeme (PR agent/gameplay-ai): Contracts implementiert
  IInventoryService, IPlayerLocator, IPlayerSpawner, IPlayerInputLock, IDamageable, IInteractable, ICouplingState,
  IPuzzleQuery; publiziert NoiseEvent, InteractionPerformed, InventoryChanged, PlayerVitalsChanged, PlayerDied,
  ThreatLevelChanged, NearestEnemyChanged, EnemyStateChanged, TensionPhaseChanged, CouplingChanged, PuzzleSolved,
  EquipmentUsed; alleiniger Save-Schreiber (autosave/checkpoint/slot_n). Terminal-Logik entfernt (ADR-023)."
