using HollowBelow.Contracts.Interaction;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Save;
using HollowBelow.Core.Events;
using HollowBelow.Story.Domain;
using UnityEngine;

namespace HollowBelow.Story
{
    /// <summary>
    /// Audio log in the world (public component for world-environment): a recorder, answering machine or tape.
    /// Interacting plays <see cref="SequenceId"/> (channel "log"), archives it and applies the optional first-time
    /// effect (e.g. "counter.orlik_tapes+=1"). With <c>Consume On Pickup</c> (tapes) the hide target is deactivated once
    /// the log is in the archive (re-evaluated on enable and after every load); otherwise the log can be replayed.
    /// Use a child as hide target so the component stays active and can show the tape again after loading an older save.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioLogPickup : MonoBehaviour, IInteractable
    {
        public const string ListenPromptKey = "ui.story.interact_listen";
        public const string TakeTapePromptKey = "ui.story.interact_pick_tape";

        [SerializeField, Tooltip("Sequence to play, e.g. seq.ch03_orlik_tape_02.")]
        private string _sequenceId = string.Empty;

        [SerializeField, Tooltip("Story effect applied the first time, e.g. counter.orlik_tapes+=1. Empty = none.")]
        private string _firstTimeEffect = string.Empty;

        [SerializeField, Tooltip("Tape that is taken along: prompt 'Take recording', object disappears after pickup.")]
        private bool _consumeOnPickup = false;

        [SerializeField, Tooltip("Object hidden after pickup (Consume On Pickup). Empty = this GameObject (then it cannot reappear after loading an older save without a scene reload).")]
        private GameObject _hideTarget = null;

        [SerializeField, Tooltip("Optional source for 3D playback; empty = 2D (log channel).")]
        private Transform _audioAnchor = null;

        [SerializeField, Tooltip("Optional interactable id for story triggers; empty = the sequence id.")]
        private string _interactableId = string.Empty;

        private StoryDirector _director;
        private DocumentArchive _archive;
        private SequencePlayer _player;
        private System.IDisposable _loadSubscription;

        public string SequenceId => _sequenceId;

        public string InteractableId => string.IsNullOrEmpty(_interactableId) ? _sequenceId : _interactableId;

        private void OnEnable()
        {
            if (Game.IsReady)
            {
                Game.Services.TryResolve(out _director);
                Game.Services.TryResolve(out _archive);
                Game.Services.TryResolve(out _player);
                if (_consumeOnPickup && Game.Services.TryResolve(out IEventBus bus))
                {
                    _loadSubscription = bus.Subscribe<LoadCompleted>(OnLoadCompleted);
                }
            }

            if (_director == null)
            {
                Log.Error(StoryLog.Channel, "AudioLogPickup '" + name + "': StoryDirector not available (game not booted?).");
            }

            RefreshConsumedState();
        }

        private void OnDisable()
        {
            _loadSubscription?.Dispose();
            _loadSubscription = null;
        }

        public bool TryGetPrompt(in InteractionRequest request, out InteractionPrompt prompt)
        {
            if (_director == null || string.IsNullOrEmpty(_sequenceId) || IsConsumed() || (_player != null && _player.IsActiveOrQueued(_sequenceId)))
            {
                prompt = default;
                return false;
            }

            prompt = _consumeOnPickup
                ? new InteractionPrompt(InteractionKind.PickUp, TakeTapePromptKey)
                : new InteractionPrompt(InteractionKind.Listen, ListenPromptKey);
            return true;
        }

        public InteractionResult Interact(in InteractionRequest request)
        {
            if (_director == null || IsConsumed())
            {
                return InteractionResult.Failed;
            }

            if (_player != null && _player.IsActiveOrQueued(_sequenceId))
            {
                return InteractionResult.Busy;
            }

            if (!_director.PlayAudioLog(_sequenceId, _firstTimeEffect, _audioAnchor))
            {
                return InteractionResult.Failed;
            }

            RefreshConsumedState();
            return InteractionResult.Success;
        }

        private void OnLoadCompleted(LoadCompleted evt)
        {
            RefreshConsumedState();
        }

        private bool IsConsumed() => _consumeOnPickup && _archive != null && _archive.HasHeard(_sequenceId);

        private void RefreshConsumedState()
        {
            if (!_consumeOnPickup)
            {
                return;
            }

            bool consumed = IsConsumed();
            GameObject target = _hideTarget != null ? _hideTarget : gameObject;
            if (target == gameObject)
            {
                if (consumed)
                {
                    gameObject.SetActive(false);
                }
            }
            else if (target.activeSelf == consumed)
            {
                target.SetActive(!consumed);
            }
        }

        private void OnValidate()
        {
            if (!string.IsNullOrEmpty(_sequenceId) && !HollowScriptParser.IsId(_sequenceId, "seq"))
            {
                Debug.LogWarning("AudioLogPickup '" + name + "': '" + _sequenceId + "' is not a seq.* id.", this);
            }

            if (!string.IsNullOrEmpty(_firstTimeEffect) && !StoryState.TryParseEffect(_firstTimeEffect, out _, out _, out _))
            {
                Debug.LogWarning("AudioLogPickup '" + name + "': invalid effect '" + _firstTimeEffect + "'.", this);
            }
        }
    }
}
