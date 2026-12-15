using HollowBelow.Contracts.Inventory;
using HollowBelow.Contracts.Player;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Events;
using HollowBelow.Gameplay.Items;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// Equipment input (ADR-024): the player selects a device (field recorder, radio) and operates it with the
    /// Primary/Secondary/Toggle buttons. gameplay-ai only owns inventory, selection and input; story-audio implements the
    /// devices and listens to <see cref="EquipmentUsed"/>. Press = Started, release = Performed; if the input lock engages
    /// while a button is held, Canceled is sent. Nothing is published while input is locked.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController))]
    public sealed class EquipmentController : MonoBehaviour
    {
        private static readonly string[] Devices = { ItemIds.FieldRecorder, ItemIds.Radio };

        private PlayerController _player;
        private ItemUseService _items;
        private Inventory _inventory;
        private IPlayerInputLock _inputLock;
        private IEventBus _bus;
        private readonly bool[] _held = new bool[3];
        private string _heldDevice = string.Empty;

        public string ActiveDevice => _items != null ? _items.ActiveDevice : string.Empty;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            if (Game.IsReady)
            {
                _bus = Game.Events;
                Game.Services.TryResolve(out _items);
                Game.Services.TryResolve(out _inventory);
                Game.Services.TryResolve(out _inputLock);
            }
        }

        private void Update()
        {
            if (_items == null || _bus == null)
            {
                return;
            }

            bool locked = (_inputLock != null && _inputLock.IsLocked) || _player.Mode == PlayerMode.Dead;
            if (locked)
            {
                CancelHeld();
                return;
            }

            PlayerInputFrame input = _player.LastInput;
            if (input.CycleDevicePressed)
            {
                CycleDevice();
            }

            string device = _items.ActiveDevice;
            if (string.IsNullOrEmpty(device) || _inventory == null || !_inventory.HasItem(device))
            {
                CancelHeld();
                return;
            }

            Handle(device, EquipmentAction.Primary, input.EquipPrimary);
            Handle(device, EquipmentAction.Secondary, input.EquipSecondary);
            Handle(device, EquipmentAction.Toggle, input.EquipToggle);
        }

        /// <summary>Selects the next owned device (or none after the last).</summary>
        public void CycleDevice()
        {
            CancelHeld();
            string current = _items.ActiveDevice;
            int start = System.Array.IndexOf(Devices, current);
            for (int step = 1; step <= Devices.Length; step++)
            {
                int i = start + step;
                if (i >= Devices.Length)
                {
                    _items.ActiveDevice = string.Empty;
                    return;
                }

                if (_inventory != null && _inventory.HasItem(Devices[i]))
                {
                    _items.ActiveDevice = Devices[i];
                    return;
                }
            }
        }

        private void Handle(string device, EquipmentAction action, in ButtonState button)
        {
            int i = (int)action;
            if (button.Pressed && !_held[i])
            {
                _held[i] = true;
                _heldDevice = device;
                _bus.Publish(new EquipmentUsed(device, action, EquipmentInputPhase.Started));
            }
            else if (_held[i] && (button.Released || !button.Held))
            {
                _held[i] = false;
                _bus.Publish(new EquipmentUsed(device, action, EquipmentInputPhase.Performed));
            }
        }

        private void CancelHeld()
        {
            for (int i = 0; i < _held.Length; i++)
            {
                if (_held[i])
                {
                    _held[i] = false;
                    _bus?.Publish(new EquipmentUsed(_heldDevice, (EquipmentAction)i, EquipmentInputPhase.Canceled));
                }
            }
        }
    }
}
