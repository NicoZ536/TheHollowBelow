# Story-System (Story-State, Sequenzen, Lokalisierung, Untertitel, Dokumente)

> Owner: `story-audio`. Code: `Assets/_Project/Story/` (Assemblies `HollowBelow.Story.Domain`, `HollowBelow.Story`,
> `HollowBelow.Story.Editor`). Inhaltsformate: `docs/narrative/SCRIPT_FORMAT.md`. Audio-Schnittstelle: `docs/systems/audio.md` §10.

## 1. Zweck

Das Story-System führt die zweisprachigen Inhalte aus `Assets/_Project/Story/Content/` aus: Dialogsequenzen (`.hollow`),
Dokumente, Audio-Logs und UI-Texte. Es hält den persistenten Story-Zustand (Flags/Counter, Kapitel), übersetzt
Weltereignisse (`StoryTriggerActivated`, `PuzzleSolved`) in Sequenzen, spielt VO über `IAudioCueService`, zeigt
Untertitel, Geräusch-Untertitel, Auswahlen und den Dokument-Leser (UI Toolkit, ADR-010) und stellt
`IStoryState` sowie `ILocalizationService` bereit.

## 2. Architektur

```
Story/Content (*.hollow, *.md, *.tsv)  ──(Editor: StoryContentSetBuilder)──►  Resources/HollowBelow/StoryContentSet.asset
                                                                                     │ Resources.Load (Boot)
HollowBelow.Story.Domain (engine-frei, getestet)                                     ▼
  HollowScriptParser · ScriptLibrary · DialogueRunner · StoryState      StoryContentService ─► StoryContentDatabase
  LocalizationTable · NarrativeDocument(Parser) · SpeakerRegistry           │ (ScriptLibrary, Dokumente, Sprecher, Strings, Diagnosen)
  SubtitleFormatter · EndingResolver · TerminalModel                        ▼
                                                     StoryStateService (IStoryState, ISaveable "story", Kapitel)
                                                     LocalizationService (ILocalizationService)
                                                     DocumentArchive (ISaveable "story_archive")
                                                     SequencePlayer (ITickable, Update) ◄── StoryDirector ◄── StoryTriggerActivated,
                                                         │ DialogueRunner-Aktionen                           PuzzleSolved,
                                                         ▼                                                   DocumentPickup/AudioLogPickup
                                     IAudioCueService (VO/SFX) · IEventBus (Events §11) · IPlayerInputLock
                                                         ▼
                                     StoryOverlay (UIDocument, Prefab aus Resources) – Untertitel, Captions, Choices, Dokumente
```

| Klasse (Namespace `HollowBelow.Story`) | Art | Aufgabe |
|---|---|---|
| `StoryInstaller` | `IServiceInstaller`, Band 400 | Registriert alle Story-Services (Reihenfolge = Initialisierungsreihenfolge). |
| `StoryContentSet` / `StoryContentFile` | ScriptableObject / serialisierbar | Eingebettete Textdateien (Pfad + Text). Wird nur vom Editor erzeugt. |
| `StoryContentDatabase` | Plain C# | Parst alles einmal; identisch zur Editor-Validierung. |
| `StoryContentService` | Service (konkreter Typ) | Lädt das Content-Set, loggt alle Diagnosen als Fehler, funktioniert auch ohne Set. |
| `StoryStateService` | `IStoryState`, `ISaveable` | Wrapper um Domain-`StoryState`, Played-Flags, Kapitel, `StoryFlagChanged`, `ChapterChanged`. |
| `LocalizationService` | `ILocalizationService` | Sprache aus `loc.language`, Fallback, `LanguageChanged`. |
| `DocumentArchive` | `ISaveable` | Gelesene Dokumente / gehörte Logs (Reihenfolge), Grundlage für „Wirkung nur einmal“. |
| `SequencePlayer` | `ITickable` (Update, Order 0) | Prioritäten, Queue, Zeilen/VO/Untertitel, Choices, Input-Lock. |
| `StoryDirector` | Service (konkreter Typ) | Trigger-/Rätsel-/Pool-Zuordnung, Kapitelwechsel, Dokumente/Logs öffnen, `Play`-API. |
| `StoryOverlay` | MonoBehaviour (UIDocument) | Komplette Story-UI in Code gebaut, keine UXML/USS-Abhängigkeit. |
| `DocumentPickup`, `AudioLogPickup` | MonoBehaviour, `IInteractable` | Öffentliche Komponenten für world-environment (§10). |

Querschnitt: Plain-C#-Services lösen Abhängigkeiten in `Initialize()` auf (Bootstrap-Reihenfolge: Content → State →
Lokalisierung → Archiv → Player → Director → Overlay-Host). Optionale Dienste (`IAudioCueService`, `IPlayerLocator`,
`IPlayerInputLock`) werden per `TryResolve` geholt und – weil der Spieler sich ggf. erst in der Szene registriert – beim
Start jeder Sequenz erneut versucht, nie pro Frame. Story referenziert **keine** Assembly anderer Bereiche; Audio-Runtime
(gleiche Session) wird ebenfalls nicht referenziert, Kopplung nur über Contracts und die Events in §11.

## 3. Story-State und Speichern

- Domain `StoryState`: Flags (`flag.*`, bool, ungesetzt = false) und Counter (`counter.*`, int, ungesetzt = 0).
- `StoryStateService` implementiert `IStoryState`. Ungültige IDs an der Systemgrenze werden geloggt und ignoriert
  (keine Exception in fremden Systemen). Jede Flag-Änderung publiziert `StoryFlagChanged` – egal ob durch Skript-`SET`,
  Dokumentwirkung, Log-Pickup oder fremden Aufruf.
- **Played-Flags:** Jede betretene Sequenz (auch per `GOTO`/Choice) setzt `flag.played.<name>`
  (`seq.ch02_canteen` → `flag.played.ch02_canteen`). Damit sind „schon gespielt“-Abfragen in Skripten möglich
  (`IF flag.played.ch02_canteen == true GOTO …`). Ausnahme: Sequenzen mit `@pool` (Barks) setzen kein Played-Flag.
- **Kapitel:** aktuelles Kapitel (`Contracts.Ids.ChapterIds`) im selben Abschnitt unter Schlüssel `chapter`.
  Startet eine Sequenz, deren Datei `@chapter CHnn` trägt, und liegt das Kapitel in `ChapterIds.All` **hinter** dem
  aktuellen, wird `ChapterChanged(prev, next)` publiziert (nur vorwärts; ein alter Log ändert das Kapitel nicht).
  `@chapter CH03` wird per Präfix auf `chapter.ch03_quiet_rooms` abgebildet; `@chapter BARKS` hat kein Kapitel.
  `StoryStateService.SetChapter(id)` steht Flow/Debug-Werkzeugen offen.
- Speicherabschnitt `story` (Version 1): Flags, Counter, `chapter`. Registrierung in `Initialize()` bei `ISaveService`.
  Nach `Restore` (Laden, neues Spiel = Version 0) werden für alle Flags, deren Wert sich geändert hat,
  `StoryFlagChanged` und bei Kapitelwechsel `ChapterChanged` publiziert – Welt und Audio sehen denselben Zustand wie nach
  einem Live-Durchlauf.
- Speichern selbst löst Story nie aus: `AUTOSAVE <id>` publiziert nur `AutosaveRequested` (ADR-022, CheckpointService).

## 4. Inhalte und Content-Set

- Quelle der Wahrheit sind die Textdateien unter `Story/Content` (Format: `SCRIPT_FORMAT.md`).
- Unity importiert `.hollow`/`.tsv` nicht als `TextAsset`. Deshalb bettet der Editor die Dateien als Text in
  `StoryContentSet` ein (Pfad + Inhalt, sortiert, nur bei Änderung neu geschrieben → stabile Diffs):
  `Assets/_Project/Story/Resources/HollowBelow/StoryContentSet.asset`.
- Neuaufbau: Menü **Hollow Below/Story/Rebuild Content Set**, automatisch per `AssetPostprocessor` bei jeder Änderung
  unter `Story/Content`, und vor jedem Player-Build (`IPreprocessBuildWithReport`).
- Zur Laufzeit parst `StoryContentService` das Set genau einmal beim Boot. Jede Diagnose (Parser, Querverweise,
  Sprecher, doppelte IDs, Lokalisierung) wird als Fehler geloggt. Fehlt das Set, gibt es eine Warnung und leeren Inhalt.
- Dokumente: `Documents/**/*.md` (README.md wird übersprungen), UI-Tabellen: `Localization/*.tsv`, Sprecher: `speakers.tsv`.

## 5. Sequence-Player

Ein `ITickable` (Phase Update) führt den Domain-`DialogueRunner` aus. Logik (`SET`, `IF`, `GOTO`) läuft im Runner,
alle präsentierbaren Aktionen im Player:

| Aktion | Laufzeitverhalten |
|---|---|
| Zeile | Text = `ILocalizationService.Get(sub.*)` (aktuelle Sprache), Sprechername über `speakers.tsv` inkl. `reveal_flag`. VO-Cue `vo.` + ID ohne `sub.`; existiert er (`HasCue`), wird er gespielt, sonst läuft die Zeile mit `SubtitleFormatter.EstimateDuration` (nie stumm übersprungen). Kanäle `inner, radio, pa, log, memory, echo` → 2D; `world, creature` → am Anker der Anfrage, sonst an der Augenposition des Spielers, sonst 2D. `pa` → am nächsten **eingeschalteten** `PaSpeakerMarker` im Umkreis von 40 m (Port `IPaAnchorProvider` in Story, implementiert von Audio `PaAnchorProvider`), sonst 2D. Zeilenende = Untertitelzeit abgelaufen **und** VO beendet; Sicherheitsnetz: hängt VO > 3 × Schätzung + 10 s, endet die Zeile mit Warnung. |
| `WAIT s` | skalierte Zeit (Pause friert ein). |
| `SFX cue` | `IAudioCueService.Play`: am Anker, sonst Spieler-Augenposition, sonst 2D (UI-Request). |
| `MUSIC`, `EVENT` | `StoryScriptEventRaised(kind, argument, sequenceId)` auf dem EventBus (Audio abonniert). |
| `BEAT` | `StoryBeatReached`. |
| `AUTOSAVE` | `AutosaveRequested`. |
| `STRESS x` | `StressImpulse(x, sequenceId)`. |
| `DISTORT art i s` | `PerceptionDistortionRequested` (`tunnel_vision→TunnelVision`, `resonance_shift→ResonanceShift`, `concussion→Concussion`, `flashback→Flashback`, `reality_glitch→RealityGlitch`). |
| `CHOICE` | `ChoiceRequested` (Token, IDs, lokalisierte Texte, Timeout, Default-Index). Antwort über `SequencePlayer.Choose(token, index)`; Timeout zählt der Player (skalierte Zeit) und ruft `ChooseDefault`; danach `ChoiceClosed`. |
| `@lock_input true` | Beim Betreten `IPlayerInputLock.Acquire("story.sequence")`, Freigabe am Sequenzende/Abbruch (optional, nur wenn der Dienst existiert). |
| Überspringen | `SequencePlayer.SkipLine()` beendet die aktuelle Zeile (VO-Fade 0,15 s, Untertitel weg) frühestens 0,3 s nach Zeilenbeginn. `WAIT`, `SFX` und `CHOICE` werden nicht übersprungen (Timing-Beats und Entscheidungen bleiben). Während einer Sequenz mit Input-Sperre fokussiert das Overlay einen unsichtbaren Empfänger: Submit/Enter/Leertaste überspringt, Hinweis `ui.story.skip`. |

**Prioritätsregeln** (`@priority`, Standard `normal`):

1. Läuft nichts, startet die Anfrage sofort.
2. `critical` unterbricht alles außer einer laufenden `critical`-Sequenz.
3. `high` unterbricht `low`/`normal`, sofern die laufende Sequenz `@interruptible` nicht `false` ist.
4. Sonst wird eingereiht: höchstens **2 wartende Anfragen pro Priorität**, weitere werden verworfen (Debug-Log).
5. `low` (Barks) wird nie eingereiht: ist etwas aktiv, verfällt der Bark (Barks sind situativ).
6. Die Queue startet nach Priorität, innerhalb einer Priorität FIFO. Bereits laufende/wartende Sequenzen werden nicht doppelt angenommen.
7. Unterbrochene Sequenzen werden **nicht** fortgesetzt (ihr Played-Flag bleibt gesetzt). Inhalte, die nicht verloren gehen
   dürfen, bekommen `@interruptible false` oder `critical`.

Anfragen, die während eines Schritts entstehen (z. B. ein Handler von `StoryFlagChanged` ruft `Play`), werden bis zum
Ende des Schritts zurückgestellt und dann nach denselben Regeln entschieden – keine reentranten Zustandswechsel.
Fehlerhafte Inhalte (unbekannte Sprungziele, Endlosschleifen) brechen nur die betroffene Sequenz ab (Log mit Pfad).

## 6. Trigger → Sequenz

| Metadatum | Auslöser | Verhalten |
|---|---|---|
| `@trigger trigger.x` | `StoryTriggerActivated("trigger.x")` (world-environment) | startet **jede** Sequenz mit dieser Trigger-ID, die im Spielstand noch nicht gespielt wurde und nicht schon läuft/wartet. |
| `@on_puzzle puzzle.x` | `PuzzleSolved("puzzle.x")` (gameplay-ai) | wie `@trigger`. |
| `@repeat true` | – | ignoriert das Played-Flag (z. B. `seq.ch03_airlock_retry`). |
| `@pool name` | `StoryDirector.PlayFromPool(name, anchor)` | zufällige Sequenz des Pools, nie zweimal hintereinander dieselbe; keine Played-Flags. |
| `@on_flag flag.x` | `StoryFlagChanged(flag.x, true)` | wie `@trigger` (z. B. `seq.ch04_reconstruction_complete`). |
| `@on_interact <stable id>` | `InteractionPerformed(id, kind, Success)` (gameplay-ai/world) | wie `@trigger`; nur erfolgreiche Interaktionen (eine verschlossene Tür spielt nicht ihren „geöffnet“-Text). |
| `@requires <bedingung>` | – | Startbedingung für alle automatischen Starts und `PlayOnce`, z. B. `counter.orlik_tapes>=3`, `flag.has_radio==true`. Ungültige Bedingungen lehnt der Parser ab; zur Laufzeit gilt „fail closed“ (Sequenz startet nicht, Fehler-Log). Direkte `Play`-Aufrufe sind nicht gesperrt. |
| `@chapter CHnn` (Datei) | Start einer Sequenz | Kapitelwechsel vorwärts, siehe §3; bei `ChapterChanged` setzt der `StoryDirector` den Kopplungs-Floor über `ICouplingState.SetStoryFloor` (`ChapterCouplingFloors`, ADR-021). |
| `@pool` per Kreatur | `CreatureBarkRequested(pool, follow)` (Audio-`CreatureAudioDirector`) | spielt eine Bark-Zeile des Pools an der Kreatur. |

Die Zuordnung wird beim Boot aus allen Skripten aufgebaut (Dateireihenfolge, Sequenzreihenfolge). Ungültige IDs
(`@trigger` ohne `trigger.`-Präfix usw.) werden geloggt und ignoriert. Weitere API für eigene Komponenten:
`StoryDirector.Play(seqId, anchor)`, `PlayOnce(seqId, anchor)`, `HasPlayed(seqId)`, `RequirementsMet(sequence)`,
`GetSequencesForTrigger/Puzzle/Interactable`, `GetPool`.

### 6.1 Stabile Einstiegspunkte für QA/Benchmarks (Issue #84)

Diese Namen sind **stabil** (Änderung nur mit Eintrag in `docs/INTEGRATION_LOG.md` und Hinweis an qa-integration):

- Played-Flag einer Sequenz: `flag.played.<id ohne "seq.">` (`StoryStateService.PlayedFlagPrefix`). Zurücksetzen über
  `IStoryState.SetFlag(..., false)` erlaubt eine Wiederholung derselben Sequenz.
- BM-07 (CH03, Watcher-Einführung): Trigger `trigger.l2_observation_watcher` → `seq.ch03_watcher_intro`
  (`@priority critical`, nicht unterbrechbar, keine `@requires`). Dauer ohne VO nach `SubtitleFormatter.EstimateDuration`
  rund **39 s** (10 Zeilen, 14 s `WAIT`); mit VO länger. Für 10 s Warm-up + 60 s Messung reicht eine Sequenz **nicht**:
  Der Runner darf Flag-Reset + Trigger periodisch (z. B. jede Sekunde) wiederholen: Solange die Sequenz läuft, wird der
  Trigger ignoriert (`PlayOnce` lehnt laufende/wartende Sequenzen ab), danach startet sie sofort neu. Dafür braucht QA
  keine Referenz auf `HollowBelow.Story` (`StorySequenceEnded` ist story-intern).

## 7. Lokalisierung (ADR-013)

- Sprachen `de` (Standard laut `SettingKeys`) und `en`; Einstellung `loc.language`.
- Tabelle aus drei Quellen: UI-TSVs (`key<TAB>en<TAB>de`, Escapes `\n \t \\`, `#`-Kommentare), Skripte (`sub.*`,
  `choice.*`) und Dokumente (`<docId>.title`, `<docId>.body`). Doppelte Keys sind Inhaltsfehler (erste Definition gilt).
- **Fallback:** gewählte Sprache → Englisch → Deutsch → sichtbarer Platzhalter `⟦key⟧` plus **eine** Warnung pro Key.
  Platzhalter werden gecacht; `Get`/`TryGet` allokieren nicht.
- `SetLanguage(code)` prüft den Code (nur `de`/`en`, sonst `false`), schreibt die Einstellung und publiziert
  `LanguageChanged`. Ändert das Optionsmenü die Einstellung direkt, reagiert der Dienst auf `SettingChanged` genauso.
  Ungültige gespeicherte Werte fallen mit Warnung auf den Standard zurück.

**Tabellen:** `ui_story.tsv` (Story-UI), `captions.tsv` (Geräusch-Untertitel), `ui_gameplay.tsv` (HUD `hud.*`,
Interaktions-Prompts `ui.interact.*`, Gegenstände `item.<id>.name/.desc`; Keys gehören gameplay-ai/world, die Texte pflegt
story-audio). Zusätzlich lädt das Content-Set **ohne Kopie** alle Tabellen aus `Assets/_Project/UI/Localization/`
(`ui_shell.tsv`, generiert von rendering-performance, Keys `ui.shell.*`, `ui.option.*`; #135); Textänderungen daran gehen
per Issue an rendering. Der Test `EveryKeyLiteralInCodeHasATableEntry` durchsucht alle `*.cs`/`*.uxml` unter `Assets/_Project`
(außer Tests) nach `"ui.*"`, `"hud.*"`, `"cap.*"` und `const string … = "item.*"` und schlägt bei fehlenden Einträgen fehl;
ein Literal mit `_` oder `.` am Ende gilt als Präfix (z. B. `ui.interact.keypad_digit_`, `ui.option.<setting>.`);
zweiteilige `"ui.x"`-Literale sind keine Text-Keys (z. B. Input-Lock-Grund `"ui.shell"`) und werden übersprungen.
Setting-Keys verwenden nie das Präfix `ui.` (Contracts 0.7.0). Neue Keys anderer Sessions: Issue an
story-audio oder Zeile per PR-Vorschlag.

## 8. Untertitel und Geräusch-Untertitel

- Regeln (`SubtitleFormatter`, VOICE_AND_DIALOGUE_GUIDE §4): max. **42 Zeichen pro Zeile**, max. **2 Zeilen pro Seite**,
  Lesetempo **17 Zeichen/s**, mindestens **1,2 s** pro Seite. Längere Zeilen werden auf Seiten verteilt
  (`SubtitleRequested` je Seite). Die letzte Seite bleibt bei laufendem VO bis `SubtitleCleared` stehen.
- Darstellung (`StoryOverlay`): unten mittig, Sprechername in Sprecherfarbe (`speakers.tsv`) über dem Text,
  `inner`/`memory` kursiv, Textschatten für Lesbarkeit.
- Einstellungen, live über `SettingChanged`: `a11y.subtitles_enabled` (Untertitel ein/aus; VO und Zeitablauf laufen weiter),
  `a11y.subtitle_scale` (0,75–2, Basis 30 px bei 1920×1080), `a11y.subtitle_background` (Deckkraft 0–1),
  `a11y.speaker_names`, `a11y.sound_captions`.
- Geräusch-Untertitel: `SoundCaptionRaised(captionKey, directionKey, uncertain)` (publiziert Audio: Horror-Ereignisse unsicher, Kreatur-Zustandswechsel mit Richtung; Texte `Content/Localization/captions.tsv`). Nur bei
  `a11y.sound_captions`; Text `SubtitleFormatter.Caption` („[Schritte — hinten]“, unsicher „[Schritte?]“), eine Zeile
  oberhalb der Untertitel, 3 s (unskaliert), die neueste ersetzt die vorige.
- Choices: Buttons (max. 6) mit Tastatur-/Gamepad-Fokusnavigation (erster Button erhält Fokus nach dem Layout),
  Timeout-Balken; der Text „Schweigen in {0} s“ (`ui.story.choice_timer`) erscheint nur, wenn die Default-Option die
  Schweige-Konvention `"[…]"` nutzt. Während einer Auswahl hält das Overlay einen Input-Lock (`story.choice`).

## 9. Dokumente, Audio-Logs, Archiv

- `StoryDirector.ReadDocument(docId)`: Archiv-Eintrag, beim **ersten** Lesen die `sets`-Wirkungen des Dokuments
  (z. B. `counter.evidence_arbiter+=1`), dann `DocumentOpenRequested` → Leseansicht.
- Leseansicht: Titel, Autor, Text (Seiten zu max. 900 Zeichen an Absatz-/Zeilengrenzen), Vor/Zurück, Schließen
  (Button, Escape/Gamepad-Abbruch, Bild auf/ab). Hält einen Input-Lock (`story.document`) solange offen; Sprache wechselt live.
- `StoryDirector.PlayAudioLog(seqId, firstTimeEffect, anchor)`: spielt die Log-Sequenz, archiviert sie und wendet die
  optionale Wirkung nur beim ersten Hören an. Wiederholtes Anhören ist erlaubt.
- `DocumentArchive` (`ISaveable` „story_archive“, Version 1): Stringlisten `documents` und `logs` in Fundreihenfolge.
  Hinweis: Das **Dokument-Journal (UI, gesammelte IDs)** gehört laut ARCHITECTURE §5.6 gameplay-ai. Das Archiv hier ist
  die Story-interne Grundlage für „Wirkung nur einmal“ und verbrauchte Tapes; eine Zusammenführung mit dem Journal
  muss mit gameplay-ai abgestimmt werden (offener Punkt).

## 10. Öffentliche Komponenten (für world-environment)

| Komponente | Felder | Verhalten |
|---|---|---|
| `DocumentPickup` | `Document Id` (`doc.*`, Pflicht), `Interactable Id` (optional, Standard = Dokument-ID) | Prompt `ui.story.interact_read` (`InteractionKind.Read`). Öffnet das Dokument, bleibt in der Welt. Collider auf Layer `Interactable`. |
| `AudioLogPickup` | `Sequence Id` (`seq.*`, Pflicht), `First Time Effect` (z. B. `counter.orlik_tapes+=1`), `Consume On Pickup`, `Hide Target` (Kind-Objekt), `Audio Anchor` (optional), `Interactable Id` | Prompt `ui.story.interact_listen` (`Listen`) bzw. bei `Consume On Pickup` `ui.story.interact_pick_tape` (`PickUp`). Kein Prompt, solange das Log läuft. Verbrauchte Tapes werden nach jedem Laden anhand des Archivs aus-/eingeblendet (mit `Hide Target`; ohne kann sich das Objekt nach dem Laden eines älteren Standes nicht selbst wieder einblenden). |
| `StoryTriggerActivated` | – | Trigger-Volumen von world publizieren nur die ID; welche Sequenzen starten, entscheidet `@trigger` im Skript. |

Beide Komponenten lösen `StoryDirector` einmalig in `OnEnable` über `Game.Services` auf und allokieren in
`TryGetPrompt`/`Interact` nicht (abgesehen vom Aufbau der Leseansicht beim Öffnen).

### 10.1 UI-Theme (R-08)

Alle Story-Views (Untertitel, Geräusch-Untertitel, Entscheidungen, Leseansicht, Terminal, Tonbandanalyse, Rekorder/Funk)
tragen die öffentlichen `hb-*`-Klassen aus `docs/systems/ui.md` (`hb-subtitle`, `hb-subtitle__speaker`, `hb-text-*`,
`hb-button`, `hb-reading-view`, `hb-terminal`, `hb-panel`, `hb-meter`). Inline-Farben sind nur Fallback: Sobald der
Theme-Service die Dokumentwurzel mit `hb-root` markiert, entfernt `StoryUiTheme` sie (Prüfung höchstens 1×/s bis zur
Erkennung, ohne Allokation), damit Hochkontrast und Farbfehlsichtigkeits-Varianten greifen. Bewusst inline bleiben:
Sprecherfarben (Inhalt) und die Untertitel-Hintergrunddeckkraft (`a11y.subtitle_background`). Der Prefab-Creator setzt
`UI/Theme/HollowBelowTheme.tss` in die PanelSettings und fügt `ThemedDocument` per Typname hinzu (keine
Assembly-Referenz auf `HollowBelow.UI`). Nicht verifiziert: Darstellung in Unity.

## 11. Events des Story-Runtime (`HollowBelow.Story`, nur innerhalb story-audio)

| Event | Publisher | Empfänger |
|---|---|---|
| `SubtitleRequested(lineId, speakerName, speakerColor, text, channel, duration)` | SequencePlayer | StoryOverlay |
| `SubtitleCleared(lineId)` | SequencePlayer | StoryOverlay |
| `ChoiceRequested(token, sequenceId, optionIds, optionTexts, timeout, defaultIndex)` / `ChoiceClosed(token, chosenId, timedOut)` | SequencePlayer | StoryOverlay |
| `DocumentOpenRequested(documentId)` | StoryDirector | StoryOverlay |
| `SoundCaptionRaised(captionKey, directionKey, uncertain)` | Audio (folgt) | StoryOverlay |
| `StoryScriptEventRaised(kind Music/Event, argument, sequenceId)` | SequencePlayer | Audio (Musikzustand), Story-/Audio-Komponenten |
| `StorySequenceStarted(sequenceId, channel, priority)` / `StorySequenceEnded(sequenceId, interrupted)` | SequencePlayer | StoryDirector (Kapitel), Audio (Ducking, optional) |

Contract-Events: publiziert `StoryFlagChanged`, `StoryBeatReached`, `AutosaveRequested`, `ChapterChanged`,
`LanguageChanged`, `StressImpulse`, `PerceptionDistortionRequested`; abonniert `StoryTriggerActivated`, `PuzzleSolved`,
`SettingChanged`, `LoadCompleted` (AudioLogPickup). Services: implementiert `IStoryState`, `ILocalizationService`,
`IInteractable`; nutzt `ISaveService`, `ISettingsService`, `ITickScheduler`, `IAudioCueService`, `IPlayerLocator`,
`IPlayerInputLock` (die drei letzten optional).

## 12. Editor-Werkzeuge (`HollowBelow.Story.Editor`)

| Menü | Wirkung |
|---|---|
| Hollow Below/Story/Rebuild Content Set | schreibt `Resources/HollowBelow/StoryContentSet.asset` |
| Hollow Below/Story/Validate Content | parst wie zur Laufzeit, gibt jede Diagnose, fehlende Übersetzungen und eine Zusammenfassung aus |
| Hollow Below/Story/Create Overlay Prefab | erzeugt/aktualisiert `Resources/HollowBelow/PF_StoryOverlay_PanelSettings.asset` (Scale With Screen Size 1920×1080, Match 0,5, Sorting Order 50) und `Resources/HollowBelow/StoryOverlay.prefab` (UIDocument + StoryOverlay). Theme: `UnityDefaultRuntimeTheme`, sonst ein vorhandenes Theme, sonst wird `PF_StoryOverlay_Theme.tss` mit `@import url("unity-theme://default");` angelegt; scheitert auch das, Warnung. |

Der `StoryInstaller` instanziiert das Prefab beim Boot (DontDestroyOnLoad, nicht im Headless-/Batch-Modus). Fehlt es,
erscheint eine Warnung mit Verweis auf das Menü; die Logik läuft trotzdem (nur ohne Anzeige).

## 13. Performance-Budget

- Budget Story/Events: **≤ 0,3 ms** Main Thread (PERFORMANCE_REQUIREMENTS §3), **0 B GC pro Frame**.
- `SequencePlayer.Tick`: ohne aktive Sequenz ein Feldvergleich; sonst O(1) pro Frame (Timer, ein `IsPlaying`-Aufruf).
  Seitenlayouts werden pro Text-Instanz, VO-Cue-IDs pro Zeilen-ID beim ersten Gebrauch gecacht; Lokalisierung liefert
  vorhandene String-Instanzen. Gemessen (Konsolen-Harness, .NET 8): 0 B Allokation über ruhige Ticks einer laufenden Sequenz.
- Allokationen nur ereignisgebunden: neue Zeile beim ersten Auftreten (Layout), Choice-Schnappschuss (zwei Arrays),
  Dokument öffnen (Seiten, Seitenanzeige), Caption, Log-Meldungen.
- `StoryOverlay.Update`: nur Zahlenvergleiche und Style-Zuweisungen (Structs); Timer-Texte sind vorformatiert.
- Boot: Parsen aller Inhalte einmalig (aktuell ca. 60 Dateien); nicht im Frame-Budget.

## 14. Tests

- Engine-frei (`Story/Tests/Domain`, Harness `Story/DotNetHarness~`): Parser, Runner, StoryState, Lokalisierung,
  Formatter, Inhaltsvalidierung aller Content-Dateien, Kopplungs-Floors je Kapitel, Finale gegen `EndingResolver`.
- Kompilier-Check (lokal, außerhalb des Repos): Story- und Audio-Runtime sowie beide Editor-Assemblies gemeinsam gegen
  Unity-API-Stubs – 0 Fehler.
- Runtime-Schicht: noch keine Unity-EditMode/PlayMode-Tests. Lokal wurde die Runtime gegen API-Stubs kompiliert und
  per Konsolen-Harness durchgespielt (Trigger → Sequenz, VO/Schätzdauer, Seitenumbruch, Choice mit Token, Prioritäten,
  Bark-Pool, `PuzzleSolved`, Speichern/Laden inkl. Flag-/Kapitel-Events, Dokumente, 0 B/Tick). Das ersetzt keine
  Unity-Tests; geplant: EditMode-Tests für `StoryContentDatabase`/`SequencePlayer` mit Contract-Fakes, PlayMode-Test für
  das Overlay.

## 15. Bekannte Einschränkungen und „nicht verifiziert“

Nicht verifiziert (kein Unity-Compile in dieser Umgebung):
- Kompilierung von `HollowBelow.Story` und `HollowBelow.Story.Editor` in Unity 6.3 (nur gegen selbst geschriebene
  API-Stubs geprüft), IL2CPP-Build.
- UI Toolkit zur Laufzeit: Layout, Schriftdarstellung (abhängig vom Theme der PanelSettings), Fokusnavigation mit
  Gamepad/Tastatur, `NavigationCancelEvent`, Zusammenspiel mit dem Input-System-UI-Modul.
- Ausführungsreihenfolge `UIDocument`/`StoryOverlay` beim Instanziieren (abgefangen: Aufbau wird verschoben, bis
  `rootVisualElement` existiert).
- `AssetPostprocessor`-/Build-Preprocessor-Verhalten, Erzeugung von PanelSettings/Theme/Prefab per Menü.
- Echte VO-Längen und Lautstärken mit der Audio-Runtime; Abbruch von VO per `Stop` mit Fade.
- Frame-Kosten auf dem MacBook Neo (Budget 0,3 ms).

Offene Punkte:
- `pa`-Ortung hängt davon ab, dass world `PaSpeakerMarker` mit `Powered` korrekt setzt; ohne Marker laufen PA-Zeilen 2D.
- Unterbrochene Sequenzen werden nicht fortgesetzt; Barks während laufender Gespräche verfallen.
- Überspringen gilt zeilenweise; ganze Sequenzen lassen sich nicht überspringen (Flags/Effekte müssten sonst simuliert
  werden). Nicht verifiziert: Fokus des Skip-Empfängers mit dem Input-System-UI-Modul und Gamepad-Submit.
