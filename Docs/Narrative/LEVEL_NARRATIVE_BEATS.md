# Level Narrative Beats – Inhaltsmanifest

Verbindliche Zuordnung von Story-Beats, Triggern, Dialogsequenzen, Dokumenten, Terminals, Sammelobjekten und Audio-Set-Pieces zu Orten.

- **Session 4 (Environment)** platziert Orte, Trigger-Volumes, Dokument-Props und Audio-Zonen anhand der hier definierten Schlüssel.
- **Session 3 (Gameplay)** löst Trigger aus und setzt Gameplay-Flags; Schnittstelle in `Docs/Integration/AUDIO_NARRATIVE_INTERFACES.md`.
- **Session 5 (Story/Audio)** liefert Inhalte zu jeder ID.

ID-Konventionen: Orte `<LEVEL>_<raum>`, Trigger `trg_<level>_<name>`, Dokumente `doc_<kapitel>_<name>`, Sequenzen `<kapitel>_<name>`, Terminals `term_<kapitel>_<name>`.

Level-Schlüssel: `STUDIO` (Velde), `SURFACE` (Fördergerüst), `LIFT` (Förderkorb), `L1` (−540 m Empfang/Personal), `L2` (−560 m Klinik), `L3` (−575 m Signal Lab), `L4` (−600 m Stollen), `L5` (−620 m Resonance Chamber), `MEM` (Erinnerungsräume).

---

## CH00 – Playback (`STUDIO`)

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 1 | Ada kommt nachts ins Studio, Anrufbeantworter blinkt | `trg_studio_enter` | Seq `ch00_arrival` |
| 2 | Erste Wiedergabe der Nachricht | `trg_studio_answering_machine` | Seq `ch00_message` (Kanal `phone`) |
| 3 | Analyse am Arbeitsplatz (Spektrogramm, Tutorial Rekorder-Analyse) | `trg_studio_workstation` | Seq `ch00_analysis`, `ch00_message_second_play` |
| 4 | Optional: Hannas ungeöffneter Brief | `trg_studio_letter` | Dok `doc_ch00_hanna_letter`, setzt `hanna_letter_opened` |
| 5 | Telefonat mit Jens | `trg_studio_call_jens` | Seq `ch00_jens_call` |
| 6 | Optional: Zeitungsausschnitt Orlik-Freispruch an der Pinnwand | – | Dok `doc_ch00_clipping_acquittal` |
| 7 | Optional: Adas eigene Notiz „Never 100.“ am Monitor | – | Dok `doc_ch00_note_never_100` |

Audio-Set-Piece: `sp_ch00_message` – Anrufbeantworter-Wiedergabe über Studiomonitore, danach Wiedergabe isoliert im Kopfhörer (Wechsel 3D → 2D).

## CH01 – Descent (`SURFACE`, `LIFT`)

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 1 | Ankunft Zaun, Schneeregen, Funk mit Jens | `trg_surface_arrival` | Seq `ch01_arrival_jens` (Kanal `phone`) |
| 2 | Aufgeschnittener Zaun, fremde Stiefelspuren | `trg_surface_fence` | Seq `ch01_fence` |
| 3 | Schachthalle: Warnschild „Site sealed by order“, ARBITER-Siegel | – | Dok `doc_ch01_seal_notice` |
| 4 | Wachhäuschen: Logbuch der Bewachung, letzter Eintrag 12.11. | – | Dok `doc_ch01_guard_log` |
| 5 | Förderkorb-Bedienpult, Code 4107 | `trg_lift_panel` | Seq `ch01_lift_code` |
| 6 | Abstieg 600 m (spielbar: stehen, umsehen, Funk bricht ab) | `trg_lift_descent_start` | Seq `ch01_descent` (Funkabbruch in Stufen), Musik `silence` |
| 7 | −300 m: erster Hum + Tinnitus-Schwebung | `trg_lift_depth_300` | Seq `ch01_first_hum` |
| 8 | Ankunft, Gitter öffnet sich, Room Tone | `trg_lift_arrival` | Seq `ch01_arrival_bottom` |

Audio-Set-Piece: `sp_ch01_descent` – Seilsingen, Druck (Low-Pass-Fahrt + Ohrendruck-Effekt), Funk-Degradation, Hum-Einblendung bei −300 m.

## CH02 – Room Tone (`L1`)

Orte: `L1_lift_landing`, `L1_reception`, `L1_corridor_a`, `L1_staff_quarters` (Räume 01–08), `L1_canteen`, `L1_kitchen`, `L1_security_locker`, `L1_stairwell`.

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 1 | Empfang, Besucherbuch, Terminal | `trg_l1_reception` | Seq `ch02_reception`, Terminal `term_ch02_reception` |
| 2 | Erstes Phantomgeräusch (harmlos: Getränkeautomat kühlt an) | `trg_l1_corridor_vending` | Seq `ch02_vending_label` (Ada protokolliert korrekt) |
| 3 | Personalquartiere: Oseis Zimmer (06), Teos Sprachnachrichten in Lottes Zimmer (03) | – | Dok `doc_ch02_osei_email_ghost_steps`, `doc_ch02_house_rules`, `doc_ch02_duty_roster`; Logs `ch02_log_teo_recipe`, `ch02_log_teo_fifths` |
| 4 | Frische Konservendosen in der Küche (Überlebende!) | `trg_l1_kitchen_cans` | Seq `ch02_kitchen_cans` |
| 5 | Lautsprecher (aus) spricht mit Adas Stimme | `trg_l1_corridor_speaker` | Seq `ch02_first_vox` (Kanal `vox_speaker`) |
| 6 | **Listener-Einführung** in der Kantine (Lehrmoment: Stille) | `trg_l1_canteen_listener` | Seq `ch02_listener_intro` (Ada flüstert nur), Musik `threat` → `silence` |
| 7 | Nach der Begegnung: Lautsprecher, Entscheidung | `trg_l1_canteen_exit` | Seq `ch02_canteen_speaker` (CHOICE → `teo_trust`) |
| 8 | Sicherheitsspind: Funkgerät, Lotte antwortet | `trg_l1_security_locker` | Seq `ch02_radio_lotte` |
| Samml. | Orlik-Fragment 1 (Kantine, Diktiergerät), Fragment 2 (Empfang, Postablage) | – | `orlik_tape_1`, `orlik_tape_2` |

Rätsel: Empfangsterminal. Login-Hinweis steht auf `doc_ch02_house_rules` (Regel 7: „Reception PC: user *frontdesk*, password is the site's lift code reversed. Yes, Malik, we know.“ → `7014`).

## CH03 – Quiet Rooms (`L2`)

Orte: `L2_airlock`, `L2_nurse_station`, `L2_subject_wing` (Zimmer S01–S11), `L2_observation`, `L2_quiet_room_1`, `L2_quiet_room_2`, `L2_treatment`, `L2_records`.

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 1 | Lotte führt per Funk durch die Schleuse | `trg_l2_airlock` | Seq `ch03_airlock_lotte` |
| 2 | Schwesternstation: Probandenakten, Terminal | `trg_l2_nurse_station` | Terminal `term_ch03_nurse_station`, Dok `doc_ch03_subject_roster`, `doc_ch03_lotte_tally` |
| 3 | Zimmer S04 (Teo): Stimmgabeln, Kassettenrekorder | – | Dok `doc_ch03_teo_room_note`, Log `ch03_log_teo_last` |
| 4 | Zimmer S07 (Ines): Klebeband-Markierungen am Boden (Blickwinkel) | – | Dok `doc_ch03_ines_observation_log` |
| 5 | **Watcher-Einführung** im Observationsraum (Monitore zeigen Ada) | `trg_l2_observation_watcher` | Seq `ch03_watcher_intro`, Musik `suspense` |
| 6 | Quiet Room 1: absolute Stille, Tinnitus | `trg_l2_quiet_room_1` | Seq `ch03_quiet_room_silence` |
| 7 | Quiet Room 2: Lotte persönlich | `trg_l2_quiet_room_2` | Seq `ch03_meet_lotte` (setzt `lotte_met`), Erhalt Quiet Cap |
| 8 | Dorns E-Mail auf Saals Tablet | – | Dok `doc_ch03_dorn_be_useful` |
| Samml. | Orlik-Fragment 3 (S11, Benedikts Walkman), 4 (Behandlungsraum) | – | `orlik_tape_3`, `orlik_tape_4` |
| Evidence | E1: Oseis Versteck hinter Lüftungsgitter in S02 | – | `doc_ch03_evidence_consent_forms` (Tag `evidence`) |

Rätsel: Schleuse öffnet nur bei Pegel < 30 dB im Schleusenraum (Spieler muss Atem/Schritte kontrollieren; Gameplay Session 3, Pegel liefert Audio-System als `PlayerNoiseLevel`).

## CH04 – Corpus (`L3`)

Orte: `L3_lobby`, `L3_vox_lab`, `L3_corpus_archive`, `L3_array_control`, `L3_server_hall`, `L3_osei_office`, `L3_recall_booth`.

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 1 | Signal Lab Lobby, Lotte warnt vor Funkstille auf L3 | `trg_l3_lobby` | Seq `ch04_lobby_lotte` |
| 2 | Korpus-Archiv: 4.212 Dateien `KESSLER_A_read_*` | `trg_l3_corpus_archive` | Seq `ch04_corpus_reveal`, Set-Piece `sp_ch04_wall_of_voices` |
| 3 | VOX-Konsole: Log zeigt Quelle „SUBJ_04“ | `trg_l3_vox_console` | Terminal `term_ch04_vox_console`, setzt `vox_source_revealed` |
| 4 | Gespräch mit Teo über VOX (Entscheidungen) | `trg_l3_vox_talk` | Seq `ch04_teo_talk` (CHOICE → `teo_trust`) |
| 5 | Oseis Büro: Sprachnachrichten an Efua, Array-Doku | – | Logs `ch04_log_osei_efua_1`, `ch04_log_osei_whistle`; Dok `doc_ch04_array_spec`, `doc_ch04_osei_email_drift` |
| 6 | Array-Steuerung: Hum sichtbar als Wellenform, Saals Notiz | – | Dok `doc_ch04_saal_note_long_tone` |
| 7 | Rekonstruktions-Terminal (Orlik-Fragmente) | `trg_l3_reconstruction` | Terminal `term_ch04_reconstruction`, setzt `orlik_reconstructed` wenn 7/7 (auch später nutzbar) |
| 8 | Abrufkabine, Übergang zu CH05 | `trg_l3_recall_booth` | Seq `ch04_recall_booth` |
| Samml. | Orlik-Fragment 5 (Serverhalle) | – | `orlik_tape_5` |
| Evidence | E2: ARBITER-Vertragsanhang (Oseis Schublade), E3: INSCRIPTION-Protokoll (Serverhalle, Rack 9) | – | `doc_ch04_evidence_contract_annex`, `doc_ch04_evidence_inscription_protocol` |

## CH05 – Engram K-7 (`MEM`, `L3`)

Orte: `MEM_lindenstrasse_14` (Brandwohnung 2017), `MEM_aldane_lab_2020`, `MEM_chapel` (Teos Kapelle, ohne Bild).

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 1 | Brandwohnung: Notruf live, Fernseher, „Not this one.“ aus dem Flur | `trg_mem_fire_enter` | Seq `ch05_fire_call` (Kanal `memory`, MARTA/DISPATCHER/TV), `ch05_fire_ada` |
| 2 | Die Stimme wandert (kontaminierte Erinnerung) | `trg_mem_fire_hallway` | Seq `ch05_fire_hallway` |
| 3 | Labor 2020: Ada im Stuhl, Saal und Osei hinter Glas | `trg_mem_lab_enter` | Seq `ch05_lab_2020` (enthält „Raise confidence on the K-7 trace.“) |
| 4 | Teos Kapelle: schwarzer Bildschirm, Navigation nach Gehör zum Klavier | `trg_mem_chapel_enter` | Seq `ch05_chapel_teo`, Set-Piece `sp_ch05_chapel_blind` |
| 5 | Rückkehr in die Abrufkabine | `trg_l3_recall_return` | Seq `ch05_return` |
| Dok | K-7-Stimulusakte (nach Rückkehr im Booth-Drucker) | – | `doc_ch05_k7_stimulus_sheet` |

## CH06 – The Galleries (`L4`)

Orte: `L4_weather_lock`, `L4_gallery_north`, `L4_conveyor_hall`, `L4_security_post`, `L4_brine_pool`, `L4_array_breaker`, `L4_descent_ramp`.

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 1 | Wetterschleuse klemmt, Lotte will helfen | `trg_l4_weather_lock` | Seq `ch06_lotte_leaves` |
| 2 | **Hunter-Einführung**: Schlüssel, Funkknacken, „Not this one.“ | `trg_l4_hunter_intro` | Seq `ch06_hunter_intro`, Barks `hunter_barks`, Musik `threat` → `chase` |
| 3 | Sicherheitsposten: Tells Notizen, Kamera-Terminal | – | Terminal `term_ch06_security_post`, Dok `doc_ch06_tell_notes`, Log `ch06_log_tell_last_shift` |
| 4 | Lotte im Hum (Funk, Pluralwechsel) | `trg_l4_lotte_coupled` | Seq `ch06_lotte_coupled` |
| 5 | Array-Hauptschalter: Oseis Leiche, letzte Nachricht | `trg_l4_array_breaker` | Log `ch06_log_osei_last`, Seq `ch06_osei_body` |
| 6 | Teo begleitet Ada ein Stück (Stimme über Grubenlautsprecher, Entscheidung) | `trg_l4_teo_guides` | Seq `ch06_teo_guides` (CHOICE → `teo_trust`) |
| 7 | Verfolgung Förderhalle → Abstiegsrampe | `trg_l4_chase_start` | Musik `chase`, Set-Piece `sp_ch06_conveyor_chase` |
| Samml. | Orlik-Fragmente 6 (Sicherheitsposten), 7 (Solebecken) | – | `orlik_tape_6`, `orlik_tape_7` |
| Evidence | E4: Fallakte Lindqvist, E5: Fallakte Arslan, E6: Dorn-Telefonmitschnitt (Fallakte Vogt) | – | `doc_ch06_evidence_case_lindqvist`, `doc_ch06_evidence_case_arslan`, Log `ch06_log_evidence_dorn_call` + `doc_ch06_evidence_case_vogt` |

Hinweis: E6 zählt einmal (Dokument), das Telefon-Log ist Zusatzinhalt.

## CH07 – The Choir (`L5`)

Orte: `L5_ramp_bottom`, `L5_resonance_chamber`, `L5_center`, `L5_vox_relay`.

| # | Beat | Trigger | Inhalt |
|---|---|---|---|
| 1 | Abstieg, Choir hörbar, Lottes Stimme darin | `trg_l5_approach` | Seq `ch07_approach`, Musik `climax` (zurückhaltend) |
| 2 | Kreis der Elf, Saal im Zentrum | `trg_l5_center` | Seq `ch07_saal` (Kerndialog, Kanal `world`, nicht unterbrechbar) |
| 3 | Archivaussage 2018 | in `ch07_saal` | Seq `ch07_archive_testimony` (Kanal `archive`) |
| 4 | Entscheidung | in `ch07_saal` | Seq `ch07_choice` (CHOICE: `cut_hum`, `take_center`, `tell_them` nur bei Bedingung) |
| 5 | Enden | – | Seq `end_silence`, `end_record`, `end_choir`, `end_room_tone` |
| 6 | Epilog-Modifikatoren | – | Seq `ep_hanna_reply`, `ep_news_collage`, `ep_studio_reconstruction` |

Die Option `tell_them` wird nur angeboten, wenn `orlik_reconstructed == true` und `teo_trust >= 2` (Bedingungsprüfung via `IF` vor dem CHOICE-Block, zwei Varianten des Blocks).

---

## Sammelobjekte – Übersicht

| ID | Kapitel | Ort | Form |
|---|---|---|---|
| `orlik_tape_1` | CH02 | `L1_canteen` | Diktiergerät |
| `orlik_tape_2` | CH02 | `L1_reception` | Postfach, Mikrokassette |
| `orlik_tape_3` | CH03 | `L2_subject_wing` S11 | Walkman |
| `orlik_tape_4` | CH03 | `L2_treatment` | Abrufprotokoll-USB |
| `orlik_tape_5` | CH04 | `L3_server_hall` | Festplatte |
| `orlik_tape_6` | CH06 | `L4_security_post` | Funkgerät-Speicher |
| `orlik_tape_7` | CH06 | `L4_brine_pool` | Kassette im Salzwasser |

Jedes Fragment ist ein 4–8 s langes Stück des Original-Notrufs (`ch05`-Material, Kanal `log`), Audio-IDs `vo_orlik_fragment_1..7`.

| Evidence | Kapitel | Dokument |
|---|---|---|
| E1 | CH03 | `doc_ch03_evidence_consent_forms` |
| E2 | CH04 | `doc_ch04_evidence_contract_annex` |
| E3 | CH04 | `doc_ch04_evidence_inscription_protocol` |
| E4 | CH06 | `doc_ch06_evidence_case_lindqvist` |
| E5 | CH06 | `doc_ch06_evidence_case_arslan` |
| E6 | CH06 | `doc_ch06_evidence_case_vogt` |

Aufnehmen eines Evidence-Dokuments setzt `evidence_arbiter += 1` (Front-Matter `sets: evidence_arbiter+=1`).
