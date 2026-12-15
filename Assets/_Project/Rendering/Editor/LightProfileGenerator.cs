using System.IO;
using HollowBelow.Rendering.Domain;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HollowBelow.Rendering.Editor
{
    /// <summary>
    /// Generates the LightProfile prefabs from <see cref="LightFixtureCatalog"/> (docs/systems/rendering.md §5 Lichtrichtlinien).
    /// Idempotent: existing prefabs are rebuilt in place, so their GUIDs (and every placed instance) survive.
    /// Prefab layout: root (mount point) → child "Light" with Light + ManagedLight (or HeroLight) + optional VolumetricLight /
    /// VolumetricBeam. Ceiling and desk fixtures point down; all others along +Z of the root.
    /// </summary>
    public static class LightProfileGenerator
    {
        public const string Folder = "Assets/_Project/Rendering/Prefabs/LightProfiles";

        [MenuItem("Hollow Below/Rendering/Generate LightProfile Prefabs", priority = 20)]
        public static void GenerateAll()
        {
            EnsureFolder(Folder);
            int count = 0;
            foreach (var spec in LightFixtureCatalog.All)
            {
                Generate(spec);
                count++;
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[HollowBelow.Rendering] " + count + " LightProfile prefabs generated in " + Folder);
        }

        static void Generate(LightFixtureSpec spec)
        {
            string path = Folder + "/" + spec.PrefabName + ".prefab";
            var root = new GameObject(spec.PrefabName);
            try
            {
                var lightGo = new GameObject("Light");
                lightGo.transform.SetParent(root.transform, false);
                if (spec.pointsDown) lightGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

                var light = lightGo.AddComponent<Light>();
                light.type = spec.shape == FixtureShape.Point ? LightType.Point : LightType.Spot;
                light.range = spec.range;
                if (light.type == LightType.Spot)
                {
                    light.spotAngle = spec.outerAngle;
                    light.innerSpotAngle = spec.outerAngle * spec.innerFraction;
                }
                light.useColorTemperature = true;
                light.colorTemperature = spec.colorTemperature;
                light.color = Color.white;
                light.intensity = spec.intensity;
                light.lightmapBakeType = LightmapBakeType.Realtime;
                light.shadows = spec.shadows == ShadowPolicy.Never ? LightShadows.None : LightShadows.Soft;
                light.shadowNearPlane = spec.shadowNearPlane;
                light.shadowBias = 0.05f;
                light.shadowNormalBias = 0.4f;

                var urp = light.GetUniversalAdditionalLightData();
                // Shadow tile tier: hero → High (profile heroShadowResolution), others → Medium (additionalLightShadowResolution).
                // The setter is internal in URP 17, so the serialized field is written.
                var so = new SerializedObject(urp);
                var tier = so.FindProperty("m_AdditionalLightsShadowResolutionTier");
                if (tier != null)
                {
                    tier.intValue = spec.shadows == ShadowPolicy.Always
                        ? UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierHigh
                        : UniversalAdditionalLightData.AdditionalLightsShadowResolutionTierMedium;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                if (spec.kind == LightFixtureKind.Flashlight)
                {
                    lightGo.AddComponent<HeroLight>();
                }
                else
                {
                    var managed = lightGo.AddComponent<ManagedLight>();
                    managed.priority = spec.priority;
                    managed.allowCulling = spec.allowCulling;
                    managed.allowShadows = spec.shadows != ShadowPolicy.Never;
                }

                if (spec.volumetric > 0f)
                {
                    var vol = lightGo.AddComponent<VolumetricLight>();
                    vol.intensityMultiplier = spec.volumetric;
                }
                if (spec.beam) lightGo.AddComponent<VolumetricBeam>();

                // Replace contents in place: keeps the prefab GUID and all scene instances.
                PrefabUtility.SaveAsPrefabAsset(root, path, out bool success);
                if (!success) Debug.LogError("[HollowBelow.Rendering] Could not save " + path);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            string parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent)) EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
