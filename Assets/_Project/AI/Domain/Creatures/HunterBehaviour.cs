using HollowBelow.AI.Brain;

using HollowBelow.Gameplay;

namespace HollowBelow.AI.Creatures
{
    /// <summary>
    /// THE HUNTER (enemy.hunter, Rasmus Tell; STORY_BIBLE §5) — patrols and hunts, and is loud doing it (keys, baton,
    /// shoulder radio channel 2): the player can hear him coming. Sight and hearing, fast, checks doors on his rounds,
    /// breaks through barricades, follows the player's trail and checks hiding spots. Sometimes shadows the player before
    /// committing to a chase; after a long fruitless search he may withdraw.
    /// </summary>
    public sealed class HunterBehaviour : CreatureBehaviour
    {
        private readonly System.Collections.Generic.List<HollowBelow.Gameplay.Doors.OpenableModel> _doors = new System.Collections.Generic.List<HollowBelow.Gameplay.Doors.OpenableModel>();
        private float _stalkUntil = -1f;
        private bool _stalkDecided;
        private float _keysTimer;
        private float _radioTimer = 20f;
        private float _doorCheckCooldown;

        public override CreatureKind Kind => CreatureKind.Hunter;

        public float StalkChance { get; set; } = 0.4f;

        public float RetreatAfterSearchChance { get; set; } = 0.5f;

        public bool IsStalking => _stalkUntil > 0f;

        public override EnemyStateId FilterState(EnemyBrain brain, EnemyStateId proposed)
        {
            bool engaged = brain.State == EnemyStateId.Chase || brain.State == EnemyStateId.Attack;
            if (proposed == EnemyStateId.Chase && !engaged && !brain.IsChaseSequence)
            {
                if (!_stalkDecided)
                {
                    _stalkDecided = true;
                    if (brain.DistanceToPlayer > 8f && brain.Random.Chance(StalkChance))
                    {
                        _stalkUntil = brain.Time + brain.Random.Range(6f, 14f);
                    }
                }

                bool playerNoticedIt = brain.ObservedSeconds > 1f;
                bool tooClose = brain.DistanceToPlayer < 5f;
                if (_stalkUntil > brain.Time && !playerNoticedIt && !tooClose)
                {
                    return EnemyStateId.Stalk;
                }

                _stalkUntil = -1f;
            }

            if (proposed != EnemyStateId.Chase && proposed != EnemyStateId.Stalk && proposed != EnemyStateId.Attack)
            {
                _stalkDecided = false;
                _stalkUntil = -1f;
            }

            return proposed;
        }

        public override EnemyStateId StateAfterGivingUp(EnemyBrain brain)
        {
            if (brain.Random.Chance(RetreatAfterSearchChance))
            {
                brain.RequestRetreat();
                return EnemyStateId.Retreat;
            }

            return base.StateAfterGivingUp(brain);
        }

        public override void OnAttackFinished(EnemyBrain brain, bool hit)
        {
            if (hit)
            {
                brain.Presentation.PlayVocal("snarl", 0.8f);
            }
        }

        public override void Tick(EnemyBrain brain, float deltaTime)
        {
            if (brain.State == EnemyStateId.Disabled)
            {
                return;
            }

            // Audible presence: keys and baton while walking, radio chatter now and then.
            bool moving = brain.Agent.Velocity.sqrMagnitude > 0.25f;
            _keysTimer -= deltaTime;
            if (moving && _keysTimer <= 0f)
            {
                _keysTimer = brain.State == EnemyStateId.Chase ? 0.35f : brain.Random.Range(0.8f, 1.6f);
                brain.Presentation.PlayVocal("keys", brain.State == EnemyStateId.Chase ? 1f : 0.6f);
            }

            _radioTimer -= deltaTime;
            if (_radioTimer <= 0f)
            {
                _radioTimer = brain.Random.Range(25f, 60f);
                brain.Presentation.PlayVocal("radio_ch2", 0.7f);
            }

            // On his rounds he tries closed doors he passes.
            _doorCheckCooldown -= deltaTime;
            if (brain.State == EnemyStateId.Patrol && _doorCheckCooldown <= 0f && brain.Environment.Openables != null)
            {
                _doorCheckCooldown = 3f;
                brain.Environment.Openables.FindDoorsNear(brain.Agent.Position, 2.5f, _doors);
                foreach (HollowBelow.Gameplay.Doors.OpenableModel door in _doors)
                {
                    if (!door.IsOpen && brain.Random.Chance(0.35f))
                    {
                        brain.Presentation.PlayGesture("check_door");
                        door.EnemyPush(0f);
                        _doorCheckCooldown = brain.Random.Range(15f, 30f);
                        break;
                    }
                }
            }
        }

        public override float SpeedMultiplier(EnemyBrain brain)
        {
            // Short bursts during a chase make the pursuit feel alive rather than mechanical.
            if (brain.State != EnemyStateId.Chase)
            {
                return 1f;
            }

            float burst = MathX.PerlinNoise(brain.Time * 0.6f, 4.2f);
            return burst > 0.7f ? 1.12f : 1f;
        }
    }
}
