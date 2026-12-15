# THE HOLLOW BELOW – Project Bible

> Verbindliche Grundlage für alle Sessions. Owner: `lead-architecture`. Stand: 2026-12-15, Version 1.1 (Koordinationszyklus 2: Story-Kanon ADR-020).
> Bei Widerspruch zwischen Dokumenten gilt: DECISIONS.md (neueste ADR) > ARCHITECTURE.md > dieses Dokument > übrige Dokumente.

## 1. Vision in einem Satz

Ein fotorealistisches, psychologisches First-Person-Survival-Horrorspiel, in dem eine Forensik-Audioanalystin einem Notruf
in ihrer eigenen Stimme in eine versiegelte Forschungsanlage unter einem Waldgebirge folgt – und erkennen muss, dass die
Gewissheit, für die sie sich bestraft, ihr eingeschrieben wurde.

## 2. Säulen (Design Pillars)

Jede Entscheidung – technisch, gestalterisch, inhaltlich – wird gegen diese vier Säulen geprüft.

| # | Säule | Bedeutung | Konsequenz für die Entwicklung |
|---|-------|-----------|--------------------------------|
| 1 | **Glaubwürdige Realität** | Die Anlage fühlt sich an wie ein echter, benutzter Ort. | Fotorealistische Materialien, physikalisch plausible Beleuchtung, konsistente Architektur, Umgebungs-Storytelling statt Texttafeln. |
| 2 | **Unzuverlässige Wahrnehmung** | Der Spieler kann seinen Sinnen nicht trauen. | Kopplung an den Choir, Phantomgeräusche, unzuverlässige Geräusch-Labels, Stress – immer diegetisch begründet und fair. |
| 3 | **Verletzlichkeit** | Der Spieler ist kein Soldat. | Keine Schusswaffen, knappe Ressourcen, Verletzungen mit Konsequenzen, Verstecken und Ablenken statt Kämpfen. |
| 4 | **Klang als Gameplay** | Was man hört, entscheidet über Leben und Tod. | Gegner jagen über Geräusche, räumlicher Sound, jede Spieleraktion hat eine Lautstärke. |

## 3. Zielplattform und Leistungsziele (Kurzfassung)

| Punkt | Festlegung |
|-------|-----------|
| Referenzgerät | **Apple MacBook Neo** – A18 Pro (6-Core CPU, 5-Core GPU), 8 GB Unified Memory, 13" Display 2408×1506 |
| Plattform | **Referenz:** macOS, nativ Apple Silicon (arm64), Metal. **Zweitplattform ab M2:** Windows x64, Direct3D 12 (ADR-031) |
| Engine | **Unity 6.3 LTS (6000.3.30f1)** + **Universal Render Pipeline (URP 17.3)**. HDRP ist ausgeschlossen. |
| Verbindliches Ziel | **≥ 30 FPS** (≤ 33,3 ms/Frame) in allen Spielsituationen auf dem MacBook Neo, Quality-Tier „Medium“ |
| Planungsziel | 40–45 FPS (≈ 22–25 ms) in normalen Situationen als Reserve |
| Speicher | Prozess-Footprint ≤ 3,0 GB (harte Grenze 3,5 GB) |
| Details | `PERFORMANCE_REQUIREMENTS.md` |

## 4. Story-Kern (Kurzfassung; Kanon: `docs/narrative/STORY_BIBLE.md`, Zusammenfassung GDD §3)

- **Protagonistin:** Ada Kessler, 41, ehemals Forensik-Audioanalystin beim LKA. Im Fall Orlik identifizierte sie eine Stimme
  aus einem Notruf – sie kam aus einem Fernseher. Ein Unschuldiger starb in Haft. Seitdem misstraut sie ihrer Gewissheit.
- **Ort:** Grube Kaltbrunn, ein stillgelegtes Salzbergwerk in einer abgelegenen bewaldeten Region. Darunter liegt das Labor des
  Aldane-Instituts für Gedächtnisforschung („the Hollow“, −540 bis −620 m).
- **Auslöser:** Ein Notruf mit **Adas eigener Stimme**: *„Come down, and I'll play you what you heard.“*
- **Wendungen:** Es gibt eine Überlebende. Die Probanden tragen Adas Erinnerung. Der Anrufer ist Teo, der Listener.
  Adas Erinnerung K-7 ist der Bauplan für hergestellte Zeugen. ARBITER stellt Zeugen her. Adas Gewissheit wurde ihr eingeschrieben.
- **Finale:** Gespräch mit Dr. Henrike Saal im Zentrum des Choir und eine Entscheidung. Vier Enden: SILENCE, RECORD, CHOIR
  (verstörend) und ROOM TONE (wahres Ende).

## 5. Ton und Ästhetik

- **Horror-Typ:** psychologisch und atmosphärisch; Schockmomente selten, dafür hart. Kein Gore als Selbstzweck –
  Verstörung entsteht aus Bedeutung, nicht aus Menge.
- **Bildsprache:** klinische Kälte (Neonröhren, Fliesen, Edelstahl) kontra organisches Eindringen (Feuchtigkeit, Wurzeln,
  Fels, Wachstum). Dunkelheit ist Gestaltungsmittel *und* Performance-Werkzeug.
- **Farbwelt:** entsättigt, kühl; Salz (weiß-grau, kristallin) kontra klinisches Grün/Weiß; warme Farben sind Erinnerungssequenzen vorbehalten (Brandwohnung 2017).
- **Klang:** Stille als Normalzustand, Infraschall-ähnliche Drones, Lüftungen, Wasser, Metall. Musik nur in Momenten
  hoher Bedeutung oder Bedrohung.
- **Referenzen (Stimmung, nicht Kopie):** klinische Forschungsanlagen der 1980er/2000er, skandinavische Bergwälder,
  Höhlensysteme, Sound-Design moderner Psycho-Horrorfilme. Es werden **keine** bestehenden Spiele nachgebaut.

## 6. Produktumfang (Scope)

| Bereich | Umfang Release (M4) |
|---------|---------------------|
| Spielzeit | 6–8 Stunden Erstdurchlauf |
| Zonen | 8 Zonen: Studio, Fördergerüst/Wald, 5 Ebenen der Anlage, Gedächtnissequenzen (GDD §5) |
| Gegner | Listener, Watcher, Hunter + Choir als Phänomen (GDD §7) |
| Enden | 4 (SILENCE, RECORD, CHOIR, ROOM TONE) |
| Sprachen | Englisch (Quellsprache) und Deutsch (Text + Untertitel); Sprachausgabe Englisch |
| Steuerung | Maus/Tastatur, Gamepad (Xbox/PlayStation/MFi über Input System) |
| Barrierefreiheit | GDD §10 |

Was **nicht** im Umfang ist: Multiplayer, Online-Funktionen, Telemetrie, Mikrotransaktionen, Schusswaffen, prozedurale
Level, VR, Konsolen und mobile Plattformen. Windows ist Zweitplattform ab M2 (ADR-031).

## 7. Arbeitsrealität und Ehrlichkeitsregel

Das Projekt wird von mehreren Claude-Code-Sessions in Cloud-Containern entwickelt. Diese Container haben **keinen Unity
Editor**, keine GPU und kein MacBook Neo. Daraus folgt verbindlich:

1. Sessions liefern **Code, Daten, Tools, Texte, Dokumentation und datengetriebene Content-Builder**. Was nur im
   Editor oder auf dem Zielgerät entsteht bzw. geprüft werden kann (Lightmap-Bake, Szenen-Feinschliff, Import
   lizenzierter Kunst-Assets, Profiling auf dem MacBook Neo), wird als **`human-required`-Issue** formuliert – mit
   exakter Schritt-für-Schritt-Anleitung.
2. Engine-freie Logik wird im .NET-Harness (`Tools/DotNetHarness`) kompiliert und getestet. Unity-abhängiger Code
   wird über die Unity-CI (GameCI, sobald Lizenz-Secrets gesetzt sind) oder vom Menschen im Editor verifiziert.
3. **Niemand behauptet etwas als fertig, getestet oder performant, was nicht nachweislich geprüft wurde.** Jeder PR
   listet explizit, was ungeprüft ist.
4. Platzhalter-Assets (Greybox) sind erlaubt, müssen aber als solche benannt (`GB_`-Präfix, `ASSET_PIPELINE.md` §3)
   und im Asset-Register mit Status „Greybox“ geführt werden. Sie gelten nie als fertige Grafik.

## 8. Meilensteine

| Meilenstein | Inhalt | Abnahme |
|-------------|--------|---------|
| **M0 Foundation** | Projektgerüst, Core, Contracts, CI, Dokumentation, je System ein lauffähiges Grundgerüst mit Tests, Bootstrap im Editor verifiziert | Projekt öffnet ohne Fehler in Unity 6.3; Testszene: Spieler läuft, interagiert, wird von einem Gegner gehört; alle Tests grün |
| **M1 Vertical Slice** | Prolog + Zone 1 + Zone 2 in Zielqualität (≈ 30–40 min), 1 Gegnertyp, komplettes Audio, Speichern/Laden, Optionen, Benchmark | ≥ 30 FPS auf dem MacBook Neo im Benchmark-Run, Speicher im Budget, extern spielgetestet |
| **M2 Content Alpha** | Alle Zonen spielbar, komplette Story, alle Gegner, alle Mechaniken | Durchspielbar von Anfang bis zu allen drei Enden |
| **M3 Beta** | Feinschliff, Lokalisierung, Barrierefreiheit vollständig, Performance-Pass | Keine A-/B-Bugs offen, Budgets in allen Zonen eingehalten |
| **M4 Release Candidate** | Signierter, notarisierter macOS-Build | Abnahme-Checkliste QA |

## 9. Glossar

| Begriff | Bedeutung |
|---------|-----------|
| Session | Eine Claude-Code-Instanz mit fester Rolle und eigenem Branch (`agent/<rolle>`) |
| Owner | Session, die als einzige Dateien eines Bereichs ändern darf |
| Contracts | Sessionsübergreifende Schnittstellen in `Assets/_Project/Contracts` |
| Zone | Additiv gestreamte Levelszene (z. B. `zone.z2_medical`) |
| Stable ID | Dauerhafte String-Kennung, Format `kategorie.name` (ARCHITECTURE §5.4) |
| Choir | Elf dauerhaft gekoppelte Probanden; ihre gemeinsame Vorhersage wird für Gekoppelte zur Wahrnehmung |
| Hum | 40-Hz-Entrainment-Feld der Anlage (`IHumField`); koppelt jedes Gehirn im Feld |
| Kopplung | Grad, in dem Ada an den Choir gekoppelt ist (`ICouplingState`, 0–1) |
| Quiet Room | Geschirmter Messraum: sicherer Raum, Kopplung sinkt, Speicherpunkt |
| K-7 | Engram K-7: Adas Orlik-Erinnerung, Teststimulus für die Einschreibung |
| Neo-Tier | Quality-Tier „Medium“, Referenzkonfiguration für das MacBook Neo |
