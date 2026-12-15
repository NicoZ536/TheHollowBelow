using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Core.Events;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Save;

namespace HollowBelow.Gameplay.Items
{
    /// <summary>
    /// The player inventory. Key items (keys, tools, documents, quest items) live on a key ring without limit;
    /// everything else occupies general slots (stack-limited), so carrying medicine, batteries and fuses is a decision.
    /// Implements the cross-session <see cref="IInventoryService"/> contract.
    /// </summary>
    public sealed class Inventory : IInventoryService, ISaveable
    {
        public const string SaveSectionKey = "inventory";
        public const int DefaultCapacity = 8;

        private readonly IItemCatalog _catalog;
        private readonly IEventBus _eventBus;
        private readonly Dictionary<string, int> _counts = new Dictionary<string, int>(StringComparer.Ordinal);
        private readonly List<string> _order = new List<string>();

        public Inventory(IItemCatalog catalog, IEventBus eventBus, int capacity = DefaultCapacity)
        {
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _eventBus = eventBus;
            Capacity = Math.Max(1, capacity);
        }

        /// <summary>General slots available (upgradable with a backpack/pouch item).</summary>
        public int Capacity { get; private set; }

        public int UsedSlots
        {
            get
            {
                int used = 0;
                foreach (KeyValuePair<string, int> pair in _counts)
                {
                    used += SlotsFor(pair.Key, pair.Value);
                }

                return used;
            }
        }

        public int FreeSlots => Capacity - UsedSlots;

        /// <summary>Item ids in acquisition order (stable UI ordering).</summary>
        public IReadOnlyList<string> Items => _order;

        public string SaveKey => SaveSectionKey;

        public int SaveVersion => 1;

        public bool HasItem(string itemId) => GetCount(itemId) > 0;

        public int GetCount(string itemId) => itemId != null && _counts.TryGetValue(itemId, out int c) ? c : 0;

        public void SetCapacity(int capacity)
        {
            Capacity = Math.Max(Math.Max(1, capacity), UsedSlots);
        }

        /// <summary>Checks capacity without changing anything.</summary>
        public bool CanAdd(string itemId, int count = 1)
        {
            if (count <= 0 || !_catalog.TryGet(itemId, out ItemDefinition def))
            {
                return false;
            }

            if (def.SlotSize == 0)
            {
                return true;
            }

            int current = GetCount(itemId);
            int extraSlots = SlotsFor(def, current + count) - SlotsFor(def, current);
            return extraSlots <= FreeSlots;
        }

        public bool TryAdd(string itemId, int count = 1)
        {
            if (count <= 0)
            {
                return false;
            }

            if (!_catalog.TryGet(itemId, out ItemDefinition _))
            {
                Log.Warning("Gameplay", "Inventory: unknown item '" + itemId + "'.");
                return false;
            }

            if (!CanAdd(itemId, count))
            {
                return false;
            }

            int newCount = GetCount(itemId) + count;
            if (!_counts.ContainsKey(itemId))
            {
                _order.Add(itemId);
            }

            _counts[itemId] = newCount;
            _eventBus?.Publish(new InventoryChanged(itemId, InventoryChangeKind.Added, count, newCount));
            return true;
        }

        public bool TryRemove(string itemId, int count = 1) => RemoveInternal(itemId, count, InventoryChangeKind.Removed);

        /// <summary>Removes items as "used" (consumed by use or by an interactable such as a fuse socket).</summary>
        public bool TryConsume(string itemId, int count = 1) => RemoveInternal(itemId, count, InventoryChangeKind.Used);

        public void Clear()
        {
            _counts.Clear();
            _order.Clear();
        }

        public void Capture(ISaveWriter writer)
        {
            writer.WriteInt("capacity", Capacity);
            var ids = new List<string>(_order.Count);
            foreach (string id in _order)
            {
                ids.Add(id);
                writer.WriteInt("n." + id, _counts[id]);
            }

            writer.WriteStringList("order", ids);
        }

        public void Restore(ISaveReader reader)
        {
            Clear();
            Capacity = Math.Max(1, reader.GetInt("capacity", DefaultCapacity));
            if (!reader.TryGetStringList("order", out IReadOnlyList<string> ids))
            {
                return;
            }

            foreach (string id in ids)
            {
                int count = reader.GetInt("n." + id, 0);
                if (count <= 0 || _counts.ContainsKey(id))
                {
                    continue;
                }

                if (!_catalog.Contains(id))
                {
                    // Item removed from the game: drop it instead of failing the whole load.
                    Log.Warning("Gameplay", "Inventory restore: dropping unknown item '" + id + "'.");
                    continue;
                }

                _counts[id] = count;
                _order.Add(id);
            }

            // Old saves may contain more than the capacity allows after a balance change: never lose items.
            Capacity = Math.Max(Capacity, UsedSlots);
        }

        private bool RemoveInternal(string itemId, int count, InventoryChangeKind kind)
        {
            if (count <= 0 || itemId == null || !_counts.TryGetValue(itemId, out int current) || current < count)
            {
                return false;
            }

            int newCount = current - count;
            if (newCount == 0)
            {
                _counts.Remove(itemId);
                _order.Remove(itemId);
            }
            else
            {
                _counts[itemId] = newCount;
            }

            _eventBus?.Publish(new InventoryChanged(itemId, kind, -count, newCount));
            return true;
        }

        private int SlotsFor(string itemId, int count) => _catalog.TryGet(itemId, out ItemDefinition def) ? SlotsFor(def, count) : 0;

        private static int SlotsFor(ItemDefinition def, int count)
        {
            if (count <= 0 || def.SlotSize == 0)
            {
                return 0;
            }

            int stacks = (count + def.MaxStack - 1) / def.MaxStack;
            return stacks * def.SlotSize;
        }
    }
}
