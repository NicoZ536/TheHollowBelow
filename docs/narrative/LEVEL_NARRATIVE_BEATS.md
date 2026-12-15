# Level Narrative Beats – Inhaltsmanifest

Owner: `story-audio`. Verbindliche Zuordnung von Story-Beats, Triggern, Sequenzen, Dokumenten, Sammelobjekten und
Audio-Set-Pieces zu Orten. Kanon: `STORY_BIBLE.md`.

- **world-environment** platziert Orte, Trigger-Volumes (`StoryTriggerActivated` mit den `trigger.*`-IDs unten), Dokument-Props
  (öffentliche Komponente `DocumentPickup`, `docs/systems/story.md`) und Audio-Zonen (`AudioZoneVolume`, `docs/systems/audio.md`).
- **gameplay-ai** liefert Interaktionen (`InteractionPerformed`), Gegner und reagiert auf `StoryFlagChanged`.
- **story-audio** liefert Inhalte und Story-Events zu jeder ID.

Zonen: kanonisch `Contracts.Ids.ZoneIds` (`zone.z0_studio` … `zone.z7_choir`), Kapitel `ChapterIds` (Story publiziert `ChapterChanged`).
ID-Konventionen: Trigger `trigger.<level>_<name>` (Vorschlag, Vergabe durch world), Dokumente `doc.<kapitel>_<name>`,
Sequenzen `seq.<kapitel>_<name>`, Sammelobjekte `pickup.<name>`, Beats `beat.<kapitel>_<name>`, Ortsschlüssel `<level>_<raum>`
(Platzierungshinweis, keine Stable ID). Level-Schlüssel: `studio` (Velde), `forest`/`surface` (Wald, Fördergerüst), `lift`,
`l1` (−540 m Personal), `l2` (−560 m Klinik), `l3` (−575 m Signal Lab + Archiv), `l4` (−600 m Wartung/Strom + Stollen),
`l5` (−620 m Resonance Chamber), `mem` (Erinnerungsräume).

Story-Beats (für `StoryBeatReached`, Autosave, Musik): `beat.ch00_message`, `beat.ch01_descent`, `beat.ch02_listener`,
`beat.ch02_lotte_radio`, `beat.ch03_meet_lotte`, `beat.ch04_corpus`, `beat.ch04_vox_source`, `beat.ch05_k7`, `beat.ch06_power_restored`,
`beat.ch06_hunter`, `beat.ch06_lotte_lost`, `beat.ch07_choir`, `beat.ch07_choice`, `beat.ending_silence`, `beat.ending_record`,
`beat.ending_choir`, `beat.ending_room_tone`.

---

## CH00 – Playback (`STUDIO`)

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 1 | Ada kommt nachts ins Studio, Anrufbeantworter blinkt | `trigger.studio_enter` | Seq `seq.ch00_arrival` |
| 2 | Erste Wiedergabe der Nachricht | `trigger.studio_answering_machine` | Seq `seq.ch00_message` (Kanal `log`) |
| 3 | Analyse am Arbeitsplatz (Spektrogramm, Tutorial Rekorder-Analyse) | `trigger.studio_workstation` | Seq `seq.ch00_analysis`, `seq.ch00_message_second_play` |
| 4 | Optional: Hannas ungeöffneter Brief | `trigger.studio_letter` | Dok `doc.ch00_hanna_letter`, setzt `flag.hanna_letter_opened` |
| 5 | Telefonat mit Jens | `trigger.studio_call_jens` | Seq `seq.ch00_jens_call` |
| 6 | Optional: Zeitungsausschnitt Orlik-Freispruch an der Pinnwand | – | Dok `doc.ch00_clipping_acquittal` |
| 7 | Optional: Adas eigene Notiz „Never 100.“ am Monitor | – | Dok `doc.ch00_note_never_100` |

Audio-Set-Piece: `sp_ch00_message` – Anrufbeantworter-Wiedergabe über Studiomonitore, danach Wiedergabe isoliert im Kopfhörer (Wechsel 3D → 2D).

## CH01 – Descent (`forest`, `surface`, `lift`)

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 0 | Ende des Forstwegs, Auto, 800 m Fußweg durch verschneiten Fichtenwald (Tutorial Bewegung/Lampe/Rekorder). Hochsitz mit Schmierheft eines Jägers | `trigger.forest_car` | Seq `seq.ch01_forest_walk` (Kanal `radio`, Jens am Telefon), Dok `doc.ch01_hunter_seat_notebook` |
| 0b | Krähen fliegen auf; Fördergerüst als Silhouette zwischen Stämmen | `trigger.forest_clearing` | Seq `seq.ch01_headframe_sighted`, Set-Piece `sp_ch01_forest` |
| 1 | Ankunft Zaun, Schneeregen, Funk mit Jens | `trigger.surface_arrival` | Seq `seq.ch01_arrival_jens` (Kanal `radio`) |
| 2 | Aufgeschnittener Zaun, fremde Stiefelspuren | `trigger.surface_fence` | Seq `seq.ch01_fence` |
| 3 | Schachthalle: Warnschild „Site sealed by order“, ARBITER-Siegel | – | Dok `doc.ch01_seal_notice` |
| 4 | Wachhäuschen: Logbuch der Bewachung, letzter Eintrag 12.11. | – | Dok `doc.ch01_guard_log` |
| 5 | Förderkorb-Bedienpult, Code 4107 | `trigger.lift_panel` | Seq `seq.ch01_lift_code` |
| 6 | Abstieg 600 m (spielbar: stehen, umsehen, Funk bricht ab) | `trigger.lift_descent_start` | Seq `seq.ch01_descent` (Funkabbruch in Stufen), Musik `silence` |
| 7 | −300 m: erster Hum + Tinnitus-Schwebung | `trigger.lift_depth_300` | Seq `seq.ch01_first_hum` |
| 8 | Ankunft, Gitter öffnet sich, Room Tone | `trigger.lift_arrival` | Seq `seq.ch01_arrival_bottom` |

Audio-Set-Piece: `sp_ch01_descent` – Seilsingen, Druck (Low-Pass-Fahrt + Ohrendruck-Effekt), Funk-Degradation, Hum-Einblendung bei −300 m.

## CH02 – Room Tone (`L1`)

Orte: `l1_lift_landing`, `l1_reception`, `l1_corridor_a`, `l1_staff_quarters` (Räume 01–08), `l1_canteen`, `l1_kitchen`, `l1_security_locker`, `l1_stairwell`.

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 1 | Empfang, Besucherbuch, Terminal | `trigger.l1_reception` | Seq `seq.ch02_reception`, Terminal `doc.ch02_reception_terminal` |
| 2 | Erstes Phantomgeräusch (harmlos: Getränkeautomat kühlt an) | `trigger.l1_corridor_vending` | Seq `seq.ch02_vending_label` (Ada protokolliert korrekt) |
| 3 | Personalquartiere: Oseis Zimmer (06), Teos Sprachnachrichten in Lottes Zimmer (03) | – | Dok `doc.ch02_osei_email_ghost_steps`, `doc.ch02_house_rules`, `doc.ch02_duty_roster`; Logs `seq.ch02_log_teo_recipe`, `seq.ch02_log_teo_fifths` |
| 4 | Frische Konservendosen in der Küche (Überlebende!) | `trigger.l1_kitchen_cans` | Seq `seq.ch02_kitchen_cans` |
| 5 | Lautsprecher (aus) spricht mit Adas Stimme | `trigger.l1_corridor_speaker` | Seq `seq.ch02_first_vox` (Kanal `pa`) |
| 6 | **Listener-Einführung** in der Kantine (Lehrmoment: Stille) | `trigger.l1_canteen_listener` | Seq `seq.ch02_listener_intro` (Ada flüstert nur), Musik `threat` → `silence` |
| 7 | Nach der Begegnung: Lautsprecher, Entscheidung | `trigger.l1_canteen_exit` | Seq `seq.ch02_canteen_speaker` (CHOICE → `counter.teo_trust`) |
| 8 | Sicherheitsspind: Funkgerät, Lotte antwortet | `trigger.l1_security_locker` | Seq `seq.ch02_radio_lotte` |
| Samml. | Orlik-Fragment 1 (Kantine, Diktiergerät), Fragment 2 (Empfang, Postablage) | – | `pickup.orlik_tape_1`, `pickup.orlik_tape_2` |

Rätsel: Empfangsterminal. Login-Hinweis steht auf `doc.ch02_house_rules` (Regel 7: „Reception PC: user *frontdesk*, password is the site's lift code reversed. Yes, Malik, we know.“ → `7014`).

## CH03 – Quiet Rooms (`L2`)

Orte: `l2_airlock`, `l2_nurse_station`, `l2_subject_wing` (Zimmer S01–S11), `l2_observation`, `l2_quiet_room_1`, `l2_quiet_room_2`, `l2_treatment`, `l2_records`.

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 1 | Lotte führt per Funk durch die Schleuse | `trigger.l2_airlock` | Seq `seq.ch03_airlock_lotte` |
| 2 | Schwesternstation: Probandenakten, Terminal | `trigger.l2_nurse_station` | Terminal `doc.ch03_nurse_station_terminal`, Dok `doc.ch03_subject_roster`, `doc.ch03_lotte_tally` |
| 3 | Zimmer S04 (Teo): Stimmgabeln, Kassettenrekorder | – | Dok `doc.ch03_teo_room_note`, Log `seq.ch03_log_teo_last` |
| 4 | Zimmer S07 (Ines): Klebeband-Markierungen am Boden (Blickwinkel) | – | Dok `doc.ch03_ines_observation_log` |
| 5 | **Watcher-Einführung** im Observationsraum (Monitore zeigen Ada) – **Benchmark-Startpunkt BM-07 (QA #60)** | `trigger.l2_observation_watcher` | Seq `seq.ch03_watcher_intro`, Musik `suspense` |
| 6 | Quiet Room 1: absolute Stille, Tinnitus | `trigger.l2_quiet_room_1` | Seq `seq.ch03_quiet_room_silence` |
| 7 | Quiet Room 2: Lotte persönlich | `trigger.l2_quiet_room_2` | Seq `seq.ch03_meet_lotte` (setzt `flag.lotte_met`), Erhalt Quiet Cap |
| 8 | Dorns E-Mail auf Saals Tablet | – | Dok `doc.ch03_dorn_be_useful` |
| Samml. | Orlik-Fragment 3 (S11, Benedikts Walkman), 4 (Behandlungsraum) | – | `pickup.orlik_tape_3`, `pickup.orlik_tape_4` |
| Evidence | E1: Oseis Versteck hinter Lüftungsgitter in S02 | – | `doc.ch03_evidence_consent_forms` (Tag `evidence`) |

Die Sequenzen `seq.ch03_airlock_retry` und `seq.ch03_airlock_open` startet das Rätsel-Ergebnis (gameplay-ai `PuzzleSolved("puzzle.z3_airlock")` → open; Fehlversuch über Trigger `trigger.l2_airlock_failed` → retry).
Rätsel: Schleuse öffnet nur, wenn der Spieler 6 s lang kein `NoiseEvent` über 1,5 m Radius erzeugt (Atem/Schritte kontrollieren; Gameplay gameplay-ai, Pegel = Summe der `NoiseEvent`-Radien des Spielers im Schleusenraum, ausgewertet durch ein Story-Event).

## CH04 – Corpus (`l3`: Signal Lab und Forschungsarchiv)

Orte: `l3_lobby`, `l3_research_archive` (Rollregale, Bandarchiv, Mikrofiche-Leser), `l3_vox_lab`, `l3_corpus_archive`, `l3_array_control`, `l3_server_hall`, `l3_osei_office`, `l3_recall_booth`.

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 1 | Signal Lab Lobby, Lotte warnt vor Funkstille auf L3 | `trigger.l3_lobby` | Seq `seq.ch04_lobby_lotte` |
| 1b | **Forschungsarchiv**: Rollregale per Handkurbel (laut! Listener-Risiko), Adas Akte „REF-KESSLER-A“ mit Einwilligung zur „Abrufstudie“, Bandarchiv | `trigger.l3_research_archive` | Seq `seq.ch04_archive_own_file`, Dok `doc.ch04_ref_kessler_file`, `doc.ch04_archive_index` |
| 2 | Korpus-Archiv: 4.212 Dateien `KESSLER_A_read_*` | `trigger.l3_corpus_archive` | Seq `seq.ch04_corpus_reveal`, Set-Piece `sp_ch04_wall_of_voices` |
| 3 | VOX-Konsole: Log zeigt Quelle „SUBJ_04“ | `trigger.l3_vox_console` | Terminal `doc.ch04_vox_console_terminal`, setzt `flag.vox_source_revealed` |
| 4 | Gespräch mit Teo über VOX (Entscheidungen) | `trigger.l3_vox_talk` | Seq `seq.ch04_teo_talk` (CHOICE → `counter.teo_trust`) |
| 5 | Oseis Büro: Sprachnachrichten an Efua, Array-Doku | – | Logs `seq.ch04_log_osei_efua_1`, `seq.ch04_log_osei_whistle`; Dok `doc.ch04_array_spec`, `doc.ch04_osei_email_drift` |
| 6 | Array-Steuerung: Hum sichtbar als Wellenform, Saals Notiz | – | Dok `doc.ch04_saal_note_long_tone` |
| 7 | Rekonstruktions-Terminal (Orlik-Fragmente) | `trigger.l3_reconstruction` | Terminal `doc.ch04_reconstruction_terminal`, setzt `flag.orlik_reconstructed` wenn `counter.orlik_tapes >= 7` (auch später nutzbar) |
| 8 | Abrufkabine, Übergang zu CH05 | `trigger.l3_recall_booth` | Seq `seq.ch04_recall_booth` |
| Samml. | Orlik-Fragment 5 (Serverhalle) | – | `pickup.orlik_tape_5` |
| Evidence | E2: ARBITER-Vertragsanhang (Oseis Schublade), E3: INSCRIPTION-Protokoll (Serverhalle, Rack 9) | – | `doc.ch04_evidence_contract_annex`, `doc.ch04_evidence_inscription_protocol` |

## CH05 – Engram K-7 (`MEM`, `L3`)

Orte: `mem_lindenstrasse_14` (Brandwohnung 2017), `mem_aldane_lab_2020`, `mem_chapel` (Teos Kapelle, ohne Bild).

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 1 | Brandwohnung: Notruf live, Fernseher, „Not this one.“ aus dem Flur | `trigger.mem_fire_enter` | Seq `seq.ch05_fire_call` (Kanal `memory`, MARTA/DISPATCHER/TV), `seq.ch05_fire_ada` |
| 2 | Die Stimme wandert (kontaminierte Erinnerung) | `trigger.mem_fire_hallway` | Seq `seq.ch05_fire_hallway` |
| 3 | Labor 2020: Ada im Stuhl, Saal und Osei hinter Glas | `trigger.mem_lab_enter` | Seq `seq.ch05_lab_2020` (enthält „Raise confidence on the K-7 trace.“) |
| 4 | Teos Kapelle: schwarzer Bildschirm, Navigation nach Gehör zum Klavier | `trigger.mem_chapel_enter` | Seq `seq.ch05_chapel_teo`, Set-Piece `sp_ch05_chapel_blind` |
| 5 | Rückkehr in die Abrufkabine | `trigger.l3_recall_return` | Seq `seq.ch05_return` |
| Dok | K-7-Stimulusakte (nach Rückkehr im Booth-Drucker) | – | `doc.ch05_k7_stimulus_sheet` |

## CH06 – The Galleries (`l4`: Wartungstunnel, Stromversorgung, Stollen)

Orte: `l4_maintenance_tunnel`, `l4_generator_hall` (Dieselaggregat), `l4_switch_room` (Notstrom-Schaltwarte), `l4_substation_a`, `l4_substation_b`, `l4_weather_lock`, `l4_gallery_north`, `l4_conveyor_hall`, `l4_security_post`, `l4_brine_pool`, `l4_array_breaker`, `l4_descent_ramp`.

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 0 | Wartungstunnel: Kabeltrassen, Tropfwasser, Lüfterschächte; Lotte lotst per Funk | `trigger.l4_maintenance_entry` | Seq `seq.ch06_maintenance_lotte`, Dok `doc.ch06_maintenance_log` |
| 0b | Stromversorgung: Diesel anwerfen (laut, lockt den Hunter), zwei Unterverteilungen umlegen, Schaltwarte quittieren | `trigger.l4_generator_start`, `trigger.l4_switch_room` | Seq `seq.ch06_generator_start`, `seq.ch06_power_restored` (setzt `flag.power_l4_restored`, `BEAT beat.ch06_power_restored`); Strom über `IPowerGridService` durch world (Grid `grid.l4_main`) |
| 1 | Wetterschleuse klemmt, Lotte will helfen | `trigger.l4_weather_lock` | Seq `seq.ch06_lotte_leaves` |
| 2 | **Hunter-Einführung**: Schlüssel, Funkknacken, „Not this one.“ | `trigger.l4_hunter_intro` | Seq `seq.ch06_hunter_intro`, Barks `seq.bark_hunter_<search|alert|chase|lost>_NN` (Pool-Metadaten `@pool`), Musik `threat` → `chase` |
| 3 | Sicherheitsposten: Tells Notizen, Kamera-Terminal | – | Terminal `doc.ch06_security_post_terminal`, Dok `doc.ch06_tell_notes`, Log `seq.ch06_log_tell_last_shift` |
| 4 | Lotte im Hum (Funk, Pluralwechsel) | `trigger.l4_lotte_coupled` | Seq `seq.ch06_lotte_coupled` |
| 5 | Array-Hauptschalter: Oseis Leiche, letzte Nachricht | `trigger.l4_array_breaker` | Log `seq.ch06_log_osei_last`, Seq `seq.ch06_osei_body` |
| 6 | Teo begleitet Ada ein Stück (Stimme über Grubenlautsprecher, Entscheidung) | `trigger.l4_teo_guides` | Seq `seq.ch06_teo_guides` (CHOICE → `counter.teo_trust`) |
| 7 | Verfolgung Förderhalle → Abstiegsrampe | `trigger.l4_chase_start` | Musik `chase`, Set-Piece `sp_ch06_conveyor_chase` |
| Samml. | Orlik-Fragmente 6 (Sicherheitsposten), 7 (Solebecken) | – | `pickup.orlik_tape_6`, `pickup.orlik_tape_7` |
| Evidence | E4: Fallakte Lindqvist, E5: Fallakte Arslan, E6: Dorn-Telefonmitschnitt (Fallakte Vogt) | – | `doc.ch06_evidence_case_lindqvist`, `doc.ch06_evidence_case_arslan`, Log `seq.ch06_log_evidence_dorn_call` + `doc.ch06_evidence_case_vogt` |

Hinweis: E6 zählt einmal (Dokument), das Telefon-Log ist Zusatzinhalt.

Wetterschleuse und Personenaufzug zu Ebene −5 funktionieren erst mit `flag.power_l4_restored` (world reagiert auf `StoryFlagChanged`).

## CH07 – The Choir (`L5`)

Orte: `l5_ramp_bottom`, `l5_resonance_chamber`, `l5_center`, `l5_vox_relay`.

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 1 | Abstieg, Choir hörbar, Lottes Stimme darin | `trigger.l5_approach` | Seq `seq.ch07_approach`, Musik `climax` (zurückhaltend) |
| 2 | Kreis der Elf, Saal im Zentrum | `trigger.l5_center` | Seq `seq.ch07_saal` (Kerndialog, Kanal `world`, nicht unterbrechbar) |
| 3 | Archivaussage 2018 | in `seq.ch07_saal` | Seq `seq.ch07_archive_testimony` (Kanal `log`) |
| 4 | Entscheidung | in `seq.ch07_saal` | Seq `seq.ch07_choice` (CHOICE: `flag.final_cut_hum`, `flag.final_take_center`, `flag.final_tell_them` nur bei Bedingung) |
| 5 | Enden | – | Seq `seq.end_silence`, `seq.end_record`, `seq.end_choir`, `seq.end_room_tone` |
| 6 | Epilog-Modifikatoren | – | Seq `seq.ep_hanna_reply`, `seq.ep_news_collage`, `seq.ep_studio_reconstruction` |

Die Option „tell them“ wird nur angeboten, wenn `flag.orlik_reconstructed` und `counter.teo_trust >= 2` (Bedingungsprüfung via `IF` vor dem CHOICE-Block, zwei Varianten des Blocks).

---

## Sammelobjekte – Übersicht

| ID | Kapitel | Ort | Form |
|---|---|---|---|
| `pickup.orlik_tape_1` | CH02 | `l1_canteen` | Diktiergerät |
| `pickup.orlik_tape_2` | CH02 | `l1_reception` | Postfach, Mikrokassette |
| `pickup.orlik_tape_3` | CH03 | `l2_subject_wing` S11 | Walkman |
| `pickup.orlik_tape_4` | CH03 | `l2_treatment` | Abrufprotokoll-USB |
| `pickup.orlik_tape_5` | CH04 | `l3_server_hall` | Festplatte |
| `pickup.orlik_tape_6` | CH06 | `l4_security_post` | Funkgerät-Speicher |
| `pickup.orlik_tape_7` | CH06 | `l4_brine_pool` | Kassette im Salzwasser |

Jedes Fragment ist ein 4–8 s langes Stück des Original-Notrufs (`ch05`-Material, Kanal `log`), Sequenzen `seq.orlik_fragment_1..7`, Audio `vo.orlik_fragment_*`.

| Evidence | Kapitel | Dokument |
|---|---|---|
| E1 | CH03 | `doc.ch03_evidence_consent_forms` |
| E2 | CH04 | `doc.ch04_evidence_contract_annex` |
| E3 | CH04 | `doc.ch04_evidence_inscription_protocol` |
| E4 | CH06 | `doc.ch06_evidence_case_lindqvist` |
| E5 | CH06 | `doc.ch06_evidence_case_arslan` |
| E6 | CH06 | `doc.ch06_evidence_case_vogt` |

Erstes Lesen eines Evidence-Dokuments setzt `counter.evidence_arbiter += 1` (Front Matter `sets: [counter.evidence_arbiter+=1]`). Aufnehmen eines Orlik-Fragments setzt `counter.orlik_tapes += 1` (Story-Event, `docs/systems/story.md`).
