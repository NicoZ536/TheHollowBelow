using HollowBelow.Audio.Domain;
using HollowBelow.Contracts.Ids;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Maps physics materials (PM_&lt;Surface&gt; → SurfaceIds, ARCHITECTURE §11.3) to acoustic transmission classes for occlusion.
    /// Quiet Room walls use PM_Shielded_Wall (surface.shielded_wall).
    /// </summary>
    internal static class SurfaceAcoustics
    {
        public static AcousticMaterialType FromPhysicsMaterialName(string materialName)
        {
            switch (SurfaceIds.FromPhysicsMaterialName(materialName))
            {
                case SurfaceIds.ShieldedWall: return AcousticMaterialType.ShieldedWall;
                case SurfaceIds.MetalGrate: return AcousticMaterialType.Air;
                case SurfaceIds.MetalSolid: return AcousticMaterialType.Metal;
                case SurfaceIds.Glass:
                case SurfaceIds.GlassDebris: return AcousticMaterialType.Glass;
                case SurfaceIds.Wood: return AcousticMaterialType.Wood;
                case SurfaceIds.Door: return AcousticMaterialType.Door;
                case SurfaceIds.Carpet:
                case SurfaceIds.Snow: return AcousticMaterialType.Fabric;
                case SurfaceIds.WaterShallow: return AcousticMaterialType.Water;
                case SurfaceIds.Drywall: return AcousticMaterialType.Drywall;
                case SurfaceIds.Salt: return AcousticMaterialType.Salt;
                default: return AcousticMaterialType.Concrete;
            }
        }
    }
}
