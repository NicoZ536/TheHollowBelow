# System: Performance (rendering-performance)

> Owner: `rendering-performance` · Code: `Assets/_Project/Performance/`, `Rendering/Domain/{Adaptive,Calibration,Statistics,Hardware}`,
> `Rendering/Calibration/` · Stand: 2026-12-15 · Verwandt: [`rendering.md`](rendering.md), PERFORMANCE_REQUIREMENTS, ADR-028

## 1. Zweck

Messen (IPerformanceMonitor, Debug-Overlay), Bildrate halten (adaptive Qualität) und die Startkonfiguration je Gerät finden
(Kalibrierungs-Benchmark). Abnahme-Benchmarks BM-01…08, Soak- und Thermiktests gehören qa-integration (ADR-028).

## 2. IPerformanceMonitor (`PerformanceMonitor`)

- Registriert in `PerformanceInstaller` (`ServiceInstallOrder.Performance`), tickt als erster `LateUpdate`-Tickable.
- `FrameTimingManager`: CPU-Main-Thread-Arbeit (`cpuMainThreadFrameTime − cpuMainThreadPresentWaitTime`), Render-Thread, GPU.
- `ProfilerRecorder`: GC Allocated In Frame, Draw Calls, SetPass Calls, Total Used Memory, Gfx Used Memory. Nicht verfügbare Werte = −1.
- 120-Frame-Fenster über die gemeinsame `HollowBelow.Core.Diagnostics.FrameTimeStatistics` (ADR-028); Mittelwert/P95 alle 10 Frames
  aktualisiert, **0 B GC pro Frame** (feste Arrays, vorbelegter Sortierpuffer, gecachter Snapshot).
- `ResetWindow()` (z. B. nach Ladebildschirmen; die adaptive Qualität ruft es bei `GameStateChanged`).
- Debug-Overlay (F3, Input System bzw. Legacy Input) nur in Development-Builds/Editor (`#if DEVELOPMENT_BUILD || UNITY_EDITOR`):
  FPS, Avg/P95, CPU main/render, GPU, GC/Frame, Draw/SetPass, Speicher, Profil/Tier, Budget, Render Scale, Adaptive-Level und letzte Entscheidung, „TARGET UNREACHABLE“.
- Die Kalibrierungs-Statistik (`FrameStatistics`, Obermenge mit Spikes, StdAbw, Segmenten) nutzt dieselben Definitionen;
  Test `SharedStatisticsTests` vergleicht sie Wert für Wert mit `FrameTimeStatistics`.

## 3. Adaptive Qualität (`AdaptiveQualityController`, `QualityLadder`)

Prioritäten: 1. Bildrate stabilisieren, 2. Bildqualität erhalten, 3. erst dann weitere Effekte reduzieren.

Leiter (Abbau-Reihenfolge, per Test abgesichert): **Render Scale** (0,05-Schritte bis Minimum) → **Volumetrik vereinfachen** →
**Schattenauflösung** → **Schattenreichweite** (−20 %/Schritt bis 50 %) → **Partikel** → **weitere GPU-Effekte** (Bloom-HQ, DoF-HQ,
Motion-Blur-Qualität, Contact-Shadow-Schritte, Soft-Shadow-Qualität, SSAO-Stufen, Schattenlichter, Contact Shadows aus,
Volumetrik aus, SSAO aus). Über der Basis liegen nur höhere Render Scales bis `maxRenderScale`.

MacBook Neo (aus dem Code generiert):

```
LADDER baseline=2 max=15
0: Resolution: Render scale 0.80 -> 0.75
1: Resolution: Render scale 0.75 -> 0.70
2: Resolution: Render scale 0.70 -> 0.65
3: Resolution: Render scale 0.65 -> 0.60
4: ShadowResolution: Shadow maps main 1024->512, atlas 2048->1024
5: ShadowDistance: Shadow distance 30 -> 24
6: ShadowDistance: Shadow distance 24 -> 19.2
7: ShadowDistance: Shadow distance 19.2 -> 15
8: Particles: Particles Medium -> Low
9: Particles: Soft particles off
10: Effects: Contact shadow steps 6 -> 4
11: Effects: Shadowed lights 2 -> 1
12: Effects: Contact shadows off
13: Effects: Volumetric fog off (beams remain)
14: Effects: SSAO off
```

| Mechanismus | Standard |
|---|---|
| Fenster / Auswertung | 2 s gleitend, alle 0,5 s; Metrik p90 der **GPU-Zeit** (ohne GPU-Timing: Frame-Zeit) |
| Hysterese | Abbau > 95 % Budget (1 s anhaltend), Aufbau < 78 % (4 s anhaltend) |
| Haltezeiten | ≥ 1 s zwischen Abbau-Schritten, ≥ 6 s nach jeder Änderung vor Aufbau |
| Starke Überlast | > 135 % ⇒ 2 Stufen |
| Gelernte Kosten | Ersparnis je Schritt gemessen; Aufbau nur, wenn er sicher ins Budget passt |
| Anti-Oszillation | Abbau < 12 s nach Aufbau ⇒ Aufbau-Wartezeit verdoppelt (max. 120 s), Reset nach 90 s |
| Hitches | Einzelne Frames > 3 × Budget werden ignoriert; **mehr als 8 in Folge = Dauerüberlast** und werden ausgewertet |
| Sehr niedrige Bildraten | Auswertung auch mit < 20 Frames, wenn das Fenster zu ≥ 75 % gefüllt ist |
| CPU-Limit | CPU-p90 > Budget und CPU-gebunden ⇒ kein GPU-Abbau, Signal „Ziel unerreichbar (CPU-bound)“ |
| **Ziel unerreichbar** (#57) | Unterste Stufe erreicht und Budget weiter überschritten (3 s) oder CPU-gebunden ⇒ `TargetUnreachable` + Grund + Event; `QualityService.SuggestedLowerTier` für die UI |
| Pausen | `GameStateChanged` (nur Playing/Cutscene messen), Fokusverlust |
| Abschaltbar | `gfx.auto_quality` = aus ⇒ Profil exakt, manuelle Render Scale (`gfx.render_scale`) |

## 4. Kalibrierungs-Benchmark (R-03, ADR-028)

Spielerseitig, beim Erststart oder aus dem Optionsmenü (`BenchmarkRunner.Run`). Prozedurale, reproduzierbare Szene (Seed 20261215,
alles an der Benchmark-Uhr): **Wartungshalle** (8 Praktikal-Lichter, davon 4 schattiert – mehr als jedes Budget, 2 Spots, Mondlicht,
Emissive, 360 Kisten), **Dunkles Lager** (nur schwankende Taschenlampe, Nebel, 150 Schattenwerfer), **Geflutetes Atrium**
(Staub/Dampf/Funken, 6 Glasscheiben, 6 geskinnte Kreaturen, Lüfter, schwingende Lampe, 2000 Kleinteile, Pfützen, Reflection Probe).

Ablauf: je Kandidat 1 kalter + N warme Läufe **ungedrosselt** → Zusammenfassung → Empfehlung → **Validierung mit echtem Frame-Cap**
entlang des Validierungsplans → Bericht → `IQualityService.SetTier` (+ Auto-Qualität an, falls reduziert/unbestanden) →
`gfx.calibration_fingerprint` (GPU, Grafik-API, Speicher, Display). `QualityService.NeedsCalibration` ist wahr, solange der
gespeicherte Fingerabdruck nicht zur aktuellen Hardware passt – ein GPU- oder Displaywechsel fordert eine neue Kalibrierung an.

Kandidaten: MacBook Neo ⇒ nur „MacBook Neo Optimized“; sonst Ultra → High → Medium → Low → Neo-Profil (30-FPS-Notlösung).

**Validierungsplan (#57):** Empfehlung → Fallback-Profile → das günstigste Profil zusätzlich entlang seiner Leiter reduziert.
Auf dem MacBook Neo (aus dem Code generiert):

```
PLAN
MacBookNeoOptimized level=-1 profile as defined
MacBookNeoOptimized level=4 reduced: minimum render scale
MacBookNeoOptimized level=9 reduced: minimum render scale, simpler shadows/volumetrics/particles
MacBookNeoOptimized level=15 reduced: lowest quality level
```

Besteht keine Konfiguration, meldet der Bericht **„Target unreachable“** ehrlich; das Spiel läuft dann mit der günstigsten
Konfiguration und aktiver adaptiver Qualität.

| Metrik | Definition |
|---|---|
| Ø-FPS | Frames / Gesamtzeit (zeitgewichtet) |
| 1 %-Low | 1000 / Mittel der langsamsten ⌊1 %⌋ Frames (gleich ADR-028) |
| Perzentile | linear interpoliert; p90/p95/p99, Median, StdAbw, Max – gesamt und je Segment |
| CPU/GPU | FrameTimingManager; GPU-„Auslastung“ nur **geschätzt** (GPU-Zeit / Frame-Zeit) – kein Hardware-Zähler |
| Speicher | Spitzen System/Total/Gfx Used Memory (ProfilerRecorder) und Managed Heap |
| Shader-/PSO-Hitches | Spikes im kalten Lauf minus typische Spikes warmer Läufe (Heuristik) |
| Spikes | Frames > max(2 × Median, 1,5 × Budget) |

| Kriterium | Aktiv gekühlt | Passiv gekühlt (Neo, MacBook Air) |
|---|---|---|
| p95 max(GPU, CPU) | ≤ 85 % Budget | ≤ 75 % (= 25 ms bei 30 FPS, §9) |
| Streuung Ø-FPS > 6 % | −5 Pp. Reserve | dito |
| 1 %-Low | ≥ 80 % Ziel | dito |
| Spikes | ≤ 6/min | dito |
| Speicher | ≤ Spielbudget (≤ 3,0 GB auf 8 GB) | dito |
| Validierung (gedrosselt) | p95 ≤ Grenze + 7 Pp. (max. 95 %), ≤ 2 % verpasste Präsentations-Slots | dito |

Berichte: `persistentDataPath/calibration/<UTC>/report.json|report.md|frames.csv`. Ein kurzer Lauf misst **kein**
thermisches Langzeitverhalten – das steht im Bericht und in der Fortschrittsanzeige; Soak/Thermik: qa-integration.

## 5. Tests

`Rendering/Tests/Domain`: Regelkreis-Tests mit synthetischem GPU-Kostenmodell (Konvergenz, Auflösung zuerst, ≤ 4 Wechsel in
10 min konstanter Last, Rückkehr, CPU-Limit, Hitches, Abschalten, gelernte Kosten, ohne GPU-Timing, Ziel unerreichbar),
Empfehlung/Validierung/Reduktionsplan, Statistik, Hardware-Klassifizierung, Speicherplanung. Zwei echte Fehler wurden dabei
gefunden und behoben: Dauerüberlast > 3 × Budget wurde als „Hitches“ verworfen, und unter ≈ 10 FPS kam nie eine Auswertung zustande.

## 6. Einschränkungen

- Keine Messwerte von MacBook-Neo-Hardware; alle Schwellen sind Startwerte.
- Render-Thread-gebundene Situationen werden nicht als CPU-Limit erkannt (Snapshot enthält Main-Thread-Zeit).
- Ohne „Frame Timing Stats“ (Player Settings, lead) nur Frame-Zeit-Fallback mit vorsichtigem Aufbau (Probe alle ≥ 20 s).
- Ein erreichter reduzierter Ladder-Level wird nicht persistiert (kein Key); die adaptive Qualität erreicht ihn wieder.
