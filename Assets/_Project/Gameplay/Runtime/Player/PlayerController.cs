using System;
using HollowBelow.Contracts.Audio;
using HollowBelow.Contracts.Health;
using HollowBelow.Contracts.Perception;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.Settings;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Events;
using HollowBelow.Core.Save;
using HollowBelow.Core.Settings;
using HollowBelow.Gameplay.Items;
using HollowBelow.Gameplay.Player;
using HollowBelow.Gameplay.Player.Vitals;
using HollowBelow.Gameplay.Progression;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    public enum PlayerMode
    {
        Free = 0,
        Hiding = 1,
        Seated = 2,
        Inspecting = 3,
        Dead = 4
    }

    /// <summary>
    /// First-person player (ARCHITECTURE §10.2): CharacterController locomotion driven by the domain
    /// <see cref="PlayerMovementModel"/>, vitals, flashlight, footsteps (surface-aware noise + audio), fall damage,
    /// persistence and the IPlayerLocator/IPlayerSpawner registration. Camera motion lives in <see cref="PlayerCameraRig"/>.
    /// One Update for the whole player (no per-object Update elsewhere in the rig).
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    [RequireComponent(typeof(PlayerInputReader))]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-100)]
    public sealed class PlayerController : MonoBehaviour, ISaveable, IDamageable
    {
        public const string SaveSectionKey = "player";

        [SerializeField] private MovementConfig _movement = new MovementConfig();
        [SerializeField] private VitalsConfig _vitals = new VitalsConfig();
        [SerializeField] private FlashlightConfig _flashlight = new FlashlightConfig();
        [SerializeField] private PlayerCameraRig _cameraRig;
        [SerializeField] private FlashlightController _flashlightView;

        [Tooltip("Layers the player stands on and collides with for ceiling checks (WorldStatic, WorldDynamic).")]
        [SerializeField] private LayerMask _environmentMask = (1 << HollowBelow.Contracts.Ids.GameLayers.WorldStatic) | (1 << HollowBelow.Contracts.Ids.GameLayers.WorldDynamic);

        [Tooltip("Seconds between breathing noise events while exhausted.")]
        [SerializeField] private float _breathNoiseInterval = 1f;

        private CharacterController _controller;
        private PlayerInputReader _input;
        private PlayerRegistry _registry;
        private IEventBus _bus;
        private IAudioCueService _audio;
        private ISettingsService _settings;
        private ISaveService _saves;
        private ItemUseService _itemUse;
        private Inventory _inventory;
        private IDisposable _settingSubscription;
        private IDisposable _deathSubscription;
        private IDisposable _deathLock;
        private float _verticalVelocity;
        private bool _wasGrounded = true;
        private float _airborneTopY;
        private float _breathTimer;
        private string _surfaceId = SurfaceAcoustics.DefaultSurface;
        private readonly RaycastHit[] _groundHits = new RaycastHit[4];

        public PlayerMovementModel Movement { get; private set; }

        public PlayerVitals Vitals { get; private set; }

        public FlashlightModel Flashlight { get; private set; }

        public PlayerInputFrame LastInput { get; private set; }

        public PlayerMode Mode { get; private set; }

        public PlayerCameraRig CameraRig => _cameraRig;

        public PlayerInputReader Input => _input;

        public Vector3 Velocity => _controller != null ? _controller.velocity : Vector3.zero;

        public float EyeHeight => Movement != null ? Movement.EyeHeight : 1.68f;

        public string SaveKey => SaveSectionKey;

        public int SaveVersion => 1;

        public bool IsAlive => Vitals != null && Vitals.IsAlive;

        public event Action<PlayerMode, PlayerMode> ModeChanged;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            _input = GetComponent<PlayerInputReader>();
            Movement = new PlayerMovementModel(_movement);

            IDifficultyService difficulty = null;
            if (Game.IsReady)
            {
                _bus = Game.Events;
                Game.Services.TryResolve(out _registry);
                Game.Services.TryResolve(out difficulty);
                Game.Services.TryResolve(out _audio);
                Game.Services.TryResolve(out _settings);
                Game.Services.TryResolve(out _saves);
                Game.Services.TryResolve(out _itemUse);
                Game.Services.TryResolve(out _inventory);
            }
            else
            {
                Debug.LogError("[Gameplay] PlayerController awoke before GameBootstrap; services unavailable.", this);
            }

            Vitals = new PlayerVitals(_vitals, _bus, difficulty);
            Flashlight = new FlashlightModel(_flashlight, difficulty);
            ApplySettings();
            if (_bus != null)
            {
                _settingSubscription = _bus.Subscribe<SettingChanged>(_ => ApplySettings());
                _deathSubscription = _bus.Subscribe<PlayerKilled>(_ => SetMode(PlayerMode.Dead));
            }

            _controller.height = Movement.CurrentHeight;
            _controller.center = new Vector3(0f, Movement.CurrentHeight * 0.5f, 0f);
        }

        private void OnEnable()
        {
            _registry?.Register(this);
            if (_saves != null)
            {
                _saves.Register(this);
                _saves.Register(Vitals);
                _saves.Register(Flashlight);
            }
        }

        private void OnDisable()
        {
            if (_saves != null)
            {
                _saves.Unregister(Flashlight);
                _saves.Unregister(Vitals);
                _saves.Unregister(this);
            }

            _registry?.Unregister(this);
        }

        private void OnDestroy()
        {
            _settingSubscription?.Dispose();
            _deathSubscription?.Dispose();
            _deathLock?.Dispose();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
            {
                return;
            }

            PlayerInputFrame frame = _input.Sample(dt);
            LastInput = frame;
            Vitals.Tick(dt);
            Movement.Impairment = Vitals.Impairment;
            Flashlight.Tick(dt);

            switch (Mode)
            {
                case PlayerMode.Free:
                    TickLocomotion(frame, dt);
                    HandleItemShortcuts(frame);
                    break;
                case PlayerMode.Dead:
                    ApplyGravityOnly(dt);
                    break;
                default:
                    // Hiding/seated/inspecting: the owning component moves the camera; the body stays put.
                    Movement.Halt();
                    HandleFlashlightToggle(frame);
                    break;
            }
        }

        private void LateUpdate()
        {
            if (_cameraRig != null)
            {
                _cameraRig.Apply(this, LastInput, Time.deltaTime);
            }

            if (_flashlightView != null)
            {
                _flashlightView.Apply(Flashlight, Vitals.Stress01, Time.deltaTime);
            }
        }

        /// <summary>Contract IDamageable: hazards and enemies damage the player through this.</summary>
        public void ApplyDamage(in DamageInfo info)
        {
            Vitals.ApplyDamage(info.ToDomain());
        }

        public PlayerPose GetPose()
        {
            Vector3 eye = _cameraRig != null ? _cameraRig.CameraPosition : transform.position + Vector3.up * EyeHeight;
            Vector3 forward = _cameraRig != null ? _cameraRig.CameraForward : transform.forward;
            return new PlayerPose(transform.position, eye, forward, Movement.Stance == PlayerStance.Crouching, Mode == PlayerMode.Hiding);
        }

        /// <summary>Moves the player without physics interpolation (spawn, load, cutscene end).</summary>
        public void Teleport(Vector3 position, Quaternion rotation)
        {
            bool wasEnabled = _controller.enabled;
            _controller.enabled = false;
            transform.SetPositionAndRotation(position, Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            _controller.enabled = wasEnabled;
            _verticalVelocity = 0f;
            _wasGrounded = true;
            Movement.Halt();
            if (_cameraRig != null)
            {
                _cameraRig.SnapTo(rotation.eulerAngles.y, 0f);
            }
        }

        public void SetMode(PlayerMode mode)
        {
            if (Mode == mode)
            {
                return;
            }

            PlayerMode previous = Mode;
            Mode = mode;
            Movement.Halt();
            if (mode == PlayerMode.Dead && _deathLock == null && Game.IsReady && Game.Services.TryResolve(out IPlayerInputLock inputLock))
            {
                _deathLock = inputLock.Acquire("player_dead");
            }
            else if (previous == PlayerMode.Dead && _deathLock != null)
            {
                _deathLock.Dispose();
                _deathLock = null;
            }

            _controller.enabled = mode == PlayerMode.Free || mode == PlayerMode.Dead || mode == PlayerMode.Inspecting;
            ModeChanged?.Invoke(previous, mode);
        }

        /// <summary>Moves the view into an anchor (hiding spot, seat) and restricts interaction to <paramref name="exclusive"/>.</summary>
        public void AttachView(Transform anchor, float yawHalfRange, HollowBelow.Contracts.Interaction.IInteractable exclusive)
        {
            if (_cameraRig != null)
            {
                _cameraRig.EnterAnchor(anchor, yawHalfRange);
            }

            if (TryGetComponent(out PlayerInteractor interactor))
            {
                interactor.SetExclusive(exclusive);
            }
        }

        public void DetachView()
        {
            if (_cameraRig != null)
            {
                _cameraRig.ExitAnchor();
            }

            if (TryGetComponent(out PlayerInteractor interactor))
            {
                interactor.SetExclusive(null);
            }
        }

        /// <summary>Publishes a gameplay noise caused by the player (contract NoiseEvent → AI hearing).</summary>
        public void EmitNoise(Vector3 position, float radius, NoiseCategory category)
        {
            if (radius > 0.05f)
            {
                _bus?.Publish(new NoiseEvent(position, radius, category, gameObject.GetInstanceID(), true));
            }
        }

        public void PlayCue(string cueId, float volume01)
        {
            if (_audio != null && _audio.HasCue(cueId))
            {
                _audio.Play(AudioCueRequest.At(cueId, transform.position, volume01));
            }
        }

        public void Capture(ISaveWriter writer)
        {
            Vector3 p = transform.position;
            writer.WriteFloat("pos.x", p.x);
            writer.WriteFloat("pos.y", p.y);
            writer.WriteFloat("pos.z", p.z);
            writer.WriteFloat("yaw", _cameraRig != null ? _cameraRig.Look.Yaw : transform.eulerAngles.y);
            writer.WriteFloat("pitch", _cameraRig != null ? _cameraRig.Look.Pitch : 0f);
            writer.WriteBool("crouch", Movement.Stance == PlayerStance.Crouching);
            writer.WriteFloat("stamina", Movement.Stamina01);
        }

        public void Restore(ISaveReader reader)
        {
            if (reader.Version == 0)
            {
                Movement.ForceStance(PlayerStance.Standing, true);
                Movement.RestoreStamina(1f);
                SetMode(PlayerMode.Free);
                return;
            }

            var position = new Vector3(reader.GetFloat("pos.x", 0f), reader.GetFloat("pos.y", 0f), reader.GetFloat("pos.z", 0f));
            float yaw = reader.GetFloat("yaw", 0f);
            Teleport(position, Quaternion.Euler(0f, yaw, 0f));
            if (_cameraRig != null)
            {
                _cameraRig.SnapTo(yaw, reader.GetFloat("pitch", 0f));
            }
            Movement.ForceStance(reader.GetBool("crouch", false) ? PlayerStance.Crouching : PlayerStance.Standing, true);
            Movement.RestoreStamina(reader.GetFloat("stamina", 1f));
            SetMode(PlayerMode.Free);
        }

        private void TickLocomotion(in PlayerInputFrame frame, float dt)
        {
            bool grounded = _controller.isGrounded;
            Vector3 horizontal = _controller.velocity;
            horizontal.y = 0f;

            var env = new MovementEnvironment
            {
                IsGrounded = grounded,
                CanStand = CanStandUp(),
                ActualPlanarSpeed = horizontal.magnitude,
                SurfaceNoiseMultiplier = SurfaceAcoustics.NoiseMultiplier(_surfaceId)
            };

            if (grounded && !_wasGrounded)
            {
                float fallHeight = Mathf.Max(0f, _airborneTopY - transform.position.y);
                env.JustLanded = true;
                env.LandingSpeed = Mathf.Sqrt(2f * _movement.Gravity * fallHeight);
            }

            Movement.Tick(frame.Movement, env, dt, out FootstepInfo? step, out float jumpVelocity);

            if (env.JustLanded)
            {
                Vitals.ApplyFallDamage(env.LandingSpeed, transform.position.ToDomain());
                if (_cameraRig != null)
            {
                _cameraRig.OnLanded(env.LandingSpeed);
            }
            }

            if (grounded)
            {
                UpdateSurface();
                _verticalVelocity = jumpVelocity > 0f ? jumpVelocity : -2f; // small stick-to-ground force
            }
            else
            {
                _verticalVelocity -= _movement.Gravity * dt;
            }

            if (!grounded || jumpVelocity > 0f)
            {
                _airborneTopY = grounded ? transform.position.y : Mathf.Max(_airborneTopY, transform.position.y);
            }
            else
            {
                _airborneTopY = transform.position.y;
            }

            if (jumpVelocity > 0f)
            {
                EmitNoise(transform.position, _movement.JumpNoise, NoiseCategory.Footstep);
            }

            _wasGrounded = grounded;

            float yaw = _cameraRig != null ? _cameraRig.Look.Yaw : transform.eulerAngles.y;
            Vector3 planar = GameplayMath.LocalPlanarToWorld(Movement.LocalVelocity, yaw).ToUnity();
            Vector3 motion = (planar + Vector3.up * _verticalVelocity) * dt;
            ApplyCapsuleHeight();
            _controller.Move(motion);

            if (step.HasValue)
            {
                OnFootstep(step.Value);
            }

            _breathTimer -= dt;
            if (Movement.BreathNoiseRadius > 0f && _breathTimer <= 0f)
            {
                _breathTimer = _breathNoiseInterval;
                EmitNoise(transform.position + Vector3.up * EyeHeight, Movement.BreathNoiseRadius, NoiseCategory.Breathing);
            }

            HandleFlashlightToggle(frame);
        }

        private void ApplyGravityOnly(float dt)
        {
            if (!_controller.enabled)
            {
                return;
            }

            _verticalVelocity = _controller.isGrounded ? -2f : _verticalVelocity - _movement.Gravity * dt;
            _controller.Move(Vector3.up * (_verticalVelocity * dt));
        }

        private void OnFootstep(in FootstepInfo step)
        {
            NoiseCategory category = step.IsLanding ? NoiseCategory.Landing : (step.Gait == MovementGait.Sprint ? NoiseCategory.Sprint : NoiseCategory.Footstep);
            EmitNoise(transform.position, step.NoiseRadius, category);
            PlayCue(SurfaceAcoustics.FootstepCue(_surfaceId), Mathf.Lerp(0.25f, 1f, step.Loudness01));
        }

        private void HandleFlashlightToggle(in PlayerInputFrame frame)
        {
            if (!frame.FlashlightPressed || !Flashlight.IsAvailable)
            {
                return;
            }

            // A dead battery is swapped automatically if the player carries one.
            if (Flashlight.IsDepleted && _itemUse != null && _itemUse.TryUse(ItemIds.Battery) == ItemUseResult.Used)
            {
                Flashlight.SetOn(true);
                PlayCue("sfx.flashlight_battery", 0.6f);
                return;
            }

            Flashlight.Toggle();
            PlayCue("sfx.flashlight_click", 0.5f);
        }

        private void HandleItemShortcuts(in PlayerInputFrame frame)
        {
            if (!frame.QuickHealPressed || _itemUse == null || _inventory == null)
            {
                return;
            }

            // Pick the treatment that fits the current condition (bleeding first, then fracture, then health).
            string[] order = Vitals.IsBleeding
                ? QuickHealBleeding
                : (Vitals.HasFracture ? QuickHealFracture : QuickHealDefault);
            foreach (string item in order)
            {
                if (_inventory.HasItem(item) && _itemUse.TryUse(item) == ItemUseResult.Used)
                {
                    PlayCue("sfx.item_use_medical", 0.7f);
                    return;
                }
            }
        }

        private static readonly string[] QuickHealBleeding = { ItemIds.Bandage, ItemIds.Medkit };
        private static readonly string[] QuickHealFracture = { ItemIds.Splint, ItemIds.Painkillers, ItemIds.Medkit };
        private static readonly string[] QuickHealDefault = { ItemIds.Medkit, ItemIds.Bandage, ItemIds.Sedative };

        private bool CanStandUp()
        {
            if (Movement.Stance != PlayerStance.Crouching)
            {
                return true;
            }

            float radius = _controller.radius * 0.95f;
            Vector3 bottom = transform.position + Vector3.up * (Movement.CurrentHeight - radius);
            Vector3 top = transform.position + Vector3.up * (_movement.StandingHeight - radius);
            return !Physics.CheckCapsule(bottom, top, radius, _environmentMask, QueryTriggerInteraction.Ignore);
        }

        private void ApplyCapsuleHeight()
        {
            float height = Movement.CurrentHeight;
            if (Mathf.Abs(_controller.height - height) > 0.001f)
            {
                _controller.height = height;
                _controller.center = new Vector3(0f, height * 0.5f, 0f);
            }
        }

        private void UpdateSurface()
        {
            Vector3 origin = transform.position + Vector3.up * 0.2f;
            int hits = Physics.RaycastNonAlloc(origin, Vector3.down, _groundHits, 0.6f, _environmentMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            int closest = -1;
            for (int i = 0; i < hits; i++)
            {
                if (_groundHits[i].distance < best)
                {
                    best = _groundHits[i].distance;
                    closest = i;
                }
            }

            // Type name differs between Unity versions (PhysicMaterial/PhysicsMaterial): only the asset name is needed.
            var material = closest >= 0 ? _groundHits[closest].collider.sharedMaterial : null;
            _surfaceId = SurfaceAcoustics.SurfaceFromMaterialName(material != null ? material.name : null);
        }

        private void ApplySettings()
        {
            if (_settings == null)
            {
                return;
            }

            Movement.CrouchToggleMode = _settings.GetBool(SettingKeys.CrouchToggle, true);
            Movement.SprintToggleMode = _settings.GetBool(SettingKeys.SprintToggle, false);
            Flashlight.ReduceFlashing = _settings.GetBool(SettingKeys.ReduceFlashing, false);
            if (_cameraRig != null)
            {
                _cameraRig.ApplySettings(_settings);
            }
        }
    }
}
