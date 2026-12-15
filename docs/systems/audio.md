# System: Audio (`story-audio`)

> Owner: `story-audio`. Verbindlich für `HollowBelow.Audio` (Runtime) und `HollowBelow.Audio.Domain`.
> Rahmen: ARCHITECTURE §10.9, PERFORMANCE_REQUIREMENTS §3/§5/§6/§7, GDD §9, Kanon `docs/narrative/STORY_BIBLE.md`.
> Ziel: eine Atmosphäre, in der der Spieler selbst in einem scheinbar leeren Raum Angst bekommt. Klang ist Gameplay (Säule 4).

**Stand der Umsetzung (ehrlich):** Domain-Logik implementiert und im .NET-Harness getestet. Runtime-Schicht (Unity) siehe §13 –
nicht im Unity-Editor kompiliert (keine Unity-CI-Secrets, H-03). **Es existieren noch keine Audiodateien**: Alle 335 Cues im Manifest
haben Status `missing`; Beschaffung über §12 und ein `human-required`-Issue. Ohne Clips spielt das System nichts ab, zeigt aber
Geräusch-Untertitel und sendet Gameplay-Geräusche weiter.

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

**Unity-Audio (eingebaut) + eigene, getestete Logikschicht; optional Steam Audio als HRTF-Spatializer.** Kein FMOD/Wwise in M0–M1.

1. Alle geforderten Funktionen (3D, Distanzkurven, Okklusion, Raumakustik, Ducking, adaptive Musik, Variationen) sind mit
   Unity-Bordmitteln plus `HollowBelow.Audio.Domain` umsetzbar; die Entscheidungslogik ist engine-frei und getestet.
2. Keine Lizenz-, Budget- oder Plattformabhängigkeit; keine neue Paketabhängigkeit (ADR-Pflicht laut ARCHITECTURE §2).
3. Wiedergabe ist in einer Klasse gekapselt (`AudioCueService` → `PooledVoice`); ein Middleware-Backend ersetzt nur diese Schicht,
   Cue-IDs, Manifest, Director und Content bleiben gleich.
4. **Re-Evaluation zum Vertical Slice (M1)**, Wechsel auf FMOD Studio per ADR, wenn (a) Sounddesigner Musikübergänge ohne
   Programmierer iterieren müssen, (b) > 400 Cue-Definitionen gepflegt werden oder (c) Konsolen-Ports beauftragt werden.
   Lizenzlage laut Herstellerseiten (Recherche 12/2026, vor Entscheidung erneut prüfen): FMOD Indie-Tier für Budgets < 600 k USD
   (Freistellung zusätzlich an eine Umsatzgrenze gebunden – EULA prüfen), Wwise Indie-Tier bis 250 k USD, Lizenz je Plattform.
5. **HRTF:** Steam Audio (Valve, Open Source) als optionaler Spatializer für präzise Vorne/Hinten-Ortung – erst nach ADR, da Plugin.
   Ohne Plugin übernimmt das eigene Nahfeld-Modell (§4.6) „Atem direkt am Ohr“. Das Spiel ist vollständig ohne Plugin spielbar.

## 2. Schichten und Klassen

```
Content (Daten)       Audio/Content/audio_cues.tsv (Manifest) · AudioCueLibrary (SO, Clips) · ZoneAmbienceDefinition (SO)
                      ReverbPreset-Tabelle (§4.3) · MusicStateDefinition (SO) · Story/Content (*.hollow → SFX/VO)
Schnittstellen        IAudioCueService (Contract) · NoiseEvent · ThreatLevelChanged · PlayerVitalsChanged · ZoneStateChanged
                      HearingImpairmentRequested · SettingChanged (audio.*, a11y.sound_captions) · öffentliche Komponenten (§11)
Runtime (Unity)       AudioInstaller · AudioCueService (Pool, Voice-Limit, Okklusion, Nahfeld) · AudioBusMixer (Busse, Snapshots,
                      Ducking, Mixer-Asset optional) · ReverbController · AmbienceDirector · MusicDirector · HorrorDirectorService
                      SoundCaptionPublisher · AudioSettingsBinder
Domain (engine-frei)  AudioCueSpec · CueManifest · VariationSelector · AttenuationModel · NearFieldModel · OcclusionModel/
                      OcclusionRayHistory · DuckingModel · MusicStateMachine · TensionModel · AdaptiveSoundscapeModel ·
                      HearingImpairmentModel · HorrorDirector/HorrorCatalog · BreathingPattern · PoissonScheduler · VoiceLimiter ·
                      ReverbPreset/ReverbBlendModel
```

Assemblies: `HollowBelow.Audio.Domain` (`Audio/Domain`, nur `HollowBelow.Core`), `HollowBelow.Audio` (`Audio/Runtime`),
`HollowBelow.Audio.Editor` (`Audio/Editor`), Tests `HollowBelow.Audio.Tests` (`Audio/Tests/Domain`).

## 3. Cues (Audio-Events)

### 3.1 IDs und Gruppen
Stable IDs (ARCHITECTURE §5.4), Kategorien `sfx.`, `vo.`, `amb.`, `mus.`:

| Präfix | Inhalt | Mixer-Gruppe |
|---|---|---|
| `amb.<zone>.bed`, `amb.<zone>.room_tone`, `amb.hum.*`, `amb.tension.*` | Ambient-Betten, Room Tone, Hum | Ambience |
| `sfx.detail.*` | Zufällige Umgebungsdetails | SFX/World |
| `sfx.footstep.<surface>` | Schritte (Surface-IDs ARCHITECTURE §11.3 + `salt`) | SFX/Player |
| `sfx.player.*` | Foley, Atem, Herz, Ausrüstung, Tinnitus | SFX/Player |
| `sfx.enemy.listener|watcher|hunter.*` | Kreaturen (§8) | SFX/Enemies |
| `sfx.env.*` | Türen, Lift, Generator, Archiv, Umwelt | SFX/World |
| `sfx.hor.*` | Psychologische Ereignisse (§9) | SFX/World |
| `mus.<state>.stem_a|b`, `mus.stinger.*`, `mus.ending.*` | Musik (§6) | Music |
| `vo.<line>` | Sprachzeile zu `sub.<line>` (z. B. `vo.ch02_canteen_004`) | Voice |
| `sfx.ui.*` | UI | UI |

### 3.2 Definition
Das **Manifest** `Assets/_Project/Audio/Content/audio_cues.tsv` ist die Quelle aller Cue-IDs (Spalten: `cue_id, group, spatial, loop,
variants, min_m, max_m, volume_db, priority, purpose, source, status`). `AudioCueLibrary` (ScriptableObject, Editor-Import aus dem
Manifest) ordnet Clips zu; Felder entsprechen `AudioCueSpec`: Variationen + Auswahlmodus (`RandomNoRepeat`, `ShuffleBag`, …),
Pegel ± Zufall (dB), Pitch ± Zufall (Halbtöne), 2D/3D/3D-Nahfeld, Kurve und Min/Max-Distanz, Okklusion, Loop, Priorität (0 = höchste),
Cooldown, Max-Instanzen + Steal-Politik. Domain-Tests prüfen: Manifest gültig; jeder Cue aus Horror-Katalog, Musiksystem und jedem
`SFX`-Befehl der Dialogskripte existiert.

### 3.3 Aufruf (alle Sessions)
```csharp
_audio.Play(AudioCueRequest.At("sfx.env.door_metal_open", door.position));
var h = _audio.Play(AudioCueRequest.Attached("sfx.enemy.hunter.radio_static", hunterTransform));
_audio.Stop(h, 0.5f);
```
Unbekannte IDs: eine Warnung pro ID, ungültiges Handle. Gameplay-Hörbarkeit (KI) läuft **nicht** über Audio, sondern über
`NoiseEvent` (Owner des Geräuschs publiziert beides).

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

### 4.2 Okklusion (Budget ARCHITECTURE §10.9: ≤ 1 Raycast je Quelle alle 100 ms)

- Je verdeckbarer Quelle **ein** `Physics.RaycastNonAlloc` alle 100 ms (gestaffelt über Frames), Ziel Hörposition, Layer `WorldStatic`.
- Der Strahl rotiert seitlich (Mitte, −0,6 m, +0,6 m); `OcclusionRayHistory` wertet die **drei letzten** Strahlen gemeinsam aus →
  Teilverdeckung (Kreatur halb hinter Türrahmen) bleibt erkennbar, ohne das Budget zu überschreiten.
- Material je Treffer aus dem Physik-Material (`PM_<Surface>` → Surface-ID → `AcousticMaterialType`, gecacht, kein `GetComponent`):
  Transmissionsverlust (dB) und Low-Pass-Faktor je Schicht (`AcousticMaterials`); Quiet Rooms (`PM_Shielded`, world) −60 dB.
- Ausgabe: Pegelabzug, Low-Pass (22 kHz → min. 400 Hz), Hall-Send +6 dB bei Verdeckung; geglättet (τ = 0,15 s, Cutoff log-interpoliert).

### 4.3 Raumakustik und Reverb-Zonen

- world-environment platziert Akustikzonen und publiziert `AudioZoneChanged("audiozone.*")`. Die Zuordnung ID → Reverb-Preset,
  Bett, Room Tone, Lebendigkeit, Safe Room steht in `Assets/_Project/Audio/Content/audio_zones.tsv` (Domain `AudioZoneTable`, getestet).
- `AmbienceDirector` hält eine globale `AudioReverbZone` am Hörer und blendet beim Zonenwechsel in 1,5 s auf das neue Preset.
  Die Tabelle wird aus `FacilityLayout.json` (ADR-030) abgeleitet: alle 8 Zonen (`zone.*`: Bett-ID von world, Room Tone von
  story-audio) und alle 64 Akustikzonen (Preset nach Raumtyp, Raum-Layer aus world.md §6.4); ein Test gleicht das Layout ab.
  **Doppelhall vermeiden:** Der Blockout-Generator von world setzt zusätzlich eine `AudioReverbZone` je Raum – Issue #116
  (Generator soll das standardmäßig unterlassen; bis dahin klingt der Hall in generierten Szenen zu lang).
  `ReverbBlendModel` (Domain) bleibt für weiche Grenzen vorhanden, sobald world Eindringtiefen liefert.
- Hum-Präsenz und Quiet Rooms kommen aus `IHumField` (world-environment); Kopplung aus `CouplingChanged` (gameplay-ai, ADR-021).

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

Parameter (Unity-Reverb-Einheiten) liegen als `ReverbPreset`-Werte in `ReverbPresetLibrary` (Runtime, Code-Defaults aus
dieser Tabelle; `ReverbPreset.Validate` prüft Bereiche).

### 4.4 Ausbreitung über Stockwerke und unsichtbare Räume

- Geräusche dürfen aus nicht sichtbaren Räumen kommen. Jede Zone kennt Nachbarzonen (Portale) und **vertikale Kopplungen** (Treppenhaus, Schacht, Lüftung).
- Ein Ereignis auf anderem Stockwerk wird als **Strukturschall** wiedergegeben: stark tiefpassgefiltert (≤ 250 Hz), mit Körperschall-Charakter, Position = nächster vertikaler Kopplungspunkt (z. B. Lüftungsgitter in der Decke). Event-Varianten `_distant_floor`.

### 4.5 Distanzabhängige Lautstärke und Luftabsorption

Zusätzlich zur Rolloff-Kurve: Luftabsorption als Low-Pass über Distanz (Cutoff = 22 kHz · e^(−d/60 m), min. 2 kHz). Ergebnis: Ferne Geräusche verlieren Höhen, auch ohne Occlusion.

### 4.6 Nahfeld („direkt am Ohr“)

`Spatial = ThreeDNearField`: Unter 0,6 m Abstand wird (a) Spread auf 0 gesetzt, (b) ein 2D-Anteil mit leichter Lautstärkedifferenz zwischen den Ohren beigemischt (ILD bis 9 dB), (c) Nahbesprechungseffekt (Tiefenanhebung +3 dB < 200 Hz), (d) Reverb-Send −12 dB. Mit Steam Audio wird zusätzlich HRTF-Nahfeld genutzt. Einsatz: Atem neben dem Ohr, Flüstern.

---

## 5. Mixer, Busse, Snapshots, Ducking

### 5.1 Gruppen (ARCHITECTURE §10.9)
```
Master
├── Music
├── SFX
│   ├── Player   (Footsteps, Foley, Atem, Herz, Tinnitus)
│   ├── World    (Umgebung, Mechanik, Details, Horror-Ereignisse)
│   └── Enemies  (Listener, Watcher, Hunter)
├── Voice        (Dialog, Funk, VOX, Logs)
├── Ambience     (Betten, Room Tone, Hum, Choir-Schicht)
└── UI
```
**Zwei Betriebsarten:** (a) *Software-Busse* (Standard, ohne Asset): Pro Stimme Lautstärke = Cue-Pegel × Bus-Gain (Settings × Ducking
× Snapshot × Hörbeeinträchtigung), Low-Pass je Stimme. Damit läuft Audio ohne manuell gebautes Mixer-Asset. (b) *AudioMixer-Asset*
(`AudioMixerProfile`, Editor-Schritt per `human-required`-Issue): Stimmen werden auf Gruppen geroutet, exponierte Parameter
`Vol_Master, Vol_Music, Vol_SFX, Vol_Voice, Vol_Ambience, Vol_UI, Duck_Music, Duck_Ambience, Duck_SFXWorld, Duck_SFXEnemies,
Duck_Voice, LP_World` werden gesetzt. Das Asset kann nicht im Cloud-Container erzeugt werden (Unity-Editor nötig).

### 5.2 Snapshots
| Snapshot | Auslöser | Wirkung |
|---|---|---|
| Normal | Standard | – |
| Hiding | Spieler im Versteck | Welt −4…−6 dB, Low-Pass 3 kHz auf World/Ambience, eigener Atem/Herz +3 dB; **Enemies unverändert** |
| Hunted | `ThreatLevel.Hunting` / Verfolgung | Ambience −6 dB, Enemies +2 dB, Detail-Scheduler aus |
| Muffled | `HearingImpairmentRequested`, Quiet Cap | Low-Pass bis 600 Hz (Intensität), Welt bis −12 dB, Tinnitus-Ton |
| SafeRoom | Quiet Room | Welt −12 dB (Quiet Room: −40 dB), Körpergeräusche vorn |
| Menu | Pause/Menü | alles außer UI −20 dB + Low-Pass |

### 5.3 Ducking-Regeln (`DuckingModel`, Maximum statt Summe)
| Auslöser | Ziel | Abzug | Attack | Release |
|---|---|---|---|---|
| Dialog | Music | −9 dB | 0,15 s | 0,8 s |
| Dialog | Ambience | −4 dB | 0,2 s | 1,0 s |
| Dialog | **Enemies** | **0 dB** – Kreaturen werden nie geduckt | – | – |
| Audio-Log | Music / Ambience | −9 / −6 dB | 0,3 s | 1,2 s |
| Horror-Stinger | Music | −12 dB | 0,02 s | 2,0 s |
| Kreatur nah (< 8 m) | Music | −6 dB | 0,5 s | 3,0 s |
| Safe Room | Music/Ambience/World | −12/−12/−9 dB | 2,0 s | 3,0 s |
| Hiding | Ambience/World/Music | −6/−4/−6 dB | 0,4 s | 0,6 s |
| Pause | alle außer UI | −20 dB | 0,3 s | 0,3 s |

### 5.4 Einstellungen und Lautheit
`audio.master_volume, music_volume, sfx_volume, voice_volume, ambience_volume` (linear 0–1 → dB), `audio.dynamic_range`
(0 = voll/Kopfhörer, 1 = reduziert: Ambience/Details +4 dB, Stinger −4 dB, Master-Kompression), `audio.mono` (Mono-Downmix,
Barrierefreiheit). Lautheitsziel −18 LUFS integriert, True Peak −1 dBTP; Dialog-Anker −20 LUFS kurzzeitig.

## 6. Musik

Musik ist **die Ausnahme**: Stille ist Standard (GDD §2.3). `MusicStateMachine` (Domain, getestet) entscheidet, `MusicDirector`
spielt zwei Stems je Zustand (A = Basis, B = Intensität) taktgenau über `AudioSource.PlayScheduled`, Stinger auf Schlag/Takt.

| Zustand | Auslöser | Charakter | Material |
|---|---|---|---|
| Silence | Standard; erzwungen ≥ 45 s nach jeder Bedrohung; Safe Room | – | – |
| Exploration | ruhige Erkundung, max. 90 s am Stück, danach ≥ 120 s Pause | kaum hörbar, Klavierflageolett, Bandrauschen | `mus.exploration.*` |
| Unease | Spannung ≥ 0,30 (Austritt 0,22) | tiefe Cluster, Hum-Schwebung | `mus.unease.*` |
| Suspense | ≥ 0,55 (0,45) | Pulsieren unter 40 Hz, Bogen-Geräusche | `mus.suspense.*` |
| Investigation | Dokumente/Terminals/Rätsel | Quiz-Motiv verlangsamt, verstimmt | `mus.investigation.*` |
| Threat | Gegner aufmerksam / ≥ 0,80 (0,65) | Metall, Atem-Samples | `mus.threat.*` + `mus.stinger.threat` |
| Chase | Verfolgung (4 s Nachlauf) | treibend, Schläge, Hunter-Funk als Rhythmus | `mus.chase.*` + `mus.stinger.chase_start` |
| Climax | Finale CH07 | Chor aus dem Hum, Motiv als Choral | `mus.climax.*` |
| Aftermath | nach Threat/Chase, 12–25 s | Ausatmen, Auflösung | `mus.aftermath.*` |

Regeln: Eskalation sofort, Deeskalation erst nach Mindestdauer; Hysterese gegen Flattern; Skripte setzen `MUSIC <state>` und geben mit
`MUSIC release` frei. **Leitmotiv:** die vier Töne des Quizshow-Jingles *Doors of Fortune* (diegetisch in CH05), im Spiel
verlangsamt/verstimmt; im Ende ROOM TONE erstmals unverstimmt – und danach nur Room Tone.
Eingänge: `TensionPhaseChanged` (einziger Taktgeber, gameplay-ai, ADR-029 – `PacingTension` bildet Phase + Intensität + Bedrohung
nur ab und glättet), `ThreatLevelChanged` (Searching/Hunting), `NearestEnemyChanged` (Ducking < 8 m), Skript (`MusicStateRequested`);
Verfolgung = `Hunting`.

### 6.1 Leitmotive (Kompositions-Briefing)

| Motiv | Material | Einsatz | Varianten |
|---|---|---|---|
| **Doors of Fortune** (Quizshow-Jingle) | Vier Töne C5 – E5 – G5 – A5, der letzte gehalten. Fröhlich, Dur, Glockenspiel und Bläser, 1990er-TV-Mix (`mus.diegetic.doors_of_fortune_jingle`). | Ursprung der falschen Erinnerung (CH05, Brandwohnung). | **Verzerrt** (`mus.stinger.motif_doors`, `mus.motif.doors_jingle_slowed`): halbes Tempo, eine Oktave tiefer, letzter Ton einen Viertelton zu tief und nie aufgelöst; in Unease/Investigation als einzelne Klaviertöne versteckt. **Aufgelöst** nur im Ende ROOM TONE: einmal unverstimmt, danach nur Room Tone. |
| **40-Hz-Hum** | Sinus 40 Hz + Obertöne 80/120 Hz, langsame Schwebung (0,2–1,5 Hz). Tonhöhe folgt `HumVoicing` (Array-Intensität, Kopplung). | Der Choir; liegt unter allen Musikzuständen als Grundton (Musik ist um 40 Hz herum gestimmt, E♭-Moll-Färbung vermeiden). | Ende CHOIR: Hum wird ein Akkord (`mus.ending.choir`). Ende SILENCE: kollabiert in Stille. |
| **Quinten** (Teo) | Reine Quinten, leicht verstimmt (Schwebung 1–3 Hz), Klavier, gesummt, Stimmgabel 442 Hz. | Teo/Listener, Kapellen-Erinnerung (CH05), `seq.ch05_chapel_teo`. | Schwebung wird langsamer, je näher Teo der Wahrheit kommt; im Ende ROOM TONE schwebungsfrei. |
| **Room Tone** | Kein Motiv, sondern Abwesenheit: Raumrauschen ohne Hum. | Ende ROOM TONE, Quiet Rooms. | – |

Stems je Zustand (A = Basis, B = Intensität, `mus.<state>.stem_a|b`, 60–90 BPM, 4/4, Länge ein Vielfaches von 8 Takten, Loop-Punkte auf Taktgrenzen):

| Zustand | Stem A | Stem B (folgt Spannung) |
|---|---|---|
| Exploration | Klavier-Flageoletts, Bandrauschen, sehr leise | gestrichene Becken |
| Unease | Tiefe Streicher-Cluster um den Hum | verstimmte Quinten (Klavier) |
| Suspense | Pulsierender Sub unter 40 Hz, gedämpfte Pauke | Bogen-Geräusche, Atem-Samples |
| Investigation | Verzerrtes Doors-Motiv, einzelne Töne | Tonband-Artefakte |
| Threat | Metall-Perkussion, gestopfte Blechbläser | Hunter-Funk-Rhythmus (bei Hunter) |
| Chase | Treibende Taiko/Industrial-Loops | Schreiende Streicher |
| Climax | Chor (11 Stimmen) aus dem Hum gewachsen | Doors-Motiv als Choral |
| Aftermath | Ausatmen: tiefe Streicher, Klavier-Nachhall | – |

## 7. Adaptive Soundscapes

`AmbienceDirector` lädt bei `ZoneStateChanged(Active)` die `ZoneAmbienceDefinition` der Zone (Bett, Room Tone, Hum-Präsenz,
Lebendigkeit, Detail-Pool, Reverb-Preset) und mischt Schichten nach `AdaptiveSoundscapeModel` (10 Hz): **Base** (immer), **Detail**
(Poisson-verteilte Einzelgeräusche an zufälligen Punkten 4–15 m um den Hörer, außerhalb des Blickfelds; unter Spannung seltener –
„die Anlage hält den Atem an“), **Tension** (Drone ab Spannung 0,2), **Hum** (40 Hz, Präsenz × Kopplung; Quiet Cap −75 %),
**Choir** (ab Kopplung 0,6), **Body** (Atem, Herz – in Stille und im Versteck vorn). Drop-outs fallen in ~0,1 s, Rückkehr in ~4 s.
Unterräume: `AudioZoneChanged` + `audio_zones.tsv` (siehe §4.3); Zonen-Betten nach Konvention `amb.<zone>.bed` aus `ZoneIds`
(z. B. `zone.z2_level1` → `amb.z2_level1.bed`).

## 8. Kreaturen-Audio

Gemeinsame Regeln: Jede Kreatur ist **räumlich ortbar** (3D, Okklusion, Portale, Nahfeld), hat ein **eigenes Spektralprofil** und
erzählt ihren **KI-Zustand akustisch** (Idle → Suspicious → Alert → Hunt → Lost), ohne dass Musik nötig ist. Echte Kreatur-Cues
melden sich beim Horror-Director (`RegisterRealCue`), damit Phantome nie die Mehrheit stellen.

| | THE LISTENER (Teo Brask) | THE WATCHER (Ines Wahl) | THE HUNTER (Rasmus Tell) |
|---|---|---|---|
| Spektrum | Atem/Hals 300 Hz–2 kHz, Pfeiftöne, Klicks 3–5 kHz | Fast nichts Eigenes – sie verändert die Umgebung | Tief (Stiefel, Schlagstock) + Schlüssel 2–6 kHz (präzise Ortung) |
| Idle | Unregelmäßiger Atem (`BreathingPattern`, Irregularity 0,7), summt Quinten, klopft Rohre an | Flüstert Kameranummern, nackte Füße schleifen | Schwerer Atem, Schlüsselbund, Funk knistert (Kanal 2 – Adas Funkgerät empfängt ihn) |
| Suspicious | **Atem stoppt** (Hold) – Stille als Warnung; Kopf-Ticks in Mikroschritten | Auslöser-Klick mit der Zunge; Umgebung beginnt zu verzerren | „Not this one.“ beim Prüfen von Türen, Schlüssel verstummen |
| Alert | Zungenklicks (Abtasten), Freisetzen des Atems scharf (`hold_release`) | Room Tone sinkt um 1–2 Halbtöne, Hallfahnen rückwärts, Umgebung 80 ms verzögert | Funkcodes, Schlagstock an Wänden |
| Hunt | Schnelle nackte Schritte, Greifen | Verzerrung maximal, dann Stille: sie ist dort, wo man nicht hinsieht | Laufschritte, Türschläge, Kratzen, angestrengtes Knurren |
| Lost | Leises Summen, Atem kehrt zurück | Flüstern entfernt sich | Funk: „Lost visual. Tell out.“, Atem beruhigt sich |
| Barks | `seq.bark_listener_vox_*` (VOX über Lautsprecher, Adas Stimme) | `seq.bark_watcher_*` | `seq.bark_hunter_<state>_*` |

Watcher-Verzerrung: `sfx.enemy.watcher.distortion_field` + Bus-Effekte (Pitch-Down auf Ambience, Delay-Send) skaliert mit Nähe.
Anbindung (Contracts 0.4.0, ADR-029): `CreatureAudioDirector` treibt aus `EnemyStateChanged` Atem (`BreathingPattern`), Zustands-Loops,
Eintritts-Cues und Barks (`CreatureBarkRequested` → Story spielt `@pool`-Sequenz mit Untertitel); Regeln in `CreatureVoiceRules` (getestet).
Fortbewegung (Schritte, Schlüssel, Schlagstock) spielt gameplay-ai über `IAudioCueService` (`sfx.enemy.<archetyp>.*`).
`NearestEnemyChanged` steuert Musik-Ducking und die Hunter-Funkstörung auf Adas Funkgerät (S-10).

## 9. Psychologisches Sounddesign

Grundsatz: **Der Spieler soll Geräuschen nicht immer trauen können – aber das Spiel bleibt fair.** Diegetische Begründung: Kopplung
an den Choir (STORY_BIBLE §3.4); Wert aus `CouplingChanged`, Schwellen `CouplingThresholds`. Umsetzung `HorrorDirector` (Domain, getestet) + `HorrorDirectorService` (Platzierung):

| Regel | Umsetzung |
|---|---|
| Vertrauensbudget | Max. 60 % Phantome unter den letzten 10 Hinweisen (echte Kreatur-Cues zählen mit); darüber nur „ambige“ Ereignisse mit realer Quelle (Rohr, Salz, Pumpe) |
| Nie maskieren | Ist eine echte Kreatur hörbar, nur Drop-outs (die entlarven, statt zu verdecken) |
| Keine Phantome | ab `ThreatLevel.Searching` (ADR-025), während Verfolgung, kritischer Dialoge, im Safe Room, in gescripteten Sequenzen, bei Spannung > 0,7; Phantome publizieren nie `NoiseEvent` |
| Dosierung | Phasenbudget aus `TensionPhaseChanged` (Calm: nur Stufe 1, selten; BuildUp: Phantomfenster, Stufe 3 erst ab Intensität 0,6; Peak/Relief: keine), Mindestabstand 25 s, Budget-Punkte nach Eskalationsstufe, 90 s Pause nach Schockmoment (Stufe 3), Cooldown je Ereignis, keine Wiederholung der letzten 3 |
| Freischaltung | Kreatur-Imitationen erst nach der echten Begegnung (`flag.met_listener|watcher|hunter`) |
| Captions | Phantome erzeugen Untertitel mit Fragezeichen („[Schritte?]“) – sie lügen nie, wissen aber nicht mehr als Ada |

Platzierungen: hinter dem Spieler (1,5–4 m, außerhalb Sichtkegel), direkt am Ohr (Nahfeld 0,2–0,4 m), in der Wand (nächste Wand
per Raycast, dort verdeckt), anderes Stockwerk (Strukturschall ≤ 250 Hz am vertikalen Kopplungspunkt), Nebenraum (über Portal),
stromloser Lautsprecher (`PaSpeakerMarker`), fern, Ambient-Drop-out, Echo der eigenen Schritte (stoppen einen halben Schritt zu spät).
Katalog: `HorrorCatalog` (Domain) – u. a. Schritte hinter dem Spieler, Atem am Ohr, metallisches Geräusch in der Ferne, Kratzen in der
Wand, Schlag im anderen Stockwerk, kaum hörbares Flüstern, Adas Stimme aus einem ausgeschalteten Lautsprecher, plötzlich verstummende
Umgebung, Funkrauschen, das „Ada“ formt, Studiolachen aus dem Nebenraum, „Not this one.“ am Ohr (Schock).

**Lesbare Tells (Fairness, in Dokumenten angekündigt):**
| Tell | Umsetzung | Owner |
|---|---|---|
| Phantom-Schritte ändern ihren Klang nicht, wenn der Untergrund wechselt | `sfx.hor.steps_echo_behind` hat feste Oberfläche (Beton), echte Schritte nutzen `sfx.footstep.<surface>` | story-audio |
| Der Feldrekorder nimmt Phantome nicht auf | Rekorder (S-10, ADR-024) zeichnet nur reale Cues auf (Phantome tragen Kategorie HorrorEvent/Kind Phantom) | story-audio |
| Klavier-E (Kantine) schwebt gegen den 40-Hz-Hum; schnellere Schwebung = Hum verändert | `sfx.env.piano_detuned_note` + Hum-Tonhöhe folgt `HumIntensityChanged` | story-audio / world (Prop) |
| Hunter-Runden zur vollen und halben Stunde, Schlüssel hörbar | Patrouillenplan der KI | gameplay-ai |
| Listener hält beim Lauschen den Atem an, Ausatmen = aufgegeben | `CreatureAudioDirector` (`EnemyBehaviourState.Listen`) | story-audio |
| Room Tone sinkt, wenn der Watcher nah ist | `sfx.enemy.watcher.distortion_field` in Stalk/Search | story-audio |
| Klopfcodes in Rohren | `sfx.hor.pipe_knock_inside_wall` (ambig, reale Quelle) + Story-Events | story-audio |

**Ada als unzuverlässige Erzählerin:** Ihre geflüsterten Geräusch-Protokolle (`seq.ada_label_correct_*`) sind in Akt 1 korrekt und
helfen beim Orten; ab CH05 mischt der Director bei hoher Kopplung `seq.ada_label_unsure_*` ein (Spieler und Ada lernen gleichzeitig,
sich nicht zu trauen).

## 10. Dialog, VO und Untertitel (Schnittstelle zu Story)
- Story-Sequenzen spielen VO über `IAudioCueService` (`vo.<zeile>`, Gruppe Voice, Ducking „Dialog“); fehlende Aufnahme → geschätzte
  Dauer + Untertitel (`docs/systems/story.md`).
- Kanalbearbeitung (VOICE_AND_DIALOGUE_GUIDE §3): `radio` Bandpass 300–3400 Hz + Squelch; `pa` (VOX) Bandbegrenzung 200–6000 Hz,
  Lautsprecher-Charakter, 3D am `PaSpeakerMarker`; `log` Rekorder-Charakter; `echo` breitbandig, 40-Hz-Modulation. Umsetzung über
  Cue-Varianten der VO-Aufnahmen (Pre-Processing in der Produktion, §12.3) – keine Laufzeit-DSP-Kette nötig.
- Geräusch-Untertitel: `SoundCaptionRaised` (Audio → Story-UI) mit Caption-Key, Richtung relativ zum Hörer (vorn/hinten/links/rechts/
  oben/unten) und Unsicherheits-Flag; nur bei `a11y.sound_captions` und nur für Cues mit Caption-Key.

### 10.1 Geräte: Feldrekorder, Funkgerät, Tonbandanalyse (ADR-023/024)

| Gerät | Eingang | Verhalten |
|---|---|---|
| Feldrekorder (`FieldRecorderController`) | `EquipmentUsed("item.field_recorder")`: Primary = Aufnahme Start/Stopp, Secondary = Wiedergabe, Toggle = Wellenform | Mikrofon hört jeden **realen** räumlichen Cue im Umkreis von 15 m (`IAudioTap` von `AudioCueService`), Phantome nie (Fairness, §9). Ringpuffer `RecorderBuffer` (Domain, max. 20 s). Wiedergabe ist ein echtes Geräusch am Gerät und publiziert `NoiseEvent(Distraction)` – eine Aufnahme kann eine Kreatur weglocken. UI: `RecorderStateChanged` → `EquipmentView`. |
| Funkgerät (`RadioController`) | `EquipmentUsed("item.radio")`: Toggle = an/aus, Secondary = Kanal 1/2, Primary = Sprechtaste-Klick | Schaltet sich mit `flag.has_radio` ein. Story-Funkgespräche (`@channel radio`) laufen unabhängig vom Schalter (Story nie verpassen). Hunter in Reichweite (`NearestEnemyChanged`): Kanal 1 Störungs-Bursts, Kanal 2 seine Durchsagen (Bark-Pool `hunter_search`) – ein ehrlicher Positionshinweis. Modell `RadioModel` (Domain). UI: `RadioStateChanged`. |
| Tonbandanalyse (`AudioAnalysisPresenter`) | `AudioAnalysisChanged` (gameplay-ai, Rätsellogik ADR-023) | Versteckte Aufnahme, Bandrauschen und Netzbrummen laufen gemeinsam und folgen Klarheit, Filterband, Geschwindigkeit, Richtung (`TapeAnalysisMix`, Domain, getestet). Stopp bei `PuzzleSolved` oder nach einigen Sekunden ohne Änderung. Sichtbar über `AudioAnalysisView` (Parameter, Klarheitsbalken, Transkript ab Schwelle). |

### 10.2 Adas Geräusch-Etiketten (`SoundLabelPolicy`)

Ada flüstert Etiketten („Metall. Links. Drei Meter. Kein Schritt.“) als Bark-Pools. Reale Geräusche bekommen korrekte
Etiketten, bis die Kopplung Zweifel erzeugt (ab 0,5 zu 50 % unsicher, ab 0,75 zu 80 %); Phantome werden **nur** mit Zweifel
kommentiert; unter realer Bedrohung schweigt sie (Hören der Kreatur geht vor). Kommentarwahrscheinlichkeit 35 %, Cooldown.

### 10.3 PA-Durchsagen

`@channel pa`-Zeilen spielen am nächsten eingeschalteten `PaSpeakerMarker` (≤ 40 m) über den Story-Port `IPaAnchorProvider`
(Implementierung `PaAnchorProvider` in Audio); ohne Lautsprecher in Reichweite 2D. Stromlose Lautsprecher bleiben Quellen für
Phantome/VOX (`HorrorDirectorService`).

## 11. Öffentliche Komponenten und Assets (für world-environment / gameplay-ai)
| Komponente | Zweck | Wer platziert |
|---|---|---|
| `AudioZoneChanged` (Contract, world publiziert) | Akustikzone betreten; IDs `audiozone.*` müssen in `audio_zones.tsv` stehen (Tabelle hier pflegen story-audio) | world |
| `PaSpeakerMarker` | Wandlautsprecher als Quelle für VOX/Durchsagen/Phantome | world |
| `AudioLoopEmitter` | Statische Loop-Quelle (Trafo, Generator, Lüfter) per Cue-ID | world |
| `IAudioCueService` | alle Gameplay-Sounds (Schritte `sfx.footstep.<surface>`, Türen, Gegner) | alle |

## 12. Asset-Pipeline und Beschaffung (S-08)

### 12.1 Asset-Liste
Vollständig und maschinenlesbar im Manifest `Assets/_Project/Audio/Content/audio_cues.tsv` (335 Cues; zusätzlich je Dialogzeile ein
`vo.*`-Cue, generiert aus den Skripten). Übersicht:

| Cue-Gruppe | Cues | Dateien (Varianten) | Status |
|---|---|---|---|
| `amb.ch00_studio.*` | 2 | 2 | missing |
| `amb.ch01_forest.*` | 2 | 2 | missing |
| `amb.ch01_shaft.*` | 2 | 2 | missing |
| `amb.l1_staff.*` | 2 | 2 | missing |
| `amb.l2_clinic.*` | 2 | 2 | missing |
| `amb.l3_signal.*` | 2 | 2 | missing |
| `amb.l3_archive.*` | 2 | 2 | missing |
| `amb.l4_maintenance.*` | 2 | 2 | missing |
| `amb.l4_galleries.*` | 2 | 2 | missing |
| `amb.l5_choir.*` | 2 | 2 | missing |
| `amb.mem_k7.*` | 2 | 2 | missing |
| `amb.mem_chapel.*` | 2 | 2 | missing |
| `amb.hum.*` | 2 | 2 | missing |
| `amb.quiet_room.*` | 1 | 1 | missing |
| `amb.tension.*` | 1 | 1 | missing |
| `sfx.detail.*` | 8 | 48 | missing |
| `sfx.footstep.*` | 12 | 120 | missing |
| `sfx.player.*` | 22 | 76 | missing |
| `sfx.enemy.listener.*` | 12 | 70 | missing |
| `sfx.enemy.watcher.*` | 6 | 28 | missing |
| `sfx.enemy.hunter.*` | 12 | 83 | missing |
| `sfx.env.*` | 25 | 77 | missing |
| `sfx.hor.*` | 22 | 88 | missing |
| `mus.exploration.*` | 2 | 2 | missing |
| `mus.unease.*` | 2 | 2 | missing |
| `mus.suspense.*` | 2 | 2 | missing |
| `mus.investigation.*` | 2 | 2 | missing |
| `mus.threat.*` | 2 | 2 | missing |
| `mus.chase.*` | 2 | 2 | missing |
| `mus.climax.*` | 2 | 2 | missing |
| `mus.aftermath.*` | 2 | 2 | missing |
| `mus.stinger.*` | 5 | 10 | missing |
| `mus.ending.*` | 4 | 4 | missing |
| `mus.diegetic.*` | 1 | 1 | missing |
| `sfx.ui.*` | 8 | 16 | missing |
| **Summe** | **181** | **665** | |

Jeder Eintrag hat: Dateiname (`A_<Kategorie>_<Name>_<nn>.wav`, ASSET_PIPELINE §3), Kategorie/Gruppe, Verwendungszweck, Pegel
(`volume_db` Wiedergabe; Quellpegel Peak −1 dBFS), Loop, Format (Quelle WAV 48 kHz/24 bit; Import nach ASSET_PIPELINE §6:
SFX < 2 s Decompress On Load Vorbis 70 % Mono, längere SFX/Dialog Compressed In Memory, Musik/Ambience Streaming Stereo),
Sample Rate 48 kHz, Quelle/Lizenz und Status. **Status aller Einträge: `missing`.** Nichts davon ist als fertiger Audioinhalt zu werten.

### 12.2 Quellen und Lizenz
| Kategorie | Empfohlene Quelle | Lizenz | Hinweis |
|---|---|---|---|
| Room Tones, Betten, Wald, Schacht, Salz | Eigene Feldaufnahmen (Salzbergwerk-Besucherstollen, Wald, Tiefgaragen) | Projekteigentum | Bester Realismus |
| Foley, Schritte, Türen, Mechanik | Eigene Aufnahmen; ergänzend Freesound | eigene / CC0, CC-BY (Namensnennung) | keine NC-Lizenzen |
| Kreaturen | Sprecher-/Performer-Aufnahmen + Sounddesign | Projekteigentum | Teos Summen braucht absolutes Gehör |
| Hum, Drones, Synth | Eigene Synthese | Projekteigentum | |
| Musik | Komponist*in (Auftrag) oder KI-Prototyp | Vertrag / Anbieterbedingungen | KI nur mit kommerzieller Lizenz, Register „KI-generiert“ |
| VO | Sprecher*innen (OPEN-02) oder KI-Prototyp-VO | Vertrag / kommerzielle KI-Lizenz | VOX_TEO von Adas Sprecherin + VOX-Bearbeitung |

### 12.3 Pipeline für externe Generatoren (Musik/Sprache)
1. Prompt/Briefing je Cue aus Manifest (`purpose`) und VOICE_AND_DIALOGUE_GUIDE (Stimme, Regie, Kanal).
2. Generierung außerhalb des Repos; Rohdateien mit Anbieter, Datum, Modell, Lizenzstufe dokumentieren.
3. Nachbearbeitung: Schnitt, Loop-Punkte, Normalisierung (Peak −1 dBFS), Kanalbearbeitung (radio/pa/log/echo) als Offline-Effekt.
4. Benennung `A_…_<nn>.wav`, 48 kHz/24 bit; Status `placeholder` (KI/Prototyp) bzw. `final`.
5. Eintrag ins Lizenzregister (ASSET_PIPELINE §9) mit Kennzeichnung „KI-generiert“; Import durch den Menschen (`human-required`).
Fehlende Dateien bleiben `missing` – keine Platzhalter-Clips ohne `GB_`-/`placeholder`-Kennzeichnung.

## 13. Performance, Budgets, Tests
| Ressource | Budget | Umsetzung |
|---|---|---|
| Main Thread Audio | ≤ 0,5 ms | ein Tickable (LateUpdate), Okklusion gestaffelt, Ambience/Director 10 Hz |
| Stimmen | 32 real / 64 virtuell | Pool 40 Quellen, `VoiceLimiter` je Kategorie + Priorität, `AudioManager.asset` |
| Speicher | ≤ 150 MB | Streaming für Musik/Betten, Vorbis, Kurz-SFX dekomprimiert |
| GC | 0 B pro Frame / beim Abspielen | vorallokierte Listen/Arrays, keine LINQ/Lambdas/String-Verkettung im Tick |

Tests: Domain-Tests (`Audio/Tests/Domain`, .NET-Harness + Unity EditMode) für alle Modelle und Content-Querprüfungen.
**Nicht verifiziert:** Unity-Kompilierung der Runtime, Klangergebnis, Budgets auf dem MacBook Neo (H-01, H-03, H-05).
