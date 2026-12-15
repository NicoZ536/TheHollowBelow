using System.Collections.Generic;
using UnityEngine;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Opt-in component for realtime lights that the light budget may switch off and that
    /// gameplay wants to control (flicker, power outages).
    ///
    /// Contract for gameplay code: do NOT write <c>Light.enabled</c> / <c>Light.intensity</c>
    /// directly on a light with this component – use <see cref="GameplayEnabled"/> and
    /// <see cref="GameplayIntensity"/>. The final intensity is
    /// <c>GameplayIntensity × budget fade</c>, so both systems can act without fighting.
    /// </summary>
    [RequireComponent(typeof(Light))]
    [DisallowMultipleComponent]
    public sealed class ManagedLight : MonoBehaviour
    {
        internal static readonly List<ManagedLight> s_All = new List<ManagedLight>();

        [Tooltip("Higher priority lights keep their slot (and shadows) longer. Story-critical lights: 2–5.")]
        [Range(0f, 5f)] public float priority = 1f;

        [Tooltip("Allow the budget to disable this light when it is far away / over budget.")]
        public bool allowCulling = true;

        [Tooltip("Allow this light to cast realtime shadows when a shadow slot is free.")]
        public bool allowShadows = true;

        [Tooltip("Fade time when the budget switches the light on or off (avoids popping).")]
        [Range(0f, 1f)] public float fadeSeconds = 0.35f;

        Light m_Light;
        float m_GameplayIntensity = -1f;
        bool m_GameplayEnabled = true;
        float m_BudgetFade = 1f;
        bool m_BudgetWantsOn = true;

        public Light Light => m_Light != null ? m_Light : (m_Light = GetComponent<Light>());

        /// <summary>Gameplay on/off (power, switches). The budget never overrides an off light.</summary>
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

        internal bool BudgetWantsOn => m_BudgetWantsOn;

        void Awake()
        {
            if (m_GameplayIntensity < 0f) m_GameplayIntensity = Light.intensity;
        }

        void OnEnable() => s_All.Add(this);
        void OnDisable() => s_All.Remove(this);

        internal void SetBudget(bool on, float deltaTime)
        {
            m_BudgetWantsOn = on || !allowCulling;
            float target = m_BudgetWantsOn ? 1f : 0f;
            m_BudgetFade = fadeSeconds <= 0f ? target : Mathf.MoveTowards(m_BudgetFade, target, deltaTime / fadeSeconds);
            Push();
        }

        void Push()
        {
            var l = Light;
            if (l == null) return;
            bool visible = m_GameplayEnabled && m_BudgetFade > 0.001f;
            if (l.enabled != visible) l.enabled = visible;
            l.intensity = m_GameplayIntensity * m_BudgetFade;
        }
    }

    /// <summary>
    /// Marks the player's flashlight (or another key light) as the hero light: always kept,
    /// always first in line for a shadow slot, receives contact shadows and drives the
    /// volumetric beam. Add it to the flashlight's Light; no other code is required.
    /// </summary>
    [RequireComponent(typeof(Light))]
    [DisallowMultipleComponent]
    public sealed class HeroLight : MonoBehaviour
    {
        void OnEnable() => RenderingQualityState.SetHeroLight(GetComponent<Light>());

        void OnDisable()
        {
            if (RenderingQualityState.HeroLight == GetComponent<Light>())
                RenderingQualityState.SetHeroLight(null);
        }
    }
}
