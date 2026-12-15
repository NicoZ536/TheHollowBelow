using System;
using System.Collections.Generic;

namespace HollowBelow.Gameplay.Hud
{
    /// <summary>Interaction prompt state for the view (GDD §8: dot + short text, nothing more).</summary>
    public struct PromptView
    {
        public bool Visible;
        public float Alpha;
        public string LabelKey;
        public bool IsBlocked;
        public string BlockedReasonKey;
        public float Hold01;
        public bool IsHold;
    }

    /// <summary>The rescue watch on the wrist ("Rettungsuhr", GDD §8): vitals only when the player looks at it.</summary>
    public struct WatchView
    {
        public bool Visible;
        public float Alpha;
        public int HeartRateBpm;
        public string ConditionKey;
        public InjuryKinds Injuries;
        public float Stamina01;
        public float Coupling01;
    }

    public struct Toast
    {
        public string TextKey;
        public string Argument;
        public int Count;
        public float Age;
        public float Alpha;
        public bool IsWarning;
    }

    /// <summary>Per-frame inputs from the game (Runtime gathers them).</summary>
    public struct HudInputs
    {
        public bool HasFocus;
        public PromptInfo Prompt;
        public float Hold01;
        public float Health01;
        public float Stress01;
        public float Stamina01;
        public float Coupling01;
        public InjuryKinds Injuries;
        public bool WatchPressed;
        public bool WatchHeld;
        public bool PlayerControllable;
    }

    /// <summary>
    /// Presentation logic of the minimal HUD, engine-free and testable: prompt fades, the rescue watch (heart rate from
    /// health/stress/exertion, condition, injuries), short item feedback toasts and the save indicator.
    /// The UI Toolkit view (Runtime GameplayHud) only renders these values.
    /// </summary>
    public sealed class HudModel
    {
        public const string ConditionStable = "hud.watch.condition_stable";
        public const string ConditionInjured = "hud.watch.condition_injured";
        public const string ConditionCritical = "hud.watch.condition_critical";
        public const string ToastItemAdded = "hud.toast.item_added";
        public const string ToastItemUsed = "hud.toast.item_used";
        public const string ToastSaved = "hud.toast.saved";
        public const int MaxToasts = 3;

        private readonly List<Toast> _toasts = new List<Toast>(MaxToasts + 1);
        private float _watchTimer;
        private float _heartRate = 66f;
        private InjuryKinds _lastInjuries;
        private float _saveTimer;
        private PromptView _prompt;
        private WatchView _watch;

        public float PromptFadeIn { get; set; } = 0.12f;

        public float PromptFadeOut { get; set; } = 0.2f;

        public float WatchShowSeconds { get; set; } = 5f;

        public float WatchAutoShowSeconds { get; set; } = 3f;

        public float ToastLifeSeconds { get; set; } = 2.8f;

        public float ToastMergeSeconds { get; set; } = 1.5f;

        public float SaveIndicatorSeconds { get; set; } = 2.5f;

        public PromptView Prompt => _prompt;

        public WatchView Watch => _watch;

        public IReadOnlyList<Toast> Toasts => _toasts;

        /// <summary>0..1 opacity of the small "saved" indicator.</summary>
        public float SaveIndicatorAlpha => _saveTimer <= 0f ? 0f : MathX.Clamp01(_saveTimer / 0.5f);

        public void ShowToast(string textKey, string argument, bool isWarning)
        {
            for (int i = 0; i < _toasts.Count; i++)
            {
                Toast t = _toasts[i];
                if (t.TextKey == textKey && t.Argument == argument && t.Age < ToastMergeSeconds)
                {
                    t.Count++;
                    t.Age = 0f;
                    _toasts[i] = t;
                    return;
                }
            }

            _toasts.Add(new Toast { TextKey = textKey, Argument = argument ?? string.Empty, Count = 1, Age = 0f, Alpha = 1f, IsWarning = isWarning });
            if (_toasts.Count > MaxToasts)
            {
                _toasts.RemoveAt(0);
            }
        }

        public void NotifySaved() => _saveTimer = SaveIndicatorSeconds;

        public void Tick(in HudInputs input, float deltaTime)
        {
            if (deltaTime < 0f)
            {
                deltaTime = 0f;
            }

            UpdatePrompt(input, deltaTime);
            UpdateWatch(input, deltaTime);
            UpdateToasts(deltaTime);
            _saveTimer = MathX.Max(0f, _saveTimer - deltaTime);
        }

        /// <summary>Resting 62 bpm; stress, injuries and exertion raise it (capped at 185).</summary>
        public static float TargetHeartRate(float health01, float stress01, float stamina01) =>
            MathX.Clamp(62f + stress01 * 70f + (1f - health01) * 35f + (1f - stamina01) * 25f, 50f, 185f);

        public static string ConditionFor(float health01, InjuryKinds injuries)
        {
            if (health01 < 0.35f)
            {
                return ConditionCritical;
            }

            return health01 < 0.7f || injuries != InjuryKinds.None ? ConditionInjured : ConditionStable;
        }

        private void UpdatePrompt(in HudInputs input, float dt)
        {
            bool show = input.HasFocus && input.PlayerControllable;
            if (show)
            {
                _prompt.LabelKey = input.Prompt.LabelKey;
                _prompt.IsBlocked = input.Prompt.IsBlocked;
                _prompt.BlockedReasonKey = input.Prompt.BlockedReasonKey;
                _prompt.IsHold = input.Prompt.HoldSeconds > 0f && !input.Prompt.IsBlocked;
                _prompt.Hold01 = MathX.Clamp01(input.Hold01);
            }
            else
            {
                _prompt.Hold01 = 0f;
            }

            float rate = show ? 1f / MathX.Max(0.01f, PromptFadeIn) : -1f / MathX.Max(0.01f, PromptFadeOut);
            _prompt.Alpha = MathX.Clamp01(_prompt.Alpha + rate * dt);
            _prompt.Visible = _prompt.Alpha > 0.001f;
        }

        private void UpdateWatch(in HudInputs input, float dt)
        {
            if (input.WatchPressed)
            {
                _watchTimer = _watchTimer > 0.2f && !input.WatchHeld ? 0f : WatchShowSeconds; // press again hides
            }

            if (input.WatchHeld)
            {
                _watchTimer = MathX.Max(_watchTimer, 0.3f);
            }

            if (input.Injuries != _lastInjuries)
            {
                // A new injury makes the player glance at the watch.
                if ((input.Injuries & ~_lastInjuries) != 0)
                {
                    _watchTimer = MathX.Max(_watchTimer, WatchAutoShowSeconds);
                }

                _lastInjuries = input.Injuries;
            }

            if (!input.PlayerControllable)
            {
                _watchTimer = 0f;
            }

            _watchTimer = MathX.Max(0f, _watchTimer - dt);
            float target = TargetHeartRate(input.Health01, input.Stress01, input.Stamina01);
            _heartRate = GameplayMath.Damp(_heartRate, target, 0.8f, dt);
            float alphaTarget = _watchTimer > 0f ? 1f : 0f;
            _watch.Alpha = MathX.MoveTowards(_watch.Alpha, alphaTarget, dt * 5f);
            _watch.Visible = _watch.Alpha > 0.001f;
            _watch.HeartRateBpm = MathX.RoundToInt(_heartRate);
            _watch.ConditionKey = ConditionFor(input.Health01, input.Injuries);
            _watch.Injuries = input.Injuries;
            _watch.Stamina01 = MathX.Clamp01(input.Stamina01);
            _watch.Coupling01 = MathX.Clamp01(input.Coupling01);
        }

        private void UpdateToasts(float dt)
        {
            for (int i = _toasts.Count - 1; i >= 0; i--)
            {
                Toast t = _toasts[i];
                t.Age += dt;
                if (t.Age >= ToastLifeSeconds)
                {
                    _toasts.RemoveAt(i);
                    continue;
                }

                float remaining = ToastLifeSeconds - t.Age;
                t.Alpha = MathX.Clamp01(MathX.Min(t.Age / 0.15f, remaining / 0.5f));
                _toasts[i] = t;
            }
        }
    }
}
