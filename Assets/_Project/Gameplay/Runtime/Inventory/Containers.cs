using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Core.Save;

namespace HollowBelow.Gameplay.Items
{
    /// <summary>Single item lying in the world.</summary>
    public sealed class PickupModel
    {
        public const string LabelPickUp = "ui.interact.pick_up";
        public const string BlockedFull = "ui.interact.blocked.inventory_full";

        public PickupModel(string itemId, int count)
        {
            ItemId = itemId;
            Count = Math.Max(1, count);
        }

        public string ItemId { get; }

        public int Count { get; private set; }

        public bool IsCollected { get; private set; }

        public bool TryGetPrompt(Inventory inventory, out InteractionPrompt prompt)
        {
            if (IsCollected)
            {
                prompt = default;
                return false;
            }

            bool fits = inventory == null || inventory.CanAdd(ItemId, Count);
            prompt = new InteractionPrompt(InteractionKind.PickUp, LabelPickUp, 0f, !fits, fits ? null : BlockedFull);
            return true;
        }

        public InteractionResult TryCollect(Inventory inventory)
        {
            if (IsCollected)
            {
                return InteractionResult.Failed;
            }

            if (inventory == null || !inventory.TryAdd(ItemId, Count))
            {
                return InteractionResult.Blocked;
            }

            IsCollected = true;
            return InteractionResult.Success;
        }

        /// <summary>Restores the collected state (saved per pickup id by the engine component).</summary>
        public void SetCollected(bool collected) => IsCollected = collected;
    }

    /// <summary>
    /// Something the player searches with a hold interaction: corpses, lockers, boxes. Holds several items and optional
    /// information; what does not fit into the inventory stays inside for later.
    /// </summary>
    public sealed class SearchableContainerModel : ISaveable
    {
        public const string LabelSearch = "ui.interact.search";
        public const string LabelSearchBody = "ui.interact.search_body";
        public const string LabelTake = "ui.interact.take_remaining";

        private readonly List<string> _itemIds = new List<string>();
        private readonly List<int> _counts = new List<int>();

        public SearchableContainerModel(string id, bool isBody, float searchSeconds)
        {
            Id = id ?? string.Empty;
            IsBody = isBody;
            SearchSeconds = Math.Max(0f, searchSeconds);
        }

        public string Id { get; }

        public bool IsBody { get; }

        public float SearchSeconds { get; }

        public bool HasBeenSearched { get; private set; }

        public int RemainingStacks => _itemIds.Count;

        public string SaveKey => "container." + Id;

        public int SaveVersion => 1;

        public void AddContent(string itemId, int count)
        {
            if (string.IsNullOrEmpty(itemId) || count <= 0)
            {
                return;
            }

            int index = _itemIds.IndexOf(itemId);
            if (index >= 0)
            {
                _counts[index] += count;
            }
            else
            {
                _itemIds.Add(itemId);
                _counts.Add(count);
            }
        }

        public bool TryGetPrompt(out InteractionPrompt prompt)
        {
            if (!HasBeenSearched)
            {
                prompt = new InteractionPrompt(InteractionKind.Inspect, IsBody ? LabelSearchBody : LabelSearch, SearchSeconds);
                return true;
            }

            if (_itemIds.Count > 0)
            {
                prompt = new InteractionPrompt(InteractionKind.PickUp, LabelTake);
                return true;
            }

            prompt = default;
            return false;
        }

        /// <summary>Searches/takes items. <paramref name="firstSearch"/> tells the caller to play the discovery reaction (stress, info).</summary>
        public InteractionResult Search(Inventory inventory, List<string> taken, out bool firstSearch)
        {
            firstSearch = !HasBeenSearched;
            HasBeenSearched = true;
            taken?.Clear();
            if (inventory == null)
            {
                return InteractionResult.Failed;
            }

            bool anyLeft = false;
            for (int i = _itemIds.Count - 1; i >= 0; i--)
            {
                string id = _itemIds[i];
                int count = _counts[i];
                int added = 0;
                while (added < count && inventory.TryAdd(id))
                {
                    added++;
                }

                if (added > 0)
                {
                    taken?.Add(id);
                }

                if (added == count)
                {
                    _itemIds.RemoveAt(i);
                    _counts.RemoveAt(i);
                }
                else
                {
                    _counts[i] = count - added;
                    anyLeft = true;
                }
            }

            return anyLeft && !firstSearch && (taken == null || taken.Count == 0) ? InteractionResult.Blocked : InteractionResult.Success;
        }

        public void Capture(ISaveWriter writer)
        {
            writer.WriteBool("searched", HasBeenSearched);
            writer.WriteStringList("items", _itemIds);
            for (int i = 0; i < _itemIds.Count; i++)
            {
                writer.WriteInt("n." + _itemIds[i], _counts[i]);
            }
        }

        public void Restore(ISaveReader reader)
        {
            if (reader.Version == 0)
            {
                return;
            }

            HasBeenSearched = reader.GetBool("searched", false);
            _itemIds.Clear();
            _counts.Clear();
            if (reader.TryGetStringList("items", out IReadOnlyList<string> ids))
            {
                foreach (string id in ids)
                {
                    AddContent(id, reader.GetInt("n." + id, 0));
                }
            }
        }
    }
}
