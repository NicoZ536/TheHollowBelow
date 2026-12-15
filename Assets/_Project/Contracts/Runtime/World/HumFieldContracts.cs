using UnityEngine;

namespace HollowBelow.Contracts.World
{
    /// <summary>
    /// The facility's 40 Hz entrainment field ("the Hum") and its shielded Quiet Rooms.
    /// Implemented by world-environment from placed field/Quiet-Room volumes. Consumers: gameplay-ai (coupling),
    /// story-audio (Hum sound layer), qa (tests). Queries are cheap (no allocation) and may be called every frame.
    /// </summary>
    public interface IHumField
    {
        /// <summary>Hum presence 0..1 at a world position, already multiplied by <see cref="GlobalIntensity01"/>. 0 inside Quiet Rooms.</summary>
        float GetPresence(Vector3 position);

        /// <summary>True inside a shielded Quiet Room (safe room, coupling decays, save point).</summary>
        bool IsQuietRoom(Vector3 position);

        /// <summary>Facility-wide multiplier (e.g. 0 after the Hum is cut in an ending).</summary>
        float GlobalIntensity01 { get; }

        /// <summary>Called by story-audio events (Long Tone, endings). Clamped to 0..1; publishes <see cref="HumIntensityChanged"/>.</summary>
        void SetGlobalIntensity(float intensity01);
    }

    public readonly struct HumIntensityChanged
    {
        public HumIntensityChanged(float intensity01)
        {
            Intensity01 = intensity01;
        }

        public float Intensity01 { get; }
    }
}
