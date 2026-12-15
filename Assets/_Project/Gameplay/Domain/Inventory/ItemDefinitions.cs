using System;
using System.Collections.Generic;
using HollowBelow.Core.Ids;
using HollowBelow.Gameplay.Player.Vitals;

namespace HollowBelow.Gameplay.Items
{
    public enum ItemCategory
    {
        Key = 0,
        Document = 1,
        Medicine = 2,
        Battery = 3,
        Tool = 4,
        Quest = 5,
        Consumable = 6,
        Puzzle = 7
    }

    public enum ItemUseAction
    {
        /// <summary>Not usable directly (keys, tools and puzzle items are used by interactables).</summary>
        None = 0,

        /// <summary>Medical treatment (<see cref="ItemDefinition.Treatment"/>).</summary>
        Treatment = 1,

        /// <summary>Replaces the flashlight battery.</summary>
        Battery = 2,

        /// <summary>Opens the document reader (story-audio presents the text).</summary>
        ReadDocument = 3,

        /// <summary>Opens the 3D inspection view.</summary>
        Inspect = 4,

        /// <summary>Plays the attached audio recording (story-audio).</summary>
        PlayRecording = 5,

        /// <summary>Put on / take off a worn item (Quiet Cap: dampens coupling).</summary>
        ToggleWorn = 6,

        /// <summary>Select as the active device (field recorder, radio; operated through EquipmentUsed).</summary>
        Equip = 7
    }

    /// <summary>Immutable item description. Authoring happens in ItemDefinitionAsset (engine) or code (base items).</summary>
    public sealed class ItemDefinition
    {
        public ItemDefinition(
            string id,
            ItemCategory category,
            int maxStack = 1,
            int slotSize = -1,
            ItemUseAction useAction = ItemUseAction.None,
            TreatmentKind treatment = TreatmentKind.Bandage,
            bool consumeOnUse = false,
            string nameKey = null,
            string descriptionKey = null,
            string loreKey = null,
            string inspectModelKey = null,
            string linkedContentId = null)
        {
            Id = StableIds.Require(id, nameof(id));
            if (StableIds.GetCategory(id) != "item")
            {
                throw new ArgumentException("Item ids must use the category 'item' (e.g. item.fuse): " + id, nameof(id));
            }

            Category = category;
            MaxStack = Math.Max(1, maxStack);
            SlotSize = slotSize >= 0 ? slotSize : DefaultSlotSize(category);
            UseAction = useAction;
            Treatment = treatment;
            ConsumeOnUse = consumeOnUse;
            string suffix = id.Substring("item.".Length);
            NameKey = nameKey ?? "item." + suffix + ".name";
            DescriptionKey = descriptionKey ?? "item." + suffix + ".desc";
            LoreKey = loreKey ?? string.Empty;
            InspectModelKey = inspectModelKey ?? string.Empty;
            LinkedContentId = linkedContentId ?? string.Empty;
        }

        public string Id { get; }

        public ItemCategory Category { get; }

        public int MaxStack { get; }

        /// <summary>General inventory slots one stack occupies. 0 = stored in the key ring / journal (unlimited).</summary>
        public int SlotSize { get; }

        public ItemUseAction UseAction { get; }

        public TreatmentKind Treatment { get; }

        public bool ConsumeOnUse { get; }

        /// <summary>Localization key of the display name.</summary>
        public string NameKey { get; }

        public string DescriptionKey { get; }

        /// <summary>Optional longer background text shown in the inspection view.</summary>
        public string LoreKey { get; }

        /// <summary>Addressable/prefab key of the 3D model shown in the inspection view.</summary>
        public string InspectModelKey { get; }

        /// <summary>Document id ("doc.*") or recording id ("vo.*") this item opens.</summary>
        public string LinkedContentId { get; }

        public bool IsKeyItem => SlotSize == 0;

        public static int DefaultSlotSize(ItemCategory category)
        {
            switch (category)
            {
                case ItemCategory.Key:
                case ItemCategory.Document:
                case ItemCategory.Quest:
                case ItemCategory.Tool:
                    return 0;
                default:
                    return 1;
            }
        }
    }

    public interface IItemCatalog
    {
        bool TryGet(string itemId, out ItemDefinition definition);

        bool Contains(string itemId);

        IEnumerable<ItemDefinition> All { get; }
    }

    /// <summary>Registry of all known items. Base items are added by <see cref="BaseItems"/>; story items come from assets.</summary>
    public sealed class ItemCatalog : IItemCatalog
    {
        private readonly Dictionary<string, ItemDefinition> _items = new Dictionary<string, ItemDefinition>(StringComparer.Ordinal);

        public IEnumerable<ItemDefinition> All => _items.Values;

        public int Count => _items.Count;

        /// <summary>Adds or replaces (asset overrides of base items are allowed and logged by the caller).</summary>
        public bool Register(ItemDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            bool replaced = _items.ContainsKey(definition.Id);
            _items[definition.Id] = definition;
            return replaced;
        }

        public bool TryGet(string itemId, out ItemDefinition definition)
        {
            if (itemId == null)
            {
                definition = null;
                return false;
            }

            return _items.TryGetValue(itemId, out definition);
        }

        public bool Contains(string itemId) => itemId != null && _items.ContainsKey(itemId);
    }

    /// <summary>Ids of items gameplay systems refer to in code.</summary>
    public static class ItemIds
    {
        public const string Battery = "item.battery";
        public const string Bandage = "item.bandage";
        public const string Medkit = "item.medkit";
        public const string Painkillers = "item.painkillers";
        public const string Splint = "item.splint";
        public const string Sedative = "item.sedative";
        public const string Fuse = "item.fuse";
        public const string Screwdriver = "item.screwdriver";
        public const string Crowbar = "item.crowbar";
        public const string WireCutter = "item.wire_cutter";
        public const string Gear = "item.gear_assembly";
        public const string CopperWire = "item.copper_wire";
        public const string TapeReel = "item.tape_reel";
        public const string GlassBottle = "item.glass_bottle";
        public const string KeycardLevel1 = "item.keycard_l1";
        public const string KeycardLevel2 = "item.keycard_l2";
        public const string KeycardLevel3 = "item.keycard_l3";
        public const string Flashlight = "item.flashlight";
        public const string QuietCap = "item.quiet_cap";
        public const string FieldRecorder = "item.field_recorder";
        public const string Radio = "item.radio";
    }

    /// <summary>Items every chapter relies on. Story-specific keys/documents are authored as assets.</summary>
    public static class BaseItems
    {
        public static void RegisterInto(ItemCatalog catalog)
        {
            catalog.Register(new ItemDefinition(ItemIds.Battery, ItemCategory.Battery, maxStack: 4, useAction: ItemUseAction.Battery, consumeOnUse: true, inspectModelKey: "inspect.battery"));
            catalog.Register(new ItemDefinition(ItemIds.Bandage, ItemCategory.Medicine, maxStack: 3, useAction: ItemUseAction.Treatment, treatment: TreatmentKind.Bandage, consumeOnUse: true, inspectModelKey: "inspect.bandage"));
            catalog.Register(new ItemDefinition(ItemIds.Medkit, ItemCategory.Medicine, maxStack: 1, useAction: ItemUseAction.Treatment, treatment: TreatmentKind.Medkit, consumeOnUse: true, inspectModelKey: "inspect.medkit"));
            catalog.Register(new ItemDefinition(ItemIds.Painkillers, ItemCategory.Medicine, maxStack: 2, useAction: ItemUseAction.Treatment, treatment: TreatmentKind.Painkillers, consumeOnUse: true, inspectModelKey: "inspect.painkillers"));
            catalog.Register(new ItemDefinition(ItemIds.Splint, ItemCategory.Medicine, maxStack: 1, useAction: ItemUseAction.Treatment, treatment: TreatmentKind.Splint, consumeOnUse: true, inspectModelKey: "inspect.splint"));
            catalog.Register(new ItemDefinition(ItemIds.Sedative, ItemCategory.Medicine, maxStack: 2, useAction: ItemUseAction.Treatment, treatment: TreatmentKind.Sedative, consumeOnUse: true, inspectModelKey: "inspect.sedative"));
            catalog.Register(new ItemDefinition(ItemIds.Fuse, ItemCategory.Puzzle, maxStack: 3, inspectModelKey: "inspect.fuse"));
            catalog.Register(new ItemDefinition(ItemIds.Gear, ItemCategory.Puzzle, maxStack: 1, inspectModelKey: "inspect.gear_assembly"));
            catalog.Register(new ItemDefinition(ItemIds.CopperWire, ItemCategory.Puzzle, maxStack: 2, inspectModelKey: "inspect.copper_wire"));
            catalog.Register(new ItemDefinition(ItemIds.Screwdriver, ItemCategory.Tool, inspectModelKey: "inspect.screwdriver"));
            catalog.Register(new ItemDefinition(ItemIds.Crowbar, ItemCategory.Tool, inspectModelKey: "inspect.crowbar"));
            catalog.Register(new ItemDefinition(ItemIds.WireCutter, ItemCategory.Tool, inspectModelKey: "inspect.wire_cutter"));
            catalog.Register(new ItemDefinition(ItemIds.TapeReel, ItemCategory.Consumable, maxStack: 5, inspectModelKey: "inspect.tape_reel"));
            catalog.Register(new ItemDefinition(ItemIds.GlassBottle, ItemCategory.Consumable, maxStack: 2, inspectModelKey: "inspect.glass_bottle"));
            catalog.Register(new ItemDefinition(ItemIds.KeycardLevel1, ItemCategory.Key, inspectModelKey: "inspect.keycard"));
            catalog.Register(new ItemDefinition(ItemIds.KeycardLevel2, ItemCategory.Key, inspectModelKey: "inspect.keycard"));
            catalog.Register(new ItemDefinition(ItemIds.KeycardLevel3, ItemCategory.Key, inspectModelKey: "inspect.keycard"));
            catalog.Register(new ItemDefinition(ItemIds.Flashlight, ItemCategory.Tool, inspectModelKey: "inspect.flashlight"));
            catalog.Register(new ItemDefinition(ItemIds.QuietCap, ItemCategory.Tool, useAction: ItemUseAction.ToggleWorn, inspectModelKey: "inspect.quiet_cap"));
            catalog.Register(new ItemDefinition(ItemIds.FieldRecorder, ItemCategory.Tool, useAction: ItemUseAction.Equip, inspectModelKey: "inspect.field_recorder"));
            catalog.Register(new ItemDefinition(ItemIds.Radio, ItemCategory.Tool, useAction: ItemUseAction.Equip, inspectModelKey: "inspect.radio"));
        }
    }
}
