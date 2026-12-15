namespace HollowBelow.World
{
    /// <summary>Log channel of the world-environment systems.</summary>
    public static class WorldLog
    {
        public const string Channel = "World";
    }

    /// <summary>
    /// Published by the level streaming service when the player moves into another room of the facility layout.
    /// Consumers: ambience/reverb (story-audio), stress model (gameplay-ai), debug overlay (qa-integration).
    /// Proposed for HollowBelow.Contracts.World (docs/systems/world.md §6.6); lives here until lead-architecture adopts it.
    /// </summary>
    public readonly struct PlayerRoomChanged
    {
        public PlayerRoomChanged(string previousRoomId, string roomId, string zoneId)
        {
            PreviousRoomId = previousRoomId ?? string.Empty;
            RoomId = roomId ?? string.Empty;
            ZoneId = zoneId ?? string.Empty;
        }

        /// <summary>Empty on the first detection or when coming from outside all rooms.</summary>
        public string PreviousRoomId { get; }

        /// <summary>Empty when the player left all rooms (should only happen during teleports or noclip).</summary>
        public string RoomId { get; }

        public string ZoneId { get; }
    }
}
