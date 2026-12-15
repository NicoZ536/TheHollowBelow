# Inhaltsformate: Dialoge (`.hollow`), Dokumente, Sprecher, UI-Texte

Owner: `story-audio`. Alle Ingame-Texte sind **zweisprachig (EN/DE)** und liegen als Textdateien unter
`Assets/_Project/Story/Content/` (diff-bar, reviewbar, ohne Unity prüfbar). Parser/Validierung:
`Assets/_Project/Story/Domain/` (Tests in `Story/Tests/Domain`, laufen im .NET-Harness). Keine Strings im Code.

| Inhalt | Ort | Format |
|---|---|---|
| Dialoge, Audio-Logs, Barks | `Content/Dialogue/*.hollow` | Abschnitt 1 |
| Dokumente (Berichte, Mails, Notizen, Terminal-Ausdrucke) | `Content/Documents/<kapitel>/<id>.md` | Abschnitt 2 |
| Sprecher-Register | `Content/speakers.tsv` | Abschnitt 3 |
| UI-/System-Texte | `Content/Localization/*.tsv` | Abschnitt 4 |

IDs sind Stable IDs (ARCHITECTURE §5.4): Kleinbuchstaben/Ziffern/Unterstrich, Segmente mit Punkt, **nie umbenennen**.

## 1. Dialoge: Hollow Script (`.hollow`)

Jede Zeile wird getrimmt; Leerzeilen werden ignoriert.

| Zeile | Bedeutung |
|---|---|
| `# Text` | Kommentar |
| `=== seq.<name>` | Beginn einer Sequenz (global eindeutig) |
| `@<key> <value>` | Metadaten der Sequenz (vor der ersten Sequenz: Datei-Metadaten, z. B. `@chapter CH02`) |
| `<SPEAKER> sub.<name> (<regie>): <englischer Text>` | Gesprochene Zeile. `(<regie>)` optional. |
| `de: <deutscher Text>` | Pflicht direkt nach jeder Zeile bzw. Auswahloption |
| `WAIT <s>` | Pause (0–120) |
| `SFX <cue>` | Audio-Cue (`sfx.*`, `vo.*`, `amb.*`, `mus.*`) über `IAudioCueService` |
| `MUSIC <state>` | Musikzustand: `silence, exploration, unease, suspense, investigation, threat, chase, climax, aftermath`; `release` gibt die Skriptsteuerung zurück |
| `SET flag.<x> = true\|false` / `SET counter.<x> = n \| += n \| -= n` | Story-Variable (`IStoryState`) – **einziger Weg für Wirkungen in fremde Systeme** (world/gameplay reagieren auf `StoryFlagChanged`) |
| `IF <var> <cmp> <wert> GOTO seq.<x>` | Bedingter Sprung, `cmp`: `== != >= <= > <` |
| `GOTO seq.<x>` | Sprung |
| `BEAT beat.<x>` | `StoryBeatReached` |
| `AUTOSAVE <stable_id>` | `AutosaveRequested` (Flow speichert, wenn sicher) |
| `STRESS <-1..1>` | `StressImpulse` |
| `DISTORT <art> <0..1> <s>` | `PerceptionDistortionRequested`; Art: `tunnel_vision, resonance_shift, concussion, flashback, reality_glitch` |
| `EVENT <stable_id>` | Bereichsinternes Skript-Ereignis (Story/Audio), z. B. `event.ui_open_archive` |
| `CHOICE [timeout=<s>] [default=choice.<x>]` … `END` | Auswahl |
| `* choice.<x> "<EN>" "<DE>" -> seq.<y>` | Option (DE alternativ in Folgezeile `de: "<DE>"`) |

Metadaten: `@context` (Pflicht, Autor-/Sprecherhinweis), `@channel` (Pflicht: `world, inner, radio, pa, log, memory, creature, echo`),
`@priority` (`low, normal, high, critical`), `@interruptible` (`true/false`), `@lock_input` (`true` sperrt Spieler-Input über
`IPlayerInputLock`), `@trigger` (Trigger-ID aus `LEVEL_NARRATIVE_BEATS.md`, `StoryTriggerActivated`), `@on_puzzle` (Rätsel-ID,
startet bei `PuzzleSolved`), `@on_flag` (startet, wenn das Flag auf `true` wechselt), `@on_interact` (Stable ID eines
Interactables, startet bei erfolgreichem `InteractionPerformed`), `@requires` (Startbedingung wie bei `IF`, z. B.
`counter.orlik_tapes>=3`), `@repeat true` (darf mehrfach laufen; Standard: einmal pro Spielstand), `@pool <name>` (Bark-Pool für
zufällige Auswahl, z. B. `hunter_search`).

**Konventionen**
- `sub.<kapitel>_<thema>_<nnn>`, z. B. `sub.ch02_canteen_004`; `choice.<kapitel>_<thema>_<x>`; `seq.<kapitel>_<thema>`.
- VO-Cue einer Zeile: `vo.` + Name ohne `sub.` (z. B. `vo.ch02_canteen_004`), Datei `A_Vo_<Speaker>_<name>.wav` (ASSET_PIPELINE §3).
  Fehlt die Aufnahme, läuft die Zeile mit geschätzter Dauer als Untertitel (nie stumm übersprungen).
- Schweigen ist eine gültige Antwort: Option `"[Say nothing]" "[Nichts sagen]"`, meist mit `timeout` als Default.
- Regie beschreibt Nähe, Lautstärke, Emotion: `(whispered)`, `(close-mic, shaking)`. Die Zeile muss auch ohne Regie funktionieren.

```
@chapter CH02

=== seq.ch02_canteen_speaker
@context Canteen, after the first Listener encounter. A wall speaker with its power LED dark.
@channel pa
@priority high
@trigger trigger.l1_canteen_exit

SFX sfx.pa.speaker_pop
VOX_TEO sub.ch02_canteen_010 (Ada's voice, too slow, warm): You came.
de: Du bist gekommen.
WAIT 1.2
ADA sub.ch02_canteen_011 (whispered): That's not plugged in. That is not plugged in.
de: Der ist nicht eingesteckt. Der ist nicht eingesteckt.
CHOICE timeout=6 default=choice.ch02_canteen_silent
  * choice.ch02_canteen_who "Who is this?" "Wer ist da?" -> seq.ch02_canteen_who
  * choice.ch02_canteen_silent "[Say nothing]" "[Nichts sagen]" -> seq.ch02_canteen_silent
END

=== seq.ch02_canteen_silent
@context Ada says nothing. Teo approves.
@channel pa
SET counter.teo_trust += 1
VOX_TEO sub.ch02_canteen_012 (pleased): Good. Quiet is good. Quiet is how you hear.
de: Gut. Leise ist gut. Leise ist, wie man hört.
```

## 2. Dokumente

```
---
id: doc.ch02_osei_email_ghost_steps
type: email            # email|report|note|memo|letter|diary|transcript|form|poster|drawing|terminal|clipping
title_en: "RE: ghost footsteps (again)"
title_de: "AW: Geisterschritte (schon wieder)"
author: Malik Osei
date: 2025-03-14       # ISO-Datum oder "undated"
zone: zone.z2_level1     # Contracts.Ids.ZoneIds
location: staff_room_06   # Platzierungsschlüssel aus LEVEL_NARRATIVE_BEATS.md
tags: []               # z. B. [evidence], [orlik]
sets: []               # Wirkung beim ersten Lesen, z. B. [counter.evidence_arbiter+=1]
---
[en]
From: …
[de]
Von: …
```
Pflichtfelder: `id, type, title_en, title_de, author, date, zone, location`. Länge: ≤ 150 Wörter (GDD §4).
Lokalisierungs-Keys werden automatisch erzeugt: `<id>.title`, `<id>.body`. Schwärzungen: `████`.
Terminals sind Dokumente vom Typ `terminal`; ihre Bedienung (Login, Aktionen) sind Story-Events (`docs/systems/story.md`).

## 3. Sprecher-Register (`speakers.tsv`)

`id<TAB>display_en<TAB>display_de<TAB>color<TAB>revealed_en<TAB>revealed_de<TAB>reveal_flag` – unbekannte Sprecher in Skripten sind
Validierungsfehler. `revealed_*` ersetzt den Anzeigenamen, sobald `reveal_flag` gesetzt ist (VOX_TEO: „Ada?“ → „VOX (Teo)“).

## 4. UI- und System-Texte

TSV mit Kopfzeile `key<TAB>en<TAB>de`, Escapes `\n`, `\t`, `\\`; `#` am Zeilenanfang = Kommentar. Keys: `ui.*`, `cap.*`
(Geräusch-Untertitel), `speaker.*`. Fallback zur Laufzeit: gewählte Sprache → Englisch → Deutsch → sichtbarer Platzhalter `⟦key⟧`
plus einmalige Warnung im Log. Ein Domain-Test stellt sicher, dass jeder Key in beiden Sprachen existiert.
