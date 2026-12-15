# Validierungsstand

Ehrliche Übersicht, was geprüft wurde und wie. In dieser Cloud-Umgebung steht **kein Unity-Editor**
und **keine MacBook-Neo-Hardware** zur Verfügung.

## Geprüft

| Bereich | Methode | Ergebnis |
|---|---|---|
| Kernlogik (Profile, Validator, Statistik, Leiter, Controller, Empfehlung, Validierung, Hardware, Speicher) | 58 NUnit-Tests, `dotnet test Tools/RenderingCoreTests` (dieselben Dateien laufen als Unity-EditMode-Tests) | 58/58 bestanden |
| Adaptiver Controller im Regelkreis | Synthetisches GPU-Kostenmodell (Konvergenz, Stabilität 10 min, Rückkehr, CPU-Limit, Hitches, ohne GPU-Timing) | bestanden |
| C#-Laufzeit- und Benchmark-Code | Kompiliert gegen UnityEngine-2021.3-Referenzassemblies + URP-17.3-Signatur-Stubs (`Tools/UnityCompileCheck`) | Fehlerfrei bis auf 5 erwartete Unity-6-APIs, die in 2021.3 fehlen (`FrameTiming.cpuMainThreadFrameTime`, `…PresentWaitTime`, `…RenderThreadFrameTime`, `Resolution.refreshRateRatio`, `QualitySettings.globalTextureMipmapLimit`) |
| Dadurch gefundener Fehler | `Light.lightmapBakeType` ist nur im Editor verfügbar | behoben (`Light.bakingOutput`) |
| URP-API-Nutzung | Jede verwendete Property/Methode (Setter-Sichtbarkeit, Enums, Render-Graph-Signaturen, serialisierte Feldnamen für den Wizard) gegen den URP-17.3-Quellcode geprüft | zwei interne Setter im Wizard entfernt |
| Shader | HLSL gegen die echte URP-17.3-Shaderbibliothek mit glslang kompiliert (`Tools/ShaderCheck`): VolumetricBeam, VolumetricFog (2 Varianten), BenchmarkParticle, WeatheredLit (5 Pässe × 5 Keyword-Kombinationen inkl. Forward+, Schatten, Contact Shadows, SSAO, Lightmaps, DBuffer, Debug Display) | 31/31 ok |

## Nicht geprüft (muss in Unity bzw. auf Hardware erfolgen)

| Bereich | Risiko | Nächster Schritt |
|---|---|---|
| Kompilierung im Unity-Editor (inkl. Editor-Assembly, für die keine Referenzen verfügbar waren) | Gering–mittel | Projekt öffnen, Konsole prüfen |
| Metal-/D3D-Codegenerierung der Shader, Unity-Shader-Warnungen | Gering | Shader im Editor kompilieren |
| Visuelle Qualität (Weathering-Look, Nebel, Contact Shadows, Grading) | Mittel – Parameter sind Startwerte | Look-Dev-Session mit Art |
| Laufzeitverhalten des Setup-Wizards (SerializedObject-Pfade) | Gering–mittel; fehlende Felder werden als Warnung gemeldet | Wizard einmal ausführen |
| **Performance aller Profile** | **Hoch – keine Messwerte** | Benchmark auf Zielhardware (siehe BENCHMARK.md) |
| **MacBook-Neo-Profil auf echter Hardware** | **Hoch** | Release-Build auf MacBook Neo, `BenchmarkOptions.Full()` + Soak |
| Thermisches Langzeitverhalten | Nicht durch den Benchmark messbar | Langer Spieltest mit Overlay |
| FrameTimingManager-GPU-Zeiten auf Metal im Player | Mittel (Fallback vorhanden) | Overlay „GPU … ms“ im Build prüfen |

## Gemessene Performancewerte

**Keine.** Es wurden keine Benchmark-Ergebnisse erzeugt oder geschätzt und als Messung ausgegeben.
Die Zahlen in [GRAPHICS_PROFILES.md](GRAPHICS_PROFILES.md) sind ausdrücklich Planungswerte.
