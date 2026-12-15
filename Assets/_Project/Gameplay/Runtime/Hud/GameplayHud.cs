using System;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Contracts.Localization;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Events;
using HollowBelow.Gameplay.Hud;
using HollowBelow.Gameplay.Interaction;
using HollowBelow.Gameplay.Progression;
using UnityEngine;
using UnityEngine.UIElements;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// Minimal, diegetic-leaning HUD (GDD §8, G-08) in UI Toolkit: a center dot that brightens on interactables, a short
    /// prompt line with key hint and hold progress, the rescue watch (vitals on demand, key V), brief item feedback and a
    /// save indicator. Styling comes exclusively from the shared UI theme (R-08, docs/systems/ui.md): components use the
    /// stable classes hb-prompt, hb-prompt__key, hb-meter(__fill), hb-panel, hb-text-*. UI scale, high contrast, colour
    /// blindness and reduced motion are applied by the theme service via a ThemedDocument next to the UIDocument.
    /// Layout positions are the only inline styles. Logic: domain HudModel.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    [DisallowMultipleComponent]
    public sealed class GameplayHud : MonoBehaviour
    {
        private readonly HudModel _model = new HudModel();
        private UIDocument _document;
        private IInteractionFocusQuery _focus;
        private ILocalizationService _localization;
        private PlayerRegistry _players;
        private CouplingService _coupling;
        private IDisposable[] _subscriptions = Array.Empty<IDisposable>();

        private VisualElement _root;
        private VisualElement _dot;
        private VisualElement _promptBox;
        private Label _promptKey;
        private Label _promptLabel;
        private Label _promptReason;
        private VisualElement _holdTrack;
        private VisualElement _holdFill;
        private VisualElement _watch;
        private Label _watchBpm;
        private Label _watchCondition;
        private Label _watchInjuries;
        private VisualElement _staminaFill;
        private VisualElement _couplingFill;
        private VisualElement _toastColumn;
        private readonly Label[] _toastLabels = new Label[HudModel.MaxToasts];
        private Label _saved;
        private string _lastPromptKey;
        private string _lastReasonKey;
        private bool _lastGamepad;
        private bool _lastDotFocused;
        private int _lastBpm = -1;
        private string _lastCondition;
        private InjuryKinds _lastInjuries = (InjuryKinds)(-1);
        private readonly string[] _toastKeys = new string[HudModel.MaxToasts];
        private readonly string[] _toastArgs = new string[HudModel.MaxToasts];
        private readonly int[] _toastCounts = new int[HudModel.MaxToasts];

        public HudModel Model => _model;

        private void Awake()
        {
            _document = GetComponent<UIDocument>();
            if (Game.IsReady)
            {
                Game.Services.TryResolve(out _focus);
                Game.Services.TryResolve(out _localization);
                Game.Services.TryResolve(out _players);
                Game.Services.TryResolve(out _coupling);
                IEventBus bus = Game.Events;
                _subscriptions = new[]
                {
                    bus.Subscribe<InventoryChanged>(OnInventoryChanged),
                    bus.Subscribe<InteractionPerformed>(OnInteraction),
                    bus.Subscribe<GameSaved>(e =>
                    {
                        if (e.Success)
                        {
                            _model.NotifySaved();
                        }
                    })
                };
            }
        }

        private void OnEnable()
        {
            Build();
        }

        private void OnDestroy()
        {
            foreach (IDisposable s in _subscriptions)
            {
                s.Dispose();
            }
        }

        private void LateUpdate()
        {
            if (_root == null)
            {
                return;
            }

            PlayerController player = _players != null ? _players.Current : null;
            var input = new HudInputs { Health01 = 1f, Stamina01 = 1f };
            bool gamepad = false;
            if (player != null && player.Vitals != null)
            {
                PlayerInputFrame frame = player.LastInput;
                gamepad = frame.UsingGamepad;
                input.HasFocus = _focus != null && _focus.HasFocus;
                input.Prompt = _focus != null ? _focus.CurrentPrompt : default;
                input.Hold01 = _focus != null ? _focus.HoldProgress01 : 0f;
                input.Health01 = player.Vitals.Health01;
                input.Stress01 = player.Vitals.Stress01;
                input.Stamina01 = player.Movement.Stamina01;
                input.Injuries = player.Vitals.Injuries;
                input.Coupling01 = _coupling != null ? _coupling.Coupling01 : 0f;
                input.WatchPressed = frame.Watch.Pressed;
                input.WatchHeld = frame.Watch.Held;
                input.PlayerControllable = player.IsAlive && (player.Mode == PlayerMode.Free || player.Mode == PlayerMode.Hiding || player.Mode == PlayerMode.Seated);
            }

            _model.Tick(input, Time.unscaledDeltaTime);
            Render(player, gamepad);
        }

        private void Render(PlayerController player, bool gamepad)
        {
            PromptView prompt = _model.Prompt;
            _dot.style.opacity = prompt.Visible ? 0.35f + 0.65f * prompt.Alpha : 0.35f;
            if (prompt.Visible != _lastDotFocused)
            {
                _lastDotFocused = prompt.Visible;
                float size = prompt.Visible ? 6f : 4f;
                _dot.style.width = _dot.style.height = Px(size);
                _dot.style.marginLeft = _dot.style.marginTop = Px(-size * 0.5f);
            }
            bool showPrompt = prompt.Visible;
            Show(_promptBox, showPrompt);
            Show(_promptReason, showPrompt && prompt.IsBlocked);
            Show(_holdTrack, showPrompt && prompt.IsHold);
            if (showPrompt)
            {
                if (prompt.LabelKey != _lastPromptKey || gamepad != _lastGamepad)
                {
                    _lastPromptKey = prompt.LabelKey;
                    _lastGamepad = gamepad;
                    string key = player != null && player.Input != null ? player.Input.BindingLabel("Interact", gamepad) : string.Empty;
                    _promptKey.text = key;
                    Show(_promptKey, !string.IsNullOrEmpty(key));
                    _promptLabel.text = Text(prompt.LabelKey);
                }

                if (prompt.BlockedReasonKey != _lastReasonKey)
                {
                    _lastReasonKey = prompt.BlockedReasonKey;
                    _promptReason.text = Text(prompt.BlockedReasonKey);
                }

                _promptBox.style.opacity = prompt.Alpha * (prompt.IsBlocked ? 0.6f : 1f);
                _promptReason.style.opacity = prompt.Alpha;
                _holdFill.style.width = Length.Percent(prompt.Hold01 * 100f);
            }

            WatchView watch = _model.Watch;
            Show(_watch, watch.Visible);
            if (watch.Visible)
            {
                _watch.style.opacity = watch.Alpha;
                if (watch.HeartRateBpm != _lastBpm)
                {
                    _lastBpm = watch.HeartRateBpm;
                    _watchBpm.text = watch.HeartRateBpm + " BPM"; // changes at most a few times per second
                }

                if (watch.ConditionKey != _lastCondition)
                {
                    _lastCondition = watch.ConditionKey;
                    _watchCondition.text = Text(watch.ConditionKey);
                    _watchCondition.EnableInClassList("hb-text-safe", watch.ConditionKey == HudModel.ConditionStable);
                    _watchCondition.EnableInClassList("hb-text-warning", watch.ConditionKey == HudModel.ConditionInjured);
                    _watchCondition.EnableInClassList("hb-text-danger", watch.ConditionKey == HudModel.ConditionCritical);
                }

                if (watch.Injuries != _lastInjuries)
                {
                    _lastInjuries = watch.Injuries;
                    _watchInjuries.text = InjuryText(watch.Injuries);
                }

                _staminaFill.style.width = Length.Percent(watch.Stamina01 * 100f);
                _couplingFill.style.width = Length.Percent(watch.Coupling01 * 100f);
            }

            for (int i = 0; i < _toastLabels.Length; i++)
            {
                bool visible = i < _model.Toasts.Count;
                Show(_toastLabels[i], visible);
                if (visible)
                {
                    Toast t = _model.Toasts[i];
                    if (_toastKeys[i] != t.TextKey || _toastArgs[i] != t.Argument || _toastCounts[i] != t.Count)
                    {
                        _toastKeys[i] = t.TextKey;
                        _toastArgs[i] = t.Argument;
                        _toastCounts[i] = t.Count;
                        string arg = string.IsNullOrEmpty(t.Argument) ? string.Empty : Text(t.Argument.StartsWith("item.", StringComparison.Ordinal) ? t.Argument + ".name" : t.Argument);
                        string text = string.IsNullOrEmpty(arg) ? Text(t.TextKey) : Text(t.TextKey) + " " + arg;
                        _toastLabels[i].text = t.Count > 1 ? text + " ×" + t.Count : text;
                        _toastLabels[i].EnableInClassList("hb-text-warning", t.IsWarning);
                    }

                    _toastLabels[i].style.opacity = t.Alpha;
                }
            }

            float saved = _model.SaveIndicatorAlpha;
            Show(_saved, saved > 0f);
            _saved.style.opacity = saved;
        }

        private void OnInventoryChanged(InventoryChanged change)
        {
            if (change.Kind == InventoryChangeKind.Added)
            {
                _model.ShowToast(HudModel.ToastItemAdded, change.ItemId, false);
            }
            else if (change.Kind == InventoryChangeKind.Used)
            {
                _model.ShowToast(HudModel.ToastItemUsed, change.ItemId, false);
            }
        }

        private void OnInteraction(InteractionPerformed performed)
        {
            if (performed.Result == InteractionResult.Blocked && _focus != null && _focus.HasFocus && !string.IsNullOrEmpty(_focus.CurrentPrompt.BlockedReasonKey))
            {
                _model.ShowToast(_focus.CurrentPrompt.BlockedReasonKey, string.Empty, true);
            }
        }

        private string Text(string key)
        {
            if (string.IsNullOrEmpty(key))
            {
                return string.Empty;
            }

            return _localization != null && _localization.TryGet(key, out string value) ? value : key;
        }

        private string InjuryText(InjuryKinds injuries)
        {
            if (injuries == InjuryKinds.None)
            {
                return string.Empty;
            }

            string text = string.Empty;
            if ((injuries & InjuryKinds.Bleeding) != 0)
            {
                text += Text("hud.watch.injury_bleeding") + "  ";
            }

            if ((injuries & InjuryKinds.Fracture) != 0)
            {
                text += Text("hud.watch.injury_fracture") + "  ";
            }

            if ((injuries & InjuryKinds.Concussion) != 0)
            {
                text += Text("hud.watch.injury_concussion") + "  ";
            }

            if ((injuries & InjuryKinds.Burn) != 0)
            {
                text += Text("hud.watch.injury_burn");
            }

            return text.TrimEnd();
        }

        private void Build()
        {
            _root = _document != null ? _document.rootVisualElement : null;
            if (_root == null)
            {
                return;
            }

            _root.Clear();
            _root.pickingMode = PickingMode.Ignore;

            // Center dot: deliberately tiny and neutral (theme meter fill colour).
            _dot = new VisualElement { name = "interaction-dot", pickingMode = PickingMode.Ignore };
            _dot.AddToClassList("hb-meter__fill");
            Absolute(_dot, 50f, 50f);
            _dot.style.width = _dot.style.height = Px(4f);
            _dot.style.marginLeft = _dot.style.marginTop = Px(-2f);
            SetRadius(_dot, 4f);
            _root.Add(_dot);

            var promptArea = new VisualElement { name = "prompt-area", pickingMode = PickingMode.Ignore };
            Absolute(promptArea, 30f, 53f);
            promptArea.style.width = Length.Percent(40f);
            promptArea.style.alignItems = Align.Center;
            _promptBox = new VisualElement { name = "prompt", pickingMode = PickingMode.Ignore };
            _promptBox.AddToClassList("hb-prompt");
            _promptBox.style.flexDirection = FlexDirection.Row;
            _promptBox.style.alignItems = Align.Center;
            _promptKey = NewLabel("hb-prompt__key");
            _promptLabel = NewLabel("hb-text-body");
            _promptBox.Add(_promptKey);
            _promptBox.Add(_promptLabel);
            _promptReason = NewLabel("hb-text-caption");
            _promptReason.AddToClassList("hb-text-warning");
            _holdTrack = Meter(out _holdFill, null);
            _holdTrack.style.width = Px(160f);
            _holdTrack.style.marginTop = Px(6f);
            promptArea.Add(_promptBox);
            promptArea.Add(_promptReason);
            promptArea.Add(_holdTrack);
            _root.Add(promptArea);

            _watch = new VisualElement { name = "rescue-watch", pickingMode = PickingMode.Ignore };
            _watch.AddToClassList("hb-panel");
            _watch.AddToClassList("hb-panel--elevated");
            Absolute(_watch, 3f, 70f);
            _watch.style.width = Px(230f);
            _watchBpm = NewLabel("hb-text-title");
            _watchCondition = NewLabel("hb-text-body");
            _watchInjuries = NewLabel("hb-text-caption");
            _watchInjuries.AddToClassList("hb-text-danger");
            _watch.Add(_watchBpm);
            _watch.Add(_watchCondition);
            _watch.Add(_watchInjuries);
            VisualElement stamina = Meter(out _staminaFill, "hb-meter--safe");
            stamina.style.marginTop = Px(8f);
            VisualElement coupling = Meter(out _couplingFill, "hb-meter--warning");
            coupling.style.marginTop = Px(4f);
            _watch.Add(stamina);
            _watch.Add(coupling);
            _root.Add(_watch);

            _toastColumn = new VisualElement { name = "toasts", pickingMode = PickingMode.Ignore };
            Absolute(_toastColumn, 30f, 80f);
            _toastColumn.style.width = Length.Percent(40f);
            _toastColumn.style.alignItems = Align.Center;
            for (int i = 0; i < _toastLabels.Length; i++)
            {
                _toastLabels[i] = NewLabel("hb-text-body");
                _toastLabels[i].style.marginTop = Px(4f);
                _toastColumn.Add(_toastLabels[i]);
            }

            _root.Add(_toastColumn);

            _saved = NewLabel("hb-text-caption");
            Absolute(_saved, 88f, 4f);
            _root.Add(_saved);
            _saved.text = Text(HudModel.ToastSaved);

            _lastPromptKey = null;
            _lastReasonKey = null;
            _lastBpm = -1;
            _lastCondition = null;
            _lastInjuries = (InjuryKinds)(-1);
        }

        private static VisualElement Meter(out VisualElement fill, string variant)
        {
            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.AddToClassList("hb-meter");
            if (variant != null)
            {
                track.AddToClassList(variant);
            }

            fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList("hb-meter__fill");
            fill.style.width = Length.Percent(0f);
            track.Add(fill);
            return track;
        }

        private static Label NewLabel(string cssClass)
        {
            var label = new Label { pickingMode = PickingMode.Ignore };
            label.AddToClassList(cssClass);
            return label;
        }

        private static void Absolute(VisualElement e, float leftPercent, float topPercent)
        {
            e.style.position = Position.Absolute;
            e.style.left = Length.Percent(leftPercent);
            e.style.top = Length.Percent(topPercent);
        }

        private static void SetRadius(VisualElement e, float px)
        {
            e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = Px(px);
        }

        private static StyleLength Px(float value) => new StyleLength(new Length(value, LengthUnit.Pixel));

        private static void Show(VisualElement e, bool visible)
        {
            DisplayStyle d = visible ? DisplayStyle.Flex : DisplayStyle.None;
            if (e.style.display != d)
            {
                e.style.display = d;
            }
        }
    }
}
