using System.IO;
using HollowBelow.UI.Domain;
using UnityEditor;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowBelow.UI.Editor
{
    /// <summary>
    /// R-08/R-06 generator (idempotent): writes HB_Tokens.uss from <see cref="UiThemeStylesheet"/>, the shell string table
    /// ui_shell.tsv from <see cref="UiShellStrings"/>, and creates/updates HB_PanelSettings.asset in Resources (theme
    /// HollowBelowTheme.tss, scale with screen size 1920×1080, match height) – the UI shell loads it at runtime.
    /// </summary>
    public static class UiThemeGenerator
    {
        public const string ThemeDir = "Assets/_Project/UI/Theme";
        public const string ResourcesDir = "Assets/_Project/UI/Resources/HollowBelowUI";
        public const string LocalizationDir = "Assets/_Project/UI/Localization";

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

            WriteIfChanged(LocalizationDir + "/ui_shell.tsv", UiShellStrings.BuildTsv());

            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(ThemeDir + "/HollowBelowTheme.tss");
            if (theme == null) Debug.LogWarning("[HollowBelow.UI] HollowBelowTheme.tss not imported as ThemeStyleSheet.");

            Directory.CreateDirectory(ResourcesDir);
            AssetDatabase.Refresh();
            string panelPath = ResourcesDir + "/HB_PanelSettings.asset";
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

        static void WriteIfChanged(string path, string content)
        {
            string existing = File.Exists(path) ? File.ReadAllText(path).Replace("\r\n", "\n") : null;
            if (existing == content) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, content);
            AssetDatabase.ImportAsset(path);
        }
    }
}
