# THE HOLLOW BELOW – Leveldesign und Environmental Storytelling

**Owner:** world-environment · **Kanon:** ADR-020, `STORY_BIBLE.md` §3/§6, `LEVEL_NARRATIVE_BEATS.md` (story-audio) · **Datenquelle:** `Resources/World/FacilityLayout.json`
**Status:** Greybox-Planung. Alle Räume existieren als Daten und als generierbare `GB_`-Szenen; **keine** Fläche ist fertige Grafik.

> Narrative Fakten (Figuren, Zeitachse, Dokument-IDs) gehören story-audio. Dieses Dokument legt fest, **wo** und **wie** die Umgebung sie erzählt. Mit *Vorschlag* markierte Details (z. B. Zimmerbelegungen, die nicht im Manifest stehen) sind Angebote an story-audio und werden bei Abweichung angepasst.

Karten (generiert, Tooltips mit IDs): [maps/](maps/) – Ebene −1 bis −5, Oberfläche, Studio, Erinnerungsräume.

---

## 1. Grundsätze

1. **Ein realer Ort.** Kaltbrunn ist ein stillgelegtes Salzbergwerk mit nachgerüstetem Forschungslabor. Zwei Bauschichten sind überall lesbar: Bergbau (1920er–2009: Stahl, Holzverzug, Grubenausbau, Salz) und Aldane-Ausbau (2014–2026: Trockenbau, Glas, geschirmte Kammern, Kabelpritschen). Kein Raum ist nur „Level“.
2. **Ursache vor Wirkung.** Jede Spur hat eine erkennbare Ursache und Richtung: Schleifspuren zeigen zur Flucht, Kratzer sitzen auf der Innenseite verschlossener Türen, umgestoßene Stühle kippen weg vom Auslöser.
3. **Die Akustik ist das Thema.** Das Spiel handelt vom Hören. Räume werden nach ihrem Klang gebaut: hallende Salzkavernen, tote MEG-Kammern, brummende Serverhallen, dämpfende Teppiche in den Quartieren. Material = Klang = Spielmechanik (Schritte, Listener).
4. **Menschen vor Monstern.** Die Gegner (Listener, Watcher, Hunter) sind gekoppelte Menschen. Ihre Räume erzählen, wer sie waren, bevor der Spieler ihnen begegnet.
5. **Blut sparsam und begründet.** Blut nur an Orten körperlicher Gewalt oder Verletzung (Oseis Leiche, Behandlungsraum, Hunter-Strecke). Die meisten Spuren sind leise: Notizen, Tonbänder, Ordnung, die abrupt endet.
6. **Dunkelheit muss räumlich lesbar sein.** Jeder dunkle Raum hat mindestens eine schwache, ortsfeste Orientierungsquelle (Notlicht, Statusanzeige, Reflexion im Salz), damit der Spieler Raumform und Ausgänge erahnt.

## 2. Struktur und Fortschritt

| Zone (Kanon-ID) | Kapitel | Bereiche aus dem Welt-Auftrag | Ruheraum / Speichern |
|---|---|---|---|
| `zone.z0_studio` | CH00 | – (Prolog außerhalb der Anlage) | Studio-Regie |
| `zone.z1_headframe` | CH01 | 1 Wald und Zugang | Wachhäuschen |
| `zone.z2_level1` | CH02 | 2 Sicherheitsschleuse, 3 Empfang/Verwaltung, 5 Unterkünfte | Sicherheitsspinde |
| `zone.z3_clinical` | CH03 | 4 Medizinische Station, 7 Biologisches Labor, 8 Archiv (Akten), 2 Klinikschleuse | Quiet Room 1 und 2 |
| `zone.z4_signal_lab` | CH04 | 6 Forschung, 8 Archiv (Korpus), 11 Hochsicherheit (INSCRIPTION) | Oseis Büro |
| `zone.z5_memory` | CH05 | – (Erinnerungsräume) | – |
| `zone.z6_galleries` | CH06 | 9 Technische Versorgung, 10 Wartungstunnel/Stollen, 11 Sicherheitsposten | Wetterschleuse |
| `zone.z7_choir` | CH07 | 12 Tiefster Forschungsbereich | VOX-Relaisstation |

Kritischer Pfad (vom Progressions-Solver geprüft, Test `ShippedLayout_CriticalPathDependenciesHold`):

1. **Studio:** Nachricht analysieren → `flag.message_analyzed` → Fahrt nach Kaltbrunn (Szenenübergang, kein Zurück).
2. **Oberfläche:** Forstweg → aufgeschnittener Zaun → Zechenplatz → Schachthalle → Förderkorb (Code 4107 aus der Nachricht).
3. **Ebene −1:** Füllort → Sicherheitsschleuse → Empfang (Terminal gesperrt) → Quartier 01 (Hausregeln, Passwort-Hinweis) → Empfangsterminal (`flag.reception_terminal_unlocked`) → Kantine (Listener-Begegnung, `flag.canteen_listener_survived`) → Sicherheitsspinde (Funkgerät, Lotte) → Treppenschacht.
4. **Ebene −2:** Klinikschleuse (Pegelrätsel) → Schwesternstation → Probandenflur (Watcher) → Quiet Room 1 → Quiet Room 2 (Lotte, Quiet Cap) → Diensttreppe.
5. **Ebene −3:** Lobby → VOX-Labor (Quelle SUBJ_04) und Oseis Büro (Zugangskarte INSCRIPTION) in beliebiger Reihenfolge → Hochsicherheitsschleuse → Serverhalle → Abrufkabine → **Erinnerung** (Brandwohnung → Labor 2020 → Kapelle) → zurück in die Kabine → Blindschacht.
6. **Ebene −4:** Wetterschleuse → Nordstrecke → Umspannwerk (Hauptstrom) und Array-Hauptschalter (Oseis Leiche) in beliebiger Reihenfolge → Förderhalle (Verfolgung) → Abstiegsrampe (kein Zurück).
7. **Ebene −5:** Rampenfuß → Resonance Chamber → Zentrum (Finale).

Alternative Wege und Abkürzungen: Kaue ↔ Schachthalle (Oberfläche); Behandlungsraum ↔ Probandenzimmer S07 (Ebene −2); VOX-Labor ↔ Korpus-Archiv, Oseis Büro ↔ Array-Steuerung (Ebene −3); Alte Strecke → Querschlag → Solebecken → Förderhalle als zweite Route um die Nordstrecke (Ebene −4). Jede Zone außer Prolog und Finale hat mindestens zwei Zugänge (Test).

## 3. Spannungskurve

```
Intensität                                                       ██ CH07
  │                                         ▄▄ Hunter-Jagd     ████
  │                   ▄ Watcher            ████               █████
  │        ▄ Listener ██ Beobachtung   ▄  █████  Osei        ██████
  │ ▁ Studio ▂ Abstieg ██ ▁ QR2 Lotte ▁▂██ ▁ Erinnerung ▁▂▄██ ▁▂███████
  └────────────────────────────────────────────────────────────────────►
   CH00     CH01      CH02    CH03         CH04    CH05      CH06   CH07
```

- Auf jede Spitze folgt ein Ruheraum mit warmem, stabilem Licht und hörbarer **Stille** (Quiet Rooms sind die einzigen Orte ohne Hum).
- Schockmomente höchstens alle 10 Minuten, immer mit Vorlauf (Geräusch → Erwartung → Auflösung oder Verweigerung).
- Ab CH05 sind Adas Geräusch-Labels teilweise falsch (Kopplung). Die Umgebung unterstützt das mit **Raum-Wiederholungen**: Details aus der Brandwohnung (Fernsehrauschen, Flurlicht) tauchen in Ebene −4 an falschen Orten wieder auf.

---

## 4. Zone z0_studio – Adas Studio, Velde (CH00)

**Funktion:** Vertrautheit, Tutorial der Analyse-Mechanik, Unheimlichkeit durch die eigene Stimme. Kein Gegner.

| Raum | Environmental Storytelling |
|---|---|
| Treppenhaus Altbau | Zeitschalterlicht (90 s) – erstes Spiel mit Dunkelheit in sicherer Umgebung. Briefkästen, einer überquellend (Ada leert ihren nicht). Kinderwagen des Nachbarn, Streusalz-Spuren vom Schneeregen draußen. |
| Studio-Regie | Arbeitsplatz einer Audio-Forensikerin: zwei Monitore mit Spektrogramm, Studiomonitore auf Stativen, Kopfhörer am Haken, Anrufbeantworter mit blinkender LED. Pinnwand: Zeitungsausschnitt Orlik-Freispruch (`doc_ch00_clipping_acquittal`), Haftnotiz „Never 100.“ am Monitorrand (`doc_ch00_note_never_100`). Akustikschaum, an einer Stelle abgerissen und nie repariert. Kaffeebecher-Ringe, Kabel ordentlich gebündelt – Ordnung als Selbstschutz. |
| Sprecherkabine | Mikrofon mit Poppschutz, Notenpult mit Leseproben. Spiegelt die spätere VOX-Lesekabine in Ebene −3 (gleicher Stuhl, gleiche Lampe – Wiedererkennungsmoment in CH04). |
| Küchenzeile | Hannas ungeöffneter Brief (`doc_ch00_hanna_letter`) unter einer Obstschale; Straßenlaterne durch das Fenster. Spüle mit einem Teller – Ada lebt allein. |

## 5. Zone z1_headframe – Wald, Fördergerüst, Schachthalle (CH01)

**Funktion:** Einsamkeit, Kälte, Schwelle. Der Spieler soll sich klein fühlen unter dem Stahlgerüst. Kein Gegner, aber Hinweise auf frühere Besucher (ARBITER).

| Raum | Environmental Storytelling |
|---|---|
| Forstweg | Adas Auto mit laufendem Scheibenwischer, Schneeregen auf nassem Asphalt, Fichten-Mischwald. Funk mit Jens (`trigger.surface_arrival`). Frische Reifenspuren eines schweren Geländewagens enden an einem Wendehammer – jemand war vor Kurzem hier. |
| Zaun | Maschendraht mit Stacheldrahtkrone, sauber aufgeschnitten (Bolzenschneider, Schnittkanten blank, nicht verrostet). Fremde Stiefelabdrücke im Matsch, Profil militärisch (`trigger.surface_fence`). Verbeultes Schild „Grube Kaltbrunn – Betreten verboten“, darüber neues Siegel. |
| Wachhäuschen (Ruheraum) | Ölradiator kalt, Thermoskanne, Logbuch der Bewachung mit letztem Eintrag 12.11. (`doc_ch01_guard_log`). Monitore aus. Licht nur durch das verschmutzte Fenster – Mond und Flutlicht vom Gerüst. |
| Zechenplatz | Fördergerüst (Stahlfachwerk, ~40 m) mit einem einzigen Flutlicht; Seilscheiben stehen still. Gestapelte Grubenholz-Paletten, ein Salzhaufen unter Plane (letzte Förderung 2009). Container mit Aldane-Logo – das Labor zog in ein totes Bergwerk. |
| Schachthalle | Förderkorb hinter Schachttor, Bedienpult mit Zifferneingabe (`trigger.lift_panel`), ARBITER-Siegel und „Site sealed by order“ (`doc_ch01_seal_notice`). Seiltrommel-Geräusch, Kondenswasser an Stahlträgern, ausgeschlagene Gummimatten. |
| Lampenstube und Kaue | Echtes Bergbaudetail: Kleiderkörbe an Ketten unter der Decke, Lampenregal mit Ladeplätzen (drei Lampen fehlen – wer ist noch unten?), Aldane-Spinde nachgerüstet daneben. Alternative Route zur Schachthalle. |

**Abstieg (Set-Piece, Förderkorb):** 600 m Seilfahrt, spielbar stehend. Die Welt liefert: Korbinneres (Gitter, Haltestange, Notruftelefon), vorbeiziehende Füllort-Öffnungen alter Sohlen als Lichtstreifen, Wasserfahnen an der Schachtwand. Trigger `lift_descent_start` (Schachthalle) und `lift_arrival` (Füllort −540); `lift_depth_300` wird von der Korbfahrt-Sequenz ausgelöst, nicht von einem Volumen.

## 6. Zone z2_level1 – Ebene −1, −540 m (CH02)

**Funktion:** Room Tone. Vertrauen aufbauen (harmlose Phantomgeräusche), dann der erste Gegner: Lernen, dass Stille überlebt.

| Raum | Environmental Storytelling |
|---|---|
| Füllort −540 | Rohe Salzwände, weiß verputzt bis 2 m Höhe, darüber grau. Rote Notbeleuchtung. Ein Gepäckwagen mit drei Koffern, beschriftet für eine Abreise im September – nie abgeholt. |
| Sicherheitsschleuse | Drehkreuze mit Badge-Lesern (eines verbogen, als hätte jemand mit Gewalt hindurchgewollt – in Richtung *hinaus*). Rote Blitzleuchte (photosensitiv-sicher). Röntgengerät für Taschen, Ablageschalen mit vergessenen Schlüsselbunden. |
| Sicherheitsspinde (Ruheraum) | Stahlspinde mit Namensschildern, einer aufgebrochen. Funkgerät im Ladegerät (`trigger.l1_security_locker`). Batterielaterne. Lotte war hier: frische Kerze, Kreidepfeil an der Wand. |
| Empfang | Lichtdecke mit verschmutzten Diffusoren (Kunsttageslicht unter Tage), Besucherbuch aufgeschlagen, Terminal (`term_ch02_reception`), Postablage mit Mikrokassette (`orlik_tape_2`). Grünpflanzen vertrocknet bis auf eine Kunstpflanze – die einzige „gesunde“ Pflanze ist falsch. |
| Verwaltung | Dienstpläne an der Wand (`doc_ch02_duty_roster`), Schichten ab Anfang September durchgestrichen, ab einem Tag nur noch ein Name pro Schicht. Kopierer mit Papierstau, halbe Seite eines Evakuierungsplans. |
| Flur A | Getränkeautomat, der anspringt (`trigger.l1_corridor_vending`, harmlos – Ada protokolliert korrekt). Wandlautsprecher, ausgeschaltet, Kabel lose – er spricht mit Adas Stimme (`trigger.l1_corridor_speaker`). Teppichboden dämpft Schritte: hier ist Schleichen leicht; in der Kantine (Fliesen) nicht. |
| Quartier 01 (Malik, *Vorschlag*) | Hausregeln an der Pinnwand (`doc_ch02_house_rules`, Regel 7 mit Passwort-Hinweis), drei Monitore, Energy-Drink-Pyramide. Kritischer Raum (Passwort). |
| Quartier 03 (Lotte) | Ordentlich, Wolldecke, Notizbuch mit Strichlisten. Teos Sprachnachrichten auf einem Diktiergerät (`ch02_log_teo_recipe`, `ch02_log_teo_fifths`). Warmes Licht: jemand hat hier noch gelebt. |
| Quartier 06 (Osei) | Fotos von Efua, Werkzeugkoffer, ausgedruckte E-Mail über „ghost steps“ (`doc_ch02_osei_email_ghost_steps`). Lötkolben noch eingesteckt. |
| Quartier 08 (Tell, *Vorschlag*) | Militärisch gefaltete Decke, Schlüsselbund-Haken leer, an der Wand eine Liste mit Kamera-Nummern. Vorausdeutung auf den Hunter (Schlüsselrasseln, Funkknacken). |
| Weitere Quartiere (02, 04, 05, 07) | Je eine Person, je ein unterbrochener Alltag: Wäsche auf dem Heizkörper, ein angefangenes Puzzle, ein Handy am Ladekabel mit 47 verpassten Anrufen. Drei Zimmer bieten Verstecke (Schrank, unter dem Bett). |
| Waschraum | Spiegel mit Klebeband überklebt (Ines' Methode, siehe Ebene −2) – erster Hinweis, dass Sehen hier gefährlich wurde. Tropfender Hahn als Geräuschquelle. |
| Kantine (Listener) | Fliesenboden: jedes Geräusch hallt. Tabletts auf Tischen, Essen seit Wochen verdorben, Stühle umgestoßen weg vom Ausgabetresen. Diktiergerät mit `orlik_tape_1`. Der Listener steht still zwischen den Tischen (`trigger.l1_canteen_listener`). Sichtachsen: lange Tischreihen, Deckung durch Ausgabetresen und Säulen. |
| Küche | **Frische** Konservendosen auf einer Arbeitsfläche, sauberer Löffel (`trigger.l1_kitchen_cans`) – Überlebende. Großküchentechnik aus Edelstahl, Gasherd abgedreht. |
| Kühlraum | Versteck; Kühlaggregat aus, Geruchsquelle (verdorbene Ware) als akustische und visuelle Kulisse (Fliegen-Partikel). |
| Treppenschacht | Notausgangsgrün, Stahltreppe mit Zwischenpodest, Salzausblühungen an der Schachtwand. |

## 7. Zone z3_clinical – Ebene −2, −560 m (CH03)

**Funktion:** Klinische Kälte, Beobachtetwerden (Watcher), dann Erlösung durch Stille (Quiet Rooms, Lotte). Sichtachsen sind das zentrale Gestaltungsmittel.

| Raum | Environmental Storytelling |
|---|---|
| Klinikschleuse | Öffnet nur bei Pegel < 30 dB (Gameplay). Die Welt zeigt das: Pegelanzeige über der Tür (VU-Balken), Schild „Bitte Ruhe – Messbetrieb“, Gummidichtungen. Rotes Licht bis zur Öffnung. |
| Schwesternstation | Terminal (`term_ch03_nurse_station`), Probandenliste (`doc_ch03_subject_roster`), Lottes Strichliste (`doc_ch03_lotte_tally`). Medikamentenwagen, Infusionsständer, ein umgestürzter Rollstuhl mit Schleifspur in Richtung Probandenflur. |
| Probandenflur | Lang, gerade, Nachtlicht in Fußhöhe: ideale Watcher-Sichtachse. Türfenster aus Drahtglas zu jedem Zimmer – der Spieler sieht in Räume und wird aus ihnen gesehen. |
| S02 (*Vorschlag* Versteck) | Oseis Beweise hinter dem Lüftungsgitter (`doc_ch03_evidence_consent_forms`); Schraubenkopf blank, alle anderen lackiert. |
| S04 (Teo) | Stimmgabeln nach Frequenz sortiert, Kassettenrekorder, Notiz (`doc_ch03_teo_room_note`, `ch03_log_teo_last`). Fernseher mit Rauschen (einziges Licht im Zimmer). |
| S07 (Ines) | Klebeband-Markierungen am Boden: Blickwinkel von der Tür, vom Fenster, vom Kameradom (`doc_ch03_ines_observation_log`). Spiegel abgedeckt. Verbindungstür zum Behandlungsraum (alternative Route). |
| S11 (Benedikt) | Walkman mit `orlik_tape_3`, Bett gemacht, Schuhe parallel. |
| Übrige Zimmer | Elf Zimmer, elf Empfänger. Jedes Bett hat Fixiergurte (nie benutzt, noch in Folie), jedes Zimmer dieselbe Zeichnung an der Wand: eine brennende Wohnung (Vorausdeutung K-7). Variation über persönliche Gegenstände, Lage der Decke, Schuhe. |
| Observationsraum (Watcher) | Monitorwand mit Kameranummern; ein Monitor zeigt Ada (`trigger.l2_observation_watcher`). Einweg-Fenster zu Quiet Room 1. Stuhl gegen die Tür gerückt – jemand wollte hier nicht gestört werden. |
| Quiet Room 1 und 2 (Ruheräume) | MEG-Kammern: geschirmte Wände (Mu-Metall-Paneele), Doppeltüren wie Tresore, MEG-Helm über einem Liegestuhl. **Absolute Stille**, warmes Licht. In QR2 Lotte (`trigger.l2_quiet_room_2`), Schlafsack, Vorräte, Quiet Cap. |
| Behandlungsraum | Abrufstuhl mit Kopfstütze und Kopfhörern, Abrufprotokoll-USB (`orlik_tape_4`). Hier ist Blut begründet: abgerissener Zugang, Pflaster auf dem Boden. |
| Patientenakten | Hängeregistratur, Grüne Leselampe. Akten nach Probandennummer, Lücke bei S04 (Teos Akte fehlt – sie liegt in Ebene −3). |
| Probenlabor (Biologie) | Bereich 7 des Auftrags, kanonkonform als Probenlabor der Gedächtnisforschung: Zentrifugen, Blut- und Liquorproben je Proband, Pharmakologie der Rekonsolidierung (Propranolol-Kartons). UV-Entkeimung. Probenständer umgekippt, Etiketten mit S01–S11. *Vorschlag an story-audio:* Dokument mit Dosierungsprotokoll. |
| Tiefkühllager −80 °C | Versteck. Ohne Hauptstrom rote Alarm-LEDs: die Proben tauen seit September – Kondenswasser auf dem Boden. |
| Diensttreppe | Stahltreppe, Kabelpritschen an der Wand, Beschilderung „Signal Lab −3“. |

**Watcher-Design:** Die Raumfolge Flur → Observation → Quiet Rooms ist eine Kette von Blickachsen. Verstecke liegen außerhalb der Fensterlinien (S02, S04, S06, S08, S10). Drahtglasfenster sind Sicht-, nicht Schallhindernisse.

## 8. Zone z4_signal_lab – Ebene −3, −575 m (CH04)

**Funktion:** Erkenntnis. Kaum Gegnerdruck, dafür das Set-Piece „Wand aus Stimmen“. Der Sperrbereich INSCRIPTION ist der Hochsicherheitsbereich des Auftrags.

| Raum | Environmental Storytelling |
|---|---|
| Lobby | Glas, Edelstahl, Logo „Aldane Institute – Signal Lab“. Lottes Funk bricht ab (Funkstille auf L3). |
| Laborachse | Bewegungsmelder schalten Deckenfelder nacheinander – auch vor dem Spieler, als ginge jemand voraus (Licht-Inszenierung `motion_sequence`). |
| VOX-Labor | Lesekabine (Spiegel der Studio-Kabine aus CH00), VOX-Konsole (`term_ch04_vox_console`, `trigger.l3_vox_console`, `trigger.l3_vox_talk`). Lautsprecher in jeder Ecke – alle mit Adas Stimme. |
| Korpus-Archiv | 4.212 Dateien `KESSLER_A_read_*`: Regale mit Festplatten, beschriftet mit Lesedatum; Ausdrucke von Wellenformen an der Wand (`trigger.l3_corpus_archive`, Set-Piece `sp_ch04_wall_of_voices`). |
| Oseis Büro (Ruheraum) | Sprachnachrichten an Efua, Array-Spezifikation (`doc_ch04_array_spec`), Schublade mit ARBITER-Vertragsanhang (`doc_ch04_evidence_contract_annex`), Zugangskarte INSCRIPTION. USV-gestützte Monitore geben Licht. Pfeife, die er pfiff (`ch04_log_osei_whistle`) – ein Kinderspielzeug auf dem Tisch. |
| Array-Steuerung | Großbildschirm mit der Wellenform des Hum, Saals Notiz (`doc_ch04_saal_note_long_tone`), Rekonstruktions-Terminal (`term_ch04_reconstruction`). Licht schwebt langsam mit dem Hum (sicher für Photosensitive). |
| Hochsicherheitsschleuse | Zwei Türen, Kartenleser, Flutlicht in Blickrichtung Tür. Schild ARBITER / INSCRIPTION. |
| Serverhalle | Rack-Reihen, Kaltgang, Lüfterrauschen als Deckgeräusch. Rack 9 offen (`doc_ch04_evidence_inscription_protocol`), Festplatte mit `orlik_tape_5`. |
| Abrufkabine | Klinischer Stuhl unter einer Haube, Drucker (`doc_ch05_k7_stimulus_sheet` nach Rückkehr). Übergang in die Erinnerung (`trigger.l3_recall_booth`). |
| Blindschacht-Station | Korb des Blindschachts zur Ebene −4, Grubentelefon, Seilfahrtordnung von 1987. |

## 9. Zone z5_memory – Erinnerungsräume (CH05)

**Funktion:** Kontaminierte Erinnerung. Die Räume sind **fast richtig**: Proportionen 5–10 % falsch, Dinge an falschen Orten (der Fernseher steht nicht, wo die Stimme herkommt). Keine Kollision mit Logik der Anlage.

| Raum | Gestaltung |
|---|---|
| Lindenstraße 14, Flur | Rauch in Kopfhöhe, Feuerschein unter der Tür, die Stimme „Not this one.“ kommt aus dem Flur (`trigger.mem_fire_hallway`). Tapete wiederholt sich sichtbar (Kachelmuster zu klein – Gedächtnis-Artefakt). |
| Wohnzimmer | Fernseher an falscher Wand, Notruf live (`trigger.mem_fire_enter`). Möbel 2017, ohne Details (Erinnerung speichert Funktion, nicht Textur). |
| Aldane-Labor 2020 | Zu sauber, zu hell; Ada im Stuhl, Saal und Osei hinter Glas (`trigger.mem_lab_enter`). Dasselbe Labor wie der Behandlungsraum in Ebene −2 – sechs Jahre jünger. |
| Teos Kapelle | Kein Bild (schwarzer Schirm). Geometrie existiert für Akustik und Kollision: Kirchenbänke, Klavier, Nachhall (`sp_ch05_chapel_blind`). Gestaltung erfolgt über Material-Akustik, nicht Optik. |

## 10. Zone z6_galleries – Ebene −4, −600 m (CH06)

**Funktion:** Flucht. Lange, gekrümmte Salzstrecken, Verfolgung durch den Hunter, die Technik der Anlage (Bereich 9) und alte Bergbaustrecken (Bereich 10).

| Raum | Environmental Storytelling |
|---|---|
| Blindschacht-Füllort | Grubenlichterketten, Wettertür in Sicht. |
| Wetterschleuse (Ruheraum) | Zwei schwere Wettertüren, dazwischen ein stiller Raum (Druckausgleich). Lotte öffnet sie aus der Ferne (`trigger.l4_weather_lock`). Batterielaterne, Notvorräte. |
| Nordstrecke | Gekrümmte Salzstrecke, Firste 4 m, Lichterketten mit Ausfällen. Fahrdraht-Schienen am Boden. Hunter-Einführung (`trigger.l4_hunter_intro`): Schlüsselrasseln, Funkknacken, „Not this one.“ |
| Sicherheitsposten | Tells Notizen (`doc_ch06_tell_notes`), Kamera-Terminal (`term_ch06_security_post`), Funkgerät-Speicher mit `orlik_tape_6`. Lottes Stimme kippt über Funk in den Plural (`trigger.l4_lotte_coupled`). |
| Umspannwerk und Hauptlüfter | Bereich 9: Transformatoren hinter Gitter, Hauptgrubenlüfter (3 m Rotor) als Lärmquelle, die Schritte maskiert. Hier wird der Hauptstrom wiederhergestellt (`grid.lab_main`): Ebenen −1 bis −3 wechseln aus der Ferne in Normalbeleuchtung (siehe §12). Teo spricht über Grubenlautsprecher (`trigger.l4_teo_guides`). |
| Array-Hauptschalter | Oseis Leiche am Notschalter, Hand am Hebel, Blut an der Schaltschrankkante (begründet: Sturz). Letzte Nachricht (`ch06_log_osei_last`). Lichtbögen aus dem beschädigten Schrank. |
| Förderhalle | 10 m hoch, Bandanlage, Bunkertrichter, Laufstege: Bühne der Verfolgung (`trigger.l4_chase_start`, Set-Piece `sp_ch06_conveyor_chase`). Mehrere Ebenen, Unterkriechen der Bänder als Fluchtweg. |
| Salzkaverne mit Solebecken | Bereich 10: Abbaukammer mit spiegelndem Solebecken, Salzkristalle glitzern im Taschenlampenlicht. Kassette im Salzwasser (`orlik_tape_7`). Zweiter Zugang zur Förderhalle. |
| Alte Strecke, Querschlag | Bergbau der 1920er: Holzausbau, Grubenbahngleise, Wettertüren aus Holz, Kreidemarkierungen von Steigern. Schmal, niedrig, Versteckmöglichkeiten in Nischen. Alternative Route. |
| Wasserhaltung | Pumpenkammer, Sumpfwasser, laufende Pumpe als Geräuschquelle. Ressourcen (Batterien in einem Werkzeugspind). |
| Abstiegsrampe | Breite Fahrrampe mit Zwischenpodest; der Choir wird hörbar. Point of no Return. |

## 11. Zone z7_choir – Ebene −5, −620 m (CH07)

**Funktion:** Finale. Die Resonance Chamber ist eine natürliche Salzkaverne (RT60 > 8 s). Die Umgebung ist ruhig, groß und unmöglich zu überblicken.

| Raum | Gestaltung |
|---|---|
| Rampenfuß | Übergang Ausbau → Fels. Kabelbündel führen in die Kaverne. Lottes Stimme im Choir (`trigger.l5_approach`). |
| Resonance Chamber | 34 × 60 m, Firste 30 m, Salzwände mit Kristallflächen. Wandler-Arrays auf Stativen im Halbkreis. Pulsierendes, kaltes Licht im Takt des Herzschlag-Audios. |
| Zentrum | Elf Gestalten im Kreis, Saal verkabelt in der Mitte (`trigger.l5_center`). Licht ohne erkennbare Quelle, Schatten fallen falsch. |
| VOX-Relaisstation (Ruheraum) | Letzter Speicherpunkt vor der Entscheidung. Monitore zeigen die elf Kanäle. |

---

## 12. Licht und Atmosphäre je Zustand

| Zustand | Ebenen | Wirkung |
|---|---|---|
| Hauptnetz aus (Start) | −1 bis −3 | Notbeleuchtung: rote Leuchten, grüne Fluchtwegzeichen, Batterielaternen der Überlebenden, USV-Monitore. Taschenlampe trägt das Bild. |
| Hauptnetz an (nach Umspannwerk −4) | −1 bis −3 | Zunächst nur hörbar (Lüftungen springen an, Lautsprecher knacken). Wer über den Blindschacht zurückkehrt, findet Normalbeleuchtung: vertraute Räume wirken im kalten Vollicht fremd. Ebene −4 bleibt beim Grubennetz. |
| Grubennetz | −4 | Lichterketten mit Ausfällen, einzelne Natriumdampfstrahler in Hallen. |
| Array | −5 | Pulsierendes Licht synchron zum Hum; Abschaltung nur im Ende `cut_hum`. |

Regeln (mit rendering-performance abgestimmt über ARCHITECTURE §10.8):
- Echtzeitlichter im Sichtfeld ≤ 16, schattenwerfend ≤ 2 (Taschenlampe immer); Raumlichter sind gebacken/gemischt, flackernde Lichter werfen keine Echtzeitschatten.
- Flackern nur über `FaultyLight`/`FlickerDriver`; mit `a11y.reduce_flashing` keine Wechsel schneller als 1,5 Vollausschläge pro Sekunde, keine Dunkelphasen < 0,6 s (Domain-Tests).
- Nasse, reflektierende Böden: Füllorte, Kühlräume (Kondenswasser), Solebecken. Leichter Bodennebel: Kantine (Küchendunst), Förderhalle (Salzstaub), Resonance Chamber.
- Licht durch verschmutzte Fenster: Wachhäuschen, Kaue (Oberlichter), Studio-Küche (Straßenlaterne).

## 13. Horror-Gestaltung je Gegner

| Gegner | Zone | Raumregeln |
|---|---|---|
| Listener (Teo) | z2 | Reagiert auf Geräusch. Räume mit unterschiedlichen Bodenmaterialien (Teppich ↔ Fliese ↔ Gitterrost) machen Lautstärke zur Routenentscheidung. Kantine: offene Fläche mit wenigen Deckungen, Ausgänge an beiden Enden. |
| Watcher (Ines) | z3 | Reagiert auf Sicht. Lange Sichtachsen, Drahtglas, Monitore. Verstecke außerhalb der Blicklinien, Spiegel abgedeckt (Ines' Methode als Spieler-Hinweis). |
| Hunter (Tell) | z6 | Verfolgt. Schleifen (Nordstrecke – Alte Strecke – Solebecken – Förderhalle) ermöglichen Abhängen; Engstellen (Querschlag, Bänder) verlangsamen den Hunter stärker als den Spieler (Gameplay-Abstimmung). |

Gegner-Spawnmarker (`spawn.*`, Typ `enemy`) liegen in `FacilityLayout.json`; Verhalten, Routen und Anzahl gehören gameplay-ai.
