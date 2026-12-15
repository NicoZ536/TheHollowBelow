using UnityEngine;

namespace HollowBelow.Contracts.World
{
    public enum ZoneState
    {
        Unloaded = 0,
        Loading = 1,

        /// <summary>Loaded but objects may still be inactive (preloaded neighbour).</summary>
        Loaded = 2,
        Active = 3,
        Unloading = 4
    }

    /// <summary>
    /// Additive-scene level streaming. Zone ids: category "zone", e.g. "zone.z2_medical".
    /// Implemented by world-environment. Automatic streaming via trigger volumes; explicit requests come from the session flow.
    /// </summary>
    public interface ILevelStreamingService
    {
        /// <summary>Zone the player currently is in (empty before the first zone activates).</summary>
        string ActiveZoneId { get; }

        ZoneState GetZoneState(string zoneId);

        /// <summary>Loads the zone (and its configured neighbours) and makes it active. Completion: <see cref="ZoneStateChanged"/> with Active.</summary>
        void RequestActivateZone(string zoneId);

        /// <summary>True while any load/unload operation is running.</summary>
        bool IsBusy { get; }
    }

    public readonly struct ZoneStateChanged
    {
        public ZoneStateChanged(string zoneId, ZoneState state)
        {
            ZoneId = zoneId ?? string.Empty;
            State = state;
        }

        public string ZoneId { get; }

        public ZoneState State { get; }
    }

    /// <summary>Named spawn/teleport points ("spawn.z1_entrance"). Implemented by world-environment.</summary>
    public interface ISpawnPointRegistry
    {
        bool TryGetSpawnPoint(string spawnId, out Vector3 position, out Quaternion rotation);
    }

    /// <summary>Facility power grids ("grid.z4_main"). Doors, lights and machinery query/subscribe. Implemented by world-environment.</summary>
    public interface IPowerGridService
    {
        bool IsPowered(string gridId);

        void SetPowered(string gridId, bool powered);
    }

    public readonly struct PowerStateChanged
    {
        public PowerStateChanged(string gridId, bool powered)
        {
            GridId = gridId ?? string.Empty;
            Powered = powered;
        }

        public string GridId { get; }

        public bool Powered { get; }
    }

    /// <summary>
    /// Published by world-environment when the audio listener (player camera) enters a different acoustic zone volume.
    /// Ids: category "audiozone", e.g. "audiozone.z2_canteen". story-audio maps ids to reverb preset, room tone and
    /// ambience layers (docs/systems/audio.md); world-environment documents every placed id in docs/systems/world.md.
    /// </summary>
    public readonly struct AudioZoneChanged
    {
        public AudioZoneChanged(string previousAudioZoneId, string audioZoneId)
        {
            PreviousAudioZoneId = previousAudioZoneId ?? string.Empty;
            AudioZoneId = audioZoneId ?? string.Empty;
        }

        public string PreviousAudioZoneId { get; }

        public string AudioZoneId { get; }
    }
}
