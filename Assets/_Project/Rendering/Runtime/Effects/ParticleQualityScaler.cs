using System.Collections.Generic;
using HollowBelow.Rendering.Domain;
using UnityEngine;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Scales a particle system with the profile's particle limit (PERFORMANCE_REQUIREMENTS §4: 50 / 100 / 100 / 150 %).
    /// Add it to every ambient / VFX particle system (dust, steam, sparks, drips). Gameplay-critical particles
    /// (e.g. an enemy tell) can set <see cref="minimumScale"/> to 1 so they are never reduced below authored values.
    ///
    /// Authored values are captured once and every apply derives from them, so repeated
    /// profile changes never compound.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    [DisallowMultipleComponent]
    public sealed class ParticleQualityScaler : MonoBehaviour
    {
        static readonly List<ParticleQualityScaler> s_All = new List<ParticleQualityScaler>();
        static EffectQuality s_Quality = EffectQuality.High;

        [Tooltip("Lower bound of the emission/particle-count scale for this system.")]
        [Range(0.1f, 1f)] public float minimumScale = 0.3f;

        [Tooltip("Upper bound (Ultra allows 150 %). Set to 1 for systems that must never exceed their authored density.")]
        [Range(1f, 2f)] public float maximumScale = 1.5f;

        [Tooltip("Disable the particle Lights module below High quality (each particle light is a realtime light).")]
        public bool disableLightsBelowHigh = true;

        [Tooltip("Use cheaper world collision below High quality.")]
        public bool reduceCollisionQuality = true;

        ParticleSystem m_System;
        bool m_Captured;
        int m_MaxParticles;
        float m_RateOverTime;
        float m_RateOverDistance;
        bool m_LightsEnabled;
        ParticleSystemCollisionQuality m_CollisionQuality;

        public static void ApplyAll(EffectQuality quality)
        {
            s_Quality = quality;
            for (int i = s_All.Count - 1; i >= 0; i--)
            {
                if (s_All[i] == null) { s_All.RemoveAt(i); continue; }
                s_All[i].Apply(quality);
            }
        }

        void OnEnable()
        {
            s_All.Add(this);
            Apply(s_Quality);
        }

        void OnDisable() => s_All.Remove(this);

        void Capture()
        {
            if (m_Captured) return;
            m_System = GetComponent<ParticleSystem>();
            var main = m_System.main;
            var emission = m_System.emission;
            m_MaxParticles = main.maxParticles;
            m_RateOverTime = emission.rateOverTimeMultiplier;
            m_RateOverDistance = emission.rateOverDistanceMultiplier;
            m_LightsEnabled = m_System.lights.enabled;
            m_CollisionQuality = m_System.collision.quality;
            m_Captured = true;
        }

        void Apply(EffectQuality quality)
        {
            Capture();
            float scale = Mathf.Clamp(ParticleScale.For(quality), minimumScale, maximumScale);
            var main = m_System.main;
            var emission = m_System.emission;
            main.maxParticles = Mathf.Max(1, Mathf.RoundToInt(m_MaxParticles * scale));
            emission.rateOverTimeMultiplier = m_RateOverTime * scale;
            emission.rateOverDistanceMultiplier = m_RateOverDistance * scale;

            var lights = m_System.lights;
            lights.enabled = m_LightsEnabled && (!disableLightsBelowHigh || quality == EffectQuality.High);

            var collision = m_System.collision;
            if (reduceCollisionQuality && collision.enabled && collision.type == ParticleSystemCollisionType.World)
                collision.quality = quality == EffectQuality.High ? m_CollisionQuality : ParticleSystemCollisionQuality.Low;
        }
    }
}
