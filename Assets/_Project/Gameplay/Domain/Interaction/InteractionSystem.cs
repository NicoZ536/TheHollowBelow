using System;
using System.Collections.Generic;
using HollowBelow.Core.Events;

namespace HollowBelow.Gameplay.Interaction
{
    /// <summary>
    /// Domain view of something the player can use. The Runtime adapts Contracts.Interaction.IInteractable
    /// (and its InteractionRequest) to this port; domain models such as doors implement it directly in tests.
    /// </summary>
    public interface IInteractionTarget
    {
        /// <summary>Stable id ("door.z2_ward_a") or empty.</summary>
        string TargetId { get; }

        bool TryGetPrompt(out PromptInfo prompt);

        InteractOutcome Interact();
    }

    /// <summary>Read access to the input lock (port of Contracts.Player.IPlayerInputLock).</summary>
    public interface IInputLockQuery
    {
        bool IsLocked { get; }
    }

    /// <summary>A potential interaction target found by the engine's physics query.</summary>
    public readonly struct InteractionCandidate
    {
        public InteractionCandidate(IInteractionTarget target, Vec3 focusPoint, bool hasLineOfSight)
        {
            Target = target;
            FocusPoint = focusPoint;
            HasLineOfSight = hasLineOfSight;
        }

        public IInteractionTarget Target { get; }

        /// <summary>Point the player looks at to use it (handle, button, item center).</summary>
        public Vec3 FocusPoint { get; }

        public bool HasLineOfSight { get; }
    }

    /// <summary>Published when the focused interactable or its prompt changes (UI shows a small, unobtrusive hint).</summary>
    public readonly struct InteractionFocusChanged
    {
        public InteractionFocusChanged(bool hasFocus, string interactableId, PromptInfo prompt)
        {
            HasFocus = hasFocus;
            InteractableId = interactableId ?? string.Empty;
            Prompt = prompt;
        }

        public bool HasFocus { get; }

        public string InteractableId { get; }

        public PromptInfo Prompt { get; }
    }

    /// <summary>Read access for the HUD (focus prompt and hold progress are polled each frame, not evented).</summary>
    public interface IInteractionFocusQuery
    {
        bool HasFocus { get; }

        PromptInfo CurrentPrompt { get; }

        /// <summary>0..1 while a hold interaction is in progress.</summary>
        float HoldProgress01 { get; }
    }

    /// <summary>
    /// Chooses the best interactable in front of the player: small view cone, prefers what the crosshair points at,
    /// then proximity. Keeps the current focus unless another target is clearly better (no prompt flicker).
    /// </summary>
    public sealed class InteractionSelector
    {
        public float MaxDistance { get; set; } = 2.1f;

        public float MaxAngleDegrees { get; set; } = 22f;

        /// <summary>Score bonus for the currently focused target.</summary>
        public float Hysteresis { get; set; } = 0.12f;

        public IInteractionTarget Select(IReadOnlyList<InteractionCandidate> candidates, Vec3 eye, Vec3 forward, IInteractionTarget current)
        {
            IInteractionTarget best = null;
            float bestScore = float.MinValue;
            if (candidates == null)
            {
                return null;
            }

            for (int i = 0; i < candidates.Count; i++)
            {
                InteractionCandidate c = candidates[i];
                if (c.Target == null || !c.HasLineOfSight)
                {
                    continue;
                }

                float distance = Vec3.Distance(eye, c.FocusPoint);
                if (distance > MaxDistance)
                {
                    continue;
                }

                // Close objects get a wider cone (a drawer right under the camera).
                float angle = GameplayMath.AngleTo(eye, forward, c.FocusPoint);
                float allowed = MaxAngleDegrees * MathX.Lerp(1.6f, 1f, MathX.Clamp01(distance / MaxDistance));
                if (angle > allowed)
                {
                    continue;
                }

                float score = (1f - angle / allowed) * 0.7f + (1f - distance / MaxDistance) * 0.3f;
                if (ReferenceEquals(c.Target, current))
                {
                    score += Hysteresis;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    best = c.Target;
                }
            }

            return best;
        }
    }

    /// <summary>
    /// Runs the press/hold interaction flow for the focused target and publishes the contract events.
    /// Hold interactions (forcing a door, searching a body) can be converted to presses (accessibility).
    /// </summary>
    public sealed class InteractionController : IInteractionFocusQuery
    {
        private readonly IEventBus _eventBus;
        private readonly IInputLockQuery _inputLock;
        private IInteractionTarget _focus;
        private bool _hasPrompt;
        private PromptInfo _prompt;
        private float _holdTime;
        private bool _holdConsumed;
        private float _cooldown;

        public InteractionController(IEventBus eventBus, IInputLockQuery inputLock)
        {
            _eventBus = eventBus;
            _inputLock = inputLock;
        }

        /// <summary>SettingKeys.HoldToPress: hold interactions complete on press.</summary>
        public bool HoldToPress { get; set; }

        public float CooldownSeconds { get; set; } = 0.25f;

        public IInteractionTarget Focus => _focus;

        public bool HasFocus => _focus != null && _hasPrompt;

        public PromptInfo CurrentPrompt => _prompt;

        public float HoldProgress01 { get; private set; }

        /// <summary>Result of the last executed interaction (for feedback/tests).</summary>
        public InteractOutcome? LastResult { get; private set; }

        public void Tick(IInteractionTarget focusTarget, bool pressed, bool held, float deltaTime)
        {
            _cooldown = MathX.Max(0f, _cooldown - deltaTime);
            LastResult = null;

            if (_inputLock != null && _inputLock.IsLocked)
            {
                focusTarget = null;
            }

            bool hasPrompt = false;
            PromptInfo prompt = default;
            if (focusTarget != null)
            {
                hasPrompt = focusTarget.TryGetPrompt(out prompt);
            }

            if (!ReferenceEquals(focusTarget, _focus) || hasPrompt != _hasPrompt || !SamePrompt(prompt, _prompt))
            {
                bool targetChanged = !ReferenceEquals(focusTarget, _focus);
                _focus = focusTarget;
                _hasPrompt = hasPrompt;
                _prompt = hasPrompt ? prompt : default;
                if (targetChanged)
                {
                    ResetHold();
                }

                _eventBus?.Publish(new InteractionFocusChanged(HasFocus, focusTarget?.TargetId, _prompt));
            }

            if (!HasFocus)
            {
                ResetHold();
                return;
            }

            float holdSeconds = HoldToPress ? 0f : _prompt.HoldSeconds;
            if (holdSeconds <= 0f || _prompt.IsBlocked)
            {
                if (pressed && _cooldown <= 0f)
                {
                    Execute();
                }

                return;
            }

            if (!held)
            {
                ResetHold();
                return;
            }

            if (_holdConsumed)
            {
                return;
            }

            _holdTime += deltaTime;
            HoldProgress01 = MathX.Clamp01(_holdTime / holdSeconds);
            if (HoldProgress01 >= 1f && _cooldown <= 0f)
            {
                _holdConsumed = true;
                Execute();
            }
        }

        /// <summary>Drops the focus (player died, entered a cutscene).</summary>
        public void ClearFocus()
        {
            if (_focus == null && !_hasPrompt)
            {
                return;
            }

            _focus = null;
            _hasPrompt = false;
            _prompt = default;
            ResetHold();
            _eventBus?.Publish(new InteractionFocusChanged(false, null, default));
        }

        private void Execute()
        {
            IInteractionTarget target = _focus;
            InteractOutcome result = target.Interact();
            LastResult = result;
            _cooldown = CooldownSeconds;
            HoldProgress01 = 0f;
            _holdTime = 0f;
            _eventBus?.Publish(new InteractionDone(target.TargetId, _prompt.Kind, result));
        }

        private void ResetHold()
        {
            _holdTime = 0f;
            HoldProgress01 = 0f;
            _holdConsumed = false;
        }

        private static bool SamePrompt(in PromptInfo a, in PromptInfo b) =>
            a.Kind == b.Kind && a.LabelKey == b.LabelKey && a.IsBlocked == b.IsBlocked
            && a.BlockedReasonKey == b.BlockedReasonKey && MathX.Approximately(a.HoldSeconds, b.HoldSeconds);
    }

    public readonly struct PlayerInputLockChanged
    {
        public PlayerInputLockChanged(bool isLocked)
        {
            IsLocked = isLocked;
        }

        public bool IsLocked { get; }
    }

    /// <summary>Reference-counted input lock (Runtime exposes it as Contracts.Player.IPlayerInputLock). Tokens are idempotent to dispose.</summary>
    public sealed class PlayerInputLock : IInputLockQuery
    {
        private readonly IEventBus _eventBus;
        private readonly List<Token> _tokens = new List<Token>();

        public PlayerInputLock(IEventBus eventBus)
        {
            _eventBus = eventBus;
        }

        public bool IsLocked => _tokens.Count > 0;

        public int LockCount => _tokens.Count;

        /// <summary>Reasons of active locks (debug overlay).</summary>
        public IEnumerable<string> ActiveReasons
        {
            get
            {
                foreach (Token token in _tokens)
                {
                    yield return token.Reason;
                }
            }
        }

        public IDisposable Acquire(string reason)
        {
            var token = new Token(this, string.IsNullOrEmpty(reason) ? "unspecified" : reason);
            _tokens.Add(token);
            if (_tokens.Count == 1)
            {
                _eventBus?.Publish(new PlayerInputLockChanged(true));
            }

            return token;
        }

        /// <summary>Releases every lock (session reset / load).</summary>
        public void ReleaseAll()
        {
            if (_tokens.Count == 0)
            {
                return;
            }

            foreach (Token token in _tokens)
            {
                token.MarkReleased();
            }

            _tokens.Clear();
            _eventBus?.Publish(new PlayerInputLockChanged(false));
        }

        private void Release(Token token)
        {
            if (_tokens.Remove(token) && _tokens.Count == 0)
            {
                _eventBus?.Publish(new PlayerInputLockChanged(false));
            }
        }

        private sealed class Token : IDisposable
        {
            private PlayerInputLock _owner;

            public Token(PlayerInputLock owner, string reason)
            {
                _owner = owner;
                Reason = reason;
            }

            public string Reason { get; }

            public void MarkReleased() => _owner = null;

            public void Dispose()
            {
                PlayerInputLock owner = _owner;
                _owner = null;
                owner?.Release(this);
            }
        }
    }
}
