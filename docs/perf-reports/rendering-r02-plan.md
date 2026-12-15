# R-02 – Messplan Rendering Path (Forward+ vs. Deferred+) und Upscaler (FSR 1 vs. STP)

**Owner:** rendering-performance · **Bezug:** ADR-003 (vorläufig), Issue #14 · **Stand:** Werkzeuge fertig, **keine Messwerte**
(kein MacBook Neo und kein Unity-Editor in der Cloud-Session). Dieses Dokument wird nach der Messung um die Ergebnisse ergänzt.

## 1. Fragen

1. Ist Forward+ auf dem MacBook Neo (A18 Pro, 5-Kern-GPU, Metal) für Korridore mit 8/16/32 Echtzeitlichtern die richtige Wahl,
   oder lohnt Deferred+ (TBDR, Native Render Pass über Render Graph)?
2. Welcher Upscaler für das Profil „MacBook Neo Optimized“ (Renderskala 0,7; Untergrenze 0,6): FSR 1 (aktuell) oder STP?

## 2. Werkzeuge (im Repo)

| Teil | Ort |
|---|---|
| Testszene: 64-m-Korridor, gleiche Geometrie, 8/16/32 Lichter (Decken-Spots + Punkt-Practicals nach LightProfile-Regeln), Regale, Kisten, Rohre, Türrahmen, Taschenlampe; URP/Lit-Materialien | `Rendering/Calibration/CorridorTestScene.cs` |
| Ablauf, Einstellungen je Fall, Bericht | `Rendering/Calibration/RenderPathEvaluationRunner.cs`, Menü *Hollow Below ▸ Rendering ▸ R-02 Render Path Evaluation (Play Mode)* |
| Versuchsplan, Entscheidungsregeln, ADR-Text (engine-frei, getestet) | `Rendering/Domain/Calibration/RenderPathEvaluation.cs`, Tests `RenderPathEvaluationTests` |
| Renderer `HB_Renderer_EvalForwardPlus` / `HB_Renderer_EvalDeferredPlus` (Index 4/5, gleiche Features, SSAO Medium) | Wizard *Generate Pipeline Assets* |

**Warum URP/Lit statt WeatheredLit:** `HollowBelow/WeatheredLit` hat nur einen `UniversalForward`-Pass. URP zeichnet in Deferred
nur Materialien mit `UniversalGBuffer`- oder `UniversalForwardOnly`-Pass – WeatheredLit wäre im Deferred+-Renderer unsichtbar
und der Vergleich unfair. Ein Wechsel zu Deferred+ hätte deshalb Folgekosten (GBuffer-Pass für WeatheredLit, Verlust der
Contact Shadows im Forward-Pass); sie stehen im ADR-Entwurf.

## 3. Versuchsplan (10 Fälle)

| Gruppe | Fälle | Konstant |
|---|---|---|
| Pfad | Forward+ und Deferred+ × 8/16/32 Lichter, Renderskala 1,0 ohne Upscaler | Neo-Profil, ohne VSync/Cap, keine dynamische Auflösung, keine adaptive Qualität, Licht-Budget auf 48 geöffnet |
| Upscaler | FSR 1 und STP × Skala 0,7 und 0,6, Forward+, 16 Lichter | wie oben |

Je Fall: 1 kalter Durchlauf (Shader-/PSO-Aufwärmen, separat als „Shader-Hitches“ berichtet) + 3 warme Durchläufe à 20 s mit 3 s
Vorlauf, Kamerafahrt hin und zurück durch den Korridor. Dauer gesamt ≈ 10 × 4 × 23 s ≈ 16 min.

## 4. Entscheidungsregeln (Code: `EvaluationCriteria`)

- Kostenmaß je Fall: Median über die warmen Durchläufe des **GPU-p95** (ohne GPU-Timing: Frame-p95, im Bericht gekennzeichnet).
- **Deferred+** nur, wenn ≥ 10 % günstiger bei 16 **und** 32 Lichtern und höchstens 5 % teurer bei 8 Lichtern; sonst Forward+ bestätigen.
- **STP** für das Neo-Profil, wenn es bei beiden Skalen höchstens +0,8 ms gegenüber FSR 1 kostet **und** der visuelle A/B-Vergleich
  (Schritt 5.6) nicht dagegen spricht; sonst FSR 1 behalten.
- Ungültig („inconclusive“): weniger als 2 warme Durchläufe oder Streuung (Variationskoeffizient) > 6 % – dann mit abgekühltem
  Gerät am Netzteil wiederholen. Keine Schätzwerte: fehlende Fälle erscheinen als „nicht gemessen“.

## 5. Messanleitung (human-required)

1. Unity 6.3: *Hollow Below ▸ Rendering ▸ Generate Pipeline Assets* (legt u. a. die Evaluations-Renderer an), Projekt speichern.
2. Release-Build (kein Development Build) für macOS/Apple Silicon erzeugen, der das Bootstrap enthält; alternativ zuerst ein
   Editor-Smoke-Test im Play Mode (Zahlen dort sind nicht verwertbar).
3. MacBook Neo: Netzteil an, Energiemodus Standard, andere Apps beendet, Gerät 10 min im Leerlauf abkühlen lassen,
   Vollbild in nativer Auflösung (2408 × 1506).
4. Evaluation im Build per Kommandozeile starten: `open "<Spiel>.app" --args -hb-r02 -hb-quit` (startet nach dem Bootstrap,
   beendet das Spiel nach dem Bericht; Esc bricht ab). Im Editor: Play Mode + Menü. Während des Laufs nichts bedienen.
5. Ergebnis: `~/Library/Application Support/<Company>/<Product>/calibration/r02_<Zeit>/adr_draft.md` und `passes.csv`.
6. Visueller A/B-Vergleich FSR 1 vs. STP bei 0,7: Standbild + Bewegung entlang der Regale (dünne Kanten, Flimmern) und
   Taschenlampenkegel bei Drehung (Ghosting) – Ergebnis als Satz im ADR festhalten.
7. `adr_draft.md` + `passes.csv` im Issue anhängen; rendering-performance übernimmt den Text in dieses Dokument und schlägt
   lead die ADR-Änderung vor.

## 6. Ergebnisse

Noch keine – **nicht gemessen**. ADR-003 bleibt bis dahin vorläufig (Forward+), das Neo-Profil nutzt FSR 1.
