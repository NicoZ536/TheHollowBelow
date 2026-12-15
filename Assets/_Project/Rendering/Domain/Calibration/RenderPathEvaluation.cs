using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace HollowBelow.Rendering.Domain
{
    /// <summary>URP rendering paths compared in R-02 (ADR-003).</summary>
    public enum RenderPathVariant
    {
        ForwardPlus = 0,
        DeferredPlus = 1
    }

    /// <summary>One measured configuration of the R-02 evaluation.</summary>
    public struct EvaluationCase
    {
        public RenderPathVariant path;
        public UpscalerMode upscaler;
        public float renderScale;
        public int lightCount;
        /// <summary>Which question the case answers: "path" or "upscaler".</summary>
        public string group;

        public string Id => group + "/" + Name(path) + "/" + upscaler + "@" + renderScale.ToString("0.00", CultureInfo.InvariantCulture) +
                            "/" + lightCount.ToString(CultureInfo.InvariantCulture) + "L";

        public static string Name(RenderPathVariant p) => p == RenderPathVariant.ForwardPlus ? "Forward+" : "Deferred+";
    }

    /// <summary>Measured passes of one case (warm passes only; the cold pass is recorded separately for shader hitches).</summary>
    public sealed class EvaluationCaseResult
    {
        public EvaluationCase evaluationCase;
        public readonly List<FrameStatistics> frame = new List<FrameStatistics>();
        /// <summary>GPU frame time per pass; empty statistics when the platform reports no GPU timing.</summary>
        public readonly List<FrameStatistics> gpu = new List<FrameStatistics>();
        public int suspectedShaderHitches;

        public bool HasGpu
        {
            get
            {
                if (gpu.Count == 0) return false;
                for (int i = 0; i < gpu.Count; i++)
                    if (gpu[i] == null || gpu[i].FrameCount == 0) return false;
                return true;
            }
        }

        /// <summary>Cost metric: median over passes of the GPU p95 (or frame p95 without GPU timing).</summary>
        public double CostMs => MedianOf(HasGpu ? gpu : frame, s => s.P95Ms);

        public double MeanFrameMs => MedianOf(frame, s => s.MeanMs);

        public double OnePercentLowFps => MedianOf(frame, s => s.OnePercentLowFps);

        /// <summary>Run-to-run coefficient of variation of <see cref="CostMs"/> (0.05 = 5 %).</summary>
        public double Variation
        {
            get
            {
                var list = HasGpu ? gpu : frame;
                if (list.Count < 2) return double.NaN;
                double mean = 0;
                for (int i = 0; i < list.Count; i++) mean += list[i].P95Ms;
                mean /= list.Count;
                if (mean <= 0) return double.NaN;
                double var = 0;
                for (int i = 0; i < list.Count; i++) var += (list[i].P95Ms - mean) * (list[i].P95Ms - mean);
                return Math.Sqrt(var / (list.Count - 1)) / mean;
            }
        }

        static double MedianOf(List<FrameStatistics> list, Func<FrameStatistics, double> f)
        {
            if (list.Count == 0) return double.NaN;
            var values = new List<double>(list.Count);
            for (int i = 0; i < list.Count; i++)
                if (list[i] != null && list[i].FrameCount > 0) values.Add(f(list[i]));
            if (values.Count == 0) return double.NaN;
            values.Sort();
            return FrameStatistics.Percentile(values, 0.5);
        }
    }

    /// <summary>Decision thresholds. Changing them is a documented decision (ADR), not a tuning knob.</summary>
    public sealed class EvaluationCriteria
    {
        /// <summary>Deferred+ must be at least this much cheaper (cost metric) at 16 and 32 lights …</summary>
        public double deferredMinGain = 0.10;
        /// <summary>… and may not be more than this much more expensive at 8 lights.</summary>
        public double deferredMaxLossAtLowLightCount = 0.05;
        /// <summary>STP is preferred for the Neo profile when it costs at most this much more than FSR 1 at the same scale.</summary>
        public double stpMaxExtraMs = 0.8;
        /// <summary>Results with larger run-to-run variation are inconclusive (thermal state, background load).</summary>
        public double maxVariation = 0.06;
        /// <summary>Warm passes required per case.</summary>
        public int minPasses = 2;
    }

    public enum EvaluationVerdict
    {
        Inconclusive = 0,
        KeepForwardPlus = 1,
        SwitchToDeferredPlus = 2
    }

    public sealed class EvaluationDecision
    {
        public EvaluationVerdict pathVerdict;
        /// <summary>Recommended upscaler for the MacBook Neo profile; null = inconclusive.</summary>
        public UpscalerMode? neoUpscaler;
        public readonly List<string> reasons = new List<string>();
        public readonly List<string> missing = new List<string>();
    }

    /// <summary>
    /// R-02 experiment: Forward+ vs Deferred+ in a corridor with 8/16/32 lights, and FSR 1 vs STP at the Neo render scales.
    /// The plan, the decision rules and the ADR draft are engine-free and tested; the Unity runner only measures.
    /// </summary>
    public static class RenderPathEvaluation
    {
        public static readonly int[] LightCounts = { 8, 16, 32 };
        /// <summary>Render scales of the upscaler comparison: Neo default and its lower bound (BuiltInProfiles).</summary>
        public static readonly float[] UpscalerScales = { 0.7f, 0.6f };
        /// <summary>Light count of the upscaler comparison (typical corridor).</summary>
        public const int UpscalerLightCount = 16;

        /// <summary>Path cases run at native scale without upscaler so the path cost is not mixed with upscaling.</summary>
        public static List<EvaluationCase> Plan()
        {
            var plan = new List<EvaluationCase>();
            foreach (int lights in LightCounts)
                foreach (RenderPathVariant path in new[] { RenderPathVariant.ForwardPlus, RenderPathVariant.DeferredPlus })
                    plan.Add(new EvaluationCase { group = "path", path = path, upscaler = UpscalerMode.Bilinear, renderScale = 1f, lightCount = lights });
            foreach (float scale in UpscalerScales)
                foreach (var up in new[] { UpscalerMode.Fsr1, UpscalerMode.Stp })
                    plan.Add(new EvaluationCase { group = "upscaler", path = RenderPathVariant.ForwardPlus, upscaler = up, renderScale = scale, lightCount = UpscalerLightCount });
            return plan;
        }

        static EvaluationCaseResult Find(IReadOnlyList<EvaluationCaseResult> results, string group, RenderPathVariant path, UpscalerMode up, float scale, int lights)
        {
            if (results == null) return null;
            for (int i = 0; i < results.Count; i++)
            {
                var c = results[i].evaluationCase;
                if (c.group == group && c.path == path && c.upscaler == up && Math.Abs(c.renderScale - scale) < 0.001f && c.lightCount == lights)
                    return results[i];
            }
            return null;
        }

        static bool Usable(EvaluationCaseResult r, EvaluationCriteria k, EvaluationDecision d, string label)
        {
            if (r == null || r.frame.Count < k.minPasses || double.IsNaN(r.CostMs))
            {
                d.missing.Add(label + ": fewer than " + k.minPasses + " warm passes");
                return false;
            }
            double v = r.Variation;
            if (!double.IsNaN(v) && v > k.maxVariation)
            {
                d.missing.Add(label + ": run-to-run variation " + Pct(v) + " > " + Pct(k.maxVariation) + " (repeat with the device cooled down, on power)");
                return false;
            }
            return true;
        }

        public static EvaluationDecision Decide(IReadOnlyList<EvaluationCaseResult> results, EvaluationCriteria criteria = null)
        {
            var k = criteria ?? new EvaluationCriteria();
            var d = new EvaluationDecision();

            // ---- path
            bool complete = true;
            var gains = new Dictionary<int, double>();
            foreach (int lights in LightCounts)
            {
                var fwd = Find(results, "path", RenderPathVariant.ForwardPlus, UpscalerMode.Bilinear, 1f, lights);
                var def = Find(results, "path", RenderPathVariant.DeferredPlus, UpscalerMode.Bilinear, 1f, lights);
                bool ok = Usable(fwd, k, d, "Forward+ " + lights + "L") & Usable(def, k, d, "Deferred+ " + lights + "L");
                if (!ok) { complete = false; continue; }
                gains[lights] = (fwd.CostMs - def.CostMs) / fwd.CostMs; // > 0: Deferred+ cheaper
            }
            if (!complete)
            {
                d.pathVerdict = EvaluationVerdict.Inconclusive;
                d.reasons.Add("Path comparison incomplete – ADR-003 stays provisional (Forward+).");
            }
            else
            {
                bool winsHigh = gains[16] >= k.deferredMinGain && gains[32] >= k.deferredMinGain;
                bool okLow = -gains[8] <= k.deferredMaxLossAtLowLightCount;
                foreach (int lights in LightCounts)
                    d.reasons.Add("Deferred+ vs Forward+ at " + lights + " lights: " + Signed(gains[lights]) + " (positive = Deferred+ cheaper).");
                if (winsHigh && okLow)
                {
                    d.pathVerdict = EvaluationVerdict.SwitchToDeferredPlus;
                    d.reasons.Add("Deferred+ is ≥ " + Pct(k.deferredMinGain) + " cheaper at 16 and 32 lights and not more than " +
                                  Pct(k.deferredMaxLossAtLowLightCount) + " more expensive at 8 lights. Requires the WeatheredLit GBuffer pass (see ADR draft).");
                }
                else
                {
                    d.pathVerdict = EvaluationVerdict.KeepForwardPlus;
                    d.reasons.Add(winsHigh
                        ? "Deferred+ loses more than " + Pct(k.deferredMaxLossAtLowLightCount) + " at 8 lights – the typical room count."
                        : "Deferred+ does not reach the required " + Pct(k.deferredMinGain) + " gain at 16 and 32 lights; its migration cost is not justified.");
                }
            }

            // ---- upscaler (Neo scales)
            double worstExtra = double.NegativeInfinity;
            bool upComplete = true;
            foreach (float scale in UpscalerScales)
            {
                var fsr = Find(results, "upscaler", RenderPathVariant.ForwardPlus, UpscalerMode.Fsr1, scale, UpscalerLightCount);
                var stp = Find(results, "upscaler", RenderPathVariant.ForwardPlus, UpscalerMode.Stp, scale, UpscalerLightCount);
                string label = "@" + scale.ToString("0.00", CultureInfo.InvariantCulture);
                bool ok = Usable(fsr, k, d, "FSR1 " + label) & Usable(stp, k, d, "STP " + label);
                if (!ok) { upComplete = false; continue; }
                double extra = stp.CostMs - fsr.CostMs;
                worstExtra = Math.Max(worstExtra, extra);
                d.reasons.Add("STP vs FSR1 " + label + ": " + Ms(extra) + " (positive = STP more expensive).");
            }
            if (upComplete)
            {
                d.neoUpscaler = worstExtra <= k.stpMaxExtraMs ? UpscalerMode.Stp : UpscalerMode.Fsr1;
                d.reasons.Add(d.neoUpscaler == UpscalerMode.Stp
                    ? "STP costs at most " + Ms(k.stpMaxExtraMs) + " more – prefer it for its temporal stability, pending the visual A/B check."
                    : "STP costs more than " + Ms(k.stpMaxExtraMs) + " extra on this device – keep FSR 1 for the Neo profile.");
            }
            else
            {
                d.reasons.Add("Upscaler comparison incomplete – Neo profile keeps FSR 1.");
            }
            return d;
        }

        /// <summary>ADR proposal in the format of docs/DECISIONS.md. Missing values are written as "nicht gemessen" – never estimated.</summary>
        public static string FormatAdrDraft(IReadOnlyList<EvaluationCaseResult> results, EvaluationDecision decision, string deviceDescription)
        {
            var sb = new StringBuilder();
            sb.AppendLine("### ADR-003 (Vorschlag aus R-02) – Rendering Path und Upscaler für das MacBook Neo");
            string status = decision.pathVerdict == EvaluationVerdict.Inconclusive ? "Vorschlag – Messung unvollständig" : "Vorschlag – zur Bestätigung durch lead";
            sb.AppendLine("**Status:** " + status);
            sb.AppendLine("**Gerät:** " + (string.IsNullOrEmpty(deviceDescription) ? "unbekannt" : deviceDescription));
            sb.AppendLine("**Kontext:** Korridor-Testszene (R-02) mit 8/16/32 Echtzeitlichtern, URP/Lit-Materialien, Schatten, SSAO, Nebel. " +
                          "Kostenmaß: Median über Durchläufe des GPU-p95 (ohne GPU-Timing: Frame-p95). Ohne VSync/Frame-Cap gemessen.");
            sb.AppendLine();
            sb.AppendLine("| Fall | Durchläufe | Kosten p95 (ms) | Ø Frame (ms) | 1 %-Low (FPS) | Streuung | Shader-Hitches (kalt) |");
            sb.AppendLine("|---|---|---|---|---|---|---|");
            foreach (var c in Plan())
            {
                EvaluationCaseResult r = Find(results, c.group, c.path, c.upscaler, c.renderScale, c.lightCount);
                if (r == null || r.frame.Count == 0)
                {
                    sb.AppendLine("| " + c.Id + " | 0 | nicht gemessen | nicht gemessen | nicht gemessen | – | – |");
                    continue;
                }
                sb.AppendLine("| " + c.Id + " | " + r.frame.Count + " | " + Num(r.CostMs) + (r.HasGpu ? " (GPU)" : " (Frame)") + " | " +
                              Num(r.MeanFrameMs) + " | " + Num(r.OnePercentLowFps) + " | " + (double.IsNaN(r.Variation) ? "–" : Pct(r.Variation)) +
                              " | " + r.suspectedShaderHitches + " |");
            }
            sb.AppendLine();
            sb.AppendLine("**Entscheidung (Vorschlag):** " + VerdictText(decision) + " Upscaler Neo: " +
                          (decision.neoUpscaler.HasValue ? decision.neoUpscaler.Value.ToString() : "offen (FSR 1 bleibt)") + ".");
            foreach (var reason in decision.reasons) sb.AppendLine("- " + reason);
            if (decision.missing.Count > 0)
            {
                sb.AppendLine("**Fehlende/ungültige Messungen:**");
                foreach (var m in decision.missing) sb.AppendLine("- " + m);
            }
            sb.AppendLine("**Konsequenzen:** Deferred+ würde einen `UniversalGBuffer`-Pass in `HollowBelow/WeatheredLit` erfordern (ohne ihn " +
                          "zeichnet URP diese Materialien in Deferred nicht) und die Contact Shadows des Forward-Passes verlieren; " +
                          "Transparenz und WeatheredLit-Sonderfälle blieben Forward. STP braucht für die Bildbewertung einen visuellen " +
                          "A/B-Vergleich (dünne Geometrie, Ghosting am Taschenlampenkegel) durch einen Menschen.");
            return sb.ToString();
        }

        static string VerdictText(EvaluationDecision d)
        {
            switch (d.pathVerdict)
            {
                case EvaluationVerdict.KeepForwardPlus: return "Forward+ bestätigen.";
                case EvaluationVerdict.SwitchToDeferredPlus: return "Auf Deferred+ wechseln.";
                default: return "Keine Entscheidung möglich – ADR-003 bleibt vorläufig (Forward+).";
            }
        }

        static string Num(double v) => double.IsNaN(v) ? "–" : v.ToString("0.00", CultureInfo.InvariantCulture);
        static string Ms(double v) => (v >= 0 ? "+" : "") + v.ToString("0.00", CultureInfo.InvariantCulture) + " ms";
        static string Pct(double v) => (v * 100).ToString("0.0", CultureInfo.InvariantCulture) + " %";
        static string Signed(double v) => (v >= 0 ? "+" : "") + Pct(v);
    }
}
