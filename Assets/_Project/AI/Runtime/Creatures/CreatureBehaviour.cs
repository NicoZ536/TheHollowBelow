using HollowBelow.AI.Brain;
using HollowBelow.Contracts.Perception;
using UnityEngine;

namespace HollowBelow.AI.Creatures
{
    /// <summary>
    /// Creature-specific rules layered on the shared brain. Each creature changes perception reactions, which states
    /// it uses, how it moves and when it may attack — not just its looks.
    /// </summary>
    public abstract class CreatureBehaviour
    {
        public abstract CreatureKind Kind { get; }

        public virtual void Attach(EnemyBrain brain)
        {
        }

        /// <summary>Custom stalk behaviour (null = generic <see cref="StalkState"/>).</summary>
        public virtual EnemyState CreateStalkState() => null;

        /// <summary>Called after the senses ran (every perception tick).</summary>
        public virtual void OnPerceptionTick(EnemyBrain brain, float deltaTime)
        {
        }

        /// <summary>Return true if the creature handled the noise itself (the default stimulus is then skipped).</summary>
        public virtual bool OnNoiseHeard(EnemyBrain brain, in NoiseEvent noise, float strength01, Vector3 estimatedPosition) => false;

        public virtual EnemyStateId FilterState(EnemyBrain brain, EnemyStateId proposed) => proposed;

        public virtual bool CanMove(EnemyBrain brain) => true;

        public virtual float SpeedMultiplier(EnemyBrain brain) => 1f;

        public virtual bool CanAttackNow(EnemyBrain brain) => true;

        public virtual void OnAttackFinished(EnemyBrain brain, bool hit)
        {
        }

        /// <summary>State after a search ends without finding the player.</summary>
        public virtual EnemyStateId StateAfterGivingUp(EnemyBrain brain) => brain.Route.Count > 0 ? EnemyStateId.Patrol : EnemyStateId.Idle;

        /// <summary>Per-frame hook after the state ticked (audio rhythms, stress effects).</summary>
        public virtual void Tick(EnemyBrain brain, float deltaTime)
        {
        }

        public static CreatureBehaviour Create(CreatureKind kind)
        {
            switch (kind)
            {
                case CreatureKind.Listener:
                    return new ListenerBehaviour();
                case CreatureKind.Watcher:
                    return new WatcherBehaviour();
                default:
                    return new HunterBehaviour();
            }
        }
    }
}
