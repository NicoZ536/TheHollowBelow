using System;
using System.Collections.Generic;
using HollowBelow.Core.Events;
using HollowBelow.Core.Save;
using HollowBelow.Gameplay.Items;

namespace HollowBelow.Gameplay.Doors
{
    public enum OpenableKind
    {
        Door = 0,
        Drawer = 1,
        Cabinet = 2,
        Hatch = 3
    }

    public enum OpenableLock
    {
        None = 0,

        /// <summary>Needs <see cref="OpenableModel.KeyItemId"/> (keycard, key).</summary>
        Key = 1,

        /// <summary>Stuck: needs a crowbar and a hold interaction. Loud.</summary>
        Jammed = 2,

        /// <summary>Blocked from the other side. Only enemies with enough force (or scripts) open it.</summary>
        Barricaded = 3,

        /// <summary>Controlled by a puzzle, terminal or story event.</summary>
        Sealed = 4
    }

    public enum OpenableActor
    {
        Player = 0,
        Enemy = 1,
        Script = 2
    }

    [Serializable]
    public sealed class OpenableConfig
    {
        /// <summary>Openness per second (0 closed .. 1 open).</summary>
        public float OpenSpeed = 1.3f;
        public float QuietSpeed = 0.45f;
        public float EnemySpeed = 2.2f;
        public float NoiseRadius = 5f;
        public float QuietNoiseRadius = 1.5f;
        public float EnemyNoiseRadius = 9f;
        public float RattleNoiseRadius = 4f;
        public float ForceNoiseRadius = 11f;
        public float ForceHoldSeconds = 1.6f;

        /// <summary>Hit points of a breakable barricade/lock for enemies.</summary>
        public float BreakHealth = 3f;
    }

    /// <summary>Outcome of an operation including the gameplay noise it made (engine publishes the NoiseSignal and plays audio).</summary>
    public readonly struct OpenableActionResult
    {
        public OpenableActionResult(InteractOutcome result, float noiseRadius, string audioCue)
        {
            Result = result;
            NoiseRadius = noiseRadius;
            AudioCue = audioCue ?? string.Empty;
        }

        public InteractOutcome Result { get; }

        public float NoiseRadius { get; }

        /// <summary>Semantic cue suffix: "open", "close", "rattle", "unlock", "force", "break", "no_power".</summary>
        public string AudioCue { get; }
    }

    /// <summary>Published whenever an openable starts opening or closing. AI uses doors to notice the player's path.</summary>
    public readonly struct OpenableStateChanged
    {
        public OpenableStateChanged(string id, OpenableKind kind, Vec3 position, bool isOpen, OpenableActor actor)
        {
            Id = id ?? string.Empty;
            Kind = kind;
            Position = position;
            IsOpen = isOpen;
            Actor = actor;
        }

        public string Id { get; }

        public OpenableKind Kind { get; }

        public Vec3 Position { get; }

        public bool IsOpen { get; }

        public OpenableActor Actor { get; }
    }

    /// <summary>
    /// Doors, drawers, cabinets and hatches: opening state, locks (key, jam, barricade, seal), power requirement,
    /// player/enemy/script operation and persistence. The engine component animates the hinge/slide from <see cref="Openness"/>.
    /// </summary>
    public sealed class OpenableModel : ISaveable
    {
        public const string LabelOpenDoor = "ui.interact.open_door";
        public const string LabelCloseDoor = "ui.interact.close_door";
        public const string LabelOpenDrawer = "ui.interact.open_drawer";
        public const string LabelCloseDrawer = "ui.interact.close_drawer";
        public const string LabelUnlock = "ui.interact.unlock";
        public const string LabelForce = "ui.interact.force_open";
        public const string BlockedLocked = "ui.interact.blocked.locked";
        public const string BlockedJammed = "ui.interact.blocked.jammed";
        public const string BlockedBarricaded = "ui.interact.blocked.barricaded";
        public const string BlockedSealed = "ui.interact.blocked.sealed";
        public const string BlockedNoPower = "ui.interact.blocked.no_power";

        private readonly OpenableConfig _config;
        private readonly IEventBus _eventBus;
        private readonly IPowerPort _power;
        private readonly IItemStore _inventory;
        private readonly IFlagPort _flags;
        private readonly List<string> _requiredFlags = new List<string>();
        private float _target;
        private float _speed;
        private float _breakDamage;
        private float _time;

        public OpenableModel(string id, OpenableKind kind, Vec3 position, OpenableConfig config, IEventBus eventBus = null,
            IPowerPort power = null, IItemStore inventory = null, IFlagPort flags = null)
        {
            _flags = flags;
            Id = id ?? string.Empty;
            Kind = kind;
            Position = position;
            _config = config ?? new OpenableConfig();
            _eventBus = eventBus;
            _power = power;
            _inventory = inventory;
        }

        public string Id { get; }

        public OpenableKind Kind { get; }

        /// <summary>World position used by AI (door center).</summary>
        public Vec3 Position { get; set; }

        public OpenableLock Lock { get; set; }

        public string KeyItemId { get; set; } = string.Empty;

        /// <summary>Remove the key from the inventory when used (single-use keys).</summary>
        public bool ConsumeKey { get; set; }

        /// <summary>Electric doors only move while this grid is powered.</summary>
        public string PowerGridId { get; set; } = string.Empty;

        /// <summary>Enemies with enough force can break the lock/barricade.</summary>
        public bool Breakable { get; set; }

        /// <summary>Electric doors and hatches cannot be closed by the player manually.</summary>
        public bool PlayerCanClose { get; set; } = true;

        public float Openness { get; private set; }

        public float TargetOpenness => _target;

        public bool IsOpen => _target > 0.5f;

        public bool IsMoving => !MathX.Approximately(Openness, _target);

        /// <summary>Passable for navigation (enemies wait until the door is mostly open).</summary>
        public bool IsPassable => Openness > 0.6f;

        public OpenableActor LastActor { get; private set; } = OpenableActor.Script;

        /// <summary>Model time (seconds) of the last state change.</summary>
        public float LastChangeTime { get; private set; } = -1000f;

        public float Time => _time;

        public bool IsBroken { get; private set; }

        public string SaveKey => "openable." + Id;

        public int SaveVersion => 1;

        public bool RequiresPower => !string.IsNullOrEmpty(PowerGridId);

        /// <summary>Story flags that must be set before it opens (from FacilityLayout lock data, ADR-030).</summary>
        public IReadOnlyList<string> RequiredFlags => _requiredFlags;

        public bool FlagsSatisfied
        {
            get
            {
                for (int i = 0; i < _requiredFlags.Count; i++)
                {
                    if (_flags == null || !_flags.GetFlag(_requiredFlags[i]))
                    {
                        return false;
                    }
                }

                return true;
            }
        }

        public void SetRequiredFlags(IEnumerable<string> flagIds)
        {
            _requiredFlags.Clear();
            if (flagIds != null)
            {
                _requiredFlags.AddRange(flagIds);
            }
        }

        public bool HasPower => !RequiresPower || (_power != null && _power.IsPowered(PowerGridId));

        public bool TryGetPrompt(IItemQuery inventory, out PromptInfo prompt)
        {
            bool isDrawer = Kind == OpenableKind.Drawer || Kind == OpenableKind.Cabinet;
            string open = isDrawer ? LabelOpenDrawer : LabelOpenDoor;
            string close = isDrawer ? LabelCloseDrawer : LabelCloseDoor;

            if (IsOpen)
            {
                if (!PlayerCanClose)
                {
                    prompt = default;
                    return false;
                }

                prompt = new PromptInfo(InteractKind.Close, close);
                return true;
            }

            switch (Lock)
            {
                case OpenableLock.Key:
                    bool hasKey = inventory != null && !string.IsNullOrEmpty(KeyItemId) && inventory.HasItem(KeyItemId);
                    prompt = hasKey
                        ? new PromptInfo(InteractKind.Use, LabelUnlock)
                        : new PromptInfo(InteractKind.Open, open, 0f, true, BlockedLocked);
                    return true;
                case OpenableLock.Jammed:
                    bool hasCrowbar = inventory != null && inventory.HasItem(ItemIds.Crowbar);
                    prompt = hasCrowbar
                        ? new PromptInfo(InteractKind.Use, LabelForce, _config.ForceHoldSeconds)
                        : new PromptInfo(InteractKind.Open, open, 0f, true, BlockedJammed);
                    return true;
                case OpenableLock.Barricaded:
                    prompt = new PromptInfo(InteractKind.Open, open, 0f, true, BlockedBarricaded);
                    return true;
                case OpenableLock.Sealed:
                    prompt = new PromptInfo(InteractKind.Open, open, 0f, true, BlockedSealed);
                    return true;
            }

            if (!FlagsSatisfied)
            {
                prompt = new PromptInfo(InteractKind.Open, open, 0f, true, BlockedSealed);
                return true;
            }

            if (!HasPower)
            {
                prompt = new PromptInfo(InteractKind.Open, open, 0f, true, BlockedNoPower);
                return true;
            }

            prompt = new PromptInfo(InteractKind.Open, open);
            return true;
        }

        /// <summary>Player interaction. <paramref name="quietly"/> = sneaking/crouched: slow, nearly silent movement.</summary>
        public OpenableActionResult PlayerInteract(IItemQuery inventory, bool quietly)
        {
            if (IsOpen)
            {
                if (!PlayerCanClose)
                {
                    return new OpenableActionResult(InteractOutcome.Failed, 0f, null);
                }

                if (RequiresPower && !HasPower)
                {
                    return new OpenableActionResult(InteractOutcome.Blocked, 0f, "no_power");
                }

                SetTarget(0f, quietly ? _config.QuietSpeed : _config.OpenSpeed, OpenableActor.Player);
                return new OpenableActionResult(InteractOutcome.Success, quietly ? _config.QuietNoiseRadius : _config.NoiseRadius, "close");
            }

            switch (Lock)
            {
                case OpenableLock.Key:
                    if (inventory == null || string.IsNullOrEmpty(KeyItemId) || !inventory.HasItem(KeyItemId))
                    {
                        return new OpenableActionResult(InteractOutcome.Blocked, _config.RattleNoiseRadius, "rattle");
                    }

                    if (ConsumeKey)
                    {
                        _inventory?.TryRemove(KeyItemId);
                    }

                    Lock = OpenableLock.None;
                    break;
                case OpenableLock.Jammed:
                    if (inventory == null || !inventory.HasItem(ItemIds.Crowbar))
                    {
                        return new OpenableActionResult(InteractOutcome.Blocked, _config.RattleNoiseRadius, "rattle");
                    }

                    Lock = OpenableLock.None;
                    SetTarget(1f, _config.OpenSpeed, OpenableActor.Player);
                    return new OpenableActionResult(InteractOutcome.Success, _config.ForceNoiseRadius, "force");
                case OpenableLock.Barricaded:
                case OpenableLock.Sealed:
                    return new OpenableActionResult(InteractOutcome.Blocked, _config.RattleNoiseRadius, "rattle");
            }

            if (!FlagsSatisfied)
            {
                return new OpenableActionResult(InteractOutcome.Blocked, _config.RattleNoiseRadius, "rattle");
            }

            if (!HasPower)
            {
                return new OpenableActionResult(InteractOutcome.Blocked, 0f, "no_power");
            }

            SetTarget(1f, quietly ? _config.QuietSpeed : _config.OpenSpeed, OpenableActor.Player);
            return new OpenableActionResult(InteractOutcome.Success, quietly ? _config.QuietNoiseRadius : _config.NoiseRadius, "open");
        }

        /// <summary>
        /// Enemy pushes through. Unlocked doors open fast; breakable locked/barricaded doors take damage per call.
        /// Returns Success when the door is (being) opened, Busy while breaking, Blocked when impassable for this enemy.
        /// </summary>
        public OpenableActionResult EnemyPush(float force)
        {
            if (IsOpen)
            {
                return new OpenableActionResult(InteractOutcome.Success, 0f, null);
            }

            if (Lock != OpenableLock.None || !HasPower || !FlagsSatisfied)
            {
                if (!Breakable || force <= 0f || Lock == OpenableLock.Sealed || !FlagsSatisfied)
                {
                    return new OpenableActionResult(InteractOutcome.Blocked, _config.RattleNoiseRadius, "rattle");
                }

                _breakDamage += force;
                if (_breakDamage < _config.BreakHealth)
                {
                    return new OpenableActionResult(InteractOutcome.Busy, _config.ForceNoiseRadius, "bash");
                }

                IsBroken = true;
                Lock = OpenableLock.None;
                PowerGridId = string.Empty;
                SetTarget(1f, _config.EnemySpeed * 2f, OpenableActor.Enemy);
                return new OpenableActionResult(InteractOutcome.Success, _config.ForceNoiseRadius * 1.5f, "break");
            }

            SetTarget(1f, _config.EnemySpeed, OpenableActor.Enemy);
            return new OpenableActionResult(InteractOutcome.Success, _config.EnemyNoiseRadius, "open");
        }

        /// <summary>Scripted control (story, horror events, terminals). Ignores locks.</summary>
        public void ScriptSet(bool open, bool instant)
        {
            SetTarget(open ? 1f : 0f, _config.OpenSpeed, OpenableActor.Script);
            if (instant)
            {
                Openness = _target;
            }
        }

        public void Unlock()
        {
            Lock = OpenableLock.None;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            _time += deltaTime;

            // Electric doors freeze mid-way when the power dies.
            if (RequiresPower && !HasPower && LastActor != OpenableActor.Script)
            {
                return;
            }

            Openness = MathX.MoveTowards(Openness, _target, _speed * deltaTime);
        }

        public void Capture(ISaveWriter writer)
        {
            writer.WriteFloat("open", _target);
            writer.WriteInt("lock", (int)Lock);
            writer.WriteBool("broken", IsBroken);
            writer.WriteFloat("break_dmg", _breakDamage);
        }

        public void Restore(ISaveReader reader)
        {
            if (reader.Version == 0)
            {
                return; // keep the authored initial state
            }

            _target = MathX.Clamp01(reader.GetFloat("open", 0f));
            Openness = _target;
            int lockValue = reader.GetInt("lock", (int)Lock);
            Lock = Enum.IsDefined(typeof(OpenableLock), lockValue) ? (OpenableLock)lockValue : Lock;
            IsBroken = reader.GetBool("broken", false);
            _breakDamage = reader.GetFloat("break_dmg", 0f);
            if (IsBroken)
            {
                PowerGridId = string.Empty;
            }
        }

        private void SetTarget(float target, float speed, OpenableActor actor)
        {
            bool wasOpen = IsOpen;
            _target = target;
            _speed = MathX.Max(0.01f, speed);
            if (wasOpen != IsOpen)
            {
                LastActor = actor;
                LastChangeTime = _time;
                _eventBus?.Publish(new OpenableStateChanged(Id, Kind, Position, IsOpen, actor));
            }
        }
    }

    /// <summary>Lookup for doors/openables (puzzle effects, AI door memory, horror "door changed" events).</summary>
    public interface IOpenableRegistry
    {
        bool TryGet(string id, out OpenableModel openable);

        /// <summary>Fills <paramref name="results"/> with doors within <paramref name="radius"/> of <paramref name="position"/>.</summary>
        void FindDoorsNear(Vec3 position, float radius, List<OpenableModel> results);

        IReadOnlyList<OpenableModel> All { get; }
    }

    public sealed class OpenableRegistry : IOpenableRegistry
    {
        private readonly Dictionary<string, OpenableModel> _byId = new Dictionary<string, OpenableModel>(StringComparer.Ordinal);
        private readonly List<OpenableModel> _all = new List<OpenableModel>();

        public IReadOnlyList<OpenableModel> All => _all;

        public void Register(OpenableModel openable)
        {
            if (openable == null || _all.Contains(openable))
            {
                return;
            }

            _all.Add(openable);
            if (!string.IsNullOrEmpty(openable.Id))
            {
                _byId[openable.Id] = openable;
            }
        }

        public void Unregister(OpenableModel openable)
        {
            if (openable == null || !_all.Remove(openable))
            {
                return;
            }

            if (!string.IsNullOrEmpty(openable.Id) && _byId.TryGetValue(openable.Id, out OpenableModel current) && ReferenceEquals(current, openable))
            {
                _byId.Remove(openable.Id);
            }
        }

        public bool TryGet(string id, out OpenableModel openable)
        {
            if (id == null)
            {
                openable = null;
                return false;
            }

            return _byId.TryGetValue(id, out openable);
        }

        public void FindDoorsNear(Vec3 position, float radius, List<OpenableModel> results)
        {
            results.Clear();
            float sqr = radius * radius;
            foreach (OpenableModel o in _all)
            {
                if (o.Kind == OpenableKind.Door && (o.Position - position).sqrMagnitude <= sqr)
                {
                    results.Add(o);
                }
            }
        }
    }
}
