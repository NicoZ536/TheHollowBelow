using System;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Ids;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Contracts.Perception;
using HollowBelow.Contracts.Story;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Engine;
using UnityEngine;

namespace HollowBelow.World.Interaction
{
    /// <summary>
    /// Breaker, generator start panel or fuse lever (world-owned machinery, InteractionContracts: "world-environment (switches,
    /// machinery)"). Switching on is loud: publishes a <see cref="NoiseEvent"/> so enemies may come to investigate.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PowerSwitch : MonoBehaviour, IInteractable
    {
        public enum SwitchMode
        {
            TurnOn = 0,
            TurnOff = 1,
            Toggle = 2
        }

        [SerializeField, Tooltip("Stable id, e.g. switch.z6_substation_main (empty = anonymous)")]
        private string _interactableId = string.Empty;

        [SerializeField] private string _gridId = "grid.lab_main";
        [SerializeField] private SwitchMode _mode = SwitchMode.TurnOn;

        [SerializeField, Tooltip("Story flags required to operate (e.g. flag.osei_found).")]
        private string[] _requiredFlags = Array.Empty<string>();

        [SerializeField] private string _labelKey = "ui.interact.operate_switch";
        [SerializeField] private string _blockedReasonKey = "ui.interact.blocked.unknown_procedure";
        [SerializeField, Min(0f)] private float _holdSeconds = 1.5f;

        [SerializeField, Tooltip("sfx.* cue played on success (empty = none)")]
        private string _successCueId = "sfx.breaker_heavy";

        [SerializeField, Tooltip("Audible radius for AI in meters.")]
        private float _noiseRadius = 25f;

        public string InteractableId => _interactableId;

        private void Awake()
        {
            // The interaction system finds IInteractable implementers by physics query on the Interactable layer.
            gameObject.layer = GameLayers.Interactable;
        }

        public bool TryGetPrompt(in InteractionRequest request, out InteractionPrompt prompt)
        {
            if (!Game.IsReady || !Game.Services.TryResolve(out IPowerGridService grid) || IsSatisfied(grid))
            {
                prompt = default;
                return false; // Nothing left to do: no prompt.
            }

            bool blocked = !RequirementsMet();
            prompt = new InteractionPrompt(InteractionKind.Operate, _labelKey, _holdSeconds, blocked, blocked ? _blockedReasonKey : null);
            return true;
        }

        public InteractionResult Interact(in InteractionRequest request)
        {
            if (!Game.IsReady || !Game.Services.TryResolve(out IPowerGridService grid))
            {
                return InteractionResult.Failed;
            }

            if (!RequirementsMet())
            {
                return InteractionResult.Blocked;
            }

            if (IsSatisfied(grid))
            {
                return InteractionResult.Failed;
            }

            bool target = _mode == SwitchMode.TurnOn || (_mode == SwitchMode.Toggle && !grid.IsPowered(_gridId));
            grid.SetPowered(_gridId, target);

            Vector3 position = transform.position;
            if (_successCueId.Length > 0 && Game.Services.TryResolve(out IAudioCueService audio))
            {
                audio.Play(AudioCueRequest.At(_successCueId, position));
            }

            Game.Events.Publish(new NoiseEvent(position, _noiseRadius, NoiseCategory.Machinery, GetInstanceID(), true));
            return InteractionResult.Success;
        }

        private bool IsSatisfied(IPowerGridService grid)
        {
            switch (_mode)
            {
                case SwitchMode.TurnOn: return grid.IsPowered(_gridId);
                case SwitchMode.TurnOff: return !grid.IsPowered(_gridId);
                default: return false;
            }
        }

        private bool RequirementsMet()
        {
            if (_requiredFlags.Length == 0)
            {
                return true;
            }

            if (!Game.Services.TryResolve(out IStoryState story))
            {
                return false;
            }

            for (int i = 0; i < _requiredFlags.Length; i++)
            {
                if (!story.GetFlag(_requiredFlags[i]))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
