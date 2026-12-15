using System.Collections.Generic;
using HollowBelow.Rendering.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Keeps the number of active realtime lights and shadow-casting lights within the
    /// profile budget ("Begrenzte Echtzeit-Lichtquellen").
    ///
    /// Every <see cref="UpdateInterval"/> seconds all realtime spot/point lights are scored by
    /// priority × intensity × proximity × visibility. Then:
    /// <list type="bullet">
    /// <item>the hero light (flashlight) always gets the first shadow slot,</item>
    /// <item>the best <c>maxShadowedAdditionalLights</c> lights that were authored with shadows keep them
    /// (soft or hard and soft-shadow quality per profile); all others render unshadowed,</item>
    /// <item><see cref="ManagedLight"/>s beyond <c>maxDynamicLights</c> or the cull distance fade out.</item>
    /// </list>
    /// Lights without <see cref="ManagedLight"/> are never switched off – only their shadows are managed.
    /// Authored shadow settings are remembered and restored when the manager is disabled.
    /// </summary>
    public sealed class LightBudgetManager : MonoBehaviour
    {
        public const float UpdateInterval = 0.2f;
        const float RescanInterval = 2f;

        struct Candidate
        {
            public Light light;
            public ManagedLight managed;
            public float score;
            public float distance;
            public bool visible;
        }

        readonly List<Light> m_Lights = new List<Light>();
        readonly List<Candidate> m_Candidates = new List<Candidate>();
        readonly Dictionary<Light, LightShadows> m_AuthoredShadows = new Dictionary<Light, LightShadows>();
        readonly Plane[] m_Planes = new Plane[6];
        static readonly System.Comparison<Candidate> s_ByScore = (a, b) => b.score.CompareTo(a.score);

        float m_NextUpdate;
        float m_NextRescan;
        float m_LastUpdateTime;

        public int ActiveShadowedLights { get; private set; }
        public int ActiveDynamicLights { get; private set; }

        void OnDisable() => RestoreAuthoredShadows();

        void Update()
        {
            float now = Time.unscaledTime;
            if (now < m_NextUpdate) return;
            float dt = m_LastUpdateTime > 0 ? now - m_LastUpdateTime : UpdateInterval;
            m_LastUpdateTime = now;
            m_NextUpdate = now + UpdateInterval;

            if (now >= m_NextRescan)
            {
                m_NextRescan = now + RescanInterval;
                Rescan();
            }

            var cam = Camera.main;
            if (cam == null) return;
            Evaluate(cam, RenderingQualityState.Current, dt);
        }

        void Rescan()
        {
            m_Lights.Clear();
            var lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            foreach (var l in lights)
            {
                if (l.type != LightType.Spot && l.type != LightType.Point && l.type != LightType.Directional) continue;
                if (IsFullyBaked(l)) continue;
                m_Lights.Add(l);
                if (!m_AuthoredShadows.ContainsKey(l)) m_AuthoredShadows[l] = l.shadows;
            }
            // Lights switched off by the budget are disabled components and not returned by the
            // search above – keep managed ones in the list so they can be switched back on.
            foreach (var m in ManagedLight.s_All)
            {
                var l = m.Light;
                if (l != null && !m_Lights.Contains(l) && !IsFullyBaked(l))
                {
                    m_Lights.Add(l);
                    if (!m_AuthoredShadows.ContainsKey(l)) m_AuthoredShadows[l] = l.shadows;
                }
            }
        }

        /// <summary>
        /// Baked-only lights contribute nothing at runtime. (Light.lightmapBakeType is editor-only;
        /// players must use the baking output.)
        /// </summary>
        static bool IsFullyBaked(Light l)
        {
            var output = l.bakingOutput;
            return output.isBaked && output.lightmapBakeType == LightmapBakeType.Baked;
        }

        void Evaluate(Camera cam, GraphicsSettingsData s, float dt)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, m_Planes);
            Vector3 camPos = cam.transform.position;
            var hero = RenderingQualityState.HeroLight;
            var shadowMode = s.softShadows ? LightShadows.Soft : LightShadows.Hard;
            var softQuality = s.softShadowQuality == SoftShadowLevel.High ? SoftShadowQuality.High
                            : s.softShadowQuality == SoftShadowLevel.Medium ? SoftShadowQuality.Medium
                            : SoftShadowQuality.Low;

            m_Candidates.Clear();
            for (int i = m_Lights.Count - 1; i >= 0; i--)
            {
                var l = m_Lights[i];
                if (l == null) { m_Lights.RemoveAt(i); continue; }

                if (l.type == LightType.Directional)
                {
                    // Directional lights: only the shadow type/quality follows the profile.
                    LightShadows authored;
                    if (m_AuthoredShadows.TryGetValue(l, out authored) && authored != LightShadows.None)
                        SetShadows(l, shadowMode, softQuality);
                    continue;
                }

                var managed = l.GetComponent<ManagedLight>();
                float d = Vector3.Distance(camPos, l.transform.position);
                var bounds = new Bounds(l.transform.position, Vector3.one * (l.range * 2f));
                bool visible = GeometryUtility.TestPlanesAABB(m_Planes, bounds);
                float priority = managed != null ? managed.priority : 1f;
                float proximity = l.range / Mathf.Max(1f, d);
                float score = priority * Mathf.Max(0.01f, l.intensity) * proximity * (visible ? 1f : 0.2f);
                if (l == hero) score = float.MaxValue;
                m_Candidates.Add(new Candidate { light = l, managed = managed, score = score, distance = d, visible = visible });
            }
            m_Candidates.Sort(s_ByScore);

            int dynamicCount = 0, shadowCount = 0;
            for (int i = 0; i < m_Candidates.Count; i++)
            {
                var c = m_Candidates[i];
                bool isHero = c.light == hero;

                // ---- enable / disable (managed lights only)
                bool withinRange = c.distance <= s.dynamicLightCullDistance + c.light.range;
                bool wantOn = isHero || (dynamicCount < s.maxDynamicLights && withinRange && (c.visible || c.distance < c.light.range));
                if (c.managed != null)
                {
                    c.managed.SetBudget(wantOn, dt);
                    if (!c.managed.GameplayEnabled) continue;
                    if (!c.managed.BudgetWantsOn) continue;
                }
                else if (!c.light.enabled)
                {
                    continue;
                }
                dynamicCount++;

                // ---- shadow slots
                LightShadows authored;
                bool authoredShadows = m_AuthoredShadows.TryGetValue(c.light, out authored) && authored != LightShadows.None;
                bool allowShadows = c.managed == null ? authoredShadows : (c.managed.allowShadows && (authoredShadows || isHero));
                if (isHero) allowShadows = true;
                if (allowShadows && shadowCount < s.maxShadowedAdditionalLights && (c.visible || isHero))
                {
                    SetShadows(c.light, shadowMode, softQuality);
                    shadowCount++;
                }
                else if (c.light.shadows != LightShadows.None)
                {
                    c.light.shadows = LightShadows.None;
                }
            }
            ActiveDynamicLights = dynamicCount;
            ActiveShadowedLights = shadowCount;
        }

        static void SetShadows(Light l, LightShadows mode, SoftShadowQuality quality)
        {
            if (l.shadows != mode) l.shadows = mode;
            if (mode == LightShadows.Soft)
            {
                var data = l.GetUniversalAdditionalLightData();
                if (data != null && data.softShadowQuality != quality) data.softShadowQuality = quality;
            }
        }

        void RestoreAuthoredShadows()
        {
            foreach (var pair in m_AuthoredShadows)
                if (pair.Key != null) pair.Key.shadows = pair.Value;
            m_AuthoredShadows.Clear();
        }
    }
}
