namespace HollowBelow.Contracts.Inventory
{
    /// <summary>Read-only inventory view. Item ids are stable ids with category "item" (e.g. "item.keycard_medical").</summary>
    public interface IInventoryQuery
    {
        bool HasItem(string itemId);

        int GetCount(string itemId);
    }

    /// <summary>
    /// Inventory commands for other systems (story grants/removes items, world consumes fuses).
    /// Implemented by gameplay-ai; registered as service for the player inventory.
    /// </summary>
    public interface IInventoryService : IInventoryQuery
    {
        /// <summary>Returns false if the item is unknown or capacity is exceeded (nothing is added then).</summary>
        bool TryAdd(string itemId, int count = 1);

        /// <summary>Returns false if fewer than <paramref name="count"/> items are present (nothing is removed then).</summary>
        bool TryRemove(string itemId, int count = 1);
    }

    public enum InventoryChangeKind
    {
        Added = 0,
        Removed = 1,
        Used = 2
    }

    /// <summary>Published by the inventory after every successful change.</summary>
    public readonly struct InventoryChanged
    {
        public InventoryChanged(string itemId, InventoryChangeKind kind, int delta, int newCount)
        {
            ItemId = itemId ?? string.Empty;
            Kind = kind;
            Delta = delta;
            NewCount = newCount;
        }

        public string ItemId { get; }

        public InventoryChangeKind Kind { get; }

        public int Delta { get; }

        public int NewCount { get; }
    }
}
