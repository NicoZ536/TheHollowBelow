using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowBelow.Story.EditorTools
{
    /// <summary>
    /// Menu "Hollow Below/Story/Create Overlay Prefab": creates (or updates) the PanelSettings
    /// <c>Resources/HollowBelow/PF_StoryOverlay_PanelSettings.asset</c> and the prefab
    /// <c>Resources/HollowBelow/StoryOverlay.prefab</c> (UIDocument + <see cref="StoryOverlay"/>) that the Story installer
    /// instantiates at boot. PanelSettings need a theme: the project's default runtime theme is used when present,
    /// otherwise a minimal theme importing "unity-theme://default" is created next to it.
    /// </summary>
    public static class StoryOverlayPrefabCreator
    {
        public const string PanelSettingsPath = StoryContentSetBuilder.ResourcesFolder + "/PF_StoryOverlay_PanelSettings.asset";
        public const string PrefabPath = StoryContentSetBuilder.ResourcesFolder + "/StoryOverlay.prefab";
        public const string FallbackThemePath = StoryContentSetBuilder.ResourcesFolder + "/PF_StoryOverlay_Theme.tss";
        private const string DefaultRuntimeThemeName = "UnityDefaultRuntimeTheme";

        /// <summary>Shared project theme (R-08, docs/systems/ui.md, owner rendering-performance).</summary>
        public const string SharedThemePath = "Assets/_Project/UI/Theme/HollowBelowTheme.tss";

        /// <summary>
        /// Component that registers a UIDocument with the theme service (accessibility classes, UI scale). Added by type name:
        /// docs/systems/ui.md §2 makes it a public Inspector component, so Story needs no assembly reference to HollowBelow.UI.
        /// </summary>
        public const string ThemedDocumentTypeName = "HollowBelow.UI.ThemedDocument, HollowBelow.UI";

        /// <summary>Sorting order of the story panel: above the HUD, below menus (UI owner decides the others).</summary>
        public const float PanelSortingOrder = 50f;

        [MenuItem("Hollow Below/Story/Create Overlay Prefab", priority = 110)]
        private static void CreateFromMenu()
        {
            Create();
        }

        /// <summary>Creates/updates PanelSettings and prefab. Returns false if the prefab could not be saved.</summary>
        public static bool Create()
        {
            StoryContentSetBuilder.EnsureFolder(StoryContentSetBuilder.ResourcesFolder);

            PanelSettings panelSettings = AssetDatabase.LoadAssetAtPath<PanelSettings>(PanelSettingsPath);
            if (panelSettings == null)
            {
                panelSettings = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panelSettings, PanelSettingsPath);
            }

            ThemeStyleSheet shared = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(SharedThemePath);
            if (shared != null)
            {
                panelSettings.themeStyleSheet = shared;
            }
            else if (panelSettings.themeStyleSheet == null)
            {
                ThemeStyleSheet theme = FindOrCreateTheme();
                if (theme != null)
                {
                    panelSettings.themeStyleSheet = theme;
                }
                else
                {
                    Debug.LogWarning("[Story] No ThemeStyleSheet found or created. Assign a runtime theme to " + PanelSettingsPath +
                        " (Create > UI Toolkit > Default Runtime Theme File), otherwise text is not rendered.", panelSettings);
                }
            }

            panelSettings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panelSettings.referenceResolution = new Vector2Int(1920, 1080);
            panelSettings.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panelSettings.match = 0.5f;
            panelSettings.sortingOrder = PanelSortingOrder;
            EditorUtility.SetDirty(panelSettings);
            AssetDatabase.SaveAssetIfDirty(panelSettings);

            var root = new GameObject("StoryOverlay");
            bool success;
            try
            {
                var document = root.AddComponent<UIDocument>();
                document.panelSettings = panelSettings;
                var overlay = root.AddComponent<StoryOverlay>();
                root.AddComponent<TerminalView>();
                root.AddComponent<AudioAnalysisView>();
                root.AddComponent<EquipmentView>();
                Type themedDocument = Type.GetType(ThemedDocumentTypeName);
                if (themedDocument != null)
                {
                    root.AddComponent(themedDocument);
                }
                else
                {
                    Debug.LogWarning("[Story] " + ThemedDocumentTypeName + " not found: the overlay keeps its built-in colours " +
                        "(no high-contrast/colour-blind variants, no a11y.ui_scale).");
                }
                var serialized = new SerializedObject(overlay);
                SerializedProperty documentProperty = serialized.FindProperty("_document");
                if (documentProperty != null)
                {
                    documentProperty.objectReferenceValue = document;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                else
                {
                    Debug.LogWarning("[Story] StoryOverlay._document not found; the overlay falls back to GetComponent<UIDocument>().");
                }

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath, out success);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }

            if (success)
            {
                Debug.Log("[Story] Overlay prefab written to " + PrefabPath + ".", AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath));
            }
            else
            {
                Debug.LogError("[Story] Could not save the overlay prefab to " + PrefabPath + ".");
            }

            return success;
        }

        private static ThemeStyleSheet FindOrCreateTheme()
        {
            ThemeStyleSheet fallback = null;
            string[] guids = AssetDatabase.FindAssets("t:ThemeStyleSheet");
            for (int i = 0; i < guids.Length; i++)
            {
                string path = AssetDatabase.GUIDToAssetPath(guids[i]);
                var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(path);
                if (theme == null)
                {
                    continue;
                }

                if (string.Equals(Path.GetFileNameWithoutExtension(path), DefaultRuntimeThemeName, StringComparison.Ordinal))
                {
                    return theme;
                }

                if (fallback == null && path.StartsWith("Assets/", StringComparison.Ordinal))
                {
                    fallback = theme;
                }
            }

            if (fallback != null)
            {
                Debug.LogWarning("[Story] '" + DefaultRuntimeThemeName + "' not found; using theme " + AssetDatabase.GetAssetPath(fallback) + ".");
                return fallback;
            }

            // Same content as the file Unity generates for "Default Runtime Theme".
            File.WriteAllText(FallbackThemePath, "@import url(\"unity-theme://default\");\n");
            AssetDatabase.ImportAsset(FallbackThemePath, ImportAssetOptions.ForceSynchronousImport);
            ThemeStyleSheet created = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(FallbackThemePath);
            if (created != null)
            {
                Debug.Log("[Story] Created runtime theme " + FallbackThemePath + " (imports unity-theme://default).");
            }

            return created;
        }
    }
}
