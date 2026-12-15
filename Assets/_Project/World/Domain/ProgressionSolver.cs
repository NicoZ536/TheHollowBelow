using System;
using System.Collections.Generic;

namespace HollowBelow.World.Domain
{
    /// <summary>One step of a solved playthrough: the player reached a room and received its grants.</summary>
    public readonly struct ProgressionStep
    {
        public ProgressionStep(int wave, string roomId, IReadOnlyList<string> acquired)
        {
            Wave = wave;
            RoomId = roomId;
            Acquired = acquired;
        }

        /// <summary>Fix-point iteration in which the grant became available (0 = reachable from the start).</summary>
        public int Wave { get; }

        public string RoomId { get; }

        /// <summary>Items, flags and power grids received in this room.</summary>
        public IReadOnlyList<string> Acquired { get; }

        public override string ToString() => "wave " + Wave + ": " + RoomId + " -> " + string.Join(", ", Acquired);
    }

    public sealed class ProgressionResult
    {
        internal ProgressionResult(
            HashSet<string> reachableRooms,
            HashSet<string> ownedItems,
            HashSet<string> setFlags,
            HashSet<string> poweredGrids,
            List<ProgressionStep> steps,
            bool goalReached)
        {
            ReachableRooms = reachableRooms;
            Items = ownedItems;
            Flags = setFlags;
            PoweredGrids = poweredGrids;
            Steps = steps;
            GoalReached = goalReached;
        }

        public IReadOnlyCollection<string> ReachableRooms { get; }

        public IReadOnlyCollection<string> Items { get; }

        public IReadOnlyCollection<string> Flags { get; }

        public IReadOnlyCollection<string> PoweredGrids { get; }

        /// <summary>Order in which grants become available. Documents the intended critical path.</summary>
        public IReadOnlyList<ProgressionStep> Steps { get; }

        public bool GoalReached { get; }

        public bool IsReachable(string roomId) => ((HashSet<string>)ReachableRooms).Contains(roomId);

        public bool HasItem(string itemId) => ((HashSet<string>)Items).Contains(itemId);

        public bool HasFlag(string flagId) => ((HashSet<string>)Flags).Contains(flagId);

        public bool IsPowered(string gridId) => ((HashSet<string>)PoweredGrids).Contains(gridId);
    }

    /// <summary>
    /// Simulates a full playthrough over the layout graph: expands reachable rooms, collects grants, unlocks connections,
    /// repeats until nothing changes. Detects soft-locks (goal unreachable, rooms never reachable, keys behind their own lock).
    /// Deterministic: rooms and connections are processed in file order.
    /// Limitation: assumes grants can always be collected once a room is reachable (no consumable keys, no timed doors).
    /// </summary>
    public static class ProgressionSolver
    {
        public static ProgressionResult Solve(FacilityLayout layout)
        {
            if (layout == null)
            {
                throw new ArgumentNullException(nameof(layout));
            }

            var state = new State();
            foreach (PowerGridDefinition grid in layout.PowerGrids)
            {
                if (grid.InitiallyPowered)
                {
                    state.Power.Add(grid.Id);
                }
            }

            var reachable = new HashSet<string>(StringComparer.Ordinal);
            var granted = new HashSet<string>(StringComparer.Ordinal);
            var traversed = new HashSet<string>(StringComparer.Ordinal);
            var steps = new List<ProgressionStep>();

            if (!layout.TryGetRoom(layout.StartRoomId, out _))
            {
                return new ProgressionResult(reachable, state.Items, state.Flags, state.Power, steps, false);
            }

            int wave = 0;
            bool changed = true;
            while (changed)
            {
                changed = Expand(layout, layout.StartRoomId, state, reachable, traversed);

                // Collect grants of every reachable room whose precondition holds.
                foreach (RoomDefinition room in layout.Rooms)
                {
                    if (!reachable.Contains(room.Id) || granted.Contains(room.Id) || room.Grants.IsEmpty)
                    {
                        continue;
                    }

                    if (!room.Grants.Requires.IsSatisfiedBy(state))
                    {
                        continue;
                    }

                    granted.Add(room.Id);
                    var acquired = new List<string>();
                    AddAll(room.Grants.Items, state.Items, acquired);
                    AddAll(room.Grants.Flags, state.Flags, acquired);
                    AddAll(room.Grants.Power, state.Power, acquired);
                    steps.Add(new ProgressionStep(wave, room.Id, acquired));
                    changed = true;
                }

                wave++;
            }

            bool goal = reachable.Contains(layout.GoalRoomId);
            return new ProgressionResult(reachable, state.Items, state.Flags, state.Power, steps, goal);
        }

        /// <summary>True if <paramref name="connection"/> can be traversed from <paramref name="fromRoom"/> right now.</summary>
        public static bool CanTraverse(ConnectionDefinition connection, string fromRoom, IProgressState state, ICollection<string> traversedForward)
        {
            bool forward = string.Equals(fromRoom, connection.RoomA, StringComparison.Ordinal);
            if (forward)
            {
                return connection.Requirement.IsSatisfiedBy(state);
            }

            switch (connection.Reverse)
            {
                case ReverseRule.Same:
                    return connection.Requirement.IsSatisfiedBy(state);
                case ReverseRule.Never:
                    return false;
                case ReverseRule.AfterTraverse:
                    return traversedForward != null && traversedForward.Contains(connection.Id);
                case ReverseRule.Custom:
                    return connection.ReverseRequirement.IsSatisfiedBy(state);
                default:
                    return false;
            }
        }

        private static bool Expand(FacilityLayout layout, string start, State state, HashSet<string> reachable, HashSet<string> traversed)
        {
            bool changed = reachable.Add(start);
            var queue = new Queue<string>(reachable);
            var visitedThisPass = new HashSet<string>(reachable, StringComparer.Ordinal);

            while (queue.Count > 0)
            {
                string roomId = queue.Dequeue();
                IReadOnlyList<ConnectionDefinition> connections = layout.GetConnections(roomId);
                for (int i = 0; i < connections.Count; i++)
                {
                    ConnectionDefinition connection = connections[i];
                    if (!CanTraverse(connection, roomId, state, traversed))
                    {
                        continue;
                    }

                    if (string.Equals(roomId, connection.RoomA, StringComparison.Ordinal) && traversed.Add(connection.Id))
                    {
                        changed = true;
                    }

                    string next = connection.Other(roomId);
                    if (reachable.Add(next))
                    {
                        changed = true;
                    }

                    if (visitedThisPass.Add(next))
                    {
                        queue.Enqueue(next);
                    }
                }
            }

            return changed;
        }

        private static void AddAll(IReadOnlyList<string> source, HashSet<string> target, List<string> acquired)
        {
            for (int i = 0; i < source.Count; i++)
            {
                if (target.Add(source[i]))
                {
                    acquired.Add(source[i]);
                }
            }
        }

        private sealed class State : IProgressState
        {
            public readonly HashSet<string> Items = new HashSet<string>(StringComparer.Ordinal);
            public readonly HashSet<string> Flags = new HashSet<string>(StringComparer.Ordinal);
            public readonly HashSet<string> Power = new HashSet<string>(StringComparer.Ordinal);

            public bool HasItem(string itemId) => Items.Contains(itemId);

            public bool HasFlag(string flagId) => Flags.Contains(flagId);

            public bool IsPowered(string gridId) => Power.Contains(gridId);
        }
    }
}
