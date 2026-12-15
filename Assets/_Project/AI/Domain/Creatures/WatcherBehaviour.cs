using HollowBelow.AI.Brain;
using HollowBelow.AI.Perception;
using HollowBelow.Gameplay;

namespace HollowBelow.AI.Creatures
{
    /// <summary>
    /// THE WATCHER (enemy.watcher, Ines Wahl; STORY_BIBLE §5) — knows where the player is the moment the player looks at
    /// her, and moves only where no attention rests. Under the player's gaze she is a statue; the moment the player turns
    /// away she closes in, almost silently. She watches from darkness at a distance, approaches from behind, attacks only
    /// unseen and withdraws after an attack or when held in the flashlight for too long.
    /// From coupling ≥ 0.75 (ICouplingState) she always knows the player's position.
    /// </summary>
    public sealed class WatcherBehaviour : CreatureBehaviour
    {
        private bool _frozen;
        private float _lightExposure;
        private float _stressAccumulator;
        private float _vocalTimer;

        public override CreatureKind Kind => CreatureKind.Watcher;

        /// <summary>Seconds of being held in the flashlight beam before it withdraws.</summary>
        public float LightToleranceSeconds { get; set; } = 5f;

        /// <summary>Stress per second while the player looks at it (scaled by proximity).</summary>
        public float GazeStressPerSecond { get; set; } = 0.06f;

        public bool IsFrozen => _frozen;

        /// <summary>Someone coupled to the player looks at her: she learns the player's position (no freeze for others' gaze).</summary>
        public void ReportExternalAttention(EnemyBrain brain)
        {
            if (brain.HasPlayer)
            {
                brain.Awareness.ForceDetect(brain.Player.Position, brain.Time);
            }
        }

        public override EnemyState CreateStalkState() => new WatcherStalkState();

        public override void OnPerceptionTick(EnemyBrain brain, float deltaTime)
        {
            // At high coupling the Choir perceives through the player (STORY_BIBLE §3.4, CouplingThresholds).
            if (brain.State != EnemyStateId.Disabled && brain.Environment.CurrentCoupling >= EnemyEnvironment.ChoirPerceivesPlayerThreshold)
            {
                ReportExternalAttention(brain);
            }

            bool observed = brain.IsObservedByPlayer && brain.State != EnemyStateId.Disabled;
            if (observed != _frozen)
            {
                _frozen = observed;
                brain.Presentation.PlayGesture(observed ? "freeze" : "unfreeze");
            }

            if (!observed || !brain.HasPlayer)
            {
                _lightExposure = MathX.Max(0f, _lightExposure - deltaTime * 0.5f);
                return;
            }

            // Being looked at is unsettling; being looked at up close is terrifying.
            float proximity = MathX.Clamp01(1f - brain.DistanceToPlayer / 20f);
            _stressAccumulator += GazeStressPerSecond * (0.3f + proximity) * deltaTime;
            if (_stressAccumulator >= 0.03f)
            {
                brain.Environment.EventBus?.Publish(new StressRaised(_stressAccumulator, "watcher_gaze"));
                _stressAccumulator = 0f;
            }

            // Being looked at tells her exactly where the player is.
            brain.Awareness.ForceDetect(brain.Player.Position, brain.Time);

            PlayerSignature p = brain.Player;
            bool inBeam = p.FlashlightOn && p.FlashlightIntensity01 > 0.3f
                          && Vec3.Angle(p.FlashlightDirection, brain.EyePosition - p.EyePosition) < 15f;
            if (inBeam)
            {
                _lightExposure += deltaTime;
                if (_lightExposure >= LightToleranceSeconds)
                {
                    _lightExposure = 0f;
                    brain.RequestRetreat();
                }
            }
        }

        public override EnemyStateId FilterState(EnemyBrain brain, EnemyStateId proposed)
        {
            // It never runs at the player in plain sight: an open chase becomes stalking.
            if (proposed == EnemyStateId.Chase && !brain.IsChaseSequence)
            {
                return EnemyStateId.Stalk;
            }

            if (proposed == EnemyStateId.Attack && !CanAttackNow(brain) && brain.PlayerFoundIn == null)
            {
                return EnemyStateId.Stalk;
            }

            return proposed;
        }

        public override bool CanMove(EnemyBrain brain) => !_frozen;

        public override bool CanAttackNow(EnemyBrain brain)
        {
            if (!brain.HasPlayer || brain.IsObservedByPlayer || _frozen)
            {
                return false;
            }

            // Only from behind or the side, never face to face.
            Vec3 toWatcher = GameplayMath.Flatten(brain.Agent.Position - brain.Player.Position);
            return Vec3.Angle(GameplayMath.Flatten(brain.Player.Forward), toWatcher) > 80f;
        }

        public override void OnAttackFinished(EnemyBrain brain, bool hit)
        {
            brain.RequestRetreat();
        }

        public override void Tick(EnemyBrain brain, float deltaTime)
        {
            if (_frozen)
            {
                brain.Agent.Stop();
                if (brain.HasPlayer)
                {
                    // Even frozen, the head slowly follows the player.
                    brain.Presentation.SetAgitation(1f);
                }

                return;
            }

            _vocalTimer -= deltaTime;
            if (_vocalTimer <= 0f)
            {
                _vocalTimer = brain.Random.Range(6f, 14f);
                bool close = brain.DistanceToPlayer < 6f;
                brain.Presentation.PlayVocal(close ? "whisper" : "creak", close ? 0.5f : 0.25f);
            }
        }
    }

    /// <summary>
    /// Watcher stalking: alternates between observing from darkness at a distance and approaching from outside the
    /// player's view, closing the gap a few meters at a time.
    /// </summary>
    public sealed class WatcherStalkState : StalkState
    {
        private bool _observing;
        private float _modeTimer;
        private float _repathTimer;

        public bool IsObservingMode => _observing;

        public override void Enter(EnemyBrain brain)
        {
            base.Enter(brain);
            _observing = brain.DistanceToPlayer > 12f && brain.Random.Chance(0.5f);
            _modeTimer = brain.Random.Range(5f, 10f);
            _repathTimer = 0f;
        }

        public override void Tick(EnemyBrain brain, float deltaTime)
        {
            if (!brain.HasPlayer)
            {
                return;
            }

            _modeTimer -= deltaTime;
            if (_modeTimer <= 0f)
            {
                _observing = !_observing && brain.DistanceToPlayer > 8f && brain.Random.Chance(0.4f);
                _modeTimer = _observing ? brain.Random.Range(6f, 12f) : brain.Random.Range(8f, 16f);
                _repathTimer = 0f;
            }

            if (!brain.Behaviour.CanMove(brain))
            {
                return;
            }

            if (_observing)
            {
                brain.Agent.Stop();
                brain.Agent.FaceTowards(brain.Player.Position, 60f, deltaTime);
                return;
            }

            _repathTimer -= deltaTime;
            if (_repathTimer > 0f && brain.Agent.HasPath)
            {
                return;
            }

            _repathTimer = 1.2f;
            float distance = brain.DistanceToPlayer;
            float min = MathX.Max(0.8f, distance - 6f);
            float max = MathX.Max(min + 1f, distance - 2f);
            if (distance <= brain.Profile.Attack.Range + 1.5f)
            {
                // Final approach: step right behind the player.
                Vec3 behind = brain.Player.Position - GameplayMath.Flatten(brain.Player.Forward).normalized * 1f;
                brain.MoveTo(behind, EnemyStateId.Stalk);
                return;
            }

            if (TryFindStalkPosition(brain, min, max, out Vec3 target))
            {
                brain.MoveTo(target, EnemyStateId.Stalk);
            }
        }
    }
}
