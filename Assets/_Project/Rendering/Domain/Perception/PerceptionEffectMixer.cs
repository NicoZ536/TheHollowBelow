using System;

namespace HollowBelow.Rendering.Domain
{
    /// <summary>
    /// Perception effect channels. Values mirror <c>HollowBelow.Contracts.Rendering.DistortionKind</c> one to one
    /// (guarded by a test); the domain keeps its own enum because it may only reference HollowBelow.Core.
    /// </summary>
    public enum PerceptionChannel
    {
        TunnelVision = 0,
        ResonanceShift = 1,
        Concussion = 2,
        Flashback = 3,
        RealityGlitch = 4
    }

    /// <summary>Player accessibility options that shape perception effects (docs/systems/rendering.md §Perception).</summary>
    public struct PerceptionAccessibility
    {
        /// <summary>a11y.distortion_intensity, 0..1. Scales every perception effect; 0 switches them off.</summary>
        public float intensity;

        /// <summary>a11y.reduce_flashing: no luminance flicker, no coupling glitch pulses, no vignette pulsing.</summary>
        public bool reduceFlashing;

        /// <summary>a11y.reduce_motion: no image warping (lens distortion), no animated displacement or oscillation.</summary>
        public bool reduceMotion;

        public static PerceptionAccessibility Default => new PerceptionAccessibility { intensity = 1f };
    }

    /// <summary>Tunable constants. Defaults are the authored look; changes are art decisions, not code fixes.</summary>
    public sealed class PerceptionConfig
    {
        /// <summary>Coupling where visual effects start (mirrors CouplingThresholds.LabelsUnreliable, test-guarded).</summary>
        public float couplingStart = 0.5f;

        /// <summary>Coupling where the Choir perceives through the player (mirrors CouplingThresholds.ChoirPerceivesPlayer).</summary>
        public float couplingChoir = 0.75f;

        /// <summary>Resonance shift strength reached at <see cref="couplingChoir"/> and at coupling 1.</summary>
        public float resonanceAtChoir = 0.45f, resonanceAtFull = 0.8f;

        /// <summary>Tunnel vision strength from coupling at 1 (starts at <see cref="couplingChoir"/>).</summary>
        public float tunnelAtFull = 0.3f;

        /// <summary>Tunnel vision from player vitals (PlayerVitalsChanged): stress ramps in from <see cref="stressStart"/> to 1.</summary>
        public float stressStart = 0.6f, tunnelAtFullStress = 0.45f;

        /// <summary>Tunnel vision from low health: starts below <see cref="lowHealthStart"/>, full at <see cref="lowHealthFull"/>.</summary>
        public float lowHealthStart = 0.35f, lowHealthFull = 0.05f, tunnelAtLowHealth = 0.6f;

        /// <summary>Glitch pulses at high coupling: strength, duration and random interval range (seconds).</summary>
        public float pulseStrength = 0.5f, pulseDuration = 0.18f, pulseIntervalMin = 6f, pulseIntervalMax = 14f;

        /// <summary>Envelope times per channel in seconds (attack, release), indexed by <see cref="PerceptionChannel"/>.</summary>
        public readonly float[] attack = { 0.35f, 0.5f, 0.08f, 0.8f, 0.04f };
        public readonly float[] release = { 0.8f, 1.2f, 1.5f, 1.2f, 0.12f };

        /// <summary>Tunnel vision pulse (heartbeat) frequency and depth. Kept below 3 Hz (WCAG 2.3.1) in every mode.</summary>
        public float tunnelPulseHz = 1.1f, tunnelPulseDepth = 0.25f;

        /// <summary>Maximum signed lens distortion for full resonance (URP LensDistortion.intensity).</summary>
        public float lensDistortionAtFull = -0.28f;

        /// <summary>Lens "breathing" frequency of the resonance shift (off with reduce motion).</summary>
        public float resonanceWobbleHz = 0.35f;

        /// <summary>Double vision: ghost offset in UV at full strength and its sway frequency.</summary>
        public float doubleVisionOffset = 0.012f, doubleVisionSwayHz = 0.6f;

        /// <summary>Glitch block pattern refresh rate. Reduced-flashing mode limits it to <see cref="SafeChangeHz"/>.</summary>
        public float glitchRefreshHz = 18f;

        /// <summary>Luminance flicker frequency of the glitch (normal mode only).</summary>
        public float glitchFlickerHz = 12f;

        /// <summary>Upper bound for luminance changes per second in reduced-flashing mode (WCAG 2.3.1: max. 3 flashes/s).</summary>
        public const float SafeChangeHz = 2f;
    }

    /// <summary>Final, accessibility-processed effect parameters for one frame. All weights are 0..1.</summary>
    public struct PerceptionOutput
    {
        /// <summary>Weight of the tunnel-vision volume (vignette), pulse included.</summary>
        public float tunnelWeight;

        /// <summary>Weight of the resonance volume (chromatic aberration + lens distortion).</summary>
        public float resonanceWeight;

        /// <summary>Signed lens distortion for the resonance volume; 0 with reduce motion.</summary>
        public float lensDistortion;

        /// <summary>Weight of the flashback volume (desaturation + warm filter).</summary>
        public float flashbackWeight;

        /// <summary>Full-screen pass: blur amount (concussion).</summary>
        public float blur;

        /// <summary>Full-screen pass: ghost image opacity and its UV offset (concussion double vision).</summary>
        public float doubleVision, doubleVisionOffsetX, doubleVisionOffsetY;

        /// <summary>Full-screen pass: block displacement / colour split strength (reality glitch).</summary>
        public float glitch;

        /// <summary>Full-screen pass: luminance flicker 0..1 (always 0 with reduce flashing).</summary>
        public float glitchFlicker;

        /// <summary>Full-screen pass: seed of the block pattern; changes at the refresh rate.</summary>
        public float glitchSeed;

        /// <summary>Displacement allowed (0 with reduce motion: the glitch becomes a static colour split).</summary>
        public float glitchDisplacement;

        public bool NeedsFullscreenPass => blur > 0.001f || doubleVision > 0.001f || glitch > 0.001f;

        public bool AnyActive => NeedsFullscreenPass || tunnelWeight > 0.001f || resonanceWeight > 0.001f || flashbackWeight > 0.001f;
    }

    /// <summary>
    /// Mixes <c>PerceptionDistortionRequested</c> events, the coupling level and the accessibility options into one
    /// <see cref="PerceptionOutput"/> per frame. Engine-free and deterministic (seeded), allocation-free per tick.
    /// Rules:
    /// <list type="bullet">
    /// <item>A request replaces the previous request of the same channel (contract). Duration 0 = until a request with
    /// intensity 0 arrives; otherwise the channel releases after the duration.</item>
    /// <item>Coupling below <see cref="PerceptionConfig.couplingStart"/> adds nothing. Above it the resonance shift ramps
    /// in; from <see cref="PerceptionConfig.couplingChoir"/> tunnel vision and short glitch pulses join.</item>
    /// <item>Player vitals add tunnel vision (high stress, low health).</item>
    /// <item>A channel's strength is max(request envelope, coupling/vitals contribution), then multiplied by a11y intensity.</item>
    /// </list>
    /// </summary>
    public sealed class PerceptionEffectMixer
    {
        public const int ChannelCount = 5;

        readonly PerceptionConfig m_Config;
        readonly float[] m_Target = new float[ChannelCount];
        readonly float[] m_Remaining = new float[ChannelCount];   // <0 = sustained
        readonly float[] m_Envelope = new float[ChannelCount];
        readonly float[] m_Smooth = new float[ChannelCount];       // envelope incl. coupling, before a11y
        uint m_Random;
        float m_Time;
        float m_Coupling;
        float m_Health = 1f, m_Stress;
        float m_NextPulse;
        float m_PulseRemaining;
        float m_GlitchSeed;
        float m_LastSeedChange = float.NegativeInfinity;
        PerceptionAccessibility m_Access = PerceptionAccessibility.Default;

        public PerceptionEffectMixer(PerceptionConfig config = null, uint seed = 0x9E3779B9u)
        {
            m_Config = config ?? new PerceptionConfig();
            m_Random = seed == 0 ? 1u : seed;
            for (int i = 0; i < ChannelCount; i++) m_Remaining[i] = -1f;
            m_NextPulse = NextPulseInterval();
        }

        public PerceptionConfig Config => m_Config;
        public PerceptionAccessibility Accessibility => m_Access;
        public float Coupling => m_Coupling;
        public PerceptionOutput Output { get; private set; }

        /// <summary>Request envelope (0..1, before coupling and accessibility) of a channel; for tests and debug UI.</summary>
        public float Envelope(PerceptionChannel channel) => m_Envelope[(int)channel];

        public void Request(PerceptionChannel channel, float intensity01, float durationSeconds)
        {
            int i = (int)channel;
            if ((uint)i >= ChannelCount) return;
            float intensity = Clamp01(intensity01);
            m_Target[i] = intensity;
            m_Remaining[i] = intensity > 0f && durationSeconds > 0f ? durationSeconds : -1f;
        }

        public void SetCoupling(float coupling01) => m_Coupling = Clamp01(coupling01);

        /// <summary>Player vitals (Contracts.Health.PlayerVitalsChanged). NaN is ignored.</summary>
        public void SetVitals(float health01, float stress01)
        {
            if (!float.IsNaN(health01)) m_Health = Clamp01(health01);
            if (!float.IsNaN(stress01)) m_Stress = Clamp01(stress01);
        }

        /// <summary>Tunnel vision contribution of the current vitals (0..1, before accessibility).</summary>
        public float VitalsTunnel
        {
            get
            {
                var c = m_Config;
                float stress = c.tunnelAtFullStress * SmoothStep(c.stressStart, 1f, m_Stress);
                float lowHealth = c.tunnelAtLowHealth * SmoothStep(c.lowHealthStart, c.lowHealthFull, m_Health);
                return Math.Max(stress, lowHealth);
            }
        }

        public void SetAccessibility(PerceptionAccessibility access)
        {
            access.intensity = Clamp01(access.intensity);
            m_Access = access;
        }

        /// <summary>Clears all requests and vitals (new game / level change). Coupling and accessibility stay.</summary>
        public void Reset()
        {
            for (int i = 0; i < ChannelCount; i++)
            {
                m_Target[i] = 0f;
                m_Remaining[i] = -1f;
                m_Envelope[i] = 0f;
                m_Smooth[i] = 0f;
            }
            m_PulseRemaining = 0f;
            m_Health = 1f;
            m_Stress = 0f;
            Output = default;
        }

        /// <param name="deltaTime">Scaled game time; 0 while paused freezes effects and timers.</param>
        public PerceptionOutput Tick(float deltaTime)
        {
            float dt = deltaTime > 0f && !float.IsNaN(deltaTime) ? Math.Min(deltaTime, 0.25f) : 0f;
            m_Time += dt;
            var c = m_Config;

            // 1) Request envelopes.
            for (int i = 0; i < ChannelCount; i++)
            {
                if (m_Remaining[i] >= 0f)
                {
                    m_Remaining[i] -= dt;
                    if (m_Remaining[i] <= 0f)
                    {
                        m_Target[i] = 0f;
                        m_Remaining[i] = -1f;
                    }
                }
                m_Envelope[i] = Approach(m_Envelope[i], m_Target[i], dt, c.attack[i], c.release[i]);
            }

            // 2) Coupling contributions.
            float resonance = 0f, tunnel = 0f, pulse = 0f;
            if (m_Coupling > c.couplingStart)
            {
                if (m_Coupling < c.couplingChoir)
                    resonance = c.resonanceAtChoir * SmoothStep(c.couplingStart, c.couplingChoir, m_Coupling);
                else
                {
                    float t = Clamp01((m_Coupling - c.couplingChoir) / Math.Max(1e-4f, 1f - c.couplingChoir));
                    resonance = Lerp(c.resonanceAtChoir, c.resonanceAtFull, t);
                    tunnel = c.tunnelAtFull * t;
                    pulse = UpdatePulse(dt);
                }
            }
            if (m_Coupling < c.couplingChoir) m_PulseRemaining = 0f;

            m_Smooth[(int)PerceptionChannel.TunnelVision] = Math.Max(m_Envelope[0], Math.Max(tunnel, VitalsTunnel));
            m_Smooth[(int)PerceptionChannel.ResonanceShift] = Math.Max(m_Envelope[1], resonance);
            m_Smooth[(int)PerceptionChannel.Concussion] = m_Envelope[2];
            m_Smooth[(int)PerceptionChannel.Flashback] = m_Envelope[3];
            m_Smooth[(int)PerceptionChannel.RealityGlitch] = Math.Max(m_Envelope[4], pulse);

            Output = Compose();
            return Output;
        }

        PerceptionOutput Compose()
        {
            var c = m_Config;
            var a = m_Access;
            float k = a.intensity;
            var o = new PerceptionOutput();
            if (k <= 0f) return o;

            float tunnel = m_Smooth[0] * k;
            if (!a.reduceFlashing && !a.reduceMotion && tunnel > 0f)
            {
                // Heartbeat-like pulse: subtracts up to 'depth' of the weight, never adds brightness swings > 1.5 Hz.
                float hz = Math.Min(c.tunnelPulseHz, 1.5f);
                float beat = 0.5f + 0.5f * (float)Math.Sin(m_Time * hz * 2.0 * Math.PI);
                tunnel *= 1f - c.tunnelPulseDepth * beat;
            }
            o.tunnelWeight = tunnel;

            float resonance = m_Smooth[1] * k;
            o.resonanceWeight = resonance;
            if (!a.reduceMotion && resonance > 0f)
            {
                float wobble = 0.85f + 0.15f * (float)Math.Sin(m_Time * c.resonanceWobbleHz * 2.0 * Math.PI);
                o.lensDistortion = c.lensDistortionAtFull * wobble;
            }

            float concussion = m_Smooth[2] * k;
            o.blur = concussion;
            o.doubleVision = concussion * 0.6f;
            if (concussion > 0f)
            {
                float offset = c.doubleVisionOffset * concussion;
                if (a.reduceMotion)
                {
                    // Static, halved ghost: no swaying image.
                    o.doubleVisionOffsetX = offset * 0.5f;
                    o.doubleVisionOffsetY = 0f;
                    o.doubleVision *= 0.5f;
                }
                else
                {
                    double phase = m_Time * c.doubleVisionSwayHz * 2.0 * Math.PI;
                    o.doubleVisionOffsetX = offset * (float)Math.Cos(phase);
                    o.doubleVisionOffsetY = offset * 0.35f * (float)Math.Sin(phase * 0.7);
                }
            }

            o.flashbackWeight = m_Smooth[3] * k;

            float glitch = m_Smooth[4] * k;
            o.glitch = glitch;
            if (glitch > 0f)
            {
                float refresh = a.reduceFlashing ? Math.Min(c.glitchRefreshHz, PerceptionConfig.SafeChangeHz) : c.glitchRefreshHz;
                if (m_Time - m_LastSeedChange >= 1f / Math.Max(0.01f, refresh))
                {
                    m_GlitchSeed = NextFloat() * 1000f;
                    m_LastSeedChange = m_Time;
                }
                o.glitchSeed = m_GlitchSeed;
                o.glitchDisplacement = a.reduceMotion ? 0f : 1f;
                if (!a.reduceFlashing)
                {
                    // Square-ish flicker in [0, 1], scaled by the glitch strength.
                    float s = (float)Math.Sin(m_Time * c.glitchFlickerHz * 2.0 * Math.PI);
                    o.glitchFlicker = glitch * (s > 0.3f ? 1f : 0f);
                }
            }
            return o;
        }

        float UpdatePulse(float dt)
        {
            var c = m_Config;
            if (m_Access.reduceFlashing)
            {
                m_PulseRemaining = 0f;
                return 0f;
            }
            if (m_PulseRemaining > 0f)
            {
                m_PulseRemaining -= dt;
                return m_PulseRemaining > 0f ? c.pulseStrength : 0f;
            }
            m_NextPulse -= dt;
            if (m_NextPulse <= 0f)
            {
                m_NextPulse = NextPulseInterval();
                m_PulseRemaining = c.pulseDuration;
                return c.pulseStrength;
            }
            return 0f;
        }

        float NextPulseInterval() => Lerp(m_Config.pulseIntervalMin, m_Config.pulseIntervalMax, NextFloat());

        float NextFloat()
        {
            // xorshift32: deterministic, allocation-free.
            uint x = m_Random;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            m_Random = x;
            return (x & 0xFFFFFF) / (float)0x1000000;
        }

        static float Approach(float current, float target, float dt, float attack, float release)
        {
            if (current == target) return current;
            float time = target > current ? attack : release;
            if (time <= 0f) return target;
            float step = dt / time;
            return target > current ? Math.Min(target, current + step) : Math.Max(target, current - step);
        }

        static float Clamp01(float v) => float.IsNaN(v) ? 0f : (v < 0f ? 0f : (v > 1f ? 1f : v));
        static float Lerp(float a, float b, float t) => a + (b - a) * t;

        /// <summary>Hermite ramp from a to b; a &gt; b gives a falling ramp (e.g. low health).</summary>
        static float SmoothStep(float a, float b, float x)
        {
            if (a == b) return x >= b ? 1f : 0f;
            float t = Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
