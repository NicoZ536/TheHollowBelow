# Performance-Anforderungen

> Owner: `lead-architecture` (Budgets), Umsetzung/Messung: `rendering-performance` + `qa-integration`.
> Verbindlich für alle Sessions. Version 1.1 (2026-12-15, Benchmark-Szenarien auf Zonen-IDs nach ADR-020). Werte in Code: `HollowBelow.Contracts.Performance.FrameBudget`.

## 1. Referenzgerät

| Merkmal | Wert | Konsequenz |
|---------|------|-----------|
| Modell | Apple MacBook Neo 13" | Lüfterlose Bauweise ist wahrscheinlich → **thermisches Drosseln** einplanen (§9) |
| SoC | A18 Pro, 6-Core CPU (2 Performance + 4 Effizienz), **5-Core GPU** | Main Thread auf einem P-Kern: knapp; Worker-Threads begrenzt |
| Speicher | **8 GB Unified Memory** (CPU+GPU teilen) | Speicher ist das härteste Limit (§5) |
| Display | 2408 × 1506, 60 Hz (Annahme: kein ProMotion – auf Gerät verifizieren) | Ausgabe nativ, Rendering mit Render-Scale + Upscaling |
| Grafik-API | Metal (Apple GPU Family Apple9) | Tile-Based Deferred Rendering → Bandbreite sparen, Native RenderPass nutzen |

## 2. Leistungsziele

| Kennzahl | Ziel | Art |
|----------|------|-----|
| Bildrate (Tier Medium, MacBook Neo) | **≥ 30 FPS in jeder Spielsituation** | verbindlich |
| Frame-Budget | **≤ 33,3 ms** (P99 im Benchmark) | verbindlich |
| Planungsbudget (normale Situationen) | **22–25 ms** (= 40–45 FPS ungebremst) | Reserve-Ziel |
| Frame-Pacing Auslieferung | VSync + 30-FPS-Lock auf 60-Hz-Panel (gleichmäßig 2 Refreshes/Frame); Option „ungebremst“ | Standard Neo |
| Spikes | kein Frame > 50 ms während Streaming/Autosave; keine GC-Spitze > 2 ms | verbindlich |
| Prozess-Speicher (Footprint) | ≤ 3,0 GB, harte Grenze 3,5 GB | verbindlich |
| Ladezeit Start → Hauptmenü | ≤ 10 s | Ziel |
| Laden eines Spielstands | ≤ 15 s (SSD) | Ziel |
| Hintergrund | Kein Rendern/Arbeiten ohne Fokus (`runInBackground = false`), keine Netzwerkzugriffe, keine Zusatzprozesse | verbindlich |

Warum 40–45 FPS Reserve bei 30-FPS-Lock: Die Reserve fängt thermisches Drosseln, Content-Spitzen und
Messunsicherheit ab, und ein nicht ausgelastetes SoC bleibt kühler und leiser.

## 3. Frame-Budget (Tier Medium, Planungsziel 25 ms)

### 3.1 CPU – Main Thread (Ziel ≤ 17 ms, Rest für Synchronisation/Reserve)
| System | Budget | Owner |
|--------|--------|-------|
| Gameplay-Skripte (Spieler, Interaktion, Inventar, Vitals) | 2,5 ms | gameplay-ai |
| KI gesamt (Wahrnehmung, Entscheidung, Navigation-Steuerung) | 2,0 ms | gameplay-ai |
| Physik | 1,5 ms | gameplay-ai / world |
| Animation | 1,5 ms | gameplay-ai |
| Audio (Main-Thread-Anteil) | 0,5 ms | story-audio |
| Story/Events | 0,3 ms | story-audio |
| UI (UI Toolkit Layout/Update) | 0,7 ms | rendering-performance |
| Streaming/Laden (amortisiert) | 1,0 ms | world-environment |
| Rendering-Vorbereitung (Culling, Batching, Submission) | 5,0 ms | rendering-performance |
| Reserve | 2,0 ms | – |

Render-Thread und Worker-Threads werden über Profiler-Captures beobachtet; Ziel: Render-Thread ≤ 15 ms.

### 3.2 GPU (Ziel ≤ 25 ms bei interner Auflösung des Medium-Tiers)
| Pass | Budget |
|------|--------|
| Schatten (Taschenlampe + ≤ 1 weiteres Schattenlicht) | 3,0 ms |
| Depth-Prepass | 1,0 ms |
| Opake Geometrie + Beleuchtung (Forward+) | 8,0 ms |
| SSAO (halbe Auflösung) | 1,5 ms |
| Transparenz, Partikel, Nebel/Lichtkegel | 2,5 ms |
| Post-Processing (Tonemapping, Bloom, Grain, Vignette, Distortion) | 2,5 ms |
| Upscaling (FSR1/STP) | 1,0 ms |
| UI | 0,5 ms |
| Reserve | 5,0 ms |

## 4. Quality-Tiers

| Einstellung | Low | **Medium (Neo)** | High | Ultra |
|-------------|-----|------------------|------|-------|
| Render-Scale (dynamisch, Bereich) | 0,50–0,65 | **0,60–0,80** | 0,80–1,00 | 1,00 |
| Upscaler | Bilinear/FSR1 | **FSR1 oder STP (Messung R-02)** | STP | – |
| Anti-Aliasing | FXAA | **SMAA Low** | SMAA High | SMAA High |
| HDR-Format | R11G11B10 | **R11G11B10** | R11G11B10 | R16G16B16A16 |
| Taschenlampen-Schatten | 512 | **1024** | 2048 | 2048 |
| Weitere Schattenlichter gleichzeitig | 0 | **1 (512)** | 2 (1024) | 4 (1024) |
| Soft Shadows | aus | **Low** | Medium | High |
| SSAO | aus | **halbe Auflösung, 4 Samples** | volle Auflösung | volle Auflösung, hoch |
| Lichtkegel/Nebel | Billboards | **Billboards + günstiger Höhennebel** | + Volumen-Approx. | + Volumen-Approx. hoch |
| Textur-Streaming-Budget | 512 MB | **768 MB** | 1,2 GB | 2,0 GB |
| LOD-Bias | 0,7 | **1,0** | 1,5 | 2,0 |
| Partikel-Limit | 50 % | **100 %** | 100 % | 150 % |
| Max. Echtzeitlichter im Bild | 8 | **16** | 32 | 48 |
| Reflection Probes | gebacken, niedrige Auflösung | **gebacken, 128 px** | 256 px | 256 px + Blending |
| Film Grain / Chromatic Aberration | aus / aus | **an / aus** | an / Setting | an / Setting |

Automatik (ARCHITECTURE §10.14): Erststart wählt das Tier, Laufzeit regelt Render-Scale im Tier-Bereich.

## 5. Speicherbudget (Tier Medium, Prozess-Footprint)

| Kategorie | Budget |
|-----------|--------|
| Texturen (inkl. Streaming-Budget 768 MB, UI, Lightmaps/Probes) | 1.000 MB |
| Meshes | 300 MB |
| Render-Targets (intern, Schatten, Post) | 250 MB |
| Shader/Pipeline-States | 150 MB |
| Audio (komprimiert im Speicher + Streaming-Puffer) | 150 MB |
| Animation | 80 MB |
| Managed Heap (C#) | 200 MB |
| Engine/nativ/sonstiges | 400 MB |
| Reserve | 470 MB |
| **Summe** | **3.000 MB** |

Regeln: max. 3 Zonen gleichzeitig geladen; jede Zone dokumentiert ihr eigenes Budget in ihrer `ZoneDefinition`;
nach Entladen asynchrones `Resources.UnloadUnusedAssets` in ruhigen Momenten.

## 6. Content-Budgets je sichtbarem Frame (Medium)

| Kennzahl | Budget |
|----------|--------|
| SRP-Batches / Draw Calls | ≤ 1.200 |
| SetPass Calls | ≤ 150 |
| Sichtbare Dreiecke | ≤ 1,5 Mio. |
| Echtzeitlichter im Sichtfeld | ≤ 16, davon schattenwerfend ≤ 2 |
| Aktive Gegner | ≤ 4 (Story-Sequenzen ≤ 6 mit vereinfachter KI) |
| Sichtbare Skinned Meshes | ≤ 6 |
| Aktive Rigidbodies | ≤ 30 |
| Partikel gleichzeitig | ≤ 2.000 |
| Transparenz-Überlagerung | ≤ 3 Schichten bildschirmfüllend |
| Audio-Stimmen | 32 real / 64 virtuell |
| Materialien je Zone (einzigartig) | ≤ 150 |

Asset-Budgets (Polygone, Texturgrößen): `ASSET_PIPELINE.md` §5.

## 7. Allokationen und Garbage Collection

- **0 Byte GC-Allokation pro Frame** im normalen Spielbetrieb (Ziel), Durchschnitt ≤ 1 KB/Frame (Grenze).
- Verboten in Per-Frame-Code: LINQ, Lambdas mit Captures, `foreach` über Interfaces, String-Verkettung/-Formatierung,
  `GetComponent`, `Find*`, Boxing, `new` von Referenztypen, `Camera.main` (cachen).
- Event-Bus und Tick-Scheduler sind allokationsfrei; Pools für Audioquellen, Partikel, Decals, Wurfobjekte.
- Incremental GC aktiv; Ladebildschirme und Zonenwechsel nutzen `GC.Collect` nur in Ladephasen.

## 8. Streaming und Laden

- Zonen werden per Preload-Volumes vor Erreichen geladen; Übergänge (Schleusen, Aufzüge, enge Gänge) verdecken das.
- Integration (Awake/Start) neu geladener Objekte über mehrere Frames verteilen (Budget 1 ms/Frame).
- Shader-Varianten vorwärmen (Shader Variant Collection je Zone) während Ladephasen.

## 9. Thermik und Akku

- 30-Minuten-Dauertest auf dem MacBook Neo (Netzteil und Akku): Bildrate bleibt im 30-FPS-Lock ohne Einbrüche.
- Im 30-FPS-Lock soll die GPU-Zeit zu Testbeginn ≤ 25 ms liegen (Reserve fürs Drosseln).
- Hauptmenü und Pause: Bildrate auf 30 begrenzen, teure Effekte aus.

## 10. Messmethodik

### 10.1 Benchmark-Szenarien (Implementierung: qa-integration, Task Q-03; Abgrenzung ADR-028)
Kamerapfade: Spawnpunkte `spawn.bench_bm<NN>_p<MM>` (world-environment, `ISpawnPointRegistry`, Task W-10). Ohne Pfad gilt ein Lauf als nicht abnahmefähig.

| ID | Szenario | Zweck |
|----|----------|-------|
| BM-01 | `zone.z2_level1` Korridore und Kantine, viele Lichter | Licht-/Schattenkosten |
| BM-02 | `zone.z3_clinical` Probandenzimmer, dichte Props | Draw Calls, Materialien |
| BM-03 | `zone.z6_galleries` Stromversorgung/Salzkavernen, Staub, Partikel | Transparenz, Overdraw |
| BM-04 | `zone.z6_galleries` Hunter-Verfolgung + Listener + Watcher | KI, Animation, Audio |
| BM-05 | `zone.z1_headframe` Waldgelände bei Nacht, Schneeregen | Vegetation, Außenbereich |
| BM-06 | Streaming-Durchlauf `zone.z2_level1` → `zone.z4_signal_lab` | Lade-Spikes, Speicher |
| BM-07 | Story-Sequenz mit Kamerafahrt, Audio-Schichten und Event-Kaskade (CH03 Watcher-Einführung) | Spitzenlast Story (Issue #60) |
| BM-08 | `zone.z2_level1`-Korridor nur mit Taschenlampe (Netz aus über `IPowerGridService`), Volumetrik | Taschenlampen-Schatten, Dunkelheit (Issue #60) |

Ablauf je Szenario: Development-Build **und** Release-Build, 10 s Warm-up, 60 s Messung, 3 Läufe, Median.
Ergebnis: Durchschnitt, P95, P99, 1-%-Low (Definitionen: `Core.Diagnostics.FrameTimeStatistics`), CPU-Main/Render, GPU-Zeit, Speicher-Peak, GC-Allokationen.

### 10.2 Abnahmekriterien (Tier Medium, MacBook Neo, ungebremst gemessen)
- Durchschnitt ≥ 40 FPS (Planungsziel) in BM-01, -02, -05, -08; ≥ 33 FPS in BM-03, -04, -07.
- P99-Frametime ≤ 33,3 ms in allen Szenarien.
- Speicher-Peak ≤ 3,0 GB; kein Frame > 50 ms in BM-06.

### 10.3 Werkzeuge
Unity Profiler (Development Build, Deep Profile nur gezielt), Frame Debugger, Xcode Instruments (Metal System Trace,
Game Performance), Metal Performance HUD (`MTL_HUD_ENABLED=1`), Aktivitätsanzeige (Spalte „Speicher“ = Footprint),
eigener `IPerformanceMonitor`-Overlay (F3).

## 11. Prozess

- Jeder PR bewertet seine Performance-Auswirkung (Vorlage). Systeme mit eigenem Budget liefern eine Messung, sobald
  Unity-Ausführung möglich ist.
- Vor jedem Meilenstein: vollständiger Benchmark auf dem MacBook Neo durch den Menschen (Human-Task), Bericht in
  `docs/perf-reports/` durch qa-integration.
- Budgetüberschreitung → Issue `prio:P1` an den Owner; der Lead entscheidet bei Zielkonflikten über Umverteilung.
