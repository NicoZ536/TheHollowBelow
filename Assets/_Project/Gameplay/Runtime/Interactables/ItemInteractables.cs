using System.Collections.Generic;
using HollowBelow.Contracts.Health;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Contracts.Perception;
using HollowBelow.Contracts.Story;
using HollowBelow.Core.Save;
using HollowBelow.Gameplay.Documents;
using HollowBelow.Gameplay.Items;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>Hides renderers/colliders instead of deactivating (keeps save registration stable).</summary>
    internal static class VisualToggle
    {
        public static void SetVisible(GameObject root, bool visible)
        {
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = visible;
            }

            foreach (Collider c in root.GetComponentsInChildren<Collider>(true))
            {
                c.enabled = visible;
            }
        }
    }

    /// <summary>
    /// Item lying in the world (public asset). Collected state is saved under "pickup.&lt;id&gt;" when an id is set
    /// (always set one for placed items, otherwise they respawn on load).
    /// </summary>
    public sealed class PickupInteractable : InteractableBehaviour, ISaveable
    {
        [SerializeField, Tooltip("item.* id from the item catalog")] private string _itemId = ItemIds.Battery;
        [SerializeField, Min(1)] private int _count = 1;
        [SerializeField] private string _pickupCue = "sfx.item_pickup";
        [SerializeField, Tooltip("Optional knowledge ids unlocked when picked up (info.*)")] private List<string> _unlocksKnowledge = new List<string>();

        private PickupModel _model;
        private Inventory _inventory;
        private KnowledgeLog _knowledge;
        private ISaveService _saves;

        public string SaveKey => "pickup." + InteractableId;

        public int SaveVersion => 1;

        private void Awake()
        {
            _model = new PickupModel(_itemId, _count);
            _inventory = Resolve<Inventory>();
            _knowledge = Resolve<KnowledgeLog>();
            _saves = Resolve<ISaveService>();
        }

        private void OnEnable()
        {
            if (_saves != null && HasValidId)
            {
                _saves.Register(this);
            }
        }

        private void OnDisable()
        {
            if (_saves != null && HasValidId)
            {
                _saves.Unregister(this);
            }
        }

        public override bool TryGetPrompt(in InteractionRequest request, out InteractionPrompt prompt)
        {
            bool ok = _model.TryGetPrompt(_inventory, out PromptInfo p);
            prompt = p.ToContract();
            return ok;
        }

        public override InteractionResult Interact(in InteractionRequest request)
        {
            InteractOutcome outcome = _model.TryCollect(_inventory);
            if (outcome == InteractOutcome.Success)
            {
                PlayCue(_pickupCue, 0.6f);
                foreach (string info in _unlocksKnowledge)
                {
                    _knowledge?.Unlock(info);
                }

                VisualToggle.SetVisible(gameObject, false);
            }

            return outcome.ToContract();
        }

        public void Capture(ISaveWriter writer) => writer.WriteBool("collected", _model.IsCollected);

        public void Restore(ISaveReader reader)
        {
            bool collected = reader.Version != 0 && reader.GetBool("collected", false);
            _model.SetCollected(collected);
            VisualToggle.SetVisible(gameObject, !collected);
        }
    }

    /// <summary>
    /// A document or audio log in the world. Adds it to the journal (gameplay-ai) and asks the reader/player
    /// (story-audio) to show it via <see cref="ContentViewRequested"/>. Optional knowledge unlocks (code fragments,
    /// credentials). The paper stays in the world after reading (re-readable from the journal).
    /// </summary>
    public sealed class DocumentInteractable : InteractableBehaviour
    {
        public const string LabelRead = "ui.interact.read";
        public const string LabelListen = "ui.interact.listen";

        [SerializeField, Tooltip("doc.* or vo.* content id (story-audio)")] private string _contentId = "doc.unnamed";
        [SerializeField] private bool _isAudioLog;
        [SerializeField] private List<string> _unlocksKnowledge = new List<string>();
        [SerializeField] private string _cue = "sfx.paper_pickup";

        private DocumentJournal _journal;
        private KnowledgeLog _knowledge;

        private void Awake()
        {
            _journal = Resolve<DocumentJournal>();
            _knowledge = Resolve<KnowledgeLog>();
        }

        public override bool TryGetPrompt(in InteractionRequest request, out InteractionPrompt prompt)
        {
            prompt = new InteractionPrompt(_isAudioLog ? InteractionKind.Listen : InteractionKind.Read, _isAudioLog ? LabelListen : LabelRead);
            return true;
        }

        public override InteractionResult Interact(in InteractionRequest request)
        {
            _journal?.Collect(_contentId);
            _journal?.MarkRead(_contentId);
            foreach (string info in _unlocksKnowledge)
            {
                _knowledge?.Unlock(info);
            }

            PlayCue(_cue, 0.5f);
            Bus?.Publish(new ContentViewRequested(_contentId, _isAudioLog ? ContentKind.Recording : ContentKind.Document, string.Empty));
            return InteractionResult.Success;
        }
    }

    /// <summary>Corpse, locker or box searched with a hold interaction (public asset). Saved under "container.&lt;id&gt;".</summary>
    public sealed class SearchableInteractable : InteractableBehaviour, ISaveable
    {
        [System.Serializable]
        public struct Content
        {
            public string ItemId;
            public int Count;
        }

        [SerializeField] private bool _isBody;
        [SerializeField] private float _searchSeconds = 1.6f;
        [SerializeField] private List<Content> _contents = new List<Content>();
        [SerializeField, Tooltip("Knowledge revealed by searching (name tag, notes)")] private List<string> _unlocksKnowledge = new List<string>();
        [SerializeField, Tooltip("Stress when a body is searched for the first time")] private float _firstSearchStress = 0.15f;
        [SerializeField] private float _searchNoiseRadius = 2.5f;

        private readonly List<string> _taken = new List<string>();
        private SearchableContainerModel _model;
        private Inventory _inventory;
        private KnowledgeLog _knowledge;
        private ISaveService _saves;

        public string SaveKey => _model != null ? _model.SaveKey : "container." + InteractableId;

        public int SaveVersion => 1;

        private void Awake()
        {
            _model = new SearchableContainerModel(InteractableId, _isBody, _searchSeconds);
            foreach (Content c in _contents)
            {
                _model.AddContent(c.ItemId, c.Count);
            }

            _inventory = Resolve<Inventory>();
            _knowledge = Resolve<KnowledgeLog>();
            _saves = Resolve<ISaveService>();
        }

        private void OnEnable()
        {
            if (_saves != null && HasValidId)
            {
                _saves.Register(this);
            }
        }

        private void OnDisable()
        {
            if (_saves != null && HasValidId)
            {
                _saves.Unregister(this);
            }
        }

        public override bool TryGetPrompt(in InteractionRequest request, out InteractionPrompt prompt)
        {
            bool ok = _model.TryGetPrompt(out PromptInfo p);
            prompt = p.ToContract();
            return ok;
        }

        public override InteractionResult Interact(in InteractionRequest request)
        {
            InteractOutcome outcome = _model.Search(_inventory, _taken, out bool first);
            if (first)
            {
                foreach (string info in _unlocksKnowledge)
                {
                    _knowledge?.Unlock(info);
                }

                if (_isBody && _firstSearchStress > 0f)
                {
                    Bus?.Publish(new StressImpulse(_firstSearchStress, "search_body"));
                }

                EmitPlayerNoise(_searchNoiseRadius, NoiseCategory.ObjectImpact);
            }

            PlayCue(_isBody ? "sfx.search_body" : "sfx.search_container", 0.6f);
            return outcome.ToContract();
        }

        public void Capture(ISaveWriter writer) => _model.Capture(writer);

        public void Restore(ISaveReader reader) => _model.Restore(reader);
    }
}
