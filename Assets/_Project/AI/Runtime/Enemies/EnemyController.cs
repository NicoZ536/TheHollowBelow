using System.Collections.Generic;
using HollowBelow.AI.Brain;
using HollowBelow.AI.Creatures;
using HollowBelow.AI.Director;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Perception;
using HollowBelow.Core.Engine;
using HollowBelow.Gameplay;
using HollowBelow.Gameplay.Engine;
using UnityEngine;
using UnityEngine.AI;

namespace HollowBelow.AI.Engine
{
    /// <summary>
    /// One enemy in the world: NavMeshAgent body + domain <see cref="EnemyBrain"/> (ticked by the AI director, not by
    /// this component) + presentation (animator parameters, creature audio). Colliders belong on layer Enemy (9).
    /// Enemies cannot be killed (ADR-016); the environment may stun them (<see cref="Stun"/>).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [DisallowMultipleComponent]
    public sealed class EnemyController : MonoBehaviour, IEnemyPresentation
    {
        private static readonly int SpeedParam = Animator.StringToHash("Speed");
        private static readonly int StateParam = Animator.StringToHash("State");
        private static readonly int AgitationParam = Animator.StringToHash("Agitation");
        private static readonly int AttackPhaseParam = Animator.StringToHash("AttackPhase");
        private static readonly int AttackTrigger = Animator.StringToHash("Attack");

        [SerializeField, Tooltip("Enemy id (Contracts.Ids.EnemyIds), used by story reactions and NearestEnemyChanged")] private string _enemyId = "enemy.hunter";
        [SerializeField] private EnemyArchetypeAsset _archetype;
        [SerializeField] private PatrolRouteComponent _route;
        [SerializeField, Tooltip("Lair / retreat position (defaults to the spawn position)")] private Transform _home;
        [SerializeField] private Animator _animator;
        [SerializeField, Tooltip("Cue prefix, e.g. sfx.hunter → sfx.hunter_keys, sfx.hunter_radio_ch2")] private string _cuePrefix = "sfx.hunter";
        [SerializeField, Tooltip("Seconds between identical vocals (prevents spam)")] private float _vocalCooldown = 0.25f;

        private readonly HashSet<int> _animatorParams = new HashSet<int>();
        private readonly Dictionary<string, float> _lastVocal = new Dictionary<string, float>();
        private readonly Dictionary<string, string> _cueIds = new Dictionary<string, string>();
        private readonly Dictionary<string, int> _gestureHashes = new Dictionary<string, int>();
        private NavMeshAgent _agent;
        private AIDirector _director;
        private IAudioCueService _audio;
        private bool _registered;
        private PatrolRoute _configuredRoute;
        private EnemyBehaviourState _published;
        private bool _hasPublished;

        public EnemyBrain Brain { get; private set; }

        public string EnemyId => _enemyId;

        private void Awake()
        {
            _agent = GetComponent<NavMeshAgent>();
            _agent.autoBraking = true;
            _agent.stoppingDistance = 0.3f;
            if (_animator != null)
            {
                foreach (AnimatorControllerParameter p in _animator.parameters)
                {
                    _animatorParams.Add(p.nameHash);
                }
            }
        }

        private void Start()
        {
            if (!Game.IsReady || _archetype == null)
            {
                Debug.LogError("[AI] EnemyController '" + name + "' needs services and an archetype.", this);
                enabled = false;
                return;
            }

            Game.Services.TryResolve(out _director);
            Game.Services.TryResolve(out _audio);
            Game.Services.TryResolve(out EnemyEnvironment environment);
            CreatureProfile profile = _archetype.Profile;
            Vector3 home = _home != null ? _home.position : transform.position;
            Brain = new EnemyBrain(_enemyId, profile, CreatureBehaviour.Create(profile.Kind), new NavMeshNavigationAgent(_agent), environment, this,
                new DeterministicRandom(StableHash.Fnv1a(_enemyId) ^ System.Environment.TickCount),
                _configuredRoute ?? (_route != null ? _route.Build() : null), home.ToDomain());
            Register();
            PublishState();
        }

        private void OnEnable()
        {
            if (Brain != null)
            {
                Register();
            }
        }

        private void OnDisable()
        {
            if (_registered && _director != null)
            {
                _director.Unregister(Brain);
                _registered = false;
            }
        }

        /// <summary>Configures a marker-spawned instance before it is activated (id and patrol route from world data).</summary>
        public void Configure(string enemyId, PatrolRoute route)
        {
            _enemyId = enemyId;
            _configuredRoute = route;
        }

        /// <summary>Environment stun (electrified floor, collapsing shelf). Enemies cannot be killed.</summary>
        public void Stun(float seconds) => Brain?.Stun(seconds);

        public void OnStateChanged(EnemyStateId previous, EnemyStateId current)
        {
            SetInt(StateParam, (int)current);
            PublishState();
        }

        /// <summary>
        /// Contracts EnemyStateChanged (ADR-029): story-audio drives breathing/vocals from it. The Listener's listening
        /// pause is reported as <see cref="EnemyBehaviourState.Listen"/> (it holds its breath).
        /// </summary>
        private void PublishState()
        {
            if (Brain == null || !Game.IsReady)
            {
                return;
            }

            EnemyBehaviourState current = Brain.Behaviour is ListenerBehaviour listener && listener.IsListening
                ? EnemyBehaviourState.Listen
                : (EnemyBehaviourState)(int)Brain.State;
            if (_hasPublished && current == _published)
            {
                return;
            }

            EnemyBehaviourState previous = _hasPublished ? _published : current;
            _published = current;
            _hasPublished = true;
            Game.Events.Publish(new EnemyStateChanged(gameObject.GetInstanceID(), _archetype.ArchetypeId, previous, current, transform));
        }

        public void PlayGesture(string gestureId)
        {
            if (!_gestureHashes.TryGetValue(gestureId, out int hash))
            {
                hash = Animator.StringToHash("Gesture_" + gestureId);
                _gestureHashes[gestureId] = hash;
            }

            if (_animator != null && _animatorParams.Contains(hash))
            {
                _animator.SetTrigger(hash);
            }
        }

        public void OnAttackPhase(string patternId, AttackPhase phase)
        {
            SetInt(AttackPhaseParam, (int)phase);
            if (phase == AttackPhase.Windup && _animator != null && _animatorParams.Contains(AttackTrigger))
            {
                _animator.SetTrigger(AttackTrigger);
            }

            if (phase == AttackPhase.Windup)
            {
                PlayVocal(patternId, 1f);
            }
        }

        public void PlayVocal(string vocalId, float intensity01)
        {
            if (_audio == null || string.IsNullOrEmpty(vocalId))
            {
                return;
            }

            float now = Time.time;
            if (_lastVocal.TryGetValue(vocalId, out float last) && now - last < _vocalCooldown)
            {
                return;
            }

            _lastVocal[vocalId] = now;
            if (!_cueIds.TryGetValue(vocalId, out string cue))
            {
                cue = _cuePrefix + "_" + vocalId;
                _cueIds[vocalId] = cue;
            }

            if (_audio.HasCue(cue))
            {
                _audio.Play(AudioCueRequest.Attached(cue, transform, Mathf.Clamp01(intensity01)));
            }
        }

        public void SetAgitation(float agitation01)
        {
            PublishState(); // catches Listen <-> state changes that are not brain state transitions
            SetFloat(AgitationParam, agitation01);
            SetFloat(SpeedParam, _agent.velocity.magnitude);
        }

        private void Register()
        {
            if (!_registered && _director != null && Brain != null)
            {
                _registered = _director.Register(Brain);
            }
        }

        private void SetInt(int hash, int value)
        {
            if (_animator != null && _animatorParams.Contains(hash))
            {
                _animator.SetInteger(hash, value);
            }
        }

        private void SetFloat(int hash, float value)
        {
            if (_animator != null && _animatorParams.Contains(hash))
            {
                _animator.SetFloat(hash, value);
            }
        }
    }
}
