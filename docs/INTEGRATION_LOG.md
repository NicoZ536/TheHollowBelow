# Integration Log

> Owner: `lead-architecture`. Chronologisch, neueste Einträge oben. Jeder Merge nach `main`, jede Integrationsstörung
> und jede Lead-Änderung an fremden Dateien wird hier festgehalten.
> Format: Datum – Ereignis – Branch/PR – Ergebnis – Prüfungen – offene Punkte.

## Verifikationsstand (Zyklus 3, main nach PR #90/#91/#93)

| Bereich | Harness (.NET) | Unity-Compile | Unity-Tests | MacBook Neo |
|---------|----------------|---------------|-------------|-------------|
| Core + Contracts 0.5.0 | ✅ 108 Tests | ⏳ H-01 | ⏳ H-03 | – |
| gameplay-ai | ✅ 123 Domain + 6 Contract-Parität | ⏳ H-01 | ⏳ H-03 | – |
| rendering-performance | ✅ 78 Tests (+ eigener Shader-/Stub-Compile-Check) | ⏳ H-01 (#89) | ⏳ H-03 | ⏳ #89 |
| story-audio | ✅ 120 Tests | ⏳ H-01 | ⏳ H-03 | – |
| world-environment | ✅ 53 Tests | ⏳ H-01 (#75) | ⏳ H-03 | – |
| qa-integration (Branch) | ❌ im Verbund: Abnahmetests referenzieren alte Rendering-Pfade (Q-08) | ⏳ | ⏳ | – |

Legende: ✅ verifiziert · ⏳ ausstehend (Task) · ❌ fehlgeschlagen

---------|----------------|---------------|-------------|-------------|
| Core + Contracts 0.2.0 (main) | ✅ 104 Tests | ⏳ H-01 | ⏳ H-03 | – |
| gameplay-ai (Branch) | ✅ 101 Tests | ⏳ H-01 | ⏳ H-03 | – |
| qa-integration (Branch) | ✅ 70 Tests | ⏳ H-01 | ⏳ H-03 | – |
| rendering-performance (Branch) | ✅ 58 Tests; eigener Compile-Check gegen UnityEngine-2021.3-Referenzen + URP-Stubs | ❌ nach Merge: doppelter Assembly-Name | ⏳ | ⏳ |
| story-audio (Branch) | ⚠️ 96 Tests nur per QA-Behelf, kein Harness (#59) | ⏳ H-01 | ⏳ H-03 | – |
| world-environment | – (nicht gepusht) | – | – | – |

Legende: ✅ verifiziert · ⚠️ teilweise · ⏳ ausstehend (Task) · ❌ fehlgeschlagen

---------|----------------|---------------|-------------|-------------|
| Core/Runtime | ✅ kompiliert, 87 Tests grün (inkl. Contracts) | ⏳ H-01 | ⏳ H-03 | – |
| Core/Engine (Bootstrap, Loop-Driver, Log-Sink) | – (engine-abhängig) | ⏳ H-01 | ⏳ H-03 | ⏳ |
| Core/Editor (ProjectSettingsGuard) | – | ⏳ H-01 | – | – |
| Contracts + Contracts.Testing | ✅ gegen UnityEngine-Stubs | ⏳ H-01 | ⏳ H-03 | – |
| Packages/manifest.json Versionen | – | ⏳ H-01 (Auflösung prüfen) | – | – |

Legende: ✅ verifiziert · ⏳ ausstehend (Task) · ❌ fehlgeschlagen

---

## 2026-12-15 – Zyklus 5: Abschluss-Merges aller Sessions, #134 entschieden
- **Gemergt (jeweils Merge-Simulation mit main und vollständig grüner CI, nur der geprüfte Commit):** #115 (gameplay G-13/G-14/HUD-Theme),
  #120 (world: Raumhall nur über story-audio, #116), #106 (QA-Infrastruktur, Benchmarks, CiBuild, Integrationszyklus), #122
  (story: Geräte, Terminals, Inhaltsansicht, HorrorDirector-Fairness, Ambience aus Layout), #128 (story S-12: Lokalisierungs-
  Abdeckungstest, der 55 `ui.interact.*`-Keys, 42 Item-Keys und 10 HUD-Keys nachgezogen hat), #132 (gameplay G-15 Taschenlampe),
  #133 (world W-13 Lichtrichtlinie), #136 (rendering R-05 Wahrnehmungseffekte, R-07 Lichtkatalog/Prefab-Generator/Nebel-Volume,
  R-02 Evaluationswerkzeuge).
- **main jetzt:** 8/8 Harnesses, **765 Tests** grün (Lead 128, Gameplay 138+9, Rendering 140, Story/Audio 150, UI 6, World 67, QA 127),
  47 Assemblies, Struktur fehlerfrei.
- **#134 entschieden:** (1) Setting-Key `app.content_warning_acknowledged` (Contracts 0.7.0). Die neue Setting-Kategorie `app.`
  ist nötig, weil story-audios Abdeckungstest `ui.*`-Literale als Text-Keys prüft. Setting- und Text-Keys teilen keine Präfixe mehr.
  (2) `Time.timeScale` gehört dem Core: `TimeScalePolicy` (Paused → 0, sonst 1), angewendet in `GameBootstrap` bei `GameStateChanged`.
  Die UI-Shell entfernt ihre eigene Zuweisung (ARCHITECTURE §5.6).
- **Nachtrag Zyklus 5:** #137 (Lead, #134) gemergt. #138 (story-audio, #135): der Abdeckungstest liest jetzt auch `UI/Localization/*.tsv` und wertet
  Literale mit `.` am Ende als Präfix. Text der Inhaltswarnung von story-audio geprüft. #139 (rendering R-06/R-10): UI-Shell mit Warnung, Hauptmenü,
  Pause und Optionen, ausschließlich über `ISessionFlow` und `IGameStateService`. Keine eigene `Time.timeScale`-Zuweisung. Keys
  `ui.shell.options.page.*` kleingeschrieben. Dazu Test `WorldFixtureFields_MatchMapping` (#123). Simuliert: **794 Tests** grün.
- **Issues geschlossen:** #13 (R-01), #14 (R-02, Messung → #129), #15 (R-03), #16 (R-04), #18 (R-06), #110 (R-10), #123, #124, #134, #135, #6 (L-06).
- **Ergebnis:** Keine offene Session-Aufgabe ist ohne Unity-Editor oder Hardware lösbar. Offen sind nur noch L-03 (nach H-01), Q-02 (nach H-03),
  die Editor-Läufe #75, #89 und #127, die Messung #129 sowie H-01 … H-05.
- **Lead-Prozessverbesserung:** Merges erfolgen nur noch mit dem simulierten Commit (`sha`-Bedingung). Zuvor konnte ein während der
  Prüfung nachgeschobener Commit mitgemergt werden (einmal bei #115 aufgetreten; nachträgliche Prüfung von main war grün).

---

## 2026-12-15 – Zyklus 4b: Merge #107/#112/#113, Konsistenz-Audit, SDK-Pin
- **Gesamt-Simulation** #106, #107, #112, #113 mit main: konfliktfrei, 47 Assemblies, 8/8 Harnesses, 672 Tests grün.
- **Gemergt nach vollständig grüner CI:** #113 (rendering, R-08 UI-Theme), #112 (gameplay, G-12 + HUD G-08), #107 (world, W-11 Gegnermarker,
  Patrouillen, Greybox-Generator W-03/04/05). **main:** 7/7 Harnesses, 545 Tests, 41 Assemblies, Struktur fehlerfrei.
- **#106 (QA) zunächst nicht gemergt:** Der Workflow `qa-static` scheiterte. Die Lead-Diagnose (SDK 11.0.100 des Runners) war nur ein
  Teil. Die Hauptursache fand QA: Die von `unzip` entpackten Referenz-DLLs hatten Dateirechte 000 (Fix: `chmod`). → **ADR-032**:
  Root-`global.json` pinnt zusätzlich .NET SDK 8.0.x. #106 wurde danach grün gemergt.
- **Konsistenz-Audit (Phase 6)** über alle Contracts auf main:
  - Jedes Service-Interface hat genau einen Produktions-Owner mit Registrierung (19/19). Ausnahme mit Absicherung: gameplay
    `SandboxWorldServices` registriert `IPowerGridService` nur, wenn keiner existiert (Testszenen-Ersatz). → G-14: auf
    Editor/Development-Builds beschränken.
  - Mehrfach-Publisher sind fachlich korrekt (`CheckpointReached`: Volumen von world + Speicherterminal von gameplay;
    `StoryTriggerActivated`: world + gameplay-Interaktionen; `NoiseEvent`: gameplay + world).
  - Events ohne Konsumenten auf main, jeweils mit offener Aufgabe hinterlegt: `EquipmentUsed` (S-10), `ContentViewRequested`/
    `AudioAnalysisChanged` (S-11), `PerceptionDistortionRequested`/`QualityTierChanged`/`PlayerVitalsChanged` (R-05), `SessionFlowFailed` (R-10),
    `HumIntensityChanged`/`PlayerRoomChanged` (S-05).

---

## 2026-12-15 – Zyklus 4: Freigabe des Nutzers, Merge #103/#105, Lead-Aufgaben L-04/L-05/L-09/L-11
- **Nutzerfreigabe:** QA-PR erlaubt, alle Sessions arbeiten ohne weitere Rückfragen durch.
- **Gemergt:** PR #103 (rendering, R-09 gfx-Keys) und PR #105 (story-audio, CueManifest lehnt nicht-endliche Zahlen ab, #104).
- **PR #106 (qa-integration):** Der eigene Workflow `qa-static` ist rot. Der Unity-Compile-Check findet die UnityEngine-Referenzen in
  GitHub Actions nicht. Merge erst nach Fix (an QA gemeldet). Alle übrigen Prüfungen sind grün.
- **L-04 Session-Flow umgesetzt** (`Assets/_Project/Flow`): engine-freier `SessionFlowController` (neues Spiel, Laden,
  Tod → neuester Checkpoint/Autosave, Fehlerpfade, Rückkehr ins Menü; schreibt nie Spielstände) mit 17 Tests, Adapter
  `SessionFlowService` auf Contracts (gegen Stubs kompiliert) und Contract `ISessionFlow` für die Menüs (R-06).
  Ein Test prüft die Fallback-Spawns gegen world-environments `FacilityLayout.json`.
- **L-05:** `ProjectSettingsGuard` validiert und setzt Layer, Kollisionsmatrix (`Contracts.Ids.GameLayers.ShouldCollide`),
  Fixed Timestep 0,02 s, Max. Timestep 0,0667 s und Auto-Sync-Transforms aus. Der Layer-Name ist jetzt **`Trigger`** (Singular),
  wie bereits in world-environments Generator verwendet; zuvor hieß er in ARCHITECTURE `Triggers`.
- **L-11 (vorgezogen):** Der Guard setzt und prüft Windows = nur Direct3D12. Das Build-Profil folgt mit QA (Q-04).
- **L-09 Kanon-Abgleich:** STORY_BIBLE (docs/narrative) ist konsistent mit GDD §3, `ZoneIds`/`ChapterIds`/`EnemyIds` und den
  Lead-Auflagen (Fichtenwald CH01, Forschungsarchiv CH04, Wartungstunnel/Stromversorgung CH06). Enden und Story-Variablen
  decken sich mit der GDD-Zusammenfassung. Keine Widersprüche.
- **Doppelungs-Prüfung:** gameplay-ai `CheckpointService.ReloadLatest()` (ungenutzt) überschneidet sich mit dem Flow-Laden.
  Der Flow lädt nach dem Tod nach derselben Regel (neuester Slot). gameplay übernimmt den Todeszähler bei `LoadCompleted` (G-13).
- **Nicht verifiziert:** Unity-Kompilierung von `ProjectSettingsGuard` (Layer-/Physik-/Windows-APIs) und `HollowBelow.Flow` (H-01).

---

## 2026-12-15 – Zyklus 3b: QA verifiziert, Spawn-ID-Schema
- **qa-integration @ 0e74a9b** (Q-08 erledigt): Lead-Simulation PR-Merge mit main ergibt keine Konflikte, Besitz 0 Verstöße, Meta/Assemblies/Layout
  fehlerfrei, **7/7 Harnesses, 566 Tests grün**. Der PR wartet ausschließlich auf die Freigabe durch den Projektinhaber (Arbeitsregel der Session).
- **Spawn-IDs:** world verwendet bereits `spawn.<zone>_<archetype>_<n>` (z. B. `spawn.z2_listener_1`). Der Contract-Kommentar
  von `EnemySpawnMarker` wurde daran angepasst, eine Umbenennung entfällt.
- world-environment und QA warten vor neuen Arbeitspaketen auf die Freigabe ihres Nutzers.

---

## 2026-12-15 – Koordinationszyklus 3: Merge rendering (#90), story-audio (#91), gameplay-ai (#93); Contracts 0.5.0
- **Simulierter Gesamt-Merge** main + gameplay + rendering + story + qa: konfliktfrei; 41 Assemblies, Meta- und Layout-Check fehlerfrei.
  Rendering ist vollständig nach `Assets/_Project/Rendering|Performance` umgezogen (#51 erledigt). Der doppelte Assembly-Name ist weg.
- **Gemergt nach grüner CI:** PR #90 (rendering-performance, 152 Dateien), PR #91 (story-audio, 363 Dateien inkl. Kanon CH00–CH07 DE/EN),
  PR #93 (gameplay-ai, 243 Dateien). **main danach:** 6/6 Harnesses, **488 Tests grün**, 35 Assemblies, Strukturprüfungen fehlerfrei.
- **qa-integration** (nicht als PR gestellt, wartet auf Nutzerfreigabe): Die Abnahmetests kompilieren Rendering-Code über die alten Pfade
  und Namensräume (`HollowBelow.Rendering.Core`). Auf dem neuen main bricht das. → Q-08.
- **Entscheidungen:** #87 (9 `gfx.*`-Keys) und #92 (`ContentViewRequested`, `AudioAnalysisChanged`) übernommen. Neu und proaktiv
  ist `IEnemySpawnMarkers`: gameplay meldete die Gegner-Spawns aus world-Markern als offen, einen Vertrag gab es noch nicht.
  Daraus wird **Contracts 0.5.0**. #88: `enableFrameTimingStats` im ProjectSettingsGuard. **ADR-031:** Windows/D3D12 wird Zweitplattform ab M2
  (Nutzerauftrag an rendering), macOS/Metal/Neo bleibt Referenz.
- **Aufgeräumt:** #79 (verwaiste .meta, auf main 0 Fehler) und #28 (W-01, durch PR #77/ADR-030) geschlossen.

---

## 2026-12-15 – Merge PR #77 (world-environment) und CI-Präzisierung PR #85
- **PR #77 gemergt:** FacilityLayout.json (8 Kanon-Zonen, 81 Räume, 87 Verbindungen), validierende Domain, Streaming, Strom,
  `IHumField` (W-08), Checkpoint- und Akustikzonen-Trigger und `SurfaceIds`/PM_-Bibliothek (W-09), Benchmark-Pfade (W-10),
  `IWorldLayoutQuery`, Greybox-Generator. Alle Review-Punkte erfüllt: Harness committet (53 Tests), `ZoneAmbienceDirector` entfernt,
  Contract-`PlayerRoomChanged`. Simulierter Merge mit main: Meta/Assemblies/Layout 0 Fehler, Harnesses grün.
  Geschlossen: #29, #33, #34, #54, #67, #68, #73. Unity-Ausführung offen (#75, human-required).
- **PR #85:** Harness-Abdeckung wird per MSBuild-Compile-Items exakt geprüft (vorher falsch-rot bei relativen Pfaden).
- **story-audio:** Branch strukturell konform, 117/118 Tests grün (fehlende Cues für CH04/CH05 im Manifest). PR folgt nach Abschluss
  der Story-Runtime und grünem Manifest-Test; unfertiger Unity-Code wird bewusst nicht nach main gegeben (akzeptiert).

---

## 2026-12-15 – Zyklus 2d: Lead-Fehler in `.gitignore` behoben
- **Befund (über Rückmeldung world-environment und QA-Issues #59/#80):** `.gitignore` ignorierte `*.csproj` mit Ausnahme nur für
  `Tools/**`. Harness-Projekte unter `Assets/**/DotNetHarness~/` (Konvention aus AGENT_PROTOCOL §8) wurden dadurch **still nicht
  committet**. Folge: world-environment (PR #77) und vermutlich story-audio erschienen ohne Harness, die CI war rot, obwohl
  die Sessions die Harnesses angelegt hatten. gameplay-ai war nicht betroffen, weil sein Projekt vor der Foundation committet wurde.
- **Fix:** Ausnahme `!Assets/**/DotNetHarness~/**/*.csproj` (+ `.sln`). Sessions müssen ihr Harness-Projekt nach dem Merge
  von main einmal `git add`-en.
- **QA:** Branch `agent/qa-integration` @ c203f9b ist vollständig grün (ownership 0, meta 0, Harnesses grün). QA stellt den PR
  erst nach ausdrücklicher Zustimmung des Projektinhabers (Arbeitsregel der Session) → Entscheidung beim Nutzer.

---

## 2026-12-15 – Zyklus 2c: world-environment liefert (PR #77), Contracts 0.4.0
- **PR #78** (Contracts 0.3.0, ADR-029) gemergt.
- **world-environment PR #77:** `FacilityLayout.json` mit 8 Kanon-Zonen, 81 Räumen und 87 Verbindungen, validierende Domain
  (`HollowBelow.World.Domain`), Streaming, Strom, Spawns, Trigger, Licht-Controller, Greybox-Generator, Doku. Besitz- und
  Layout-konform, main mergt konfliktfrei. **CI rot, zu Recht:** `World/Tests/Domain` wird von keinem Harness-Projekt erfasst;
  die 40 Tests liefen nur lokal. Zusätzlich doppelte Ambience-Wiedergabe (`ZoneAmbienceDirector` registriert, Konflikt mit S-05).
  → Review „Changes requested“.
- **Issue #76 entschieden (ADR-030):** FacilityLayout.json ersetzt ZoneDefinition-SOs; `PlayerRoomChanged` und
  `IWorldLayoutQuery` (Schlossdaten aus einer Quelle) in Contracts **0.4.0**; Ambience nur bei story-audio.

---

## 2026-12-15 – Zyklus 2b: Rückmeldungen der Sessions, Contracts 0.3.0
- **Eingang:** story-audio übernimmt die Ada-Bibel inkl. Auflagen (Fichtenwald CH01, Archiv CH04, Wartung/Strom CH06) und
  wünscht Gegner-Zustandsevents. gameplay-ai hat Listener/Watcher/Hunter bereits auf gemeinsamem Brain (9 Zustände) und
  schlägt vor, Spannung und Taktung selbst zu planen. QA meldet #52 umgesetzt und wartet mit dem PR auf eine Freigabe.
- **Konflikt:** zwei Taktgeber (gameplay-Spannungsmodell vs. story-HorrorDirector/TensionModel) → **ADR-029**: gameplay-ai ist
  einziger Taktgeber (`TensionPhaseChanged`), story-audio wählt aus, platziert und führt die Horror-Ereignisse aus.
  `EnemyStateChanged` wandert in die Contracts (Werte = gameplay `EnemyStateId` + `Listen`).
- **Zonen-IDs:** Contracts-0.2.0-IDs bleiben verbindlich; feinere Teilzonen beantragt world-environment per interface-change.
- **Prüfung:** Lead-Harness 105 Tests; gameplay-Branch gegen 0.3.0 kompiliert ohne Namenskollision, 114 Tests grün.
- **Klarstellung an QA:** PRs nach main sind ohne Nutzerfreigabe erwünscht; der Lead reviewt und merged (AGENT_PROTOCOL §7).

---

## 2026-12-15 – Koordinationszyklus 2: Story-Kanon, Contracts 0.2.0, Doppelungen aufgelöst
**Geprüft:** TASK_BOARD, INTEGRATION_LOG, alle Branches (6 Agent-Branches, 3 `claude/*`), PRs (#49, #50 gemergt, keine offenen),
Issues (#56–#60 neu von QA), Session-Status. Gesamt-Merge-Simulation zweimal (13:45 und 14:00 UTC).

**Befunde**
1. **Story-Konflikt:** story-audio hatte eine vollständige eigene Story-Bibel (Ada Kessler/Kaltbrunn) erstellt. Sie widersprach
   dem GDD-Rahmen des Leads und war bereits in Dialog, Dokumente und Audio-Architektur eingeflossen. gameplay-ai baute
   „3 Kreaturen“, world-environment Level-Blockouts – beide ohne gemeinsame Basis.
2. **Doppel-Implementierungen:** Kalibrierungs- vs. Abnahme-Benchmark und `FrameStatistics` (rendering/QA), Checkpoint-Speichern
   (gameplay) vs. geplanter Session-Flow (lead), `CouplingModel` (story) vs. Spielerzustand (gameplay), `MiniJson`-Kopie (story),
   PlayerPrefs-Persistenz (rendering) vs. `ISettingsService`, Rätsel (gameplay) vs. Terminals (story), AI-Director vs. HorrorDirector.
3. **Undefinierte Abhängigkeiten:** Kopplung, Hum-Feld/Quiet Rooms, Zonen-/Kapitel-/Gegner-IDs, Raumakustik-Zonen, Gegnernähe
   (Hunter-Funk), Feldrekorder-Eingabe, Rätselstatus für Terminals, Checkpoint-Trigger.
4. **Struktur:** rendering-performance weiterhin unter `Assets/HollowBelow/` (doppelter Assembly-Name `HollowBelow.Rendering` →
   Unity-Compile-Fehler nach Merge). story-audio hat nach Lead-Nachricht korrekt nach `_Project`/`docs/narrative` umgezogen.
   QA hat versehentlich `AGENT_PROTOCOL.md`/`INTEGRATION_LOG.md` per Suchen/Ersetzen geändert.
5. **CI-Lücken (eigene):** gameplay-Harness (NUnitLite) lief unter `dotnet test` mit 0 Tests „grün“; story-Tests in keiner CI (#59);
   Ordner-.meta des eigenen Wurzelordners im Ownership-Check abgelehnt (#56).

**Entscheidungen** (DECISIONS.md): ADR-020 Story-Kanon story-audio (Auflagen: Waldregion, Archiv, Wartungstunnel/Stromversorgung) ·
ADR-021 Kopplung bei gameplay, Hum-Feld bei world · ADR-022 CheckpointService einziger Save-Schreiber, Flow lädt nur ·
ADR-023 Rätsel gameplay / Terminals story · ADR-024 Feldrekorder & Funk story über `EquipmentUsed` · ADR-025 AI-Director vs.
HorrorDirector (Phantome ohne `NoiseEvent`) · ADR-026 eine Projektwurzel, Session-Harnesses · ADR-027 Interface-Gate ·
ADR-028 Benchmark-Abgrenzung + gemeinsame `FrameTimeStatistics`. Offene Nutzerentscheidung OPEN-06 (Story-Kanon bestätigen).

**Umgesetzt (Lead):** Contracts **0.2.0** (additiv; Changelog ARCHITECTURE §9) mit Fakes und Tests · `Core.Diagnostics.FrameTimeStatistics`
· CI: `check_repo.py layout`, `run_harnesses.py` erkennt Null-Test-Läufe und nicht abgedeckte `Tests/Domain`-Bereiche, Ownership-Fix #56 ·
GDD v1.1, Project Bible v1.1, ARCHITECTURE v1.1 (§5.5 Kapitel↔Zonen, §5.6 Querschnitts-Owner), PERFORMANCE v1.1 (BM-07/08, #60) ·
Task-Board, Briefings · Issues: 13 neue Aufgaben (#61–#73), 27 aktualisiert.

**Simulation 14:00 UTC:** konfliktfrei; 333 Tests grün in 4 Harnesses (Lead 104, Gameplay 101, QA 70, Rendering 58).
Rot: rendering (Struktur, #51), story (Harness fehlt, #59). world-environment hat weiterhin nichts gepusht.

**Ehrlicher Status:** Keine Zeile Unity-abhängiger Code ist bisher im Unity Editor kompiliert worden (H-01, H-03 offen).
rendering-performance prüft eigenständig gegen UnityEngine-2021.3-Referenzassemblies + URP-Stubs – nützlich, aber kein Ersatz.

---

## 2026-12-15 – Foundation gemergt, Sessions koordiniert, CI für Session-Harnesses (PR #49, PR #50)
- **PR #49** (Foundation) nach grüner CI (`Structure`, `Engine-free C#`) per Merge-Commit `4b8030e` auf `main`.
  Branches `agent/world-environment` und `agent/story-audio` auf main-Stand angelegt; `agent/gameplay-ai`,
  `agent/rendering-performance`, `agent/qa-integration` existierten bereits (nicht verändert).
- **Neuer Befund gameplay-ai** (3 Commits, ~7.700 Zeilen): Code in `Gameplay/Runtime` (liegt damit in `HollowBelow.Gameplay`),
  Tests in `Gameplay/Tests/Domain` ohne Test-asmdef, keine `.meta`, eigener Harness `Gameplay/DotNetHarness~`,
  eigene Checkpoint-Speicherung (Doppelung zu `ISaveService`).
- **Simulierter Gesamt-Merge** main + qa + rendering + gameplay: konfliktfrei; Harnesses 4/4 grün (87 + 56 + 40 + Gameplay-Runner);
  Meta-Check 74 Fehler (fehlende `.meta` bei gameplay/rendering); Assembly-Regeln 0 Fehler.
- **PR #50:** CI führt alle Session-Harnesses (`*Tests.csproj`) über `Tools/ci/run_harnesses.py` aus; Lead-Harness testet nur
  Core/Contracts; `.gitignore` deckt alle Harness-Build-Ausgaben ab.
- **Umgebungsbefund:** Der Git-LFS-Host ist aus Cloud-Sessions gesperrt – LFS-Binärdateien können von dort nicht gepusht werden
  (ein versehentlich mitcommitteter Harness-Build wurde dadurch abgewiesen und vor dem Push entfernt). Binär-Assets kommen
  ausschließlich vom Menschen (ASSET_PIPELINE §8).
- **Koordination:** Integrations-Issues #51 (rendering), #52 (qa), #53 (gameplay), #54 (world), #55 (story) angelegt; allen fünf
  Sessions wurde eine Nachricht mit Merge-Anweisung, Briefing, Prüfbefehlen und spezifischen Angleichungen zugestellt.
- **Entscheidung Journal/Dokumente:** Journal-Modell (gesammelte Dokument-IDs) bleibt bei gameplay-ai; Dokumentinhalte,
  Leseansicht und Lokalisierung liefert story-audio (S-07).

---

## 2026-12-15 – Parallelstart erkannt: qa-integration und rendering-performance vor der Foundation
- **Befund:** `agent/qa-integration` (2 Commits) und `agent/rendering-performance` (1 Commit) wurden vom leeren
  Initial-Commit aus begonnen, bevor Architektur und Protokoll existierten.
- **Konfliktanalyse (Test-Merge gegen die Foundation; nach Anpassung mergen beide Branches konfliktfrei):**
  - qa-integration: Add/Add-Konflikte bei `Assets/_Project/QA.meta`, `QA/Runtime` (zwei asmdefs in einem Ordner wären ein
    Unity-Fehler) und `.github/workflows/unity-ci.yml`. QA-Tooling (`Tools/qa`, `docs/qa`, `qa-static.yml`,
    `Tools/DotNetHarness/QA.Tests`, `QA_REPORT.md`) lag außerhalb der Besitzregeln.
  - rendering-performance: Code unter zweiter Wurzel `Assets/HollowBelow/Rendering/` ohne `.meta`-Dateien, eigene
    Test-Harness `Tools/RenderingCoreTests`.
- **Lösung durch Lead (Foundation angepasst, keine fremden Branches verändert):** QA-Gerüst und `unity-ci.yml` aus der
  Foundation entfernt (QA-Versionen werden übernommen); Besitzregeln um QA-Tooling und `Tools/RenderingCoreTests`
  erweitert; `.gitignore` erlaubt `Tools/**/*.csproj`.
- **Offene Angleichungen (Issues an die Sessions):** rendering-performance verschiebt nach `Assets/_Project/Rendering/`
  (engine-freie Teile nach `Rendering/Domain`), erzeugt `.meta`-Dateien und mergt main.
  qa-integration mergt main, verschiebt `QA_REPORT.md` nach `docs/qa/` und richtet Benchmark/Perf-Aufzeichnung an
  `IPerformanceMonitor` (R-04) aus; doppelte `FrameStatistics` (QA und Rendering) werden zusammengeführt.

---

## 2026-12-15 – Projektgrundlage (L-01, L-02, L-07)
- **Branch:** `agent/lead-architecture` → `main`, PR #49 (Merge durch Lead nach grüner `repo-checks`-CI).
- **Inhalt:** Unity-6.3-Projektgerüst (Manifest, ProjectVersion), Bereichsstruktur mit Owner-READMEs, 15 Assembly-Definitionen
  (inkl. Contracts.Testing; QA-Bereich bewusst ausgespart, s. u.), Core-Framework (EventBus, ServiceRegistry, Installer-Discovery, Log, StableIds, MiniJson,
  Save-System mit atomarem Schreiben und Backup-Fallback, Settings, GameStateMachine, TickScheduler), Unity-Hosting
  (GameBootstrap, GameLoopDriver, UnityLogSink, Save-Extensions), Editor-Guard für Projekteinstellungen, Contracts 0.1.0,
  Fakes für alle Contracts, Meta-Generator/-Prüfer, CI (repo-checks; `unity-ci.yml` gehört qa-integration), Issue-/PR-Vorlagen, alle Projektdokumente,
  Briefings und Statusvorlagen für sechs Sessions.
- **Prüfungen:** `dotnet test` (netstandard2.1/C# 9) 87/87 grün · Meta-Check 0 Fehler · Assembly-Regeln 0 Fehler
  (Negativtests: fremde Referenz und Domain→Contracts werden erkannt).
- **Nicht verifiziert:** Kompilierung der engine-abhängigen Teile in Unity (Core/Engine, Core/Editor) und die Auflösung
  der Paketversionen → H-01/L-03. Unity-CI (Workflow von qa-integration) ohne Lizenz-Secrets inaktiv → H-03.
- **Bekannte Annahmen:** MacBook-Neo-Display mit 60 Hz (nicht verifiziert); Paketversionen (Input System 1.14.0,
  AI Navigation 2.0.0, Test Framework 1.6.0, URP 17.3.0) ggf. vom Editor angepasst → resultierendes Manifest übernehmen.
