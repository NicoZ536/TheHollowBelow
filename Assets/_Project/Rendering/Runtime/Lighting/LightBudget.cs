using System.Collections.Generic;
using HollowBelow.Core.Ticking;
using HollowBelow.Rendering.Domain;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Keeps active realtime lights and shadow casters within the profile budget (PERFORMANCE_REQUIREMENTS §4/§6:
    /// flashlight + ≤ 1 further shadow light on Medium). Ticked by <see cref="QualityService"/> every
    /// <see cref="UpdateInterval"/> seconds; iterates the self-registered <see cref="ManagedLight"/>s (no scene search)
    /// and is allocation-free after warm-up.
    ///
    /// Per evaluation: score = priority × intensity × range/distance × (in frustum ? 1 : 0.2); the hero light first.
    /// The best lights within <c>maxDynamicLights</c> and the cull distance stay on (with a fade), the best
    /// <c>maxShadowedAdditionalLights</c> authored with shadows keep them (soft/hard and soft quality per profile).
    /// Also updates the occlusion fade of <see cref="VolumetricLight"/>s (time-sliced line casts).
    /// </summary>
    public sealed class LightBudget : ITickable
    {
        public const float UpdateInterval = 0.2f;
        const int VolumetricRaycastsPerTick = 4;

        struct Candidate
        {
            public Light light;
            public ManagedLight managed;
            public float score;
            public float distance;
            public bool visible;
        }

        sealed class ByScoreDescending : IComparer<Candidate>
        {
            public static readonly ByScoreDescending Instance = new ByScoreDescending();
            public int Compare(Candidate a, Candidate b) => b.score.CompareTo(a.score);
        }

        readonly CameraConfigurator m_Cameras;
        readonly List<Candidate> m_Candidates = new List<Candidate>(64);
        readonly Plane[] m_Planes = new Plane[6];
        int m_VolumetricCursor;

        public LightBudget(CameraConfigurator cameras)
        {
            m_Cameras = cameras;
        }

        public int ActiveDynamicLights { get; private set; }
        public int ActiveShadowedLights { get; private set; }

        public void Tick(float deltaTime)
        {
            var cam = m_Cameras.MainCamera;
            if (cam == null) return;
            var s = RenderingQualityState.Current;
            float dt = deltaTime > 0f ? deltaTime : UpdateInterval;
            Evaluate(cam, s, dt);
            UpdateVolumetricVisibility(cam, dt);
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
            bool heroManaged = false;
            var all = ManagedLight.s_All;
            for (int i = 0; i < all.Count; i++)
            {
                var m = all[i];
                var l = m.Light;
                if (l == null) continue;
                m.SyncExternalWrites();
                if (l.type == LightType.Directional)
                {
                    if (m.AuthoredShadows != LightShadows.None) SetShadows(l, m.AdditionalData, shadowMode, softQuality);
                    continue;
                }
                if (l == hero) heroManaged = true;
                m_Candidates.Add(Score(l, m, camPos, hero));
            }
            if (hero != null && !heroManaged && hero.isActiveAndEnabled)
                m_Candidates.Add(Score(hero, null, camPos, hero));
            m_Candidates.Sort(ByScoreDescending.Instance);

            int dynamicCount = 0, shadowCount = 0, shadowSlots = 0;
            for (int i = 0; i < m_Candidates.Count; i++)
            {
                var c = m_Candidates[i];
                bool isHero = c.light == hero;

                bool withinRange = c.distance <= s.dynamicLightCullDistance + c.light.range;
                bool wantOn = isHero || (dynamicCount < s.maxDynamicLights && withinRange && (c.visible || c.distance < c.light.range));
                if (c.managed != null)
                {
                    c.managed.SetBudget(wantOn, dt);
                    if (!c.managed.GameplayEnabled || !c.managed.BudgetWantsOn) continue;
                }
                else if (!c.light.enabled)
                {
                    continue;
                }
                dynamicCount++;

                bool authoredShadows = c.managed == null || c.managed.AuthoredShadows != LightShadows.None;
                var policy = c.managed != null && c.managed.allowShadows && authoredShadows ? ShadowPolicy.WhenBudgetAllows : ShadowPolicy.Never;
                var shape = c.light.type == LightType.Point ? FixtureShape.Point : FixtureShape.Spot;
                if ((c.visible || isHero) && LightingRules.CanCastShadow(shape, policy, isHero, shadowSlots, s.maxShadowedAdditionalLights))
                {
                    SetShadows(c.light, c.managed != null ? c.managed.AdditionalData : null, shadowMode, softQuality);
                    shadowCount++;
                    shadowSlots += LightingRules.ShadowSlotCost(shape);
                }
                else if (c.light.shadows != LightShadows.None)
                {
                    c.light.shadows = LightShadows.None;
                }
            }
            ActiveDynamicLights = dynamicCount;
            ActiveShadowedLights = shadowCount;
        }

        Candidate Score(Light l, ManagedLight managed, Vector3 camPos, Light hero)
        {
            Vector3 p = l.transform.position;
            float d = Vector3.Distance(camPos, p);
            var bounds = new Bounds(p, Vector3.one * (l.range * 2f));
            bool visible = GeometryUtility.TestPlanesAABB(m_Planes, bounds);
            float priority = managed != null ? managed.priority : 1f;
            float proximity = l.range / Mathf.Max(1f, d);
            // Gameplay intensity, not the applied one: flicker and budget fades must not reshuffle slots every pass.
            float intensity = managed != null ? managed.GameplayIntensity : l.intensity;
            float score = l == hero ? float.MaxValue : priority * Mathf.Max(0.01f, intensity) * proximity * (visible ? 1f : 0.2f);
            return new Candidate { light = l, managed = managed, score = score, distance = d, visible = visible };
        }

        static void SetShadows(Light l, UniversalAdditionalLightData data, LightShadows mode, SoftShadowQuality quality)
        {
            if (l.shadows != mode) l.shadows = mode;
            if (mode == LightShadows.Soft && data != null && data.softShadowQuality != quality)
                data.softShadowQuality = quality;
        }

        void UpdateVolumetricVisibility(Camera cam, float dt)
        {
            var all = VolumetricLight.s_All;
            int count = all.Count;
            if (count == 0) return;
            Vector3 from = cam.transform.position;
            var hero = RenderingQualityState.HeroLight;
            int casts = Mathf.Min(VolumetricRaycastsPerTick, count);
            for (int n = 0; n < casts; n++)
            {
                m_VolumetricCursor = (m_VolumetricCursor + 1) % count;
                all[m_VolumetricCursor].TestVisibility(from, hero);
            }
            for (int i = 0; i < count; i++) all[i].AdvanceFade(dt);
        }

        /// <summary>Restores authored shadow modes (called when the service shuts down).</summary>
        public void RestoreAuthoredShadows()
        {
            var all = ManagedLight.s_All;
            for (int i = 0; i < all.Count; i++) all[i].RestoreShadows();
        }
    }
}
