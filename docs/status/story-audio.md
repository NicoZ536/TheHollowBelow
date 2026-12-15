# Status: `story-audio`

> Nur diese Session schreibt in diese Datei. Lead liest sie bei jedem Integrationszyklus.

## Aktuell (2026-12-15)
- Kanon übernommen (ADR-020): `docs/narrative/` (Story-Bibel, Formate, Stimmen, Beat-Manifest) auf Stable IDs, `ZoneIds`/`ChapterIds`, Kopplung (ADR-021).
- Inhalte CH00–CH07, Enden, Barks und Dokumente (DE/EN) werden geschrieben bzw. validiert (`Story/Content`).
- Story-Runtime (State-Service, Lokalisierung, Sequenz-Player, Untertitel/Choices/Leseansicht in UI Toolkit, Dokumente/Archiv) in Arbeit.

## Erledigt
- Audio-Domain (getestet): Cue-Specs, Variationen, Distanz/Luftabsorption, Nahfeld, Okklusion mit 1 Strahl/100 ms, Ducking,
  Musik-Zustandsautomat mit Stille-Budget, Spannung, adaptive Soundscape, Hörbeeinträchtigung, HorrorDirector (Vertrauensbudget),
  Kreatur-Atem, Poisson-Details, Voice-Limiter, Reverb-Presets, Cue-Manifest (189 Cues), Akustikzonen-Tabelle.
- Audio-Runtime: `IAudioCueService` (Pool 40, Voice-Limits, Okklusion, Nahfeld, Fades), Bus-Mixer (Settings, Snapshots, Ducking,
  optionales Mixer-Asset), AmbienceDirector (Zonen, Hum, Choir, Details, Reverb, Kopplung, IHumField, AudioZoneChanged),
  MusicDirector, HorrorDirectorService (ADR-025), Editor-Import des Manifests, `AudioManager.asset` (32/64 Stimmen).
- Story-Domain (getestet): .hollow-Parser (zweisprachig), Skript-Bibliothek, Dialog-Runner, StoryState (ISaveable), vier Enden,
  Lokalisierungstabelle (TSV, Fallback), Dokumente, Sprecher, Untertitel-Layout, Terminal-Modell (ADR-023), Content-Validierung.
- Harness `Assets/_Project/Story/DotNetHarness~/StoryAudio.Tests.csproj`.
- Systemdoku `docs/systems/audio.md`.

## Blocker / benötigt von anderen
- world-environment: Akustikzonen platzieren und `AudioZoneChanged("audiozone.*")` publizieren; IDs aus
  `Assets/_Project/Audio/Content/audio_zones.tsv`; `IHumField`; Physik-Material `PM_Shielded_Wall` für Quiet Rooms; Trigger-IDs
  laut `docs/narrative/LEVEL_NARRATIVE_BEATS.md`; `PaSpeakerMarker` an Wandlautsprechern.
- gameplay-ai: Gegner-Cues nach `docs/systems/audio.md` §8 über `IAudioCueService`; `EquipmentUsed` für Rekorder/Funk (S-10).

## Benötigte Mensch-Schritte
- Unity: Menü *Hollow Below/Audio/Import Cue Manifest* ausführen (legt `AudioCueLibrary` + Cue-Assets an), Ergebnis committen.
- Audio-Beschaffung: alle Cues haben Status `missing` (Manifest `Audio/Content/audio_cues.tsv`, Beschaffungsplan `docs/systems/audio.md` §12).
- Optional: AudioMixer-Asset nach `docs/systems/audio.md` §5.1 anlegen und als `AudioMixerProfile` hinterlegen.
- OPEN-02 (Sprachaufnahmen) entscheiden.

## Übergabe-Notizen
- Unity-abhängiger Code ist nicht im Editor kompiliert (H-03); lokal gegen API-Stubs geprüft.
