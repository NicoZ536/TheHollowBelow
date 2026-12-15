# Hollow Script (`.hollow`) – Format für Dialoge, Audiologs und Barks

Dialoge werden als Text geschrieben, nicht in einem Editor-Graphen. Das hält sie diff-bar, reviewbar und lokalisierbar. Der Parser liegt in `Assets/HollowBelow/Scripts/Narrative/Core/HollowScriptParser.cs`, der Validator in `Tools/validate_narrative.py` (CI-tauglich, ohne Unity).

## 1. Dateien

- Ort: `Content/Narrative/Dialogue/*.hollow`, UTF-8, eine Datei pro Kapitel bzw. Themenblock.
- Sprecher-Register: `Content/Narrative/Dialogue/speakers.json`. Unbekannte Sprecher sind ein Validierungsfehler.

## 2. Grammatik

Jede Zeile wird getrimmt. Leere Zeilen werden ignoriert.

| Zeile | Bedeutung |
|---|---|
| `# Text` | Kommentar |
| `=== <sequence_id>` | Beginn einer Sequenz. ID: `[a-z0-9_]+`, global eindeutig. |
| `@<key> <value>` | Metadaten der aktuellen Sequenz (vor der ersten Sequenz: Datei-Metadaten). |
| `<SPEAKER> <line_id> (<direction>): <text>` | Gesprochene Zeile. `(<direction>)` ist optional. |
| `WAIT <sekunden>` | Pause (Dezimalpunkt). |
| `SFX <audio_event_id>` | Spielt ein Audio-Event ab (aus dem Audio-Manifest). |
| `MUSIC <state>` | Musikzustand anfordern: `silence, exploration, unease, suspense, investigation, threat, chase, climax, aftermath`. |
| `EVENT <name>` | Gameplay-Event für Session 3 (z. B. `door_unlock_l1_canteen`). |
| `SET <var> <op> <wert>` | Story-Variable setzen. `op`: `=`, `+=`, `-=`. Werte: Ganzzahl, `true`, `false` oder Bezeichner. |
| `IF <var> <cmp> <wert> GOTO <sequence_id>` | Bedingter Sprung. `cmp`: `==, !=, >=, <=, >, <`. |
| `GOTO <sequence_id>` | Unbedingter Sprung. Ohne GOTO endet die Sequenz am Ende. |
| `CHOICE [timeout=<s>] [default=<choice_id>]` | Beginn eines Auswahlblocks. |
| `* <choice_id> "<Text>" -> <sequence_id>` | Option (nur innerhalb CHOICE). |
| `END` | Ende des Auswahlblocks. |

### Metadaten-Schlüssel (Sequenz)

| Schlüssel | Werte | Pflicht |
|---|---|---|
| `@context` | Freitext für Autoren/Sprecher | ja |
| `@channel` | `world`, `radio`, `phone`, `vox_speaker`, `log`, `memory`, `inner`, `creature`, `tv`, `archive` | ja |
| `@priority` | `low`, `normal`, `high`, `critical` | nein (Default `normal`) |
| `@interruptible` | `true` / `false` | nein (Default `true`) |
| `@trigger` | Trigger-ID aus `LEVEL_NARRATIVE_BEATS.md` | nein |

## 3. IDs und VO-Dateien

- `line_id`: `[a-z0-9_]+`, global eindeutig, **stabil** (nie umnummerieren, nur ergänzen). Konvention: `<kapitel>_<thema>_<nnn>`, z. B. `ch02_canteen_004`.
- VO-Datei: `vo_<line_id>.wav` unter `Assets/HollowBelow/Audio/Dialogue/<SPEAKER>/`. Fehlende Dateien werden vom Spiel mit geschätzter Dauer und Untertitel abgespielt (Text-only-Fallback), niemals stumm übersprungen.
- `choice_id`: wie `line_id`. Zeitgesteuerte Auswahl: Läuft `timeout` ab, gilt `default`. Schweigen ist eine gültige, bewusste Antwort (Option mit Text `"[Say nothing]"`).

## 4. Regieanweisungen

`(<direction>)` beschreibt Lautstärke, Nähe und Emotion für Sprecher und Mischung: `(whispered)`, `(close-mic, shaking)`, `(over radio, distorted)`. Kein Ersatz für gute Zeilen – die Zeile muss ohne Anweisung funktionieren.

## 5. Beispiel

```
@chapter CH02

=== ch02_canteen_speaker
@context Canteen, after the first Listener encounter. A wall speaker with its power LED dark.
@channel vox_speaker
@priority high
@trigger trg_l1_canteen_exit

SFX sfx_speaker_pop
VOX_TEO ch02_canteen_010 (Ada's voice, too slow, warm): You came.
WAIT 1.2
ADA ch02_canteen_011 (whispered): That's not plugged in. That is not plugged in.
CHOICE timeout=6 default=ch02_canteen_c3
  * ch02_canteen_c1 "Who is this?" -> ch02_canteen_who
  * ch02_canteen_c2 "Stay away from me." -> ch02_canteen_away
  * ch02_canteen_c3 "[Say nothing]" -> ch02_canteen_silent
END

=== ch02_canteen_silent
@context Ada says nothing. Teo approves.
@channel vox_speaker
SET teo_trust += 1
VOX_TEO ch02_canteen_012 (pleased): Good. Quiet is good. Quiet is how you hear.
```

---

# Ingame-Dokumente (`.md` mit Front Matter)

Ort: `Content/Narrative/Documents/<kapitel>/<doc_id>.md`. Eine Datei pro Dokument.

```
---
id: doc_ch02_osei_email_ghost_steps
type: email            # email | report | note | memo | letter | transcript | log_sheet | poster | clipping | form
title: "RE: ghost footsteps (again)"
author: Malik Osei     # wie im Dokument angezeigt
date: 2025-03-14       # ISO-Datum im Spiel, oder "undated"
chapter: CH02
location: L1_staff_quarters_06
tags: []               # z. B. [evidence], [orlik], [teo]
sets: []               # z. B. [evidence_arbiter+=1] oder [hanna_letter_opened=true]
---
Body in Markdown. Für E-Mails beginnt der Body mit den Kopfzeilen From/To/Subject.
Schwärzungen: ████ (U+2588). Handschrift: *kursiv*.
```

Pflichtfelder: `id, type, title, author, date, chapter, location`. Längen: Notiz ≤ 60 Wörter, E-Mail ≤ 220, Bericht ≤ 300.

# Terminals (`.json`)

Ort: `Content/Narrative/Terminals/<terminal_id>.json`.

```json
{
  "id": "term_ch02_reception",
  "chapter": "CH02",
  "location": "L1_reception",
  "header": "ALDANE INSTITUTE // SITE K // FRONT DESK",
  "login": { "user": "frontdesk", "password": "7014", "hint_doc": "doc_ch02_house_rules" },
  "root": [
    { "type": "folder", "label": "Mail", "children": [
      { "type": "document", "label": "RE: ghost footsteps", "doc": "doc_ch02_osei_email_ghost_steps" }
    ]},
    { "type": "text", "label": "Visitor log", "text": "..." },
    { "type": "action", "label": "Open lift gate", "event": "lift_gate_open", "once": true, "requires": "" }
  ]
}
```

`login` darf `null` sein. Knotentypen: `folder` (children), `document` (doc-ID muss existieren), `text` (kurzer Inline-Text), `action` (Gameplay-Event an Session 3, optional `requires` = Story-Bedingung wie `orlik_tapes>=7`), `dialogue` (startet Sequenz, Feld `sequence`).
