# UI – Theme & Shell

**Owner:** `rendering-performance` · Code: `Assets/_Project/UI/` · Task R-08 (#63), R-06 (#18)

## 1. Überblick

Die UI basiert auf **UI Toolkit** (keine uGUI-Canvas). Alle Bildschirme – Menüs (rendering-performance), HUD
(gameplay-ai), Untertitel/Terminals/Lesetexte (story-audio) – verwenden **ein** gemeinsames Theme:

| Asset | Inhalt |
|-------|--------|
| `UI/Theme/HB_Tokens.uss` | Design-Tokens als USS-Variablen (`--hb-*`): Farben, Schriftgrößen, Abstände. **Generiert** aus `UiPalette`/`UiThemeStylesheet` (Domain) – nicht von Hand bearbeiten. |
| `UI/Theme/HB_Components.uss` | Komponentenklassen (`.hb-panel`, `.hb-button`, `.hb-subtitle`, …), nutzen nur Tokens. |
| `UI/Theme/HollowBelowTheme.tss` | Theme Style Sheet: importiert `unity-theme://default`, Tokens, Komponenten. |
| `UI/Theme/HB_PanelSettings.asset` | Referenz-PanelSettings (1920×1080, Match Height, Theme gesetzt). Wird im Editor erzeugt: **Hollow Below → UI → Generate Theme Assets** (siehe #89, human-required). |

Engine-freie Logik (`HollowBelow.UI.Domain`): Palette pro Barrierefreiheits-Variante, Klassenregeln, UI-Skalierung,
Token-Generator, Farbfehlsichtigkeits-Simulation. Tests: `UI/Tests/Domain/ThemeTests.cs`
(.NET-Harness `UI/DotNetHarness~/UITests.csproj`).

## 2. Verwendung durch andere Sessions

Andere Sessions referenzieren die Assembly `HollowBelow.UI` **nicht** (ARCHITECTURE §5). Öffentliche Schnittstelle sind
Assets und Klassennamen:

1. `UIDocument` mit `HB_PanelSettings` anlegen (oder eigene PanelSettings mit `HollowBelowTheme.tss`).
2. Komponente **`ThemedDocument`** daneben hinzufügen (Inspector, keine Code-Referenz nötig). Sie meldet das Dokument
   beim `UiThemeService` an; dieser setzt die Barrierefreiheitsklassen am Root und skaliert das Panel.
   `scaleWithUiSetting = false` für World-Space- oder fest skalierte Panels.
3. In UXML nur Tokens und `hb-*`-Klassen verwenden – keine festen Farben. Dann greifen Hochkontrast und
   Farbfehlsichtigkeits-Varianten automatisch.

### Komponentenklassen (stabile API)

| Klasse | Zweck |
|--------|-------|
| `hb-screen` | Vollbild-Container (Menüs) |
| `hb-panel`, `hb-panel--elevated` | Flächen / Dialoge |
| `hb-button`, `hb-button--danger` | Buttons inkl. sichtbarem `:focus`-Zustand (Gamepad/Tastatur) |
| `hb-option-row`, `hb-option-hint` | Optionszeile (Label + Control) und Erklärtext |
| `hb-prompt` | Interaktions-Prompt (HUD) – wird bei `a11y.high_contrast_prompts` kontrastreicher |
| `hb-meter`, `--safe`/`--warning`/`--danger` | Balken (z. B. Ausdauer/Kopplung, vom HUD-Owner befüllt) |
| `hb-subtitle` | Untertitelblock (Hintergrund gemäß Token `--hb-color-subtitle-bg`) |
| `hb-terminal` | Terminal-/Bildschirmtexte (eigener Hintergrund/Farbe; Schrift-Asset liefert der Content-Owner) |
| `hb-reading-view` | Lesemodus für Dokumente (große Schrift, ruhiger Hintergrund) |
| `hb-warning-card` | Inhalts-/Photosensitivitätswarnung |
| `hb-divider` | Trennlinie |
| `hb-text-display/title/body/caption/secondary` | Typografie |
| `hb-text-danger/warning/safe/info` | Semantische Textfarben (CVD-sicher je Variante) |

Root-Klassen (vom Service gesetzt, nicht manuell): `hb-root`, `hb-high-contrast`, `hb-reduce-motion`,
`hb-cvd-protan`, `hb-cvd-deutan`, `hb-cvd-tritan`.

## 3. Barrierefreiheit (Settings-Mapping)

| Setting-Key | Wirkung |
|-------------|---------|
| `a11y.ui_scale` | `PanelSettings.scale` der Laufzeitkopie, geklemmt auf 0,8–1,5 (`UiThemeRules.ClampUiScale`). Referenzauflösung 1920×1080, Match Height → gleiche Proportionen auf 2408×1506 (Neo) und 16:9. |
| `a11y.high_contrast_prompts` | Klasse `hb-high-contrast`: Hochkontrast-Palette (Texte ≥ 7:1, WCAG AAA). |
| `a11y.color_blind_mode` (0 aus, 1 Protan, 2 Deutan, 3 Tritan) | Klasse `hb-cvd-*`: semantische Farben (Gefahr/Warnung/Sicher/Info) durch Varianten ersetzt, die unter der simulierten Fehlsichtigkeit unterscheidbar bleiben. |
| `a11y.reduce_motion` | Klasse `hb-reduce-motion`: Transitionen werden auf 0 gesetzt. |

Änderungen wirken sofort (`SettingChanged`), ohne Neustart. PanelSettings-Assets werden nie verändert – der Service
arbeitet auf Laufzeitkopien (`HideFlags.DontSave`).

### Geprüfte Eigenschaften (Tests, nicht Augenschein)
- Kontrast (WCAG 2.x relative Luminanz) aller Text-/Hintergrundpaare in allen 8 Varianten (Normal/Hochkontrast ×
  4 Farbmodi): Text, Sekundärtext, Text auf Akzent und Prompt ≥ 4,5:1 (Hochkontrast ≥ 7:1); semantische Farben
  ≥ 3:1 gegen das Panel.
- Unterscheidbarkeit der semantischen Farben unter simulierter Protan-/Deutan-/Tritanopie (Machado et al. 2009,
  Schweregrad 1,0): CIE76 ΔE Gefahr↔Sicher > 30, Gefahr↔Warnung und Sicher↔Warnung > 20; die CVD-Variante
  trennt Gefahr/Sicher jeweils besser als die Standardpalette.
- `HB_Tokens.uss` im Repo ist identisch mit dem Generator-Output (verhindert Handänderungen).

**Nicht verifiziert:** Darstellung in Unity (kein Editor in der Cloud-Session), echte Lesbarkeit auf dem MacBook Neo,
Wahrnehmung durch Betroffene. Simulation ersetzt keine Nutzertests.

## 4. Performance

- Keine Per-Frame-Logik: `UiThemeService` reagiert nur auf `SettingChanged` und Registrierung (0 B GC pro Frame).
- Ein Theme, wenige Selektoren, keine Bilder → geringe Style-Resolve-Kosten. HUD-Owner sollten häufig aktualisierte
  Elemente (Meter) über `style.width`/Klassenwechsel steuern, nicht über Neuaufbau von Hierarchien.

## 5. Offene Punkte
- `HB_PanelSettings.asset` und Prüfung des Themes im Editor: human-required (#89).
- `.uss`/`.tss`-Metas enthalten nur `guid`; Unity ergänzt die Importer-Daten beim ersten Import, die GUIDs bleiben.
- UI-Shell (Hauptmenü, Pause, Optionen, Laden, Warnungen): R-06 (#18).
