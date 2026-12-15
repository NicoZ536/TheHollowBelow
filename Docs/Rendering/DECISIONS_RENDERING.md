# Rendering-Entscheidungen (Vorschlag zur Übernahme in `DECISIONS.md`)

Format: Kontext → Entscheidung → Konsequenzen. Status aller Einträge: **vorgeschlagen** (Session 2).

## R-01 Unity 6.3 LTS / URP 17.3 als Prüfbasis
* **Kontext:** `ARCHITECTURE.md` fehlte beim Start; die URP-API ändert sich zwischen 6.0 und 6.3 (z. B. `_CLUSTER_LIGHT_LOOP` statt `_FORWARD_PLUS`).
* **Entscheidung:** Alle URP-Aufrufe und Shader wurden gegen den Branch `6000.3/staging` des offiziellen Graphics-Repos geprüft.
* **Konsequenz:** Bei Unity 6.0 müssen im Forward-Pass von WeatheredLit das Keyword `_CLUSTER_LIGHT_LOOP` → `_FORWARD_PLUS` und `USE_CLUSTER_LIGHT_LOOP` → `USE_FORWARD_PLUS` getauscht werden; `RenderGraph`-APIs sind kompatibel.

## R-02 Forward+ ohne Depth Priming
* **Entscheidung:** Alle Renderer Forward+; Depth Priming aus.
* **Gründe:** Viele kleine Lichter (Praktikal-Lampen, Taschenlampe), Tile-GPU-freundlich (Apple), MSAA bleibt möglich. Depth Priming aus, weil Contact Shadows `_CameraDepthTexture` während des Opaque-Passes lesen; Apple-GPUs profitieren durch Hidden Surface Removal ohnehin wenig davon.

## R-03 Dynamische Auflösung über `renderScale`
* **Kontext:** URP deaktiviert TAA/STP bei `Camera.allowDynamicResolution` (Quellcode `UniversalCameraData.IsTemporalAAEnabled`); FSR/STP arbeiten nur über `renderScale`.
* **Entscheidung:** Der adaptive Controller ändert `renderScale` in 0,05-Schritten mit Halte- und Hysteresezeiten; `ScalableBufferManager` wird nicht verwendet.
* **Konsequenz:** Jede Stufe allokiert Render Targets neu (kurzer Hitch, TAA-Historie neu) – durch Haltezeiten selten.

## R-04 Upscaler: STP bzw. FSR1, kein MetalFX
* **Entscheidung:** STP (temporal, Compute) für MacBook Neo, High, Ultra; FSR1 (spatial) für Low/Medium; ohne Compute-Unterstützung automatisch FSR1.
* **Konsequenz:** MetalFX ist **nicht** integriert. Eine spätere Integration wäre über das Upscaler-Framework von URP (`IUpscaler`, je nach Unity-Version) oder ein natives Plugin möglich und müsste per Benchmark gegen STP abgewogen werden.

## R-05 SSAO-Qualität über Renderer-Varianten
* **Kontext:** SSAO-Einstellungen sind in URP `internal`, und das Feature darf nur einmal pro Renderer vorkommen.
* **Entscheidung:** Vier Renderer (AO High/Medium/Low/Off) im URP-Asset; der Service wählt per `UniversalAdditionalCameraData.SetRenderer`.
* **Konsequenz:** Kein Reflection-Zugriff auf URP-Interna; neue Renderer-Features müssen allen vier Renderern hinzugefügt werden (Wizard erledigt das).

## R-06 Private Laufzeitkopie des URP-Assets
* **Entscheidung:** Beim Start wird das Template-Asset instanziiert und als aktive Pipeline gesetzt.
* **Konsequenz:** Adaptive Änderungen verschmutzen nie das Asset auf der Platte (wichtig im Editor und für Versionskontrolle).

## R-07 Standard-Umgebungsshader `HollowBelow/WeatheredLit`
* **Entscheidung:** URP-Lit-basierter Shader mit gepackter Mask-Map und prozeduraler Alterung (Schmutz, Rost, Schlieren, aufsteigende Feuchte, Pfützen) plus Contact Shadows.
* **Gründe:** Einheitliche Alterung im ganzen Spiel, weniger Texturen pro Material (1 Mask-Map statt 3 Maps), SRP-Batcher- und GPU-Resident-Drawer-kompatibel.
* **Konsequenz:** Bei URP-Updates muss der Forward-Pass (Kopie von `UniversalFragmentPBR` mit Hooks) abgeglichen werden; `Tools/ShaderCheck` erkennt Brüche frühzeitig.

## R-08 Volumetrik: Low-Res-Raymarch + Lichtkegel-Meshes
* **Entscheidung:** Höhen-Nebel mit ¼/½-Auflösung, bis 8 registrierte Lichter **ohne** Schattenabtastung der Zusatzlichter, Hauptlicht mit Schatten; tiefenbewusstes Upsampling; Kegel-Meshes für alle Profile.
* **Konsequenz:** Lichter hinter Wänden werden per Sichtlinien-Test ausgeblendet statt per Schattenkarte; Kegel innerhalb von Geometrie können in Sonderfällen sichtbar „durchscheinen“ (`occlusionMask`/`rangeFraction` justieren).

## R-09 Contact Shadows nur für Haupt- und Hero-Licht
* **Entscheidung:** Zwei kurze Raymarches pro Pixel statt einem pro Licht.
* **Konsequenz:** Bezahlbar auf dem MacBook Neo; Standard-URP-Lit-Materialien erhalten keine Contact Shadows.

## R-10 Adaptive Steuerung standardmäßig an, abschaltbar
* **Entscheidung:** Reihenfolge Auflösung → Volumetrik → Schattenauflösung → Schattenreichweite → Partikel → weitere Effekte; Hysterese, Haltezeiten, gelernte Kosten, Back-off.

## R-11 Benchmark: ungedrosselt messen, gedrosselt validieren
* **Entscheidung:** Messläufe ohne vSync/Frame-Cap (echte Reserve), Validierung mit dem echten Cap (Frame-Pacing).
* **Konsequenz:** Passiv gekühlte Geräte benötigen 78 % statt 85 % Reserve; thermisches Langzeitverhalten wird ausdrücklich nicht behauptet.

## R-12 MacBook Neo: 30 FPS fest
* **Entscheidung:** vSync jede zweite Bildwiederholung (60 Hz → 30 FPS), Budget 33,3 ms, STP aus 45 % Pixelanteil.
* **Gründe:** Gleichmäßige 30 FPS mit hochwertigen Effekten wirken in einem langsamen Horror-Spiel besser als schwankende 40–60 FPS mit stark reduziertem Bild.

## R-13 Kooperatives Lichtbudget
* **Entscheidung:** Nur Lichter mit `ManagedLight` dürfen abgeschaltet werden; Gameplay steuert sie über `GameplayEnabled/GameplayIntensity`.
* **Konsequenz:** Keine Konflikte zwischen Flacker-/Story-Logik und Budget.
