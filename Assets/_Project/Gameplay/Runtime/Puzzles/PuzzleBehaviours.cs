using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Contracts.Perception;
using HollowBelow.Core.Save;
using HollowBelow.Core.Ticking;
using HollowBelow.Gameplay.Documents;
using HollowBelow.Gameplay.Items;
using HollowBelow.Gameplay.Progression;
using HollowBelow.Gameplay.Puzzles;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// Base of all puzzle devices (public assets). Owns the domain puzzle, registers it with the PuzzleRegistry and
    /// the save system ("puzzle.&lt;id&gt;"), and executes control actions coming from <see cref="PuzzleControlInteractable"/>s
    /// (buttons, slots, levers, knobs) so every puzzle is operated physically in the world, without menu UI.
    /// </summary>
    public abstract class PuzzleBehaviour : MonoBehaviour, ITickable
    {
        [SerializeField, Tooltip("puzzle.* stable id")] private string _puzzleId = "puzzle.unnamed";
        [SerializeField] private PuzzleOutcome _outcome = new PuzzleOutcome();
        [SerializeField, Tooltip("Cue prefix, e.g. sfx.fusebox → sfx.fusebox_spark")] private string _cuePrefix = "sfx.puzzle";

        private PuzzleRegistry _registry;
        private ISaveService _saves;
        private IDisposable _tick;
        private HollowBelow.Contracts.Audio.IAudioCueService _audio;

        public string PuzzleId => _puzzleId;

        public PuzzleOutcome Outcome => _outcome;

        public PuzzleBase Puzzle { get; private set; }

        /// <summary>Raised after every accepted/rejected action (displays, lights, animations listen).</summary>
        public event Action<PuzzleBehaviour, PuzzleFeedback> Feedback;

        protected T Resolve<T>() where T : class =>
            Core.Engine.Game.IsReady && Core.Engine.Game.Services.TryResolve(out T s) ? s : null;

        protected virtual bool NeedsTick => false;

        protected abstract PuzzleBase CreatePuzzle();

        public abstract bool TryGetPrompt(int action, int index, IItemQuery items, out PromptInfo prompt);

        protected abstract PuzzleFeedback Execute(int action, int index);

        public virtual void Tick(float deltaTime)
        {
        }

        protected virtual void Awake()
        {
            Puzzle = CreatePuzzle();
            _registry = Resolve<PuzzleRegistry>();
            _saves = Resolve<ISaveService>();
            _audio = Resolve<HollowBelow.Contracts.Audio.IAudioCueService>();
        }

        protected virtual void OnEnable()
        {
            _registry?.Register(Puzzle);
            _saves?.Register(Puzzle);
            if (NeedsTick && Resolve<ITickScheduler>() is ITickScheduler scheduler)
            {
                _tick = scheduler.Register(this, TickPhase.Update, 200, 0.1f);
            }

            RefreshVisuals();
        }

        protected virtual void OnDisable()
        {
            _tick?.Dispose();
            _tick = null;
            _saves?.Unregister(Puzzle);
            _registry?.Unregister(Puzzle);
        }

        /// <summary>Runs an action from a control and plays its feedback (sound + gameplay noise).</summary>
        public InteractionResult Perform(int action, int index, Vector3 at)
        {
            PuzzleFeedback feedback = Execute(action, index);
            string cue = _cuePrefix + "_" + feedback.Cue;
            if (_audio != null && !string.IsNullOrEmpty(feedback.Cue) && _audio.HasCue(cue))
            {
                _audio.Play(HollowBelow.Contracts.Audio.AudioCueRequest.At(cue, at, 1f));
            }

            if (feedback.NoiseRadius > 0.05f && Core.Engine.Game.IsReady)
            {
                Core.Engine.Game.Events.Publish(new NoiseEvent(at, feedback.NoiseRadius, NoiseCategory.Machinery, GetInstanceID(), true));
            }

            RefreshVisuals();
            Feedback?.Invoke(this, feedback);
            return feedback.Accepted ? InteractionResult.Success : InteractionResult.Blocked;
        }

        /// <summary>Updates indicator objects after a change or load (default: nothing to show).</summary>
        protected virtual void RefreshVisuals()
        {
        }

        /// <summary>Null-safe SetActive for optional indicator objects (Unity objects must not use ?.).</summary>
        protected static void Show(GameObject target, bool visible)
        {
            if (target != null && target.activeSelf != visible)
            {
                target.SetActive(visible);
            }
        }
    }

    /// <summary>A physical control of a puzzle device (button, slot, lever, knob, key). Public asset.</summary>
    public sealed class PuzzleControlInteractable : InteractableBehaviour
    {
        [SerializeField] private PuzzleBehaviour _puzzle;
        [SerializeField, Tooltip("Action code, see the puzzle component (e.g. FuseBox: 0 remove, 1 insert, 2 breaker)")] private int _action;
        [SerializeField, Tooltip("Slot/circuit/digit index")] private int _index;

        public override bool TryGetPrompt(in InteractionRequest request, out InteractionPrompt prompt)
        {
            if (_puzzle == null || !_puzzle.TryGetPrompt(_action, _index, Items(request), out PromptInfo p))
            {
                prompt = default;
                return false;
            }

            prompt = p.ToContract();
            return true;
        }

        public override InteractionResult Interact(in InteractionRequest request) =>
            _puzzle != null ? _puzzle.Perform(_action, _index, FocusPoint) : InteractionResult.Failed;
    }

    /// <summary>Fuse box. Actions: 0 = remove burnt fuse (slot), 1 = insert fuse (slot), 2 = main breaker.</summary>
    public sealed class FuseBoxBehaviour : PuzzleBehaviour
    {
        public const int ActionRemove = 0;
        public const int ActionInsert = 1;
        public const int ActionBreaker = 2;

        [SerializeField] private FuseSlotState[] _initialSlots = { FuseSlotState.Good, FuseSlotState.Burnt, FuseSlotState.Empty };
        [SerializeField, Tooltip("Per slot: object shown for a good fuse")] private GameObject[] _goodFuseVisuals = Array.Empty<GameObject>();
        [SerializeField, Tooltip("Per slot: object shown for a burnt fuse")] private GameObject[] _burntFuseVisuals = Array.Empty<GameObject>();
        [SerializeField, Tooltip("Lamp/indicator enabled when solved")] private GameObject _poweredIndicator;

        private Inventory _inventory;

        private FuseBoxPuzzle Box => (FuseBoxPuzzle)Puzzle;

        protected override PuzzleBase CreatePuzzle()
        {
            _inventory = Resolve<Inventory>();
            return new FuseBoxPuzzle(PuzzleId, _initialSlots, Outcome);
        }

        public override bool TryGetPrompt(int action, int index, IItemQuery items, out PromptInfo prompt)
        {
            prompt = default;
            if (Box.IsSolved)
            {
                return false;
            }

            switch (action)
            {
                case ActionRemove:
                    if (index >= Box.SlotCount || Box.GetSlot(index) != FuseSlotState.Burnt)
                    {
                        return false;
                    }

                    prompt = new PromptInfo(InteractKind.Use, "ui.interact.remove_fuse");
                    return true;
                case ActionInsert:
                    if (index >= Box.SlotCount || Box.GetSlot(index) != FuseSlotState.Empty)
                    {
                        return false;
                    }

                    bool has = items != null && items.HasItem(ItemIds.Fuse);
                    prompt = new PromptInfo(InteractKind.Use, "ui.interact.insert_fuse", 0f, !has, has ? null : "ui.interact.blocked.need_fuse");
                    return true;
                case ActionBreaker:
                    prompt = new PromptInfo(InteractKind.Operate, "ui.interact.main_breaker", 0.6f);
                    return true;
                default:
                    return false;
            }
        }

        protected override PuzzleFeedback Execute(int action, int index)
        {
            switch (action)
            {
                case ActionRemove:
                    return Box.RemoveBurnt(index);
                case ActionInsert:
                    return Box.InsertFuse(index, _inventory);
                default:
                    return Box.ThrowMainBreaker();
            }
        }

        protected override void RefreshVisuals()
        {
            for (int i = 0; i < Box.SlotCount; i++)
            {
                if (i < _goodFuseVisuals.Length && _goodFuseVisuals[i] != null)
                {
                    _goodFuseVisuals[i].SetActive(Box.GetSlot(i) == FuseSlotState.Good);
                }

                if (i < _burntFuseVisuals.Length && _burntFuseVisuals[i] != null)
                {
                    _burntFuseVisuals[i].SetActive(Box.GetSlot(i) == FuseSlotState.Burnt);
                }
            }

            if (_poweredIndicator != null)
            {
                _poweredIndicator.SetActive(Box.IsSolved);
            }
        }
    }

    /// <summary>Generator panel. Actions: 0 = toggle circuit (index), 1 = start generator.</summary>
    public sealed class PowerPanelBehaviour : PuzzleBehaviour
    {
        public const int ActionToggle = 0;
        public const int ActionStart = 1;

        [SerializeField] private float _capacityKw = 100f;
        [SerializeField] private PowerCircuit[] _circuits = Array.Empty<PowerCircuit>();
        [SerializeField, Tooltip("Per circuit: lamp shown while switched on")] private GameObject[] _circuitLamps = Array.Empty<GameObject>();
        [SerializeField] private GameObject _runningIndicator;

        private PowerRoutingPuzzle Panel => (PowerRoutingPuzzle)Puzzle;

        protected override bool NeedsTick => true;

        protected override PuzzleBase CreatePuzzle() => new PowerRoutingPuzzle(PuzzleId, _capacityKw, _circuits, Outcome);

        public override void Tick(float deltaTime) => Panel.Tick(deltaTime);

        public override bool TryGetPrompt(int action, int index, IItemQuery items, out PromptInfo prompt)
        {
            if (action == ActionToggle && index < Panel.CircuitCount)
            {
                prompt = new PromptInfo(InteractKind.Operate, Panel.IsOn(index) ? "ui.interact.switch_off" : "ui.interact.switch_on");
                return true;
            }

            if (action == ActionStart && !Panel.GeneratorRunning)
            {
                prompt = new PromptInfo(InteractKind.Operate, "ui.interact.start_generator", 1.2f, Panel.IsCoolingDown, Panel.IsCoolingDown ? "ui.interact.blocked.generator_cooling" : null);
                return true;
            }

            prompt = default;
            return false;
        }

        protected override PuzzleFeedback Execute(int action, int index) => action == ActionToggle ? Panel.Toggle(index) : Panel.StartGenerator();

        protected override void RefreshVisuals()
        {
            for (int i = 0; i < _circuitLamps.Length && i < Panel.CircuitCount; i++)
            {
                if (_circuitLamps[i] != null)
                {
                    _circuitLamps[i].SetActive(Panel.IsOn(i));
                }
            }

            if (_runningIndicator != null)
            {
                _runningIndicator.SetActive(Panel.GeneratorRunning);
            }
        }
    }

    /// <summary>Keypad. Actions: 0 = digit (index 0-9), 1 = clear, 2 = enter. Optional greybox TextMesh display.</summary>
    public sealed class KeypadBehaviour : PuzzleBehaviour
    {
        public const int ActionDigit = 0;
        public const int ActionClear = 1;
        public const int ActionEnter = 2;

        [SerializeField, Tooltip("Digits only; written in documents (fragments)")] private string _code = "0000";
        [SerializeField, Tooltip("info.* ids of the documents that reveal parts of the code")] private List<string> _fragmentKnowledge = new List<string>();
        [SerializeField] private TextMesh _display;

        private CodeLockPuzzle Lock => (CodeLockPuzzle)Puzzle;

        protected override bool NeedsTick => true;

        protected override PuzzleBase CreatePuzzle() => new CodeLockPuzzle(PuzzleId, _code, _fragmentKnowledge, Resolve<IDifficultyService>(), Outcome);

        public override void Tick(float deltaTime) => Lock.Tick(deltaTime);

        public override bool TryGetPrompt(int action, int index, IItemQuery items, out PromptInfo prompt)
        {
            if (Lock.IsSolved)
            {
                prompt = default;
                return false;
            }

            string label = action == ActionDigit ? "ui.interact.keypad_digit_" + Mathf.Clamp(index, 0, 9) : (action == ActionClear ? "ui.interact.keypad_clear" : "ui.interact.keypad_enter");
            prompt = new PromptInfo(InteractKind.Operate, label, 0f, Lock.IsLockedOut, Lock.IsLockedOut ? "ui.interact.blocked.keypad_locked" : null);
            return true;
        }

        protected override PuzzleFeedback Execute(int action, int index)
        {
            switch (action)
            {
                case ActionDigit:
                    return Lock.PressDigit(index);
                case ActionClear:
                    return Lock.Clear();
                default:
                    return Lock.Submit();
            }
        }

        protected override void RefreshVisuals()
        {
            if (_display != null)
            {
                _display.text = Lock.IsSolved ? "OPEN" : (Lock.IsLockedOut ? "LOCKED" : new string('*', Lock.Entry.Length).PadRight(Lock.CodeLength, '_'));
            }
        }
    }

    /// <summary>Card reader. Actions: 0 = swipe keycard, 1 = hot-wire bypass (hold).</summary>
    public sealed class CardReaderBehaviour : PuzzleBehaviour
    {
        public const int ActionSwipe = 0;
        public const int ActionBypass = 1;

        [SerializeField, Range(1, 3)] private int _requiredLevel = 1;
        [SerializeField, Tooltip("grid.* the reader needs")] private string _powerGridId = string.Empty;
        [SerializeField] private bool _allowBypass = true;
        [SerializeField] private float _bypassSeconds = 3f;
        [SerializeField] private GameObject _greenLight;
        [SerializeField] private GameObject _redLight;

        private Inventory _inventory;

        private AccessControlPuzzle Reader => (AccessControlPuzzle)Puzzle;

        protected override PuzzleBase CreatePuzzle()
        {
            _inventory = Resolve<Inventory>();
            return new AccessControlPuzzle(PuzzleId, _requiredLevel, _powerGridId, Resolve<IPowerPort>(), Outcome) { AllowBypass = _allowBypass };
        }

        public override bool TryGetPrompt(int action, int index, IItemQuery items, out PromptInfo prompt)
        {
            prompt = default;
            if (Reader.IsSolved)
            {
                return false;
            }

            if (action == ActionSwipe)
            {
                bool powered = Reader.HasPower;
                prompt = new PromptInfo(InteractKind.Use, "ui.interact.swipe_card", 0f, !powered, powered ? null : "ui.interact.blocked.no_power");
                return true;
            }

            if (action == ActionBypass && Reader.CanBypass(items))
            {
                prompt = new PromptInfo(InteractKind.Use, "ui.interact.hotwire", _bypassSeconds);
                return true;
            }

            return false;
        }

        protected override PuzzleFeedback Execute(int action, int index) =>
            action == ActionSwipe ? Reader.Swipe(_inventory) : Reader.Bypass(_inventory);

        protected override void RefreshVisuals()
        {
            Show(_greenLight, Reader.IsSolved);
            Show(_redLight, !Reader.IsSolved && Reader.HasPower);
        }
    }

    /// <summary>Mechanical repair point. Action 0 = perform the current step (hold, needs the step's item).</summary>
    public sealed class RepairBehaviour : PuzzleBehaviour
    {
        [SerializeField] private RepairStep[] _steps = Array.Empty<RepairStep>();
        [SerializeField, Tooltip("Per step: object enabled once the step is done")] private GameObject[] _stepVisuals = Array.Empty<GameObject>();

        private Inventory _inventory;

        private MechanicalRepairPuzzle Repair => (MechanicalRepairPuzzle)Puzzle;

        protected override PuzzleBase CreatePuzzle()
        {
            _inventory = Resolve<Inventory>();
            return new MechanicalRepairPuzzle(PuzzleId, _steps, Outcome);
        }

        public override bool TryGetPrompt(int action, int index, IItemQuery items, out PromptInfo prompt)
        {
            RepairStep step = Repair.CurrentStep;
            if (step == null)
            {
                prompt = default;
                return false;
            }

            bool can = Repair.CanPerformCurrent(items);
            prompt = new PromptInfo(InteractKind.Use, step.LabelKey, step.HoldSeconds, !can, can ? null : step.MissingItemHintKey);
            return true;
        }

        protected override PuzzleFeedback Execute(int action, int index) => Repair.PerformCurrentStep(_inventory);

        protected override void RefreshVisuals()
        {
            for (int i = 0; i < _stepVisuals.Length; i++)
            {
                Show(_stepVisuals[i], i < Repair.CompletedSteps);
            }
        }
    }

    /// <summary>
    /// Research terminal operated with physical keys. Action 0 = log in (uses the best account whose credentials the
    /// player has learned from documents), 1 = run entry (index into entries), 2 = log out.
    /// </summary>
    public sealed class TerminalBehaviour : PuzzleBehaviour
    {
        public const int ActionLogin = 0;
        public const int ActionEntry = 1;
        public const int ActionLogout = 2;

        [SerializeField] private TerminalAccount[] _accounts = Array.Empty<TerminalAccount>();
        [SerializeField] private TerminalEntry[] _entries = Array.Empty<TerminalEntry>();
        [SerializeField] private TextMesh _screen;

        private KnowledgeLog _knowledge;

        private TerminalPuzzle Terminal => (TerminalPuzzle)Puzzle;

        protected override bool NeedsTick => true;

        protected override PuzzleBase CreatePuzzle()
        {
            _knowledge = Resolve<KnowledgeLog>();
            return new TerminalPuzzle(PuzzleId, _accounts, _entries, Resolve<DocumentJournal>(), Outcome);
        }

        public override void Tick(float deltaTime) => Terminal.Tick(deltaTime);

        public override bool TryGetPrompt(int action, int index, IItemQuery items, out PromptInfo prompt)
        {
            switch (action)
            {
                case ActionLogin:
                    if (Terminal.Screen == TerminalScreen.Menu)
                    {
                        prompt = default;
                        return false;
                    }

                    TerminalAccount known = BestKnownAccount();
                    bool locked = Terminal.Screen == TerminalScreen.LockedOut;
                    prompt = new PromptInfo(InteractKind.Operate, "ui.interact.terminal_login", 0f, known == null || locked,
                        locked ? "terminal.locked_out" : (known == null ? "ui.interact.blocked.no_credentials" : null));
                    return true;
                case ActionEntry:
                    if (index < 0 || index >= _entries.Length || Terminal.Screen != TerminalScreen.Menu)
                    {
                        prompt = default;
                        return false;
                    }

                    TerminalEntry entry = _entries[index];
                    bool available = Terminal.IsAvailable(entry);
                    prompt = new PromptInfo(InteractKind.Operate, entry.LabelKey, 0f, !available, available ? null : "terminal.insufficient_clearance");
                    return true;
                case ActionLogout:
                    prompt = new PromptInfo(InteractKind.Operate, "ui.interact.terminal_logout");
                    return Terminal.Screen == TerminalScreen.Menu;
                default:
                    prompt = default;
                    return false;
            }
        }

        protected override PuzzleFeedback Execute(int action, int index)
        {
            switch (action)
            {
                case ActionLogin:
                    TerminalAccount account = BestKnownAccount();
                    return account == null ? PuzzleFeedback.Rejected("deny", "ui.interact.blocked.no_credentials") : Terminal.Login(account.User, account.Password);
                case ActionEntry:
                    return index >= 0 && index < _entries.Length ? Terminal.Execute(_entries[index].Id) : PuzzleFeedback.Rejected("error");
                default:
                    Terminal.Logout();
                    return new PuzzleFeedback(true, "logout");
            }
        }

        protected override void RefreshVisuals()
        {
            if (_screen == null)
            {
                return;
            }

            switch (Terminal.Screen)
            {
                case TerminalScreen.LockedOut:
                    _screen.text = "ACCESS LOCKED";
                    break;
                case TerminalScreen.Login:
                    _screen.text = "ASHGROVE STATION\nLOGIN REQUIRED";
                    break;
                default:
                    _screen.text = "USER: " + Terminal.CurrentUser.ToUpperInvariant();
                    break;
            }
        }

        /// <summary>Highest-clearance account the player knows (credential knowledge unlocked, or no requirement).</summary>
        private TerminalAccount BestKnownAccount()
        {
            TerminalAccount best = null;
            foreach (TerminalAccount account in _accounts)
            {
                bool known = string.IsNullOrEmpty(account.CredentialKnowledgeId) || (_knowledge != null && _knowledge.IsUnlocked(account.CredentialKnowledgeId));
                if (known && (best == null || account.Clearance > best.Clearance))
                {
                    best = account;
                }
            }

            return best;
        }
    }

    /// <summary>Clarity of a recording under analysis (story-audio crossfades the hidden voice with it).</summary>
    public readonly struct AudioAnalysisChanged
    {
        public AudioAnalysisChanged(string puzzleId, string recordingId, float playbackSpeed, AudioFilterBand band, bool reversed, float clarity01)
        {
            PuzzleId = puzzleId;
            RecordingId = recordingId;
            PlaybackSpeed = playbackSpeed;
            Band = band;
            Reversed = reversed;
            Clarity01 = clarity01;
        }

        public string PuzzleId { get; }

        public string RecordingId { get; }

        public float PlaybackSpeed { get; }

        public AudioFilterBand Band { get; }

        public bool Reversed { get; }

        public float Clarity01 { get; }
    }

    /// <summary>
    /// Tape analysis station. Actions: 0 = next speed, 1 = next filter band, 2 = toggle reverse, 3 = mark ("found it").
    /// </summary>
    public sealed class AudioStationBehaviour : PuzzleBehaviour
    {
        public const int ActionSpeed = 0;
        public const int ActionBand = 1;
        public const int ActionReverse = 2;
        public const int ActionConfirm = 3;

        [SerializeField, Tooltip("vo.* recording")] private string _recordingId = "vo.unnamed";
        [SerializeField] private int _targetSpeedIndex = 1;
        [SerializeField] private AudioFilterBand _targetBand = AudioFilterBand.BandPass;
        [SerializeField] private bool _targetReversed = true;

        private AudioAnalysisPuzzle Station => (AudioAnalysisPuzzle)Puzzle;

        protected override PuzzleBase CreatePuzzle() => new AudioAnalysisPuzzle(PuzzleId, _recordingId, _targetSpeedIndex, _targetBand, _targetReversed, Outcome);

        public override bool TryGetPrompt(int action, int index, IItemQuery items, out PromptInfo prompt)
        {
            string label;
            switch (action)
            {
                case ActionSpeed:
                    label = "ui.interact.tape_speed";
                    break;
                case ActionBand:
                    label = "ui.interact.tape_filter";
                    break;
                case ActionReverse:
                    label = "ui.interact.tape_reverse";
                    break;
                default:
                    label = "ui.interact.tape_mark";
                    break;
            }

            prompt = new PromptInfo(InteractKind.Operate, label);
            return !Station.IsSolved;
        }

        protected override PuzzleFeedback Execute(int action, int index)
        {
            switch (action)
            {
                case ActionSpeed:
                    Station.SetSpeedIndex((Station.SpeedIndex + 1) % AudioAnalysisPuzzle.SpeedSteps.Length);
                    break;
                case ActionBand:
                    Station.SetBand((AudioFilterBand)(((int)Station.Band + 1) % 5));
                    break;
                case ActionReverse:
                    Station.SetReversed(!Station.Reversed);
                    break;
                default:
                    return Station.Confirm();
            }

            PublishState();
            return new PuzzleFeedback(true, "knob");
        }

        protected override void RefreshVisuals() => PublishState();

        private void PublishState()
        {
            if (Core.Engine.Game.IsReady && Puzzle != null)
            {
                Core.Engine.Game.Events.Publish(new AudioAnalysisChanged(PuzzleId, Station.RecordingId, Station.PlaybackSpeed, Station.Band, Station.Reversed, Station.Clarity01));
            }
        }
    }
}
