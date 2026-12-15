using System;
using System.Collections.Generic;
using HollowBelow.Contracts.World;
using HollowBelow.World.Domain;
using UnityEngine;

namespace HollowBelow.World.Bootstrap
{
    /// <summary>
    /// <see cref="IWorldLayoutQuery"/> (ADR-030): read access to FacilityLayout.json for other sessions (door locks for
    /// gameplay-ai, room lookup). Allocation-free; returned lists belong to the layout.
    /// </summary>
    public sealed class WorldLayoutQuery : IWorldLayoutQuery
    {
        private readonly FacilityLayout _layout;

        public WorldLayoutQuery(FacilityLayout layout)
        {
            _layout = layout ?? throw new ArgumentNullException(nameof(layout));
        }

        public bool TryGetLock(string connectionId, out IReadOnlyList<string> requiredItemIds, out IReadOnlyList<string> requiredFlagIds, out IReadOnlyList<string> requiredGridIds)
        {
            if (!_layout.TryGetConnection(connectionId, out ConnectionDefinition connection))
            {
                requiredItemIds = Array.Empty<string>();
                requiredFlagIds = Array.Empty<string>();
                requiredGridIds = Array.Empty<string>();
                return false;
            }

            requiredItemIds = connection.Requirement.Items;
            requiredFlagIds = connection.Requirement.Flags;
            requiredGridIds = connection.Requirement.Power;
            return true;
        }

        public bool TryGetRoomAt(Vector3 position, out string roomId, out string zoneId)
        {
            if (_layout.TryFindRoomAt(position.x, position.y, position.z, out RoomDefinition room))
            {
                roomId = room.Id;
                zoneId = room.ZoneId;
                return true;
            }

            roomId = string.Empty;
            zoneId = string.Empty;
            return false;
        }
    }
}
