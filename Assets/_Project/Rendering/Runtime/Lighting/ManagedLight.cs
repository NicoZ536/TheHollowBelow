using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Realtime light under the rendering light budget (PERFORMANCE_REQUIREMENTS §4/§6: limited realtime and
    /// shadow-casting lights). Part of every LightProfile prefab; registers itself, so no scene search is needed.
    ///
    /// Contract for gameplay/world code (flicker, power outages): do NOT write <c>Light.enabled</c> /
    /// <c>Light.intensity</c> directly – use <see cref="GameplayEnabled"/> and <see cref="GameplayIntensity"/>. The final
    /// intensity is <c>GameplayIntensity × budget fade</c>, so both systems act without fighting.
    /// </summary>
    [RequireComponent(typeof(Light))]
    [DisallowMultipleComponent]
    public sealed class ManagedLight : MonoBehaviour
    {
        internal static readonly List<ManagedLight> s_All = new List<ManagedLight>(64);

        [Tooltip("Higher priority lights keep their slot (and shadows) longer. Story-critical lights: 2–5.")]
        [Range(0f, 5f)] public float priority = 1f;

        [Tooltip("Allow the budget to switch this light off when it is far away / over budget.")]
        public bool allowCulling = true;

        [Tooltip("Allow this light to cast realtime shadows when a shadow slot is free (it must be authored with shadows).")]
        public bool allowShadows = true;

        [Tooltip("Fade time when the budget switches the light on or off (avoids popping).")]
        [Range(0f, 1f)] public float fadeSeconds = 0.35f;

        Light m_Light;
        UniversalAdditionalLightData m_AdditionalData;
        LightShadows m_AuthoredShadows;
        float m_GameplayIntensity = -1f;
        bool m_GameplayEnabled = true;
        float m_BudgetFade = 1f;
        bool m_BudgetWantsOn = true;

        public Light Light => m_Light;
        internal UniversalAdditionalLightData AdditionalData => m_AdditionalData;
        internal LightShadows AuthoredShadows => m_AuthoredShadows;
        internal bool BudgetWantsOn => m_BudgetWantsOn;

        /// <summary>Gameplay on/off (power, switches). The budget never switches on a light gameplay switched off.</summary>
        public bool GameplayEnabled
        {
            get => m_GameplayEnabled;
            set { m_GameplayEnabled = value; Push(); }
        }

        /// <summary>Gameplay intensity (flicker etc.). Defaults to the authored intensity.</summary>
        public float GameplayIntensity
        {
            get => m_GameplayIntensity;
            set { m_GameplayIntensity = Mathf.Max(0f, value); Push(); }
        }

        void Awake()
        {
            m_Light = GetComponent<Light>();
            m_AdditionalData = m_Light.GetUniversalAdditionalLightData();
            m_AuthoredShadows = m_Light.shadows;
            if (m_GameplayIntensity < 0f) m_GameplayIntensity = m_Light.intensity;
        }

        void OnEnable() => s_All.Add(this);

        void OnDisable()
        {
            s_All.Remove(this);
            if (m_Light != null) m_Light.shadows = m_AuthoredShadows;
        }

        internal void SetBudget(bool on, float deltaTime)
        {
            m_BudgetWantsOn = on || !allowCulling;
            float target = m_BudgetWantsOn ? 1f : 0f;
            float fade = fadeSeconds <= 0f ? target : Mathf.MoveTowards(m_BudgetFade, target, deltaTime / fadeSeconds);
            if (fade == m_BudgetFade) return;
            m_BudgetFade = fade;
            Push();
        }

        internal void RestoreShadows()
        {
            if (m_Light != null) m_Light.shadows = m_AuthoredShadows;
        }

        void Push()
        {
            if (m_Light == null) return;
            bool visible = m_GameplayEnabled && m_BudgetFade > 0.001f;
            if (m_Light.enabled != visible) m_Light.enabled = visible;
            m_Light.intensity = m_GameplayIntensity * m_BudgetFade;
        }
    }

    /// <summary>
    /// Marks the player's flashlight (or another key light) as the hero light: never culled, first shadow slot,
    /// contact shadows, volumetric priority. Add it to the flashlight's Light; nothing else is required.
    /// </summary>
    [RequireComponent(typeof(Light))]
    [DisallowMultipleComponent]
    public sealed class HeroLight : MonoBehaviour
    {
        Light m_Light;

        void Awake() => m_Light = GetComponent<Light>();

        void OnEnable() => RenderingQualityState.SetHeroLight(m_Light);

        void OnDisable()
        {
            if (RenderingQualityState.HeroLight == m_Light)
                RenderingQualityState.SetHeroLight(null);
        }
    }
}
