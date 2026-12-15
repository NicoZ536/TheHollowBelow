using System.IO;
using HollowBelow.UI.Domain;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowBelow.UI.Editor
{
    /// <summary>
    /// R-08 generator (idempotent): writes HB_Tokens.uss from <see cref="UiThemeStylesheet"/> and creates/updates
    /// HB_PanelSettings.asset (theme HollowBelowTheme.tss, scale with screen size 1920×1080, match height).
    /// </summary>
    public static class UiThemeGenerator
    {
        public const string ThemeDir = "Assets/_Project/UI/Theme";

        [MenuItem("Hollow Below/UI/Generate Theme Assets", priority = 0)]
        public static void Generate()
        {
            string tokensPath = ThemeDir + "/HB_Tokens.uss";
            string generated = UiThemeStylesheet.BuildTokens();
            string existing = File.Exists(tokensPath) ? File.ReadAllText(tokensPath).Replace("\r\n", "\n") : null;
            if (existing != generated)
            {
                File.WriteAllText(tokensPath, generated);
                AssetDatabase.ImportAsset(tokensPath);
            }

            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemeDir + "/HollowBelowTheme.tss");
            if (theme == null) Debug.LogWarning("[HollowBelow.UI] HollowBelowTheme.tss not imported as ThemeStyleSheet.");

            string panelPath = ThemeDir + "/HB_PanelSettings.asset";
            var panel = AssetDatabase.LoadAssetAtPath<PanelSettings>(panelPath);
            if (panel == null)
            {
                panel = ScriptableObject.CreateInstance<PanelSettings>();
                AssetDatabase.CreateAsset(panel, panelPath);
            }
            panel.themeStyleSheet = theme;
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(UiThemeRules.ReferenceWidth, UiThemeRules.ReferenceHeight);
            panel.screenMatchMode = PanelScreenMatchMode.MatchWidthOrHeight;
            panel.match = UiThemeRules.MatchWidthOrHeight;
            panel.scale = 1f;
            EditorUtility.SetDirty(panel);
            AssetDatabase.SaveAssets();
            Debug.Log("[HollowBelow.UI] Theme assets generated: " + panelPath);
        }
    }
}
