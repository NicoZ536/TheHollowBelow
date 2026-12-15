using System.Collections.Generic;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Ids;
using HollowBelow.Gameplay.Items;
using HollowBelow.Gameplay.Player.Vitals;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>Authored item (ARCHITECTURE §10.4, §12). Converted to the immutable domain <see cref="ItemDefinition"/>.</summary>
    [CreateAssetMenu(menuName = "Hollow Below/Gameplay/Item Definition", fileName = "ITEM_New")]
    public sealed class ItemDefinitionAsset : ScriptableObject
    {
        [Tooltip("Stable id, category 'item' (item.keycard_medical)")] public string Id = "item.new";
        public ItemCategory Category = ItemCategory.Quest;
        [Min(1)] public int MaxStack = 1;
        [Tooltip("-1 = default for the category (key items, tools, documents and quest items use no slot)")] public int SlotSize = -1;
        public ItemUseAction UseAction = ItemUseAction.None;
        public TreatmentKind Treatment = TreatmentKind.Bandage;
        public bool ConsumeOnUse;
        [Tooltip("Empty = item.<id>.name")] public string NameKey = string.Empty;
        [Tooltip("Empty = item.<id>.desc")] public string DescriptionKey = string.Empty;
        [Tooltip("Optional longer background text for the inspection view")] public string LoreKey = string.Empty;
        public Sprite Icon;
        [Tooltip("Prefab shown in the inspection view (layer FirstPersonView)")] public GameObject InspectPrefab;
        [Tooltip("doc.* / vo.* content opened by ReadDocument / PlayRecording")] public string LinkedContentId = string.Empty;

        public ItemDefinition ToDefinition() => new ItemDefinition(Id, Category, MaxStack, SlotSize, UseAction, Treatment, ConsumeOnUse,
            string.IsNullOrEmpty(NameKey) ? null : NameKey,
            string.IsNullOrEmpty(DescriptionKey) ? null : DescriptionKey,
            LoreKey, name, LinkedContentId);

        private void OnValidate()
        {
            if (!StableIds.IsValid(Id) || StableIds.GetCategory(Id) != "item")
            {
                Debug.LogWarning("[Gameplay] Item asset '" + name + "' needs a stable id with category 'item' (item.xyz).", this);
            }
        }
    }

    /// <summary>All authored items. Uniqueness of ids is validated by an EditMode test (ARCHITECTURE §12).</summary>
    [CreateAssetMenu(menuName = "Hollow Below/Gameplay/Item Database", fileName = "ItemDatabase")]
    public sealed class ItemDatabaseAsset : ScriptableObject
    {
        public List<ItemDefinitionAsset> Items = new List<ItemDefinitionAsset>();

        /// <summary>Returns duplicate or invalid ids (empty when valid).</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            var seen = new HashSet<string>();
            foreach (ItemDefinitionAsset item in Items)
            {
                if (item == null)
                {
                    problems.Add("null entry");
                    continue;
                }

                if (!StableIds.IsValid(item.Id) || StableIds.GetCategory(item.Id) != "item")
                {
                    problems.Add("invalid id '" + item.Id + "' (" + item.name + ")");
                }
                else if (!seen.Add(item.Id))
                {
                    problems.Add("duplicate id '" + item.Id + "'");
                }
            }

            return problems;
        }

        public bool TryGetAsset(string itemId, out ItemDefinitionAsset asset)
        {
            foreach (ItemDefinitionAsset item in Items)
            {
                if (item != null && item.Id == itemId)
                {
                    asset = item;
                    return true;
                }
            }

            asset = null;
            return false;
        }
    }

    /// <summary>
    /// Registers authored content into the runtime services. Lives on the player rig prefab (persistent), so the
    /// installer does not need asset references. Authored items override base items with the same id.
    /// </summary>
    [DefaultExecutionOrder(-300)]
    public sealed class GameplayContentLoader : MonoBehaviour
    {
        [SerializeField] private ItemDatabaseAsset _items;

        public ItemDatabaseAsset Items => _items;

        private void Awake()
        {
            if (_items == null || !Game.IsReady || !Game.Services.TryResolve(out ItemCatalog catalog))
            {
                return;
            }

            foreach (string problem in _items.Validate())
            {
                Debug.LogError("[Gameplay] ItemDatabase: " + problem, _items);
            }

            foreach (ItemDefinitionAsset asset in _items.Items)
            {
                if (asset != null && StableIds.IsValid(asset.Id) && StableIds.GetCategory(asset.Id) == "item")
                {
                    catalog.Register(asset.ToDefinition());
                }
            }
        }
    }
}
