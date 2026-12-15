using System.Collections.Generic;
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

    /// <summary>
    /// Published by world-environment when the player enters a different room of the facility layout (ADR-030).
    /// Room ids come from FacilityLayout.json (category "room", e.g. "room.z3_quiet_room_2"). Consumers: story-audio
    /// (room-specific narration/ambience details), gameplay-ai (stress model), QA (debug overlay).
    /// Acoustic presets stay on <see cref="AudioZoneChanged"/> (several rooms can share one acoustic zone).
    /// </summary>
    public readonly struct PlayerRoomChanged
    {
        public PlayerRoomChanged(string previousRoomId, string roomId, string zoneId)
        {
            PreviousRoomId = previousRoomId ?? string.Empty;
            RoomId = roomId ?? string.Empty;
            ZoneId = zoneId ?? string.Empty;
        }

        public string PreviousRoomId { get; }

        public string RoomId { get; }

        public string ZoneId { get; }
    }

    /// <summary>
    /// Read access to the single facility layout source (FacilityLayout.json, owner world-environment, ADR-030).
    /// Door/connection lock requirements are defined only there; gameplay-ai door components read them instead of
    /// duplicating lock data. Returned lists are owned by the layout (do not modify, do not cache across zone reloads).
    /// </summary>
    public interface IWorldLayoutQuery
    {
        /// <summary>Lock requirements of a connection (door, hatch, lift). False if the connection id is unknown.
        /// Empty lists mean "no requirement of that kind".</summary>
        bool TryGetLock(string connectionId, out IReadOnlyList<string> requiredItemIds, out IReadOnlyList<string> requiredFlagIds, out IReadOnlyList<string> requiredGridIds);

        /// <summary>Room and zone containing a world position. False outside every room volume.</summary>
        bool TryGetRoomAt(Vector3 position, out string roomId, out string zoneId);
    }

    /// <summary>Enemy placement authored in the facility layout (owner world-environment).</summary>
    public readonly struct EnemySpawnMarker
    {
        public EnemySpawnMarker(string markerId, string archetypeId, string zoneId, Vector3 position, Quaternion rotation, string patrolRouteId)
        {
            MarkerId = markerId ?? string.Empty;
            ArchetypeId = archetypeId ?? string.Empty;
            ZoneId = zoneId ?? string.Empty;
            Position = position;
            Rotation = rotation;
            PatrolRouteId = patrolRouteId ?? string.Empty;
        }

        /// <summary>"spawn.&lt;zone&gt;_&lt;archetype&gt;_&lt;n&gt;", e.g. "spawn.z2_listener_1" (scheme already used in FacilityLayout.json).</summary>
        public string MarkerId { get; }

        /// <summary><c>Contracts.Ids.EnemyIds</c> value.</summary>
        public string ArchetypeId { get; }

        public string ZoneId { get; }

        public Vector3 Position { get; }

        public Quaternion Rotation { get; }

        /// <summary>Optional patrol route ("route.&lt;zone&gt;_&lt;name&gt;"), empty for stationary/hunting spawns.</summary>
        public string PatrolRouteId { get; }
    }

    /// <summary>
    /// Enemy spawn markers and patrol routes from FacilityLayout.json (world-environment). gameplay-ai spawns enemies
    /// when a zone becomes active (ZoneStateChanged) and decides activation/budget (max. 4 active enemies).
    /// Methods fill caller-provided lists (no allocation); they return the number of entries added.
    /// </summary>
    public interface IEnemySpawnMarkers
    {
        int GetMarkers(string zoneId, List<EnemySpawnMarker> results);

        /// <summary>Appends the waypoints of a patrol route in walking order; 0 if unknown.</summary>
        int GetPatrolRoute(string patrolRouteId, List<Vector3> results);
    }
}
