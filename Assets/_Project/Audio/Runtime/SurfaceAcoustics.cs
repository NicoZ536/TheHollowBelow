using HollowBelow.Audio.Domain;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Maps physics materials (PM_&lt;Surface&gt;, ARCHITECTURE §11.3) to acoustic transmission classes for occlusion.
    /// "PM_Shielded" marks Quiet Room walls (world-environment, see docs/systems/audio.md §4.2).
    /// </summary>
    internal static class SurfaceAcoustics
    {
        public static AcousticMaterialType FromPhysicsMaterialName(string name)
        {
            if (string.IsNullOrEmpty(name)) return AcousticMaterialType.Concrete;
            string n = name.ToLowerInvariant();
            if (n.Contains("shield")) return AcousticMaterialType.ShieldedWall;
            if (n.Contains("metal_grate")) return AcousticMaterialType.Air;
            if (n.Contains("metal")) return AcousticMaterialType.Metal;
            if (n.Contains("glass")) return AcousticMaterialType.Glass;
            if (n.Contains("wood")) return AcousticMaterialType.Wood;
            if (n.Contains("door")) return AcousticMaterialType.Door;
            if (n.Contains("carpet") || n.Contains("snow") || n.Contains("fabric")) return AcousticMaterialType.Fabric;
            if (n.Contains("water")) return AcousticMaterialType.Water;
            if (n.Contains("drywall") || n.Contains("plaster")) return AcousticMaterialType.Drywall;
            if (n.Contains("salt")) return AcousticMaterialType.Salt;
            return AcousticMaterialType.Concrete;
        }
    }
}
