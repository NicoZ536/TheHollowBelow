# Rendering-API für andere Sessions

Diese Schnittstellen sind stabil gedacht. Änderungen werden hier und in `DECISIONS_RENDERING.md`
dokumentiert. Alles liegt im Namespace `HollowBelow.Rendering` (Engine-unabhängige Typen in
`HollowBelow.Rendering.Core`). Assembly-Referenz: `HollowBelow.Rendering` (Benchmark:
`HollowBelow.Rendering.Benchmark`).

## 1. GraphicsSettingsService (zentraler Einstiegspunkt)

Wird automatisch vor dem ersten Szenenladen erzeugt (`DontDestroyOnLoad`). Kein Prefab, keine
Szeneneinrichtung nötig.

```csharp
using HollowBelow.Rendering;
using HollowBelow.Rendering.Core;

var gfx = GraphicsSettingsService.Instance;
```

### Profile und Einstellungen (für das Optionsmenü der UI-Session)

| Member | Beschreibung |
|---|---|
| `GraphicsProfileId ActiveProfile` | Aktives Profil: `MacBookNeoOptimized`, `Low`, `Medium`, `High`, `Ultra`, `Custom` |
| `void SetProfile(GraphicsProfileId id)` | Wechselt sofort, ohne Neustart; wird gespeichert |
| `GraphicsSettingsData ProfileSettings` | Kopie der Profilwerte (vor adaptiven Anpassungen) |
| `GraphicsSettingsData EffectiveSettings` | Kopie der aktuell angewendeten Werte |
| `GraphicsSettingsData GetCustomSettingsOrSeed()` | Gespeicherte Custom-Werte oder Kopie des aktiven Profils als Ausgangspunkt |
| `IReadOnlyList<string> SetCustomSettings(GraphicsSettingsData s)` | Validiert, speichert und aktiviert Custom; liefert jede Korrektur als Text (z. B. „STP requires temporal anti-aliasing“) |
| `bool AdaptiveEnabled` | Spieleroption „Automatische Anpassung“ (Standard an) |
| `bool MotionBlurEnabled` | Spieleroption Bewegungsunschärfe (Standard aus, Barrierefreiheit) |
| `event Action<GraphicsSettingsData> SettingsApplied` | Nach jeder Anwendung (Profilwechsel, adaptiver Schritt, Option) |
| `event Action<GraphicsProfileId> ProfileChanged` | Nach Profilwechsel durch den Spieler |
| `bool NeedsFirstLaunchBenchmark` | `true`, wenn auf dieser Hardware noch kein Benchmark lief (Hauptmenü sollte ihn anbieten) |
| `HardwareInfo Hardware`, `HardwareClass HardwareClass` | Erkannte Hardware (z. B. `MacBookNeo`) |
| `AdaptiveQualityController Adaptive` | Nur lesend: `Level`, `LastDecision`, `Bound`, `CurrentGpuPercentileMs` … |

Alle Felder von `GraphicsSettingsData` sind in [GRAPHICS_PROFILES.md](GRAPHICS_PROFILES.md) beschrieben.
Welche Optionen im Custom-Menü gezeigt werden, entscheidet die UI-Session; empfohlen sind
Profil, Auflösungsskala/Upscaler, Schatten, SSAO, Volumetrik, Partikel, Texturen, Bewegungsunschärfe,
Bildrate (30/60/unbegrenzt) und „Automatische Anpassung“.

### Pflicht-Hooks für Gameplay/Level-Streaming

```csharp
gfx.BeginLoading();   // vor Ladebildschirm, Szenenwechsel, großem Streaming-Burst, Kamera-Schnitt
// ... laden ...
gfx.EndLoading();     // Aufrufe dürfen verschachtelt werden
```

Während `Loading` ignoriert der adaptive Controller Frames. Ohne diese Hooks würden Lade-Hitches
die Qualität unnötig senken.

```csharp
gfx.RegisterCamera(cutsceneCamera);   // zusätzliche Basiskameras ohne Tag "MainCamera"
gfx.UnregisterCamera(cutsceneCamera);
```

Die Kamera mit Tag `MainCamera` wird automatisch erkannt und konfiguriert (AA/TAA/STP, SSAO-Renderer).

## 2. Komponenten (Gameplay- und Level-Seite)

| Komponente | Wo | Vertrag |
|---|---|---|
| `HeroLight` | Taschenlampe des Spielers (Light) | Immer aktiv im Lichtbudget, erster Schatten-Slot, Contact Shadows, Volumetrik-Priorität. Keine weitere Logik nötig. |
| `ManagedLight` | Jede Echtzeit-Lampe, die das Budget abschalten darf | **Gameplay schreibt nie `Light.enabled`/`Light.intensity` direkt**, sondern `GameplayEnabled`/`GameplayIntensity` (Flackern, Stromausfall). Endintensität = Gameplay × Budget-Fade. `priority` 0–5 für story-relevante Lichter. |
| `VolumetricLight` | Spot/Point-Licht, das im Nebel streuen soll | `intensityMultiplier`, `rangeFraction`; `occlusionMask` blendet Lichter hinter Wänden aus. |
| `VolumetricBeam` | Spotlichter mit sichtbarem Lichtkegel | Funktioniert auch ohne Raymarch-Nebel (Low-Profil). |
| `ParticleQualityScaler` | Jedes Ambient-/VFX-Partikelsystem | Skaliert Emission/MaxParticles je Qualität; `minimumScale = 1` für spielrelevante Partikel. |
| `WeatheringController` | Ein Objekt pro Level/Bereich | Globale Nässe, Wasserlinie, Feuchteband, Pfützen, Schmutz-/Schlieren-Multiplikator; per Code änderbar, danach `Publish()`. |

Lichter **ohne** `ManagedLight` werden nie abgeschaltet; nur ihre Schatten werden budgetiert.

## 3. Materialien

* Standard-Umgebungsmaterial: Shader `HollowBelow/WeatheredLit` (PBR, Metallic-Workflow).
  Texturen: Albedo, Normal Map, **Mask Map** (R Metallic, G Occlusion, B Weathering/Kavitäten,
  A Smoothness), optional Emission. Siehe [VISUAL_STYLE_GUIDE.md](VISUAL_STYLE_GUIDE.md).
* Transparente Oberflächen (Glas, Flüssigkeiten): URP `Lit` (Transparent).
* Charaktere/Gegner: URP `Lit` oder `WeatheredLit` mit niedrigem `_Weathering` – Abstimmung mit der Art-/Gegner-Session.
* Per Code erzeugte WeatheredLit-Materialien: `WeatheredLitMaterial.UpdateKeywords(material)` aufrufen.

## 4. Benchmark (UI-/Hauptmenü-Session)

```csharp
using HollowBelow.Rendering.Benchmark;

if (GraphicsSettingsService.Instance.NeedsFirstLaunchBenchmark)
    BenchmarkRunner.Run(BenchmarkOptions.Quick(), report =>
    {
        // report.finalProfile, report.finalProfileValidated, report.recommendation.notes
    });
```

* `BenchmarkRunner.Current.Stage` / `.Progress` für eine eigene Fortschrittsanzeige (`options.showProgress = false` blendet die eingebaute aus).
* `BenchmarkRunner.Current.Abort()` bricht nach dem aktuellen Durchlauf ab und stellt die Einstellungen wieder her.
* Der Benchmark deaktiviert während des Laufs alle anderen Kameras/AudioListener und stellt sie danach wieder her. Er sollte aus dem Hauptmenü gestartet werden, nicht während des Spiels.

## 5. Diagnose

* `PerformanceOverlay.Visible = true;` – IMGUI-Overlay (keine Abhängigkeit zum UI-Stack der Projekt-UI).
* `RenderingQualityState.Current` – statischer Schnappschuss der wirksamen Einstellungen (nicht verändern).

## 6. Regeln für andere Sessions

1. Keine eigenen Änderungen an `QualitySettings`, `Application.targetFrameRate`, `QualitySettings.vSyncCount`,
   URP-Asset oder Post-Processing-Qualitätsparametern – das überschreibt der Service beim nächsten Anwenden.
   Wünsche bitte als Anfrage an Session 2.
2. Art-Direction-Volumes (lokale Volumes in Levels) dürfen Farbe, Belichtung, Bloom-Intensität,
   DoF-Fokus usw. setzen. Das Qualitäts-Volume (Priorität 1000) schaltet nur Effekte ab oder ändert
   deren Sampling-Qualität.
3. Neue Echtzeit-Lichter: Schatten nur wo nötig; `ManagedLight` hinzufügen, wenn das Licht verzichtbar ist.
4. Kamera-Stacking vermeiden: TAA/STP laufen nicht auf Overlay-Stacks (URP-Einschränkung).
