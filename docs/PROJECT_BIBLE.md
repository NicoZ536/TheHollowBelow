# THE HOLLOW BELOW – Project Bible

> Verbindliche Grundlage für alle Sessions. Owner: `lead-architecture`. Stand: 2026-12-15, Version 1.0.
> Bei Widerspruch zwischen Dokumenten gilt: DECISIONS.md (neueste ADR) > ARCHITECTURE.md > dieses Dokument > übrige Dokumente.

## 1. Vision in einem Satz

Ein fotorealistisches, psychologisches First-Person-Survival-Horrorspiel, in dem ein Vater in einer verlassenen
unterirdischen Forschungsanlage nach seiner Frau sucht – und dabei erkennen muss, dass er seinen eigenen Erinnerungen
nicht trauen kann.

## 2. Säulen (Design Pillars)

Jede Entscheidung – technisch, gestalterisch, inhaltlich – wird gegen diese vier Säulen geprüft.

| # | Säule | Bedeutung | Konsequenz für die Entwicklung |
|---|-------|-----------|--------------------------------|
| 1 | **Glaubwürdige Realität** | Die Anlage fühlt sich an wie ein echter, benutzter Ort. | Fotorealistische Materialien, physikalisch plausible Beleuchtung, konsistente Architektur, Umgebungs-Storytelling statt Texttafeln. |
| 2 | **Unzuverlässige Wahrnehmung** | Der Spieler kann seinen Sinnen nicht trauen. | Wahrnehmungsverschiebungen (Realität/Illusion), Stress-System, Audio-Täuschungen – immer fair und nachvollziehbar. |
| 3 | **Verletzlichkeit** | Der Spieler ist kein Soldat. | Keine Schusswaffen, knappe Ressourcen, Verletzungen mit Konsequenzen, Verstecken und Ablenken statt Kämpfen. |
| 4 | **Klang als Gameplay** | Was man hört, entscheidet über Leben und Tod. | Gegner jagen über Geräusche, räumlicher Sound, jede Spieleraktion hat eine Lautstärke. |

## 3. Zielplattform und Leistungsziele (Kurzfassung)

| Punkt | Festlegung |
|-------|-----------|
| Referenzgerät | **Apple MacBook Neo** – A18 Pro (6-Core CPU, 5-Core GPU), 8 GB Unified Memory, 13" Display 2408×1506 |
| Plattform | macOS, nativ Apple Silicon (arm64), Grafik-API ausschließlich **Metal** |
| Engine | **Unity 6.3 LTS (6000.3.30f1)** + **Universal Render Pipeline (URP 17.3)**. HDRP ist ausgeschlossen. |
| Verbindliches Ziel | **≥ 30 FPS** (≤ 33,3 ms/Frame) in allen Spielsituationen auf dem MacBook Neo, Quality-Tier „Medium“ |
| Planungsziel | 40–45 FPS (≈ 22–25 ms) in normalen Situationen als Reserve |
| Speicher | Prozess-Footprint ≤ 3,0 GB (harte Grenze 3,5 GB) |
| Details | `PERFORMANCE_REQUIREMENTS.md` |

## 4. Story-Kern (Kurzfassung, Details in `GAME_DESIGN_DOCUMENT.md` §3)

- **Protagonist:** Adrian Voss, 41, ehemaliger Bergretter. Vor vier Jahren ertrank seine Tochter **Lena** (9) in einem
  zugefrorenen See. Seine Frau, die Neurowissenschaftlerin **Dr. Miriam Voss**, nahm danach eine Stelle in einer
  abgelegenen Forschungseinrichtung an. Der Kontakt brach ab.
- **Ort:** **Ashgrove Station**, eine unterirdische Anlage des privaten *Halvorsen Institute for Cognitive Medicine* unter
  dem Wald von **Hollow Ridge**. Offiziell: Traumatherapie durch Gedächtnis-Rekonsolidierung (Programm **LETHE**).
  Inoffiziell: Projekt **HOLLOW** – die Rekonstruktion von Menschen aus den Erinnerungen anderer.
- **Auslöser:** Adrian empfängt auf der Bergwacht-Frequenz einen Notruf mit Miriams Stimme: *„Adrian … sie ist hier.
  Lena ist hier. Bitte komm runter.“*
- **Wendungen:** (1) Der Notruf stammt nicht von Miriam, sondern vom „Chor“ – dem Resonanzsystem, das ihre Erinnerungen
  enthält. (2) Adrian war schon einmal hier – als Proband. Seine Erinnerung an Lenas Tod ist eine geglättete Fassung.
  (3) Die „Tochter“, die ihn durch die Anlage verfolgt, ist aus seinen und Miriams widersprüchlichen Erinnerungen geformt.
- **Finale:** Im natürlichen Hohlraum unter der Anlage („The Hollow“) muss Adrian entscheiden, ob er sich erinnern,
  vergessen oder loslassen will. Drei Enden, eines davon versteckt.

## 5. Ton und Ästhetik

- **Horror-Typ:** psychologisch und atmosphärisch; Schockmomente selten, dafür hart. Kein Gore als Selbstzweck –
  Verstörung entsteht aus Bedeutung, nicht aus Menge.
- **Bildsprache:** klinische Kälte (Neonröhren, Fliesen, Edelstahl) kontra organisches Eindringen (Feuchtigkeit, Wurzeln,
  Fels, Wachstum). Dunkelheit ist Gestaltungsmittel *und* Performance-Werkzeug.
- **Farbwelt:** entsättigt, kühl; warme Farben sind Erinnerungen vorbehalten (Lenas gelbe Regenjacke als Leitmotiv).
- **Klang:** Stille als Normalzustand, Infraschall-ähnliche Drones, Lüftungen, Wasser, Metall. Musik nur in Momenten
  hoher Bedeutung oder Bedrohung.
- **Referenzen (Stimmung, nicht Kopie):** klinische Forschungsanlagen der 1980er/2000er, skandinavische Bergwälder,
  Höhlensysteme, Sound-Design moderner Psycho-Horrorfilme. Es werden **keine** bestehenden Spiele nachgebaut.

## 6. Produktumfang (Scope)

| Bereich | Umfang Release (M4) |
|---------|---------------------|
| Spielzeit | 6–8 Stunden Erstdurchlauf |
| Zonen | Prolog (Oberfläche) + 7 unterirdische Zonen (GDD §5) |
| Gegner | 3 Typen + 1 Story-Antagonist (GDD §7) |
| Enden | 3 (eins versteckt) |
| Sprachen | Deutsch und Englisch (Text + Untertitel); Sprachausgabe Englisch, Deutsch optional |
| Steuerung | Maus/Tastatur, Gamepad (Xbox/PlayStation/MFi über Input System) |
| Barrierefreiheit | GDD §10 |

Was **nicht** im Umfang ist: Multiplayer, Online-Funktionen, Telemetrie, Mikrotransaktionen, Schusswaffen, prozedurale
Level, VR, andere Plattformen als macOS (Windows-Build ist technisch möglich, aber kein Ziel).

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
| Chor (Choir) | Resonanz-/Erinnerungssystem der Anlage – Story-Antagonist im Hintergrund |
| Hollowed | Ehemalige Mitarbeiter/Probanden, deren Identität sich aufgelöst hat (Gegnertyp) |
| Perception Shift | Wechsel zwischen Illusions- und Realitätszustand eines Raumes |
| Neo-Tier | Quality-Tier „Medium“, Referenzkonfiguration für das MacBook Neo |
