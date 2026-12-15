using HollowBelow.Contracts.Interaction;
using HollowBelow.Contracts.Perception;
using HollowBelow.Gameplay.Hiding;
using HollowBelow.Gameplay.Player;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// Locker, bed, closet (public asset). The view moves to <see cref="_viewAnchor"/> (a slit or gap) with limited
    /// yaw; the player can hold their breath (HoldBreath action). <see cref="_searchPoint"/> is where enemies stand to
    /// inspect it. Entering in sight of an enemy compromises the spot.
    /// </summary>
    public sealed class HidingSpotInteractable : InteractableBehaviour
    {
        [SerializeField] private HidingSpotKind _kind = HidingSpotKind.Locker;
        [SerializeField, Tooltip("Camera pose inside the hiding spot")] private Transform _viewAnchor;
        [SerializeField, Tooltip("Where the player stands after leaving")] private Transform _exitPoint;
        [SerializeField, Tooltip("Where an enemy stands to open/check it")] private Transform _searchPoint;
        [SerializeField] private float _yawHalfRange = 35f;
        [SerializeField] private HidingConfig _config = new HidingConfig();
        [SerializeField] private string _cuePrefix = "sfx.locker";

        private HidingSpotModel _model;
        private HidingSpotRegistry _registry;
        private PlayerController _occupant;

        public HidingSpotModel Model => _model;

        private void Awake()
        {
            Vector3 search = _searchPoint != null ? _searchPoint.position : transform.position + transform.forward;
            _model = new HidingSpotModel(InteractableId, _kind, transform.position.ToDomain(), search.ToDomain(), _config);
            _registry = Resolve<HidingSpotRegistry>();
        }

        private void OnEnable() => _registry?.Register(_model);

        private void OnDisable()
        {
            if (_occupant != null)
            {
                ForceOut();
            }

            _registry?.Unregister(_model);
        }

        public override bool TryGetPrompt(in InteractionRequest request, out InteractionPrompt prompt)
        {
            bool ok = _model.TryGetPrompt(out PromptInfo p);
            prompt = p.ToContract();
            return ok;
        }

        public override InteractionResult Interact(in InteractionRequest request)
        {
            PlayerController player = Player();
            if (player == null || _viewAnchor == null)
            {
                return InteractionResult.Failed;
            }

            if (_model.State == HidingState.Empty)
            {
                bool quiet = player.Movement.Stance == PlayerStance.Crouching || player.LastInput.Movement.SneakHeld;
                float noise = _model.BeginEnter(quiet);
                if (noise <= 0f)
                {
                    return InteractionResult.Busy;
                }

                _occupant = player;
                player.SetMode(PlayerMode.Hiding);
                player.CameraRig?.EnterAnchor(_viewAnchor, _yawHalfRange);
                player.GetComponent<PlayerInteractor>()?.SetExclusive(this);
                EmitPlayerNoise(noise, NoiseCategory.ObjectImpact);
                PlayCue(_cuePrefix + "_enter", quiet ? 0.4f : 0.9f);
                if (_occupant.TryGetComponent(out PlayerHidingDriver driver))
                {
                    driver.Begin(this);
                }

                return InteractionResult.Success;
            }

            if (_model.BeginExit())
            {
                PlayCue(_cuePrefix + "_exit", 0.6f);
                return InteractionResult.Success;
            }

            return InteractionResult.Busy;
        }

        /// <summary>Called by <see cref="PlayerHidingDriver"/> once per frame while occupied.</summary>
        internal void Drive(float deltaTime, bool holdBreath)
        {
            if (_occupant == null)
            {
                return;
            }

            _model.SetHoldingBreath(holdBreath);
            _model.Tick(deltaTime, _occupant.Vitals.Stress01, out float breathNoise);
            if (breathNoise > 0f)
            {
                _occupant.EmitNoise(_viewAnchor.position, breathNoise, NoiseCategory.Breathing);
            }

            if (_model.State == HidingState.Empty)
            {
                Release();
            }
        }

        /// <summary>Enemy dragged the player out or the spot was unloaded.</summary>
        internal void ForceOut()
        {
            _model.ForceEmpty();
            Release();
        }

        private void Release()
        {
            PlayerController player = _occupant;
            _occupant = null;
            if (player == null)
            {
                return;
            }

            player.CameraRig?.ExitAnchor();
            player.GetComponent<PlayerInteractor>()?.SetExclusive(null);
            Transform exit = _exitPoint != null ? _exitPoint : transform;
            player.Teleport(exit.position, exit.rotation);
            if (player.Mode == PlayerMode.Hiding)
            {
                player.SetMode(PlayerMode.Free);
            }

            if (player.TryGetComponent(out PlayerHidingDriver driver))
            {
                driver.End(this);
            }
        }
    }

    /// <summary>Per-frame hiding logic on the player (hold breath input, breath noise); avoids an Update on every locker.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController))]
    public sealed class PlayerHidingDriver : MonoBehaviour
    {
        private PlayerController _player;
        private HidingSpotInteractable _spot;

        public bool IsHiding => _spot != null;

        public HidingSpotInteractable Spot => _spot;

        private void Awake() => _player = GetComponent<PlayerController>();

        internal void Begin(HidingSpotInteractable spot) => _spot = spot;

        internal void End(HidingSpotInteractable spot)
        {
            if (_spot == spot)
            {
                _spot = null;
            }
        }

        private void Update()
        {
            if (_spot == null)
            {
                return;
            }

            if (_player.Mode == PlayerMode.Dead)
            {
                _spot.ForceOut();
                return;
            }

            _spot.Drive(Time.deltaTime, _player.LastInput.HoldBreathHeld);
        }
    }

    /// <summary>Chair/bench/desk seat: sit down to use a terminal or rest; limited look, interact again to stand up.</summary>
    public sealed class SeatInteractable : InteractableBehaviour
    {
        public const string LabelSit = "ui.interact.sit";
        public const string LabelStand = "ui.interact.stand_up";

        [SerializeField] private Transform _viewAnchor;
        [SerializeField] private Transform _standPoint;
        [SerializeField] private float _yawHalfRange = 70f;

        private PlayerController _seated;

        public override bool TryGetPrompt(in InteractionRequest request, out InteractionPrompt prompt)
        {
            prompt = new InteractionPrompt(InteractionKind.Use, _seated != null ? LabelStand : LabelSit);
            return _viewAnchor != null;
        }

        public override InteractionResult Interact(in InteractionRequest request)
        {
            if (_seated != null)
            {
                PlayerController player = _seated;
                _seated = null;
                player.CameraRig?.ExitAnchor();
                player.GetComponent<PlayerInteractor>()?.SetExclusive(null);
                Transform stand = _standPoint != null ? _standPoint : transform;
                player.Teleport(stand.position, stand.rotation);
                player.SetMode(PlayerMode.Free);
                PlayCue("sfx.chair_stand", 0.5f);
                return InteractionResult.Success;
            }

            PlayerController p = Player();
            if (p == null || p.Mode != PlayerMode.Free)
            {
                return InteractionResult.Failed;
            }

            _seated = p;
            p.SetMode(PlayerMode.Seated);
            p.CameraRig?.EnterAnchor(_viewAnchor, _yawHalfRange);
            PlayCue("sfx.chair_sit", 0.5f);
            return InteractionResult.Success;
        }
    }
}
