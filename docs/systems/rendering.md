# System: Rendering (rendering-performance)

> Owner: `rendering-performance` · Code: `Assets/_Project/Rendering/` · Stand: 2026-12-15
> Verwandt: [`performance.md`](performance.md) (Monitor, adaptive Qualität, Kalibrierung) · PERFORMANCE_REQUIREMENTS §3–§6 · ADR-002/003/028

## 1. Zweck

Fotorealistische, atmosphärische Darstellung bei stabilen ≥ 30 FPS auf dem MacBook Neo und deutlich besserer Grafik auf
stärkerer Hardware: URP-Konfiguration je Tier, Profilsystem, Licht- und Materialtechnik (Schatten, Contact Shadows,
SSAO, Volumetrik, Alterung/Nässe), einheitliches visuelles Profil, Laufzeitumschaltung ohne Neustart.
Raytracing wird nirgends verwendet; alle Effekte sind Rasterverfahren.

## 2. Architektur

```
Rendering/Domain   (HollowBelow.Rendering.Domain, engine-frei, nur HollowBelow.Core)
  Settings/   GraphicsSettingsData, BuiltInProfiles, ProfileResolver (Tier ↔ Profil), SettingsValidator,
              GraphicsSettingsComposer (Profil + gfx.*-Optionen, Frame-Pacing), ParticleScale
  Adaptive/   QualityLadder, AdaptiveQualityController           → performance.md
  Calibration/BenchmarkModels, BenchmarkRecommender (Empfehlung, Validierung, Reduktionsplan) → performance.md
  Hardware/   HardwareClassifier (MacBook-Neo-Erkennung), MemoryBudgetPlanner (≤ 3,0 GB Footprint)
  Statistics/ FrameStatistics (Kalibrierungs-Obermenge, Definitionen = Core FrameTimeStatistics), RollingWindow
Rendering/Runtime  (HollowBelow.Rendering)
  Quality/    QualityService (IQualityService), RenderingInstaller, UrpSettingsApplier, CameraConfigurator,
              QualityVolumeController, RenderingConfig (SO), RenderingQualityState, HardwareProbe
  Lighting/   ManagedLight, HeroLight, LightBudget (Tickable), ContactShadowsFeature
  Volumetrics/VolumetricFogFeature (Render Graph), VolumetricLight, VolumetricBeam
  Materials/  WeatheringController, WeatheredLitMaterial
  Effects/    ParticleQualityScaler, DecalQualityScaler
Rendering/Calibration (HollowBelow.Rendering.Calibration) – Kalibrierungs-Benchmark (performance.md)
Rendering/Editor   – Generator „Hollow Below/Rendering/Generate Pipeline Assets“, WeatheredLit-Inspector, Menüs
Rendering/Shaders  – HollowBelow/WeatheredLit, Hidden/HollowBelow/VolumetricFog, HollowBelow/VolumetricBeam
Rendering/Tests/Domain + DotNetHarness~ (RenderingTests.csproj, ShaderCheck, UnityCompileCheck)
```

**Datenfluss:** `ISettingsService` (gfx.*) → `QualityService.Rebuild()` → `ProfileResolver.ForTier(tier, Hardware)` →
`MemoryBudgetPlanner.ClampToHardware` → `GraphicsSettingsComposer.Compose` (Optionen, Frame-Pacing) → `QualityLadder` →
`AdaptiveQualityController` (Level) → `ApplyEffective`: `UrpSettingsApplier` (private Laufzeitkopie des Profil-Templates,
QualitySettings), `QualityVolumeController` (Qualitäts-Overrides), `RenderingQualityState` (Renderer-Features, Shader),
Partikel/Decals; Kameras erhalten AA/SSAO-Renderer beim nächsten Rendern (`CameraConfigurator`, kein `Camera.main`).

**Verifizierte URP-17.3-Fakten, die das Design bestimmen** (Quellcode des Branches `6000.3/staging` geprüft):
- URP deaktiviert TAA/STP für Kameras mit `allowDynamicResolution` (`UniversalCameraData.IsTemporalAAEnabled`) und
  skaliert FSR/STP nur über `renderScale` → **Dynamic Resolution über quantisierte `renderScale`-Stufen**, nicht `ScalableBufferManager`.
- STP erzwingt TAA nur, solange es hochskaliert; bei Render Scale 1 gilt das Kamera-AA (SMAA) → Tier-Tabelle „SMAA + STP“ ist konsistent.
- SSAO-Einstellungen sind `internal`, das Feature ist einmal pro Renderer erlaubt → **4 Renderer-Varianten** (AO High/Medium/Low/Off), Auswahl per `SetRenderer`.
- Soft-Shadow-Qualität und Schatten-Tier-Auflösungen sind am Asset `internal` → Soft-Qualität pro Licht (`UniversalAdditionalLightData`), Tier-Auflösungen **pro Profil-Template** (Generator).
- MetalFX ist **nicht** integriert (kein eingebauter URP-17.3-Upscaler); verfügbar sind Bilinear, FSR1, STP.

## 3. Contracts

| Contract | Rolle |
|---|---|
| `IQualityService` | **implementiert** (`QualityService`): `CurrentTier`, `AutoQualityEnabled`, `CurrentRenderScale`, `SetTier`, `SetAutoQuality` (schreiben `gfx.quality_tier` / `gfx.auto_quality`) |
| `QualityTierChanged` | **publiziert** bei Tier-Wechsel |
| `IPerformanceMonitor` | genutzt (GPU/CPU-Zeiten für die adaptive Qualität) |
| `ISettingsService` + `SettingKeys` (Contracts 0.5.0) | gelesen: `gfx.quality_tier`, `gfx.auto_quality`, `gfx.render_scale`, `gfx.upscaler`, `gfx.frame_rate_cap`, `gfx.vsync`, `gfx.brightness`, `gfx.film_grain`, `gfx.motion_blur`, `gfx.custom_enabled` + `gfx.shadow_quality`/`ssao`/`volumetrics`/`contact_shadows`/`texture_quality`/`particles`, `a11y.reduce_motion`; geschrieben (Kalibrierung): `gfx.quality_tier`, `gfx.auto_quality`, `gfx.calibration_fingerprint`; reagiert auf `SettingChanged` |
| `GameStateChanged` | Adaptive Messung nur in `Playing`/`Cutscene`; Laden/Menüs/Pause leeren die Fenster |
| `PerceptionDistortionRequested`, `CouplingChanged`, `PlayerVitalsChanged` | **empfangen** (`PerceptionEffectsService`, R-05, siehe §5 „Wahrnehmungseffekte“); `ICouplingState` optional für den Startwert; liest `a11y.distortion_intensity`, `a11y.reduce_flashing`, `a11y.reduce_motion` |

**Tier ↔ Profil:** Die Contracts kennen 4 Tiers. Intern gibt es 6 Profile: **MacBook Neo Optimized** ist das, worauf
Tier Medium auf MacBook-Neo-Hardware aufgelöst wird (PERFORMANCE_REQUIREMENTS §4 „Medium (Neo)“); auf anderer Hardware
wird Medium zum PC-Profil „Medium“ (60 FPS). Andere Systeme sehen `QualityTier.Medium`.

**Custom** (`gfx.custom_enabled`): Das Tier-Profil bleibt Basis (Frame-Pacing, Auflösung, Post), darüber gelten die Einzelwerte:
`gfx.shadow_quality` 0–3 übernimmt den kompletten Schattenblock des genannten Tiers samt dessen Pipeline-Template (Schatten-Tier-
Auflösungen), `gfx.ssao` und `gfx.volumetrics` 0–3 (Off…High), `gfx.contact_shadows`, `gfx.texture_quality` 0–2 (Mip-Limit 1/512 MB,
0/768 MB, 0/2048 MB, jeweils durch das Speicherbudget des Geräts begrenzt), `gfx.particles` 0–2 (50/100/150 %). Adaptive Qualität
arbeitet auch auf Custom. Getestet in `ComposerTests.Custom_*`. **Motion Blur** (`gfx.motion_blur`) ist Opt-in und wird von
`a11y.reduce_motion` immer abgeschaltet.

Erweiterte, nicht-vertragliche API von `QualityService` (für UI/Kalibrierung dieser Session; per
`Game.Services.TryResolve(out QualityService q)`): `ActiveProfile`, `BaselineSettings`, `EffectiveSettings`, `Adaptive`,
`TargetUnreachable` + `TargetUnreachableReason` + Event, `SuggestedLowerTier`, `NeedsCalibration` (Hardware-Fingerabdruck ≠
`gfx.calibration_fingerprint`), `MarkCalibrated()`, `SettingsApplied`.

## 4. Profile und Tier-Werte

Quelle: `Domain/Settings/BuiltInProfiles.cs`; Tabelle **aus dem Code generiert**. Die Tier-Werte sind per Test gegen
PERFORMANCE_REQUIREMENTS §4 geprüft (`ProfileTests.TierValuesMatchPerformanceRequirements`). Nicht in §4 festgelegte
Werte sind begründete Startwerte. **Keiner dieser Werte ist auf MacBook-Neo-Hardware gemessen.**

| Profil | Tier | Ziel | Kernidee |
|---|---|---|---|
| Low | Low | 60 FPS | FSR1 + FXAA, nur Taschenlampe schattiert (512), keine SSAO, keine Raymarch-Volumetrik (Lichtkegel), 50 % Partikel |
| **MacBook Neo Optimized** | Medium auf Neo | **30 FPS fest** (VSync, jede 2. Bildwiederholung) | Render Scale 0,6–0,8 + FSR1 (STP wählbar), SMAA Low, weiche Schatten, SSAO halbe Auflösung, Höhennebel mit Lichtstreuung, Contact Shadows für die Taschenlampe, 768 MB Streaming |
| Medium | Medium (PC) | 60 FPS | wie Neo-Tier, ohne Contact Shadows |
| High | High | 60 FPS | Render Scale 0,8–1,0 mit STP, SMAA High, Taschenlampe 2048 + 2 Schattenlichter, volle SSAO |
| Ultra | Ultra | 60 FPS | nativ, 64-bit HDR, Taschenlampe 2048 + 4 Schattenlichter, alles auf höchster Stufe, 150 % Partikel |

MacBook Neo Optimized ist kein Low-Klon: ≥ 15 abweichende Felder (Test `MacBookNeo_IsAnIndependentProfile_NotACopyOfLow`).

### Alle Werte

| Feld | Low | MacBook Neo Optimized | Medium | High | Ultra |
|---|---|---|---|---|---|
| `targetFrameRate` | 60 | 30 | 60 | 60 | 60 |
| `budgetFrameRate` | 0 | 0 | 0 | 0 | 0 |
| `vSyncCount` | 1 | 2 | 1 | 1 | 1 |
| `renderScale` | 0.6 | 0.7 | 0.7 | 1 | 1 |
| `dynamicResolution` | True | True | True | True | False |
| `minRenderScale` | 0.5 | 0.6 | 0.6 | 0.8 | 1 |
| `maxRenderScale` | 0.65 | 0.8 | 0.8 | 1 | 1 |
| `upscaler` | Fsr1 | Fsr1 | Fsr1 | Stp | Stp |
| `sharpness` | 0.4 | 0.35 | 0.3 | 0.25 | 0.2 |
| `antiAliasing` | Fxaa | Smaa | Smaa | Smaa | Smaa |
| `smaaQuality` | Low | Low | Low | High | High |
| `temporalQuality` | Low | Medium | Medium | High | VeryHigh |
| `msaaSamples` | 1 | 1 | 1 | 1 | 1 |
| `mainLightShadowResolution` | 512 | 1024 | 1024 | 2048 | 4096 |
| `additionalShadowAtlasResolution` | 1024 | 2048 | 2048 | 4096 | 4096 |
| `heroShadowResolution` | 512 | 1024 | 1024 | 2048 | 2048 |
| `additionalLightShadowResolution` | 256 | 512 | 512 | 1024 | 1024 |
| `shadowDistance` | 15 | 30 | 30 | 50 | 80 |
| `shadowCascades` | 1 | 2 | 2 | 3 | 4 |
| `softShadows` | False | True | True | True | True |
| `softShadowQuality` | Low | Low | Low | Medium | High |
| `maxShadowedAdditionalLights` | 1 | 2 | 2 | 3 | 5 |
| `contactShadows` | False | True | False | True | True |
| `contactShadowSteps` | 4 | 6 | 4 | 8 | 12 |
| `maxDynamicLights` | 8 | 16 | 16 | 32 | 48 |
| `dynamicLightCullDistance` | 20 | 30 | 35 | 60 | 80 |
| `realtimeReflectionProbes` | False | False | False | False | False |
| `ambientOcclusion` | Off | Low | Low | Medium | High |
| `volumetrics` | Off | Low | Low | Medium | High |
| `bloom` | True | True | True | True | True |
| `bloomHighQuality` | False | False | False | True | True |
| `depthOfField` | False | True | True | True | True |
| `depthOfFieldHighQuality` | False | False | False | False | True |
| `motionBlur` | False | False | False | False | False |
| `motionBlurQuality` | Low | Low | Low | Medium | High |
| `colorGradingLutSize` | 16 | 32 | 32 | 32 | 64 |
| `filmGrain` | False | True | True | True | True |
| `brightness` | 1 | 1 | 1 | 1 | 1 |
| `hdr` | True | True | True | True | True |
| `hdr64Bit` | False | False | False | False | True |
| `textureMipmapLimit` | 1 | 0 | 0 | 0 | 0 |
| `anisotropicFiltering` | 2 | 4 | 4 | 8 | 16 |
| `textureStreaming` | True | True | True | True | True |
| `textureStreamingBudgetMB` | 512 | 768 | 768 | 1228 | 2048 |
| `lodBias` | 0.7 | 1 | 1 | 1.5 | 2 |
| `maximumLodLevel` | 0 | 0 | 0 | 0 | 0 |
| `gpuResidentDrawer` | True | True | True | True | True |
| `gpuOcclusionCulling` | False | False | False | True | True |
| `particles` | Low | Medium | Medium | Medium | High |
| `softParticles` | False | True | True | True | True |
| `decalDistanceScale` | 0.5 | 0.7 | 0.8 | 1 | 1.25 |

Laufzeitumschaltung ohne Neustart für alle Felder. Einmaliger Hitch möglich bei: Template-Wechsel (Profilwechsel, URP baut
die Pipeline neu), Schattenauflösung, HDR-Format, GPU Resident Drawer, SSAO-Renderer-Variante.

### MacBook Neo – Auflösung und Budget (Planungswerte, keine Messwerte)

| Render Scale | Interne Auflösung (Display 2408 × 1506) | Pixel |
|---|---|---|
| 0,80 (Maximum) | 1926 × 1205 | 2,32 MP (64 %) |
| **0,70 (Basis)** | **1686 × 1054** | **1,78 MP (49 %)** |
| 0,60 (Minimum) | 1445 × 904 | 1,31 MP (36 %) |

GPU-Budget folgt PERFORMANCE_REQUIREMENTS §3.2 (25 ms Planung). Die Kalibrierung verlangt auf passiv gekühlten Geräten
p95-Arbeitszeit ≤ 75 % von 33,3 ms (= 25 ms, §9); die adaptive Qualität greift ab 95 %. Speicher: Footprint ≤ 3,0 GB
(`MemoryBudgetPlanner`), Streaming 768 MB, Planner-Obergrenze auf 8-GB-Geräten 900 MB (gilt für jedes Profil).

### Frame-Pacing

`GraphicsSettingsComposer`: Ohne gespeicherte Wahl gilt das Profil (Neo: 30 FPS via VSync-Intervall). `gfx.frame_rate_cap`
30/60 → VSync-Intervall passend zur Bildwiederholrate (30 FPS an 120 Hz = Intervall 4); 40 → Frame-Limiter ohne VSync;
0 = unbegrenzt (Budget der adaptiven Qualität bleibt beim Profilziel). Getestet in `ComposerTests`.

## 5. Licht, Schatten, Volumetrik, Materialien

| Technik | Umsetzung | Kosten-Steuerung |
|---|---|---|
| Schatten | URP Shadow Maps; Taschenlampe = Tier „High“, weitere = Tier „Medium“ des Profil-Templates; `LightBudget` vergibt Slots nach Priorität/Sichtbarkeit | `maxShadowedAdditionalLights` (Low 1 … Ultra 5), Atlas, Distanz, Kaskaden, Soft-Qualität pro Licht |
| Contact Shadows | `HBContactShadows.hlsl` im WeatheredLit-Forward-Pass, für Hauptlicht + Hero-Licht; `ContactShadowsFeature` erzwingt Depth-Prepass (Depth Priming aus) | `contactShadowSteps` 4–12 |
| SSAO | URP SSAO in 4 Renderer-Varianten (Low = halbe Auflösung, 4 Samples, Kawase) | Renderer-Wahl pro Kamera |
| Volumetrik | `VolumetricFogFeature`: Höhennebel-Raymarch in ¼/½ Auflösung, Hauptlicht mit Schattenkarte, ≤ 8 `VolumetricLight`s ohne Schatten (Sichtlinien-Fade), konstantes Ambient, tiefenbewusstes Upsampling, `Blend One SrcAlpha` vor Transparenz; `VolumetricBeam` = Kegel-Mesh für alle Tiers | `volumetrics` Off/Low/Medium/High (Schritte 12/16/24, Lichter 4/6/8) |
| Reflexionen | Gebackene Reflection Probes (Box Projection, Blending), Echtzeit-Probes nur wenn `realtimeReflectionProbes` | Tier |
| Licht-Proben/GI | Gebacken (APV oder Lightmaps – Entscheidung offen, ARCHITECTURE §10.8) | – |
| Decals | URP Decals: Screen Space (Apple-GPU-freundlich) auf AO Medium/Low/Off, DBuffer auf AO High | `decalDistanceScale` über `DecalQualityScaler` |
| Emission/Bloom | Emissive Materialien, Bloom (HQ-Filter ab High) | `bloomHighQuality` |
| DoF, Motion Blur | Volume-Komponenten; Motion Blur optional und standardmäßig aus (`a11y.reduce_motion` erzwingt aus) | Qualitäts-Volume |
| AA | FXAA (Low), SMAA Low/High, TAA wenn STP hochskaliert | Tier, `gfx.upscaler` |

### WeatheredLit – einheitliche Oberflächenalterung
Shader `HollowBelow/WeatheredLit`: URP-PBR (Metallic, Forward+, SRP-Batcher-, GPU-Resident-Drawer- und DOTS-Instancing-kompatibel)
mit gepackter **Mask Map** (R Metallic, G Occlusion, B Weathering-/Kavitätenmaske, A Smoothness) und prozeduraler Alterung:
Schmutz (Kavitäten, Verdeckung, Oberseiten), Rost (nur Metall, ab Kanten/Kavitäten), Wasserschlieren/Verfärbung (Wände),
aufsteigende Feuchte (Band über der Wasserlinie), Nässe (poröse Abdunklung, Smoothness), Pfützen (glatte Normalen, Wasser-F0).
Global gesteuert über `WeatheringController`, pro Material über `_Weathering`, `_DirtAmount`, `_RustAmount`, `_StreakAmount`, `_Porosity`.

### Lichtrichtlinien und LightProfile-Prefabs (R-07)

Quelle aller Werte: `Rendering/Domain/Lighting/LightFixtures.cs` (`LightFixtureCatalog`, `LightingRules`, `FlashlightSpec`),
getestet in `LightingTests`. Prefabs erzeugt **Hollow Below ▸ Rendering ▸ Generate LightProfile Prefabs** nach
`Rendering/Prefabs/LightProfiles/LP_<Art>.prefab` (idempotent, GUIDs bleiben). Aufbau: Wurzel = Montagepunkt → Kind „Light“ mit
`Light` + `ManagedLight` (Taschenlampe: `HeroLight`) + ggf. `VolumetricLight`/`VolumetricBeam`. Decken- und Tischleuchten zeigen
nach unten, alle anderen entlang +Z der Wurzel. world-environment platziert **nur** diese Prefabs; Farbe, Intensität, Strom an/aus
und Flackern bleiben World-Daten (`PoweredLightGroup`, `FaultyLight`). Die Intensität eines World-Profils ist ein **relativer Faktor** auf die
Prefab-Intensität (1 = Prefab-Wert), z. B. `LP_CeilingFluorescent` 6, `LP_HighBay` 18, `LP_Practical` 3, `LP_Floodlight` 40.

| Prefab | Form | Reichweite / Winkel | Schatten | Prio | Volumetrik | Verwendung |
|---|---|---|---|---|---|---|
| `LP_CeilingFluorescent` | Spot ↓ | 6 m / 130° | wenn Budget frei | 1 | 0,4 | Leuchtstoffröhren (Flure, Labor, Klinik, UV) |
| `LP_CeilingPanel` | Spot ↓ | 7 m / 150° | nie | 0,8 | 0,3 | Flächige Deckenpaneele, Beobachtungszellen |
| `LP_HighBay` | Spot ↓ | 14 m / 100° | wenn Budget frei | 1,5 | 1,0 + Kegel | Hallenstrahler (Natrium/Industrie) |
| `LP_Practical` | Punkt | 4 m | nie | 0,7 | 0,5 | Glühbirnen, Kerzen, Laternen, Lichterketten, Nachtlichter |
| `LP_DeskLamp` | Spot ↓ | 3 m / 85° | wenn Budget frei | 1,2 | 0,2 | Schreibtisch-/Bankerlampen |
| `LP_EmergencyLight` | Punkt | 3,5 m | nie | 0,6 | 0,4 | Notlicht, Fluchtwegzeichen, Status-LEDs |
| `LP_ScreenGlow` | Spot | 3 m / 120° | nie | 0,5 | 0,2 | Monitore, Fernseher, Großbildschirme |
| `LP_Floodlight` | Spot | 25 m / 50° | wenn Budget frei | 3 | 1,2 + Kegel | Sicherheits-/Flutlicht, Tor-Natriumlampe |
| `LP_WindowLight` | Spot | 10 m / 60° | wenn Budget frei | 2 | 1,0 + Kegel | Mond-/Straßenlicht durch Fenster (außen vor der Öffnung) |
| `LP_ExamLamp` | Spot ↓ | 4 m / 40° | wenn Budget frei | 2,5 | 0,6 + Kegel | Untersuchungs-/Arbeitslampe |
| `LP_FireGlow` | Punkt | 8 m | nie | 1,5 | 1,0 | Feuerschein (Erinnerungen) |
| `LP_ElectricArc` | Punkt | 9 m | nie | 2 | 0,8 | Lichtbögen |
| `LP_Strobe` | Spot | 8 m / 120° | nie | 1,5 | 0,8 | Blitz-/Rundumleuchte |
| `LP_Flashlight` | Spot | 18 m / 55° | immer (Hero) | 5 | 1,0 | **nur** Taschenlampe des Spielers |

**Regeln je Tier** (Schatten-Slots = `maxShadowedAdditionalLights`; die Taschenlampe belegt immer den ersten Slot):

| Profil | Schattenslots | Schattige Spots neben der Taschenlampe | Punktlicht-Schatten | Tile Taschenlampe / andere |
|---|---|---|---|---|
| Low | 1 | 0 | nein | 512 / 256 px |
| MacBook Neo Optimized, Medium | 2 | 1 | nein | 1024 / 512 px |
| High | 3 | 2 | nein | 2048 / 1024 px |
| Ultra | 5 | 4 | ja (1 Punktlicht = 3 Slots) | 2048 / 1024 px |

- Ein Punktlicht-Schatten rendert 6 Würfelseiten und kostet daher 3 Slots → platzierte Punktlichter sind **immer schattenlos**
  (sonst gäbe es Schatten nur auf Ultra). Schatten nur mit Spots.
- Pro Raum höchstens **2** schattenfähige Leuchten (ARCHITECTURE §10.8) und höchstens **16** gleichzeitig sichtbare Echtzeitlichter
  (PERFORMANCE_REQUIREMENTS §6) – prüfbar mit `LightingRules.ValidateRoom`. Weitere Leuchten: `LP_CeilingPanel`/`LP_Practical`
  oder gebacken.
- Lichter **ohne** Raumwirkung (einzelne LEDs, entfernte Birnen einer Lichterkette) sind nur Emission, kein Light.
- Welches Licht den Schatten bekommt, entscheidet das Budget (alle 0,2 s) nach Priorität × Intensität × Nähe × Sichtbarkeit.
- `a11y.reduce_flashing`: Flackern/Blitzen setzt world um (`FaultyLight`), Prefabs bringen kein eigenes Flackern mit.

**Externe Schreibzugriffe:** Andere Sessions referenzieren die Rendering-Assembly nicht. `ManagedLight` übernimmt deshalb Werte,
die world/gameplay direkt in `Light.enabled`/`Light.intensity` schreiben, bei jedem Budget-Durchlauf als Gameplay-Zustand
(Strom aus bleibt aus; die Budget-Abblendung wird darauf multipliziert). Die Slot-Vergabe nutzt die Gameplay-Intensität, damit
Flackern die Schatten nicht hin- und herspringen lässt.

**Taschenlampe (für gameplay-ai, Prefab `LP_Flashlight`):** Spot 55° (innen 45 % = 24,75°), 18 m, 5600 K, Intensität 30 (URP-Einheiten, quadratische Abnahme),
weiche Schatten immer an (Tile = `heroShadowResolution` des Profils, Soft-Qualität je Profil), Near Plane 0,08 m, Contact Shadows
und Volumetrik-Priorität über `HeroLight`. Montage relativ zur Kamera: 0,18 m rechts, 0,12 m unten, 0,25 m vor
(`FlashlightSpec`) – vermeidet frontales Flachlicht. Akku: nicht unter 15 % Intensität dimmen, dann ausschalten; höchstens
3 Umschaltungen pro Sekunde (Photosensitivität). Ein-/Ausschalten, Akku und Zielen besitzt gameplay-ai.

**Zuordnung der World-Lichtprofile** (`LightingProfileMap`, Test prüft Vollständigkeit gegen `FacilityLayout.json`): z. B.
`fluorescent_*`, `uv_germicidal`, `motion_sensor`, `resonance_pulse` → `LP_CeilingFluorescent`; `sodium_industrial` → `LP_HighBay`
(+ `LP_EmergencyLight` ohne Strom); `security_flood`, `exterior_*flood*`, `exterior_sodium_gate` → `LP_Floodlight`;
`dirty_window_moon`, `dirty_skylight`, `streetlight_window` → `LP_WindowLight`; `monitor_glow`, `tv_static_glow`, `array_waveform` →
`LP_ScreenGlow`; `dark`, `exterior_sleet_night`, `sourceless` → **kein Licht** (Proben, Nebel-Volume, Taschenlampe).

### Nebel je Raum – `HollowBelowFog` (Volume-Override)

Lokale URP-Volumes (Box Collider + Blend Distance) mit der Komponente **Hollow Below/Fog** steuern den volumetrischen Nebel:
`density` (Extinktion 1/m) = `fog` des Lichtprofils bzw. `RoomMarker.FogDensity`, optional Höhe, Falloff, Anisotropie,
Albedo, Ambient. Nicht überschriebene Werte kommen aus dem Renderer-Feature. **Dichte 0 überspringt die Nebel-Passes**
(Quiet Rooms kosten nichts). Damit Übergänge sauber blenden, sollte jede Zonenszene ein globales Volume mit der Basisdichte haben.

### Wahrnehmungseffekte (R-05)

`PerceptionEffectsService` (Runtime) empfängt `PerceptionDistortionRequested` und `CouplingChanged`; die Logik liegt engine-frei in
`PerceptionEffectMixer` (Domain, getestet in `PerceptionTests`). Eine Anfrage ersetzt die vorige derselben Art; Dauer 0 = bis eine
Anfrage mit Intensität 0 kommt. Hüllkurven (Ein-/Ausblendzeiten je Art) verhindern harte Sprünge. Sichtbar nur in `Playing`/`Cutscene`;
`Paused` blendet aus und friert Timer ein, `MainMenu`/`Loading`/`GameOver` löschen alle Anfragen.

| `DistortionKind` | Umsetzung | Weg |
|---|---|---|
| `TunnelVision` | fast schwarze, weiche Vignette (0,55), Herzschlag-Puls ≤ 1,5 Hz | Volume (Prio 1100) |
| `ResonanceShift` | Chromatic Aberration 0,65 + atmende Lens Distortion (−0,28, 0,35 Hz) | Volume (Prio 1101) |
| `Concussion` | Disc-Blur (5/9/13 Taps je Effektqualität) + versetztes Doppelbild, langsam schwankend | Fullscreen-Pass |
| `Flashback` | Sättigung −65, Kontrast −12, warmer Filter, weiche Vignette | Volume (Prio 1102) |
| `RealityGlitch` | horizontale Bandverschiebung, RGB-Split, Flackern (nur abdunkelnd, max. −8 %) | Fullscreen-Pass |

**Kopplung** (`CouplingThresholds`): < 0,5 keine Bildeffekte · 0,5–0,75 Resonanz steigt (smoothstep) auf 0,45 · ab 0,75 Resonanz
0,45→0,8, Tunnelblick bis 0,3 und kurze Glitch-Impulse (0,18 s, alle 6–14 s, deterministischer Zufall). Stärke je Kanal =
max(Anfrage, Kopplung). Die Story-Untergrenze (`StoryFloor01`) wirkt über den publizierten Kopplungswert.

**Vitalwerte** (`PlayerVitalsChanged`, gameplay-ai): Stress ab 0,6 steigert den Tunnelblick bis 0,45, Gesundheit unter 0,35 bis 0,6
(bei 0,05 voll). Werte werden bei Hauptmenü/Laden/GameOver zurückgesetzt.

**Barrierefreiheit (getestet):**
- `a11y.distortion_intensity` skaliert alle Effekte linear; 0 schaltet alles ab.
- `a11y.reduce_motion`: keine Lens Distortion, keine Bandverschiebung, kein schwankendes Doppelbild (statisch, halbiert), kein Vignetten-Puls.
  Farbsplit und Unschärfe bleiben (keine Bewegung).
- `a11y.reduce_flashing`: kein Flackern, keine Kopplungs-Impulse, kein Vignetten-Puls, Glitch-Muster wechselt höchstens 2×/s
  (WCAG 2.3.1: < 3 Blitze/s). Auch ohne die Option bleibt der Vignetten-Puls ≤ 1,5 Hz und das Flackern rein abdunkelnd.

**GPU-Kosten (Analyse, nicht gemessen):** Ohne aktiven Effekt 0 – die Volumes sind deaktiviert, der Fullscreen-Pass wird nicht
eingereiht. Vignette/CA/Lens Distortion laufen im URP-Uber-Post-Shader mit (CA: +2 Samples/Pixel, Lens Distortion: nur UV-Mathematik).
Der Fullscreen-Pass (nur Concussion/RealityGlitch) kostet eine zusätzliche Kopie der Kamerafarbe in Renderauflösung und im
schlechtesten Fall (Concussion + Glitch gleichzeitig, Qualität Medium) 9 Blur- + 2 Split- + 1 Doppelbild-Sample je Pixel
(Low 5+3, High 13+3). Beim MacBook-Neo-Profil wird in Renderauflösung (nicht 2408×1506) gerechnet. Die Zeit in ms muss auf
Zielhardware gemessen werden (#89/H-03); der Effekt ist zeitlich begrenzt und fällt nicht in die Dauerlast.

**Voraussetzung Build:** Die Volume-Profile entstehen zur Laufzeit. URP darf die Post-Processing-Varianten (`_CHROMATIC_ABERRATION`,
`_DISTORTION`) deshalb nicht als „unbenutzt“ strippen – „Strip Unused Post Processing Variants“ in den URP Global Settings muss aus
bleiben (Prüfpunkt in #89).

## 6. Visuelles Profil (für alle Sessions verbindlich)

Default-Volume `HB_VisualProfile` (vom Generator): ACES; Post Exposure +0,35, Kontrast +10, Sättigung −14, leicht kühler
Farbfilter; kühle, leicht angehobene Schatten / warme Lichter (Shadows-Midtones-Highlights); Weißabgleich −4; Bloom 0,55
(Threshold 1,05); Vignette 0,26; Film Grain Thin2 0,16 (abschaltbar `gfx.film_grain`, aus auf Low); Motion Blur 0,3 nur
bei Spielerwahl; DoF aus (Cinematics lokal). Keine Chromatic Aberration/Lens Distortion. Level-Volumes **justieren**, ersetzen nicht.

**Licht – „dunkel, aber nie schwarz“:** unbeleuchtete Flächen behalten nach Tonemapping ≈ 1–3 % Luminanz (Ambient/Probes),
der Nebel streut ein kühles Ambient, SSAO und Contact Shadows erden Objekte. Praktikal-Lichter 2700–3200 K (Natrium 2000 K,
Leuchtstoff 4000–5000 K), Taschenlampe 5000–6000 K, weicher Spot (Inner ≈ 45 % des Outer-Winkels). Schatten nur für Lichter
mit Raumwirkung. Belichtung fest (keine Auto-Exposure).

**PBR-Richtwerte (Albedo sRGB / Metallic / Smoothness):** Beton 90–150/0/0,15–0,35 · Rost 60–110/0/0,1–0,25 · blankes Metall
–/1/0,4–0,7 · altes Holz 50–110/0/0,15–0,35 · Fliesen 150–210/0/0,6–0,85 · Haut 60–140/0/0,35–0,6. Albedo nicht < 30 und nicht > 240 sRGB.

**Texturen:** Mask Map linear; Namensschema `_N`/`_Normal`, `_Mask`/`_MaskMap`/`_ORM`; Maximalgrößen und Kompression laut
ASSET_PIPELINE §5 (lead). Mip-Streaming für alle 3D-Texturen; Wiederholung über Weathering-Rauschen und Decals brechen statt
über größere Texturen.

## 7. Öffentliche Assets und Komponenten

Andere Sessions dürfen diese Komponenten auf ihren Prefabs/in ihren Szenen verwenden (Asset-Referenz über Sessiongrenzen, ARCHITECTURE §3.3):

| Komponente | Verwendung | Vertrag |
|---|---|---|
| `HeroLight` | Taschenlampe (gameplay-ai) | Immer im Budget, erster Schatten-Slot, Contact Shadows, Volumetrik-Priorität |
| `ManagedLight` | Jede Echtzeit-Lampe (Bestandteil der LightProfile-Prefabs) | Direkte Schreibzugriffe auf `Light.enabled/intensity` werden als Gameplay-Zustand übernommen (§5 Lichtrichtlinien); `priority` 0–5 |
| `VolumetricLight` | Lichter, die im Nebel streuen | `intensityMultiplier`, `rangeFraction`, `occlusionMask` |
| `VolumetricBeam` | Sichtbarer Lichtkegel (Spot) | – |
| `ParticleQualityScaler` | Jedes Ambient-/VFX-Partikelsystem | `minimumScale`/`maximumScale` |
| `DecalQualityScaler` | Jeder Decal Projector | – |
| `WeatheringController` | Eine pro Zonen-Szene (world-environment) | Nässe, Wasserlinie, Feuchteband, Pfützen, Multiplikatoren |
| Shader `HollowBelow/WeatheredLit` | Standard-Umgebungsmaterial | Mask-Map-Workflow; per Code erzeugte Materialien: `WeatheredLitMaterial.UpdateKeywords` |
| `LP_*`-Prefabs (`Rendering/Prefabs/LightProfiles/`) | **Einzige** erlaubte Lichter für world-environment; `LP_Flashlight` für gameplay-ai | §5 Lichtrichtlinien |
| Volume-Komponente `HollowBelowFog` | Lokaler Nebel je Raum (world-environment) | `density` = Raum-Nebelwert, 0 = kein Nebel |
| `CalibrationScene` (`BenchmarkScene.Build`) | QA darf sie bis zu echten Zonen nutzen (ADR-028) | – |

Lichter **ohne** `ManagedLight`/`HeroLight` werden vom Budget nicht verwaltet (keine Szenensuche) – deshalb gehört
`ManagedLight` in jedes LightProfile-Prefab.

## 8. Daten (ScriptableObjects, generiert)

`Hollow Below ▸ Rendering ▸ Generate Pipeline Assets` (idempotent) erzeugt unter `Rendering/Data/`:
`Generated/HB_URP_<Profil>.asset` (5 Templates mit Tier-Schattenauflösungen), 4 Renderer `HB_Renderer_AO{High,Medium,Low,Off}`
(Forward+, Depth Priming aus, SSAO-Variante, Decals, Contact Shadows, Volumetric Fog, Perception), `HB_VisualProfile.asset`,
Shared Materials, `HB_WeatheringNoise.asset`, `Resources/HollowBelowRenderingConfig.asset`; setzt GraphicsSettings-Default
und ordnet Quality-Levels namens Low/Medium/High/Ultra zu. Player Settings (lead) werden nicht angefasst.
`Hollow Below ▸ Rendering ▸ Generate LightProfile Prefabs` erzeugt die 14 `LP_*`-Prefabs aus `LightFixtureCatalog`.
Zusätzlich legt der Pipeline-Wizard zwei Evaluations-Renderer an (Index 4 `HB_Renderer_EvalForwardPlus`, 5
`HB_Renderer_EvalDeferredPlus`, Features wie SSAO Medium), die nur die R-02-Messung wählt (`QualityService.SetRendererOverride`).
R-02-Messplan, Korridorszene und Entscheidungsregeln: `docs/perf-reports/rendering-r02-plan.md`.

## 9. Performance

- Kein `Update()` pro Licht/Partikel/Decal: `LightBudget` ist ein `ITickable` (alle 0,2 s), Komponenten registrieren sich selbst.
- Per Frame allokationsfrei: Light-Budget (Comparer-Singleton, vorab reservierte Listen), Kamera-Hook (Versionszähler),
  Volumetrik (`MaterialPropertyBlock`, keine `GetComponent`). Allokationen nur bei Einstellungswechseln.
- Renderer-Feature-Kosten: siehe Tabelle Abschnitt 5; Messungen ausstehend (Kalibrierung/QA auf dem MacBook Neo).

## 10. Tests und Prüfwerkzeuge

| Prüfung | Ergebnis (Stand dieses Branches) |
|---|---|
| Domain-Tests `Rendering/Tests/Domain` (NUnit, Unity EditMode + `DotNetHarness~/RenderingTests.csproj` gegen lead-Assembly `HollowBelow.Pure` + `Contracts/Testing`) | 140/140 grün |
| `Tools/DotNetHarness` (lead) kompiliert `Rendering/Domain` (netstandard2.1, Warnings = Errors) | grün |
| `DotNetHarness~/UnityCompileCheck` – Runtime/Calibration/Performance + echte Core/Contracts gegen UnityEngine-Referenzen + URP-17.3-Signatur-Stubs | grün bis auf 6 erwartete Unity-6-API-Lücken der 2021er-Referenzen |
| `DotNetHarness~/ShaderCheck` – HLSL gegen die echte URP-17.3-Shaderbibliothek (glslang) | 34/34 Pass/Varianten ok |
| Unity-Editor-Kompilierung, EditMode/PlayMode in Unity | **nicht ausgeführt** (kein Editor in der Cloud; H-01/H-03) |

## 11. Bekannte Einschränkungen

- Keine Messwerte – weder in Unity noch auf dem MacBook Neo.
- Helligkeit (`gfx.brightness`) ersetzt bei ≠ 1 die Post Exposure der Level-Volumes (Volume-Overrides addieren nicht).
- Volumetrik: Zusatzlichter ohne Schattenabtastung (Sichtlinien-Fade statt Schattenkarte).
- Editor-Code (Wizard, Prefab-Generator) ist nicht im Offline-Compile-Check (keine UnityEditor-Referenzen); `LP_*`-Prefabs
  existieren erst nach dem Generatorlauf im Editor (#89).
- Contact Shadows nur in WeatheredLit-Materialien (nicht in URP/Lit).
- Wahrnehmungseffekte: Aussehen, Ausblendverhalten und Fullscreen-Pass (u. a. mit MSAA-Zielen) in Unity ungeprüft; Werte sind
  Startwerte für die Abstimmung mit story-audio. Mehrere Volume-Effekte auf derselben Eigenschaft (z. B. Vignette von Tunnelblick
  und Flashback) werden von URP nach Priorität gewichtet überblendet, nicht addiert.
- Frame Timing Stats setzt jetzt der `ProjectSettingsGuard` (lead, #88); ohne sie arbeitet die adaptive Qualität mit Frame-Zeiten (Fallback).
- Forward+ (ADR-003) ist nicht gegen Deferred+ gemessen (R-02, braucht Hardware).
- Windows: ADR-031 – macOS/Metal/MacBook Neo bleibt Referenz, Windows x64/D3D12 ist Zweitplattform ab M2 (L-11, #99). Der Rendering-Code ist API-neutral; Windows-Build-Ziel und Guard folgen vom Lead.
