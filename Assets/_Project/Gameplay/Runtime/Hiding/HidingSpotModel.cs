using System;
using System.Collections.Generic;
using HollowBelow.Contracts.Interaction;
using UnityEngine;

namespace HollowBelow.Gameplay.Hiding
{
    public enum HidingSpotKind
    {
        Locker = 0,
        UnderBed = 1,
        Closet = 2,
        UnderDesk = 3
    }

    public enum HidingState
    {
        Empty = 0,
        Entering = 1,
        Inside = 2,
        Exiting = 3
    }

    [Serializable]
    public sealed class HidingConfig
    {
        public float EnterSeconds = 0.9f;
        public float ExitSeconds = 0.8f;
        public float EnterNoiseRadius = 3f;
        public float QuietEnterNoiseRadius = 1.2f;

        /// <summary>Breath capacity in seconds of holding.</summary>
        public float BreathHoldSeconds = 9f;
        public float BreathRecoverPerSecond = 0.25f;

        /// <summary>Loud gasp when the player runs out of breath.</summary>
        public float GaspNoiseRadius = 6f;

        /// <summary>Stress above which normal breathing inside a hiding spot is audible to sensitive creatures.</summary>
        public float AudibleBreathStress = 0.55f;
        public float BreathNoiseRadius = 2.5f;
    }

    public readonly struct HidingStateChanged
    {
        public HidingStateChanged(string spotId, HidingState state)
        {
            SpotId = spotId ?? string.Empty;
            State = state;
        }

        public string SpotId { get; }

        public HidingState State { get; }
    }

    /// <summary>
    /// A place the player can hide in. Tracks occupancy, enter/exit transitions, breath holding and whether an enemy
    /// saw the player get in (then searching it is certain to find them).
    /// </summary>
    public sealed class HidingSpotModel
    {
        public const string LabelHide = "ui.interact.hide";
        public const string LabelLeave = "ui.interact.leave_hiding";

        private readonly HidingConfig _config;
        private float _transition;

        public HidingSpotModel(string id, HidingSpotKind kind, Vector3 position, Vector3 searchPosition, HidingConfig config)
        {
            Id = id ?? string.Empty;
            Kind = kind;
            Position = position;
            SearchPosition = searchPosition;
            _config = config ?? new HidingConfig();
            Breath01 = 1f;
        }

        public string Id { get; }

        public HidingSpotKind Kind { get; }

        public Vector3 Position { get; set; }

        /// <summary>Where an enemy stands to open/inspect the spot.</summary>
        public Vector3 SearchPosition { get; set; }

        public HidingState State { get; private set; }

        public bool IsOccupied => State != HidingState.Empty;

        /// <summary>Player is fully hidden (not in transition).</summary>
        public bool IsConcealing => State == HidingState.Inside;

        public bool IsHoldingBreath { get; private set; }

        public float Breath01 { get; private set; }

        /// <summary>An enemy saw the player get in. Cleared when the player leaves.</summary>
        public bool EntryWitnessed { get; private set; }

        /// <summary>Spot was searched by an enemy recently (enemies avoid re-checking the same spot immediately).</summary>
        public float LastSearchedTime { get; private set; } = -1000f;

        public bool TryGetPrompt(out InteractionPrompt prompt)
        {
            switch (State)
            {
                case HidingState.Empty:
                    prompt = new InteractionPrompt(InteractionKind.Hide, LabelHide);
                    return true;
                case HidingState.Inside:
                    prompt = new InteractionPrompt(InteractionKind.Hide, LabelLeave);
                    return true;
                default:
                    prompt = default;
                    return false;
            }
        }

        /// <summary>Starts entering. Returns the noise radius of getting in (0 if not possible).</summary>
        public float BeginEnter(bool quietly)
        {
            if (State != HidingState.Empty)
            {
                return 0f;
            }

            State = HidingState.Entering;
            _transition = 0f;
            EntryWitnessed = false;
            Breath01 = 1f;
            return quietly ? _config.QuietEnterNoiseRadius : _config.EnterNoiseRadius;
        }

        public bool BeginExit()
        {
            if (State != HidingState.Inside)
            {
                return false;
            }

            State = HidingState.Exiting;
            IsHoldingBreath = false;
            _transition = 0f;
            return true;
        }

        /// <summary>Forced removal (enemy drags the player out, load, death).</summary>
        public void ForceEmpty()
        {
            State = HidingState.Empty;
            IsHoldingBreath = false;
            EntryWitnessed = false;
            _transition = 0f;
        }

        public void MarkEntryWitnessed()
        {
            if (IsOccupied)
            {
                EntryWitnessed = true;
            }
        }

        public void SetHoldingBreath(bool hold)
        {
            IsHoldingBreath = hold && IsConcealing && Breath01 > 0f;
        }

        /// <summary>
        /// Enemy inspects the spot. Returns true if the player is found (any occupied state counts: you cannot hide
        /// mid-transition). Spots not witnessed are found only when the enemy actually opens them, which is the caller's decision.
        /// </summary>
        public bool Search(float time)
        {
            LastSearchedTime = time;
            return IsOccupied;
        }

        /// <param name="noiseRadius">Breathing/gasp noise produced this frame (0 = silent).</param>
        public void Tick(float deltaTime, float playerStress01, out float noiseRadius)
        {
            noiseRadius = 0f;
            if (deltaTime <= 0f)
            {
                return;
            }

            switch (State)
            {
                case HidingState.Entering:
                    _transition += deltaTime;
                    if (_transition >= _config.EnterSeconds)
                    {
                        State = HidingState.Inside;
                    }

                    return;
                case HidingState.Exiting:
                    _transition += deltaTime;
                    if (_transition >= _config.ExitSeconds)
                    {
                        ForceEmpty();
                    }

                    return;
                case HidingState.Inside:
                    if (IsHoldingBreath)
                    {
                        Breath01 = Mathf.Max(0f, Breath01 - deltaTime / Mathf.Max(0.1f, _config.BreathHoldSeconds));
                        if (Breath01 <= 0f)
                        {
                            IsHoldingBreath = false;
                            noiseRadius = _config.GaspNoiseRadius;
                        }
                    }
                    else
                    {
                        Breath01 = Mathf.Min(1f, Breath01 + _config.BreathRecoverPerSecond * deltaTime);
                        if (playerStress01 >= _config.AudibleBreathStress)
                        {
                            noiseRadius = _config.BreathNoiseRadius * Mathf.InverseLerp(_config.AudibleBreathStress, 1f, playerStress01);
                        }
                    }

                    return;
            }
        }
    }

    public interface IHidingSpotRegistry
    {
        /// <summary>Spot the player currently occupies, or null.</summary>
        HidingSpotModel Occupied { get; }

        void FindNear(Vector3 position, float radius, List<HidingSpotModel> results);

        bool TryGet(string id, out HidingSpotModel spot);
    }

    public sealed class HidingSpotRegistry : IHidingSpotRegistry
    {
        private readonly List<HidingSpotModel> _spots = new List<HidingSpotModel>();

        public HidingSpotModel Occupied
        {
            get
            {
                foreach (HidingSpotModel s in _spots)
                {
                    if (s.IsOccupied)
                    {
                        return s;
                    }
                }

                return null;
            }
        }

        public IReadOnlyList<HidingSpotModel> All => _spots;

        public void Register(HidingSpotModel spot)
        {
            if (spot != null && !_spots.Contains(spot))
            {
                _spots.Add(spot);
            }
        }

        public void Unregister(HidingSpotModel spot) => _spots.Remove(spot);

        public void FindNear(Vector3 position, float radius, List<HidingSpotModel> results)
        {
            results.Clear();
            float sqr = radius * radius;
            foreach (HidingSpotModel s in _spots)
            {
                if ((s.Position - position).sqrMagnitude <= sqr)
                {
                    results.Add(s);
                }
            }
        }

        public bool TryGet(string id, out HidingSpotModel spot)
        {
            foreach (HidingSpotModel s in _spots)
            {
                if (s.Id == id)
                {
                    spot = s;
                    return true;
                }
            }

            spot = null;
            return false;
        }
    }
}
