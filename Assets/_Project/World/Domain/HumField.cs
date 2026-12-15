using System;
using System.Collections.Generic;

namespace HollowBelow.World.Domain
{
    /// <summary>
    /// Axis-aligned field volume: inside it the Hum has <see cref="Presence"/>; outside it the presence decays linearly to 0
    /// over <see cref="FalloffMeters"/> (the "Abklingkante", so the field leaks a little through walls and doors).
    /// Quiet volumes are shielded: inside them the field is exactly 0, whatever other volumes say.
    /// </summary>
    public readonly struct HumVolume
    {
        public HumVolume(string id, float x0, float y0, float z0, float x1, float y1, float z1, float presence, float falloffMeters, bool isQuiet)
        {
            Id = id ?? string.Empty;
            X0 = Math.Min(x0, x1);
            Y0 = Math.Min(y0, y1);
            Z0 = Math.Min(z0, z1);
            X1 = Math.Max(x0, x1);
            Y1 = Math.Max(y0, y1);
            Z1 = Math.Max(z0, z1);
            Presence = presence < 0f ? 0f : (presence > 1f ? 1f : presence);
            FalloffMeters = falloffMeters < 0f ? 0f : falloffMeters;
            IsQuiet = isQuiet;
        }

        public string Id { get; }

        public float X0 { get; }

        public float Y0 { get; }

        public float Z0 { get; }

        public float X1 { get; }

        public float Y1 { get; }

        public float Z1 { get; }

        public float Presence { get; }

        public float FalloffMeters { get; }

        public bool IsQuiet { get; }

        public bool Contains(float x, float y, float z) => x >= X0 && x <= X1 && y >= Y0 && y <= Y1 && z >= Z0 && z <= Z1;

        /// <summary>Euclidean distance from the point to the box (0 inside).</summary>
        public float Distance(float x, float y, float z)
        {
            float dx = x < X0 ? X0 - x : (x > X1 ? x - X1 : 0f);
            float dy = y < Y0 ? Y0 - y : (y > Y1 ? y - Y1 : 0f);
            float dz = z < Z0 ? Z0 - z : (z > Z1 ? z - Z1 : 0f);
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }

    /// <summary>
    /// The 40 Hz entrainment field ("the Hum", STORY_BIBLE §3.3) as engine-free data: presence volumes derived from the
    /// facility layout (zone default or room override) plus Quiet Room volumes (presence 0), times a global intensity.
    /// Queries iterate a fixed array (no allocation) and may run every frame; ~80 volumes cost well under 0.01 ms.
    /// </summary>
    public sealed class HumField
    {
        /// <summary>Default decay distance outside a volume (meters). Walls are ~0.4 m, so the field fades within the next room.</summary>
        public const float DefaultFalloffMeters = 3f;

        private readonly List<HumVolume> _volumes = new List<HumVolume>();
        private HumVolume[] _snapshot = Array.Empty<HumVolume>();
        private float _globalIntensity = 1f;

        public float GlobalIntensity01 => _globalIntensity;

        public int VolumeCount => _snapshot.Length;

        /// <summary>Builds one volume per room (floor .. ceiling). Rooms with presence 0 that are not Quiet Rooms add no volume.</summary>
        public static HumField FromLayout(FacilityLayout layout, float falloffMeters = DefaultFalloffMeters)
        {
            if (layout == null)
            {
                throw new ArgumentNullException(nameof(layout));
            }

            var field = new HumField();
            foreach (RoomDefinition room in layout.Rooms)
            {
                float presence = layout.GetRoomHumPresence(room);
                if (presence <= 0f && !room.IsQuietRoom)
                {
                    continue;
                }

                RectXZ r = room.Rect;
                field.Add(new HumVolume(room.Id, r.X0, room.Floor, r.Z0, r.X1, room.Ceiling, r.Z1, presence, falloffMeters, room.IsQuietRoom));
            }

            return field;
        }

        /// <summary>Adds a volume (e.g. a scene-placed array emitter or an extra Quiet Room). Allocates; not for per-frame use.</summary>
        public void Add(HumVolume volume)
        {
            _volumes.Add(volume);
            _snapshot = _volumes.ToArray();
        }

        public bool Remove(string volumeId)
        {
            int index = _volumes.FindIndex(v => string.Equals(v.Id, volumeId, StringComparison.Ordinal));
            if (index < 0)
            {
                return false;
            }

            _volumes.RemoveAt(index);
            _snapshot = _volumes.ToArray();
            return true;
        }

        /// <summary>Sets the facility-wide multiplier, clamped to 0..1. Returns true if the value changed.</summary>
        public bool SetGlobalIntensity(float intensity01)
        {
            float clamped = float.IsNaN(intensity01) ? 0f : (intensity01 < 0f ? 0f : (intensity01 > 1f ? 1f : intensity01));
            if (Math.Abs(clamped - _globalIntensity) < 1e-6f)
            {
                return false;
            }

            _globalIntensity = clamped;
            return true;
        }

        public bool IsQuietRoom(float x, float y, float z)
        {
            HumVolume[] volumes = _snapshot;
            for (int i = 0; i < volumes.Length; i++)
            {
                if (volumes[i].IsQuiet && volumes[i].Contains(x, y, z))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Presence 0..1 including the global intensity. 0 inside Quiet Rooms.</summary>
        public float GetPresence(float x, float y, float z) => GetRawPresence(x, y, z) * _globalIntensity;

        /// <summary>Presence before the global intensity (for tools and tests).</summary>
        public float GetRawPresence(float x, float y, float z)
        {
            HumVolume[] volumes = _snapshot;
            float best = 0f;
            for (int i = 0; i < volumes.Length; i++)
            {
                HumVolume v = volumes[i];
                if (v.IsQuiet)
                {
                    if (v.Contains(x, y, z))
                    {
                        return 0f;
                    }

                    continue;
                }

                float distance = v.Distance(x, y, z);
                float weight;
                if (distance <= 0f)
                {
                    weight = 1f;
                }
                else if (v.FalloffMeters <= 0f || distance >= v.FalloffMeters)
                {
                    continue;
                }
                else
                {
                    weight = 1f - distance / v.FalloffMeters;
                }

                float value = v.Presence * weight;
                if (value > best)
                {
                    best = value;
                }
            }

            return best;
        }
    }
}
