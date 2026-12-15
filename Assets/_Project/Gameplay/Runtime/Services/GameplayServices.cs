using System;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.Story;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Events;
using HollowBelow.Core.Services;
using HollowBelow.Gameplay.Interaction;
using HollowBelow.Gameplay.Items;
using HollowBelow.Gameplay.Progression;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>Contract <see cref="IInventoryService"/> over the domain inventory (events go through the bridge).</summary>
    public sealed class InventoryService : IInventoryService
    {
        public InventoryService(Inventory inventory)
        {
            Model = inventory ?? throw new ArgumentNullException(nameof(inventory));
        }

        public Inventory Model { get; }

        public bool HasItem(string itemId) => Model.HasItem(itemId);

        public int GetCount(string itemId) => Model.GetCount(itemId);

        public bool TryAdd(string itemId, int count = 1) => Model.TryAdd(itemId, count);

        public bool TryRemove(string itemId, int count = 1) => Model.TryRemove(itemId, count);
    }

    /// <summary>Contract <see cref="IPlayerInputLock"/> over the domain lock counter.</summary>
    public sealed class InputLockService : IPlayerInputLock
    {
        public InputLockService(PlayerInputLock model)
        {
            Model = model ?? throw new ArgumentNullException(nameof(model));
        }

        public PlayerInputLock Model { get; }

        public bool IsLocked => Model.IsLocked;

        public IDisposable Acquire(string reason) => Model.Acquire(reason);
    }

    /// <summary>
    /// The player as seen by other systems (IPlayerLocator) plus spawning (IPlayerSpawner). The player rig in the
    /// persistent scene registers itself; Spawn/Teleport move it and publish PlayerSpawned.
    /// </summary>
    public sealed class PlayerRegistry : IPlayerLocator, IPlayerSpawner
    {
        private readonly IEventBus _eventBus;

        public PlayerRegistry(IEventBus eventBus)
        {
            _eventBus = eventBus;
        }

        public PlayerController Current { get; private set; }

        public bool HasPlayer => Current != null && Current.isActiveAndEnabled;

        public Transform PlayerRoot => Current != null ? Current.transform : null;

        public event Action<PlayerController> PlayerChanged;

        public void Register(PlayerController player)
        {
            if (player == null || ReferenceEquals(Current, player))
            {
                return;
            }

            if (Current != null)
            {
                Debug.LogWarning("[Gameplay] A second PlayerController registered; the previous one is replaced.", player);
            }

            Current = player;
            PlayerChanged?.Invoke(player);
        }

        public void Unregister(PlayerController player)
        {
            if (ReferenceEquals(Current, player))
            {
                Current = null;
                PlayerChanged?.Invoke(null);
            }
        }

        public bool TryGetPose(out PlayerPose pose)
        {
            if (!HasPlayer)
            {
                pose = default;
                return false;
            }

            pose = Current.GetPose();
            return true;
        }

        public void Spawn(Vector3 position, Quaternion rotation)
        {
            if (Current == null)
            {
                Debug.LogError("[Gameplay] IPlayerSpawner.Spawn: no PlayerController in the loaded scenes (place the player rig prefab in the persistent scene).");
                return;
            }

            Current.gameObject.SetActive(true);
            Current.Teleport(position, rotation);
            _eventBus?.Publish(new PlayerSpawned(position));
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            if (Current != null)
            {
                Current.Teleport(position, rotation);
            }
        }

        public void Despawn()
        {
            if (Current != null)
            {
                Current.gameObject.SetActive(false);
            }
        }
    }

    /// <summary>Domain power port over the world session's <see cref="IPowerGridService"/> (resolved lazily).</summary>
    public sealed class PowerPortAdapter : IPowerPort
    {
        private readonly IServiceRegistry _services;
        private IPowerGridService _power;

        public PowerPortAdapter(IServiceRegistry services)
        {
            _services = services;
        }

        public bool IsPowered(string gridId) => Resolve() != null && _power.IsPowered(gridId);

        public void SetPowered(string gridId, bool powered)
        {
            if (Resolve() != null)
            {
                _power.SetPowered(gridId, powered);
            }
            else
            {
                Debug.LogWarning("[Gameplay] IPowerGridService not registered; cannot set " + gridId);
            }
        }

        private IPowerGridService Resolve()
        {
            if (_power == null)
            {
                _services.TryResolve(out _power);
            }

            return _power;
        }
    }

    /// <summary>Domain flag port over story-audio's <see cref="IStoryState"/> (resolved lazily).</summary>
    public sealed class FlagPortAdapter : IFlagPort
    {
        private readonly IServiceRegistry _services;
        private IStoryState _story;

        public FlagPortAdapter(IServiceRegistry services)
        {
            _services = services;
        }

        public bool GetFlag(string flagId) => Resolve() != null && _story.GetFlag(flagId);

        public void SetFlag(string flagId, bool value)
        {
            if (Resolve() != null)
            {
                _story.SetFlag(flagId, value);
            }
            else
            {
                Debug.LogWarning("[Gameplay] IStoryState not registered; cannot set " + flagId);
            }
        }

        private IStoryState Resolve()
        {
            if (_story == null)
            {
                _services.TryResolve(out _story);
            }

            return _story;
        }
    }

    /// <summary>Save safety for the checkpoint service: a living, free player; zone id from level streaming.</summary>
    public sealed class SaveSafety : ISaveSafetyQuery
    {
        private readonly PlayerRegistry _players;
        private readonly PlayerInputLock _inputLock;
        private readonly IServiceRegistry _services;
        private ILevelStreamingService _streaming;

        public SaveSafety(PlayerRegistry players, PlayerInputLock inputLock, IServiceRegistry services)
        {
            _players = players;
            _inputLock = inputLock;
            _services = services;
        }

        public bool CanSaveNow
        {
            get
            {
                PlayerController player = _players.Current;
                if (player == null || !player.isActiveAndEnabled || player.Vitals == null || !player.Vitals.IsAlive)
                {
                    return false;
                }

                if (_inputLock.IsLocked)
                {
                    return false; // cutscene, reading, menus
                }

                if (_streaming == null)
                {
                    _services.TryResolve(out _streaming);
                }

                return _streaming == null || !_streaming.IsBusy;
            }
        }

        public string CurrentZoneId
        {
            get
            {
                if (_streaming == null)
                {
                    _services.TryResolve(out _streaming);
                }

                return _streaming != null ? _streaming.ActiveZoneId : string.Empty;
            }
        }
    }

    /// <summary>Publishes Contracts.Story.ContentViewRequested for item "read/play" (story-audio presents it).</summary>
    public sealed class ContentPresenter : IContentPresenter
    {
        private readonly HollowBelow.Core.Events.IEventBus _bus;

        public ContentPresenter(HollowBelow.Core.Events.IEventBus bus)
        {
            _bus = bus;
        }

        public void Present(string contentId, bool isRecording, string sourceItemId) =>
            _bus?.Publish(new HollowBelow.Contracts.Story.ContentViewRequested(contentId,
                isRecording ? HollowBelow.Contracts.Story.ContentKind.Recording : HollowBelow.Contracts.Story.ContentKind.Document, sourceItemId));
    }

    /// <summary>Inventory query used by interactables through the contract request.</summary>
    internal static class InventoryQueryExtensions
    {
        public static IItemQuery AsDomain(this IInventoryQuery query, ItemQueryFromContract buffer)
        {
            buffer.Source = query;
            return buffer;
        }
    }
}
