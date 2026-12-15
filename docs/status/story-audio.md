# Status: `story-audio`

> Nur diese Session schreibt in diese Datei. Lead liest sie bei jedem Integrationszyklus.

## Aktuell (2026-12-15)
- PR #91 (Grundstand) und #105 (#104, NaN im Manifest) sind gemergt. Neuer PR `agent/story-audio` → `main` mit S-05, S-06, S-07,
  S-09, S-10, S-11, Theme-Anbindung (R-08) und BM-07-Zusage (#84).

## Erledigt
- Audio-Domain (getestet): Cue-Specs (nur endliche Zahlen), Variationen, Distanz/Luftabsorption, Nahfeld, Okklusion
  (1 Strahl/100 ms), Ducking, Musik-Zustandsautomat mit Stille-Budget, `PacingTension` (folgt `TensionPhaseChanged`),
  adaptive Soundscape, Hörbeeinträchtigung, HorrorDirector (Budget je Phase, Fairness-Regel ADR-025), Kreatur-Stimmregeln,
  Atem, Poisson-Details, Voice-Limiter, Reverb-Presets, Manifest (335 Cues), Akustikzonen-Tabelle (aus `FacilityLayout.json`),
  `TapeAnalysisMix`, `RecorderBuffer`/`RadioModel`, `SoundLabelPolicy`, `HumVoicing`.
- Audio-Runtime: `IAudioCueService` (Pool 40, Voice-Limits, Okklusion, Nahfeld, Mikrofon-Tap, Pitch/Filter je Stimme),
  Bus-Mixer, AmbienceDirector (Zonen/Raum-Layer aus world-Layout, Hum-Stimmung aus `HumIntensityChanged`, Choir, Reverb),
  MusicDirector, HorrorDirectorService (Phantome, Captions, Etiketten), CreatureAudioDirector (`EnemyStateChanged`),
  AudioAnalysisPresenter, Feldrekorder, Funkgerät, PA-Anker.
- Story-Domain (getestet): Parser (zweisprachig, validiert `@on_interact/@on_puzzle/@on_flag/@requires`), Runner, StoryState,
  vier Enden, Kopplungs-Floors, Lokalisierung, Dokumente, Sprecher, Untertitel, Terminals (Modell + Sitzung), Content-Routing,
  Text-Reveal, Content-Validierung.
- Inhalte: Skripte CH00–CH07 + Enden + Epiloge, Barks, 49 Dokumente, 5 Terminals, UI-/Caption-Texte – validiert.
- Story-Runtime: Sequenz-Player (Prioritäten, VO, Choices, Zeilen überspringen, PA-Ortung), StoryDirector (`@trigger`,
  `@on_puzzle`, `@on_flag`, `@on_interact`, `@requires`, `@pool`, Kapitel → Kopplungs-Floor, `ContentViewRequested` →
  Leseansicht/Aufnahme mit Erstwirkung), Terminals (Controller, View, Interactable), Overlay, Analyse- und Geräte-Ansicht,
  alle Views im gemeinsamen UI-Theme (`hb-*`).
- Harness `Assets/_Project/Story/DotNetHarness~/StoryAudio.Tests.csproj`: 149 Tests grün; `run_harnesses.py` 7/7 grün.
- Doku: `docs/systems/audio.md` (u. a. §6.1 Leitmotive, §10.1–10.3 Geräte/Etiketten/PA), `docs/systems/story.md`
  (§6 Startbedingungen, §6.1 QA-Einstiegspunkte, §10.1 Theme).

## Blocker / benötigt von anderen
- world-environment: #116 doppelter Raumhall (Generator-`AudioReverbZone`s); `PaSpeakerMarker` mit `Powered` an
  Wandlautsprechern; `IHumField`/`HumIntensityChanged`; Physik-Material `PM_Shielded_Wall` für Quiet Rooms; Trigger-IDs laut
  `docs/narrative/LEVEL_NARRATIVE_BEATS.md`; Klavier-Prop in der Kantine (CH02).
- gameplay-ai: Fortbewegungs-Cues der Gegner (`sfx.enemy.*`) über `IAudioCueService`; Interactable-IDs für `@on_interact`
  (Stable IDs) bei Bedarf abstimmen.
- qa-integration: BM-07 mit periodischem Trigger fahren (#84, Kommentar).

## Benötigte Mensch-Schritte
- Unity: Menüs *Hollow Below/Audio/Import Cue Manifest*, *Hollow Below/Story/Rebuild Content Set* und
  *Hollow Below/Story/Create Overlay Prefab* ausführen (nach *Hollow Below → UI → Generate Theme Assets*), Ergebnisse
  committen; Compile-Fehler melden (bisher nur gegen Stubs geprüft).
- Audio-Beschaffung: alle Cues haben Status `missing` (Manifest `Audio/Content/audio_cues.tsv`, Plan `docs/systems/audio.md` §12).
- Optional: AudioMixer-Asset nach `docs/systems/audio.md` §5.1 anlegen und als `AudioMixerProfile` hinterlegen.
- OPEN-02 (Sprachaufnahmen/Lizenzen) entscheiden.

## Übergabe-Notizen
- Unity-abhängiger Code ist nicht im Editor kompiliert (H-03); lokal gegen API-Stubs geprüft.
