# Benchmark & Auto-Optimierung

Code: `Benchmark/` (Szene, Runner, Reports) und `Core/Benchmark/` (Statistik-Auswertung,
Empfehlung, Validierung – unit-getestet).

## Testszene (reproduzierbar)

Prozedural aus festem Seed (`20261215`) in eine eigene Szene gebaut – keine Assets von der Festplatte,
daher auf jeder Maschine identisch und unabhängig vom Stand der Art-Pipeline. Alle Bewegungen
hängen an der Benchmark-Uhr, nicht an der Framezahl.

| Segment | Belastung | Inhalte |
|---|---|---|
| 1 Wartungshalle | Innenraum mit komplexer Beleuchtung, viele Objekte, mehrere Schattenwerfer | 8 warme Praktikal-Lichter (4 mit Schatten – mehr als jedes Profil erlaubt ⇒ Budgettest), 2 Spots mit Schatten, schattierendes Mondlicht, Emissive-Panels, 12 Säulen, 10 Regale mit ≈ 360 Kisten, Deckenrohre |
| 2 Dunkles Lager | Dunkler Raum mit dynamischer Taschenlampe, Nebel | Kein Licht außer der schwankenden Taschenlampe (Hero Light: Schatten, Contact Shadows, Volumetrik, Beam), 140 Trümmer + 12 Fässer als Schattenwerfer |
| 3 Geflutetes Atrium | Partikel, transparente Flächen, Gegner/animierte Objekte, komplexe Materialien, viele Objekte | Staub/Dampf/Funken, 6 Glasscheiben, 6 geskinnte Kreaturen (4 Knochen, ≈ 500 Vertices), 3 rotierende Lüfter, schwingende Schattenlampe, 2000 Kleinteile, nasser Boden mit Pfützen, Realtime-Reflection-Probe |

Materialien: `WeatheredLit` mit prozedural erzeugten Albedo-/Normal-/Mask-Maps (512²);
ohne das Shader-Asset automatisch URP/Lit (im Report vermerkt).

## Ablauf

1. Szene aufbauen; andere Kameras/AudioListener werden temporär deaktiviert.
2. Für jedes Kandidatenprofil (Hardwareklasse bestimmt Liste und Reihenfolge):
   * **Kalter Durchlauf** (erste Anwendung des Profils, Shader-/PSO-Kompilierung inklusive) – nur zur Hitch-Schätzung.
   * **N warme Durchläufe** (Standard Quick: 2, Full: 3) à 30 s entlang derselben Kamerafahrt,
     **ungedrosselt** (vSync aus, kein Frame-Cap, adaptiv aus), damit echte Reserve messbar ist.
   * Abbruch der weiteren Läufe, wenn p95-Arbeitszeit > 135 % des Budgets.
   * Quick-Modus stoppt beim ersten bestandenen Profil (Kandidaten sind von hoher zu niedriger Qualität sortiert).
3. Empfehlung (`BenchmarkRecommender.Recommend`).
4. **Validierung**: empfohlenes Profil 20 s mit seinem echten Frame-Cap/vSync. Scheitert sie, wird
   der nächste Fallback validiert (max. 3 Versuche).
5. Optional **Soak-Test** (`soakMinutes > 0`) mit eingeschalteter Adaptivität.
6. Reports schreiben, Profil anwenden (falls `applyRecommendation`), Szene abbauen.

Kandidaten: MacBook Neo ⇒ nur `MacBook Neo Optimized` (Low würde 60 FPS anstreben und
erheblich mehr Bildqualität opfern als die adaptive Leiter des Neo-Profils). Andere Hardware ⇒
Ultra, High, Medium, Low, zuletzt MacBook Neo Optimized als 30-FPS-Notlösung.

## Metriken

| Metrik | Definition |
|---|---|
| Durchschnitts-FPS | Frames / Gesamtzeit (zeitgewichtet) |
| 1 %-Low-FPS | 1000 / Mittelwert der langsamsten 1 % Frame-Zeiten (mind. 1 Frame); zusätzlich 0,1 %-Low |
| Frame-Zeiten | Mittel, Median, StdAbw, Min/Max, p90/p95/p99 – gesamt und je Segment |
| CPU-Frame-Zeit | `cpuMainThreadFrameTime − cpuMainThreadPresentWaitTime`, max. mit Render-Thread-Zeit (FrameTimingManager) |
| GPU-Zeit | `gpuFrameTime` (FrameTimingManager); falls nicht verfügbar, als „nicht verfügbar“ markiert |
| GPU-Auslastung | **Geschätzt** als mittlere GPU-Zeit / mittlere Frame-Zeit. Unity bietet keinen Hardware-Auslastungszähler – der Report nennt den Wert ausdrücklich „estimated“. |
| Speicher | Spitzen von `Total Used Memory`, `System Used Memory`, `Gfx Used Memory` (ProfilerRecorder, sofern im Build verfügbar) und `Profiler.GetTotalAllocatedMemoryLong` |
| Shader-Kompilierungsprobleme | Spikes im kalten Lauf minus typische Spikes warmer Läufe ⇒ „suspected shader/PSO compile hitches“ (Heuristik, kein direkter Compiler-Zähler) |
| Frame-Time-Spitzen | Frames > max(2 × Median, 1,5 × Budget); als Anzahl und pro Minute |

## Bestehenskriterien

| Kriterium | Aktive Kühlung | Passive Kühlung (MacBook Neo, MacBook Air) |
|---|---|---|
| p95 der limitierenden Arbeitszeit (max(GPU, CPU)) | ≤ 85 % Budget | ≤ 78 % Budget |
| Lauf-zu-Lauf-Streuung (Variationskoeffizient Ø-FPS) > 6 % | Grenze −5 Prozentpunkte | dito |
| 1 %-Low | ≥ 80 % Ziel-FPS | dito |
| Spikes | ≤ 6 / min | dito |
| Speicher | ≤ Spielbudget (`MemoryBudgetPlanner`) | dito |
| **Validierung** (gedrosselt) | p95-Arbeitszeit ≤ Grenze + 7 Pp. (max. 95 %); ≤ 2 % Frames verpassen ihren Präsentations-Slot; Spikes; Speicher | dito |

## Grenzen (werden im Spiel und im Report angezeigt)

* Ein Benchmark von wenigen Minuten **kann thermisches Langzeitverhalten nicht zuverlässig messen**.
  Gegenmaßnahmen: strengere Reserve auf passiv gekühlten Geräten, adaptive Steuerung zur Laufzeit,
  optionaler Soak-Test – dessen Ergebnis ist ausdrücklich nur ein Indiz.
* Editor-Messungen enthalten Editor-Overhead; aussagekräftig sind nur Release-Builds auf der Zielmaschine.
* Die Testszene ist eine repräsentative Last, nicht das fertige Spiel. Mit echten Levels sollte sie
  nachkalibriert werden (Lichtanzahl, Materialkomplexität, Dichte).

## Reports

`Application.persistentDataPath/Benchmarks/<UTC-Zeitstempel>/`

* `report.json` – vollständiger Report (Hardware, alle Läufe, Segmente, Zusammenfassungen, Empfehlung, Validierung, Notizen)
* `report.md` – lesbare Zusammenfassung
* `frames.csv` – Rohdaten pro Frame (`profile,run,validation,segment,time_s,frame_ms,cpu_ms,gpu_ms`)

## Messung auf dem MacBook Neo (Vorgehen)

1. Release-Build (nicht Development) für macOS/Apple Silicon, Metal.
2. Netzteil angeschlossen und abgezogen jeweils einmal messen; Raumtemperatur notieren.
3. `BenchmarkOptions.Full()` mit `soakMinutes = 10` starten.
4. Den Ordner `Benchmarks/<Zeitstempel>` an Session 2 übergeben; Profilwerte werden danach kalibriert.

**Stand:** Es liegen noch keine Messwerte vor.
