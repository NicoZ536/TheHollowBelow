# Grafikprofile

Quelle der Werte: `Assets/HollowBelow/Rendering/Core/Settings/BuiltInProfiles.cs`. Die Tabelle unten
wurde **aus dem Code generiert** (nicht von Hand abgetippt). Alle Werte sind Startwerte auf Basis der
Budgetplanung unten – **nicht auf MacBook-Neo-Hardware gemessen**.

## Überblick

| Profil | Ziel | Kernidee |
|---|---|---|
| **MacBook Neo Optimized** | 30 FPS fest (vSync jede 2. Bildwiederholung am 60-Hz-Panel) | Das doppelte Frame-Budget fließt in die Effekte, die in dunklen Innenräumen Fotorealismus erzeugen (weiche Schatten, SSAO, Volumetrik, Contact Shadows, filmisches Grading). Bezahlt wird mit niedrigerer interner Auflösung, die STP temporal rekonstruiert. |
| **Low** | 60 FPS, schwache PCs/iGPUs | Billigster Pfad: FSR1 + FXAA, keine SSAO, keine Raymarch-Volumetrik (nur Lichtkegel), harte Schatten. |
| **Medium** | 60 FPS, Mainstream-PC, Apple Silicon Basis-Chips | FSR1 + SMAA, mittlere SSAO, Volumetrik Low, weiche Schatten. |
| **High** | 60 FPS, aktuelle dedizierte GPUs, Apple Silicon Pro | Native Auflösung mit STP als Sicherheitsnetz, hohe SSAO, Volumetrik Medium, GPU-Occlusion-Culling. |
| **Ultra** | 60 FPS, High-End | Alle Effekte auf höchster Stufe, 64-bit HDR, Echtzeit-Reflection-Probes, 4 Kaskaden. |
| **Custom** | frei | Startet als Kopie des aktiven Profils; Validator korrigiert ungültige Kombinationen. |

**MacBook Neo Optimized ist kein Low-Klon:** Es unterscheidet sich in 15+ Feldern von Low
(Unit-Test `MacBook_Neo_IsAnIndependentProfile_NotACopyOfLow`). Low hält 60 FPS durch Weglassen;
Neo hält 30 FPS und behält die bildprägenden Effekte.

## Alle Werte

| Setting | MacBook Neo Optimized | Low | Medium | High | Ultra |
|---|---|---|---|---|---|
| `targetFrameRate` | 30 | 60 | 60 | 60 | 60 |
| `vSyncCount` | 2 | 1 | 1 | 1 | 1 |
| `renderScale` | 0.67 | 0.8 | 0.9 | 1 | 1 |
| `dynamicResolution` | True | True | True | True | True |
| `minRenderScale` | 0.5 | 0.6 | 0.7 | 0.75 | 0.85 |
| `maxRenderScale` | 0.77 | 0.9 | 1 | 1 | 1 |
| `upscaler` | Stp | Fsr1 | Fsr1 | Stp | Stp |
| `sharpness` | 0.35 | 0.4 | 0.3 | 0.25 | 0.2 |
| `antiAliasing` | Taa | Fxaa | Smaa | Taa | Taa |
| `temporalQuality` | Medium | Low | Medium | High | VeryHigh |
| `msaaSamples` | 1 | 1 | 1 | 1 | 1 |
| `mainLightShadowResolution` | 1024 | 1024 | 2048 | 2048 | 4096 |
| `additionalShadowAtlasResolution` | 2048 | 1024 | 2048 | 4096 | 4096 |
| `shadowDistance` | 25 | 20 | 35 | 50 | 80 |
| `shadowCascades` | 2 | 1 | 2 | 3 | 4 |
| `softShadows` | True | False | True | True | True |
| `softShadowQuality` | Low | Low | Medium | High | High |
| `maxShadowedAdditionalLights` | 3 | 2 | 4 | 6 | 8 |
| `contactShadows` | True | False | True | True | True |
| `contactShadowSteps` | 6 | 4 | 6 | 8 | 12 |
| `maxDynamicLights` | 12 | 8 | 16 | 24 | 32 |
| `dynamicLightCullDistance` | 30 | 25 | 40 | 60 | 80 |
| `realtimeReflectionProbes` | False | False | False | False | True |
| `ambientOcclusion` | Low | Off | Medium | High | High |
| `volumetrics` | Low | Off | Low | Medium | High |
| `bloom` | True | True | True | True | True |
| `bloomHighQuality` | False | False | False | True | True |
| `depthOfField` | True | False | True | True | True |
| `depthOfFieldHighQuality` | False | False | False | False | True |
| `motionBlur` | False | False | False | False | False |
| `motionBlurQuality` | Low | Low | Medium | Medium | High |
| `colorGradingLutSize` | 32 | 16 | 32 | 32 | 64 |
| `hdr` | True | True | True | True | True |
| `hdr64Bit` | False | False | False | False | True |
| `textureMipmapLimit` | 0 | 1 | 0 | 0 | 0 |
| `anisotropicFiltering` | 4 | 2 | 4 | 8 | 16 |
| `textureStreaming` | True | True | True | True | True |
| `textureStreamingBudgetMB` | 896 | 512 | 1024 | 2048 | 4096 |
| `lodBias` | 0.8 | 0.6 | 1 | 1.5 | 2 |
| `maximumLodLevel` | 0 | 0 | 0 | 0 | 0 |
| `gpuResidentDrawer` | True | True | True | True | True |
| `gpuOcclusionCulling` | False | False | False | True | True |
| `particles` | Medium | Low | Medium | High | High |
| `softParticles` | True | False | True | True | True |
| `decalDistanceScale` | 0.7 | 0.5 | 0.8 | 1 | 1.25 |

Feldbedeutungen: siehe XML-Kommentare in `GraphicsSettingsData.cs`. Einheiten: Meter, Pixel, MB.
Profilwechsel wirken zur Laufzeit ohne Neustart. Vergleichsweise teuer (einmaliger Hitch möglich):
Wechsel von Schattenauflösung, HDR-Präzision, `gpuResidentDrawer` und Renderer-Variante (SSAO-Stufe),
da Render-Targets bzw. Ressourcen neu angelegt werden.

## MacBook Neo – Budgetplanung

Zielhardware: Apple A18 Pro, 5-Kern-GPU, 8 GB Unified Memory, macOS, 60-Hz-Display mit 2408 × 1506.

### Auflösung

| Render Scale | Interne Auflösung | Pixel | Anteil nativ |
|---|---|---|---|
| 1,00 (nativ) | 2408 × 1506 | 3,63 MP | 100 % |
| 0,77 (Maximum dyn.) | 1854 × 1160 | 2,15 MP | 59 % |
| **0,67 (Basis)** | **1613 × 1009** | **1,63 MP** | **45 %** |
| 0,50 (Minimum dyn.) | 1204 × 753 | 0,91 MP | 25 % |

Ausgabe immer in nativer Auflösung; Rekonstruktion durch **STP** (Unity Spatial-Temporal
Post-Processing, in URP 17 enthalten). **MetalFX ist nicht integriert** – URP 17.3 bietet es nicht
als eingebauten Upscaler an, und es wurde keine eigene Integration gebaut.

### Frame-Budget (Planungswerte, keine Messwerte)

30 FPS ⇒ 33,3 ms. Der Benchmark verlangt auf passiv gekühlten Geräten p95-GPU-Zeit ≤ 78 % (≈ 26 ms),
der adaptive Controller greift ab 95 % (≈ 31,7 ms).

| Posten (bei 1613 × 1009) | Planungsziel |
|---|---|
| Depth-Prepass (DepthNormals) | 1,5 ms |
| Opake Geometrie Forward+ inkl. Licht/Schatten-Sampling, Weathering, Contact Shadows | 10 ms |
| Schattenkarten (Main 1024², Atlas 2048², max. 3 Schattenlichter) | 3,5 ms |
| SSAO Low (halbe Auflösung, 4 Samples, Kawase) | 1,2 ms |
| Volumetrik Low (¼ Auflösung, 12 Schritte, ≤ 4 Lichter) | 1,0 ms |
| Transparente Objekte, Partikel, Decals | 2,0 ms |
| STP (Upscaling + temporale AA) | 2,0 ms |
| Post (Bloom, Grading-LUT, Vignette, Film Grain) | 1,3 ms |
| Reserve | 3,8 ms |
| **Summe** | **≈ 26 ms** |

Diese Aufteilung dient als Messvorlage: Der Benchmark liefert pro Segment (Halle / dunkler Raum /
Atrium) Frame- und GPU-Zeiten, mit denen die Annahmen bestätigt oder korrigiert werden müssen.

### Speicher (8 GB Unified Memory)

| Posten | Planung |
|---|---|
| Gesamtbudget Spiel (45 % des Systemspeichers) | ≈ 3,6 GB (`MemoryBudgetPlanner.GameMemoryBudgetMB`) |
| Textur-Streaming-Budget | 896 MB (Obergrenze laut Planner: ≈ 1,1 GB) |
| Render Targets bei 1613 × 1009 (Farbe, Tiefe, Normals, SSAO, STP/TAA-Historie, Motion Vectors, Volumetrik) | ≈ 120–180 MB (geschätzt) |
| Schattenkarten | ≈ 20 MB |
| Texturgrößen | Import-Obergrenze 2048 (Requisiten 1024, nur `_Hero` 4096) |

Auf allen Geräten mit Unified Memory begrenzt `MemoryBudgetPlanner.ClampToHardware` das
Streaming-Budget jedes Profils automatisch (Ultra auf einem 8-GB-Gerät erhält also ebenfalls ≈ 1,1 GB).

### Adaptive Stufen (MacBook Neo)

Ab der Basis (Level 2) baut der Controller in dieser Reihenfolge ab (generiert aus `QualityLadder`):

```
LADDER MacBookNeoOptimized levels=19 baseline=2
  0: Resolution: Render scale 0.77 -> 0.72
  1: Resolution: Render scale 0.72 -> 0.67
  2: Resolution: Render scale 0.67 -> 0.62
  3: Resolution: Render scale 0.62 -> 0.57
  4: Resolution: Render scale 0.57 -> 0.52
  5: Resolution: Render scale 0.52 -> 0.50
  6: ShadowResolution: Shadow maps main 1024->512, atlas 2048->1024
  7: ShadowDistance: Shadow distance 25 -> 20
  8: ShadowDistance: Shadow distance 20 -> 16
  9: ShadowDistance: Shadow distance 16 -> 12.5
  10: Particles: Particles Medium -> Low
  11: Particles: Soft particles off
  12: Effects: Contact shadow steps 6 -> 4
  13: Effects: Shadowed lights 3 -> 2
  14: Effects: Shadowed lights 2 -> 1
  15: Effects: Contact shadows off
  16: Effects: Volumetric fog off (beams remain)
  17: Effects: SSAO off
```

Level 0–1 liegen **über** der Basis (Render Scale bis 0,77), wenn dauerhaft Reserve vorhanden ist.

## Plattform-Grafik-Backends

| Plattform | Backend | Hinweis |
|---|---|---|
| macOS (inkl. MacBook Neo) | Metal | vom Setup-Wizard gesetzt |
| Windows | Direct3D 12, Fallback Direct3D 11 | vom Setup-Wizard gesetzt |

Raytracing wird nicht verwendet; alle Effekte sind Rasterverfahren.
