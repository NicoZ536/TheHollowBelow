using System.Collections.Generic;
using HollowBelow.Contracts.Ids;
using UnityEditor;
using UnityEngine;

namespace HollowBelow.World.Editor
{
    /// <summary>
    /// Creates one physics material "PM_&lt;Surface&gt;" per <see cref="SurfaceIds"/> entry (W-09) in Environment/Physics.
    /// The name is what <see cref="SurfaceIds.FromPhysicsMaterialName"/> maps back to the surface id (footsteps, occlusion).
    /// Idempotent: existing assets (and their GUIDs) are kept; only missing ones are created.
    /// </summary>
    public static class PhysicsMaterialLibrary
    {
        public const string Folder = "Assets/_Project/Environment/Physics";

        private static readonly Dictionary<string, (float dynamicFriction, float staticFriction)> Friction =
            new Dictionary<string, (float, float)>
            {
                { SurfaceIds.Tile, (0.5f, 0.55f) },
                { SurfaceIds.MetalGrate, (0.55f, 0.6f) },
                { SurfaceIds.WaterShallow, (0.35f, 0.4f) },
                { SurfaceIds.Snow, (0.3f, 0.35f) },
                { SurfaceIds.Salt, (0.65f, 0.7f) },
                { SurfaceIds.Glass, (0.3f, 0.35f) },
                { SurfaceIds.Carpet, (0.8f, 0.85f) },
            };

        /// <summary>"surface.metal_grate" → "PM_Metal_Grate".</summary>
        public static string AssetName(string surfaceId)
        {
            string name = surfaceId.Substring(surfaceId.IndexOf('.') + 1);
            string[] parts = name.Split('_');
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] = parts[i].Length == 0 ? parts[i] : char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
            }

            return "PM_" + string.Join("_", parts);
        }

        [MenuItem("Hollow Below/World/Create Surface Physics Materials", priority = 105)]
        public static void CreateAllMenu()
        {
            int created = CreateAll();
            Debug.Log("[World] Surface physics materials: " + created + " created, " + (SurfaceIds.All.Count - created) + " already present in " + Folder + ".");
        }

        public static int CreateAll()
        {
            BlockoutSceneGenerator.EnsureFolderPublic(Folder);
            int created = 0;
            foreach (string surface in SurfaceIds.All)
            {
                string path = Folder + "/" + AssetName(surface) + ".physicMaterial";
                if (AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path) != null)
                {
                    continue;
                }

                (float dynamicFriction, float staticFriction) f = Friction.TryGetValue(surface, out var value) ? value : (0.6f, 0.65f);
                var material = new PhysicsMaterial(AssetName(surface))
                {
                    dynamicFriction = f.dynamicFriction,
                    staticFriction = f.staticFriction,
                    bounciness = 0f
                };
                AssetDatabase.CreateAsset(material, path);
                created++;
            }

            AssetDatabase.SaveAssets();
            return created;
        }

        /// <summary>Loads the PM_ asset of a surface id (creates the library first if needed). Null for unknown ids.</summary>
        public static PhysicsMaterial Get(string surfaceId)
        {
            string path = Folder + "/" + AssetName(surfaceId) + ".physicMaterial";
            PhysicsMaterial material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (material == null)
            {
                CreateAll();
                material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            }

            return material;
        }
    }
}
