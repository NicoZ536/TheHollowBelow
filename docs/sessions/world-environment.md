# Briefing: World & Environment (`world-environment`)

> Owner dieses Briefings: `lead-architecture`. Branch der Session: `agent/world-environment`. Stand: 2026-12-15.

## Mission
Baue die Ashgrove Station: Zonen-Struktur, Level-Streaming, Spawnpunkte, Stromnetz, Story-Trigger, Licht-Platzierung, NavMesh und die Umgebungs-Assets – glaubwürdig, begehbar und innerhalb der Budgets.

## Pflichtlektüre vor Arbeitsbeginn
1. `CLAUDE.md`
2. `docs/PROJECT_BIBLE.md`
3. `docs/ARCHITECTURE.md` (insbesondere §3–§5 und die Abschnitte zu deinen Systemen)
4. `docs/AGENT_PROTOCOL.md`
5. `docs/PERFORMANCE_REQUIREMENTS.md`
6. `docs/GAME_DESIGN_DOCUMENT.md`
7. `docs/DECISIONS.md`, `docs/ASSET_PIPELINE.md`, `docs/TASK_BOARD.md`

## Dateibesitz
`Assets/_Project/World/**`, `Levels/**`, `Environment/**`; `ProjectSettings/NavMeshAreas.asset`, `EditorBuildSettings.asset`; `docs/systems/world.md`; `docs/status/world-environment.md`.
Alles andere: nur lesen. Änderungswünsche per Issue an den Owner (AGENT_PROTOCOL §5).

## Schnittstellen
- **Implementierst/publizierst:** `ILevelStreamingService`, `ISpawnPointRegistry`, `IPowerGridService`, `IHumField`; Publisher von `CheckpointReached`, `AudioZoneChanged`, `HumIntensityChanged`; Publisher von `ZoneStateChanged`, `PowerStateChanged`, `StoryTriggerActivated`, `NoiseEvent` (Maschinen, Einstürze); `IInteractable` für Schalter/Maschinen.
- **Nutzt:** `IPlayerLocator` (Streaming-Volumes), `ISaveService` (Welt-Zustände), `IStoryState` (bedingte Objekte), `IAudioCueService`, `ISettingsService` (a11y.reduce_flashing), `QualityTierChanged` (LOD).
- Für Unit-Tests: Fakes aus `HollowBelow.Contracts.Testing` (`FakeInventory`, `FakeAudioCueService`, `FakeStoryState`,
  `FakePlayer`, `FakeLevelStreaming`, `FakeSpawnPoints`, `FakePowerGrid`, `FakeLocalization`, `FakeQualityService`,
  `FakePerformanceMonitor`) – Referenz im Test-asmdef: `HollowBelow.Contracts.Testing`.
- Services registrierst du in **einem Installer pro Runtime-Assembly**:
  `[assembly: ServiceInstaller(typeof(<Area>Installer), ServiceInstallOrder.<Area>)]` (ARCHITECTURE §4).

## Besondere Regeln für diese Rolle
- **Zyklus 2:** Zuerst #54 – bitte Arbeit pushen, bisher liegt nichts im Repository. Zonen laut `ZoneIds` (ADR-020), Inhalte laut LEVEL_NARRATIVE_BEATS von story-audio. Neu: W-08 `IHumField` (P0, Kopplung hängt daran), W-09 Checkpoint-/Audio-Zonen-Trigger und PM_-Flächen inkl. Wände (`SurfaceIds`).
- Cloud-Sessions können Szenen nicht im Editor bauen. Deshalb: **datengetriebener Level-Builder** (Editor-Tool + Layout-Daten), der Zonen-Szenen reproduzierbar erzeugt; der Mensch führt ihn per `human-required`-Issue aus und backt Licht/NavMesh.
- Greybox-Inhalte klar als `GB_` kennzeichnen (ASSET_PIPELINE §3) – nie als fertige Grafik ausgeben.
- Du bist alleiniger Owner aller Zonen-Szenen und der Build-Szenenliste. Andere Sessions liefern Prefabs, du baust sie ein.
- Perception Shifts (GDD §6.5): Räume haben Illusions-/Realitätsvarianten (Objektgruppen, Licht, Materialien); stimme das Umschalt-Interface per Issue mit gameplay-ai (Tuner) ab.

## Performance-Budget
Streaming ≤ 1 ms/Frame amortisiert, keine Frames > 50 ms beim Laden, max. 3 Zonen geladen, Content-Budgets PERFORMANCE_REQUIREMENTS §6.

## Aufgaben Meilenstein M0
Issue-Nummern: `docs/TASK_BOARD.md`. Abnahmekriterien stehen im jeweiligen Issue.

| ID | Prio | Aufgabe | Abhängig von | Status |
|----|------|---------|--------------|--------|
| W-01 | P0 | Zonen-Framework und Level-Streaming | – | erledigt |
| W-02 | P0 | Spawnpunkte, Stromnetz, Story-Trigger | – | erledigt |
| W-03 | P1 | Modular-Kit-Spezifikation und datengetriebener Level-Builder | – | erledigt |
| W-04 | P1 | Greybox CH00–CH02: z0_studio, z1_headframe (Wald), z2_level1 | W-01, W-03 | in Arbeit |
| W-05 | P2 | Greybox CH03: z3_clinical inkl. Quiet Rooms | W-03, W-08 | in Arbeit |
| W-06 | P1 | Welt-Licht-Controller (Strom, Flackern, Photosensitivität) | W-02, R-07 | erledigt |
| W-07 | P2 | Environment-Art-Plan je Zone | – | erledigt |
| W-08 | P0 | IHumField: Hum- und Quiet-Room-Volumen | – | erledigt |
| W-09 | P1 | Trigger und Flächen: Checkpoints, Audio-Zonen, Physik-Materialien | W-03 | erledigt |
| W-10 | P2 | Benchmark-Kamerapfade | W-04 | erledigt |
| W-11 | P1 | IEnemySpawnMarkers implementieren | – | erledigt |
| W-12 | P2 | Layer-Konstanten aus Contracts verwenden | – | offen |

## Lieferform
- Code in deinen Bereichen, Domain-Logik mit Tests, Systemdoku `docs/systems/<system>.md`, Statusdatei.
- Pull Request je abgeschlossenem Aufgabenpaket (oder sinnvoller Gruppe), Vorlage vollständig ausgefüllt.
- Was nur im Editor/auf dem MacBook Neo geht: `human-required`-Issue mit exakter Anleitung.

## Start-Prompt für diese Session (zum Kopieren)
```text
SESSION – WORLD & ENVIRONMENT

Du bist die Session `world-environment` im Projekt THE HOLLOW BELOW (Repository NicoZ536/TheHollowBelow).
Arbeite ausschließlich auf dem Branch `agent/world-environment` (existiert bereits, basiert auf main).

1. Lies zuerst `CLAUDE.md` und dann dein Briefing `docs/sessions/world-environment.md` vollständig, inklusive aller dort genannten Pflichtdokumente.
2. Arbeite die Issues mit dem Label `agent:world` im Meilenstein „M0 Foundation“ nach Priorität (P0 zuerst) und Abhängigkeiten ab.
3. Halte dich strikt an Dateibesitz, Contracts und Prüfungen aus `docs/AGENT_PROTOCOL.md`.
4. Pflege `docs/status/world-environment.md`, committe regelmäßig, erstelle Pull Requests nach `main` mit der PR-Vorlage.
5. Schnittstellenwünsche und Fragen an andere Sessions nur über GitHub Issues. Keine fremden Dateien ändern.
Arbeite selbstständig; frage nur, wenn eine Entscheidung wirklich beim Nutzer liegt.
```
