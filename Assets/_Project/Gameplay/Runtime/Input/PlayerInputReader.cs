using System;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.Settings;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Events;
using HollowBelow.Core.Settings;
using HollowBelow.Gameplay.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HollowBelow.Gameplay.Engine
{
    public struct ButtonState
    {
        public bool Pressed;
        public bool Held;
        public bool Released;
    }

    /// <summary>All player input of one frame, device-independent (built by <see cref="PlayerInputReader"/>).</summary>
    public struct PlayerInputFrame
    {
        public MovementInput Movement;

        /// <summary>Look delta in degrees for this frame (sensitivity already applied, inversion not).</summary>
        public Vector2 LookDegrees;
        public bool InteractPressed;
        public bool InteractHeld;
        public bool FlashlightPressed;
        public bool InventoryPressed;
        public bool JournalPressed;
        public bool QuickHealPressed;
        public bool HoldBreathHeld;
        public bool UsingGamepad;

        /// <summary>Equipment buttons (field recorder, radio): pressed/released edges and held state.</summary>
        public ButtonState EquipPrimary;
        public ButtonState EquipSecondary;
        public ButtonState EquipToggle;
        public bool CycleDevicePressed;
        public ButtonState Watch;
    }

    /// <summary>
    /// Reads the HollowBelowControls actions (ARCHITECTURE §10.1). The Player map is ignored while
    /// <see cref="IPlayerInputLock"/> is locked; the UI map always stays enabled. Binding overrides persist in
    /// <see cref="SettingKeys.BindingOverrides"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(-200)]
    public sealed class PlayerInputReader : MonoBehaviour
    {
        /// <summary>Degrees per mouse count at sensitivity 1.</summary>
        public const float MouseDegreesPerCount = 0.075f;

        /// <summary>Degrees per second at full stick deflection and sensitivity 1.</summary>
        public const float StickDegreesPerSecond = 160f;

        [SerializeField, Tooltip("Gameplay/Input/HollowBelowControls.inputactions")]
        private InputActionAsset _actions;

        private InputAction _move;
        private InputAction _lookMouse;
        private InputAction _lookStick;
        private InputAction _sprint;
        private InputAction _crouch;
        private InputAction _sneak;
        private InputAction _jump;
        private InputAction _interact;
        private InputAction _flashlight;
        private InputAction _inventory;
        private InputAction _journal;
        private InputAction _quickHeal;
        private InputAction _holdBreath;
        private InputAction _equipPrimary;
        private InputAction _equipSecondary;
        private InputAction _equipToggle;
        private InputAction _cycleDevice;
        private InputAction _watch;
        private IPlayerInputLock _inputLock;
        private ISettingsService _settings;
        private IDisposable _settingSubscription;
        private float _sensitivity = 1f;

        public InputActionAsset Actions => _actions;

        public bool IsReady => _move != null;

        private void Awake()
        {
            if (_actions == null)
            {
                Debug.LogError("[Gameplay] PlayerInputReader has no InputActionAsset assigned (Gameplay/Input/HollowBelowControls.inputactions).", this);
                enabled = false;
                return;
            }

            InputActionMap player = _actions.FindActionMap("Player", true);
            _move = player.FindAction("Move", true);
            _lookMouse = player.FindAction("LookMouse", true);
            _lookStick = player.FindAction("LookStick", true);
            _sprint = player.FindAction("Sprint", true);
            _crouch = player.FindAction("Crouch", true);
            _sneak = player.FindAction("Sneak", true);
            _jump = player.FindAction("Jump", true);
            _interact = player.FindAction("Interact", true);
            _flashlight = player.FindAction("Flashlight", true);
            _inventory = player.FindAction("Inventory", true);
            _journal = player.FindAction("Journal", true);
            _quickHeal = player.FindAction("QuickHeal", true);
            _holdBreath = player.FindAction("HoldBreath", true);
            _equipPrimary = player.FindAction("EquipPrimary", true);
            _equipSecondary = player.FindAction("EquipSecondary", true);
            _equipToggle = player.FindAction("EquipToggle", true);
            _cycleDevice = player.FindAction("CycleDevice", true);
            _watch = player.FindAction("Watch", true);

            if (Game.IsReady)
            {
                Game.Services.TryResolve(out _inputLock);
                Game.Services.TryResolve(out _settings);
                if (_settings != null)
                {
                    string overrides = _settings.GetString(SettingKeys.BindingOverrides, string.Empty);
                    if (!string.IsNullOrEmpty(overrides))
                    {
                        _actions.LoadBindingOverridesFromJson(overrides);
                    }

                    _sensitivity = _settings.GetFloat(SettingKeys.LookSensitivity, 1f);
                    _settingSubscription = Game.Events.Subscribe<SettingChanged>(OnSettingChanged);
                }
            }
        }

        private void OnEnable()
        {
            _actions?.Enable();
        }

        private void OnDisable()
        {
            _actions?.Disable();
        }

        private void OnDestroy()
        {
            _settingSubscription?.Dispose();
        }

        /// <summary>Samples all actions. Returns an empty frame (no movement) while input is locked.</summary>
        public PlayerInputFrame Sample(float deltaTime)
        {
            var frame = new PlayerInputFrame();
            if (!IsReady || (_inputLock != null && _inputLock.IsLocked))
            {
                return frame;
            }

            frame.Movement = new MovementInput
            {
                Move = _move.ReadValue<Vector2>().ToDomain(),
                SprintHeld = _sprint.IsPressed(),
                SprintPressed = _sprint.WasPressedThisFrame(),
                CrouchHeld = _crouch.IsPressed(),
                CrouchPressed = _crouch.WasPressedThisFrame(),
                SneakHeld = _sneak.IsPressed(),
                JumpPressed = _jump.WasPressedThisFrame()
            };

            Vector2 mouse = _lookMouse.ReadValue<Vector2>() * MouseDegreesPerCount;
            Vector2 stick = _lookStick.ReadValue<Vector2>();

            // Quadratic response curve: precise aiming near the center, fast turns at full deflection.
            stick = stick * stick.magnitude * (StickDegreesPerSecond * deltaTime);
            frame.LookDegrees = (mouse + stick) * _sensitivity;
            frame.UsingGamepad = stick.sqrMagnitude > mouse.sqrMagnitude;
            frame.InteractPressed = _interact.WasPressedThisFrame();
            frame.InteractHeld = _interact.IsPressed();
            frame.FlashlightPressed = _flashlight.WasPressedThisFrame();
            frame.InventoryPressed = _inventory.WasPressedThisFrame();
            frame.JournalPressed = _journal.WasPressedThisFrame();
            frame.QuickHealPressed = _quickHeal.WasPressedThisFrame();
            frame.HoldBreathHeld = _holdBreath.IsPressed();
            frame.EquipPrimary = Read(_equipPrimary);
            frame.EquipSecondary = Read(_equipSecondary);
            frame.EquipToggle = Read(_equipToggle);
            frame.CycleDevicePressed = _cycleDevice.WasPressedThisFrame();
            frame.Watch = Read(_watch);
            return frame;
        }

        private static ButtonState Read(InputAction action) => new ButtonState
        {
            Pressed = action.WasPressedThisFrame(),
            Held = action.IsPressed(),
            Released = action.WasReleasedThisFrame()
        };

        /// <summary>Interactive rebinding for the options menu; the result is persisted in the settings.</summary>
        /// <summary>Display string of the first binding of an action for the current device type (HUD key hints).</summary>
        public string BindingLabel(string actionName, bool gamepad)
        {
            InputAction action = _actions != null ? _actions.FindAction(actionName) : null;
            if (action == null)
            {
                return string.Empty;
            }

            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding binding = action.bindings[i];
                bool isGamepad = binding.groups != null && binding.groups.Contains("Gamepad");
                if (!binding.isComposite && isGamepad == gamepad)
                {
                    return action.GetBindingDisplayString(i);
                }
            }

            return string.Empty;
        }

        public bool StartRebind(string actionName, int bindingIndex, Action<bool> completed)
        {
            InputAction action = _actions != null ? _actions.FindAction(actionName) : null;
            if (action == null)
            {
                return false;
            }

            action.Disable();
            action.PerformInteractiveRebinding(bindingIndex)
                .WithCancelingThrough("<Keyboard>/escape")
                .OnComplete(op =>
                {
                    op.Dispose();
                    action.Enable();
                    PersistOverrides();
                    completed?.Invoke(true);
                })
                .OnCancel(op =>
                {
                    op.Dispose();
                    action.Enable();
                    completed?.Invoke(false);
                })
                .Start();
            return true;
        }

        public void ResetBindings()
        {
            if (_actions == null)
            {
                return;
            }

            _actions.RemoveAllBindingOverrides();
            PersistOverrides();
        }

        private void PersistOverrides()
        {
            if (_settings == null)
            {
                return;
            }

            _settings.SetString(SettingKeys.BindingOverrides, _actions.SaveBindingOverridesAsJson());
            _settings.SaveToDisk();
        }

        private void OnSettingChanged(SettingChanged change)
        {
            if (change.Key == SettingKeys.LookSensitivity)
            {
                _sensitivity = _settings.GetFloat(SettingKeys.LookSensitivity, 1f);
            }
        }
    }
}
