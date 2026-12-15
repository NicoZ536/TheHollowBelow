using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Contracts.Perception;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Events;
using HollowBelow.Core.Ids;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// Base for gameplay-ai interactables (doors, pickups, hiding spots, puzzle parts). Implements the contract
    /// <see cref="IInteractable"/>; the collider must be on layer "Interactable" (10). Public asset for world-environment:
    /// set <see cref="InteractableId"/> to a stable id ("door.z2_ward_a") whenever story or saving refers to the object.
    /// </summary>
    public abstract class InteractableBehaviour : MonoBehaviour, IInteractable
    {
        public const int InteractableLayer = HollowBelow.Contracts.Ids.GameLayers.Interactable;

        [SerializeField, Tooltip("Stable id (category per type, e.g. door.z2_ward_a). Required for saved state.")]
        private string _id = string.Empty;

        [SerializeField, Tooltip("Point the player looks at to use this (defaults to the transform).")]
        private Transform _focusPoint;

        private readonly ItemQueryFromContract _itemQuery = new ItemQueryFromContract();
        private IAudioCueService _audio;
        private bool _resolved;

        public string InteractableId => _id ?? string.Empty;

        public Vector3 FocusPoint => _focusPoint != null ? _focusPoint.position : transform.position;

        protected bool HasValidId => StableIds.IsValid(_id);

        protected IEventBus Bus => Game.IsReady ? Game.Events : null;

        public abstract bool TryGetPrompt(in InteractionRequest request, out InteractionPrompt prompt);

        public abstract InteractionResult Interact(in InteractionRequest request);

        /// <summary>Contract inventory of the interactor as a domain query (reused buffer, no allocation).</summary>
        protected IItemQuery Items(in InteractionRequest request) => request.Inventory.AsDomain(_itemQuery);

        protected T Resolve<T>() where T : class
        {
            return Game.IsReady && Game.Services.TryResolve(out T service) ? service : null;
        }

        protected void PlayCue(string cueId, float volume01 = 1f)
        {
            if (!_resolved)
            {
                _audio = Resolve<IAudioCueService>();
                _resolved = true;
            }

            if (_audio != null && !string.IsNullOrEmpty(cueId) && _audio.HasCue(cueId))
            {
                _audio.Play(AudioCueRequest.At(cueId, FocusPoint, volume01));
            }
        }

        /// <summary>Gameplay noise made by the player's action on this object.</summary>
        protected void EmitPlayerNoise(float radius, NoiseCategory category)
        {
            if (radius > 0.05f)
            {
                Bus?.Publish(new NoiseEvent(FocusPoint, radius, category, gameObject.GetInstanceID(), true));
            }
        }

        protected PlayerController Player()
        {
            PlayerRegistry players = Resolve<PlayerRegistry>();
            return players != null ? players.Current : null;
        }

        protected virtual void OnValidate()
        {
            if (!string.IsNullOrEmpty(_id) && !StableIds.IsValid(_id))
            {
                Debug.LogWarning("[Gameplay] '" + name + "': invalid stable id '" + _id + "'.", this);
            }
        }
    }
}
