using System;

// Engine-free mirrors of the cross-session contracts (HollowBelow.Contracts 0.1.0).
// Domain assemblies may only reference HollowBelow.Core (ARCHITECTURE §3.2), so the Runtime layer adapts these ports
// to the contract types 1:1 (Runtime/Bridging/ContractMapping.cs). Enum values are kept identical to the contracts.
namespace HollowBelow.Gameplay
{
    /// <summary>Mirror of Contracts.Interaction.InteractionKind.</summary>
    public enum InteractKind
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

    /// <summary>Mirror of Contracts.Interaction.InteractionResult.</summary>
    public enum InteractOutcome
    {
        Success = 0,
        Failed = 1,
        Blocked = 2,
        Busy = 3
    }

    /// <summary>Mirror of Contracts.Interaction.InteractionPrompt.</summary>
    public readonly struct PromptInfo
    {
        public PromptInfo(InteractKind kind, string labelKey, float holdSeconds = 0f, bool isBlocked = false, string blockedReasonKey = null)
        {
            Kind = kind;
            LabelKey = labelKey ?? string.Empty;
            HoldSeconds = holdSeconds < 0f ? 0f : holdSeconds;
            IsBlocked = isBlocked;
            BlockedReasonKey = blockedReasonKey ?? string.Empty;
        }

        public InteractKind Kind { get; }

        public string LabelKey { get; }

        public float HoldSeconds { get; }

        public bool IsBlocked { get; }

        public string BlockedReasonKey { get; }
    }

    /// <summary>Read-only item view (mirror of Contracts.Inventory.IInventoryQuery).</summary>
    public interface IItemQuery
    {
        bool HasItem(string itemId);

        int GetCount(string itemId);
    }

    /// <summary>Item store (mirror of Contracts.Inventory.IInventoryService).</summary>
    public interface IItemStore : IItemQuery
    {
        bool TryAdd(string itemId, int count = 1);

        bool TryRemove(string itemId, int count = 1);
    }

    /// <summary>Mirror of Contracts.Inventory.InventoryChangeKind.</summary>
    public enum ItemChangeKind
    {
        Added = 0,
        Removed = 1,
        Used = 2
    }

    /// <summary>Mirror of Contracts.Health.DamageType.</summary>
    public enum DamageKind
    {
        Blunt = 0,
        Laceration = 1,
        Bite = 2,
        Fall = 3,
        Burn = 4,
        Electric = 5,
        Toxic = 6,
        Crush = 7,
        Scripted = 8
    }

    /// <summary>Mirror of Contracts.Health.InjuryFlags.</summary>
    [Flags]
    public enum InjuryKinds
    {
        None = 0,
        Bleeding = 1 << 0,
        Fracture = 1 << 1,
        Concussion = 1 << 2,
        Burn = 1 << 3
    }

    /// <summary>Mirror of Contracts.Health.DamageInfo.</summary>
    public readonly struct DamageSpec
    {
        public DamageSpec(float amount, DamageKind kind, Vec3 point, Vec3 direction, int sourceId)
        {
            Amount = amount < 0f ? 0f : amount;
            Kind = kind;
            Point = point;
            Direction = direction;
            SourceId = sourceId;
        }

        public float Amount { get; }

        public DamageKind Kind { get; }

        public Vec3 Point { get; }

        public Vec3 Direction { get; }

        public int SourceId { get; }
    }

    /// <summary>Something that takes damage (mirror of Contracts.Health.IDamageable).</summary>
    public interface IDamageTarget
    {
        bool IsAlive { get; }

        void ApplyDamage(in DamageSpec damage);
    }

    /// <summary>Mirror of Contracts.Perception.NoiseCategory.</summary>
    public enum NoiseKind
    {
        Footstep = 0,
        Sprint = 1,
        Landing = 2,
        ObjectImpact = 3,
        Door = 4,
        Breathing = 5,
        Voice = 6,
        Machinery = 7,
        Distraction = 8,
        Scripted = 9
    }

    /// <summary>Gameplay-relevant sound (mirror of Contracts.Perception.NoiseEvent).</summary>
    public readonly struct NoiseSignal
    {
        public NoiseSignal(Vec3 position, float radiusMeters, NoiseKind kind, int sourceId, bool fromPlayer)
        {
            Position = position;
            RadiusMeters = radiusMeters < 0f ? 0f : radiusMeters;
            Kind = kind;
            SourceId = sourceId;
            FromPlayer = fromPlayer;
        }

        public Vec3 Position { get; }

        public float RadiusMeters { get; }

        public NoiseKind Kind { get; }

        public int SourceId { get; }

        public bool FromPlayer { get; }
    }

    /// <summary>Mirror of Contracts.Perception.ThreatLevel.</summary>
    public enum ThreatTier
    {
        None = 0,
        Suspicious = 1,
        Searching = 2,
        Hunting = 3
    }

    /// <summary>Facility power (adapted from Contracts.World.IPowerGridService).</summary>
    public interface IPowerPort
    {
        bool IsPowered(string gridId);

        void SetPowered(string gridId, bool powered);
    }

    /// <summary>Narrative flags (adapted from Contracts.Story.IStoryState).</summary>
    public interface IFlagPort
    {
        bool GetFlag(string flagId);

        void SetFlag(string flagId, bool value);
    }

    // ------------------------------------------------------------------ domain events
    // Published on the Core event bus by domain code. Runtime/Bridging/ContractEventBridge republishes them as the
    // corresponding contract events, so other sessions only ever see Contracts types.

    /// <summary>→ Contracts.Perception.NoiseEvent</summary>
    public readonly struct NoiseEmitted
    {
        public NoiseEmitted(in NoiseSignal noise)
        {
            Noise = noise;
        }

        public NoiseSignal Noise { get; }
    }

    /// <summary>→ Contracts.Health.StressImpulse</summary>
    public readonly struct StressRaised
    {
        public StressRaised(float amount01, string reasonId)
        {
            Amount01 = amount01;
            ReasonId = reasonId ?? string.Empty;
        }

        public float Amount01 { get; }

        public string ReasonId { get; }
    }

    /// <summary>→ Contracts.Inventory.InventoryChanged</summary>
    public readonly struct ItemsChanged
    {
        public ItemsChanged(string itemId, ItemChangeKind kind, int delta, int newCount)
        {
            ItemId = itemId ?? string.Empty;
            Kind = kind;
            Delta = delta;
            NewCount = newCount;
        }

        public string ItemId { get; }

        public ItemChangeKind Kind { get; }

        public int Delta { get; }

        public int NewCount { get; }
    }

    /// <summary>→ Contracts.Health.PlayerVitalsChanged</summary>
    public readonly struct VitalsUpdated
    {
        public VitalsUpdated(float health01, float stress01, InjuryKinds injuries)
        {
            Health01 = health01;
            Stress01 = stress01;
            Injuries = injuries;
        }

        public float Health01 { get; }

        public float Stress01 { get; }

        public InjuryKinds Injuries { get; }
    }

    /// <summary>→ Contracts.Health.PlayerDied</summary>
    public readonly struct PlayerKilled
    {
        public PlayerKilled(DamageKind cause, int sourceId)
        {
            Cause = cause;
            SourceId = sourceId;
        }

        public DamageKind Cause { get; }

        public int SourceId { get; }
    }

    /// <summary>→ Contracts.Player.CameraImpulseRequested</summary>
    public readonly struct CameraShakeRequested
    {
        public CameraShakeRequested(float intensity01, float durationSeconds)
        {
            Intensity01 = intensity01;
            DurationSeconds = durationSeconds;
        }

        public float Intensity01 { get; }

        public float DurationSeconds { get; }
    }

    /// <summary>→ Contracts.Audio.HearingImpairmentRequested</summary>
    public readonly struct HearingDamaged
    {
        public HearingDamaged(float intensity01, float durationSeconds)
        {
            Intensity01 = intensity01;
            DurationSeconds = durationSeconds;
        }

        public float Intensity01 { get; }

        public float DurationSeconds { get; }
    }

    /// <summary>→ Contracts.Interaction.InteractionPerformed</summary>
    public readonly struct InteractionDone
    {
        public InteractionDone(string targetId, InteractKind kind, InteractOutcome outcome)
        {
            TargetId = targetId ?? string.Empty;
            Kind = kind;
            Outcome = outcome;
        }

        public string TargetId { get; }

        public InteractKind Kind { get; }

        public InteractOutcome Outcome { get; }
    }

    /// <summary>→ Contracts.Story.StoryTriggerActivated (puzzle outcomes that advance the story).</summary>
    public readonly struct StoryTriggerRaised
    {
        public StoryTriggerRaised(string triggerId)
        {
            TriggerId = triggerId ?? string.Empty;
        }

        public string TriggerId { get; }
    }

    /// <summary>→ Contracts.Perception.ThreatLevelChanged</summary>
    public readonly struct ThreatTierChanged
    {
        public ThreatTierChanged(ThreatTier previous, ThreatTier current)
        {
            Previous = previous;
            Current = current;
        }

        public ThreatTier Previous { get; }

        public ThreatTier Current { get; }
    }
}
