# Stimmen- und Dialogleitfaden

Verbindlich für Autoren, Casting, Sprachregie und Mischung. Ergänzt `STORY_BIBLE.md` Abschnitt 5.

## 1. Allgemeine Dialogregeln

1. **Menschen reden nicht in Exposition.** Figuren wissen Dinge, die sie nicht aussprechen. Informationen entstehen aus Reibung, Auslassung und Versprechern.
2. **Unterbrechungen, Neuansätze, Halbsätze** sind erwünscht („I — no. Wait.“). Perfekt formulierte Sätze nur, wenn die Figur sich kontrolliert (Saal, Dorn).
3. **Keine Horror-Floskeln.** Verboten: „What is this place?“, „Is anyone there?“, „I have a bad feeling about this.“, „It's coming!“, „We're not alone.“
4. **Subtext vor Text.** Ada sagt nie „I feel guilty“. Sie zählt, protokolliert, macht einen Witz, verstummt.
5. **Kurz.** Eine Zeile ≤ 20 Wörter im Normalfall. Längere Passagen nur in Audiologs und im Finale.
6. **Hörbarkeit hat Vorrang.** Während Kreaturen aktiv sind, spricht Ada nur geflüstert oder gar nicht. Dialoge dürfen keine überlebenswichtigen Geräusche maskieren (Ducking-Regeln siehe Audio-Architektur).
7. **Wiederholung als Werkzeug, nicht als Füllung.** Motivsätze („Not this one.“) werden sparsam und bewusst gesetzt.

## 2. Stimmenprofile

### ADA – Ada Kessler (Protagonistin)

| Aspekt | Vorgabe |
|---|---|
| Stimme | Alt, trocken, nah. Leicht heiser. Spricht leiser als die meisten Menschen. |
| Sprachstil | Kurz, präzise, Fachvokabular (transient, noise floor, room tone, sibilance, clipping). Protokolliert Geräusche: *Objekt – Richtung – Distanz – Ausschluss*. „Metal. Left. Three metres. Not a footstep.“ |
| Humor | Trocken, gegen sich selbst. „Excellent. A haunted salt mine. Career highlight.“ |
| Unter Stress | Zählt („One. Two. Three.“), wiederholt Fakten, Atem wird hörbar. Flüstert. |
| Tabus | Schreit selten. Weint nicht vor anderen. Sagt nie „I'm scared“ – sagt „Okay.“ |
| Entwicklung | Akt 1: kontrolliert, sarkastisch. Akt 2: Labels werden unsicher, sie korrigiert sich („Footstep. Behind— no.“). Akt 3: langsamer, offener, gibt Unsicherheit zu. |
| Casting | 38–45, britisch- oder neutral-englischer Akzent mit leichter nordeuropäischer Färbung zulässig. Muss überzeugend flüstern können, ohne zu hauchen. |

### VOX_TEO – Teos innere Stimme über VOX (Adas Stimme)

| Aspekt | Vorgabe |
|---|---|
| Produktion | **Von Adas Sprecherin eingesprochen**, dann über VOX-Kette bearbeitet (Bandbegrenzung 200 Hz–6 kHz, leichte Formantverschiebung +0,5 Halbton, minimale Granular-Artefakte an Silbenübergängen, gelegentliche Wort-Wiederholungen „Ada— Ada“). |
| Sprachstil | Teos Denken in Adas Stimme: wärmer, langsamer, kindlich direkt, musikalische Metaphern. Spricht über Hören wie über Essen und Musik. Verwechselt „ich“ und „du“ (K-7). „You were on the stairs. I was on the stairs.“ |
| Tempo | 20–30 % langsamer als Ada, lange Pausen vor Schlüsselwörtern. |
| Wirkung | Die Spielerin hört „sich selbst“ freundlich – das ist das Verstörende. |

### TEO – Teo Brask (eigene Stimme, Aufnahmen vor dem Long Tone)

Tenor, 29, lebhaft, lacht viel, spricht schnell und springt zwischen Themen. Norwegisch-dänischer Einschlag. Beschreibt Töne mit Kochmetaphern („This fifth is overcooked.“). Wird zum Ende seiner Aufnahmen hin langsamer und verwirrter.

### LOTTE – Lotte Brenner

Mezzosopran, 36, Pflegerinnen-Pragmatismus. Sanft zu anderen, harsch zu sich. Galgenhumor („Day seventy. Menu: peaches. Again.“). Über Funk: knapp, klare Anweisungen, Codewörter. Nennt Probanden beim Vornamen, nie bei Nummern. Wird in CH06 im Hum zunehmend plural („we“) – die Spielerin soll es erst beim zweiten Hinhören bemerken.

### SAAL – Dr. Henrike Saal

Tiefe Altstimme, 58, langsam, absolut kontrolliert. Wissenschaftliche Präzision ohne Jargon-Show. Nie defensiv, nie entschuldigend – sie benennt ihre Schuld wie einen Messwert. Im Finale: körperlich erschöpft (Atempausen), geistig klar. „I am not asking you to forgive it. I'm asking you to measure it.“

### OSEI – Dr. Malik Osei

Bariton, 44, ghanaisch-britischer Akzent, warm, verspielt, Fußnoten-Humor. In Nachrichten an Efua: einfache Bilder (Badewannenwellen, Seifenblasen). In späten Logs: gehetzt, flüsternd, aber nie hysterisch. Seine letzte Nachricht ist ruhig.

### TELL – Rasmus Tell (vor dem Long Tone)

Bass, 47, ehemaliger Polizist, kurze Befehlssätze, Funkdisziplin („Copy. Tell out.“). Loyal, misstrauisch gegenüber Dorn. In Notizen: Großbuchstaben, Listen.

### HUNTER – Rasmus Tell (gekoppelt)

Derselbe Sprecher. Heiser, gepresst, laut atmend. Spricht nur Fragmente: Funkcodes, „Not this one.“, „Hands where I can see them.“, „I hear you.“, Namen der Kollegen. Nie ganze Sätze. Siehe `CREATURE_AUDIO.md`.

### INES / WATCHER – Ines Wahl

Leise Sopranstimme, monoton, zählend. Vor dem Long Tone (Logs): präzise, zwanghaft detailgenau („At 14:02:31 the door moved four centimetres.“). Als Watcher: nur geflüsterte Kameranummern und Zeitstempel.

### JENS – Jens Hartung

Bariton, 50, Kettenraucher-Rauheit, freundlich-grob, schlechtes Gewissen. Telefon/Funk. „You don't owe that place anything, Ada.“

### DORN – Edgar Dorn

Sanfter Tenor, höflich, bürokratisch, nie laut. Je schlimmer der Inhalt, desto freundlicher der Ton.

### Weitere

| ID | Figur | Hinweise |
|---|---|---|
| `ADA_ARCHIVE` | Ada vor Gericht 2018 | Gleiche Sprecherin, jünger, offiziell, vorsichtig. |
| `MARTA` | Marta Seidel (Notruf 2017) | 71, verwirrt, hustend, höflich zur Disponentin. |
| `DISPATCHER` | Notrufdisponent 2017 | Ruhig, routiniert, Telefonfilter. |
| `TV_HOST`, `TV_CONTESTANT` | Quizshow *Doors of Fortune* | 1990er-TV-Ton, Publikumslacher, Mono, Fernsehlautsprecher. Kandidat: „Not this one. Not this one.“ |
| `SYSTEM` | Anlagen-Durchsagen | Synthetische Frauenstimme, freundlich, veraltet. |
| `CLARA` | Clara Voss, Probandin 08 | Vorlesestimme, im Choir deutlich hörbar. |
| `CHOIR` | Mehrere Probanden gleichzeitig | Gruppenaufnahme, 6–11 Stimmen, Unisono oder versetzt. |
| `HANNA` | Hanna Orlik (Brief-VO) | 30, ruhig, kein Vorwurf in der Stimme – das ist schlimmer. |
| `NEWS`, `CHAIR` | Epilog | Nachrichtensprecher, Ausschussvorsitz. |

## 3. Kanäle und Klangbearbeitung (Mischungs-Vorgaben)

| Kanal | Bearbeitung | Räumlichkeit |
|---|---|---|
| `world` | Keine (natürlich) | 3D, Raumhall der Zone |
| `inner` | Nah, trocken, leicht komprimiert | 2D, Center |
| `radio` | Bandpass 300 Hz–3,4 kHz, Sättigung, Squelch-Klick an Anfang/Ende | 2D (Funkgerät am Körper) bzw. 3D bei fremden Funkgeräten |
| `pa` (VOX über Lautsprecher, Durchsagen) | VOX-Kette (siehe VOX_TEO) + Lautsprecher-Impulsantwort | 3D am Lautsprecher-Emitter, Zonenhall |
| `log` | Diktiergerät/Rekorder-Charakter, Bandrauschen | 2D wenn vom Spieler abgespielt, 3D wenn in der Welt laufend |
| `memory` | Leicht entsättigt, längerer Hall, Tieftonanhebung | Gemischt |
| `creature` | Natürlich, Nahbesprechung erlaubt | 3D, Occlusion aktiv |
| `echo` | Stimmen aus dem Choir/Hum (CH06–CH07): breitbandig verschmiert, 40-Hz-Modulation | 2D, langsam wandernd |

Telefonate laufen über `radio` (gleiche Bandbegrenzung, Codec statt Squelch). Anrufbeantworter, Fernsehton und Gerichtsarchiv laufen über `log` (Wiedergabegerät) bzw. `memory` (in Erinnerungssequenzen); die Klangfärbung ergibt sich aus Sprecher und Cue.

## 4. Motiv „Not this one.“ auf Deutsch

Zitierte Aufnahmen (Notruf, Anrufbeantworter, Quizshow) bleiben im deutschen Text englisch: „Not this one.“. Wo eine Figur den Satz selbst spricht (Hunter, Ada, Choir), lautet die deutsche Fassung einheitlich **„Der nicht.“**

## 5. Untertitel-Konventionen

- Sprechername immer anzeigen, außer bei `inner`. VOX_TEO wird als **„Ada?“** angezeigt, bis CH04 die Quelle enthüllt (`flag.vox_source_revealed`); danach als **„VOX (Teo)“** (Sprecher-Register `Assets/_Project/Story/Content/speakers.tsv`).
- Geräusch-Untertitel (Closed Captions) in eckigen Klammern, mit Richtung, wenn diese spielrelevant ist: „[Footsteps — behind]“. Bei Phantomgeräuschen wird das Fragezeichen genutzt: „[Footsteps?]“. Captions lügen nie, aber sie wissen nicht mehr als Ada.
- Max. 2 Zeilen, max. 42 Zeichen pro Zeile, min. 1,2 s Standzeit, Lesegeschwindigkeit 17 Zeichen/s.
