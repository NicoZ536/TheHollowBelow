using HollowBelow.Contracts.Inventory;
using UnityEngine;

namespace HollowBelow.Contracts.Interaction
{
    public enum InteractionKind
    {
        Use = 0,
        PickUp = 1,
        Open = 2,
        Close = 3,
        Read = 4,
        Listen = 5,
        Hide = 6,
        Inspect = 7,
        Operate = 8
    }

    public enum InteractionResult
    {
        Success = 0,
        Failed = 1,

        /// <summary>Precondition missing (key item, power, story flag). Prompt should already show the blocked reason.</summary>
        Blocked = 2,

        /// <summary>Target is animating/occupied; try again later.</summary>
        Busy = 3
    }

    /// <summary>Who is interacting and from where. Created by the interaction system (gameplay-ai).</summary>
    public readonly struct InteractionRequest
    {
        public InteractionRequest(int interactorId, Vector3 interactorPosition, Vector3 lookDirection, IInventoryQuery inventory)
        {
            InteractorId = interactorId;
            InteractorPosition = interactorPosition;
            LookDirection = lookDirection;
            Inventory = inventory;
        }

        /// <summary>Unity instance id of the interacting actor (player root).</summary>
        public int InteractorId { get; }

        public Vector3 InteractorPosition { get; }

        public Vector3 LookDirection { get; }

        /// <summary>Inventory of the interactor; may be null for non-player interactors.</summary>
        public IInventoryQuery Inventory { get; }
    }

    /// <summary>What the HUD shows for a focused interactable. Text is resolved via ILocalizationService.</summary>
    public readonly struct InteractionPrompt
    {
        public InteractionPrompt(InteractionKind kind, string labelKey, float holdSeconds = 0f, bool isBlocked = false, string blockedReasonKey = null)
        {
            Kind = kind;
            LabelKey = labelKey ?? string.Empty;
            HoldSeconds = holdSeconds < 0f ? 0f : holdSeconds;
            IsBlocked = isBlocked;
            BlockedReasonKey = blockedReasonKey ?? string.Empty;
        }

        public InteractionKind Kind { get; }

        /// <summary>Localization key, e.g. "ui.interact.open_door".</summary>
        public string LabelKey { get; }

        /// <summary>0 = press, &gt;0 = hold duration (accessibility setting may convert holds to presses).</summary>
        public float HoldSeconds { get; }

        public bool IsBlocked { get; }

        /// <summary>Localization key explaining the block, e.g. "ui.interact.blocked.no_power".</summary>
        public string BlockedReasonKey { get; }
    }

    /// <summary>
    /// Implemented by MonoBehaviours on interactable objects (doors, pickups, documents, switches, hiding spots).
    /// Implementers: gameplay-ai (doors, pickups, hiding), story-audio (documents, audio logs), world-environment (switches, machinery).
    /// The interaction system finds implementers via physics query on layer "Interactable".
    /// </summary>
    public interface IInteractable
    {
        /// <summary>Stable id (e.g. "door.z2_ward_a") or empty for anonymous objects. Used by story triggers.</summary>
        string InteractableId { get; }

        /// <summary>Returns false if the object currently offers no interaction (prompt hidden).</summary>
        bool TryGetPrompt(in InteractionRequest request, out InteractionPrompt prompt);

        InteractionResult Interact(in InteractionRequest request);
    }

    /// <summary>Published by the interaction system after every interaction attempt with an identified target.</summary>
    public readonly struct InteractionPerformed
    {
        public InteractionPerformed(string interactableId, InteractionKind kind, InteractionResult result)
        {
            InteractableId = interactableId ?? string.Empty;
            Kind = kind;
            Result = result;
        }

        public string InteractableId { get; }

        public InteractionKind Kind { get; }

        public InteractionResult Result { get; }
    }
}
