# Performance-Testplan – THE HOLLOW BELOW

Owner: Session 6 (QA & Integration). Stand: 2026-12-15.
Verbindliche Zielwerte kommen aus `PERFORMANCE_REQUIREMENTS.md` (Session 1). Bis dieses Dokument vorliegt, gelten die QA-Standardwerte aus `Tools/qa/perf_thresholds.json`; Abweichungen werden dort angepasst, nicht im Code.

## 1. Referenzhardware

| Rolle | Gerät | Hinweis |
|---|---|---|
| **Primär (Abnahme)** | MacBook Neo (Apple A18 Pro, 8 GB Unified Memory, passiv gekühlt) | Alle Abnahmewerte gelten für dieses Gerät. Spezifikation laut Session 1 – vor dem ersten Messlauf am Gerät prüfen und in der Log-Metadaten-Zeile festhalten. |
| Sekundär | Mac mit aktiver Kühlung (M-Serie) | Gegenprobe: trennt Thermik-Effekte von Engine-Problemen. |
| Sekundär | Windows x64, Mittelklasse-GPU | Nur sofern der Windows-Build existiert (siehe `BUILD_AND_CI.md`). |

Cloud-CI hat keine GPU und keinen Mac: **Performance-Ergebnisse entstehen ausschließlich auf echter Hardware.** Kein CI-Lauf darf als Performance-Nachweis gewertet werden.

## 2. Zielwerte (QA-Standard, hart = Abnahme scheitert)

| Kennzahl | Grenze | Art |
|---|---|---|
| Durchschnitts-FPS (ohne Ladephasen) | ≥ 30 | hart |
| Leistungsreserve | ≥ 40 FPS Durchschnitt (Ziel 40–45) | weich |
| 1 %-Low-FPS (Mittel der langsamsten ⌊1 %⌋ Frames) | ≥ 25 | hart |
| Frame-Time-Budget | 33,3 ms | Referenz |
| Dauerhafte Einbrüche: Fenster ≥ 2 s mit Mittel > 33,3 ms | 0 | hart |
| Hänger > 100 ms nach 60 s Aufwärmzeit (Shader-Stall-Indikator), außerhalb von Ladephasen | ≤ 2 | hart |
| Speicher-Spitze (reserviert) | ≤ 4096 MB | hart |
| Speicher-Trend nach Aufwärmzeit (Leck-Indikator, erst ab 5 min Daten) | ≤ 2 MB/min | hart |
| FPS-Verlust erstes vs. letztes 3-min-Fenster (Thermik) | ≤ 10 % | weich |
| FPS im letzten 3-min-Fenster | ≥ 30 | hart |
| Ladezeit je Levelwechsel | ≤ 15 s | weich |
| Fehler (Error/Exception/Assert im Log) | 0 | hart |

Alle Definitionen sind identisch implementiert in `Tools/qa/perf_analyze.py`, `HollowBelow.QA.Perf.FrameStatistics` und (für FPS/1 %-Low/Perzentile) im Benchmark-System `HollowBelow.Rendering.Core.FrameStatistics`. Ein QA-Akzeptanztest prüft die Übereinstimmung.

## 3. Testszenen

Die Szenen liefert Session „Welt- und Leveldesign“. Der Soak-Runner erwartet standardmäßig die Szenennamen rechts; abweichende Namen werden per `-thb-scene-map` übergeben. **Stand: keine der Szenen existiert.** Ohne Szene bricht der Lauf mit Fehler ab (kein stilles Bestehen).

| ID | Szenario | Belastung | Prüffokus | Standard-Szenenname |
|---|---|---|---|---|
| A | Dunkler Korridor mit Taschenlampe | 1 dynamisches Spotlicht mit Schatten, Volumetrik/Nebel, Post-Processing | GPU-Fillrate, Schatten der Lampe, Post-FX-Kosten | `QA_Bench_A_DarkCorridor` |
| B | Komplexer Laborraum, mehrere Lichtquellen | viele Lichter, Reflexionen, dichte Props | Lichtanzahl pro Objekt, Forward+/Clustered Lighting, Draw Calls | `QA_Bench_B_Laboratory` |
| C | Verfolgungssequenz | Gegner-KI aktiv, Partikel, dynamisches Audio, schnelle Kamera | CPU (KI, Physik, Audio), Partikel-Overdraw, GC-Spitzen | `QA_Bench_C_Chase` |
| D | Großer Raum mit vielen Objekten | hohe Objektzahl, Sichtweite | Culling, Batching/SRP Batcher, Speicher | `QA_Bench_D_LargeHall` |
| E | Anspruchsvolle Story-Sequenz | Timeline/Cutscene, Kamerafahrten, Audio-Layer, Event-Kaskaden | Event-System, Streaming, Shader-Erstnutzung | `QA_Bench_E_StorySequence` |

Anforderung an jede Bench-Szene (an Session Welt/Level und Story übermittelt): deterministischer Ablauf (fester Kamerapfad bzw. Autopilot, feste Zufalls-Seeds), Dauer 60–120 s, startet ohne Menü, ist in den Build Settings.

## 4. Testarten

### 4.1 Kurzbenchmark je Szene (Smoke)
- Dauer 90 s pro Szene, 60 s Aufwärmzeit eingeschlossen, 3 Wiederholungen.
- Erster Lauf nach Neustart = „kalt“ (Shader-Kompilierung), Läufe 2–3 = „warm“. Hänger, die nur kalt auftreten, werden als Shader-Stall-Kandidaten gemeldet (Prewarm/PSO-Cache nötig).
- Ergebnis: `perf_analyze.py <log>` → `PASS`, `PASS_WITH_WARNINGS` oder `FAIL`.
- **Ein bestandener Kurzbenchmark ist kein bestandener Langzeittest.**

### 4.2 Langzeittests 10 / 20 / 30 min
Soak-Runner im QA-Development-Build (`-thbQaBuild`, siehe `BUILD_AND_CI.md`):

```bash
# auf dem MacBook Neo, Netzteil angeschlossen, Raumtemperatur notieren
sudo Tools/qa/macos_thermal_log.sh ~/thb_thermal_30.csv 10 &     # Thermik parallel loggen
"TheHollowBelow.app/Contents/MacOS/TheHollowBelow" \
    -thb-soak 30 -thb-scenarios A,B,C,D,E -thb-segment 120 \
    -thb-profile MacBookNeoOptimized -thb-out ~/thb_qa
kill %1
python3 Tools/qa/perf_analyze.py ~/thb_qa/soak_30min_*.csv --tier 30 \
    --thermal ~/thb_thermal_30.csv --markdown report_30.md --json report_30.json
```

- Szenen rotieren alle 120 s; jeder Wechsel ist ein echter Levelwechsel (Ladezeit und Lade-Lecks werden mitgemessen).
- Pro Frame werden Frame-Zeit, CPU-/GPU-Zeit (Frame Timing Stats), allozierter/reservierter Speicher, Mono-Heap, Szene und Marker geloggt (Format: `PERF_LOG_FORMAT.md`).
- Auswertung: Gesamtwerte, Werte pro Minute, Trend (FPS-Steigung pro Minute), Speichersteigung, Thermik-Zustände mit Zeitstempel, Ladezeiten, Fehler.
- **Stufenregel:** Ein Lauf zählt nur dann als 10/20/30-min-Test, wenn er mindestens 98 % der Dauer erreicht hat und mit `soak_end` endet. Kürzere oder abgebrochene Läufe erhalten `INCOMPLETE` bzw. `FAIL` – nie `PASS`.
- Reihenfolge: 10 min → bei Bestehen 20 min → 30 min. Zwischen den Läufen Gerät 15 min abkühlen lassen; zusätzlich einmal den 30-min-Lauf **direkt nach** dem 20-min-Lauf (heißes Gerät) als Worst Case.

### 4.3 Grafikprofil-Matrix
| Profil | A | B | C | D | E | 30 min Soak |
|---|---|---|---|---|---|---|
| MacBookNeoOptimized (Neo) | Pflicht | Pflicht | Pflicht | Pflicht | Pflicht | Pflicht |
| Automatisch empfohlenes Profil nach Benchmark | Pflicht | Pflicht | Pflicht | Pflicht | Pflicht | Pflicht |
| Eine Stufe höher als empfohlen | Stichprobe | Stichprobe | Pflicht (C) | – | – | – |
| Low / Medium / High / Ultra (sekundäre Hardware) | Stichprobe | Stichprobe | Stichprobe | Stichprobe | Stichprobe | – |

### 4.4 Regression
Jeder abgenommene Lauf wird mit Commit-Hash als Baseline unter `docs/perf-reports/` abgelegt (nur Markdown/JSON-Bericht, keine Roh-CSV im Repo). Neue Läufe gelten als Regression bei: Durchschnitts-FPS −5 % oder mehr, 1 %-Low −10 % oder mehr, p95-Frame-Zeit +10 % oder mehr, Speicherspitze +10 % oder mehr gegenüber der Baseline auf gleicher Hardware und gleichem Profil.

## 5. Durchführungsprotokoll (je Messung)
1. Build: QA-Development-Build des zu prüfenden Commits; Hash in den Bericht.
2. Gerät: Netzteil angeschlossen **und** einmal auf Akku (macOS drosselt auf Akku anders), Energiesparmodus aus, Helligkeit fest, alle anderen Apps beendet, Spotlight-Indizierung abgeschlossen, Raumtemperatur notieren.
3. Neustart des Spiels vor jedem kalten Lauf; zwischen warmen Läufen kein Neustart.
4. Auflösung/Profil im Log-Header prüfen (`screen`, `quality_level`, `graphics_profile`).
5. Auswertung mit `perf_analyze.py`; Bericht + JSON ablegen; Ergebnis in `QA_REPORT.md` eintragen.

## 6. Validierung des automatischen Grafik-Benchmarks
| Anforderung | Prüfung | Status |
|---|---|---|
| Gerät erkennen, soweit zuverlässig | Akzeptanztests `MacBookNeoIsDetectedAndTreatedAsPassivelyCooled`, `UnknownHardwareIsNotMisdetectedAsMacBookNeo`; auf echtem Neo: `device_model`/`cpu` im Bericht prüfen | Logik getestet, Gerät ungeprüft |
| Hardware analysieren | Benchmark-Bericht enthält CPU, GPU, Speicher, Display | Logik vorhanden, Unity-Erfassung fehlt |
| Benchmark durchführen | Unity-Benchmark-Runner | **fehlt** |
| Profil empfehlen | Akzeptanztests (Reserve, Fallback-Reihenfolge, kalte Läufe) | getestet (reine Logik) |
| Validierungstest | `ValidationPassed`-Tests; Ablauf im Runner | Entscheidung getestet, Ablauf **fehlt** |
| Weitere Reduktion bei < 30 FPS | Nach fehlgeschlagener Validierung muss der Ablauf weiter reduzieren und erneut validieren | **offen** (Neo hat leere Fallback-Liste) |
| Ehrliche Anzeige, keine 30-FPS-Garantie | Akzeptanztests `RecommendationTextNeverPromisesGuaranteedFrameRate`, `WhenNothingPassesTheRecommendationSaysSoHonestly`; UI-Text prüfen | Logik getestet, UI **fehlt** |
| Einstellungen speichern | über `SettingsService` (Core) | **fehlt** |
| Manuelle Anpassung | Profil/Einzelwerte änderbar, sofort wirksam, persistiert | **fehlt** |
| QA-Gegenmessung | Empfohlenes Profil 10-min-Soak auf Neo: Benchmark-Prognose vs. QA-Messung (Abweichung Durchschnitts-FPS ≤ 10 %) | offen (Hardware) |
