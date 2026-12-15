# Status: `story-audio`

> Nur diese Session schreibt in diese Datei. Lead liest sie bei jedem Integrationszyklus.

## Aktuell (2026-12-15)
- PR `agent/story-audio` → `main` gestellt (S-01 … S-09 Grundstand). Als Nächstes: S-10 Feldrekorder/Funk, Terminal-Laufzeit,
  Unity-EditMode/PlayMode-Tests, Überspringen von Zeilen.

## Erledigt
- Audio-Domain (getestet): Cue-Specs, Variationen, Distanz/Luftabsorption, Nahfeld, Okklusion mit 1 Strahl/100 ms, Ducking,
  Musik-Zustandsautomat mit Stille-Budget, Spannung, adaptive Soundscape, Hörbeeinträchtigung, HorrorDirector (Vertrauensbudget),
  Kreatur-Atem, Poisson-Details, Voice-Limiter, Reverb-Presets, Cue-Manifest (189 Cues), Akustikzonen-Tabelle.
- Audio-Runtime: `IAudioCueService` (Pool 40, Voice-Limits, Okklusion, Nahfeld, Fades), Bus-Mixer (Settings, Snapshots, Ducking,
  optionales Mixer-Asset), AmbienceDirector (Zonen, Hum, Choir, Details, Reverb, Kopplung, IHumField, AudioZoneChanged),
  MusicDirector, HorrorDirectorService (ADR-025), Editor-Import des Manifests, `AudioManager.asset` (32/64 Stimmen).
- Story-Domain (getestet): .hollow-Parser (zweisprachig), Skript-Bibliothek, Dialog-Runner, StoryState (ISaveable), vier Enden,
  Lokalisierungstabelle (TSV, Fallback), Dokumente, Sprecher, Untertitel-Layout, Terminal-Modell (ADR-023), Content-Validierung.
- Inhalte: Skripte CH00–CH07 + Enden + Epiloge (≈ 865 Zeilen DE/EN), 80 Barks, 49 Dokumente, UI- und Caption-Texte – validiert.
- Story-Runtime: StoryState-/Lokalisierungs-Service, Content-Set, Sequenz-Player (Prioritäten, VO/Schätzdauer, Choices),
  StoryDirector (@trigger, @on_puzzle, @on_flag, @pool, Kapitel → `ChapterChanged` + Kopplungs-Floor), Overlay in UI Toolkit
  (Untertitel, Geräusch-Untertitel, Choices, Leseansicht), Dokumente/Audio-Logs/Archiv, Editor-Menüs.
- Audio an Contracts 0.4.0: `TensionPhaseChanged` (keine eigene Pacing-Wahrheit), `EnemyStateChanged` (CreatureAudioDirector),
  `CouplingChanged`, `IHumField`, `AudioZoneChanged`, `NearestEnemyChanged`; Geräusch-Untertitel.
- Harness `Assets/_Project/Story/DotNetHarness~/StoryAudio.Tests.csproj` (120 Tests grün).
- Systemdoku `docs/systems/audio.md`.

## Blocker / benötigt von anderen
- world-environment: Akustikzonen platzieren und `AudioZoneChanged("audiozone.*")` publizieren; IDs aus
  `Assets/_Project/Audio/Content/audio_zones.tsv`; `IHumField`; Physik-Material `PM_Shielded_Wall` für Quiet Rooms; Trigger-IDs
  laut `docs/narrative/LEVEL_NARRATIVE_BEATS.md`; `PaSpeakerMarker` an Wandlautsprechern.
- gameplay-ai: Fortbewegungs-Cues der Gegner (`sfx.enemy.*`) über `IAudioCueService`; Hunter-Runden zur vollen/halben Stunde
  (in Dokumenten angekündigt); Abstimmung Dokument-Archiv (`story_archive`) vs. Dokument-Journal (ARCHITECTURE §5.6).
- world-environment: Grid-ID für Ebene −4 (Strom CH06), Trigger `trigger.mem_chapel_piano`, `trigger.l2_airlock_failed`,
  Klavier-Prop in der Kantine (CH02), Ambience-IDs je Raum mit `audio_zones.tsv` abgleichen.

## Benötigte Mensch-Schritte
- Unity: Menüs *Hollow Below/Audio/Import Cue Manifest*, *Hollow Below/Story/Rebuild Content Set* und
  *Hollow Below/Story/Create Overlay Prefab* ausführen, Ergebnisse committen; Compile-Fehler melden (bisher nur gegen Stubs geprüft).
- Audio-Beschaffung: alle Cues haben Status `missing` (Manifest `Audio/Content/audio_cues.tsv`, Beschaffungsplan `docs/systems/audio.md` §12).
- Optional: AudioMixer-Asset nach `docs/systems/audio.md` §5.1 anlegen und als `AudioMixerProfile` hinterlegen.
- OPEN-02 (Sprachaufnahmen) entscheiden.

## Übergabe-Notizen
- Unity-abhängiger Code ist nicht im Editor kompiliert (H-03); lokal gegen API-Stubs geprüft.
