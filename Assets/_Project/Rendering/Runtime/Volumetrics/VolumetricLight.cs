using System.Collections.Generic;
using UnityEngine;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Makes a spot or point light scatter in the volumetric fog (<see cref="VolumetricFogFeature"/>).
    ///
    /// The raymarcher does not sample additional-light shadow maps (cost on the target GPU). To stop lights behind walls
    /// from glowing through them, the light budget line-casts from the camera to the light (time-sliced, a few per tick)
    /// and the contribution fades when blocked by <see cref="occlusionMask"/>. The hero light skips the test.
    /// Passive component: no Update(); driven by <see cref="LightBudget"/>.
    /// </summary>
    [RequireComponent(typeof(Light))]
    [DisallowMultipleComponent]
    public sealed class VolumetricLight : MonoBehaviour
    {
        internal static readonly List<VolumetricLight> s_All = new List<VolumetricLight>(32);

        [Tooltip("Scattering strength relative to the light's intensity.")]
        [Range(0f, 4f)] public float intensityMultiplier = 1f;

        [Tooltip("Volumetric range as a fraction of the light range (shorter = cheaper and subtler).")]
        [Range(0.1f, 1f)] public float rangeFraction = 0.8f;

        [Tooltip("Layers that block the light for the visibility test. Nothing = no test (always visible).")]
        public LayerMask occlusionMask = ~0;

        [Tooltip("Seconds to fade in/out when visibility changes.")]
        [Range(0.05f, 2f)] public float occlusionFadeSeconds = 0.4f;

        Light m_Light;
        float m_Visibility = 1f;
        bool m_Visible = true;

        public Light Light => m_Light;

        /// <summary>0..1 occlusion fade applied by the fog feature.</summary>
        public float Visibility => m_Visibility;

        void Awake() => m_Light = GetComponent<Light>();
        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        internal void TestVisibility(Vector3 cameraPosition, Light hero)
        {
            if (m_Light == hero || occlusionMask.value == 0)
            {
                m_Visible = true;
                return;
            }
            Vector3 dir = transform.position - cameraPosition;
            float len = dir.magnitude;
            // Stop slightly before the light so its own fixture does not occlude it.
            m_Visible = len < 0.5f || !Physics.Raycast(cameraPosition, dir / len, len - 0.3f, occlusionMask, QueryTriggerInteraction.Ignore);
        }

        internal void AdvanceFade(float deltaTime)
        {
            m_Visibility = Mathf.MoveTowards(m_Visibility, m_Visible ? 1f : 0f, deltaTime / occlusionFadeSeconds);
        }
    }
}
