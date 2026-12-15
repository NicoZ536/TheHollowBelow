# THE HOLLOW BELOW – Game Design Document

> Owner: `lead-architecture` (Rahmen), Detailausarbeitung Story: `story-audio` in `docs/narrative/`,
> Mechanik-Details: Owner-Sessions in `docs/systems/`. Version 1.0 (2026-12-15).
> Änderungen am Rahmen (Story-Struktur, Mechaniken, Enden, Gegnertypen) nur per Issue an den Lead.

## 1. Überblick

| Punkt | Inhalt |
|-------|--------|
| Genre | Psychologischer First-Person-Survival-Horror |
| Plattform | macOS (Apple Silicon), Referenz MacBook Neo |
| Zielgruppe | Erwachsene Spieler (Ziel USK 16), Fans narrativer Horrorspiele |
| Spieldauer | 6–8 Stunden, 3 Enden |
| Kernversprechen | „Du kannst weder den Gegnern noch deinen eigenen Erinnerungen trauen.“ |
| Alleinstellung | Wahrnehmung als Spielmechanik (Tuner, Perception Shifts, Stress), Klang als Überlebensfaktor, emotionale Familiengeschichte statt Monster-Lore |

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
5. Erleichterung (sicherer Raum, Speicherterminal, Musikbox-Motiv)

### 2.3 Horror-Regeln
- Maximal ein großer, gescripteter Schockmoment pro ~10 Minuten; nie zweimal derselbe Trick.
- Jeder Schreck trägt Bedeutung (Story, Mechanik oder Figur) – kein Jumpscare als Füllmaterial.
- Falscher Alarm ist meist Audio; echte Gefahr kündigt sich fair an (Geräusch, Licht, Spur).
- Die Kamera wird dem Spieler nie für Schocks entrissen; Kontrollverlust nur in kurzen, angekündigten Sequenzen.
- Tod ist Strafe, aber nie Frust: Checkpoint vor jeder Verfolgung, kurze Wege zurück.

## 3. Story

### 3.1 Prämisse
Dezember 2026. Adrian Voss, ehemaliger Bergretter, empfängt auf der alten Bergwacht-Frequenz einen Notruf mit der
Stimme seiner Frau Miriam, die er seit über einem Jahr nicht gesprochen hat: *„Adrian … sie ist hier. Lena ist hier.
Bitte komm runter.“* Lena – ihre Tochter – ist seit vier Jahren tot. Die mitgesendeten Koordinaten führen in den Wald
von Hollow Ridge, zu einem Lüftungsschacht der stillgelegten **Ashgrove Station**.

### 3.2 Hintergrund (Zeitleiste)
| Jahr | Ereignis |
|------|----------|
| 1961 | Bau eines Bunkers im alten Erzbergwerk unter Hollow Ridge; tief darunter ein natürlicher Hohlraum („The Hollow“). |
| 1987 | Das private *Halvorsen Institute for Cognitive Medicine* übernimmt die Anlage als Schlaf- und Gedächtnisforschungszentrum „Ashgrove Station“. |
| 2009 | Programm **LETHE**: Behandlung von Traumata durch gezielte Gedächtnis-Rekonsolidierung. Erfolgreich, diskret, teuer. |
| 2016 | Bohrungen in den Hohlraum. Seine Akustik erzeugt Infraschall, der Hirnaktivität von Menschen in der Nähe synchronisiert – geteilte Halluzinationen. Direktor **Dr. Konrad Aldine** startet Projekt **HOLLOW**: Ein Resonanz-Array („der Chor“) soll gespeicherte Erinnerungen (Engramme) in die Wahrnehmung aller Anwesenden projizieren. |
| 2022 | Lena Voss (9) ertrinkt im zugefrorenen Kaldsee. |
| 2023 | Miriam Voss nimmt eine Stelle im LETHE-Team an. Die Ehe zerbricht. |
| 2024 | Adrian nimmt – von Miriam vermittelt – als Proband **S-114** an LETHE teil. Er bittet darum, „es nicht mehr so zu sehen“. Er vergisst den Aufenthalt selbst. |
| 2025 | Miriam versucht heimlich, Lena aus ihren eigenen und Adrians Engrammen im Chor zu rekonstruieren (Unterprojekt **LANTERN**). Aldine duldet es als Machbarkeitsbeweis. |
| Okt. 2026 | „Die Nacht des Chors“: Das Array überlastet. Alle Anwesenden verschmelzen in einer gemeinsamen Wahrnehmung, viele verlieren ihre Identität („Hollowed“). Teilevakuierung, Versiegelung, offizielle Version: Gasaustritt. |
| Dez. 2026 | Der Notruf erreicht Adrian. |

### 3.3 Figuren
| Figur | Rolle | Präsenz |
|-------|-------|---------|
| **Adrian Voss** (41) | Spielfigur. Ruhig, praktisch, von Schuld zerfressen, die er nicht benennen kann. | Sparsamer innerer Monolog |
| **Dr. Miriam Voss** (40) | Neurowissenschaftlerin, Lenas Mutter. Wollte ihr Kind zurück – und Adrian die Schuld geben. | Audio-Logs, Tagebuch, Finale |
| **Lena Voss** (9, †) | Als „Echo“: freundliche Erscheinung in gelber Regenjacke, führt Adrian, summt ein Schlaflied. | Erscheinungen, Leitmotiv |
| **„Die Tochter“** | Verzerrte, gesichtslose Gestalt in gelber Regenjacke; geformt aus Adrians Schuld und Miriams Vorwurf. | Story-Antagonistin ab Zone 5 |
| **Ruth Kessler** (58) | Wartungsingenieurin, Überlebende, hält sich im Kraftwerk versteckt. Funkkontakt, Humor, Menschlichkeit. | Funk Zone 3–6, stirbt in Zone 6 |
| **Dr. Konrad Aldine** | Direktor, Visionär ohne Skrupel. Mit dem Array verwachsen; seine Stimme spricht über die Lautsprecheranlage. | Logs, Durchsagen, Zone 6 |

### 3.4 Akte und Story-Beats
(Beat-IDs sind verbindliche Stable IDs für story-audio; Details in `docs/narrative/`.)

**Prolog – Hollow Ridge (Zone 0)** · `beat.prologue_signal`
Winternacht. Verlassene Rangerstation, Funkgerät, Notruf-Wiederholung. Im Wald: Kinderlachen, ein gelber Schimmer
zwischen den Bäumen. Einstieg durch den Lüftungsschacht. *Tutorial: Bewegung, Taschenlampe, Interaktion, Funkgerät.*

**Akt 1 – Abstieg (Zonen 1–2)**
- `beat.act1_arrival`: Eingangsbereich, Sicherheitsschleuse, Evakuierungsspuren, erste Dokumente über die „Gasleck“-Version.
- `beat.act1_first_echo`: Erste Begegnung mit Echo-Lena – sie zeigt einen Weg, verschwindet.
- `beat.act1_first_hollowed`: Krankenstation; erster Hollowed. Verstecken und Ablenken lernen.
- `beat.act1_distress_source`: Adrian findet das Funkterminal: Der Notruf wird seit sieben Wochen automatisch alle sechs Stunden gesendet. Ziel: Miriams Quartier.

**Akt 2 – Unter der Oberfläche (Zonen 3–4)**
- `beat.act2_miriams_room`: Wohnbereich; Miriams Quartier: Fotos, Tagebuch („Sie kann zurückkommen“). Fund des **Tuners**, Miriams Prototyp. *Einführung der Perception Shifts.*
- `beat.act2_ruth_contact`: Funkkontakt mit Ruth Kessler. Ohne Strom keine tieferen Ebenen.
- `beat.act2_power_restored`: Kraftwerk; Strom über drei Unterstationen umleiten, während der Lauscher die Tunnel jagt.
- **Wendung 1** `beat.act2_twist_choir_voice`: Mit Strom zeigt das Kommunikationssystem: Der Notruf ist synthetisiert – der Chor spricht mit Miriams Stimme. Miriams letzte echte Nachricht, zwei Monate alt: *„Ich gehe runter in den Hollow. Wer das hört: Komm nicht.“*

**Akt 3 – Das Archiv (Zone 5)**
- `beat.act3_archive`: Labore, Engramm-Archiv, Beobachtungsräume. Wahrnehmungsrätsel: Räume aus Erinnerungsfragmenten rekonstruieren.
- **Wendung 2** `beat.act3_subject_114`: Akte „S-114: VOSS, ADRIAN“ mit Einwilligungsvideo – Adrian selbst, zwei Jahre zuvor.
- `beat.act3_lake_memory`: Spielbare Erinnerung am Kaldsee. Erst die geglättete Fassung (Adrian im Einsatz), dann – mit dem Tuner – die Wahrheit: Er war da. Er schlief nach einer Doppelschicht im Auto ein, während Lena aufs Eis lief.
- `beat.act3_daughter_awakens`: Die Tochter erscheint zum ersten Mal.

**Akt 4 – Sperrbereich (Zone 6)**
- `beat.act4_restricted`: Projekt HOLLOW: Eindämmung, Array-Kammern, Aldines Durchsagen.
- `beat.act4_ruth_death`: Ruth wird von der Tochter getötet, während sie Adrian per Funk durch eine Schleuse lotst.
- **Wendung 3** `beat.act4_lantern_truth`: Dokumente zu LANTERN: Echo-Lena und die Tochter sind dasselbe Konstrukt – geformt aus zwei unvereinbaren Erinnerungen an dasselbe Kind.

**Finale – The Hollow (Zone 7)** · `beat.finale_core`
Natürliche Höhle, der Kern des Chors. Miriam, mit dem Array verbunden, kaum noch am Leben, hält das Konstrukt
aufrecht. Die Tochter und Echo-Lena verschmelzen. Adrian entscheidet:

| Ende | Bedingung | Inhalt |
|------|-----------|--------|
| **A „Erinnern“** | Standardentscheidung am Kern | Adrian akzeptiert die wahre Erinnerung und überlastet den Kern mit dem Tuner. Der Chor verstummt, Miriam stirbt. Morgengrauen über Hollow Ridge: Adrian funkt die Bergwacht an und schildert Lenas Tod zum ersten Mal so, wie er war. |
| **B „Vergessen“** | Entscheidung am Kern | Adrian verbindet sich mit dem Array: ein Sommertag am Kaldsee, Lena und Miriam lachen. Die Kamera zieht zurück – sein Körper im Stuhl, das Funkgerät sendet einen neuen Notruf, diesmal mit **Adrians** Stimme: *„Sie ist hier. Bitte komm runter.“* |
| **C „Loslassen“** (versteckt) | Alle 12 Engramm-Splitter gesammelt **und** Tuner nie gegen Echo-Lena eingesetzt | Adrian fährt den Chor behutsam herunter. Miriam wird für einen Moment klar; sie sprechen, sie vergibt ihm. Das Konstrukt löst sich auf, Lena hält beide an den Händen. Miriam überlebt – aber ohne jede Erinnerung an ihre Tochter. |

## 4. Erzählmittel
- **Umgebung zuerst:** Räume erzählen durch Zustand, Anordnung, Spuren.
- **Dokumente** (~60, `doc.*`): Berichte, Mails, Notizen, Kinderzeichnungen; jedes max. 150 Wörter.
- **Audio-Logs** (~25, `log.*`): Diktiergeräte, Überwachungsaufnahmen.
- **Hollowed-Gemurmel:** Gegner murmeln Erinnerungsfetzen ihres früheren Lebens – Story und Ortung zugleich.
- **Engramm-Splitter** (12, `item.engram_shard`): Mit dem Tuner sichtbar; je ein kurzer Erinnerungsmoment Miriams.
- **Funk:** Ruth Kessler; dynamische Kommentare zu Spielerfortschritt (begrenzt, keine Dauerbeschallung).

## 5. Welt und Zonen

Die Anlage liegt 40–220 m unter der Oberfläche. Jede Zone ist eine additive Szene (`zone.*`), verbunden über Schleusen,
Aufzüge oder Engstellen (kaschiertes Streaming).

| ID | Zone | Thema / Stimmung | Kernmechanik | Gegner | Spielzeit |
|----|------|------------------|--------------|--------|-----------|
| `zone.z0_surface` | Prolog: Hollow Ridge | Verschneiter Nachtwald, Rangerstation, Schacht | Tutorial, Funk | – | 10–15 min |
| `zone.z1_entrance` | Eingang & Sicherheit | Empfang, Dekontamination, Sicherheitszentrale, Notbeleuchtung | Keycards, Kameras/Monitore | (Hinweise) | 30–40 min |
| `zone.z2_medical` | Krankenstation | Stationen, OP, Isolierzimmer, Leichenhalle | Verstecken, Ablenken, Heilung | Hollowed | 50–60 min |
| `zone.z3_residential` | Wohnbereich | Quartiere, Kantine, Kindergarten-Ecke (Familienbesuche), Gewächshaus | Tuner/Perception Shifts | Hollowed, Trugbilder | 50–60 min |
| `zone.z4_power` | Wartungstunnel & Kraftwerk | Geothermie-/Dieselanlage, Dampf, Rohrlabyrinth | Stromumleitung, Ventil-Rätsel | Lauscher, Hollowed | 60–70 min |
| `zone.z5_research` | Labore & Archiv | Engramm-Labore, Serverarchiv, Beobachtungsräume | Gedächtnis-Rekonstruktion, Kaldsee-Erinnerung | Hollowed, Trugbilder, Tochter (Ende) | 60–70 min |
| `zone.z6_restricted` | Sperrbereich HOLLOW | Array-Kammern, Eindämmung, Resonanzkorridore | Frequenzrätsel, Verfolgungen | Tochter, Lauscher, Hollowed | 50–60 min |
| `zone.z7_hollow` | The Hollow | Natürliche Höhle, gewachsene Technik, der Chor | Finale, Entscheidung | Tochter (gescriptet) | 20–30 min |

Sichere Räume (je Zone 1–2): warmes Licht, Notfall-Speicherterminal, Spieluhr mit Lenas Schlaflied, keine Gegner-Navigation.

## 6. Spielmechaniken

### 6.1 Bewegung (Werte als Startkalibrierung, Feintuning gameplay-ai)
| Aktion | Wert | Geräusch (`NoiseEvent`-Radius, Beton) |
|--------|------|--------------------------------------|
| Gehen | 1,6 m/s | 4 m |
| Sprinten | 4,2 m/s, Ausdauer 6 s, Erholung 8 s | 12 m |
| Ducken | 0,9 m/s | 1,5 m |
| Landen aus > 1 m | – | 10 m |
| Lehnen (Q/E) | Spähen um Ecken | – |
| Klettern | Kontextabhängig über niedrige Hindernisse/Schächte | 6 m |

Untergründe skalieren die Radien (Gitter ×1,5, Wasser ×2,0, Teppich ×0,5; Kalibrierung in `docs/systems/ai.md`).

### 6.2 Taschenlampe
Akku ca. 8 Minuten Dauerbetrieb, Batterien als Item; Fokusmodus (enger/heller Kegel, doppelter Verbrauch).
Licht macht den Spieler für sehende Gegner sichtbar. Unter Chor-Einfluss flackert sie (diegetische Warnung).

### 6.3 Inventar
8 Slots für Verbrauchsgüter/Werkzeuge (stapelbar je Item), Schlüsselgegenstände unbegrenzt in eigener Leiste,
Dokumentenarchiv separat. 3D-Untersuchung mit Drehen (versteckte Hinweise). Kombinationen (z. B. Batterie →
Taschenlampe, Sicherung → Sicherungskasten). Inventaröffnung pausiert auf Story/Standard, nicht auf Schwer.

### 6.4 Gesundheit, Verletzungen, Stress
- **Gesundheit** 0–100, kein HUD-Balken: Zustand über Atmung, Vignette, Hinken, Adrians Rettungsuhr (Blick aufs
  Handgelenk zeigt Vitalwerte – diegetisch). Langsame Regeneration bis 25, sonst nur durch Items.
- **Verletzungen:** Blutung (Verlust über Zeit, Blutspur – Gegner folgen ihr), Fraktur (Hinken, kein Sprint),
  Gehirnerschütterung (Unschärfe, gedämpftes Gehör), Verbrennung (Schmerz-Effekte). Behandlung: Verband, Schiene,
  Schmerzmittel (unterdrückt Symptome temporär).
- **Stress** 0–1: steigt durch Dunkelheit, Gegnernähe, Schreckmomente, Tuner-Einsatz; sinkt in sicheren Räumen, bei
  Echo-Lena, durch Schmerzmittel. Stufen: ≥ 0,4 Herzschlag/Vignette; ≥ 0,7 Halluzinationen (Trugbilder, Phantomgeräusche),
  zitternde Taschenlampe, Atemgeräusche (Radius 3 m); ≥ 0,9 Tunnelblick.

### 6.5 Der Tuner (ab Zone 3)
Miriams Prototyp: Frequenz einstellen (analoges Drehen mit Audio-Feedback) →
- **Perception Shift:** markierte Bereiche zeigen ihren wahren Zustand (versteckte Durchgänge, echte Botschaften,
  Illusionen verschwinden). Technisch: Objektgruppen/Material-/Lichtvarianten pro Raum (world-environment).
- **Puls:** Hollowed in 8 m Umkreis 5 s orientierungslos, Trugbilder lösen sich auf; Kosten +0,15 Stress, 30 s Abklingzeit.
- **Engramm-Splitter** werden nur mit Tuner sichtbar.
- Einsatz gegen Echo-Lena zeigt ihre wahre (verstörende) Form – beeinflusst Ende C.

### 6.6 Verstecken und Ablenken
Spinde, unter Betten, Lüftungsschächte (nur Spieler/Lauscher), dunkle Nischen (Ducken in Dunkelheit). Atem anhalten im
Versteck (max. 8 s, Stress-Kosten) unterdrückt Atemgeräusche. Wurfobjekte (Flaschen, Dosen, Radio-Wecker) erzeugen
Geräusche (12 m); Leuchtfackeln vertreiben Hollowed für 6 s und blenden sehende Gegner.

### 6.7 Rätsel
Keycodes aus Dokumenten (auf „Schwer“ pro Durchgang zufällig), Stromrouting (Zone 4), Druckventile (Zone 4),
Raumrekonstruktion aus Erinnerungsfragmenten (Zone 5), Resonanzfrequenzen (Zone 6). Kein Rätsel ohne in der Welt
auffindbaren Hinweis; optionale Hinweisstufen über Adrians Notizbuch.

### 6.8 Speichern
Notfallterminals (manuell, alle ~15–20 min), Autosave bei Zonenwechsel und Story-Beats (wenn keine Bedrohung),
Checkpoint vor jeder Verfolgung. Schwer: keine Autosaves außer Zonenwechsel.

## 7. Gegner

| ID | Name | Sinne | Verhalten | Gegenmittel | Akustische Signatur |
|----|------|-------|-----------|-------------|---------------------|
| `enemy.hollowed` | **Hollowed** (Hohlgänger) | Gehör gut, Sicht schwach (8 m, nur bei Licht) | Patrouille, untersucht Geräusche, verfolgt mit 3,2 m/s, öffnet Türen langsam | Verstecken, Ablenken, Fackel, Tuner-Puls | Murmeln von Erinnerungsfetzen, schlurfende Schritte |
| `enemy.listener` | **Lauscher** | Blind, Gehör extrem (Gehen 6 m, Ducken 2 m) | Bewegt sich an Wänden/Decken in Tunneln, 6 m/s Jagdtempo, schwerer Angriff (60 + Fraktur) | Ablenkung, Wassergeräusche, Stillstand | Klicken (Echoortung), Kratzen |
| `enemy.phantom` | **Trugbild** | – | Entsteht bei Stress ≥ 0,7 im Augenwinkel; harmlos, erzeugt aber falsche Geräusche, die echte Gegner anlocken | Tuner, Stress senken | Flüstern, falsche Schritte |
| `enemy.daughter` | **Die Tochter** | Wahrnehmung über den Chor (allwissend in Sequenzen) | Gescriptete Verfolgungen mit KI-Anteil, teleportiert über Perception Shifts, Fang = Tod | Fliehen, Tuner an Story-Punkten | Verzerrtes Schlaflied, Wasser-/Eisgeräusche |

KI-Gesamtregeln: max. 4 aktive Gegner, AI-Director steuert Druck und Pausen (keine Dauerjagd), Gegner haben
glaubwürdige Routinen (Hollowed wiederholen Tätigkeiten aus ihrem früheren Leben).

## 8. UI/UX
- **HUD minimal:** Interaktionspunkt + Text, Untertitel, kurzes Item-Feedback. Vitalwerte über Rettungsuhr (Taste),
  Akku an der Taschenlampe (Leuchtring).
- **Menüs:** Hauptmenü, Pause, Optionen (Grafik, Audio, Steuerung, Barrierefreiheit, Sprache), Laden/Speichern,
  Dokumentenarchiv, Credits, Content-Warnung beim ersten Start.
- Steuerung vollständig per Maus/Tastatur und Gamepad, Menüs mit Fokus-Navigation.

## 9. Audio-Design (Rahmen, Details story-audio)
- Stille ist Standard; Raumklang (Hall-Zonen), Okklusion, präzise Richtungsortung (HRTF optional prüfen).
- Musik nur bei Bedeutung/Bedrohung; Leitmotiv: Lenas Schlaflied (Spieluhr, gesummt, verzerrt als Tochter).
- Dynamikumfang wählbar (Kopfhörer/Lautsprecher).
- Sprachausgabe EN (DE optional, OPEN-02), Untertitel DE/EN.

## 10. Barrierefreiheit
| Funktion | Setting-Key | Owner |
|----------|-------------|-------|
| Untertitel (an standardmäßig), Größe, Hintergrund, Sprechernamen | `a11y.subtitles_*`, `a11y.speaker_names` | story-audio |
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

## 12. Item-Katalog (Stable IDs, Owner gameplay-ai)
| ID | Kategorie | Funktion |
|----|-----------|----------|
| `item.flashlight` | Werkzeug | Licht |
| `item.battery` | Verbrauch | Akku +100 % |
| `item.bandage` | Verbrauch | Stoppt Blutung, +10 HP |
| `item.splint` | Verbrauch | Heilt Fraktur |
| `item.painkillers` | Verbrauch | −0,3 Stress, unterdrückt Symptome 90 s |
| `item.flare` | Verbrauch | Vertreibt Hollowed 6 s, blendet |
| `item.bottle` | Verbrauch | Wurfobjekt (Ablenkung) |
| `item.radio` | Werkzeug | Funk (Story) |
| `item.tuner` | Werkzeug | Perception Shift, Puls |
| `item.fuse` | Schlüssel | Sicherungskästen |
| `item.valve_handle` | Schlüssel | Ventile Zone 4 |
| `item.keycard_security` / `_medical` / `_research` / `_omega` | Schlüssel | Zugangsstufen |
| `item.engram_shard` | Sammelobjekt | 12 Stück, Ende C |
| `item.lena_drawing` | Erinnerung | Story-Objekt |

## 13. Content-Umfang (Schätzung für Produktionsplanung)
~60 Dokumente, ~25 Audio-Logs, ~600 Sprachzeilen, 12 Engramm-Splitter, 8 Zonen, 4 Gegner, ~350 einzigartige Props,
~120 Materialien, ~400 Soundeffekte, ~20 Musik-/Ambience-Stücke.

## 14. Nicht im Umfang
Schusswaffen, Crafting-Bäume, Skill-Systeme, offene Welt, Multiplayer, prozedurale Generierung, Online-Funktionen.
