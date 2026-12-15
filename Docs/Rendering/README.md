# THE HOLLOW BELOW – Rendering, Grafik & Performance

Verantwortlich: Session 2 (Rendering, Graphics & Performance Engineer) · Branch `agent/rendering-performance`

Dieses Verzeichnis dokumentiert das Rendering-System: Grafikprofile (inkl. **MacBook Neo Optimized**),
adaptive Performance, Benchmark mit Auto-Optimierung, Material-/Licht-Standards und das einheitliche
visuelle Profil des Spiels.

## Dokumente

| Dokument | Inhalt |
|---|---|
| [RENDERING_API.md](RENDERING_API.md) | Öffentliche Schnittstellen für andere Sessions (Gameplay, UI, Level, Audio) |
| [GRAPHICS_PROFILES.md](GRAPHICS_PROFILES.md) | Alle Profile mit allen Werten, MacBook-Neo-Budgetplanung |
| [ADAPTIVE_PERFORMANCE.md](ADAPTIVE_PERFORMANCE.md) | Performance-Controller: Reihenfolge, Hysterese, Haltezeiten |
| [BENCHMARK.md](BENCHMARK.md) | Testszene, Metriken, Empfehlung, Validierung, Reports |
| [VISUAL_STYLE_GUIDE.md](VISUAL_STYLE_GUIDE.md) | Einheitliches visuelles Profil, Licht-, Material- und Texturregeln |
| [SETUP.md](SETUP.md) | Projekteinrichtung (Wizard) und verbleibende manuelle Schritte |
| [DECISIONS_RENDERING.md](DECISIONS_RENDERING.md) | Architekturentscheidungen (Vorschlag zur Übernahme in `DECISIONS.md`) |
| [VALIDATION.md](VALIDATION.md) | Was wie geprüft wurde – und was ausdrücklich **nicht** |

## Ausgangslage und Annahmen

Beim Start dieser Session enthielt das Repository nur `README.md`. Die angeforderten Dokumente
`PROJECT_BIBLE.md`, `ARCHITECTURE.md`, `AGENT_PROTOCOL.md`, `PERFORMANCE_REQUIREMENTS.md` und
`DECISIONS.md` existierten nicht. Daraus folgende, bewusst getroffene Annahmen:

| Annahme | Begründung | Anpassbar |
|---|---|---|
| Unity **6.3 LTS** (6000.3) mit URP **17.3** | Aktuelle LTS; alle URP-APIs wurden gegen den Quellcode des Branches `6000.3/staging` geprüft | Bei Unity 6.0: siehe `DECISIONS_RENDERING.md`, R-01 |
| Ordner `Assets/HollowBelow/Rendering/` | Eigener Namensraum, kollidiert nicht mit anderen Sessions | Verschiebbar (asmdef-basiert) |
| Namespace `HollowBelow.Rendering` | Konsistent mit Ordner | – |
| Keine Änderungen an `ProjectSettings/`-Dateien im Repo | Gehören vermutlich der Architektur-Session; Einstellungen setzt stattdessen der Setup-Wizard im Editor, nach Bestätigung | – |
| Dokumentation auf Deutsch, Code-Kommentare auf Englisch | Teamsprache Deutsch; Code international lesbar | – |

Sobald die Projektdokumente existieren, sind Abweichungen mit `ARCHITECTURE.md`/`DECISIONS.md` abzugleichen.

## Struktur

```
Assets/HollowBelow/Rendering/
  Core/        HollowBelow.Rendering.Core  – engine-unabhängig (Profile, Controller, Statistik, Empfehlung)
  Runtime/     HollowBelow.Rendering       – URP/Unity-Anbindung, Service-API, Licht, Volumetrik, Materialien
  Benchmark/   HollowBelow.Rendering.Benchmark – prozedurale Testszene, Runner, Reports
  Editor/      HollowBelow.Rendering.Editor – Setup-Wizard, Texturrichtlinie, Material-GUI, Menüs
  Shaders/     WeatheredLit, VolumetricFog, VolumetricBeam (+ Include/)
  Tests/EditMode/ NUnit-Tests (laufen in Unity *und* per `dotnet test`)
Tools/
  RenderingCoreTests/  dotnet-Testprojekt für Core
  ShaderCheck/         HLSL-Validierung gegen die echte URP-17.3-Shaderbibliothek (glslang)
  UnityCompileCheck/   Compile-Check der Unity-Schicht ohne Unity-Installation
Docs/Rendering/        diese Dokumentation
```

## Schnellstart

1. Unity 6.3 LTS, Projekt mit URP öffnen.
2. `Tools ▸ Hollow Below ▸ Rendering ▸ Setup Project Rendering` ausführen (zeigt alle Änderungen vorab).
3. Play: Der `GraphicsSettingsService` startet automatisch und wählt anhand der Hardware ein Startprofil.
4. `F3` (Development Build, Legacy Input) oder `Tools ▸ … ▸ Toggle Performance Overlay` zeigt FPS, CPU/GPU-Zeiten und Controller-Entscheidungen.
5. Benchmark: `BenchmarkRunner.Run()` aus dem Hauptmenü der UI-Session oder `Tools ▸ … ▸ Run Benchmark` im Play Mode.

## Wichtigste Einschränkung

Es liegen **keine Messwerte von echter MacBook-Neo-Hardware** vor und auch keine Messungen in Unity
(in dieser Umgebung ist kein Unity-Editor verfügbar). Alle Profilwerte sind begründete
Startwerte; der Benchmark existiert, um sie auf der Zielhardware zu bestätigen oder zu korrigieren.
Details: [VALIDATION.md](VALIDATION.md).
