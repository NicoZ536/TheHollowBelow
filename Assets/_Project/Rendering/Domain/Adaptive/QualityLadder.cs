using System;
using System.Collections.Generic;

namespace HollowBelow.Rendering.Domain
{
    /// <summary>Category of a quality ladder step, in the order the adaptive controller degrades them.</summary>
    public enum LadderCategory
    {
        /// <summary>1. Internal render resolution (dynamic resolution).</summary>
        Resolution = 0,
        /// <summary>2. Volumetric lighting simplification.</summary>
        Volumetrics = 1,
        /// <summary>3. Shadow map resolution.</summary>
        ShadowResolution = 2,
        /// <summary>4. Shadow draw distance.</summary>
        ShadowDistance = 3,
        /// <summary>5. Particle quality.</summary>
        Particles = 4,
        /// <summary>6. Remaining GPU-heavy effects (last resort).</summary>
        Effects = 5,
    }

    /// <summary>One atomic, cumulative degradation applied on top of the previous ladder level.</summary>
    public sealed class LadderStep
    {
        public readonly LadderCategory Category;
        public readonly string Description;
        /// <summary>Heuristic fraction (0..1) of GPU frame time this step saves – used until a real measurement exists.</summary>
        public readonly double EstimatedRelativeSaving;
        readonly Action<GraphicsSettingsData> m_Apply;

        public LadderStep(LadderCategory category, string description, double estimatedRelativeSaving, Action<GraphicsSettingsData> apply)
        {
            Category = category;
            Description = description;
            EstimatedRelativeSaving = estimatedRelativeSaving;
            m_Apply = apply ?? throw new ArgumentNullException(nameof(apply));
        }

        public void Apply(GraphicsSettingsData s) => m_Apply(s);

        public override string ToString() => Category + ": " + Description;
    }

    /// <summary>
    /// Ordered list of quality levels derived from a baseline profile.
    ///
    /// Level 0 is the best state (render scale at the profile's maximum), level
    /// <see cref="BaselineLevel"/> is the profile exactly as defined, and every following
    /// level applies one more <see cref="LadderStep"/>. Degradation order follows the
    /// project requirement: resolution → volumetrics → shadow resolution → shadow distance
    /// → particles → other GPU effects.
    /// </summary>
    public sealed class QualityLadder
    {
        public const float DefaultResolutionStep = 0.05f;

        readonly GraphicsSettingsData m_Baseline;
        readonly GraphicsSettingsData m_Top;
        readonly List<LadderStep> m_Steps = new List<LadderStep>();
        readonly List<GraphicsSettingsData> m_Levels = new List<GraphicsSettingsData>();

        public GraphicsSettingsData Baseline => m_Baseline.Clone();
        public int BaselineLevel { get; private set; }
        public int LevelCount => m_Levels.Count;
        public int MaxLevel => m_Levels.Count - 1;

        /// <summary>Step that leads from level <c>index</c> to level <c>index + 1</c>.</summary>
        public IReadOnlyList<LadderStep> Steps => m_Steps;

        public QualityLadder(GraphicsSettingsData baseline, float resolutionStep = DefaultResolutionStep)
        {
            if (baseline == null) throw new ArgumentNullException(nameof(baseline));
            if (resolutionStep <= 0.001f) throw new ArgumentOutOfRangeException(nameof(resolutionStep));
            m_Baseline = baseline.Clone();

            // Top of the ladder: same as baseline but with the highest allowed render scale.
            m_Top = baseline.Clone();
            var resolutionScales = new List<float>();
            if (baseline.dynamicResolution)
            {
                // Scales strictly above baseline (top first) – these are "free" upgrades when headroom exists.
                var above = new List<float>();
                for (float s = baseline.renderScale + resolutionStep; s <= baseline.maxRenderScale + 1e-4f; s += resolutionStep)
                    above.Add(Round(s));
                if (above.Count > 0 && above[above.Count - 1] < Round(baseline.maxRenderScale))
                    above.Add(Round(baseline.maxRenderScale));
                above.Reverse();
                if (above.Count > 0)
                {
                    m_Top.renderScale = above[0];
                    for (int i = 1; i < above.Count; i++) resolutionScales.Add(above[i]);
                    resolutionScales.Add(Round(baseline.renderScale));
                }
                BaselineLevel = above.Count;
            }

            BuildSteps(resolutionScales, resolutionStep);

            var current = m_Top.Clone();
            m_Levels.Add(current.Clone());
            foreach (var step in m_Steps)
            {
                step.Apply(current);
                m_Levels.Add(current.Clone());
            }
        }

        /// <summary>Returns a copy of the settings at the given level (clamped to the valid range).</summary>
        public GraphicsSettingsData SettingsAt(int level)
        {
            if (level < 0) level = 0;
            if (level > MaxLevel) level = MaxLevel;
            return m_Levels[level].Clone();
        }

        void BuildSteps(List<float> scalesAboveDownToBaseline, float resolutionStep)
        {
            var b = m_Baseline;

            // Steps from the top level down to the baseline (render scale only).
            float previous = m_Top.renderScale;
            foreach (var target in scalesAboveDownToBaseline)
            {
                AddResolutionStep(previous, target);
                previous = target;
            }

            // 1. Resolution below baseline.
            if (b.dynamicResolution)
            {
                previous = Round(b.renderScale);
                for (float s = b.renderScale - resolutionStep; s >= b.minRenderScale - 1e-4f; s -= resolutionStep)
                {
                    float target = Round(s);
                    AddResolutionStep(previous, target);
                    previous = target;
                }
                if (previous > Round(b.minRenderScale) + 1e-4f)
                    AddResolutionStep(previous, Round(b.minRenderScale));
            }

            // 2. Volumetrics: simplify down to Low (switching off is a last resort, see 6).
            for (var q = b.volumetrics; q > EffectQuality.Low; q--)
            {
                var target = q - 1;
                m_Steps.Add(new LadderStep(LadderCategory.Volumetrics, "Volumetrics " + q + " -> " + target, 0.04,
                    s => s.volumetrics = target));
            }

            // 3. Shadow map resolution.
            int main = b.mainLightShadowResolution, atlas = b.additionalShadowAtlasResolution;
            while (main > 512 || atlas > 1024)
            {
                int newMain = main > 512 ? main / 2 : main;
                int newAtlas = atlas > 1024 ? atlas / 2 : atlas;
                int m = newMain, a = newAtlas;
                m_Steps.Add(new LadderStep(LadderCategory.ShadowResolution,
                    "Shadow maps main " + main + "->" + newMain + ", atlas " + atlas + "->" + newAtlas, 0.03,
                    s =>
                    {
                        s.mainLightShadowResolution = m;
                        s.additionalShadowAtlasResolution = a;
                        // Per-light tiles must fit the smaller atlas (URP would shrink them anyway).
                        if (s.heroShadowResolution > a) s.heroShadowResolution = a;
                        if (s.additionalLightShadowResolution > a / 2) s.additionalLightShadowResolution = System.Math.Max(256, a / 2);
                    }));
                main = newMain; atlas = newAtlas;
            }

            // 4. Shadow distance: 20 % per step down to half the baseline (never below 10 m).
            float floorDistance = Math.Max(10f, b.shadowDistance * 0.5f);
            float distance = b.shadowDistance;
            while (distance > floorDistance + 0.01f)
            {
                float next = Math.Max(floorDistance, (float)Math.Round(distance * 0.8f, 1));
                // Avoid a near-invisible final step (e.g. 12.8 m -> 12.5 m): merge it into this one.
                if (next - floorDistance < floorDistance * 0.1f) next = floorDistance;
                float d = next;
                m_Steps.Add(new LadderStep(LadderCategory.ShadowDistance, "Shadow distance " + distance + " -> " + next, 0.02,
                    s => s.shadowDistance = d));
                distance = next;
            }

            // 5. Particles.
            for (var q = b.particles; q > EffectQuality.Low; q--)
            {
                var target = q - 1;
                m_Steps.Add(new LadderStep(LadderCategory.Particles, "Particles " + q + " -> " + target, 0.02,
                    s => s.particles = target));
            }
            if (b.softParticles)
                m_Steps.Add(new LadderStep(LadderCategory.Particles, "Soft particles off", 0.01, s => s.softParticles = false));

            // 6. Remaining GPU effects, ordered by visual impact (least visible first).
            if (b.bloomHighQuality)
                m_Steps.Add(new LadderStep(LadderCategory.Effects, "Bloom high-quality filtering off", 0.01, s => s.bloomHighQuality = false));
            if (b.depthOfField && b.depthOfFieldHighQuality)
                m_Steps.Add(new LadderStep(LadderCategory.Effects, "Depth of field high-quality sampling off", 0.01, s => s.depthOfFieldHighQuality = false));
            if (b.motionBlur && b.motionBlurQuality > EffectQuality.Low)
                m_Steps.Add(new LadderStep(LadderCategory.Effects, "Motion blur quality -> Low", 0.01, s => s.motionBlurQuality = EffectQuality.Low));
            if (b.contactShadows && b.contactShadowSteps > 4)
            {
                int steps = Math.Max(4, b.contactShadowSteps / 2);
                m_Steps.Add(new LadderStep(LadderCategory.Effects, "Contact shadow steps " + b.contactShadowSteps + " -> " + steps, 0.01,
                    s => s.contactShadowSteps = steps));
            }
            if (b.softShadows && b.softShadowQuality > SoftShadowLevel.Low)
                m_Steps.Add(new LadderStep(LadderCategory.Effects, "Soft shadow quality -> Low", 0.02, s => s.softShadowQuality = SoftShadowLevel.Low));
            for (var q = b.ambientOcclusion; q > EffectQuality.Low; q--)
            {
                var target = q - 1;
                m_Steps.Add(new LadderStep(LadderCategory.Effects, "SSAO " + q + " -> " + target, 0.03, s => s.ambientOcclusion = target));
            }
            int shadowed = b.maxShadowedAdditionalLights;
            while (shadowed > 1)
            {
                int next = shadowed - 1;
                m_Steps.Add(new LadderStep(LadderCategory.Effects, "Shadowed lights " + shadowed + " -> " + next, 0.02,
                    s => s.maxShadowedAdditionalLights = next));
                shadowed = next;
            }
            if (b.contactShadows)
                m_Steps.Add(new LadderStep(LadderCategory.Effects, "Contact shadows off", 0.02, s => s.contactShadows = false));
            if (b.volumetrics > EffectQuality.Off)
                m_Steps.Add(new LadderStep(LadderCategory.Effects, "Volumetric fog off (beams remain)", 0.04, s => s.volumetrics = EffectQuality.Off));
            if (b.ambientOcclusion > EffectQuality.Off)
                m_Steps.Add(new LadderStep(LadderCategory.Effects, "SSAO off", 0.04, s => s.ambientOcclusion = EffectQuality.Off));
        }

        void AddResolutionStep(float from, float to)
        {
            // Pixel-bound share of GPU time is assumed to be ~65 %; savings scale with pixel count.
            double saving = from > 0 ? 0.65 * (from * from - to * to) / (from * from) : 0;
            float target = to;
            m_Steps.Add(new LadderStep(LadderCategory.Resolution,
                "Render scale " + from.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + " -> " +
                to.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture),
                saving, s => s.renderScale = target));
        }

        static float Round(float v) => (float)Math.Round(v, 3);
    }
}
