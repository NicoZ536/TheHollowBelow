using System;
using HollowBelow.Core.Events;
using HollowBelow.Gameplay.Player;
using HollowBelow.Gameplay.Player.Vitals;

namespace HollowBelow.Gameplay.Items
{
    public enum ItemUseResult
    {
        Used = 0,
        NotOwned = 1,
        NotUsable = 2,

        /// <summary>Using it now would waste it (e.g. medkit at full health). Nothing consumed.</summary>
        NoEffect = 3,

        /// <summary>The player cannot use items right now (input locked, dead).</summary>
        Unavailable = 4
    }

    /// <summary>
    /// Port: shows a document or plays a recording. The Runtime implementation publishes
    /// Contracts.Story.ContentViewRequested (story-audio presents it).
    /// </summary>
    public interface IContentPresenter
    {
        void Present(string contentId, bool isRecording, string sourceItemId);
    }

    /// <summary>Asks the engine to open the 3D inspection view for an inventory item.</summary>
    public readonly struct ItemInspectRequested
    {
        public ItemInspectRequested(string itemId)
        {
            ItemId = itemId ?? string.Empty;
        }

        public string ItemId { get; }
    }

    /// <summary>Applies the effect of using an inventory item (medicine, batteries, documents, inspection).</summary>
    public sealed class ItemUseService
    {
        private readonly Inventory _inventory;
        private readonly IItemCatalog _catalog;
        private readonly IEventBus _eventBus;
        private readonly Func<PlayerVitals> _vitals;
        private readonly Func<FlashlightModel> _flashlight;
        private readonly Func<CouplingModel> _coupling;
        private readonly IContentPresenter _content;

        /// <param name="vitals">Late-bound: the player may not exist yet when the service is created.</param>
        public ItemUseService(Inventory inventory, IItemCatalog catalog, IEventBus eventBus, Func<PlayerVitals> vitals, Func<FlashlightModel> flashlight,
            Func<CouplingModel> coupling = null, IContentPresenter content = null)
        {
            _content = content;
            _coupling = coupling ?? (() => null);
            _inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
            _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
            _eventBus = eventBus;
            _vitals = vitals ?? (() => null);
            _flashlight = flashlight ?? (() => null);
        }

        /// <summary>Device selected for the equipment buttons (empty = none). Operated via Contracts EquipmentUsed.</summary>
        public string ActiveDevice { get; set; } = string.Empty;

        public ItemUseResult TryUse(string itemId)
        {
            if (!_inventory.HasItem(itemId))
            {
                return ItemUseResult.NotOwned;
            }

            if (!_catalog.TryGet(itemId, out ItemDefinition def))
            {
                return ItemUseResult.NotUsable;
            }

            bool applied;
            switch (def.UseAction)
            {
                case ItemUseAction.Treatment:
                {
                    PlayerVitals vitals = _vitals();
                    if (vitals == null || !vitals.IsAlive)
                    {
                        return ItemUseResult.Unavailable;
                    }

                    applied = vitals.ApplyTreatment(def.Treatment);
                    break;
                }

                case ItemUseAction.Battery:
                {
                    FlashlightModel light = _flashlight();
                    if (light == null || !light.IsAvailable)
                    {
                        return ItemUseResult.Unavailable;
                    }

                    applied = light.Charge01 < 0.95f;
                    if (applied)
                    {
                        light.InsertFreshBattery();
                    }

                    break;
                }

                case ItemUseAction.ReadDocument:
                case ItemUseAction.PlayRecording:
                    if (_content == null)
                    {
                        return ItemUseResult.Unavailable;
                    }

                    _content.Present(def.LinkedContentId, def.UseAction == ItemUseAction.PlayRecording, itemId);
                    applied = true;
                    break;
                case ItemUseAction.ToggleWorn:
                {
                    CouplingModel coupling = _coupling();
                    if (coupling == null || itemId != ItemIds.QuietCap)
                    {
                        return ItemUseResult.Unavailable;
                    }

                    coupling.SetDampened(!coupling.IsDampened);
                    applied = true;
                    break;
                }

                case ItemUseAction.Equip:
                    ActiveDevice = ActiveDevice == itemId ? string.Empty : itemId;
                    applied = true;
                    break;
                case ItemUseAction.Inspect:
                    _eventBus?.Publish(new ItemInspectRequested(itemId));
                    applied = true;
                    break;
                default:
                    return ItemUseResult.NotUsable;
            }

            if (!applied)
            {
                return ItemUseResult.NoEffect;
            }

            if (def.ConsumeOnUse)
            {
                _inventory.TryConsume(itemId);
            }

            return ItemUseResult.Used;
        }
    }
}
