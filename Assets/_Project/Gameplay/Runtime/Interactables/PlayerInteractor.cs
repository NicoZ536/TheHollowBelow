using System.Collections.Generic;
using HollowBelow.Contracts.Interaction;
using HollowBelow.Contracts.Inventory;
using HollowBelow.Contracts.Settings;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Events;
using HollowBelow.Core.Settings;
using HollowBelow.Gameplay.Interaction;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// Finds interactables in front of the camera (one SphereCastNonAlloc per frame on layer Interactable, max 2 m,
    /// line-of-sight check against world geometry) and runs the domain InteractionController (press/hold, accessibility
    /// hold-to-press, InteractionPerformed). Collider → IInteractable lookups are cached (no GetComponent per frame).
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerController))]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        private const int MaxHits = 8;

        [SerializeField] private float _maxDistance = 2f;
        [SerializeField] private float _castRadius = 0.12f;
        [SerializeField] private LayerMask _interactableMask = 1 << InteractableBehaviour.InteractableLayer;
        [SerializeField] private LayerMask _occluderMask = (1 << HollowBelow.Contracts.Ids.GameLayers.WorldStatic) | (1 << HollowBelow.Contracts.Ids.GameLayers.WorldDynamic);

        private readonly RaycastHit[] _hits = new RaycastHit[MaxHits];
        private readonly List<InteractionCandidate> _candidates = new List<InteractionCandidate>(MaxHits);
        private readonly ContractTarget[] _targets = new ContractTarget[MaxHits];
        private readonly Dictionary<Collider, IInteractable> _cache = new Dictionary<Collider, IInteractable>();
        private readonly InteractionSelector _selector = new InteractionSelector();
        private PlayerController _player;
        private InteractionController _controller;
        private IInventoryService _inventory;
        private ISettingsService _settings;
        private IInteractable _exclusive;
        private readonly ContractTarget _exclusiveTarget = new ContractTarget();

        public InteractionController Controller => _controller;

        private void Awake()
        {
            _player = GetComponent<PlayerController>();
            for (int i = 0; i < MaxHits; i++)
            {
                _targets[i] = new ContractTarget();
            }

            IEventBus bus = Game.IsReady ? Game.Events : null;
            PlayerInputLock inputLock = null;
            if (Game.IsReady)
            {
                Game.Services.TryResolve(out inputLock);
                Game.Services.TryResolve(out _inventory);
                Game.Services.TryResolve(out _settings);
            }

            _controller = new InteractionController(bus, inputLock);
            _selector.MaxDistance = _maxDistance;
            if (Game.IsReady && Game.Services.TryResolve(out InteractionFocusService focus))
            {
                focus.Source = _controller;
            }
        }

        /// <summary>While set (hiding, seated), only this object can be used (e.g. "leave locker").</summary>
        public void SetExclusive(IInteractable target) => _exclusive = target;

        private void Update()
        {
            if (_settings != null)
            {
                _controller.HoldToPress = _settings.GetBool(SettingKeys.HoldToPress, false);
            }

            PlayerMode mode = _player.Mode;
            if (mode == PlayerMode.Dead || mode == PlayerMode.Inspecting || _player.CameraRig == null)
            {
                _controller.ClearFocus();
                return;
            }

            Vector3 eye = _player.CameraRig.CameraPosition;
            Vector3 forward = _player.CameraRig.CameraForward;
            var request = new InteractionRequest(gameObject.GetInstanceID(), eye, forward, _inventory);
            PlayerInputFrame input = _player.LastInput;
            IInteractionTarget focus;

            if (_exclusive != null)
            {
                _exclusiveTarget.Bind(_exclusive, request);
                focus = _exclusiveTarget;
            }
            else
            {
                focus = FindFocus(eye, forward, request);
            }

            _controller.Tick(focus, input.InteractPressed, input.InteractHeld, Time.deltaTime);
        }

        private IInteractionTarget FindFocus(Vector3 eye, Vector3 forward, in InteractionRequest request)
        {
            _candidates.Clear();
            int count = Physics.SphereCastNonAlloc(eye, _castRadius, forward, _hits, _maxDistance, _interactableMask, QueryTriggerInteraction.Collide);
            int used = 0;
            for (int i = 0; i < count && used < MaxHits; i++)
            {
                Collider col = _hits[i].collider;
                if (!_cache.TryGetValue(col, out IInteractable interactable))
                {
                    interactable = col.GetComponentInParent<IInteractable>();
                    _cache[col] = interactable;
                }

                if (interactable == null || (interactable as Object) == null)
                {
                    continue;
                }

                Vector3 point = interactable is InteractableBehaviour b ? b.FocusPoint : _hits[i].point;
                if (_hits[i].distance <= 0f && _hits[i].point == Vector3.zero)
                {
                    point = col.ClosestPoint(eye); // overlapping at cast start
                }

                bool visible = !Physics.Linecast(eye, point, _occluderMask, QueryTriggerInteraction.Ignore)
                               || IsOwnCollider(interactable, point, eye);
                ContractTarget target = _targets[used++];
                target.Bind(interactable, request);
                _candidates.Add(new InteractionCandidate(target, point.ToDomain(), visible));
            }

            IInteractionTarget current = _controller.Focus;
            IInteractionTarget selected = _selector.Select(_candidates, eye.ToDomain(), forward.ToDomain(), MatchCurrent(current));
            return selected;
        }

        /// <summary>The occlusion ray may hit the interactable's own static collider (doors are on WorldStatic too).</summary>
        private bool IsOwnCollider(IInteractable interactable, Vector3 point, Vector3 eye)
        {
            if (!Physics.Linecast(eye, point, out RaycastHit hit, _occluderMask, QueryTriggerInteraction.Ignore))
            {
                return true;
            }

            return hit.collider.GetComponentInParent<IInteractable>() == interactable;
        }

        /// <summary>Hysteresis needs the same adapter instance for the currently focused object.</summary>
        private IInteractionTarget MatchCurrent(IInteractionTarget current)
        {
            if (!(current is ContractTarget focused))
            {
                return null;
            }

            for (int i = 0; i < _candidates.Count; i++)
            {
                var candidate = (ContractTarget)_candidates[i].Target;
                if (candidate.Target == focused.Target)
                {
                    return candidate;
                }
            }

            return null;
        }

        /// <summary>Adapts a contract IInteractable (+ request) to the domain interaction target.</summary>
        private sealed class ContractTarget : IInteractionTarget
        {
            private InteractionRequest _request;

            public IInteractable Target { get; private set; }

            public string TargetId => Target?.InteractableId ?? string.Empty;

            public void Bind(IInteractable target, in InteractionRequest request)
            {
                Target = target;
                _request = request;
            }

            public bool TryGetPrompt(out PromptInfo prompt)
            {
                if (Target != null && Target.TryGetPrompt(_request, out InteractionPrompt p))
                {
                    prompt = p.ToDomain();
                    return true;
                }

                prompt = default;
                return false;
            }

            public InteractOutcome Interact() => Target != null ? Target.Interact(_request).ToDomain() : InteractOutcome.Failed;
        }
    }

    /// <summary>HUD access to the player's current interaction focus (registered by the installer).</summary>
    public sealed class InteractionFocusService : IInteractionFocusQuery
    {
        public IInteractionFocusQuery Source { get; set; }

        public bool HasFocus => Source != null && Source.HasFocus;

        public PromptInfo CurrentPrompt => Source != null ? Source.CurrentPrompt : default;

        public float HoldProgress01 => Source != null ? Source.HoldProgress01 : 0f;
    }
}
