using UnityEditor;
using UnityEngine;

namespace HollowBelow.Rendering.Editor
{
    /// <summary>Material inspector for HollowBelow/WeatheredLit: default property drawing + automatic keyword maintenance.</summary>
    public sealed class WeatheredLitGUI : ShaderGUI
    {
        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            EditorGUI.BeginChangeCheck();
            base.OnGUI(materialEditor, properties);
            if (EditorGUI.EndChangeCheck())
                UpdateAll(materialEditor);

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Mask Map: R Metallic, G Occlusion, B Weathering (cavities/edges where dirt, rust and moisture collect), A Smoothness.\n" +
                "Global wetness, water line and puddles come from the level's WeatheringController.",
                MessageType.Info);
        }

        public override void AssignNewShaderToMaterial(Material material, Shader oldShader, Shader newShader)
        {
            base.AssignNewShaderToMaterial(material, oldShader, newShader);
            WeatheredLitMaterial.UpdateKeywords(material);
        }

        public override void ValidateMaterial(Material material) => WeatheredLitMaterial.UpdateKeywords(material);

        static void UpdateAll(MaterialEditor editor)
        {
            foreach (var t in editor.targets)
                if (t is Material m) WeatheredLitMaterial.UpdateKeywords(m);
        }
    }
}
