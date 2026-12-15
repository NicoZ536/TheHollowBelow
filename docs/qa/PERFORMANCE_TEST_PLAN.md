# Performance-Testplan – THE HOLLOW BELOW

Owner: Session 6 (QA & Integration). Stand: 2026-12-15.
Verbindliche Zielwerte: `docs/PERFORMANCE_REQUIREMENTS.md` (Lead). Maschinenlesbar umgesetzt in `Tools/qa/perf_thresholds.json` (Python) und `HollowBelow.QA.Perf.BenchmarkCriteria` (C#); ein Harness-Test (`ConsistencyTests`) hält beide gleich.

## 1. Referenzhardware

| Rolle | Gerät | Hinweis |
|---|---|---|
| **Primär (Abnahme)** | MacBook Neo (Apple A18 Pro, 8 GB Unified Memory, passiv gekühlt) | Alle Abnahmewerte gelten für dieses Gerät. Spezifikation laut `docs/PERFORMANCE_REQUIREMENTS.md` §1 (A18 Pro, 5-Core-GPU) – vor dem ersten Messlauf am Gerät prüfen und in den Metadaten festhalten. |
| Sekundär | Mac mit aktiver Kühlung (M-Serie) | Gegenprobe: trennt Thermik-Effekte von Engine-Problemen. |
| Sekundär | Windows x64, Mittelklasse-GPU | Nur sofern der Windows-Build existiert (siehe `BUILD_AND_CI.md`). |

Cloud-CI hat keine GPU und keinen Mac: **Performance-Ergebnisse entstehen ausschließlich auf echter Hardware.** Kein CI-Lauf darf als Performance-Nachweis gewertet werden.

## 2. Zielwerte (hart = Abnahme scheitert)

| Kennzahl | Grenze | Art | Quelle |
|---|---|---|---|
| Durchschnitts-FPS BM-01, BM-02, BM-05, BM-08 | ≥ 40 | hart | PERF_REQ §10.2 |
| Durchschnitts-FPS BM-03, BM-04, BM-07 | ≥ 33 | hart | §10.2 |
| Durchschnitts-FPS Langzeittest / sonstige Szenen | ≥ 30 (Ziel 40–45) | hart / weich | §2 |
| P99-Frame-Zeit, alle Szenarien | ≤ 33,3 ms | hart | §2, §10.2 |
| Einzelframe in BM-06 (Streaming) | ≤ 50 ms | hart | §2, §10.2 |
| Speicher-Spitze | ≤ 3,0 GB (harte Grenze laut §2: 3,5 GB) | hart | §2, §5, §10.2 |
| GC-Allokation | Ø ≤ 1 KB/Frame (Ziel 0 B) | hart | §7 |
| 1 %-Low-FPS (Mittel der langsamsten ⌊1 %⌋ Frames) | ≥ 25 | hart (QA) | Auftrag |
| Dauerhafte Einbrüche: Fenster ≥ 2 s mit Mittel > 33,3 ms | 0 | hart (QA) | Auftrag |
| Hänger > 100 ms nach Aufwärmzeit außerhalb von Ladephasen (Shader-Stall-Indikator) | ≤ 2 | hart (QA) | Auftrag, §8 |
| Speicher-Trend nach Aufwärmzeit (Leck-Indikator, ab 5 min Daten) | ≤ 2 MB/min | hart (QA) | Auftrag |
| FPS-Verlust erstes vs. letztes 3-min-Fenster (Thermik) | ≤ 10 % | weich | §9 |
| FPS im letzten 3-min-Fenster | ≥ 30 | hart | §9 |
| Ladezeit Spielstand | ≤ 15 s | weich | §2 |
| Fehler (Error/Exception/Assert im Log) | 0 | hart | – |

Hinweis Speicher: Der Benchmark misst `PerformanceSnapshot.TotalUsedMemoryBytes` (IPerformanceMonitor), der Recorder den Unity-Profiler-Wert „reserviert“. §2 meint den Prozess-Footprint (Aktivitätsanzeige, Spalte „Speicher“). Für die Abnahme zählt der Footprint – er wird beim Gerätetest zusätzlich abgelesen.

## 3. Testszenarien

Kanonisch sind die Benchmark-Szenarien aus PERFORMANCE_REQUIREMENTS §10.1 (Zonen-IDs: `Contracts.Ids.ZoneIds`, ADR-020; Abgrenzung QA ↔ Rendering: ADR-028 – Abnahme-Benchmarks, Soak und Thermik macht QA, der Kalibrierungs-Benchmark der Grafikoptimierung gehört rendering-performance). Abbildung der Szenen A–E aus dem QA-Auftrag:

| Auftrag | Benchmark | Zone / Raum (world.md §5b) | Strom | Prüffokus |
|---|---|---|---|---|
| A Dunkler Korridor mit Taschenlampe | **BM-08** | `zone.z2_level1`, Flur A (4 Pfadpunkte) | `grid.lab_main` **aus** | Taschenlampen-Schatten, Volumetrik, Dunkelheit |
| B Laborraum mit mehreren Lichtquellen | BM-01 | `zone.z2_level1`, Empfang/Flur/Kantine (5 Punkte) | `grid.lab_main` an | Lichter, Schatten |
| C Verfolgung mit Gegner, Partikeln, Audio | BM-04 (+ BM-03) | `zone.z6_galleries`, Förderhalle/Nordstrecke | – | KI, Animation, Audio, Overdraw |
| D Großer Raum mit vielen Objekten | BM-02 | `zone.z3_clinical`, Probandenflügel (5 Punkte); sehr groß: z7 Resonance Chamber | `grid.lab_main` an | Draw Calls, Culling, Speicher |
| E Anspruchsvolle Story-Sequenz | **BM-07** | `zone.z3_clinical`, Observationsraum (Watcher-Einführung) | `grid.lab_main` an | Timeline, Audio-Schichten, Event-Kaskade |
| Außenbereich | BM-05 | `zone.z1_headframe`, Wald/Zechenplatz (5 Punkte) | – | Vegetation |
| Streaming | BM-06 | `zone.z2_level1` → `zone.z4_signal_lab` | `grid.lab_main` an | Lade-Spikes, Speicher |

`grid.lab_main` ist beim Spielstart **aus** (world.md §5); der Runner schaltet es je Szenario. BM-07 startet in jedem Lauf die Sequenz `seq.ch03_watcher_intro` über das Contract-Event `StoryTriggerActivated("trigger.l2_observation_watcher")`; vorher setzt der Runner das Played-Flag `flag.played.ch03_watcher_intro` über `IStoryState` zurück (#84). Ob die Sequenz die 60-s-Messung ausfüllt, ist erst im Editor feststellbar.

Kamerapfad: Spawn-Points `spawn.bench_bm<NN>_p<MM>` (ISpawnPointRegistry), geliefert von world-environment (W-10, #73). Fehlt der Pfad, misst der Runner eine statische Ansicht und vermerkt `camera_path=missing` – nicht abnahmefähig. 

Ausführung (QA-Development-Build oder Release-Build, §10.1 verlangt beide):

```bash
"TheHollowBelow.app/Contents/MacOS/TheHollowBelow" -benchmark BM-01 -tier Medium -quit -benchmark-out ~/thb_bench
# Ergebnis: ~/thb_bench/BM-01_<utc>.json (Urteil nach §10.2) + BM-01_<utc>_run{1..3}.csv
python3 Tools/qa/perf_analyze.py ~/thb_bench/BM-01_*_run1.csv      # optionale Detailauswertung je Lauf
```
Exit-Code mit `-quit`: 0 = Pass, 1 = Fail/Incomplete, 2 = Lauf nicht durchführbar (fehlender Dienst, Zone, Tier).

## 4. Testarten

### 4.1 Benchmark je Szenario (BM-01 … BM-06)
- Ablauf laut §10.1: 10 s Aufwärmen, 60 s Messung, 3 Läufe, Median; Development- **und** Release-Build.
- Runner: `-benchmark <id> [-tier Low|Medium|High|Ultra] [-quit]` (Implementierung `HollowBelow.QA.Benchmarking.BenchmarkRunner`, Metriken über `IPerformanceMonitor`, Statistik `Core.Diagnostics.FrameTimeStatistics`). Urteil: `Pass` / `Fail` / `Incomplete` (zu wenige oder zu kurze Läufe, verkürzte Smoke-Zeiten mit `-benchmark-smoke`).
- Erster Lauf nach Programmstart ist „kalt“ (Shader-Kompilierung). Hänger, die nur im ersten Lauf auftreten, werden als Shader-Stall-Kandidaten gemeldet (Shader Variant Collection je Zone, §8).
- **Ein bestandener Benchmark ist kein bestandener Langzeittest.**

### 4.2 Langzeittests 10 / 20 / 30 min
Soak-Runner im QA-Development-Build (`-thbQaBuild`, siehe `BUILD_AND_CI.md`):

```bash
# auf dem MacBook Neo, Netzteil angeschlossen, Raumtemperatur notieren
sudo Tools/qa/macos_thermal_log.sh ~/thb_thermal_30.csv 10 &     # Thermik parallel loggen
"TheHollowBelow.app/Contents/MacOS/TheHollowBelow" -thb-soak 30 -thb-segment 120 -thb-profile Medium -thb-out ~/thb_qa
kill %1
python3 Tools/qa/perf_analyze.py ~/thb_qa/soak_30min_*.csv --tier 30 \
    --thermal ~/thb_thermal_30.csv --markdown report_30.md --json report_30.json
```

- Zonen der Szenarien BM-01…BM-05 rotieren alle 120 s über `ILevelStreamingService` (eigene Zonenliste: `-thb-scenarios zone.a,zone.b`). Jeder Wechsel ist ein echter Zonenwechsel; Ladezeit und Lade-Lecks werden mitgemessen.
- Pro Frame: Frame-Zeit, CPU-/GPU-Zeit, allozierter/reservierter Speicher, Mono-Heap, Szene, Marker (Format: `PERF_LOG_FORMAT.md`).
- Auswertung: Gesamtwerte, Werte pro Minute, FPS-Trend, Speichersteigung, Thermik-Zustände mit Zeitstempel, Ladezeiten, Fehler.
- **Stufenregel:** Ein Lauf zählt nur als 10/20/30-min-Test, wenn er ≥ 98 % der Dauer erreicht und mit `soak_end` endet. Kürzere oder abgebrochene Läufe erhalten `INCOMPLETE` bzw. `FAIL` – nie `PASS`.
- Reihenfolge: 10 min → 20 min → 30 min, dazwischen 15 min abkühlen; zusätzlich ein 30-min-Lauf **direkt nach** dem 20-min-Lauf (heißes Gerät). §9 verlangt den 30-min-Test mit Netzteil **und** auf Akku.

### 4.3 Grafikprofil-Matrix
| Profil / Tier | BM-01 | BM-02 | BM-03 | BM-04 | BM-05 | 30 min Soak |
|---|---|---|---|---|---|---|
| Medium (Standard MacBook Neo) | Pflicht | Pflicht | Pflicht | Pflicht | Pflicht | Pflicht |
| Automatisch empfohlenes Profil nach Benchmark | Pflicht | Pflicht | Pflicht | Pflicht | Pflicht | Pflicht |
| Eine Stufe höher als empfohlen | Stichprobe | Stichprobe | – | Pflicht | – | – |
| Low / Medium / High / Ultra (sekundäre Hardware) | Stichprobe | Stichprobe | Stichprobe | Stichprobe | Stichprobe | – |

### 4.4 Regression
Jeder abgenommene Lauf wird mit Commit-Hash als Baseline unter `docs/perf-reports/` abgelegt (nur Markdown/JSON-Bericht, keine Roh-CSV im Repo). Neue Läufe gelten als Regression bei: Durchschnitts-FPS −5 % oder mehr, 1 %-Low −10 % oder mehr, p95-Frame-Zeit +10 % oder mehr, Speicherspitze +10 % oder mehr gegenüber der Baseline auf gleicher Hardware und gleichem Profil.

## 5. Durchführungsprotokoll (je Messung)
1. Build: QA-Development-Build des zu prüfenden Commits; Hash in den Bericht.
2. Gerät: Netzteil angeschlossen **und** einmal auf Akku (macOS drosselt auf Akku anders), Energiesparmodus aus, Helligkeit fest, alle anderen Apps beendet, Spotlight-Indizierung abgeschlossen, Raumtemperatur notieren.
3. Neustart des Spiels vor jedem kalten Lauf; zwischen warmen Läufen kein Neustart.
4. Auflösung/Profil im Log-Header prüfen (`screen`, `quality_level`, `graphics_profile`).
5. Auswertung mit `perf_analyze.py`; Bericht + JSON ablegen; Ergebnis in `docs/qa/QA_REPORT.md` eintragen.

## 6. Validierung des automatischen Grafik-Benchmarks (Kalibrierung, Owner rendering-performance, ADR-028)
| Anforderung | Prüfung | Status |
|---|---|---|
| Gerät erkennen, soweit zuverlässig | Akzeptanztests Neo-Erkennung, iPhone ≠ Neo | getestet (Harness); Gerät ungeprüft |
| Hardware analysieren | Bericht enthält CPU, GPU, Speicher, Display | Logik getestet; Unity-Erfassung ungeprüft |
| Benchmark durchführen | Unity-Kalibrierungs-Runner (`Rendering/Calibration`) | implementiert, ungeprüft in Unity |
| Profil empfehlen | Akzeptanztests Reserve, Fallback-Reihenfolge, kalte Läufe; Neo-Reserve = 25 ms Planungsziel | getestet (Harness) |
| Validierungstest | `ValidationPassed`, `SummarizeValidation` | Entscheidung getestet; Ablauf ungeprüft in Unity |
| Weitere Reduktion bei < 30 FPS | `ValidationPlan`: auch auf dem Neo streng günstigere Ladder-Stufen | getestet (Harness) |
| Ehrliche Anzeige, keine 30-FPS-Garantie | Texte ohne Garantie, Thermik-Hinweis; `TargetUnreachable` + Grund, löscht sich bei Erholung | Logik getestet; UI ungeprüft |
| Einstellungen speichern | über `ISettingsService` (kein PlayerPrefs mehr) | implementiert, ungeprüft in Unity |
| Manuelle Anpassung | `IQualityService.SetTier`, Auto-Qualität abschaltbar | implementiert, ungeprüft in Unity |
| QA-Gegenmessung | Empfohlenes Profil: 10-min-Soak auf dem Neo, Prognose vs. QA-Messung (Abweichung Durchschnitts-FPS ≤ 10 %) | offen (Hardware) |
