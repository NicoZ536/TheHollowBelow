using HollowBelow.AI.Brain;
using HollowBelow.Contracts.Perception;
using HollowBelow.Gameplay;
using UnityEngine;

namespace HollowBelow.AI.Creatures
{
    /// <summary>
    /// THE LISTENER (enemy.listener, Teo Brask; STORY_BIBLE §5) — blind, hunts by hearing only. When it hears something
    /// it stops and holds its breath to listen (falls silent), then creeps towards the sound; it lunges at and grabs loud
    /// noise sources close by. A silent player can stand right next to it. It chases only as long as it keeps hearing
    /// the prey, stops where the sound was, and only attacks what it hears or touches. Its ragged breathing/clicking
    /// speeds up with agitation and stops completely while it listens.
    /// </summary>
    public sealed class ListenerBehaviour : CreatureBehaviour
    {
        private float _listenTimer;
        private float _clickTimer;
        private float _lastPlayerSoundTime = -1000f;
        private float _lastPlayerSoundDistance = float.MaxValue;

        public override CreatureKind Kind => CreatureKind.Listener;

        /// <summary>Seconds without hearing the prey before a chase collapses into a search.</summary>
        public float ChaseMemorySeconds { get; set; } = 2.5f;

        /// <summary>Sounds louder than this within <see cref="LungeDistance"/> cause an instant lunge.</summary>
        public float LungeStrength { get; set; } = 0.45f;

        public float LungeDistance { get; set; } = 4f;

        public bool IsListening => _listenTimer > 0f;

        public override bool OnNoiseHeard(EnemyBrain brain, in NoiseEvent noise, float strength01, Vector3 estimatedPosition)
        {
            if (noise.FromPlayer)
            {
                _lastPlayerSoundTime = brain.Time;
                _lastPlayerSoundDistance = Vector3.Distance(brain.Agent.Position, noise.Position);
            }

            bool engaged = brain.State == EnemyStateId.Chase || brain.State == EnemyStateId.Attack;
            if (noise.FromPlayer && strength01 >= LungeStrength && _lastPlayerSoundDistance <= LungeDistance)
            {
                brain.Awareness.ForceDetect(noise.Position, brain.Time);
                _listenTimer = 0f;
                brain.Presentation.PlayVocal("shriek", 1f);
                return true;
            }

            if (!engaged && strength01 > 0.15f && _listenTimer <= 0f)
            {
                // Freeze, tilt the head, click: the player gets a moment to stop moving.
                _listenTimer = brain.Random.Range(1.2f, 2.4f);
                brain.Agent.Stop();
                brain.Presentation.PlayGesture("listen");
                brain.Presentation.PlayVocal("breath_hold", 0.6f);
            }

            return false;
        }

        public override EnemyStateId FilterState(EnemyBrain brain, EnemyStateId proposed)
        {
            if (proposed == EnemyStateId.Chase && !brain.IsChaseSequence && brain.Time - _lastPlayerSoundTime > ChaseMemorySeconds
                && brain.Time - brain.Awareness.LastStimulusTime > ChaseMemorySeconds)
            {
                // Lost the sound: stop, listen, search a small area.
                brain.Awareness.CalmDown(brain.Profile.Awareness.AlarmedThreshold + 0.05f);
                _listenTimer = brain.Random.Range(1f, 2f);
                brain.Presentation.PlayGesture("listen");
                return EnemyStateId.Search;
            }

            if (proposed == EnemyStateId.Stalk)
            {
                return EnemyStateId.Investigate;
            }

            return proposed;
        }

        public override bool CanMove(EnemyBrain brain)
        {
            if (brain.State == EnemyStateId.Chase)
            {
                // Blind pursuit ends where the sound came from: it stops there and listens instead of bumping into the prey.
                bool atSource = GameplayMath.FlatDistance(brain.Agent.Position, brain.Awareness.LastKnownPosition) < 1.4f;
                return !(atSource && brain.Time - _lastPlayerSoundTime > 0.5f);
            }

            return _listenTimer <= 0f;
        }

        public override bool CanAttackNow(EnemyBrain brain)
        {
            // It needs to hear or feel its prey: a frozen player right next to it is not attacked.
            bool heardRecently = brain.Time - _lastPlayerSoundTime < 1.5f;
            bool touching = brain.DistanceToPlayer <= brain.Profile.Senses.TouchRange;
            return heardRecently || touching;
        }

        public override void OnAttackFinished(EnemyBrain brain, bool hit)
        {
            brain.Awareness.CalmDown(hit ? brain.Profile.Awareness.SuspiciousThreshold + 0.05f : brain.Profile.Awareness.AlarmedThreshold + 0.05f);
            _listenTimer = brain.Random.Range(1.5f, 3f);
        }

        public override void Tick(EnemyBrain brain, float deltaTime)
        {
            if (_listenTimer > 0f)
            {
                _listenTimer -= deltaTime;
                brain.Agent.Stop();
            }

            if (_listenTimer > 0f)
            {
                return; // holding its breath
            }

            // Breathing/click rhythm: slow when calm, rapid when hunting.
            float agitation = brain.State == EnemyStateId.Chase ? 1f : brain.Awareness.Suspicion01;
            _clickTimer -= deltaTime;
            if (_clickTimer <= 0f && brain.State != EnemyStateId.Disabled)
            {
                _clickTimer = Mathf.Lerp(3f, 0.45f, agitation) * brain.Random.Range(0.8f, 1.2f);
                brain.Presentation.PlayVocal("click", 0.4f + agitation * 0.6f);
            }
        }
    }
}
