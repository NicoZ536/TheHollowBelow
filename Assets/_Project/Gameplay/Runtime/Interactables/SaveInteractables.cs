using HollowBelow.Contracts.Flow;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Core.Engine;
using HollowBelow.Gameplay.Progression;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// Manual save point (emergency intercom / tape recorder, public asset). Saves into the next manual slot.
    /// Blocked while enemies search/hunt; on Hard a tape reel is consumed.
    /// </summary>
    public sealed class SavePointInteractable : InteractableBehaviour
    {
        public const string LabelSave = "ui.interact.save_game";
        public const string BlockedThreat = "ui.interact.blocked.save_threat";
        public const string BlockedItem = "ui.interact.blocked.save_item";

        private GameplaySession _session;
        private Items.Inventory _inventory;

        private void Start()
        {
            _session = Resolve<GameplaySession>();
            _inventory = Resolve<Items.Inventory>();
        }

        public override bool TryGetPrompt(in InteractionRequest request, out InteractionPrompt prompt)
        {
            CheckpointService checkpoints = _session?.Checkpoints;
            if (checkpoints == null)
            {
                prompt = default;
                return false;
            }

            DifficultyProfile difficulty = Resolve<IDifficultyService>()?.Current;
            bool needsItem = difficulty != null && difficulty.ManualSaveRequiresItem && !Items(request).HasItem(difficulty.ManualSaveItemId);
            bool unsafeNow = !checkpoints.IsThreatSafe;
            prompt = new InteractionPrompt(InteractionKind.Operate, LabelSave, 0f, needsItem || unsafeNow, unsafeNow ? BlockedThreat : (needsItem ? BlockedItem : null));
            return true;
        }

        public override InteractionResult Interact(in InteractionRequest request)
        {
            CheckpointService checkpoints = _session?.Checkpoints;
            if (checkpoints == null)
            {
                return InteractionResult.Failed;
            }

            ManualSaveResult result = checkpoints.ManualSave(checkpoints.NextManualSlot(), InteractableId, _inventory);
            PlayCue(result == ManualSaveResult.Saved ? "sfx.save_point_confirm" : "sfx.save_point_deny", 0.7f);
            switch (result)
            {
                case ManualSaveResult.Saved:
                    return InteractionResult.Success;
                case ManualSaveResult.UnsafeThreat:
                case ManualSaveResult.MissingItem:
                    return InteractionResult.Blocked;
                default:
                    return InteractionResult.Failed;
            }
        }
    }

    /// <summary>
    /// Trigger volume (layer Triggers) publishing Contracts.Flow.CheckpointReached when the player passes it
    /// (public asset; world-environment places them, ADR-022). One before every chase (GDD §2.3).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class CheckpointTrigger : MonoBehaviour
    {
        [SerializeField, Tooltip("checkpoint.* stable id")] private string _checkpointId = "checkpoint.unnamed";
        [SerializeField] private bool _forceSave = true;

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
            gameObject.layer = HollowBelow.Contracts.Ids.GameLayers.Trigger;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!Game.IsReady || other.GetComponentInParent<PlayerController>() == null)
            {
                return;
            }

            Game.Events.Publish(new CheckpointReached(_checkpointId, _forceSave));
        }
    }
}
