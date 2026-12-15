# Asset-Pipeline

> Owner: `lead-architecture`. Verbindlich für alle Sessions und den Menschen beim Import. Version 1.0 (2026-12-15).

## 1. Grundsätze

1. **Nur lizenzrechtlich geklärte Assets.** Jedes Fremd-Asset steht im Lizenzregister (§9) – ohne Eintrag kein Merge.
2. **Budgets vor Schönheit.** Ein Asset, das die Budgets (§5, PERFORMANCE_REQUIREMENTS) sprengt, wird nicht integriert.
3. **Greybox ist erlaubt, aber ehrlich.** Platzhalter tragen das Präfix `GB_` und den Status „Greybox“ im Register.
4. **Ein Owner pro Asset.** Assets liegen im Bereich der Session, die sie verwaltet (AGENT_PROTOCOL §4).
5. **Kein Asset ohne .meta**, keine GUID-Änderungen (Referenzen brechen).

## 2. Quellen

| Quelle | Typ | Lizenz | Hinweise |
|--------|-----|--------|----------|
| Poly Haven | Texturen, HDRIs, Modelle | CC0 | bevorzugt für Materialien |
| ambientCG | PBR-Materialien | CC0 | bevorzugt |
| Freesound | Geräusche | CC0 / CC-BY (Namensnennung!) | nur CC0/CC-BY, keine NC-Lizenzen |
| Eigenerstellung (Blender, Photogrammetrie, Aufnahmen) | alles | Projekteigentum | Quelldateien unter `SourceAssets/` außerhalb des Repos oder LFS |
| Gekaufte Pakete (Asset Store, Fab u. a.) | alles | jeweilige EULA | Nutzungsrechte für Unity-Spiele prüfen und im Register vermerken (OPEN-03) |
| KI-generierte Inhalte (Bild, Audio, Stimme) | Konzept, SFX, Prototyp-VO | Anbieterbedingungen | nur mit kommerzieller Lizenz, im Register als „KI-generiert“ markieren (OPEN-02) |

Cloud-Sessions können Kunst-Assets in der Regel nicht herunterladen (Netzwerk-Allowlist). Imports erfolgen durch den
Menschen nach einem `human-required`-Issue mit genauer Spezifikation (Was, Quelle, Zielpfad, Importeinstellungen).

## 3. Benennung

Format: `<Präfix>_<Bereich>_<Name>[_<Variante>][_<Suffix>]`, PascalCase-Teile, keine Leerzeichen/Umlaute.

| Präfix | Typ | Beispiel |
|--------|-----|----------|
| `SM_` | Static Mesh | `SM_Med_HospitalBed_A` |
| `SK_` | Skinned Mesh | `SK_Enemy_Hollowed` |
| `M_` | Material | `M_Env_Tile_Dirty` |
| `MI_` | Materialvariante | `MI_Env_Tile_Dirty_Blood` |
| `T_` | Textur (+ Suffix) | `T_Env_Tile_Dirty_BaseColor` |
| `PF_` | Prefab | `PF_Door_Metal_Security` |
| `A_` | Audioclip | `A_Sfx_Door_Metal_Open_01` |
| `AN_` / `AC_` | Animation / Animator Controller | `AN_Hollowed_Walk`, `AC_Hollowed` |
| `VFX_` | Partikel/VFX | `VFX_Steam_Leak` |
| `PM_` | Physik-Material (Surface) | `PM_Metal_Grate` |
| `SO_` | ScriptableObject-Instanz | `SO_Item_KeycardMedical` |
| `UX_`/`US_` | UXML/USS | `UX_PauseMenu` |
| `GB_` | Greybox-Platzhalter (vor Typpräfix) | `GB_SM_Med_Bed` |

Textur-Suffixe: `_BaseColor`, `_Normal`, `_MetallicSmoothness` (R = Metallic, A = Smoothness, URP Lit),
`_Occlusion`, `_Emission`, `_Mask` (Packing für eigene Shader, Definition in `docs/systems/rendering.md`).

## 4. Maßstab und Geometrie

- 1 Unity-Einheit = 1 Meter. Y nach oben. Pivot: Boden-Mitte (Props), Scharnier (Türen), Ecke (Modulteile).
- Modulares Kit: Raster 0,25 m, Wandmodule 1 m/2 m/4 m breit, Raumhöhe 3,0 m (Labor 4,0 m, Kraftwerk 8,0 m),
  Türöffnung 1,0 × 2,1 m, Korridorbreite 2,0–2,5 m.
- Spieler: Augenhöhe 1,65 m stehend / 1,0 m geduckt, Kapselradius 0,3 m, Schrittweite max. 0,3 m.
- Kollision: vereinfachte Collider (Box/Kapsel/Low-Poly-Mesh `UCX_`), nie Render-Mesh als MeshCollider für Props.
- Lightmap-UVs: eigener UV2-Kanal für statische Meshes mit gebackenem Licht (oder Unity-Generierung mit dokumentierten Parametern).

## 5. Budgets je Asset (Medium-Referenz)

| Asset-Typ | Dreiecke LOD0 | LOD-Stufen | Textur max. |
|-----------|---------------|------------|-------------|
| Held-Prop (nah, interagierbar) | 10–30 k | 3 | 2048² |
| Umgebungs-Prop | 1–8 k | 2–3 | 1024² |
| Kleinteile | < 1 k | 1–2 | 512² (Atlas bevorzugt) |
| Modulare Wand/Boden | 0,5–4 k | 2 | Trim-Sheets/Tiling 2048² |
| Gegner (Charakter) | 30–50 k | 3 | 2048² (Körper) |
| Spielerarme (First Person) | 15–25 k | 1 | 2048² |

- LODGroup Pflicht ab 2.000 Dreiecken; Reduktion je Stufe ≈ 50 %; Cull bei ≤ 2 % Bildschirmhöhe (Kleinteile 4 %).
- Texel-Dichte: 512 px/m (Standard), 1024 px/m Held-Props, 256 px/m Decken/entfernte Flächen.
- Texturen mit Mipmaps und Mipmap-Streaming; Kompression BC7 (Farbe), BC5 (Normal), BC4 (Einkanal), BC6H (HDR).
- Max. 3 Materialien pro Mesh, bevorzugt 1; Trim-Sheets und Texturatlanten für Kits.

## 6. Importeinstellungen (Standard)

| Typ | Einstellungen |
|-----|---------------|
| Modelle | Scale 1, Read/Write aus, Optimize Mesh an, Blend Shapes nur wenn nötig, Materialien „None“ (Materialien separat), Normals „Import“, Animation Type „None“ außer Charaktere |
| Texturen | sRGB nur Farbe/Emission, Normal Map Typ für Normals, Max Size laut Budget, Streaming Mipmaps an, Aniso 4 (Boden/Wände) sonst 1 |
| Audio SFX < 2 s | Decompress On Load, Vorbis Qualität 70 %, Mono (3D) |
| Audio SFX > 2 s / Dialog | Compressed In Memory, Vorbis 70 %, Mono |
| Musik / Ambience-Loops | Streaming, Vorbis 60–70 %, Stereo |
| Quellformat Audio | WAV 48 kHz, 24 bit, Peak −1 dBFS, Loops sauber geschnitten |

Import-Presets (Unity Presets) pflegt rendering-performance (Grafik) bzw. story-audio (Audio) in ihren Bereichen;
`AssetPostprocessor`-Validierung liefert jede Session für ihre Pfade (Warnung bei Budgetverletzung).

## 7. Materialien und Shader

- Standard: URP Lit / Complex Lit nur wo nötig (Clear Coat); eigene Master-Shader (Shader Graph) durch
  rendering-performance mit dokumentierten Keywords. Keine neuen Shader in anderen Bereichen ohne Absprache.
- Keyword-Disziplin: Feature-Keywords per Material, keine `multi_compile` ohne Notwendigkeit (Varianten-Budget).
- Decals (URP Decal Projector, Screen Space Technique) für Schmutz/Blut/Schilder; Budget ≤ 40 sichtbar.

## 8. Versionierung großer Dateien

- Binärdateien über Git LFS (`.gitattributes`). Vor dem ersten Commit von Binärdaten: `git lfs install`.
- Quelldateien (`.blend`, `.psd`, Rohaufnahmen) nur, wenn sie zur Weiterbearbeitung im Team nötig sind.
- LFS-Kontingent wird vom Menschen überwacht (H-02). **Cloud-Sessions können den LFS-Host nicht erreichen** und committen
  daher keine Binärdateien (auch keine Build-Ausgaben/DLLs); Binär-Assets kommen ausschließlich vom Menschen.

## 9. Lizenz- und Asset-Register

Jeder Fremd- oder KI-Asset-Import bekommt hier eine Zeile (Lead pflegt; Sessions liefern die Angaben im PR/Issue).

| ID | Asset/Paket | Quelle (URL) | Lizenz | Namensnennung nötig | Pfad im Projekt | Verwendet von | Status | Datum |
|----|-------------|--------------|--------|---------------------|-----------------|---------------|--------|-------|
| – | (noch keine Fremd-Assets) | | | | | | | |

Status-Werte: `Greybox`, `Prototyp`, `Final`, `Ersetzt`.

## 10. Abnahme eines Assets

Ein Asset gilt als „Final“, wenn: Budget eingehalten (§5), Benennung korrekt (§3), Importeinstellungen gesetzt (§6),
LODs/Collider vorhanden, im Licht der Zielzone geprüft (Mensch, Screenshot im PR), Lizenz registriert (§9).
