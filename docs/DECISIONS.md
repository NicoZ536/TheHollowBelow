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
**Status:** Akzeptiert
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

---

## Offene Entscheidungen (Nutzer)

| ID | Frage | Auswirkung | Vorschlag des Leads |
|----|-------|-----------|---------------------|
| OPEN-01 | Bundle Identifier und Firmenname (`com.<firma>.thehollowbelow`) | Signierung/Notarisierung, Speicherpfad | bis M1 festlegen |
| OPEN-02 | Sprachaufnahmen: professionelle Sprecher oder KI-Stimmen (z. B. ElevenLabs, kommerzielle Lizenz nötig)? | Kosten, Qualität, Rechtliches | Prototyp-VO per KI mit Kennzeichnung, finale VO vor M3 entscheiden |
| OPEN-03 | Asset-Budget/Quellen für fotorealistische Kunst (Kauf-Assets, Photogrammetrie, eigene Erstellung) | Grafikqualität, Lizenzregister | CC0-Quellen (Poly Haven, ambientCG) + gezielte Käufe; Entscheidung vor M1 |
| OPEN-04 | Unity-Lizenz für CI (Personal/Pro) und Hinterlegung als GitHub-Secrets | Automatische Unity-Tests | so früh wie möglich (H-03) |
| OPEN-05 | Altersfreigabe-Ziel (z. B. USK 16/18) | Intensität von Gewalt-/Verstörungsdarstellung | USK 16 anpeilen |
