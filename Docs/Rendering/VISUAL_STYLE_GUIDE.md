# Visuelles Profil – THE HOLLOW BELOW

Ziel: Der Look moderner hochwertiger Survival-Horror-Spiele – fotografisch, schwer, feucht, gealtert –
auf jeder Hardware konsistent, auch im MacBook-Neo-Profil. Dieses Dokument ist die gemeinsame
Referenz für Licht, Material, Textur und Post-Processing.

## 1. Basis-Look (Default Volume `HB_VisualProfile`)

Vom Setup-Wizard als Pipeline-Default-Volume angelegt. Level-Volumes **justieren**, sie ersetzen ihn nicht.

| Komponente | Wert | Absicht |
|---|---|---|
| Tonemapping | ACES | Filmische Schulter, glaubwürdige Lichter ohne Clipping |
| Color Adjustments | Post Exposure +0,35, Kontrast +10, Sättigung −14, Farbfilter leicht kühl | Entsättigt, dicht, nicht „bunt“ |
| Shadows/Midtones/Highlights | Schatten leicht kühl & angehoben, Lichter leicht warm | Kühle Dunkelheit vs. warme Praktikal-Lichter |
| White Balance | Temperatur −4 | Grundton kühl |
| Bloom | Intensität 0,55, Threshold 1,05, Scatter 0,65 | Nur echte Lichtquellen glühen |
| Vignette | 0,26 / Smoothness 0,45 | Blickführung, kein Tunnel |
| Film Grain | Thin2, 0,16 | Bindet Rauschen (TAA/STP, Nebel-Jitter) optisch, wirkt fotografisch |
| Motion Blur | Camera Only, 0,3 | Nur aktiv, wenn der Spieler es einschaltet |
| Depth of Field | aus | Cinematics aktivieren lokal Gaussian/Bokeh |
| Chromatic Aberration, Lens Distortion | nicht verwenden | Wirken billig, kosten Schärfe |

## 2. Licht – „dunkel, aber nie schwarz“

Dunkle Bereiche dürfen nicht zu schwarzen Flächen werden; Räume müssen räumlich lesbar bleiben.

| Regel | Umsetzung |
|---|---|
| Ambient-Boden | Gebackenes Licht/Light Probes + Ambient so wählen, dass unbeleuchtete Wände nach Tonemapping **≈ 1–3 % Luminanz** behalten (nicht 0). Benchmark-Referenz: Ambient (0,025; 0,027; 0,032). |
| Volumetrisches Ambient | Der Volumetrik-Nebel streut eine konstante kühle Ambient-Komponente (`FogSettings.ambient`) – Tiefe entsteht auch ohne Lichtquelle. |
| SSAO | Kontaktverdunkelung in allen Profilen außer Low; `Direct Lighting Strength` 0,25 – AO wirkt auch im Taschenlampenlicht leicht. |
| Contact Shadows | Hauptlicht und Taschenlampe: Objekte „stehen“ auf dem Boden statt zu schweben. |
| Praktikal-Lichter | Warm 2700–3200 K, Natrium 2000 K, Leuchtstoff 4000–5000 K leicht grünlich; Intensität physikalisch plausibel, Bloom nur an der Quelle. |
| Taschenlampe | 5000–6000 K, weicher Spot (Inner ≈ 45 % des Outer-Winkels), Lichtkegel via Volumetrik/Beam, leichter Hand-Sway. Komponente `HeroLight`. |
| Schattenwerfer | Nur Lichter mit Story-/Raumwirkung werfen Schatten; der Rest ist ungeschattet und wird vom Budget priorisiert. |
| Gebackenes Licht | Statische Räume: Mixed/Baked + Light Probes (APV oder Light Probe Groups) für dynamische Objekte; Reflection Probes (Box Projection, Blending) pro Raum. |
| Belichtung | Fest (keine Auto-Exposure in URP); Post Exposure pro Bereich in Level-Volumes ±0,5 EV. |

## 3. Materialien – PBR-Werte

| Material | Albedo (sRGB) | Metallic | Smoothness |
|---|---|---|---|
| Beton, Putz | 90–150 | 0 | 0,15–0,35 |
| Nasser Beton | ×0,55–0,8 (automatisch durch Weathering) | 0 | 0,55–0,75 |
| Rostiger Stahl | Rost 60–110 rötlich-braun | 0 im Rost, 1 blank | 0,1–0,25 Rost, 0,4–0,7 blank |
| Lackiertes Metall | 60–200 | 0 (Lack) | 0,3–0,6 |
| Holz, alt | 50–110 | 0 | 0,15–0,35 |
| Fliesen | 150–210 | 0 | 0,6–0,85 |
| Haut/Kreatur | 60–140 | 0 | 0,35–0,6 |

Keine Albedo unter ≈ 30 sRGB (außer Kohle/Ruß) und über ≈ 240 sRGB – sonst wirkt Licht unphysikalisch.

## 4. Oberflächenalterung (Shader `HollowBelow/WeatheredLit`)

Alle Umgebungsmaterialien altern nach **einem** Modell, gesteuert global (`WeatheringController`)
und pro Material:

| Effekt | Wo er entsteht | Parameter |
|---|---|---|
| Schmutz/Grime | Kavitäten (Mask-Map B), verdeckte Stellen (AO), Oberseiten | `_DirtAmount`, `_DirtColor`, global `dirtMultiplier` |
| Rost | Nur metallische Bereiche, beginnend in Kavitäten/Kanten | `_RustAmount`, `_RustColor` |
| Wasserschlieren/Verfärbung | Senkrechte Flächen, vertikal gestreckt | `_StreakAmount`, global `streakMultiplier` |
| Aufsteigende Feuchte | Band oberhalb der Wasserlinie | global `waterLineHeight`, `dampBandHeight` |
| Nässe | Global (z. B. Rohrbruch, gefluteter Bereich) | global `globalWetness`, pro Material `_Porosity`, `_WetnessResponse` |
| Pfützen | Waagerechte Flächen, Rauschmaske | global `puddleCoverage` |

Physik der Nässe: poröse Materialien werden dunkler (`_Porosity`), Smoothness steigt; stehendes
Wasser ersetzt Metallic durch Wasser-F0, glättet Normalen und spiegelt (Reflection Probes!).

Materialübergänge: Für harte Übergänge (Fliese → Beton, Farbe → blankes Metall) Decals (URP Decal
Projector) verwenden; Screen-Space-Decals auf Apple-GPUs, DBuffer auf dem High-Renderer.

## 5. Texturen

| Regel | Wert |
|---|---|
| Mask Map | R Metallic · G Occlusion · B Weathering-Maske (Kavitäten/Kanten) · A Smoothness – **linear (kein sRGB)** |
| Namensschema | `_BaseColor`/`_Albedo`, `_N`/`_Normal`, `_Mask`/`_MaskMap`/`_ORM`, Suffix `_Hero` für Ausnahmen |
| Maximalgrößen | 2048 Standard, 1024 Requisiten/Trümmer/Decals, 4096 nur `_Hero` (erzwingt `TextureImportPolicy`) |
| Texeldichte | ≈ 512 px/m für Umgebung auf Augenhöhe, 256 px/m für Decken/ferne Flächen |
| Wiederholung brechen | Weathering-Rauschen, Decals, Vertex-Variation statt größerer Texturen |
| Streaming | Mip-Streaming für alle 3D-Texturen aktiv; Budget je Profil |

## 6. Was wir vermeiden

* Schwarze, strukturlose Flächen; Vollbild-Dunkelheit als Spannungsmittel.
* Übertriebener Bloom, chromatische Aberration, starke Vignette, Lens Dirt auf Dauer.
* Gleichmäßig saubere oder gleichmäßig verdreckte Oberflächen – Alterung folgt der Geometrie (Kavitäten, Kanten, Wasserlauf).
* Glänzende „Plastik“-Oberflächen ohne Smoothness-Variation.
* Zu viele schattierende Echtzeitlichter in einem Raum (Budget!).
