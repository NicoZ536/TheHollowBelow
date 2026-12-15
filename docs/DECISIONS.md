# Architekturentscheidungen (ADR-Log)

> Owner: `lead-architecture`. Neue Vorschläge per Issue (Label `architecture` oder `interface-change`).
> Status: **Akzeptiert**, **Vorläufig** (muss bis zu einem Termin bestätigt werden), **Ersetzt**, **Offen** (Entscheidung des Nutzers nötig).
> Neue ADRs werden unten angehängt; alte nie gelöscht, sondern als „Ersetzt durch ADR-x“ markiert.

---

### ADR-001 – Unity 6.3 LTS mit Universal Render Pipeline
**Status:** Akzeptiert (2026-12-15)
**Kontext:** Repository war leer; keine technischen Vorgaben, die dagegen sprechen. Ziel: fotorealistisch, aber ≥ 30 FPS
auf einer 5-Core-Mobile-GPU (A18 Pro) mit 8 GB Unified Memory.
**Entscheidung:** Unity 6.3 LTS (Editor 6000.3.30f1, Stand 03.12.2026, Support bis Dez. 2027) mit URP 17.3.
HDRP ist ausgeschlossen (zu teuer für die Ziel-GPU, auf Metal-Mobile-GPUs nicht sinnvoll). Patch-Updates innerhalb
6000.3 entscheidet der Lead; Wechsel des Minor-Releases nur per neuem ADR.
**Konsequenzen:** Fotorealismus entsteht über Materialqualität, gebackenes Licht, gezielte Echtzeitschatten,
Post-Processing und Art Direction (Dunkelheit, Nebel), nicht über teure Echtzeit-GI.

### ADR-002 – Nur macOS/Apple Silicon und Metal
**Status:** Ersetzt durch ADR-031 (Zweitplattform Windows)
**Entscheidung:** Build-Ziel macOS Standalone, Architektur arm64 (Apple Silicon nativ), Graphics API ausschließlich
Metal (Auto Graphics API aus). Durchgesetzt von `ProjectSettingsGuard` (Menü *Hollow Below/Project/…*).
**Konsequenzen:** Texturkompression BC (Apple Silicon unterstützt BCn unter macOS); Shader-Varianten nur für Metal.

### ADR-003 – URP Forward+ als Rendering Path
**Status:** Vorläufig – Bestätigung durch rendering-performance bis Ende M0 (Task R-02)
**Kontext:** Korridore mit vielen kleinen Lichtquellen; Forward+ hebt das Pro-Objekt-Lichtlimit auf. Deferred/Deferred+
kann auf Apple-TBDR-GPUs dank Native RenderPass ebenfalls effizient sein.
**Entscheidung:** Start mit Forward+. rendering-performance misst Forward+ gegen Deferred+ in einer repräsentativen
Korridorszene auf dem MacBook Neo und bestätigt oder ersetzt dieses ADR.

### ADR-004 – Composition Root, explizite Service-Registry und typisierter Event-Bus
**Status:** Akzeptiert
**Kontext:** Sechs parallel arbeitende Sessions brauchen lose Kopplung ohne gegenseitige Code-Abhängigkeiten.
**Entscheidung:** Eigene, kleine Infrastruktur in `HollowBelow.Core`: `ServiceRegistry` (ein Contract = eine
Implementierung), Installer per Assembly-Attribut, `EventBus` mit struct-Events (allokationsfrei), `TickScheduler`.
Kein DI-Framework (Zenject/VContainer), keine Singletons pro System.
**Begründung:** Keine Zusatzpakete, vollständig testbar, explizit lesbar, deterministische Initialisierung.

### ADR-005 – Engine-freier Kern und .NET-Harness
**Status:** Akzeptiert
**Kontext:** Cloud-Sessions haben keinen Unity Editor. Logik muss trotzdem kompiliert und getestet werden.
**Entscheidung:** `HollowBelow.Core` und alle `<Area>/Domain`-Assemblies sind engine-frei (`noEngineReferences`).
`Tools/DotNetHarness` kompiliert sie mit netstandard2.1/C# 9 (wie Unity 6) und führt die NUnit-Tests aus
`<Area>/Tests/Domain` aus – dieselben Tests laufen in Unity als EditMode-Tests. `HollowBelow.Contracts` darf aus
UnityEngine nur `Vector3`, `Quaternion`, `Transform` verwenden (Harness enthält dafür minimale Stubs).
**Konsequenzen:** Systeme trennen Regeln (Domain) von Darstellung (MonoBehaviour-Adapter).

### ADR-006 – IL2CPP, .NET Standard 2.1, C# 9, Incremental GC
**Status:** Akzeptiert
**Entscheidung:** Scripting Backend IL2CPP, API-Level .NET Standard 2.1, Incremental GC an, Managed Stripping „Low“,
eigene `link.xml` je Bereich (Installer werden per Reflection gefunden).

### ADR-007 – Unity Input System
**Status:** Akzeptiert
**Entscheidung:** `com.unity.inputsystem` 1.14, „Active Input Handling“ = Input System Package (New). Ein zentrales
Actions-Asset (Owner gameplay-ai), Rebinding via JSON-Overrides in den Settings.

### ADR-008 – Unity AI Navigation, eigene KI-Logik
**Status:** Akzeptiert
**Entscheidung:** `com.unity.ai.navigation` 2.0 (NavMeshSurface, Links, Modifiers). Keine KI-Frameworks von
Drittanbietern; hierarchische Zustandsautomaten als testbare Domain-Logik.

### ADR-009 – CI-Strategie
**Status:** Akzeptiert
**Entscheidung:** `repo-checks.yml` läuft immer (Metas, Assembly-Regeln, Dateibesitz, .NET-Harness).
`unity-ci.yml` (GameCI) kompiliert und testet in Unity, sobald Lizenz-Secrets hinterlegt sind; ohne Secrets wird der
Job sichtbar übersprungen – nie falsch-grün.

### ADR-010 – UI Toolkit für Laufzeit-UI
**Status:** Akzeptiert
**Entscheidung:** Menüs, HUD, Untertitel mit UI Toolkit (UXML/USS). Kein uGUI/TextMeshPro, um Pakete und Draw Calls
zu sparen. Diegetische UI (Monitore in der Welt) als Render-Texturen nur wo nötig.

### ADR-011 – Additives Szenen-Streaming ohne Addressables
**Status:** Vorläufig – Neubewertung bei M1 anhand gemessener Speicherwerte
**Entscheidung:** Zonen als additive Szenen in den Build Settings, `LoadSceneAsync`/`UnloadSceneAsync`, max. 3 Zonen
gleichzeitig. Addressables werden erst eingeführt, wenn Messungen zeigen, dass Speicher/Ladezeiten anders nicht
erreichbar sind.

### ADR-012 – Eigenes JSON-Speicherformat
**Status:** Akzeptiert
**Entscheidung:** `SaveJsonCodec` (versioniert, typisierte Werte, deterministisch) + atomares Schreiben mit Backup.
Kein BinaryFormatter (unsicher/veraltet), kein JsonUtility (keine Dictionaries), kein Zusatzpaket.

### ADR-013 – Eigene Lokalisierungstabellen
**Status:** Akzeptiert
**Entscheidung:** Deutsch und Englisch über eigene String-Tabellen (Owner story-audio, Format in `docs/systems/story.md`),
Zugriff über `ILocalizationService`. Das Unity-Localization-Package wird nicht verwendet (Umfang, Abhängigkeiten).

### ADR-014 – Keine Bootstrap-Szene
**Status:** Akzeptiert
**Entscheidung:** `GameBootstrap` startet per `RuntimeInitializeOnLoadMethod(BeforeSceneLoad)`. Jede Szene ist direkt
spielbar; statische Zustände werden bei `SubsystemRegistration` zurückgesetzt (kompatibel mit deaktiviertem
Domain Reload).

### ADR-015 – Branch-, Besitz- und Merge-Modell
**Status:** Akzeptiert
**Entscheidung:** Ein Branch pro Session (`agent/<rolle>`), Dateibesitz per `Tools/ci/ownership.json` (CI-geprüft),
keine gemeinsam beschriebenen Dokumente, Merge nach `main` nur durch den Lead mit Merge-Commit.

### ADR-016 – Keine Schusswaffen
**Status:** Akzeptiert (Design)
**Entscheidung:** Der Spieler kämpft nicht. Werkzeuge: Taschenlampe, Leuchtfackeln (kurzzeitiges Vertreiben),
Wurfobjekte (Ablenkung), Verstecke, der „Tuner“ (GDD §6.5). Stärkt Säule 3 (Verletzlichkeit) und spart Systeme
(Ballistik, Gegner-Trefferzonen, Munitionsökonomie).

### ADR-017 – Git LFS für Binärdateien
**Status:** Akzeptiert
**Entscheidung:** Binäre Assets laut `.gitattributes` über Git LFS. Unity-YAML als Text (Force Text) mit
UnityYAMLMerge lokal. Hinweis: LFS-Kontingent des GitHub-Kontos beachten (Human-Task H-05).

### ADR-018 – Physik mit 50 Hz
**Status:** Akzeptiert
**Entscheidung:** Fixed Timestep 0,02 s, Maximum Allowed Timestep 0,0667 s, Auto Sync Transforms aus.
Der Spieler nutzt den `CharacterController` (kein Rigidbody), Physikobjekte sind sparsam (≤ 30 aktive Rigidbodies).

### ADR-019 – Quality-Tiers mit Neo-Referenz
**Status:** Akzeptiert
**Entscheidung:** Tiers Low/Medium/High/Ultra; **Medium** ist die Referenz für das MacBook Neo und muss ≥ 30 FPS
halten. Inhalte und Budgets: PERFORMANCE_REQUIREMENTS §4.

### ADR-020 – Story-Kanon: Story-Bibel von story-audio ersetzt den GDD-Story-Rahmen
**Status:** Akzeptiert (2026-12-15, Koordinationszyklus 2)
**Kontext:** story-audio hat parallel eine vollständige Story-Bibel (Ada Kessler, Grube Kaltbrunn, Aldane-Institut,
TESTAMENT/INSCRIPTION/CHOIR, Kapitel CH00–CH07, vier Enden), drei Kapitel Dialog, 30 Dokumente und eine
Audio-Architektur erstellt. Der Lead-Rahmen im GDD (Adrian/Miriam/Lena, Tuner) widersprach dem vollständig.
**Entscheidung:** Kanon ist die Story-Bibel von story-audio (Ziel: `docs/narrative/STORY_BIBLE.md`). GDD §3–§7, §12 und
die Project Bible verweisen darauf und fassen zusammen. Auflagen des Leads: (1) Die Grube liegt in einer abgelegenen
bewaldeten Region (CH01 beginnt im Wald). (2) Stromversorgung, Wartungstunnel und Forschungsarchiv sind spielbare Orte
(Archiv in CH04, Tunnel und Stromversorgung in CH06).
**Begründung:** Ausgereifter, vermeidet Genre-Klischees, macht Klang konsequent zur Spielmechanik (Säule 4), Inhalte
existieren bereits. Der verworfene Rahmen hatte keine Implementierung.
**Konsequenzen:** Gegner werden Listener/Watcher/Hunter (`EnemyIds`), Zonen werden neu geschnitten (`ZoneIds`), der Tuner
entfällt, neu sind Kopplung (ADR-021), Feldrekorder, Funkgerät und Quiet Cap.

### ADR-021 – Kopplung: autoritativer Wert bei gameplay-ai, Hum-Feld bei world-environment
**Status:** Akzeptiert
**Entscheidung:** `ICouplingState` (Contracts.Coupling) implementiert gameplay-ai. Der Wert gehört zum Spielerzustand,
wird mit dem Spieler gespeichert und durch die Quiet Cap gedämpft. Eingaben kommen aus `IHumField` (world-environment:
Hum-Präsenz, Quiet Rooms, globale Intensität) und aus dem Story-Floor (story-audio: `SetStoryFloor`). Schwellen sind
zentral (`CouplingThresholds`). Das `CouplingModel` von story-audio dient nicht als zweite Wahrheit; Audio liest
`ICouplingState` und `CouplingChanged`.

### ADR-022 – Speichern: CheckpointService von gameplay-ai ist alleiniger Schreiber
**Status:** Akzeptiert
**Kontext:** gameplay-ai hat einen CheckpointService (Sicherheitsprüfung, Mindestintervall, manuelle Saves). L-04
(Session-Flow) hätte dasselbe doppelt gebaut.
**Entscheidung:** Nur der CheckpointService ruft `ISaveService.Save` für die Slots `autosave`/`checkpoint`/`slot_n` auf
(`Contracts.Flow.SaveSlots`). Andere fordern Saves über `AutosaveRequested` oder `CheckpointReached` (Contract; Trigger
platziert world-environment) an. Der Lead-Session-Flow (L-04) lädt nur: neues Spiel, Laden, Tod → Checkpoint.

### ADR-023 – Rätsel bei gameplay-ai, Terminals bei story-audio, Verbindung über `IPuzzleQuery`
**Status:** Akzeptiert
**Entscheidung:** Die Rätsellogik bleibt im PuzzleRegistry von gameplay-ai. Lesezugriff erfolgt über `IPuzzleQuery`,
das Ereignis `PuzzleSolved` meldet Lösungen. Terminals (Login, Inhalte, VOX-Konsole, Ansicht) gehören story-audio
(TerminalModel). Wirkungen in der Welt laufen über Contracts: Story-Flags, die Türen prüfen, und `IPowerGridService`.
Keine Session baut eine zweite Rätsel- oder Terminal-Logik.

### ADR-024 – Geräte: Feldrekorder und Funkgerät bei story-audio, Eingabe über `EquipmentUsed`
**Status:** Akzeptiert
**Entscheidung:** Inventar, Ausrüsten und die Eingabebelegung liegen bei gameplay-ai. Für `item.field_recorder` und
`item.radio` publiziert gameplay-ai `EquipmentUsed` (Primary/Secondary/Toggle mit Phase). story-audio implementiert
Aufnahme, Wiedergabe, Spektrogramm und Funk. Die Wiedergabe ist ein realer Klang und publiziert `NoiseEvent`. Die Quiet Cap
(`item.quiet_cap`) setzt gameplay-ai selbst um (Dämpfung der Kopplung); Audio reagiert auf `CouplingChanged.IsDampened`.

### ADR-025 – Zwei Direktoren mit getrennten Zuständigkeiten
**Status:** Akzeptiert
**Entscheidung:** Der AI-Director (gameplay-ai) steuert ausschließlich reale Gegner. Er publiziert `ThreatLevelChanged`
und `NearestEnemyChanged`. Der HorrorDirector (story-audio) steuert Phantom- und Mehrdeutigkeits-Ereignisse.
Phantome publizieren **niemals** `NoiseEvent`, Gegner hören sie also nicht. Ab `ThreatLevel.Searching` unterdrückt der
HorrorDirector neue Phantome (Fairness: echte Gefahr bleibt lesbar).

### ADR-026 – Eine Projektwurzel, keine Groß-/Kleinschreibungs-Kollisionen, Session-Harnesses
**Status:** Akzeptiert
**Kontext:** rendering-performance und story-audio legten `Assets/HollowBelow/…` an, story-audio zusätzlich `Docs/` und
`Content/` im Root. `Docs/` und `docs/` verschmelzen auf macOS-Dateisystemen. rendering-performance erzeugte dadurch einen
doppelten Assembly-Namen `HollowBelow.Rendering` (Unity-Compile-Fehler).
**Entscheidung:** Erlaubt sind nur `Assets/_Project/` und `Assets/ThirdParty/` sowie die Root-Einträge aus ARCHITECTURE §3.1.
Die CI prüft das (`check_repo.py layout`). Erzählinhalte (Dialogskripte, Dokumente) liegen unter `Assets/_Project/Story/Content/`,
Doku unter `docs/narrative/` und `docs/systems/`. Jede Session darf einen eigenen .NET-Harness betreiben (`*Tests.csproj`).
Die CI führt alle aus und schlägt fehl, wenn ein Projekt null Tests ausführt (ein NUnitLite-Runner meldete zuvor falsch-grün).

### ADR-027 – Interface-Gate
**Status:** Akzeptiert
**Entscheidung:** Arbeit, die eine noch nicht definierte Schnittstelle einer anderen Session braucht, beginnt nicht.
Die Session eröffnet ein `interface-change`-Issue. Der Lead definiert den Vertrag in Contracts (neue MINOR-Version),
danach wird gebaut. Issues mit offener Schnittstelle tragen das Label `blocked` und im Titel `[Schnittstelle offen]`.
Stand Zyklus 2: Alle M0/M1-Abhängigkeiten sind durch Contracts 0.2.0 definiert; kein Issue ist interface-gesperrt.

### ADR-028 – Benchmark-Abgrenzung und gemeinsame Frame-Statistik
**Status:** Akzeptiert (Zyklus 2, Issues #57, #60)
**Kontext:** rendering-performance und qa-integration haben unabhängig je einen Benchmark-Runner, einen Soak-Test und
eine `FrameStatistics`-Klasse gebaut.
**Entscheidung:**
- **rendering-performance:** spielerseitiger **Kalibrierungs-Benchmark** für die automatische Grafikoptimierung (R-03).
  Dazu gehören die prozedurale Benchmark-Szene, Cold/Warm-Läufe, Empfehlung und gekappte Validierung mit Fallback-Leiter.
  Neu: ehrliches Signal „Ziel unerreichbar“ und weitere Reduktion auf dem MacBook Neo nach fehlgeschlagener Validierung.
  Kein eigener Soak-Test.
- **qa-integration:** **Abnahme-Benchmarks** BM-01 … BM-08 in echten Zonen mit Kamerapfaden, Soak- und Thermiktests,
  CLI, Berichte gegen PERFORMANCE_REQUIREMENTS §10.2. Die prozedurale Szene von rendering darf QA als öffentliches Asset
  nutzen, bis die Zonen existieren.
- **Gemeinsame Statistik:** `HollowBelow.Core.Diagnostics.FrameTimeStatistics` (übernommen aus der QA-Implementierung, gleiche
  Definitionen: 1-%-Low = Mittel der langsamsten ⌊1 %⌋ Frames, lineare Perzentile). Beide Sessions löschen ihre Kopie.
  `IPerformanceMonitor` (rendering) nutzt sie ebenfalls.
- Persistenz von Grafik-Einstellungen nur über `ISettingsService` + `SettingKeys` (kein PlayerPrefs).

### ADR-029 – Spannungsmodell bei gameplay-ai, Horror-Ausführung bei story-audio; Gegnerzustände als Contract
**Status:** Akzeptiert (Zyklus 2b; ergänzt ADR-025)
**Kontext:** gameplay-ai baut laut Auftrag ein Spannungsmodell (Ruhe/Aufbau/Höhepunkt/Erholung) mit Event-Scheduling.
story-audio hat einen HorrorDirector mit eigenem TensionModel. Das wären zwei Taktgeber. story-audio braucht außerdem
Gegnerzustände, um Atem und Stimme zustandsabhängig und ortbar zu machen.
**Entscheidung:**
- **Einziger Taktgeber:** das Spannungsmodell von gameplay-ai publiziert `TensionPhaseChanged` (Calm/BuildUp/Peak/Relief + Intensität).
- **HorrorDirector (story-audio)** entscheidet Auswahl, Zeitpunkt innerhalb des Phasenbudgets und Platzierung der Phantom- und
  Mehrdeutigkeits-Ereignisse und führt sie aus. gameplay-ai plant **keine** Horror-Audio-Ereignisse (kein `HorrorEventFired`).
  Das TensionModel von story-audio wird nicht als zweite Wahrheit betrieben.
- **Gegnerzustände:** `EnemyStateChanged` (Instanz-ID, Archetyp, Zustand, Follow-Transform) wandert aus `HollowBelow.AI.Brain` in
  die Contracts (Werte identisch mit `EnemyStateId`, zusätzlich `Listen`). story-audio treibt daraus Atem und Vokalisation.
  gameplay-ai spielt Fortbewegungsgeräusche (Schritte, Schlüsselbund, Schlagstock) über `IAudioCueService`.
- **Zonen-Granularität:** Die Zonen-IDs aus Contracts 0.2.0 bleiben verbindlich (Kapitel-Ebene). Braucht world-environment für
  das Streaming feinere Teilzonen (z. B. Wald und Schacht getrennt, Archiv getrennt), beantragt es zusätzliche IDs per
  `interface-change`. Der Vorschlag von story-audio wird dabei als Vorlage genutzt.

### ADR-030 – FacilityLayout.json als einzige Layoutquelle; Raum-Ereignisse
**Status:** Akzeptiert (Issue #76)
**Entscheidung:** `Resources/World/FacilityLayout.json` (Owner world-environment) ersetzt die in ARCHITECTURE §10.11 geplanten
`ZoneDefinition`-ScriptableObjects. Begründung: von Cloud-Sessions pflegbar, in Diffs reviewbar und vollständig automatisch
validiert. Ein optionaler SO-Wrapper für Inspector-Arbeit ist erlaubt. Schlossdaten von Verbindungen existieren nur dort.
gameplay-ai liest sie über `IWorldLayoutQuery` (Contracts 0.4.0). `PlayerRoomChanged` (Raum + Zone) kommt zusätzlich zu
`AudioZoneChanged`; Akustikzonen können mehrere Räume umfassen.
**Abgrenzung Ambience:** Zonen- und Raum-Ambience spielt ausschließlich story-audio (S-05). Der `ZoneAmbienceDirector` von
world-environment wird nicht registriert. world-environment liefert die Ambience-IDs je Zone als Daten.

### ADR-031 – Referenzplattform macOS/Metal, Zweitplattform Windows/D3D12
**Status:** Akzeptiert (Zyklus 3, Issue #88). Ersetzt ADR-002 teilweise.
**Kontext:** Der Auftrag des Nutzers an rendering-performance verlangt, dass das Spiel auf leistungsfähigen Macs **und
Windows-PCs** deutlich bessere Grafik zeigt. ADR-002 schloss Windows aus.
**Entscheidung:**
- **Referenz- und Abnahmeplattform** bleibt macOS arm64 mit Metal und dem MacBook Neo. Die Budgets (PERFORMANCE_REQUIREMENTS) gelten dort.
- **Zweitplattform** wird Windows x64 mit Direct3D 12, ab M2 als Build-Ziel. Die Tiers High und Ultra sind für starke Macs und PCs gedacht.
- Code bleibt API-neutral: keine Metal- oder D3D-spezifischen Pfade außerhalb der Rendering-Abstraktion. Texturkompression ist auf beiden
  Plattformen BC. Shader-Varianten werden pro Plattform budgetiert.
- `ProjectSettingsGuard` setzt und prüft die Windows-Grafik-API (nur Direct3D12). Windows-Builds kommen in die CI, wenn QA das
  Build-Profil definiert (L-11/Q-04, M2).
- Abnahme auf Windows: QA definiert in M2 eine PC-Referenzkonfiguration (OPEN-07).

### ADR-032 – .NET SDK für alle Harnesses auf 8.0.x festgelegt
**Status:** Akzeptiert (Zyklus 4)
**Kontext:** GitHub-Runner bringen neuere SDKs mit (beobachtet: 11.0.100). QAs Unity-Compile-Check scheiterte in CI. Der Lead
vermutete zunächst das SDK als alleinige Ursache. QA fand die **Hauptursache**: `unzip` entpackte die nupkg-DLLs auf dem Runner mit
Dateirechten 000 (MSB3246 „inaccessible“), behoben per `chmod` in `run.sh`. Unabhängig davon dürfen Ergebnisse nicht vom
SDK des Runner-Images abhängen.
**Entscheidung:** Die Root-`global.json` pinnt das SDK auf 8.0.x (`rollForward: latestFeature`). Jeder Workflow, der `dotnet` aufruft,
installiert vorher `actions/setup-dotnet` mit `8.0.x`. Ein Wechsel auf ein neueres SDK erfolgt nur per ADR, zusammen mit einem Lauf
aller Harnesses.

---

## Offene Entscheidungen (Nutzer)

| ID | Frage | Auswirkung | Vorschlag des Leads |
|----|-------|-----------|---------------------|
| OPEN-01 | Bundle Identifier und Firmenname (`com.<firma>.thehollowbelow`) | Signierung/Notarisierung, Speicherpfad | bis M1 festlegen |
| OPEN-02 | Sprachaufnahmen: professionelle Sprecher oder KI-Stimmen (z. B. ElevenLabs, kommerzielle Lizenz nötig)? Besonders kritisch: Adas Stimme ist Story-Mechanik (VOX spricht mit ihrer Stimme). | Kosten, Qualität, Rechtliches | Prototyp-VO per KI mit Kennzeichnung, finale VO vor M3 entscheiden |
| OPEN-03 | Asset-Budget/Quellen für fotorealistische Kunst (Kauf-Assets, Photogrammetrie, eigene Erstellung) | Grafikqualität, Lizenzregister | CC0-Quellen (Poly Haven, ambientCG) + gezielte Käufe; Entscheidung vor M1 |
| OPEN-04 | Unity-Lizenz für CI (Personal/Pro) und Hinterlegung als GitHub-Secrets | Automatische Unity-Tests | so früh wie möglich (H-03) |
| OPEN-05 | Altersfreigabe-Ziel (z. B. USK 16/18) | Intensität von Gewalt-/Verstörungsdarstellung | USK 16 anpeilen |
| OPEN-07 | PC-Referenzkonfiguration für Windows-Abnahme (GPU-Klasse, Auflösung, Ziel-FPS für High/Ultra) | Abnahmekriterien Windows | in M2 festlegen; Vorschlag: Mittelklasse-GPU, 1440p, 60 FPS auf High |
| OPEN-06 | Bestätigung des Story-Kanons (ADR-020: Ada Kessler / Grube Kaltbrunn statt des ursprünglichen Lead-Rahmens) | Gesamte Erzählung, Gegner, Zonen | Bestätigen – erfüllt die Vorgaben (Notruf, Anlage unter Waldregion, Gedächtnis-/Wahrnehmungsforschung, mehrere Wendungen, verstörendes Finale) |
