using System.Collections.Generic;
using UnityEngine;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Makes a spot or point light scatter in the volumetric fog (see <see cref="VolumetricFogFeature"/>).
    ///
    /// The raymarcher does not sample additional-light shadow maps (cost/complexity on the
    /// target GPU). To stop lights behind walls from glowing through them, the component fades
    /// its contribution when a line cast from the camera to the light is blocked
    /// (<see cref="occlusionMask"/>). The hero light skips the test.
    /// </summary>
    [RequireComponent(typeof(Light))]
    [DisallowMultipleComponent]
    public sealed class VolumetricLight : MonoBehaviour
    {
        internal static readonly List<VolumetricLight> s_All = new List<VolumetricLight>();

        [Tooltip("Scattering strength relative to the light's intensity.")]
        [Range(0f, 4f)] public float intensityMultiplier = 1f;

        [Tooltip("Volumetric range as a fraction of the light range (shorter = cheaper and subtler).")]
        [Range(0.1f, 1f)] public float rangeFraction = 0.8f;

        [Tooltip("Layers that block the light for the visibility test. Empty = no test.")]
        public LayerMask occlusionMask = ~0;

        [Tooltip("Seconds to fade in/out when visibility changes.")]
        [Range(0.05f, 2f)] public float occlusionFadeSeconds = 0.4f;

        Light m_Light;
        float m_Visibility = 1f;
        float m_NextTest;
        bool m_Visible = true;

        public Light Light => m_Light != null ? m_Light : (m_Light = GetComponent<Light>());

        /// <summary>0..1 occlusion fade applied by the fog feature.</summary>
        public float Visibility => m_Visibility;

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        void Update()
        {
            var cam = Camera.main;
            if (cam == null) return;
            bool isHero = RenderingQualityState.HeroLight == Light;
            if (isHero || occlusionMask.value == 0)
            {
                m_Visible = true;
            }
            else if (Time.unscaledTime >= m_NextTest)
            {
                m_NextTest = Time.unscaledTime + 0.25f;
                Vector3 from = cam.transform.position;
                Vector3 to = transform.position;
                Vector3 dir = to - from;
                float len = dir.magnitude;
                // Stop slightly before the light so its own fixture does not occlude it.
                m_Visible = len < 0.5f || !Physics.Raycast(from, dir / len, len - 0.3f, occlusionMask, QueryTriggerInteraction.Ignore);
            }
            m_Visibility = Mathf.MoveTowards(m_Visibility, m_Visible ? 1f : 0f, Time.unscaledDeltaTime / occlusionFadeSeconds);
        }
    }
}
