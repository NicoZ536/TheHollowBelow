# Adaptive Performance

Code: `Core/Adaptive/AdaptiveQualityController.cs`, `Core/Adaptive/QualityLadder.cs`
(engine-unabhängig, unit-getestet), Anbindung in `Runtime/Service/GraphicsSettingsService.cs`.

## Prioritäten

1. Bildrate stabilisieren.
2. Bildqualität möglichst erhalten.
3. Erst danach weitere Effekte reduzieren.

## Qualitätsleiter

Aus dem aktiven Profil wird eine geordnete Liste atomarer Schritte erzeugt. Level `BaselineLevel`
entspricht exakt dem Profil; jeder höhere Level wendet einen weiteren Schritt an. Reihenfolge
(vorgegeben und per Test abgesichert, `Ladder_StartsAtBaseline_AndDegradesInRequiredOrder`):

| # | Kategorie | Schritte |
|---|---|---|
| 1 | Interne Auflösung | Render Scale in 0,05-Schritten bis `minRenderScale` |
| 2 | Volumetrik vereinfachen | High → Medium → Low |
| 3 | Schattenauflösung | Main/Atlas halbieren bis 512 / 1024 |
| 4 | Schattenreichweite | −20 % je Schritt bis 50 % der Profilreichweite (min. 10 m) |
| 5 | Partikel | High → Medium → Low, Soft Particles aus |
| 6 | Weitere GPU-Effekte | Bloom-HQ aus, DoF-HQ aus, Motion-Blur-Qualität, Contact-Shadow-Schritte halbieren, Soft-Shadow-Qualität, SSAO-Stufen, Schattenlichter reduzieren, Contact Shadows aus, Volumetrik-Nebel aus (Lichtkegel bleiben), SSAO aus |

Über der Basis liegen nur Auflösungsstufen (bis `maxRenderScale`), die bei dauerhaft großer Reserve
genutzt werden. Hochgestuft wird in umgekehrter Reihenfolge (zuletzt abgebaut = zuerst zurück).

## Entscheidungslogik

| Mechanismus | Standard | Zweck |
|---|---|---|
| Messfenster | 2 s gleitend, Auswertung alle 0,5 s | Einzelne Frames entscheiden nichts |
| Metrik | p90 der **GPU-Zeit** (FrameTimingManager); ohne GPU-Timing p90 der Frame-Zeit | Robust gegen Ausreißer, unabhängig vom vSync-Warten |
| Abbau-Schwelle | p90 > 95 % des Budgets, **1 s anhaltend** | Hysterese-Obergrenze |
| Aufbau-Schwelle | p90 < 78 % des Budgets, **4 s anhaltend** | Hysterese-Untergrenze |
| Mindestabstand Abbau | 1 s | Kein Durchrutschen über viele Stufen |
| Haltezeit vor Aufbau | 6 s nach jeder Änderung | Kein sichtbares Pendeln |
| Starke Überlast | > 135 % ⇒ 2 Stufen auf einmal | Schnelle Reaktion bei Einbrüchen |
| Gelernte Schrittkosten | Einsparung jedes Abbauschritts wird nach dem Einschwingen gemessen | Aufbau nur, wenn `aktuell + Kosten × 1,2 ≤ 97 % der Abbau-Schwelle` |
| Anti-Oszillation | Abbau < 12 s nach einem Aufbau ⇒ Aufbau-Wartezeit verdoppelt (max. 120 s), Reset nach 90 s ohne Abbau | Exponentielles Back-off |
| Hitches | Frames > 3 × Budget werden ignoriert | Laden, Shader-/PSO-Kompilierung verfälschen nichts |
| CPU-Limit | CPU-p90 > Budget und CPU > GPU × 1,1 ⇒ **kein** GPU-Abbau | GPU-Qualität wird nicht für ein CPU-Problem geopfert |
| Ohne GPU-Timing | Abbau bei verpassten vBlanks (> 108 % Budget); Aufbau nur als Probe alle ≥ 20 s mit Back-off | Fallback für Plattformen ohne GPU-Zeitstempel |
| Pausen | `BeginLoading/EndLoading`, Fokusverlust, Szenenwechsel leeren die Messfenster | – |

Alle Parameter: `AdaptiveConfig` (im `RenderingConfig`-Asset editierbar).

## Spielerkontrolle

`GraphicsSettingsService.AdaptiveEnabled = false` stellt sofort das Profil exakt wieder her und
friert es ein. Die Einstellung wird gespeichert.

## Warum Auflösung über `renderScale` und nicht über `ScalableBufferManager`

URP 17 deaktiviert TAA und damit STP für Kameras mit `allowDynamicResolution`
(`UniversalCameraData.IsTemporalAAEnabled`, geprüft im Quellcode). Außerdem laufen FSR/STP nur über
`renderScale`. Deshalb ändert der Controller `renderScale` in quantisierten Stufen; durch die
Haltezeiten bleiben die damit verbundenen Render-Target-Neuallokationen selten (Messung im Benchmark:
Spitzen werden als Spikes sichtbar).

## Verifikation

Geschlossene Regelkreis-Tests mit einem synthetischen GPU-Kostenmodell
(`Tests/EditMode/AdaptiveControllerTests.cs`): Konvergenz unter Budget, Auflösung zuerst,
≤ 4 Wechsel in 10 Minuten konstanter Last, Rückkehr bei sinkender Last, kein Abbau bei CPU-Limit,
Hitches ignoriert, Abschalten stellt Basis her, Lernen der Schrittkosten, Modus ohne GPU-Timing.
**Nicht verifiziert:** Verhalten mit echten Frame-Timings auf Zielhardware.
