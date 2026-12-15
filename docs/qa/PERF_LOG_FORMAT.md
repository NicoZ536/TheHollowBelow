# THB-PERF v1 – Performance-Log-Format

Owner: Session 6 (QA). Geschrieben von `HollowBelow.QA.Perf.PerfLogWriter` (Unity: `PerfRecorder`), gelesen von `Tools/qa/perf_analyze.py`.

```
# THB-PERF v1
# device_model=<SystemInfo.deviceModel>
# graphics_profile=MacBookNeoOptimized
# ...weitere key=value-Metadaten...
t_s,frame_ms,cpu_ms,gpu_ms,alloc_mb,reserved_mb,gc_mb,scene,marker
12.3456,24.812,14.020,21.330,812.40,1490.12,96.30,Lab,
12.3712,25.601,14.551,22.010,812.41,1490.12,96.30,Lab,load_begin:QA_Bench_C_Chase
```

| Spalte | Pflicht | Bedeutung |
|---|---|---|
| `t_s` | ja | Echtzeit in Sekunden am Ende des Frames, monoton steigend |
| `frame_ms` | ja | Frame-Zeit (unskaliert) in ms, > 0 |
| `cpu_ms`, `gpu_ms` | nein | CPU-/GPU-Frame-Zeit aus `FrameTimingManager` (leer, wenn nicht verfügbar) |
| `alloc_mb`, `reserved_mb`, `gc_mb` | nein | Profiler-Speicher: alloziert, reserviert, Mono-Heap belegt |
| `scene` | nein | aktive Szene |
| `marker` | nein | 0..n Marker, getrennt durch `|` |

Marker:

| Marker | Bedeutung |
|---|---|
| `load_begin:<name>` / `load_end:<name>` | Ladephase; Frames dazwischen zählen nicht als Gameplay (keine Hänger/Einbrüche), Dauer wird als Ladezeit ausgewertet. Offene Ladephase = Fehler. |
| `error:<text>` | Fehler (Unity Error/Exception/Assert, Ladefehler, Timeout). Jeder Fehler scheitert hart. |
| `soak_begin:tier=<10|20|30|custom>:minutes=<n>` / `soak_end` | Langzeitlauf. `soak_begin` ohne `soak_end` = abgebrochener Lauf = Fehler. |
| `thermal:<state>` | optionaler Thermik-Zustand (wenn ein natives Plugin ihn liefert) |
| `event:<name>` | frei, z. B. Story-Ereignisse für die Zuordnung von Spitzen |

Regeln: Zahlen mit Punkt als Dezimaltrenner (InvariantCulture), keine Kommas/Zeilenumbrüche in Text (Writer ersetzt sie). Mehr als 1 % fehlerhafte Zeilen → Bewertung `INVALID`.
