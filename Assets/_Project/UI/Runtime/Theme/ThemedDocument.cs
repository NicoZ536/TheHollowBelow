using HollowBelow.Core.Engine;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowBelow.UI
{
    /// <summary>
    /// Public component (docs/systems/ui.md): add it next to every <see cref="UIDocument"/> that uses the Hollow Below
    /// theme (HUD, subtitles, terminals, menus). It registers with <see cref="UiThemeService"/>, which keeps the root's
    /// accessibility classes and the UI scale up to date.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DisallowMultipleComponent]
    public sealed class ThemedDocument : MonoBehaviour
    {
        [Tooltip("Scale the panel with a11y.ui_scale. Disable for world-space or fixed-size panels.")]
        public bool scaleWithUiSetting = true;

        UIDocument m_Document;
        UiThemeService m_Service;

        public UIDocument Document => m_Document;
        public VisualElement Root => m_Document != null ? m_Document.rootVisualElement : null;

        void Awake() => m_Document = GetComponent<UIDocument>();

        void OnEnable()
        {
            if (m_Service == null && Game.IsReady) Game.Services.TryResolve(out m_Service);
            m_Service?.Register(this);
        }

        void OnDisable() => m_Service?.Unregister(this);

        /// <summary>For documents created while the bootstrap is still initializing (Game.IsReady false).</summary>
        internal void Bind(UiThemeService service)
        {
            if (service == null || m_Service == service) return;
            m_Service = service;
            if (isActiveAndEnabled) m_Service.Register(this);
        }
    }
}
