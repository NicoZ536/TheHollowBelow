# THE HOLLOW BELOW – Game Design Document

> Owner: `lead-architecture` (Rahmen), Story-Kanon: `story-audio` (`docs/narrative/STORY_BIBLE.md`, ADR-020),
> Mechanik-Details: Owner-Sessions in `docs/systems/`. Version 1.1 (2026-12-15, Koordinationszyklus 2).
> Änderungen am Rahmen (Story-Struktur, Mechaniken, Enden, Gegnertypen) nur per Issue an den Lead.

## 1. Überblick

| Punkt | Inhalt |
|-------|--------|
| Genre | Psychologischer First-Person-Survival-Horror |
| Plattform | macOS (Apple Silicon), Referenz MacBook Neo |
| Zielgruppe | Erwachsene Spieler (Ziel USK 16), Fans narrativer Horrorspiele |
| Spieldauer | 6–8 Stunden, 4 Enden |
| Kernversprechen | „Du kannst weder dem, was du hörst, noch dem, woran du dich erinnerst, trauen.“ |
| Alleinstellung | Klang als Spielmechanik und Erzählung (Feldrekorder, Kopplung, Phantomgeräusche, eine Stimme, die die eigene ist), Gegner, die je einen Sinn verkörpern (Hören, Sehen, Gewissheit) |

## 2. Spielerfahrung

### 2.1 Core Loop
**Erkunden** (Räume durchsuchen, Dokumente lesen, Ressourcen finden) → **Hindernis** (verschlossene Tür, kein Strom,
Wahrnehmungsrätsel) → **Bedrohung** (Gegner hört/sieht dich – verstecken, ablenken, fliehen) → **Fortschritt**
(Schlüssel, Strom, Story-Enthüllung) → **Atempause** (sicherer Raum, Speichern) → nächster Abschnitt.

### 2.2 Spannungskurve je Zone
1. Ankommen & Orientieren (ruhig, Umgebungserzählung)
2. Unbehagen (Geräusche, Wahrnehmungsstörungen, Spuren)
3. Bedrohung (Gegnerkontakt, Ressourcendruck)
4. Höhepunkt (Story-Enthüllung oder Verfolgung)
5. Erleichterung (Quiet Room: absolute Stille, Speicherterminal)

### 2.3 Horror-Regeln
- Maximal ein großer, gescripteter Schockmoment pro ~10 Minuten; nie zweimal derselbe Trick.
- Jeder Schreck trägt Bedeutung (Story, Mechanik oder Figur) – kein Jumpscare als Füllmaterial.
- Falscher Alarm ist meist Audio; echte Gefahr kündigt sich fair an (Geräusch, Licht, Spur).
- Die Kamera wird dem Spieler nie für Schocks entrissen; Kontrollverlust nur in kurzen, angekündigten Sequenzen.
- Tod ist Strafe, aber nie Frust: Checkpoint vor jeder Verfolgung, kurze Wege zurück.

## 3. Story

> **Kanon (ADR-020):** Die Story-Bibel von story-audio – `docs/narrative/STORY_BIBLE.md` (bis zur Überführung durch
> Issue #55: Branch `claude/dreamy-hawking-8qq94b`, `Docs/Narrative/STORY_BIBLE.md`). Bei Widerspruch gilt die Bibel.
> Dieser Abschnitt fasst sie für alle Sessions zusammen. Der frühere Rahmen (Adrian/Miriam/Lena, Tuner) ist verworfen.

### 3.1 Prämisse
November 2026. **Ada Kessler**, 41, ehemals Forensik-Audioanalystin beim Landeskriminalamt, digitalisiert heute Archivbänder.
Um 23:52 Uhr nimmt ihr Anrufbeantworter einen Notruf auf – gesprochen mit **ihrer eigenen Stimme**. Er kennt Details, die
nur sie kennt, nennt den Code 4107 für den Förderkorb der **Grube Kaltbrunn** und verspricht: *„Come down, and I'll play
you what you heard.“* Die stillgelegte Salzgrube liegt in einer abgelegenen bewaldeten Region. In 540 bis 620 m Tiefe
betrieb das **Aldane Institute for Memory Research** ein Labor. Personal und Probanden nannten den Ort „the Hollow“.

### 3.2 Kern
Das Programm TESTAMENT sollte Zeugenerinnerungen unverfälscht auslesen. Es scheiterte, denn jedes Auslesen ist eine
Rekonstruktion. Der staatliche Auftraggeber ARBITER machte daraus INSCRIPTION: Erinnerungen **einschreiben** und Zeugen
herstellen. Als Teststimulus diente **Engram K-7**, Adas Erinnerung an den Fall Orlik. Damals identifizierte sie im
Hintergrund eines Notrufs eine Stimme, die in Wahrheit aus einem Fernseher kam. Ein Unschuldiger starb in Haft. In Phase
CHOIR wurden elf Probanden dauerhaft über das 40-Hz-„Hum“-Array gekoppelt. Beim „Long Tone“ (09.09.2026) verschmolz der
Choir, das Personal wurde mitgekoppelt, die Anlage versiegelt.

### 3.3 Figuren (Auszug)
| Figur | Rolle |
|-------|-------|
| **Ada Kessler** | Spielfigur. Protokolliert Geräusche halblaut („Metal. Left. Two metres.“). Tinnitus links. |
| **Teo Brask** | THE LISTENER. Blind, lebt nur im Klang; ist der Anrufer (VOX gibt seine innere Stimme mit Adas Stimme aus). |
| **Ines Wahl** | THE WATCHER. Nimmt durch die Augen aller Gekoppelten wahr. |
| **Rasmus Tell** | THE HUNTER. Sicherheitschef, jagt den „Mann im Feuer“: „Not this one.“ |
| **Dr. Henrike Saal** | Leiterin, im Zentrum des Choir verkabelt, Gesprächspartnerin im Finale. |
| **Lotte Brenner** | Überlebende Pflegekraft, Funkkontakt ab CH03, wird in CH06 vom Choir aufgenommen. |
| **Dr. Malik Osei** | Toter Ingenieur; seine versteckten Beweise gegen ARBITER sind Sammelobjekte. |
| **Edgar Dorn** | ARBITER-Verbindungsperson, nur über Dokumente. |

### 3.4 Kapitel und Wendungen
| Kapitel-ID | Titel | Zone | Kern |
|------------|-------|------|------|
| `chapter.ch00_playback` | Playback | `zone.z0_studio` | Analyse des Anrufs im Studio (Feldrekorder-/Spektrogramm-Tutorial) |
| `chapter.ch01_descent` | Descent | `zone.z1_headframe` | Wald, Fördergerüst, 600-m-Abstieg im Förderkorb |
| `chapter.ch02_room_tone` | Room Tone | `zone.z2_level1` | Empfang, Quartiere, Kantine; **Listener**; Wendung 1: Überlebende Lotte |
| `chapter.ch03_quiet_rooms` | Quiet Rooms | `zone.z3_clinical` | Klinischer Flügel, Quiet Rooms; **Watcher**; Wendung 2: Probanden tragen Adas Erinnerung |
| `chapter.ch04_corpus` | Corpus | `zone.z4_signal_lab` | Signal Lab, VOX-Korpus, Forschungsarchiv; Wendung 3: Teo ist der Anrufer |
| `chapter.ch05_engram_k7` | Engram K-7 | `zone.z5_memory` | Spielbare Erinnerungen (Brandwohnung 2017, Labor 2020, Teos Kapelle); Wendung 4 |
| `chapter.ch06_galleries` | The Galleries | `zone.z6_galleries` | Wartungstunnel, Stromversorgung, Salzstollen; **Hunter**; Lottes Verlust; Wendung 5 |
| `chapter.ch07_choir` | The Choir | `zone.z7_choir` | Resonance Chamber, Gespräch mit Saal; Wendung 6: Adas Gewissheit wurde eingeschrieben |
| `chapter.ep_epilogue` | Epilog | je nach Ende | – |

### 3.5 Enden (Bedingungen: STORY_BIBLE §7)
**SILENCE** (Hum abschalten, wenige Beweise) · **RECORD** (Hum abschalten, ≥ 4 Beweise) · **CHOIR** (Ada übernimmt Saals Platz;
verstörend: ein fremder Anrufbeantworter empfängt einen neuen Notruf) · **ROOM TONE** (wahres Ende: rekonstruierter Original-Notruf
über VOX in den Choir; nur mit vollständiger Rekonstruktion und Vertrauen von Teo).

## 4. Erzählmittel
Gesprochene Dialoge mit weiter steuerbarem Spieler, Adas Geräusch-Protokoll, Audio-Logs (≤ 60 s), Dokumente/E-Mails (`doc.*`),
interaktive Terminals (VOX-Konsole, Rekonstruktion), spielbare Erinnerungssequenzen, Kopplungs-Ereignisse.
Grundsatz der Bibel: *Kein Dokument erklärt, was der Spieler selbst hören kann.* Sammelobjekte: 7 Orlik-Bandfragmente,
6 ARBITER-Beweise (Story-Counter `counter.orlik_tapes`, `counter.evidence_arbiter`).

## 5. Welt und Zonen

Ort: Grube Kaltbrunn, Labor zwischen −540 m und −620 m im Salz (akustisch und magnetisch extrem ruhig). Jede Zone ist
eine additive Szene (`Contracts.Ids.ZoneIds`, Owner world-environment), Übergänge über Förderkorb, Schleusen, Wetterschleusen.

| Zone-ID | Ort | Kernmechanik | Gegner | Spielzeit |
|---------|-----|--------------|--------|-----------|
| `zone.z0_studio` | Adas Studio, Velde | Analyse: Feldrekorder, Spektrogramm | – | 10–15 min |
| `zone.z1_headframe` | Waldgelände, Fördergerüst, Schachthalle, Förderkorb | Erkunden, Code 4107, Abstieg | – | 15–20 min |
| `zone.z2_level1` | Ebene −1: Empfang, Personalquartiere, Kantine | Verstecken, Ablenken, erste Phantome | Listener | 50–60 min |
| `zone.z3_clinical` | Ebene −2: klinischer Flügel, Probandenzimmer, MEG-Kammern/Quiet Rooms | Kopplung, Quiet Rooms, Funk mit Lotte | Watcher, Listener | 60–70 min |
| `zone.z4_signal_lab` | Ebene −3: Signal Lab, VOX-Raum, Server, Forschungsarchiv | Terminals, Rekonstruktion, Beweise | (Listener) | 50–60 min |
| `zone.z5_memory` | Gedächtnissequenzen (Brandwohnung, Labor 2020, Teos Kapelle ohne Bild) | Orientierung nach Gehör | – | 30–40 min |
| `zone.z6_galleries` | Ebene −4: Wartungstunnel, Stromversorgung, alte Stollen, Salzkavernen | Strom/Wetterschleuse, Verfolgungen | Hunter, Watcher, Listener | 60–70 min |
| `zone.z7_choir` | Ebene −5: Resonance Chamber (RT60 > 8 s) | Finale, Entscheidung | Choir (gescriptet) | 20–30 min |

Quiet Rooms sind die sicheren Räume. Dort fällt die Kopplung, es herrscht absolute Stille (Herzschlag, Tinnitus), und dort steht das Speicherterminal.

## 6. Spielmechaniken

### 6.1 Bewegung (Startkalibrierung, Feintuning gameplay-ai)
| Aktion | Wert | Geräusch (`NoiseEvent`-Radius, Beton) |
|--------|------|--------------------------------------|
| Gehen | 1,6 m/s | 4 m |
| Sprinten | 4,2 m/s, Ausdauer 6 s, Erholung 8 s | 12 m |
| Ducken | 0,9 m/s | 1,5 m |
| Landen aus > 1 m | – | 10 m |
| Lehnen (Q/E) | Spähen um Ecken | – |
| Klettern | Kontextabhängig über niedrige Hindernisse/Schächte | 6 m |

Untergründe (`Contracts.Ids.SurfaceIds`) skalieren die Radien (Gitter ×1,5, Wasser ×2,0, Salz ×0,8, Teppich ×0,5;
Kalibrierung in `docs/systems/ai.md`).

### 6.2 Taschenlampe
Akku ca. 8 Minuten Dauerbetrieb, Batterien als Item. Licht macht den Spieler für den Hunter sichtbar. Der Listener ist
blind, der Watcher nimmt über Blicke wahr, nicht über Licht.

### 6.3 Inventar
8 Slots für Verbrauchsgüter und Werkzeuge (stapelbar), Schlüsselgegenstände unbegrenzt, Dokumenten-Journal separat
(Modell gameplay-ai, Inhalte story-audio). 3D-Untersuchung, Kombinationen. Das Inventar pausiert auf Story/Standard, nicht auf Schwer.

### 6.4 Gesundheit, Verletzungen, Stress
Gesundheit 0–100 ohne HUD-Balken. Verletzungen: Blutung, Fraktur, Gehirnerschütterung, Verbrennung. Stress 0–1
(physiologisch: Atmung als `NoiseEvent Breathing`, Tinnitus, Tunnelblick). Details in `docs/systems/gameplay.md`.

### 6.5 Kopplung, Hum und Ausrüstung (ADR-021, ADR-024)
- **Kopplung** 0–1 (`ICouplingState`, gameplay-ai) steigt im Hum-Feld (`IHumField`, world-environment) und fällt in Quiet Rooms.
  Die Story setzt Mindestwerte je Kapitel. Schwellen (`CouplingThresholds`): ab 0,25 Phantomgeräusche, ab 0,5 werden
  Adas Geräusch-Labels unzuverlässig und Wahrnehmungseffekte setzen ein, ab 0,75 nimmt der Choir durch Ada wahr (der Watcher kennt ihre Position).
- **Quiet Cap:** senkt den Kopplungszuwachs, dämpft aber das gesamte Hörbild (Low-Pass, schlechtere Ortung) – ein bewusster Tausch.
- **Feldrekorder:** Aufnehmen, Abspielen (realer Klang, Ablenkung), Spektrogramm, Rekonstruktion des Orlik-Notrufs.
- **Funkgerät:** Lotte, Jens; empfängt in der Nähe den Schulterfunk des Hunters (Kanal 2) als Warnsignal.

### 6.6 Verstecken und Ablenken
Spinde, unter Betten, Schächte, dunkle Nischen. Atem anhalten im Versteck (max. 8 s, Stress-Kosten). Wurfobjekte
erzeugen Geräusche (12 m) und locken Listener und Hunter. Abgespielte Aufnahmen des Feldrekorders sind die stärkste
Ablenkung, binden aber Zeit.

### 6.7 Rätsel und Terminals
Rätsellogik bei gameplay-ai (PuzzleRegistry, `IPuzzleQuery`), Terminals bei story-audio (ADR-023). Rätseltypen:
Keycodes aus Dokumenten (auf „Schwer“ zufällig), Stromrouting und Wetterschleuse (CH06), Patchbay/VOX-Konsole (CH04),
Rekonstruktion des Notrufs aus 7 Fragmenten, Orientierung nach Gehör (CH05). Jeder Hinweis ist in der Welt auffindbar.

### 6.8 Speichern (ADR-022)
Speicherterminals in Quiet Rooms (manuell), Autosave bei Kapitelstart und Checkpoints (nur ohne Bedrohung), Checkpoint
vor jeder Verfolgung. Alleiniger Schreiber ist der CheckpointService von gameplay-ai. Schwer: keine Autosaves außer bei Kapitelstart.

## 7. Gegner

| ID | Name | Wahrnehmung | Verhalten | Gegenmittel | Akustische Signatur |
|----|------|-------------|-----------|-------------|---------------------|
| `enemy.listener` | **Listener** (Teo Brask) | Blind, Gehör extrem (Gehen 6 m, Ducken 2 m) | Hält beim Lauschen den Atem an, ruckartige Kopfbewegungen; greift Geräuschquellen und hält sie „ans Ohr“ (tödlich); nicht böswillig | Stillstand, Ablenkung, Wassergeräusche | Summt Quinten, schlägt Schwebungen an Rohren |
| `enemy.watcher` | **Watcher** (Ines Wahl) | Kennt Adas Position, wenn Ada sie ansieht oder Kopplung ≥ 0,75 | Bewegt sich nur durch Räume ohne Aufmerksamkeit; fast lautlos | Wegsehen, Quiet Cap, Kopplung senken | Flüstert Kameranummern; Room Tone sinkt, Hallfahnen laufen rückwärts |
| `enemy.hunter` | **Hunter** (Rasmus Tell) | Sicht (Licht!) und Gehör, normal | Patrouille, prüft Türen und Verstecke („Not this one.“), jagt Eindringlinge | Verstecken, Licht aus, Ablenkung | Schlüsselbund, Schlagstock an Wänden, Schulterfunk Kanal 2 |

Der **Choir** ist kein KI-Gegner, sondern Phänomen und Finale (HorrorDirector, ADR-025). Max. 4 aktive Gegner,
AI-Director mit Pausen (keine Dauerjagd).

## 8. UI/UX
- **HUD minimal:** Interaktionspunkt + Text, Untertitel, kurzes Item-Feedback. Vitalwerte über Rettungsuhr (Taste),
  Akku an der Taschenlampe (Leuchtring).
- **Menüs:** Hauptmenü, Pause, Optionen (Grafik, Audio, Steuerung, Barrierefreiheit, Sprache), Laden/Speichern,
  Dokumentenarchiv, Credits, Content-Warnung beim ersten Start.
- Steuerung vollständig per Maus/Tastatur und Gamepad, Menüs mit Fokus-Navigation.

## 9. Audio-Design (Rahmen, Details story-audio)
- Stille ist Standard; Raumklang (Hall-Zonen), Okklusion, präzise Richtungsortung (HRTF optional prüfen).
- Musik nur bei Bedeutung/Bedrohung; Leitmotive: 4-Ton-Jingle der Quizshow *Doors of Fortune* (verlangsamt/verstimmt), 40-Hz-Hum, Quinten (Teo).
- Dynamikumfang wählbar (Kopfhörer/Lautsprecher).
- Quellsprache der Ingame-Texte Englisch, Deutsch erste Lokalisierung (Bibel); Sprachausgabe EN (OPEN-02), Untertitel EN/DE.
- Details: `docs/systems/audio.md` (Audio-Architektur von story-audio).

## 10. Barrierefreiheit
| Funktion | Setting-Key | Owner |
|----------|-------------|-------|
| Untertitel (an standardmäßig), Größe, Hintergrund, Sprechernamen | `a11y.subtitles_*`, `a11y.speaker_names` | story-audio |
| Adas Geräusch-Labels zusätzlich als Text (gekennzeichnet, wenn durch Kopplung unzuverlässig) | `a11y.sound_captions` | story-audio |
| Geräusch-Untertitel mit Richtungsanzeige (wichtig, da Hören Gameplay ist) | `a11y.sound_captions` | story-audio |
| Mono-Audio, Dynamikumfang | `audio.mono`, `audio.dynamic_range` | story-audio |
| Kamerawackeln-Skala, Head-Bob, Reduzierte Bewegung | `a11y.camera_shake_scale`, `a11y.head_bob`, `a11y.reduce_motion` | gameplay-ai / rendering |
| Photosensitivität: reduzierte Blitz-/Flackereffekte, Warnhinweis beim Start | `a11y.reduce_flashing` | rendering, world, story |
| Intensität der Wahrnehmungseffekte | `a11y.distortion_intensity` | rendering |
| Farbfehlsichtigkeits-Modi (UI/Hervorhebungen) | `a11y.color_blind_mode` | rendering |
| UI-Skalierung, kontrastreiche Prompts | `a11y.ui_scale`, `a11y.high_contrast_prompts` | rendering |
| Bildschirmleser in Menüs | `a11y.screen_reader_menus` | rendering |
| Halten → Umschalten, freie Tastenbelegung, Empfindlichkeit, Y-Invertierung | `ctrl.*` | gameplay-ai |
| FOV 60–100 | `gfx.field_of_view` | gameplay-ai |
| Schwierigkeit jederzeit änderbar, „Story“-Modus | `game.difficulty` | gameplay-ai |
| Überall pausierbar, keine Tastenhämmer-Sequenzen | – | alle |

## 11. Schwierigkeitsgrade
| | Story | Standard | Schwer |
|--|-------|----------|--------|
| Gegner-Wahrnehmung | −40 % | Basis | +25 % |
| Ressourcen | +50 % | Basis | −35 % |
| Schaden an Spieler | −50 % | Basis | +25 % |
| Speichern | häufige Autosaves | Terminals + Autosave | Terminals + Zonenwechsel |
| Inventar pausiert | ja | ja | nein |
| Keycodes | fest | fest | zufällig |

## 12. Item-Katalog (Stable IDs, Owner gameplay-ai; Gerätefunktion teils story-audio, ADR-024)
| ID | Kategorie | Funktion |
|----|-----------|----------|
| `item.flashlight` | Werkzeug | Licht (sichtbar für den Hunter) |
| `item.battery` | Verbrauch | Akku +100 % |
| `item.field_recorder` | Gerät (story-audio) | Aufnehmen, Abspielen, Spektrogramm, Rekonstruktion |
| `item.radio` | Gerät (story-audio) | Funk mit Lotte/Jens, Hunter-Kanal 2 |
| `item.quiet_cap` | Ausrüstung | Dämpft Kopplung, dämpft Hörbild |
| `item.bandage` / `item.splint` / `item.painkillers` | Verbrauch | Blutung / Fraktur / Stress & Symptome |
| `item.bottle` | Verbrauch | Wurfobjekt (Ablenkung) |
| `item.fuse` | Schlüssel | Sicherungskästen (CH06) |
| `item.keycard_level1` / `_clinical` / `_signal_lab` / `_galleries` | Schlüssel | Zugangsstufen je Ebene |
| Orlik-Fragmente, ARBITER-Beweise | Story-Sammelobjekte (story-audio, Counter) | Endbedingungen |

## 13. Content-Umfang (Schätzung)
~60 Dokumente/E-Mails, ~25 Audio-Logs, ~700 Sprachzeilen, 7 Orlik-Fragmente, 6 Beweise, 8 Zonen, 3 Gegner + Choir,
~350 einzigartige Props, ~120 Materialien, ~450 Soundeffekte, ~20 Musik-/Ambience-Stücke.

## 14. Nicht im Umfang
Schusswaffen, Kampf gegen Gegner, Crafting-Bäume, Skill-Systeme, offene Welt, Multiplayer, prozedurale Generierung, Online-Funktionen.
