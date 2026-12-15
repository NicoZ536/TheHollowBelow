using System.Collections.Generic;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Contracts.Perception;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Save;
using HollowBelow.Core.Ticking;
using HollowBelow.Gameplay.Doors;
using HollowBelow.Gameplay.Player;
using UnityEngine;
using UnityEngine.AI;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// Ticks all openable models and moves their visuals while they change (one ITickable for every door/drawer
    /// instead of an Update per object, ARCHITECTURE §4.4).
    /// </summary>
    public sealed class OpenableAnimator : ITickable
    {
        private readonly List<OpenableInteractable> _views = new List<OpenableInteractable>();

        public void Add(OpenableInteractable view)
        {
            if (!_views.Contains(view))
            {
                _views.Add(view);
            }
        }

        public void Remove(OpenableInteractable view) => _views.Remove(view);

        public void Tick(float deltaTime)
        {
            for (int i = 0; i < _views.Count; i++)
            {
                _views[i].Step(deltaTime);
            }
        }
    }

    /// <summary>
    /// Door, hatch, drawer or cabinet (public asset for world-environment). Hinged kinds rotate <see cref="_moving"/>
    /// around local Y by <see cref="_openAngle"/>; drawers slide by <see cref="_slide"/>. Locks: key (item), jammed
    /// (crowbar), barricaded, sealed (puzzle/story), optional power grid. Opening while sneaking/crouched is quiet.
    /// Enemies open/break it through the shared <see cref="IOpenableRegistry"/>. State is saved under "openable.&lt;id&gt;".
    /// </summary>
    public sealed class OpenableInteractable : InteractableBehaviour, ISaveable
    {
        [Header("Kind & motion")]
        [SerializeField] private OpenableKind _kind = OpenableKind.Door;
        [SerializeField, Tooltip("Hinge or drawer body that moves.")] private Transform _moving;
        [SerializeField, Tooltip("Hinged kinds: degrees when fully open (sign = direction).")] private float _openAngle = 95f;
        [SerializeField, Tooltip("Drawers: local offset when fully open.")] private Vector3 _slide = new Vector3(0f, 0f, 0.4f);
        [SerializeField] private bool _startsOpen;

        [Header("Lock")]
        [SerializeField, Tooltip("Connection id in FacilityLayout.json (ADR-030). Empty = the interactable id (door ids equal connection ids, docs/systems/world.md §6.1). Layout lock data overrides the fields below.")]
        private string _connectionId = string.Empty;
        [SerializeField] private OpenableLock _lock = OpenableLock.None;
        [SerializeField, Tooltip("item.* key for OpenableLock.Key")] private string _keyItemId = string.Empty;
        [SerializeField] private bool _consumeKey;
        [SerializeField, Tooltip("grid.* - electric doors only move with power")] private string _powerGridId = string.Empty;
        [SerializeField, Tooltip("Hunter can break the lock/barricade")] private bool _breakable;
        [SerializeField] private bool _playerCanClose = true;

        [Header("Feel")]
        [SerializeField] private OpenableConfig _config = new OpenableConfig();
        [SerializeField, Tooltip("Cue prefix, e.g. sfx.door_wood → sfx.door_wood_open/_close/_rattle/_force/_break")] private string _cuePrefix = "sfx.door_wood";
        [SerializeField, Tooltip("Optional: carved obstacle while impassable for enemies")] private NavMeshObstacle _obstacle;

        private OpenableModel _model;
        private Quaternion _closedRotation;
        private Vector3 _closedPosition;
        private float _shownOpenness = -1f;
        private OpenableRegistry _registry;
        private OpenableAnimator _animator;
        private ISaveService _saves;

        public OpenableModel Model => _model;

        public string SaveKey => _model != null ? _model.SaveKey : "openable." + InteractableId;

        public int SaveVersion => _model != null ? _model.SaveVersion : 1;

        private void Awake()
        {
            if (_moving == null)
            {
                _moving = transform;
            }

            _closedRotation = _moving.localRotation;
            _closedPosition = _moving.localPosition;
            IInventoryService inventory = Resolve<IInventoryService>();
            InventoryService store = inventory as InventoryService;
            _model = new OpenableModel(InteractableId, _kind, transform.position.ToDomain(), _config, Bus, Resolve<IPowerPort>(), store != null ? store.Model : null,
                Resolve<IFlagPort>())
            {
                Lock = _lock,
                KeyItemId = _keyItemId,
                ConsumeKey = _consumeKey,
                PowerGridId = _powerGridId,
                Breakable = _breakable,
                PlayerCanClose = _playerCanClose
            };
            if (_startsOpen)
            {
                _model.ScriptSet(true, true);
            }

            _registry = Resolve<OpenableRegistry>();
            _animator = Resolve<OpenableAnimator>();
            _saves = Resolve<ISaveService>();
            ApplyLayoutLock();
        }

        /// <summary>Single source of lock data: FacilityLayout via IWorldLayoutQuery (world-environment).</summary>
        private void ApplyLayoutLock()
        {
            bool explicitId = !string.IsNullOrEmpty(_connectionId);
            string connection = explicitId ? _connectionId : InteractableId;
            IWorldLayoutQuery layout = Resolve<IWorldLayoutQuery>();
            if (string.IsNullOrEmpty(connection) || layout == null)
            {
                return;
            }

            if (!layout.TryGetLock(connection, out IReadOnlyList<string> items, out IReadOnlyList<string> flags, out IReadOnlyList<string> grids))
            {
                if (explicitId)
                {
                    Debug.LogWarning("[Gameplay] Connection '" + connection + "' not found in the facility layout; using inspector lock data.", this);
                }

                return;
            }

            _model.Lock = items.Count > 0 ? OpenableLock.Key : OpenableLock.None;
            _model.KeyItemId = items.Count > 0 ? items[0] : string.Empty;
            _model.PowerGridId = grids.Count > 0 ? grids[0] : string.Empty;
            _model.SetRequiredFlags(flags);
            if (items.Count > 1 || grids.Count > 1)
            {
                Debug.LogWarning("[Gameplay] Connection '" + connection + "': only the first item/grid requirement is supported.", this);
            }
        }

        private void OnEnable()
        {
            _registry?.Register(_model);
            _animator?.Add(this);
            if (_saves != null && HasValidId)
            {
                _saves.Register(this);
            }

            Step(0f);
        }

        private void OnDisable()
        {
            if (_saves != null && HasValidId)
            {
                _saves.Unregister(this);
            }

            _animator?.Remove(this);
            _registry?.Unregister(_model);
        }

        public override bool TryGetPrompt(in InteractionRequest request, out InteractionPrompt prompt)
        {
            bool ok = _model.TryGetPrompt(Items(request), out PromptInfo p);
            prompt = p.ToContract();
            return ok;
        }

        public override InteractionResult Interact(in InteractionRequest request)
        {
            PlayerController player = Player();
            bool quiet = player != null && (player.Movement.Stance == PlayerStance.Crouching || player.LastInput.Movement.SneakHeld);
            OpenableActionResult result = _model.PlayerInteract(Items(request), quiet);
            if (!string.IsNullOrEmpty(result.AudioCue))
            {
                PlayCue(_cuePrefix + "_" + result.AudioCue, quiet ? 0.35f : 1f);
            }

            EmitPlayerNoise(result.NoiseRadius, NoiseCategory.Door);
            return result.Result.ToContract();
        }

        /// <summary>Advances the model and updates the visual only when the openness changed.</summary>
        public void Step(float deltaTime)
        {
            _model.Tick(deltaTime);
            float openness = _model.Openness;
            if (Mathf.Approximately(openness, _shownOpenness))
            {
                return;
            }

            _shownOpenness = openness;
            if (_kind == OpenableKind.Drawer)
            {
                _moving.localPosition = _closedPosition + _slide * openness;
            }
            else
            {
                _moving.localRotation = _closedRotation * Quaternion.Euler(0f, _openAngle * openness, 0f);
            }

            if (_obstacle != null)
            {
                // Locked non-breakable doors are walls for navigation; unlocked/breakable ones are opened by enemies.
                bool impassable = !_model.IsPassable && _model.Lock != OpenableLock.None && !_model.Breakable;
                _obstacle.carving = impassable;
                _obstacle.enabled = !_model.IsPassable;
            }
        }

        public void Capture(ISaveWriter writer) => _model.Capture(writer);

        public void Restore(ISaveReader reader)
        {
            _model.Restore(reader);
            _shownOpenness = -1f;
            Step(0f);
        }
    }
}
