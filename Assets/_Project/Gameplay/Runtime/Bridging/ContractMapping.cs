using HollowBelow.Contracts.Health;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Contracts.Perception;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// 1:1 conversions between engine-free domain mirrors (Gameplay/Domain/Common/DomainPorts.cs) and the cross-session
    /// contract types. Enum values are identical by construction (checked by Tests/EditMode/ContractMappingTests).
    /// </summary>
    public static class ContractMapping
    {
        public static Vector3 ToUnity(this Vec3 v) => new Vector3(v.x, v.y, v.z);

        public static Vec3 ToDomain(this Vector3 v) => new Vec3(v.x, v.y, v.z);

        public static Vector2 ToUnity(this Vec2 v) => new Vector2(v.x, v.y);

        public static Vec2 ToDomain(this Vector2 v) => new Vec2(v.x, v.y);

        public static InteractionPrompt ToContract(this in PromptInfo p) =>
            new InteractionPrompt((InteractionKind)(int)p.Kind, p.LabelKey, p.HoldSeconds, p.IsBlocked, p.BlockedReasonKey);

        public static PromptInfo ToDomain(this in InteractionPrompt p) =>
            new PromptInfo((InteractKind)(int)p.Kind, p.LabelKey, p.HoldSeconds, p.IsBlocked, p.BlockedReasonKey);

        public static InteractionResult ToContract(this InteractOutcome o) => (InteractionResult)(int)o;

        public static InteractOutcome ToDomain(this InteractionResult r) => (InteractOutcome)(int)r;

        public static InventoryChangeKind ToContract(this ItemChangeKind k) => (InventoryChangeKind)(int)k;

        public static DamageInfo ToContract(this in DamageSpec d) =>
            new DamageInfo(d.Amount, (DamageType)(int)d.Kind, d.Point.ToUnity(), d.Direction.ToUnity(), d.SourceId);

        public static DamageSpec ToDomain(this in DamageInfo d) =>
            new DamageSpec(d.Amount, (DamageKind)(int)d.Type, d.Point.ToDomain(), d.Direction.ToDomain(), d.SourceId);

        public static InjuryFlags ToContract(this InjuryKinds k) => (InjuryFlags)(int)k;

        public static DamageType ToContract(this DamageKind k) => (DamageType)(int)k;

        public static NoiseEvent ToContract(this in NoiseSignal n) =>
            new NoiseEvent(n.Position.ToUnity(), n.RadiusMeters, (NoiseCategory)(int)n.Kind, n.SourceId, n.FromPlayer);

        public static NoiseSignal ToDomain(this in NoiseEvent n) =>
            new NoiseSignal(n.Position.ToDomain(), n.RadiusMeters, (NoiseKind)(int)n.Category, n.SourceId, n.FromPlayer);

        public static ThreatLevel ToContract(this ThreatTier t) => (ThreatLevel)(int)t;

        public static ThreatTier ToDomain(this ThreatLevel t) => (ThreatTier)(int)t;
    }

    /// <summary>Contract inventory query exposed to domain code.</summary>
    public sealed class ItemQueryFromContract : IItemQuery
    {
        public IInventoryQuery Source { get; set; }

        public bool HasItem(string itemId) => Source != null && Source.HasItem(itemId);

        public int GetCount(string itemId) => Source != null ? Source.GetCount(itemId) : 0;
    }
}
