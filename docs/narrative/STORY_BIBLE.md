# THE HOLLOW BELOW – Story Bible

**Status:** Kanonische Narrative-Referenz (Kanon laut ADR-020, angekündigt durch `lead-architecture`; ersetzt den Story-Rahmen GDD §3 v1.0)
**Owner:** `story-audio`
**Gültigkeit:** Bei Widerspruch zu Dialogskripten oder Dokumenten gilt dieses Dokument. Änderungen an Kanon-Fakten (Namen, Daten, Ablauf, Endbedingungen) nur über dieses Dokument; Änderungen am Rahmen (Akte, Enden, Gegnertypen) zusätzlich per Issue an den Lead.

> Sprachregelung: Design-Dokumentation auf Deutsch. Alle Ingame-Texte sind **zweisprachig (EN/DE)**; Englisch ist Quellsprache und Sprache der Sprachaufnahmen (PROJECT_BIBLE §6), Deutsch steht in denselben Dateien (`de:`-Zeilen bzw. `[de]`-Abschnitte). Format: `SCRIPT_FORMAT.md`.

---

## 1. Logline

Eine diskreditierte Forensik-Audioanalystin erhält einen Notruf aus einer versiegelten Forschungsanlage 600 Meter unter der Erde – gesprochen mit **ihrer eigenen Stimme**. Unten findet sie heraus, dass die Anlage ihre schlimmste Erinnerung als Bauplan benutzt hat, um Zeugen herzustellen – und dass elf Menschen inzwischen dieselbe falsche Erinnerung teilen wie sie.

## 2. Prämisse und Kernidee

Wahrnehmung ist keine Aufnahme, sondern eine Vorhersage. Das Gehirn hört, was es erwartet, und füllt Lücken mit Gewissheit.

Das Aldane-Institut wollte diese Lücke schließen: eine Maschine, die Erinnerungen **unverfälscht** ausliest – den perfekten Zeugen. Die Forschung scheiterte an einer Wahrheit, die niemand hören wollte: Es gibt unter dem Erinnern keine Originalaufnahme. Jedes Auslesen ist eine Rekonstruktion.

Der Auftraggeber war darüber nicht enttäuscht. Eine Maschine, die **überzeugende** Erinnerungen erzeugt, ist nützlicher als eine, die wahre ausliest.

Die Experimente haben deshalb nicht nur Erinnerungen verändert. Sie haben verändert,
1. **wer** die Probanden sind (elf Menschen teilen ein Ich-Fragment),
2. **was** in der Anlage wahrgenommen wird (eine gemeinsame Vorhersage, die für jeden Eintretenden zur Realität wird),
3. **was draußen geschehen ist** (drei Gerichtsurteile beruhen auf hergestellten Zeugenaussagen),
4. und **wer Ada Kessler ist** (die Gewissheit, für die sie sich seit Jahren bestraft, wurde ihr eingeschrieben).

### Thematische Leitsätze

- „Certainty is the loudest sound there is.“
- Hören ist ein Akt des Vertrauens. Das Spiel trainiert den Spieler, Geräuschen zu vertrauen – und bricht dieses Vertrauen kontrolliert.
- Schuld ist eine Erinnerung, die man immer wieder abspielt. Jede Wiedergabe verändert sie.
- Die Heilung falscher Gewissheit ist nicht Gewissheit, sondern ehrliches Zuhören.

### Abgrenzung gegen Genre-Klischees (bewusste Entscheidungen)

| Klischee | Unsere Entscheidung |
|---|---|
| „Der Protagonist war die ganze Zeit Proband / ist das Monster.“ | Ada war nie in der Anlage. Ihre Beteiligung war ein bezahlter Beratungsjob in der Stadt – banal, und gerade deshalb verstörend. |
| Böse KI / Bewusstsein in der Maschine | Kein KI-Antagonist. Die Maschine dekodiert und verstärkt nur, was Menschen vorhersagen. Alle „Stimmen“ stammen von Menschen. |
| Mutierte Biomonster | Die Kreaturen sind Menschen, deren Wahrnehmung um einen einzigen Sinn herum neu organisiert wurde. Körperliche Veränderung nur durch Verhalten, Selbstverletzung, Auszehrung. |
| Trauernder Milliardär will Tote zurückholen | Motiv der Leiterin ist moralisch nachvollziehbar (Justiz ohne Fehlurteile) und wird vom Auftraggeber pervertiert. |
| Eindeutiger Bösewicht am Ende | Das Finale ist ein Gespräch und eine Entscheidung, kein Bosskampf. |

---

## 3. Welt und Setting

### 3.1 Ort

- **Grube Kaltbrunn**: stillgelegtes Salzbergwerk in einer abgelegenen, bewaldeten Mittelgebirgsregion Nordeuropas (fiktiver Landkreis, nächste Stadt: **Velde**, 40 Autominuten). Das Fördergerüst steht auf einer Lichtung im Fichtenwald, erreichbar über einen verschneiten Forstweg. Salzabbau bis 2009 eingestellt.
- **Standort K / „The Hollow“**: Unterirdisches Labor des Aldane-Instituts zwischen −540 m und −620 m. Salz ist magnetisch, seismisch und akustisch extrem ruhig – ein realer Grund, hochempfindliche Hirnmessungen (MEG) dort durchzuführen. Das Personal nannte den Ort „the Hollow“.
- **Gegenwart der Handlung:** 18.–19. November 2026, eine Nacht.

### 3.2 Organisationen

| Name | Funktion |
|---|---|
| **Aldane Institute for Memory Research** | Gegründet 2014 von Dr. Henrike Saal. Öffentlich: Traumatherapie durch Gedächtnis-Rekonsolidierung. |
| **Programm QUIET ROOM** | Öffentliches Programm: Abschwächung traumatischer Erinnerungen während des Abrufs. |
| **Programm TESTAMENT** | Geheim. Ziel: unverfälschtes Auslesen von Zeugenerinnerungen („Witness Engine“). |
| **ARBITER** | Codename des staatlichen Auftraggebers (Sicherheitsbehörde, nie eindeutig benannt). Verbindungsperson: Edgar Dorn. |
| **Phase INSCRIPTION** | Geheim. Nach dem Scheitern des Auslesens: Einschreiben von Erinnerungen. |
| **Phase CHOIR** | Dauerhafte Kopplung von elf „Empfängern“, um eingeschriebene Erinnerungen zu stabilisieren. |

### 3.3 Technologie (glaubwürdig, aber fiktiv)

| Begriff | Beschreibung | Audio-Relevanz |
|---|---|---|
| **MEG-Kammern / Quiet Rooms** | Magnetisch und akustisch geschirmte Messräume. | Sichere Räume. Absolute Stille: Ada hört Herzschlag und Tinnitus. Speicherpunkte. |
| **Entrainment Array („the Hum“)** | In allen Räumen verbaute Wandler: hörbarer 40-Hz-Grundton plus fokussierter Ultraschall zur Neuromodulation. Koppelt jedes Gehirn im Feld langsam an den Choir. | Akustischer Antagonist. Tonhöhe, Schwebung und Präsenz erzählen den Zustand der Anlage. |
| **Quiet Cap (Dampener)** | Schutzheadset des Personals, schirmt Ultraschall ab. | Spieler-Ausrüstung (Vorschlag an gameplay-ai): senkt Kopplung, dämpft aber das gesamte Hörbild (Low-Pass, schlechtere Ortung). |
| **VOX** | Decoder für innere Sprache. Trainiert auf eine Referenzstimme: **KESSLER_A**. Jede dekodierte innere Stimme spricht deshalb mit Adas Stimme. | Lautsprecher, die „ausgeschaltet“ sind, sprechen. Der Notruf. |
| **Engram K-7** | Adas Erinnerung an den Orlik-Notruf, 2020 bei Aldane erfasst. Standard-Teststimulus für das Einschreiben. | Wiederkehrende Gedächtnissequenz, Leitmotiv „Not this one.“ |
| **Resonance Chamber** | Natürliche Salzkaverne auf −620 m, Zentrum des Choir. | Extremer Nachhall (RT60 > 8 s), Finale. |

### 3.4 Kopplung (Spielwelt-Regel)

Wer sich im Feld des Hum aufhält, wird schrittweise gekoppelt. Gekoppelte nehmen Vorhersagen des Choir wahr: Schritte, Stimmen, Gestalten, die nicht physisch da sind. Hohe Kopplung lässt den Choir auch durch die Augen und Ohren des Gekoppelten wahrnehmen.

Diese Regel ist die **diegetische Begründung** dafür, dass der Spieler Geräuschen nicht vertrauen kann. Phantomgeräusche sind keine Willkür, sondern Story.

---

## 4. Chronologie

| Datum | Ereignis |
|---|---|
| 2009 | Salzabbau Kaltbrunn eingestellt. |
| 2014 | Dr. Henrike Saal gründet das Aldane-Institut in Velde. |
| 2016 | Aldane pachtet Kaltbrunn als störungsarmes Labor. Ausbau Ebenen −1 bis −3. |
| **09.11.2017, 21:14** | Wohnungsbrand Lindenstraße 14, Velde. **Marta Seidel** (71) stirbt. In ihrem Notruf ist im Hintergrund eine Männerstimme: „Not this one. Not this one.“ |
| 2018 | Ada Kessler, Forensik-Audioanalystin beim Landeskriminalamt, identifiziert die Stimme als die des Vermieters **Pavel Orlik** (Räumungsstreit mit Seidel). Orlik wird wegen Brandstiftung mit Todesfolge verurteilt. |
| 2019 | Die Verteidigung identifiziert die Stimme als Fernsehton: Wiederholung der Quizshow *Doors of Fortune*, Kandidat wählt Türen. Wiederaufnahme beantragt. |
| 12/2019 | Orlik stirbt in Haft an Herzversagen, drei Wochen vor dem Freispruch. |
| 2020 | Freispruch posthum. Ada kündigt. Brandursache: defekte Heizdecke. |
| Herbst 2020 | Ada nimmt einen gut bezahlten Beratungsjob unter NDA an: „Auditory Reference Study“, neun Sitzungen im Aldane-Labor in Velde. Lesekorpus (ca. 54 h Sprache), Hörtests, zwei „Abrufsitzungen unter milder Neuromodulation“, in denen sie den Orlik-Notruf erinnert. Ergebnis: **VOX-Stimme KESSLER_A** und **Engram K-7**. In Sitzung 8 wird K-7 testweise zurückgeschrieben – mit erhöhter Gewissheit. Ada weiß davon nichts. |
| 2021 | ARBITER-Vertrag. Programm TESTAMENT startet in Kaltbrunn. Rekrutierung von Probanden mit außergewöhnlicher Wahrnehmung. |
| 2023 | Saal weist nach: Auslesen ist Rekonstruktion. TESTAMENT gilt intern als gescheitert. Dorn verlangt die Umwidmung: **INSCRIPTION**. K-7 wird elf Probanden eingeschrieben. |
| 2024 | Phase **CHOIR**: Dauerkopplung über das Entrainment Array. Drei ARBITER-Feldeinsätze: präparierte Zeugen in den Verfahren **Lindqvist, Arslan, Vogt**. Alle drei enden mit Verurteilungen. |
| 2025 | Zunehmende „Drift“: Probanden teilen Erinnerungen, die keiner von ihnen erlebt hat. Personal meldet Phantomgeräusche. Malik Osei dokumentiert Kopplung beim Personal. |
| **09.09.2026** | **„The Long Tone“**: Saal erhöht die Kopplung, um die Drift zu stabilisieren. Der Choir verschmilzt. Das ungeschützte Personal im Feld wird gekoppelt. Rasmus Tell wird zum Hunter. Osei stirbt beim Versuch, das Array abzuschalten. Mehrere Tote. Lotte Brenner überlebt in einem Quiet Room. Saal verbindet sich selbst mit dem Zentrum, um den Kollaps zu verhindern. |
| 10.09.2026 | ARBITER versiegelt den Schacht. Offizielle Version: Wassereinbruch, Betriebsunfall am Förderkorb, Stilllegung. ARBITER plant eine Bergung der Technik. |
| **17.11.2026, 23:52** | Ein Anruf aus der Anlage erreicht Adas Studio. Der Anrufbeantworter zeichnet ihn auf. Es ist ihre eigene Stimme. |
| **18.11.2026** | Spielbeginn. |

---

## 5. Figuren

### 5.1 Ada Kessler – Protagonistin

- **Alter:** 41. **Beruf heute:** Digitalisiert Archivbänder für einen Regionalsender in einem kleinen Studio in Velde. **Früher:** Forensik-Audioanalystin beim LKA, eine der besten Stimmvergleich-Expertinnen des Landes.
- **Körperliches Merkmal:** Tinnitus links (ca. 6 kHz) seit einem Knalltrauma im Dienst. Wird bei Stress, lauten Ereignissen und hoher Kopplung stärker (Audio-Mechanik).
- **Wunde:** Der Fall Orlik. Sie erinnert sich daran, sich **sicher** gewesen zu sein. Sie hat seitdem keine Stimme mehr vor Gericht identifiziert.
- **Motivation:** Der Anruf in ihrer Stimme kennt Details, die nur sie kennt („Du wusstest es auf der Treppe vor dem Gericht“). Er verspricht: „I'll play you what you heard.“ Sie muss wissen, was sie gehört hat – und wer mit ihrer Stimme spricht.
- **Bedürfnis (unbewusst):** Unsicherheit aushalten zu lernen, statt Gewissheit zu erzwingen oder sich für sie zu bestrafen.
- **Persönlichkeit:** Präzise, trocken, selbstironisch, verschlossen. Misstraut Menschen schneller als Messungen. Mitfühlend, aber unbeholfen darin.
- **Sprechweise (Signatur):** Sie **protokolliert Geräusche** halblaut wie in einem Gutachten: „Metal. Left. Two, three metres. Not a footstep.“ Kurze Sätze, Fachbegriffe (Transient, Noise Floor, Room Tone), zählt bei Angst. Humor als Selbstschutz.
- **Bogen:**
  1. Akt 1: Kontrolle durch Analyse. Ihre Geräusch-Labels sind zuverlässig und helfen dem Spieler.
  2. Akt 2: Ihre Labels beginnen falsch zu sein (Kopplung). Spieler und Ada lernen gleichzeitig, dass sie sich nicht trauen können.
  3. Akt 3: Sie erfährt, dass ihre Gewissheit im Fall Orlik eingeschrieben wurde. Sie muss entscheiden, was sie mit einer Wahrheit macht, die sie nicht beweisen kann.
- **Ausrüstung (diegetisch):** Feldrekorder (Aufnehmen, Abspielen, Spektrogramm), Taschenlampe, später Funkgerät und Quiet Cap.

### 5.2 Teodor „Teo“ Brask – THE LISTENER

- **Alter:** 29. Klavierstimmer mit absolutem Gehör. Proband 04 seit 2021. Freundlich, verspielt, erklärte Lotte Musik mit Kochrezepten.
- **Veränderung:** Seine Sehrinde wurde vom Choir als Hörverarbeitung „umgewidmet“. Funktional blind. Lebt ausschließlich in Klang. Hält beim Lauschen den Atem an. Dreht den Kopf in ruckartigen Mikroschritten.
- **Wahrheit:** **Teo ist der Anrufer.** Seine innere Stimme wird von VOX mit Adas Stimme ausgegeben. Durch K-7 „erinnert“ er sich, Ada zu sein. Im Choir gilt Ada als „die, die gehört hat“ – die Einzige, die ihnen sagen kann, was wirklich da ist.
- **Bedrohung:** Nicht böswillig. Er greift nach Geräuschquellen und hält sie an sein Ohr, „um das Herz zu hören“. Das ist tödlich.
- **Emotionaler Kern:** Er stimmt noch immer: summt Quinten, schlägt Schwebungen an Rohren. Seine Sprachnachrichten an Lotte vor dem Long Tone sind warm und komisch.
- **Story-Funktion:** Führer und Gefahr zugleich. Spricht über ausgeschaltete Lautsprecher mit Adas Stimme.

### 5.3 Ines Wahl – THE WATCHER

- **Alter:** 33. Ehemalige Videoüberwachungs-Operatorin in einer Verkehrsleitzentrale; konnte 40 Monitore gleichzeitig verfolgen. Probandin 07.
- **Veränderung:** Sie nimmt durch die Augen aller Gekoppelten wahr. Wird Ada angesehen oder sieht Ada sie an, weiß Ines, wo Ada ist. Bewegt sich durch Räume, auf die gerade keine Aufmerksamkeit gerichtet ist.
- **Verhalten:** Fast lautlos. Flüstert Kameranummern („Camera four. Camera four.“). Klickt leise mit der Zunge wie ein Auslöser.
- **Audio-Identität:** Ihre Nähe **verzerrt** die Umgebung: Room Tone sinkt in der Tonhöhe, Hallfahnen laufen rückwärts, Umgebungsgeräusche kommen verzögert. Der Raum wirkt „beobachtet“.
- **Emotionaler Kern:** Sie wollte nie wieder wegsehen müssen; in ihrem alten Job hatte sie einmal weggesehen, als ein Unfall passierte. Jetzt kann sie nicht mehr wegsehen.

### 5.4 Rasmus Tell – THE HUNTER

- **Alter:** 47. Sicherheitschef des Standorts. Nie Proband. Ehemaliger Polizist, loyal zu Saal, verachtete Dorn.
- **Veränderung:** Während des Long Tone ungeschützt im Feld. Hat die Angstvorhersagen aller Probanden **und** K-7 ohne Kontext aufgenommen. Er glaubt, ein Eindringling – „der Mann im Feuer“ – sei in der Anlage, und jagt jeden Unbekannten.
- **Signatur:** Prüft Türen und Körper und sagt: „Not this one.“ Aggressiver Atem, schwere Stiefel, **Schlüsselbund** (gut ortbar), Schlagstock schabt an Wänden, Schulterfunkgerät knistert. Sein Funk ist auf Kanal 2 – Adas Funkgerät empfängt ihn in Reichweite (diegetischer Näherungsindikator).
- **Emotionaler Kern:** Seine Notizen vor dem Long Tone zeigen einen Mann, der seine Leute schützen wollte. Im Choir schützt er noch immer – vor einem Feind, den es nie gab.

### 5.5 Dr. Henrike Saal – Leiterin

- **Alter:** 58. Neurowissenschaftlerin, Gründerin. Brillant, kontrolliert, warmherzig gegenüber Probanden, kalt gegenüber Geldgebern.
- **Motiv:** Ihre Schwester wurde 1994 überfallen; der Täter wurde freigesprochen, weil zwei Zeugenaussagen sich widersprachen. Saal wollte Erinnerung beweisbar machen.
- **Schuld:** Sie hat das Scheitern von TESTAMENT erkannt und INSCRIPTION trotzdem zugelassen („Wenn wir es nicht kontrollieren, tut es jemand anderes“). Sie hat Ada ohne Einwilligung beschrieben.
- **Gegenwart:** Im Zentrum der Resonance Chamber an das Array gekoppelt, hält den Choir seit 70 Tagen zusammen. Körperlich am Ende. Spricht ruhig, präzise, ohne Selbstmitleid.
- **Funktion im Finale:** Gesprächspartnerin der Entscheidung. Kein Bosskampf.

### 5.6 Dr. Malik Osei – Neuroakustik-Ingenieur

- **Alter:** 44. Baute das Entrainment Array und VOX. Humorvoll, gewissenhaft, schreibt E-Mails mit Fußnoten und Witzen.
- **Bogen (nur über Logs):** Stolz → Zweifel → Whistleblower. Sammelt Beweise gegen ARBITER, versteckt sie in der Anlage. Stirbt beim Long Tone am Array-Hauptschalter.
- **Emotionaler Kern:** Sprachnachrichten an seine Tochter **Efua** (9), die er nie abgeschickt hat. Er erklärt ihr Schall mit Badewannenwellen.
- **Story-Funktion:** Seine versteckten Beweise sind die **ARBITER-Evidence** (Endbedingung).

### 5.7 Lotte Brenner – Research Nurse (lebend)

- **Alter:** 36. Betreuerin der Probanden. Behandelte sie als Menschen, nicht als „Empfänger“. Las Teo abends vor.
- **Gegenwart:** Überlebt seit 70 Tagen in Quiet Room 2 mit Kantinenvorräten. Leicht gekoppelt, misstrauisch, erschöpft, galgenhumorig.
- **Funktion:** Ab Kapitel 3 lebende Stimme am Funkgerät. Führt Ada, erzählt von den Probanden, ist emotionaler Gegenpol.
- **Schicksal (fix):** In Kapitel 6 verlässt sie den Quiet Room, um ein Schleusentor für Ada zu öffnen. Sie wird vom Choir aufgenommen. Ab dann ist ihre Stimme Teil des Hum. Im Ende ROOM TONE kommt sie zurück.

### 5.8 Edgar Dorn – ARBITER-Verbindungsperson

- Nur über E-Mails, Vertragsanhänge, eine Telefonaufzeichnung. Nie wütend, immer höflich, bürokratisch. „We are not asking you to lie. We are asking you to be useful.“

### 5.9 Jens Hartung – Adas ehemaliger Kollege

- LKA-Ermittler, 50. Einziger Kontakt zur Außenwelt (Prolog per Telefon, Abstieg bis Funkloch). Glaubte Ada damals, hat sie danach nicht verteidigt. Schuldet ihr etwas und weiß es.

### 5.10 Pavel Orlik (†) und Hanna Orlik

- **Pavel:** Vermieter, schroff, nicht sympathisch, unschuldig. Starb in Haft.
- **Hanna:** Seine Tochter. Hat Ada einen Brief geschrieben, der ungeöffnet in Adas Studio liegt (Prolog, optional). Wird im Epilog aufgegriffen.

### 5.11 Weitere Probanden des Choir („The Eleven“)

Nur über Akten, Stimmen im Hum und Gedächtnisfragmente. Jeder hat eine Ein-Satz-Identität, damit der Choir aus Menschen besteht:

| Nr. | Name | Merkmal |
|---|---|---|
| 01 | Ruth Ambeck | Ehemalige Gerichtsstenografin, tippt mit den Fingern in die Luft. |
| 02 | Daniel Okafor | Sommelier, beschreibt Geräusche als Geschmack. |
| 03 | Sven Lahti | Taucher, hält den Atem an, bis er ohnmächtig wird. |
| 04 | **Teo Brask** | THE LISTENER. |
| 05 | Maren Fiedler | Synästhetin, sieht Töne als Farben. |
| 06 | Yusuf Demir | Simultandolmetscher, spricht Sätze anderer mit, bevor sie sie sagen. |
| 07 | **Ines Wahl** | THE WATCHER. |
| 08 | Clara Voss | Kinderbuchsprecherin, ihre Stimme ist im Hum am deutlichsten. |
| 09 | Ivo Marek | Uhrmacher, zählt Sekunden laut. |
| 10 | Agnieszka Rudnik | Nachtwächterin eines Museums. |
| 11 | Benedikt Haas | Jüngster (22), Musikstudent, Teos Freund. |

---

## 6. Struktur: Akte und Kapitel

Spielzeit-Ziel ca. 6–8 Stunden. Kapitel-IDs sind verbindlich für Skripte, Trigger und Dateinamen.

| ID | Kapitel | Ort (Level-Zuordnung, Abstimmung mit world-environment) | Kreatur-Einführung |
|---|---|---|---|
| CH00 | **Playback** | Adas Studio, Velde (Nacht) | – |
| CH01 | **Descent** | Wald am Fördergerüst, Schachthalle, Förderkorb (Landung Ebene −1, −540 m; Seil 600 m) | – |
| CH02 | **Room Tone** | Ebene −1: Empfang, Personalquartiere, Kantine | Listener |
| CH03 | **Quiet Rooms** | Ebene −2: Klinischer Flügel, Probandenzimmer, MEG-Kammern | Watcher |
| CH04 | **Corpus** | Ebene −3: Signal Lab (VOX, Array-Steuerung, Server) und **Forschungsarchiv** | – |
| CH05 | **Engram K-7** | Gedächtnissequenz (Brandwohnung 2017 / Labor 2020), Rückkehr Ebene −3 | – |
| CH06 | **The Galleries** | Ebene −4: **Wartungstunnel und Stromversorgung** (Kapitelbeginn), alte Stollen, Salzkavernen | Hunter |
| CH07 | **The Choir** | Ebene −5: Resonance Chamber | Alle |

Zonen- und Kapitel-IDs sind kanonisch in `Contracts.Ids` (`ZoneIds`, `ChapterIds`, ADR-020): `zone.z0_studio` (CH00), `zone.z1_headframe` (CH01, Wald + Fördergerüst + Förderkorb), `zone.z2_level1` (CH02), `zone.z3_clinical` (CH03), `zone.z4_signal_lab` (CH04, inkl. Archiv), `zone.z5_memory` (CH05), `zone.z6_galleries` (CH06, inkl. Wartungstunnel/Stromversorgung), `zone.z7_choir` (CH07). Akustische Unterbereiche (`audiozone.*`) vergibt world-environment; Zuordnung zu Raumklang in `Assets/_Project/Audio/Content/audio_zones.tsv`.
| EP | **Epilog** | je nach Ende | – |

### 6.1 Akt 1 – „What you heard“ (CH00–CH02)

**CH00 Playback.**
Adas Studio, 02:10 Uhr. Der Spieler lernt die Analyse-Mechanik am Arbeitsplatz: Anrufbeantworter abspielen, Spektrogramm, Stimme isolieren. Die Nachricht (Wortlaut siehe Dialogskript `ch00_playback`) ist Adas Stimme. Ada prüft auf Synthese-Artefakte und findet keine. Optional: Hannas ungeöffneter Brief (Flag `hanna_letter_opened`). Telefonat mit Jens: Kaltbrunn sei seit September versiegelt, „Betriebsunfall“, er rät ab. Ada fährt los.

*Beat-Ziel:* Unheimlichkeit durch das Vertrauteste – die eigene Stimme. Die Nachricht sagt: „You're already listening to this twice.“ (Ada hat sie gerade zum zweiten Mal abgespielt.)

**CH01 Descent.**
Ada parkt am Ende des Forstwegs und geht die letzten 800 m zu Fuß durch den verschneiten Fichtenwald: Funkverbindung zu Jens, Krähen, Schneelast, die von Ästen fällt, ein Hochsitz, ein Wildwechsel. Das Fördergerüst taucht als Silhouette zwischen den Stämmen auf (Tutorial: Bewegung, Taschenlampe, Rekorder). Zaun aufgeschnitten (nicht von Ada – Hinweis auf frühere Besucher: ARBITER-Erkundung). Der Code aus der Nachricht (4107) startet den Förderkorb. Abstieg 600 m: zentrale Audiosequenz (Seilgeräusche, Druck in den Ohren, Funkverbindung zu Jens bricht in Stufen ab). Bei −300 m hört der Spieler den Hum zum ersten Mal – als Schwebung zusammen mit Adas Tinnitus. Unten: Notbeleuchtung, Room Tone, Stille.

**CH02 Room Tone.**
Empfang, Personalquartiere, Kantine. Erste Dokumente (Hausregeln, Dienstpläne, Oseis Witze-E-Mails). Erste Phantomgeräusche, die sich als harmlos erweisen (Vertrauen aufbauen). Ein ausgeschalteter Wandlautsprecher sagt mit Adas Stimme: „You came.“ Erste Begegnung mit dem **Listener** in der Kantine: Ada lernt, dass Stille überlebt. Sie findet Teos Sprachnachrichten an Lotte (vor dem Long Tone). Kapitelende: Funkgerät aus einem Sicherheitsspind. Eine Frau antwortet: Lotte.

*Wendung 1 (Ende Akt 1):* Es gibt eine Überlebende – und sie sagt: „Don't trust anything that sounds like you.“

### 6.2 Akt 2 – „Who is speaking“ (CH03–CH05)

**CH03 Quiet Rooms.**
Klinischer Flügel. Lotte führt per Funk. Probandenzimmer mit Spuren von Menschen (Teos Stimmgabeln, Ines' mit Klebeband markierte Blickwinkel). Einführung des **Watcher**: Verzerrte Umgebung, Kameranummern im Flüstern. Ada erreicht Quiet Room 2 und trifft Lotte persönlich (einzige lebendige Begegnung von Angesicht zu Angesicht). Lotte erzählt, dass alle Probanden vom Feuer träumen und sich bei einem Pavel entschuldigen. Ada erhält die **Quiet Cap**.

*Wendung 2:* Die Probanden tragen Adas Erinnerung (noch ohne Erklärung, nur der Schock: „They all say sorry to a man named Pavel.“).

**CH04 Corpus.**
Signal Lab und **Forschungsarchiv** (Ebene −3). Das Archiv: Rollregale mit Probandenakten, Bandarchiv, ein Mikrofiche-Lesegerät; hier liegt Adas eigene Akte „REF-KESSLER-A“ mit der Einwilligung zu einer „Abrufstudie“ (Andeutung Wendung 6) und Oseis erste versteckte Beweise. Der VOX-Raum: Ada findet ihren eigenen Lesekorpus – 4.212 Dateien `KESSLER_A_read_*.wav`. Eine Wand aus ihrer Stimme (Audio-Set-Piece: Ada spielt Dateien ab, sie überlagern sich). VOX-Protokolle zeigen: Der Notruf war dekodierte innere Sprache von **Proband 04**. Ada spricht über ein Terminal direkt mit Teo – er antwortet mit ihrer Stimme (Dialogentscheidungen → `teo_trust`). Oseis versteckte Beweise beginnen (ARBITER-Evidence).

*Wendung 3:* Der Anrufer ist Teo, der Listener. Die Stimme ist Adas, weil sie die Referenz war.

**CH05 Engram K-7.**
Ada nutzt (oder wird von Teo durch) eine Abrufkabine geführt. Gedächtnissequenz: Sie steht in Marta Seidels brennender Wohnung, hört den Fernseher, hört „Not this one.“ – aber in der Sequenz ist der Fernseher nicht da, wo er sein sollte; die Stimme kommt aus dem Flur. (Die Erinnerung ist kontaminiert.) Zweite Gedächtnisebene: das Aldane-Labor 2020, Adas Sitzung. Sie hört Saal sagen: „Raise confidence on the K-7 trace. Let's see if it takes on the source.“ Rückkehr: Ada weiß, dass ihre Erinnerung erfasst und benutzt wurde – vermutet aber noch nicht, dass sie verändert wurde.
Ebenfalls: **Teos Klavier** – ein Abschnitt ohne Bild (schwarzer Schirm, nur Klang), in dem der Spieler sich in Teos Erinnerung an eine Kapelle orientiert, in der er ein Klavier stimmte. Spieler navigiert per Gehör.

*Wendung 4 (Mitte des Spiels):* K-7 = Adas Orlik-Erinnerung = Teststimulus für elf Menschen. Ab hier: Adas Geräusch-Labels sind teilweise falsch (Kopplung).

### 6.3 Akt 3 – „What is there“ (CH06–CH07)

**CH06 The Galleries.**
Kapitelbeginn in den **Wartungstunneln und der Stromversorgung** von Ebene −4: Dieselaggregat und Notstrom-Schaltwarte; Ada muss den Strom für die Wetterschleuse und den Personenaufzug zur Ebene −5 über zwei Unterverteilungen umlegen (Rätsel, Lärm lockt den Hunter). Danach alte Salzstollen. Einführung des **Hunter** (Rasmus Tell) mit „Not this one.“ Lange Verfolgungssequenzen. Funkgerät empfängt Tells Schulterfunk. Lotte verlässt den Quiet Room, um die Wetterschleuse zu öffnen; man hört über Funk, wie der Hum ihre Stimme übernimmt („Ada, it's fine, it's... we're fine.“ – Pluralwechsel). Ada findet Oseis Leiche am Notschalter und seine letzte Sprachnachricht an Efua. Dokumente zu den Verfahren Lindqvist, Arslan, Vogt.

*Wendung 5:* TESTAMENT war nie zum Auslesen da. ARBITER stellt Zeugen her. Drei Menschen sitzen deshalb in Haft.

**CH07 The Choir.**
Resonance Chamber. Elf Gestalten stehen still im Kreis, summen den 40-Hz-Ton. In der Mitte Saal, verkabelt. Gespräch (Kerndialog `ch07_saal`). Saal enthüllt:
- Auslesen ist unmöglich; INSCRIPTION war Dorns Bedingung.
- K-7 wurde 2020 auch in Ada zurückgeschrieben – mit erhöhter Gewissheit. Ada hört ihre echte Aussage von 2018 aus dem Archiv: „With reservations, I believe it is the defendant's voice.“ Sie war nie sicher.
- Wird der Hum abgeschaltet, kollabiert der Choir. Ob die Probanden das überleben, weiß niemand.

*Wendung 6 (verstörende Wahrheit):* Die Gewissheit, für die Ada sich sechs Jahre bestraft hat, wurde ihr eingeschrieben – von den Leuten, die sie als Bauplan für falsche Zeugen benutzt haben.

Danach Entscheidung (siehe Abschnitt 7).

---

## 7. Enden

### 7.1 Story-Variablen (verbindlich, Implementierung `NarrativeState`)

Stable IDs (ARCHITECTURE §5.4), Typ laut `IStoryState`: Flags (bool) und Counter (int).

| Variable | Typ | Quelle |
|---|---|---|
| `counter.evidence_arbiter` | 0–6 | Oseis versteckte Beweisstücke (Dokumente mit Tag `evidence`) |
| `counter.orlik_tapes` | 0–7 | Fragmente des Original-Notrufs (Sammelobjekte, CH02–CH06) |
| `flag.orlik_reconstructed` | bool | Alle 7 Fragmente am Signal-Lab-Terminal rekonstruiert |
| `counter.teo_trust` | 0–4 | Dialogentscheidungen mit Teo/VOX (CH02, CH04, CH06) |
| Kopplung | 0–1 | **Kein Story-Wert:** autoritativ bei gameplay-ai (`ICouplingState`, ADR-021). Story setzt je Kapitel einen Mindestwert (`SetStoryFloor`): CH00–CH02 0,0 · CH03 0,1 · CH04 0,2 · CH05 0,35 · CH06 0,45 · CH07 0,6. Schwellen: `CouplingThresholds` (Phantome ab 0,25, unzuverlässige Labels ab 0,5, Choir nimmt Spieler wahr ab 0,75). |
| `flag.hanna_letter_opened` | bool | Prolog |
| `flag.lotte_met` | bool | CH03 |
| `flag.vox_source_revealed` | bool | CH04 (Untertitel-Name „Ada?“ → „VOX (Teo)“) |
| `flag.final_cut_hum` / `flag.final_take_center` / `flag.final_tell_them` | bool | Entscheidung im Finale (genau eines wird gesetzt) |
| `flag.met_listener` / `flag.met_watcher` / `flag.met_hunter` | bool | Erste echte Begegnung (schaltet Phantom-Imitationen im Horror-Director frei) |
| `flag.has_radio` / `flag.has_quiet_cap` | bool | Funkgerät (CH02) bzw. Quiet Cap von Lotte (CH03; gehörte Malik Osei) erhalten |
| `flag.vox_heard` | bool | Erste VOX-Stimme aus einem toten Lautsprecher (CH02) |
| `flag.power_l4_restored` | bool | Strom Ebene −4 (CH06) |
| `flag.played.<sequenz>` | bool | Intern: Sequenz bereits gespielt (Story-Runtime) |

### 7.2 Endauflösung

```
if flag.final_take_center                -> CHOIR
if flag.final_tell_them                  -> ROOM_TONE   (nur wählbar, wenn flag.orlik_reconstructed && counter.teo_trust >= 2)
sonst (flag.final_cut_hum):
    if counter.evidence_arbiter >= 4     -> RECORD
    else                                 -> SILENCE
```
Implementiert in `Story/Domain/StoryState.cs` (`EndingResolver`) und identisch im Finalskript; ein Test hält beide synchron.

### 7.3 Die vier Enden

**SILENCE** – Ada schaltet den Hum ab. Der Ton fällt, Stille. Die elf Gestalten sinken zusammen. Teo flüstert ein letztes Mal mit ihrer Stimme durch einen Lautsprecher, der keinen Strom mehr hat. Ada steigt auf. Oben glaubt ihr niemand – ohne Beweise ist sie wieder die Analystin, die sich geirrt hat. Letzte Einstellung: ihr Studio, der Anrufbeantworter blinkt. Sie spielt ihn nicht ab. Nur ihr Tinnitus.

**RECORD** – Wie SILENCE, aber Ada bringt Oseis Beweise nach oben. Epilog als Audiocollage: Nachrichtenmeldungen, Wiederaufnahme der Verfahren Lindqvist, Arslan, Vogt. Ada sagt vor einem Ausschuss aus. Schlusssatz: „I don't know what I heard. That is what I am here to say.“

**CHOIR** – Ada nimmt Saals Platz im Zentrum ein. Die Probanden beruhigen sich. Sie wird die Referenz, die dem Choir sagt, was real ist. Der Hum wird harmonisch – ein Akkord statt eines Tons. Letzte Einstellung: Ein Anrufbeantworter in einem fremden Studio. Ein neuer Notruf, mit Adas Stimme. Der Kreis schließt sich.

**ROOM TONE** (wahres Ende) – Ada spielt den rekonstruierten Original-Notruf über VOX in den Choir. Elf Menschen hören zum ersten Mal, was wirklich auf der Aufnahme ist: einen Fernseher, eine Quizshow, eine alte Frau, die um Hilfe ruft. Kein Mann. Die geteilte Bedrohungsvorhersage löst sich. Tell lässt den Schlagstock fallen. Teo atmet aus. Lottes Stimme trennt sich aus dem Hum. Saal stirbt ruhig, als der Choir sie freigibt. Ada führt Teo und Lotte zum Förderkorb. Abschluss im Förderkorb: Stille, dann Room Tone – das Geräusch eines leeren Raums, der einfach nur leer ist.

### 7.4 Epilog-Modifikatoren

- `flag.hanna_letter_opened`: Im Epilog (RECORD, ROOM TONE) schreibt Ada Hanna zurück; ihr Brief ist die letzte Voiceover-Zeile (in RECORD nach der Ausschusszeile, endet mit „It wasn't him.“).
- `counter.evidence_arbiter >= 4` im Ende ROOM TONE: Nachrichten-Collage wie RECORD im Abspann.
- `flag.orlik_reconstructed` in SILENCE: Ada spielt im Studio die rekonstruierte Aufnahme ab statt des Anrufbeantworters.

---

## 8. Offenbarungskarte (Was weiß der Spieler wann?)

| Wissen | Erste Andeutung | Bestätigung |
|---|---|---|
| Notruf ist Adas Stimme | CH00 | CH04 (VOX-Korpus) |
| Es gibt Überlebende | CH02 (frische Konservendosen) | CH02 Ende (Lotte) |
| Probanden haben Adas Erinnerung | CH03 („sorry to Pavel“) | CH05 (K-7-Akte) |
| Teo ist der Anrufer | CH02 (Lautsprecher nach Listener-Begegnung) | CH04 (VOX-Log) |
| Phantomgeräusche entstehen durch Kopplung | CH02 (Oseis Mail über „ghost footsteps“) | CH04 (Array-Doku) |
| ARBITER stellt Zeugen her | CH03 (Dorns Mail „be useful“) | CH06 (Verfahrensakten) |
| Adas Gewissheit wurde eingeschrieben | CH05 (Saals Satz im Labor 2020) | CH07 (Archivaussage 2018) |

Regel: Jede große Wendung wird mindestens **zweimal vorher** angedeutet, damit sie verdient wirkt.

---

## 9. Erzählformen und ihr Einsatz

| Form | Einsatz | Regel |
|---|---|---|
| **Gesprochene Dialoge** | Ada ↔ Jens (Telefon), Ada ↔ Lotte (Funk/persönlich), Ada ↔ Teo (VOX), Ada ↔ Saal | Spielt weiter, Spieler bleibt steuerbar (außer Finale). |
| **Adas Selbstgespräche** | Geräusch-Protokoll, Reaktionen | Max. 1 Zeile pro 20 s ohne Trigger, nie über Kreaturgeräusche. |
| **Sprachnachrichten / Audiologs** | Teo, Osei, Saal, Tell, Lotte | Max. 60 s. Abspielbar beim Weitergehen. |
| **Forschungsberichte** | TESTAMENT, INSCRIPTION, CHOIR | Kurz (max. ca. 250 Wörter), mit Schwärzungen. |
| **E-Mails** | Personal, Dorn | Charakterstimme vor Information. |
| **Persönliche Notizen** | Haftnotizen, Tagebuch, Kritzeleien | 1–5 Sätze. |
| **Visuelle Hinweise** | Klebeband-Markierungen (Ines), Stimmgabeln (Teo), Strichlisten (Lotte) | In `LEVEL_NARRATIVE_BEATS.md` platziert, Umsetzung world-environment. |
| **Terminals** | Login, Postfach, Logs, VOX-Konsole, Rekonstruktion | Inhalte als Dokumente vom Typ `terminal`; Bedienung (Login, Aktionen) als Story-Events. Rätsel-Lösung liegt immer in der Welt. |
| **Erinnerungssequenzen** | K-7 Brandwohnung, Labor 2020, Teos Kapelle | Spielbar, nicht Cutscene. |
| **Traumartige Ereignisse** | Kopplungs-Ereignisse: Räume wiederholen sich, Kantine voller Stimmen | Ausgelöst über Kopplungsschwellen. |

Grundsatz: **Kein Dokument erklärt, was der Spieler selbst hören kann.** Text ergänzt den Klang, ersetzt ihn nicht.

---

## 10. Motive und Leitmotive

| Motiv | Bedeutung | Einsatz |
|---|---|---|
| **„Not this one.“** | Falsche Gewissheit, die Quizshow, die Schuld | Notruf, K-7, Hunter, Finale |
| **40-Hz-Hum** | Der Choir, Kopplung | Durchgehend; Tonhöhe/Schwebung erzählen den Zustand |
| **Quinten / Stimmgabel** | Teo, Wahrheit als Stimmung, nicht als Beweis | Listener-Audio, Musikthema |
| **Quizshow-Jingle *Doors of Fortune*** (4 Töne) | Der Ursprung der falschen Erinnerung | Musikalisches Hauptmotiv, verlangsamt/verstimmt |
| **Anrufbeantworter-Piepton** | Beginn und Ende | CH00, Enden SILENCE und CHOIR |
| **Room Tone** | Ein leerer Raum, der nur leer ist | Titel CH02, Ende ROOM TONE |
| **Tinnitus** | Adas Körper, die eine Konstante | Quiet Rooms, Stress |

---

## 11. Ton und Grenzen

- Psychologischer Horror: Bedrohung entsteht aus Unsicherheit, nicht aus Gore. Gewalt wird überwiegend akustisch erzählt.
- Keine Darstellung von Gewalt an Kindern. Efua tritt nie auf: Sie ist Adressatin von Oseis Nachrichten; eine Kinderzeichnung von ihr liegt in seinem Büro (`doc.ch04_efua_drawing`).
- Suizid wird nicht thematisiert (Orlik stirbt an Herzversagen).
- Respektvoller Umgang mit Schwerhörigkeit/Tinnitus und Blindheit: Teos Blindheit ist Folge eines Eingriffs, nicht Monstrosität; seine Würde bleibt erhalten.

---

## 12. Kanonische Texte (wörtlich verbindlich)

Diese Texte werden in mehreren Kapiteln, Dokumenten und Audiodateien zitiert. Sie dürfen nur hier geändert werden.

### 12.1 Notruf Marta Seidel, 09.11.2017, 21:13:40–21:15:02

Original-Mitschnitt der lokalen Aufzeichnung des Disponenten (vollständig). Die vor Gericht verwendete Hauptaufzeichnung hatte an der markierten Stelle einen Codec-Aussetzer; im Prozessprotokoll steht dort „[unintelligible] …vision“.

```
DISPATCHER: Emergency services, what's the address?
MARTA:      Lindenstrasse fourteen, second floor. There's smoke, it's — it's in the bedroom. I think it's the blanket.
DISPATCHER: Can you leave the flat?
MARTA:      The door is warm. I don't want to open — is it right to open it?
DISPATCHER: Don't open it. Go to a window. Is anyone else with you?
MARTA:      No. No, I'm alone. [DROPOUT START] Only the television. [DROPOUT END]
TV_CONTESTANT (background, faint): Not this one. Not this one.
TV_HOST (background):              Not that one? Well, the audience seems to think—  [studio laughter]
MARTA:      (coughing) I'm sorry, I can't— it's very loud.
DISPATCHER: The fire service is two minutes away, Marta. Stay on the line with me.
MARTA:      I'm sorry. I'm so sorry about the noise.
```

Die sieben Orlik-Fragmente (Sammelobjekte `pickup.orlik_tape_1..7`, Zähler `counter.orlik_tapes`) stammen aus dieser lokalen Aufzeichnung, die Aldane für K-7 beschafft hatte. Erst die Rekonstruktion macht „Only the television.“ hörbar.

### 12.2 Der Notruf an Ada, 17.11.2026, 23:52 (VOX, Adas Stimme)

```
Ada. It's me. (pause) It's Ada.
You're already listening to this twice. You always listen twice.
It wasn't him. You knew on the courthouse stairs. You counted the steps, and you said "eighty", and you went in and said it anyway.
Kaltbrunn. The lift. Four. One. Zero. Seven.
Come down, and I'll play you what you heard.
(long pause, room tone)
Not this one. Not this one.
```

Wichtig: Ada erinnert sich, auf der Treppe **sicher** gewesen zu sein. Das „eighty“ (achtzig Prozent) ist für sie ein Fehler des Anrufers. Tatsächlich ist es die **unveränderte** Version ihrer Erinnerung, die Teo über K-7 trägt (erfasst vor dem Zurückschreiben). Erste Saat der Wendung 6.

### 12.3 Adas Gerichtsaussage, 2018 (Archiv)

> „With reservations, I believe it is the defendant's voice. I would put it no higher than probable.“

Adas heutige Erinnerung an dieselbe Aussage: „It is the defendant's voice.“

### 12.4 Labor 2020, Sitzung 8 (Gedächtnissequenz CH05)

```
SAAL: Raise confidence on the K-7 trace. Let's see if it takes on the source.
OSEI: Henrike, she didn't consent to a write.
SAAL: She consented to a recall study. Recall is a write, Malik. Every time.
```

### 12.5 Adas Regel

Notiz an ihrem Monitor seit 2020: **„Never 100.“**
