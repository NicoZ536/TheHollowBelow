using System;
using System.Collections.Generic;
using HollowBelow.World.Domain;
using HollowBelow.World.Spawning;
using HollowBelow.World.Streaming;
using HollowBelow.World.Triggers;
using UnityEditor;
using UnityEngine;

namespace HollowBelow.World.Editor
{
    /// <summary>
    /// Compares the open scenes with FacilityLayout.json: unknown/duplicate ids on RoomMarker, SpawnPoint,
    /// StoryTriggerVolume and ZoneSceneRoot, rooms/spawns/triggers of the open zones that have no scene object,
    /// and remaining blockout rooms. Run before every world PR (docs/systems/world.md §7.5).
    /// </summary>
    public static class LayoutSceneAudit
    {
        [MenuItem("Hollow Below/World/Audit Open Scenes Against Layout", priority = 130)]
        public static void AuditMenu()
        {
            List<string> problems = Audit(BlockoutSceneGenerator.LoadLayout(), out int blockoutRooms);
            foreach (string problem in problems)
            {
                Debug.LogWarning("[World audit] " + problem);
            }

            Debug.Log("[World audit] " + problems.Count + " problems, " + blockoutRooms + " rooms still blockout in the open scenes.");
        }

        public static List<string> Audit(FacilityLayout layout, out int blockoutRooms)
        {
            var problems = new List<string>();
            var zones = new HashSet<string>(StringComparer.Ordinal);
            foreach (ZoneSceneRoot root in UnityEngine.Object.FindObjectsByType<ZoneSceneRoot>(FindObjectsSortMode.None))
            {
                if (!layout.TryGetZone(root.ZoneId, out _))
                {
                    problems.Add(root.name + ": unknown zone id '" + root.ZoneId + "'");
                }

                zones.Add(root.ZoneId);
            }

            blockoutRooms = 0;
            var rooms = new HashSet<string>(StringComparer.Ordinal);
            foreach (RoomMarker marker in UnityEngine.Object.FindObjectsByType<RoomMarker>(FindObjectsSortMode.None))
            {
                if (!layout.TryGetRoom(marker.RoomId, out _))
                {
                    problems.Add(marker.name + ": unknown room id '" + marker.RoomId + "'");
                }
                else if (!rooms.Add(marker.RoomId))
                {
                    problems.Add("room '" + marker.RoomId + "' has more than one RoomMarker");
                }

                blockoutRooms += marker.IsBlockout ? 1 : 0;
            }

            var spawns = new HashSet<string>(StringComparer.Ordinal);
            foreach (SpawnPoint spawn in UnityEngine.Object.FindObjectsByType<SpawnPoint>(FindObjectsSortMode.None))
            {
                if (!spawns.Add(spawn.SpawnId))
                {
                    problems.Add("spawn '" + spawn.SpawnId + "' exists twice");
                }
            }

            var triggers = new HashSet<string>(StringComparer.Ordinal);
            foreach (StoryTriggerVolume trigger in UnityEngine.Object.FindObjectsByType<StoryTriggerVolume>(FindObjectsSortMode.None))
            {
                if (!triggers.Add(trigger.TriggerId))
                {
                    problems.Add("trigger '" + trigger.TriggerId + "' exists twice");
                }
            }

            foreach (RoomDefinition room in layout.Rooms)
            {
                if (zones.Contains(room.ZoneId) && !rooms.Contains(room.Id))
                {
                    problems.Add("room '" + room.Id + "' of an open zone has no RoomMarker");
                }
            }

            foreach (SpawnDefinition spawn in layout.Spawns)
            {
                if (layout.TryGetRoom(spawn.RoomId, out RoomDefinition room) && zones.Contains(room.ZoneId) && !spawns.Contains(spawn.Id))
                {
                    problems.Add("spawn '" + spawn.Id + "' is missing in the open scenes");
                }
            }

            foreach (TriggerDefinition trigger in layout.Triggers)
            {
                if (layout.TryGetRoom(trigger.RoomId, out RoomDefinition room) && zones.Contains(room.ZoneId) && !triggers.Contains(trigger.Id))
                {
                    problems.Add("trigger '" + trigger.Id + "' is missing in the open scenes");
                }
            }

            foreach (string id in spawns)
            {
                if (!ContainsSpawn(layout, id))
                {
                    problems.Add("spawn '" + id + "' is not defined in FacilityLayout.json");
                }
            }

            foreach (string id in triggers)
            {
                if (!ContainsTrigger(layout, id))
                {
                    problems.Add("trigger '" + id + "' is not defined in FacilityLayout.json");
                }
            }

            return problems;
        }

        private static bool ContainsSpawn(FacilityLayout layout, string id)
        {
            foreach (SpawnDefinition spawn in layout.Spawns)
            {
                if (spawn.Id == id)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool ContainsTrigger(FacilityLayout layout, string id)
        {
            foreach (TriggerDefinition trigger in layout.Triggers)
            {
                if (trigger.Id == id)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
