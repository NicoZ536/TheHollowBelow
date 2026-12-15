using UnityEditor;
using UnityEngine;

namespace HollowBelow.Rendering.Editor
{
    /// <summary>
    /// Project texture policy ("avoid unnecessarily high texture resolutions"):
    /// <list type="bullet">
    /// <item>mip streaming on for all 3D textures (the runtime budget then decides residency),</item>
    /// <item>maximum size 2048 by default, 1024 for props/debris/decals, 4096 only for files tagged <c>_Hero</c>,</item>
    /// <item>normal maps (<c>_N</c>, <c>_Normal</c>) imported as normal maps; mask maps (<c>_Mask</c>, <c>_MaskMap</c>, <c>_ORM</c>) linear,</item>
    /// <item>high-quality BC7 compression for colour/mask maps on desktop.</item>
    /// </list>
    /// Applies under <see cref="PolicyRoot"/> only, never to sprites/UI, and sets type defaults
    /// only on first import so deliberate per-texture overrides are kept (the size cap always applies).
    /// </summary>
    public sealed class TextureImportPolicy : AssetPostprocessor
    {
        public const string PolicyRoot = "Assets/HollowBelow/";
        const int DefaultMax = 2048, PropMax = 1024, HeroMax = 4096;

        public override int GetPostprocessOrder() => 100;

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(PolicyRoot)) return;
            if (assetPath.Contains("/UI/") || assetPath.Contains("/Editor/") || assetPath.Contains("/Generated/")) return;
            var importer = (TextureImporter)assetImporter;
            if (importer.textureType == TextureImporterType.Sprite || importer.textureType == TextureImporterType.GUI ||
                importer.textureType == TextureImporterType.Cursor || importer.textureType == TextureImporterType.Lightmap ||
                importer.textureType == TextureImporterType.Cookie)
                return;

            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            string lower = file.ToLowerInvariant();
            bool isNormal = lower.EndsWith("_n") || lower.EndsWith("_normal") || lower.EndsWith("_nrm");
            bool isMask = lower.EndsWith("_mask") || lower.EndsWith("_maskmap") || lower.EndsWith("_orm");
            bool hero = lower.Contains("_hero");
            bool prop = assetPath.Contains("/Props/") || assetPath.Contains("/Debris/") || assetPath.Contains("/Decals/");

            if (importer.importSettingsMissing)
            {
                if (isNormal) importer.textureType = TextureImporterType.NormalMap;
                if (isMask) importer.sRGBTexture = false;
                importer.mipmapEnabled = true;
                importer.anisoLevel = 4; // runtime anisotropic limits are applied globally per profile
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
            }

            importer.streamingMipmaps = true;
            int cap = hero ? HeroMax : prop ? PropMax : DefaultMax;
            if (importer.maxTextureSize > cap)
            {
                importer.maxTextureSize = cap;
                Debug.Log("[HollowBelow.Rendering] Texture size capped to " + cap + ": " + assetPath);
            }
        }
    }
}
