# Audio-Architektur – THE HOLLOW BELOW

**Owner:** Audio Direction (Session 5). **Status:** Verbindlich für Implementierung und Content.
Verwandte Dokumente: `PSYCHOLOGICAL_SOUND_DESIGN.md`, `CREATURE_AUDIO.md`, `MUSIC_DESIGN.md`, `AUDIO_ASSET_PIPELINE.md`, `MIXER_CONFIGURATION.md`, `Docs/Integration/AUDIO_NARRATIVE_INTERFACES.md`.

> Ziel: Eine Atmosphäre, in der der Spieler selbst in einem scheinbar leeren Raum Angst bekommt. Ton ist kein Effektlayer, sondern das primäre Horror-Werkzeug und eine Spielmechanik.

---

## 1. Middleware-Evaluation

### 1.1 Anforderungen

| Anforderung | Gewicht |
|---|---|
| 3D-Positionierung, Distanzkurven, Occlusion, Raumakustik pro Zone | Muss |
| Adaptive Musik mit Stems, Übergängen, Stingers | Muss |
| Audio-Ducking, Snapshots | Muss |
| Zufallsvariationen, No-Repeat | Muss |
| HRTF/binaurale Wiedergabe (Atem „direkt am Ohr“, Ortung hinten/vorne) | Sehr wichtig |
| Testbarkeit ohne Engine (CI) | Wichtig |
| Lizenzkosten/Abhängigkeiten für ein Indie-Projekt | Wichtig |
| Plattformen: Windows/Linux/macOS (PC-First), Konsolen optional | Wichtig |

### 1.2 Optionen

| Kriterium | Unity Audio (built-in) | FMOD Studio | Wwise |
|---|---|---|---|
| 3D, Rolloff, Doppler | Ja | Ja | Ja |
| Occlusion | Eigenimplementierung (Raycasts + Low-Pass) | Parameter + eigene Raycasts | Eingebaute Obstruction/Occlusion-API + Raycasts |
| Raumakustik | AudioReverbZone + Mixer-Snapshots | Snapshots, Reverb-Busse | Rooms & Portals, Reverb-Busse |
| Adaptive Musik | Eigenimplementierung (Stems + Crossfade + DSP-Zeit-Scheduling) | Sehr stark (Timeline, Transition Regions, Quantisierung) | Sehr stark (Interactive Music Hierarchy) |
| Authoring durch Sounddesigner ohne Code | Begrenzt | Sehr gut | Sehr gut |
| HRTF | Über Spatializer-Plugin (z. B. Steam Audio) | Über Plugin (Steam Audio, Resonance) | Integriert (Wwise Spatial Audio) + Plugins |
| Lizenz | In Unity enthalten | Indie-Tier laut fmod.com für Budgets < 600k USD (Freistellung zusätzlich an Umsatzgrenze geknüpft – **vor Entscheidung im FMOD-EULA prüfen**) | Indie-Tier laut audiokinetic.com für Budgets bis 250k USD, Lizenz je Plattform |
| Zusätzliche Toolchain | Keine | FMOD Studio + Unity-Integration, Bank-Builds | Wwise Authoring + Integration, SoundBanks |
| CI/Offline-Test | Leicht | Mittel | Mittel |

Quellen (Stand Recherche 12/2026): fmod.com/licensing, audiokinetic.com/pricing/for-games. Preise und Schwellen ändern sich – vor Vertragsentscheidung erneut prüfen.

### 1.3 Entscheidung

**Phase 1 (jetzt bis Vertical Slice): Unity Audio + eigene Audio-Engine-Schicht + Steam Audio als Spatializer (optional).**

Begründung:
1. Alle geforderten Funktionen (Occlusion, Reverb-Zonen, Ducking, adaptive Musik, Variationen) sind mit Unity-Bordmitteln plus der hier implementierten Logikschicht umsetzbar.
2. Keine Lizenz-, Budget- oder Plattformabhängigkeit, solange Budget und Publisher-Struktur (PROJECT_BIBLE fehlt aktuell) unbekannt sind.
3. Die gesamte Entscheidungslogik (Musikzustände, Horror-Director, Occlusion-Modell, Ducking, Variationen, Dialog, Untertitel) liegt in **engine-unabhängigem C#** (`HollowBelow.Audio.Core`, `HollowBelow.Narrative.Core`) und ist ohne Unity getestet.
4. Die Wiedergabe ist hinter `IAudioBackend` gekapselt. Ein FMOD- oder Wwise-Backend ersetzt nur die Adapter-Schicht; Event-IDs, Trigger, Director und Content bleiben unverändert.

**Re-Evaluation am Vertical Slice** (Kriterien): Wenn (a) Sounddesigner Musikübergänge ohne Programmierer iterieren müssen oder (b) mehr als ~400 gleichzeitig verwaltete Event-Definitionen entstehen oder (c) Konsolen-Ports beauftragt werden → Wechsel auf FMOD Studio (geringere Integrationskosten als Wwise für Unity, Indie-Tier passt voraussichtlich).

**Spatializer:** Steam Audio (Valve, Open Source; Lizenz vor Einsatz im Repository des Herstellers verifizieren) für HRTF. Fallback ohne Plugin: Unity-Panning + eigene Nahfeld-Simulation (`NearFieldProcessor`, Abschnitt 4.6). Das Spiel ist **vollständig ohne Spatializer-Plugin spielbar**; HRTF ist Qualitätsstufe, keine Abhängigkeit.

---

## 2. Schichtenmodell

```
┌─────────────────────────────────────────────────────────────────────────┐
│ Content (Daten)                                                         │
│  AudioEventLibrary (SO) · ReverbPresetLibrary (SO) · MusicStateConfig   │
│  .hollow-Dialoge · speakers.json · audio_asset_manifest.csv              │
├─────────────────────────────────────────────────────────────────────────┤
│ Gameplay-Schnittstelle (Session 3/4)                                    │
│  AudioEvents (statische Fassade) · INoiseListener · NoiseEvent           │
│  ThreatSignals (Kreaturzustände) · NarrativeTriggerVolume                │
├─────────────────────────────────────────────────────────────────────────┤
│ Unity-Runtime (HollowBelow.Audio / HollowBelow.Narrative)               │
│  AudioService · EmitterPool · OcclusionProcessor · AudioZone            │
│  ReverbZoneBlender · MusicDirector · DuckingController                  │
│  HorrorDirectorBehaviour · CreatureAudio · FootstepAudio · SoundTrigger │
│  DialoguePlayer · SubtitlePresenter · NarrativeService                  │
├─────────────────────────────────────────────────────────────────────────┤
│ Core-Logik (engine-unabhängig, unit-getestet)                           │
│  VariationSelector · AttenuationModel · OcclusionModel · DuckingModel   │
│  MusicStateMachine · AdaptiveSoundscapeModel · HorrorDirector           │
│  TensionModel · VoiceLimiter · HollowScriptParser · DialogueRunner      │
│  SubtitleFormatter · NarrativeState · EndingResolver                    │
├─────────────────────────────────────────────────────────────────────────┤
│ Backend: IAudioBackend → UnityAudioBackend (später optional FMOD)       │
└─────────────────────────────────────────────────────────────────────────┘
```

Assemblies:

| Assembly | Pfad | Engine-Referenzen |
|---|---|---|
| `HollowBelow.Audio.Core` | `Assets/HollowBelow/Scripts/Audio/Core` | Nein (`noEngineReferences: true`) |
| `HollowBelow.Narrative.Core` | `Assets/HollowBelow/Scripts/Narrative/Core` | Nein |
| `HollowBelow.Audio` | `Assets/HollowBelow/Scripts/Audio/Runtime` | Ja |
| `HollowBelow.Narrative` | `Assets/HollowBelow/Scripts/Narrative/Runtime` | Ja (+ TextMeshPro für Untertitel-View) |
| `HollowBelow.Audio.Editor` | `Assets/HollowBelow/Scripts/Audio/Editor` | Editor |
| Tests | `Assets/HollowBelow/Tests/EditMode` | NUnit, laufen im Unity Test Runner **und** via `dotnet test` (`Tools/CoreTests`) |

---

## 3. Audio-Event-Struktur

### 3.1 Benennung

`<kategorie>_<objekt>_<aktion>[_<variante>]`, snake_case, englisch. Kategorien:

| Präfix | Kategorie | Mixer-Gruppe |
|---|---|---|
| `amb_` | Ambient-Betten (Schichten) | `Ambience/Beds` |
| `rt_` | Room Tone | `Ambience/RoomTone` |
| `fs_` | Footsteps | `SFX/Player/Footsteps` |
| `fol_` | Player Foley (Kleidung, Atem, Herz, Hände, Ausrüstung) | `SFX/Player/Foley` |
| `cr_` | Creature (Listener, Watcher, Hunter) | `SFX/Creatures` |
| `env_` | Environmental (Wasser, Salz, Gestein, Wind) | `SFX/Environment` |
| `mech_` | Mechanical (Türen, Lüftung, Lift, Array) | `SFX/Mechanical` |
| `hor_` | Horror Events / Phantome | `SFX/Horror` |
| `mus_` | Musik-Stems und Stingers | `Music/*` |
| `vo_` | Dialog/VO | `Dialogue/*` |
| `ui_` | UI | `UI` |
| `sfx_` | Skript-SFX aus `.hollow` (werden auf obige Kategorien gemappt) | je Mapping |

### 3.2 Event-Definition (`AudioEventDefinition`)

| Feld | Bedeutung |
|---|---|
| `Id` | Eindeutige Event-ID |
| `Category` | Enum, bestimmt Default-Routing und Voice-Limit |
| `Clips` | 1..n Variationen |
| `SelectionMode` | `Random`, `RandomNoRepeat(n)`, `ShuffleBag`, `Sequential` |
| `VolumeDb` + `VolumeRandomDb` | Basispegel und Zufallsbereich (± dB) |
| `Pitch` + `PitchRandomSemitones` | Basis und Zufall (± Halbtöne) |
| `Spatial` | `TwoD`, `ThreeD`, `ThreeDNearField` |
| `Attenuation` | Min/Max-Distanz, Kurventyp (`InverseSquare`, `Linear`, `Logarithmic`, `Custom`) |
| `Occlusion` | an/aus, Stärke |
| `Loop` | bool |
| `Priority` | 0 (höchste) … 255 |
| `Cooldown` | Minimalabstand zwischen Instanzen (s) |
| `MaxInstances` | Pro Event; Verhalten bei Überlauf: `StealOldest`, `StealQuietest`, `Reject` |
| `NoiseLoudness` | Für Gameplay-Hören (0 = unhörbar für KI). Nur Spieler-erzeugte Geräusche! |
| `CaptionKey` | Closed Caption (optional) |

Events werden im `AudioEventLibrary`-ScriptableObject gepflegt. Das CSV-Manifest (`Content/Audio/audio_asset_manifest.csv`) ist die Quelle für Dateien; ein Editor-Import (`AudioManifestImporter`) erzeugt/aktualisiert Definitionen und markiert fehlende Dateien.

### 3.3 Aufruf

```csharp
AudioEvents.Play("mech_door_heavy_open", doorTransform.position);
var handle = AudioEvents.PlayAttached("cr_listener_breath_loop", listenerTransform);
handle.SetParameter("intensity", 0.7f);
handle.Stop(fadeSeconds: 0.5f);
```

Fehlende Event-IDs oder Clips: Warnung im Log (einmal pro ID), **Caption wird trotzdem angezeigt**, Gameplay-Rauschen (`NoiseEvent`) wird trotzdem gesendet. Nichts wird stillschweigend verschluckt.

---

## 4. Räumliches Audio

### 4.1 3D-Grundeinstellungen pro Kategorie

| Kategorie | Min (m) | Max (m) | Kurve | Spread | Doppler | Occlusion |
|---|---|---|---|---|---|---|
| Footsteps (Spieler) | – | – | 2D-Nah (leicht 3D unter Füßen) | – | 0 | nein |
| Creature Vokal | 1 | 35 | InverseSquare (geclamped) | 30° | 0,2 | ja |
| Creature Bewegung | 0,5 | 25 | InverseSquare | 60° | 0 | ja |
| Mechanical groß (Lift, Array) | 4 | 80 | Logarithmic | 120° | 0 | ja |
| Environmental punktuell | 1 | 20 | InverseSquare | 45° | 0 | ja |
| Horror Phantom | 0,3 | 15 | Custom (steil) | 0° | 0 | **nein** (sollen „unmöglich“ klar sein) bzw. ja bei „in der Wand“ |
| VOX-Lautsprecher | 1,5 | 30 | Logarithmic | 60° | 0 | ja |
| Musik, UI, Inner Voice | 2D | | | | | |

Unity verwendet die Kurven über `AudioSource.SetCustomCurve(CustomRolloff)`; die Kurvenwerte berechnet `AttenuationModel` (Core), damit Gameplay-Hören (KI) und Wiedergabe identische Distanzlogik nutzen.

### 4.2 Occlusion und Obstruction

Algorithmus (`OcclusionModel` + `OcclusionProcessor`):

1. Pro Emitter mit Occlusion alle 0,1 s (gestaffelt über Frames; max. 24 Raycasts/Frame Budget) **3 Strahlen**: zentral, ±0,6 m seitlich versetzt Richtung Listener.
2. Jeder Treffer liefert ein `AcousticMaterial` (Tag/Komponente am Collider, von Session 4 gesetzt): `Air, Glass, Wood, Drywall, Metal, Concrete, Salt, Door, ShieldedWall`, mit Transmissionsverlust in dB und Low-Pass-Faktor.
3. Verlust = Summe über Treffer (pro Strahl), Mittelwert der Strahlen → teilweise Verdeckung (Obstruction) entsteht natürlich, wenn nur ein Teil der Strahlen blockiert ist.
4. Ausgabe: Lautstärkeabzug (dB), Low-Pass-Cutoff (Hz, 22 kHz → min. 400 Hz), Reverb-Send-Anhebung (verdeckte Quellen klingen indirekter).
5. Glättung: 8 dB/s bzw. exponentiell (τ = 0,15 s), damit keine hörbaren Sprünge entstehen.
6. **Portale** (`AudioPortal`, Türen/Schächte): Ist eine Quelle verdeckt, aber ein offenes Portal zwischen Quellen- und Listener-Zone vorhanden, wird ein virtueller Emitter am Portal positioniert (Pfadlänge = Quelle→Portal→Listener). So „wandert“ eine Kreatur hörbar durch Türöffnungen, statt durch Wände zu bluten.
7. `ShieldedWall` (Quiet Rooms): Transmission −60 dB. Quiet Rooms sind akustisch nahezu taub nach außen – Story-Regel.

### 4.3 Reverb-Zonen und Raumakustik

- Jede Fläche gehört zu genau einer `AudioZone` (Trigger-Volumen, Session 4). Eine Zone referenziert ein **Reverb-Preset**, ein **Room-Tone-Bett**, optional **Ambience-Schichten** und eine **Occlusion-Gruppe**.
- Übergänge: `ReverbZoneBlender` blendet über `AudioMixer.TransitionToSnapshots(snapshots, weights, t)` zwischen bis zu 3 Reverb-Snapshots anhand der Spielerposition (Distanz zu Zonengrenzen, Blendbreite pro Zone, Default 2 m).
- Emitter erhalten den Reverb ihrer **eigenen** Zone (Send in Zonen-Reverb-Bus): Ein Geräusch aus der Kaverne klingt nach Kaverne, auch wenn der Spieler im Korridor steht. Umsetzung: 4 Reverb-Busse (`Reverb/Small`, `Reverb/Medium`, `Reverb/Large`, `Reverb/Special`), Emitter senden je nach Zone; Snapshot-Parameter der Busse folgen dem aktiven Preset der jeweiligen Zonengruppe.

Reverb-Presets (Werte für Unity `AudioReverbFilter`/SFX-Reverb im Mixer; RT60 als Designziel):

| Preset | Einsatz | RT60 (s) | Pre-Delay (ms) | Diffusion | HF-Dämpfung | Early Reflections | Hinweis |
|---|---|---|---|---|---|---|---|
| `studio_treated` | Adas Studio | 0,25 | 2 | 100 | hoch | leise | Akustikschaum |
| `outdoor_snow` | Fördergerüst | 0,4 | 15 | 30 | sehr hoch | sehr leise | Schnee schluckt |
| `lift_cage` | Förderkorb | 0,6 | 5 | 60 | mittel | laut, metallisch | Flatterecho |
| `shaft_vertical` | Schacht | 3,5 | 40 | 40 | mittel | mittel | Langer Abwärtshall |
| `corridor_concrete` | L1/L2-Gänge | 1,1 | 12 | 70 | mittel | mittel | |
| `office_small` | Quartiere, Büros | 0,45 | 4 | 90 | hoch | mittel | Teppich |
| `canteen_tiled` | Kantine, Küche | 1,4 | 10 | 85 | niedrig | laut | Fliesen, hell |
| `clinical_room` | Probandenzimmer | 0,6 | 5 | 80 | mittel | mittel | |
| `quiet_room_dead` | MEG-Kammern | 0,08 | 0 | 100 | maximal | keine | Nahezu reflexionsfrei |
| `server_hall` | L3 Server | 0,9 | 8 | 60 | mittel | mittel | Lüfter-Bett |
| `lab_hard` | VOX-Lab, Array | 0,8 | 6 | 70 | niedrig | laut | Glas |
| `salt_gallery` | L4-Stollen | 2,4 | 25 | 50 | hoch | unregelmäßig | Salz dämpft Höhen |
| `salt_cavern_huge` | L5 Resonance Chamber | 8,5 | 80 | 30 | mittel | sehr spät | Bewusst „unmöglich“ lang |
| `memory_soft` | Erinnerungsräume | 1,8 | 30 | 100 | hoch | leise | Verwaschen |
| `void_blind` | Teos Kapelle | 2,2 | 20 | 100 | niedrig | klar | Einzige Orientierung ist Hall |

Konkrete Parameter je Preset in `Content/Audio/reverb_presets.json` (vom Editor in Mixer-Snapshots überführt; Validator prüft Vollständigkeit).

### 4.4 Ausbreitung über Stockwerke und unsichtbare Räume

- Geräusche dürfen aus nicht sichtbaren Räumen kommen. Jede Zone kennt Nachbarzonen (Portale) und **vertikale Kopplungen** (Treppenhaus, Schacht, Lüftung).
- Ein Ereignis auf anderem Stockwerk wird als **Strukturschall** wiedergegeben: stark tiefpassgefiltert (≤ 250 Hz), mit Körperschall-Charakter, Position = nächster vertikaler Kopplungspunkt (z. B. Lüftungsgitter in der Decke). Event-Varianten `_distant_floor`.

### 4.5 Distanzabhängige Lautstärke und Luftabsorption

Zusätzlich zur Rolloff-Kurve: Luftabsorption als Low-Pass über Distanz (Cutoff = 22 kHz · e^(−d/60 m), min. 2 kHz). Ergebnis: Ferne Geräusche verlieren Höhen, auch ohne Occlusion.

### 4.6 Nahfeld („direkt am Ohr“)

`Spatial = ThreeDNearField`: Unter 0,6 m Abstand wird (a) Spread auf 0 gesetzt, (b) ein 2D-Anteil mit leichter Lautstärkedifferenz zwischen den Ohren beigemischt (ILD bis 9 dB), (c) Nahbesprechungseffekt (Tiefenanhebung +3 dB < 200 Hz), (d) Reverb-Send −12 dB. Mit Steam Audio wird zusätzlich HRTF-Nahfeld genutzt. Einsatz: Atem neben dem Ohr, Flüstern.

---

## 5. Mixer

Vollständige Konfiguration (Gruppen, Snapshots, exponierte Parameter, Pegel): `MIXER_CONFIGURATION.md`. Kurzfassung:

```
Master
├── Music (Stems A/B/C/D, Stingers)
├── SFX
│   ├── Player (Footsteps, Foley, Breath/Heart)
│   ├── Creatures
│   ├── Environment
│   ├── Mechanical
│   └── Horror
├── Ambience (Beds, RoomTone, Hum)
├── Dialogue (World, Radio, VOX, Inner, Logs)
├── UI
└── Reverb (Small, Medium, Large, Special) – Return-Busse
```

### 5.1 Ducking

Regeln werden im `DuckingModel` (Core) aus Prioritäten berechnet und als exponierte Mixer-Parameter gesetzt (nicht über Unitys Duck-Volume-Effekt, damit Regeln testbar und kombinierbar bleiben):

| Auslöser | Ziel | Abzug | Attack | Release | Bemerkung |
|---|---|---|---|---|---|
| Dialog `world/radio/vox/inner` | Music | −9 dB | 0,15 s | 0,8 s | |
| Dialog | Ambience | −4 dB | 0,2 s | 1,0 s | |
| Dialog | Creatures | **0 dB** | – | – | Überlebenswichtig: Kreaturen werden nie geduckt |
| Dialog-Log (Spieler hört ab) | Ambience | −6 dB | 0,3 s | 1,2 s | |
| Horror-Stinger | Music | −12 dB | 0,02 s | 2,0 s | |
| Creature in Nähe (< 8 m) | Music | −6 dB | 0,5 s | 3,0 s | Bedrohung soll im Vordergrund stehen |
| Quiet Room | Alles außer Player/Foley und Tinnitus | −40 dB | 1,5 s | 2,0 s | Snapshot `QuietRoom` |
| Quiet Cap aufgesetzt | Alles außer Inner Voice und Foley | Low-Pass 1,2 kHz, −8 dB | 0,4 s | 0,4 s | Snapshot `Dampened` |
| Pause-Menü | Alles außer UI | −20 dB + Low-Pass | 0,3 s | 0,3 s | |

Mehrere Regeln auf dasselbe Ziel: **Maximum** des Abzugs (nicht Summe), damit keine Löcher entstehen.

### 5.2 Lautheitsziele

Integriert −18 LUFS (PC, Kopfhörer-orientiert), True Peak −1 dBTP. Dialog-Anker: Dialog `world` bei Referenzdistanz −20 LUFS kurzfristig. Dynamikumfang bewusst groß; Option „Night Mode“ (Kompressor auf Master, −6 dB Dynamik) im Optionsmenü.

---

## 6. Musik

Details: `MUSIC_DESIGN.md`. Zustände: `Silence, Exploration, Unease, Suspense, Investigation, Threat, Chase, Climax, Aftermath`. Umsetzung: `MusicStateMachine` (Core) entscheidet Zustand aus Spannungswert + Gameplay-Signalen mit Mindestdauern, Hysterese, erlaubten Übergängen und **Silence-Budget**; `MusicDirector` (Runtime) spielt Stems über `AudioSource.PlayScheduled` taktgenau, blendet Stem-Lautstärken und setzt Stingers auf Taktgrenzen.

---

## 7. Adaptive Soundscapes

`AdaptiveSoundscapeModel` berechnet pro Frame (gedrosselt auf 10 Hz) Gewichte für Ambience-Schichten aus:

- `Tension` (0–1, `TensionModel`, aus Kreaturnähe, Sichtkontakt, Verfolgung, Skript),
- `Coupling` (0–1, Story/Gameplay: Zeit im Hum ohne Quiet Cap),
- Zonen-Eigenschaften (Basis-Bett, „lebendig“ vs. „tot“),
- `Silence-Request` (Director/Skript).

Schichten pro Zone: `base` (immer), `detail` (zufällige One-Shots aus Pools: Tropfen, Knacken, Lüftung), `tension` (tieffrequente Drones), `hum` (40-Hz-Array; Pegel/Schwebung koppelt an `Coupling`), `choir` (ab Coupling > 0,6: unverständliche Stimmen im Hum).

Zufällige Detail-Geräusche: `DetailScheduler` mit Poisson-Verteilung (mittlerer Abstand pro Zone), Positionen auf zufälligen Punkten im Zonenvolumen außerhalb des Sichtkegels, Variation via `VariationSelector`.

---

## 8. Kreaturen-Audio

Details: `CREATURE_AUDIO.md`. Grundsatz: Jede Kreatur ist **räumlich lokalisierbar** (Occlusion, Portale, Nahfeld), hat ein eindeutiges Spektralprofil (Listener: Atem/Hals mittig 300–2 kHz + Pfeiftöne; Watcher: fast nur Verzerrung der Umwelt; Hunter: tieffrequent, Metall, Schlüssel 2–6 kHz zur präzisen Ortung) und kommuniziert ihren **KI-Zustand akustisch** (Idle/Suspicious/Alert/Hunt/Lost), ohne Musik zu benötigen.

## 9. Psychologisches Sounddesign

Details: `PSYCHOLOGICAL_SOUND_DESIGN.md`. Kern: `HorrorDirector` (Core) verwaltet ein **Vertrauensbudget**: Verhältnis echter zu falscher Hinweise, Cooldowns, Eskalationskurve, Verbote (keine Phantome während Verfolgung, keine Phantome, die eine echte Kreatur maskieren).

## 10. Dialog und Untertitel

- `DialoguePlayer` spielt `.hollow`-Sequenzen über `DialogueRunner` (Core). Zeilen werden über VO-Event `vo_<line_id>` abgespielt; fehlt die Datei, läuft die Zeile mit geschätzter Dauer (`SubtitleFormatter.EstimateDuration`) als Untertitel.
- Prioritäten: `critical` unterbricht alles, `high` unterbricht `low/normal`, gleichrangig → Queue (max. 2, Rest verworfen, außer `critical`).
- Kanalbearbeitung (Radio/Phone/VOX) über Mixer-Untergruppen mit Effekten, siehe `MIXER_CONFIGURATION.md`.
- VOX: Ausgabe immer 3D am nächsten `VoxSpeaker` in Hörweite; existiert keiner, als `inner`-ähnliches, aber links/rechts wanderndes 2D-Signal („in deinem Kopf“) – nur bei Coupling > 0,5.
- Untertitel: `SubtitlePresenter` (Runtime) + `SubtitleFormatter` (Core): Zeilenumbruch (42 Zeichen, max. 2 Zeilen), Aufteilung langer Zeilen in Seiten, Lesegeschwindigkeit, Sprecherfarbe, Closed Captions mit Richtung. Optionen: Größe, Hintergrund-Deckkraft, Sprechernamen, Captions an/aus.

## 11. Performance-Budgets

| Ressource | Budget |
|---|---|
| Gleichzeitige reale Stimmen | 48 (Unity `Real Voices`), virtuelle 256 |
| Voice-Limits je Kategorie | Footsteps 6, Creatures 12, Horror 4, Environment 12, Mechanical 8, Ambience 10, Dialogue 3, Music 8, UI 4 |
| Raycasts für Occlusion | ≤ 24/Frame |
| Audio-Speicher resident | ≤ 180 MB |
| Streaming | Musik-Stems, Ambience-Betten > 10 s, Dialoge |
| Komprimierung | PC: Vorbis Q 0,6 (SFX), Q 0,5 (Ambience), Q 0,7 (Musik/Dialog), PCM für kurze UI-Klicks und Transienten < 0,5 s |

## 12. Debugging und Tests

- `AudioDebugOverlay` (Runtime, Entwicklungsbuild): aktive Stimmen, Occlusion-Werte pro Emitter, aktive Zone/Reverb-Gewichte, Musikzustand, Spannung, Coupling, Director-Budget.
- Gizmos: Zonen, Portale, Emitter-Reichweiten.
- Automatisierte Tests: Core-Logik (NUnit), Content-Validierung (`Tools/validate_narrative.py`, `Tools/validate_audio_manifest.py`) in CI.
- Manuelle Hörtests: Checkliste in `PSYCHOLOGICAL_SOUND_DESIGN.md` Abschnitt 8.
