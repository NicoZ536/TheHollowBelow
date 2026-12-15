using System;

namespace HollowBelow.World.Domain
{
    public enum FlickerMode
    {
        /// <summary>Mostly on; short irregular dropouts (worn starter of a fluorescent tube).</summary>
        Sputter = 0,

        /// <summary>Mostly off; brief failed ignition attempts (dying tube). Strong tension tool, use sparingly.</summary>
        Dying = 1,

        /// <summary>Always on with subtle intensity ripple (unstable supply, generator load).</summary>
        Unstable = 2
    }

    /// <summary>
    /// Deterministic flicker signal (0..1 intensity multiplier). Engine-independent so it can be unit-tested and stays
    /// allocation-free. With <see cref="ReduceFlashing"/> (accessibility setting a11y.reduce_flashing) hard on/off cuts are
    /// replaced by slow fades (max 1.5 changes of full range per second, no dark phases shorter than 0.6 s).
    /// </summary>
    public sealed class FlickerPattern
    {
        private const float SafeMaxChangePerSecond = 1.5f;
        private const float SafeMinPhaseSeconds = 0.6f;

        private uint _state;
        private float _phaseRemaining;
        private float _target = 1f;
        private float _current = 1f;

        public FlickerPattern(FlickerMode mode, uint seed)
        {
            Mode = mode;
            _state = seed == 0 ? 0x9E3779B9u : seed;
            _current = mode == FlickerMode.Dying ? 0f : 1f;
            _target = _current;
        }

        public FlickerMode Mode { get; }

        public bool ReduceFlashing { get; set; }

        public float Current => _current;

        /// <summary>Advances the signal by <paramref name="deltaTime"/> seconds and returns the intensity multiplier.</summary>
        public float Evaluate(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return _current;
            }

            _phaseRemaining -= deltaTime;
            if (_phaseRemaining <= 0f)
            {
                NextPhase();
            }

            if (ReduceFlashing)
            {
                float maxStep = SafeMaxChangePerSecond * deltaTime;
                float delta = _target - _current;
                _current += Math.Abs(delta) <= maxStep ? delta : Math.Sign(delta) * maxStep;
            }
            else
            {
                _current = _target;
            }

            return _current;
        }

        private void NextPhase()
        {
            float r = NextFloat();
            switch (Mode)
            {
                case FlickerMode.Sputter:
                    if (r < 0.82f)
                    {
                        _target = 0.9f + 0.1f * NextFloat();
                        _phaseRemaining = 0.4f + 3.5f * NextFloat();
                    }
                    else
                    {
                        _target = 0.05f * NextFloat();
                        _phaseRemaining = 0.03f + 0.12f * NextFloat();
                    }

                    break;
                case FlickerMode.Dying:
                    if (r < 0.75f)
                    {
                        _target = 0f;
                        _phaseRemaining = 0.5f + 4f * NextFloat();
                    }
                    else
                    {
                        _target = 0.5f + 0.5f * NextFloat();
                        _phaseRemaining = 0.04f + 0.2f * NextFloat();
                    }

                    break;
                default:
                    _target = 0.82f + 0.18f * NextFloat();
                    _phaseRemaining = 0.05f + 0.25f * NextFloat();
                    break;
            }

            if (ReduceFlashing)
            {
                _phaseRemaining = Math.Max(_phaseRemaining, SafeMinPhaseSeconds);
                _target = Math.Max(_target, Mode == FlickerMode.Dying ? 0f : 0.35f);
            }
        }

        private float NextFloat()
        {
            // xorshift32: tiny, deterministic, no allocations.
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (_state & 0x00FFFFFF) / 16777216f;
        }
    }
}
