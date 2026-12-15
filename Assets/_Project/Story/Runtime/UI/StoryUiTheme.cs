using System.Collections.Generic;
using UnityEngine.UIElements;

namespace HollowBelow.Story
{
    /// <summary>
    /// Connects the story views to the shared UI theme (R-08, docs/systems/ui.md) without referencing HollowBelow.UI:
    /// elements get the public <c>hb-*</c> classes, and the inline colours they are built with act only as a fallback.
    /// As soon as the theme service marks the document root with <c>hb-root</c> (ThemedDocument on the prefab), the
    /// registered inline colours are cleared so tokens, high-contrast and colour-blind variants apply.
    /// Speaker colours and the setting-driven subtitle background stay inline on purpose (content/setting, not theme).
    /// </summary>
    public sealed class StoryUiTheme
    {
        public const string RootClass = "hb-root";
        private const float CheckIntervalSeconds = 1f;

        private readonly List<VisualElement> _clearColor = new List<VisualElement>(32);
        private readonly List<VisualElement> _clearBackground = new List<VisualElement>(16);
        private float _nextCheck;

        /// <summary>True once the shared theme is active on the document.</summary>
        public bool IsThemed { get; private set; }

        /// <summary>Forgets registered elements (call before rebuilding a view's tree).</summary>
        public void Reset()
        {
            _clearColor.Clear();
            _clearBackground.Clear();
            IsThemed = false;
            _nextCheck = 0f;
        }

        /// <summary>Adds <paramref name="themeClass"/> (may be null) and lets the theme own the text colour (and background).</summary>
        public T Use<T>(T element, string themeClass, bool themeOwnsBackground = false) where T : VisualElement
        {
            if (element == null)
            {
                return null;
            }

            if (!string.IsNullOrEmpty(themeClass))
            {
                element.AddToClassList(themeClass);
            }

            _clearColor.Add(element);
            if (themeOwnsBackground)
            {
                _clearBackground.Add(element);
            }

            if (IsThemed)
            {
                Clear(element, themeOwnsBackground);
            }

            return element;
        }

        /// <summary>Adds a class only; inline styles stay authoritative (structure/selectors for other sessions).</summary>
        public static void Tag(VisualElement element, string themeClass)
        {
            element?.AddToClassList(themeClass);
        }

        /// <summary>Checks the root at most once per second until the theme is detected. Allocation-free.</summary>
        public void Poll(VisualElement root, float unscaledTime)
        {
            if (IsThemed || root == null || unscaledTime < _nextCheck)
            {
                return;
            }

            _nextCheck = unscaledTime + CheckIntervalSeconds;
            if (!root.ClassListContains(RootClass))
            {
                return;
            }

            IsThemed = true;
            for (int i = 0; i < _clearColor.Count; i++)
            {
                Clear(_clearColor[i], false);
            }

            for (int i = 0; i < _clearBackground.Count; i++)
            {
                _clearBackground[i].style.backgroundColor = StyleKeyword.Null;
            }
        }

        private static void Clear(VisualElement element, bool background)
        {
            element.style.color = StyleKeyword.Null;
            if (background)
            {
                element.style.backgroundColor = StyleKeyword.Null;
            }
        }
    }
}
