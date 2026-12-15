using System.Collections.Generic;
using HollowBelow.AI.Director;
using HollowBelow.AI.Horror;
using HollowBelow.Gameplay;
using HollowBelow.Gameplay.Doors;
using HollowBelow.Gameplay.Engine;
using UnityEngine;

namespace HollowBelow.AI.Engine
{
    /// <summary>
    /// A place where a visual horror event can be staged (public asset for world-environment). The actor (figure,
    /// silhouette, creature double) is a disabled child that is activated only while its spawn point is NOT visible to
    /// the player, plays its animation (Animator trigger "Play") and is hidden again once the player is not looking.
    /// Nothing ever pops into view.
    /// </summary>
    public sealed class HorrorAnchor : MonoBehaviour
    {
        [SerializeField] private HorrorEventKind _kind = HorrorEventKind.CorridorFigure;
        [SerializeField, Tooltip("Optional tag that HorrorEventDefinition.AnchorTag can require")] private string _tag = string.Empty;
        [SerializeField] private GameObject _actor;
        [SerializeField] private float _minDistance = 8f;
        [SerializeField] private float _maxDistance = 30f;
        [SerializeField, Tooltip("Point that must be inside the player's view when the event starts (corridor end, window)")] private Transform _revealPoint;

        private float _hideAfter;
        private bool _active;

        public HorrorEventKind Kind => _kind;

        public string Tag => _tag;

        public bool IsBusy => _active;

        public Vector3 SpawnPosition => _actor != null ? _actor.transform.position : transform.position;

        public Vector3 RevealPosition => _revealPoint != null ? _revealPoint.position : transform.position;

        public float MinDistance => _minDistance;

        public float MaxDistance => _maxDistance;

        private void OnEnable() => HorrorAnchorRegistry.Instance.Add(this);

        private void OnDisable()
        {
            HorrorAnchorRegistry.Instance.Remove(this);
            Hide();
        }

        public void Stage(float durationSeconds)
        {
            if (_actor == null)
            {
                return;
            }

            _actor.SetActive(true);
            if (_actor.TryGetComponent(out Animator animator))
            {
                animator.SetTrigger("Play");
            }

            _active = true;
            _hideAfter = Time.time + durationSeconds;
        }

        /// <summary>Hides the actor once its time is up and nobody is looking (called by the anchor registry tick).</summary>
        public void TryHide(bool visibleToPlayer)
        {
            if (_active && Time.time >= _hideAfter && !visibleToPlayer)
            {
                Hide();
            }
        }

        private void Hide()
        {
            if (_actor != null)
            {
                _actor.SetActive(false);
            }

            _active = false;
        }
    }

    /// <summary>Active horror anchors (scene objects register themselves).</summary>
    public sealed class HorrorAnchorRegistry
    {
        public static readonly HorrorAnchorRegistry Instance = new HorrorAnchorRegistry();

        private readonly List<HorrorAnchor> _anchors = new List<HorrorAnchor>();

        public IReadOnlyList<HorrorAnchor> Anchors => _anchors;

        public void Add(HorrorAnchor anchor)
        {
            if (!_anchors.Contains(anchor))
            {
                _anchors.Add(anchor);
            }
        }

        public void Remove(HorrorAnchor anchor) => _anchors.Remove(anchor);
    }

    /// <summary>Shared helpers: player view tests through the domain PlayerView rules.</summary>
    public abstract class WorldExecutor : IHorrorExecutor
    {
        protected WorldExecutor(HorrorEventKind kind, IPlayerSignatureSource player, IPerceptionWorld world)
        {
            Kind = kind;
            Player = player;
            World = world;
        }

        public HorrorEventKind Kind { get; }

        protected IPlayerSignatureSource Player { get; }

        protected IPerceptionWorld World { get; }

        public abstract bool CanExecute(HorrorEventDefinition definition, in HorrorSituation situation);

        public abstract bool Execute(HorrorEventDefinition definition, in HorrorSituation situation);

        protected bool Sees(Vector3 point) => Player.TryGetSignature(out PlayerSignature p) && Perception.PlayerView.CanPlayerSee(p, point.ToDomain(), World);

        /// <summary>The point is within the player's view cone (ignores darkness): used for "it will be noticed".</summary>
        protected bool InViewCone(Vector3 point)
        {
            if (!Player.TryGetSignature(out PlayerSignature p))
            {
                return false;
            }

            Vector3 to = point - p.EyePosition.ToUnity();
            to.y = 0f;
            Vector3 forward = p.Forward.ToUnity();
            forward.y = 0f;
            return Vector3.Angle(forward, to) < 40f && World.HasLineOfSight(p.EyePosition, point.ToDomain());
        }
    }

    /// <summary>Corridor figures, shadows behind glass, creature glimpses: staged at matching anchors.</summary>
    public sealed class ApparitionExecutor : WorldExecutor
    {
        private HorrorAnchor _chosen;

        public ApparitionExecutor(HorrorEventKind kind, IPlayerSignatureSource player, IPerceptionWorld world) : base(kind, player, world)
        {
        }

        public override bool CanExecute(HorrorEventDefinition definition, in HorrorSituation situation)
        {
            _chosen = null;
            Vector3 playerPos = situation.PlayerPosition.ToUnity();
            foreach (HorrorAnchor anchor in HorrorAnchorRegistry.Instance.Anchors)
            {
                if (anchor.Kind != Kind || anchor.IsBusy || (!string.IsNullOrEmpty(definition.AnchorTag) && anchor.Tag != definition.AnchorTag))
                {
                    continue;
                }

                float d = Vector3.Distance(playerPos, anchor.SpawnPosition);
                if (d < anchor.MinDistance || d > anchor.MaxDistance)
                {
                    continue;
                }

                // The figure appears out of sight, at a place the player is about to look at.
                if (!Sees(anchor.SpawnPosition + Vector3.up) && InViewCone(anchor.RevealPosition))
                {
                    _chosen = anchor;
                    return true;
                }
            }

            return false;
        }

        public override bool Execute(HorrorEventDefinition definition, in HorrorSituation situation)
        {
            if (_chosen == null)
            {
                return false;
            }

            _chosen.Stage(Mathf.Max(0.5f, definition.Duration));
            _chosen = null;
            return true;
        }
    }

    /// <summary>A door the player opened earlier is quietly closed (or opened) while they are not looking.</summary>
    public sealed class DoorChangeExecutor : WorldExecutor
    {
        private readonly IOpenableRegistry _openables;
        private OpenableModel _chosen;

        public DoorChangeExecutor(IPlayerSignatureSource player, IPerceptionWorld world, IOpenableRegistry openables)
            : base(HorrorEventKind.DoorChange, player, world)
        {
            _openables = openables;
        }

        public override bool CanExecute(HorrorEventDefinition definition, in HorrorSituation situation)
        {
            _chosen = null;
            if (_openables == null)
            {
                return false;
            }

            foreach (OpenableModel door in _openables.All)
            {
                if (door.Kind != OpenableKind.Door || door.IsMoving || door.LastActor != OpenableActor.Player || door.Lock != OpenableLock.None)
                {
                    continue;
                }

                float d = GameplayMath.FlatDistance(door.Position, situation.PlayerPosition);
                if (d < 6f || d > 25f || Sees(door.Position.ToUnity() + Vector3.up * 1.2f))
                {
                    continue;
                }

                _chosen = door;
                return true;
            }

            return false;
        }

        public override bool Execute(HorrorEventDefinition definition, in HorrorSituation situation)
        {
            if (_chosen == null)
            {
                return false;
            }

            _chosen.ScriptSet(!_chosen.IsOpen, false);
            _chosen = null;
            return true;
        }
    }

    /// <summary>
    /// Two variants of a set dressing group (public asset): A is shown normally, B after the change. Swapped only
    /// while unobserved; the player notices it when they come back.
    /// </summary>
    public sealed class EnvironmentVariant : MonoBehaviour
    {
        public static readonly List<EnvironmentVariant> Active = new List<EnvironmentVariant>();

        [SerializeField] private GameObject _variantA;
        [SerializeField] private GameObject _variantB;
        [SerializeField] private string _tag = string.Empty;

        public bool IsChanged { get; private set; }

        public string Tag => _tag;

        private void OnEnable() => Active.Add(this);

        private void OnDisable() => Active.Remove(this);

        public void Swap()
        {
            IsChanged = !IsChanged;
            if (_variantA != null)
            {
                _variantA.SetActive(!IsChanged);
            }

            if (_variantB != null)
            {
                _variantB.SetActive(IsChanged);
            }
        }
    }

    public sealed class EnvironmentChangeExecutor : WorldExecutor
    {
        private EnvironmentVariant _chosen;

        public EnvironmentChangeExecutor(IPlayerSignatureSource player, IPerceptionWorld world) : base(HorrorEventKind.EnvironmentChange, player, world)
        {
        }

        public override bool CanExecute(HorrorEventDefinition definition, in HorrorSituation situation)
        {
            _chosen = null;
            Vector3 p = situation.PlayerPosition.ToUnity();
            foreach (EnvironmentVariant v in EnvironmentVariant.Active)
            {
                if (v.IsChanged || (!string.IsNullOrEmpty(definition.AnchorTag) && v.Tag != definition.AnchorTag))
                {
                    continue;
                }

                float d = Vector3.Distance(p, v.transform.position);
                if (d >= 4f && d <= 30f && !Sees(v.transform.position + Vector3.up * 0.5f))
                {
                    _chosen = v;
                    return true;
                }
            }

            return false;
        }

        public override bool Execute(HorrorEventDefinition definition, in HorrorSituation situation)
        {
            if (_chosen == null)
            {
                return false;
            }

            _chosen.Swap();
            _chosen = null;
            return true;
        }
    }

    /// <summary>
    /// Light flicker and power outage: the grid (definition.PowerGridId) goes dark and returns after the duration
    /// (flicker = several short drops). Lights/doors follow the grid via world-environment's power service.
    /// </summary>
    public sealed class PowerEventExecutor : IHorrorExecutor
    {
        private readonly IPowerPort _power;
        private readonly List<(string grid, float at, bool on)> _schedule = new List<(string, float, bool)>();

        public PowerEventExecutor(HorrorEventKind kind, IPowerPort power)
        {
            Kind = kind;
            _power = power;
        }

        public HorrorEventKind Kind { get; }

        public bool CanExecute(HorrorEventDefinition definition, in HorrorSituation situation) =>
            _power != null && !string.IsNullOrEmpty(definition.PowerGridId) && _power.IsPowered(definition.PowerGridId) && !IsScheduled(definition.PowerGridId);

        public bool Execute(HorrorEventDefinition definition, in HorrorSituation situation)
        {
            float now = Time.time;
            string grid = definition.PowerGridId;
            if (Kind == HorrorEventKind.LightFlicker)
            {
                float t = now;
                for (int i = 0; i < 4; i++)
                {
                    _schedule.Add((grid, t, false));
                    t += 0.08f + 0.05f * i;
                    _schedule.Add((grid, t, true));
                    t += 0.15f + 0.1f * i;
                }
            }
            else
            {
                _schedule.Add((grid, now, false));
                _schedule.Add((grid, now + Mathf.Max(1f, definition.Duration), true));
            }

            return true;
        }

        /// <summary>Applies due power changes (ticked by the AI system).</summary>
        public void Tick()
        {
            float now = Time.time;
            for (int i = 0; i < _schedule.Count; i++)
            {
                (string grid, float at, bool on) = _schedule[i];
                if (at <= now)
                {
                    _power.SetPowered(grid, on);
                    _schedule.RemoveAt(i);
                    i--;
                }
            }
        }

        private bool IsScheduled(string grid)
        {
            foreach ((string g, float _, bool _) in _schedule)
            {
                if (g == grid)
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Starts a chase sequence with the definition's enemy (must be active).</summary>
    public sealed class ChaseExecutor : IHorrorExecutor
    {
        private readonly AIDirector _director;

        public ChaseExecutor(AIDirector director)
        {
            _director = director;
        }

        public HorrorEventKind Kind => HorrorEventKind.ChaseSequence;

        public bool CanExecute(HorrorEventDefinition definition, in HorrorSituation situation) =>
            _director.TryGet(definition.EnemyId, out Brain.EnemyBrain brain) && !brain.IsDisabled && !brain.IsChaseSequence;

        public bool Execute(HorrorEventDefinition definition, in HorrorSituation situation)
        {
            if (!_director.TryGet(definition.EnemyId, out Brain.EnemyBrain brain))
            {
                return false;
            }

            brain.StartChaseSequence();
            return true;
        }
    }
}
