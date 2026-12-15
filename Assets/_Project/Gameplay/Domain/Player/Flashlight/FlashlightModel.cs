using System;
using HollowBelow.Core.Save;
using HollowBelow.Gameplay.Progression;

namespace HollowBelow.Gameplay.Player
{
    [Serializable]
    public sealed class FlashlightConfig
    {
        /// <summary>Seconds a fresh battery lasts on Standard difficulty.</summary>
        public float BatteryLifeSeconds = 420f;

        /// <summary>Below this charge the light starts to flicker and dims.</summary>
        public float LowChargeThreshold = 0.15f;

        /// <summary>The light never dims below this fraction while it has charge; at zero charge it goes off (rendering spec #124).</summary>
        public float MinimumDimIntensity = 0.15f;

        public float FlickerFrequency = 9f;
    }

    public readonly struct FlashlightStateChanged
    {
        public FlashlightStateChanged(bool isOn, float charge01)
        {
            IsOn = isOn;
            Charge01 = charge01;
        }

        public bool IsOn { get; }

        public float Charge01 { get; }
    }

    /// <summary>
    /// Battery-powered flashlight: drain, low-battery dimming and flicker, horror interference, forced outages.
    /// Output <see cref="Intensity01"/> drives the engine light; AI perception reads <see cref="IsEmittingLight"/>.
    /// Photosensitivity (rendering spec #124, a11y.reduce_flashing): while lit the intensity never drops below
    /// <see cref="FlashlightConfig.MinimumDimIntensity"/>; automatic on/off changes (flicker drop-outs, interference,
    /// scripted outages) are limited to <see cref="MaxTogglesPerSecond"/> in any one-second window; with
    /// <see cref="ReduceFlashing"/> flicker and interference only dim instead of switching off. Player switching counts
    /// towards the same limit (rapid key mashing is caught up once the window allows, at most one second later); only the
    /// battery running empty switches off immediately.
    /// </summary>
    public sealed class FlashlightModel : ISaveable
    {
        public const string SaveSectionKey = "player.flashlight";

        private readonly FlashlightConfig _config;
        private readonly IDifficultyService _difficulty;
        private float _time;
        private float _interferenceTimer;
        private float _interferenceDuration;
        private float _interferenceStrength;
        private float _forcedOffTimer;
        private readonly float[] _toggleTimes = { -10f, -10f, -10f };
        private int _toggleIndex;
        private bool _lit;

        public FlashlightModel(FlashlightConfig config, IDifficultyService difficulty)
        {
            _config = config ?? new FlashlightConfig();
            _difficulty = difficulty;
            Charge01 = 1f;
        }

        /// <summary>The player owns a flashlight (picked up during the prologue).</summary>
        public bool IsAvailable { get; set; } = true;

        public bool IsOn { get; private set; }

        public float Charge01 { get; private set; }

        public bool IsDepleted => Charge01 <= 0f;

        /// <summary>Final light intensity multiplier 0..1 for this frame.</summary>
        public float Intensity01 { get; private set; }

        public bool IsEmittingLight => IsOn && Intensity01 > 0.1f;

        public const int MaxTogglesPerSecond = 3;

        /// <summary>a11y.reduce_flashing: flicker/interference dim the light instead of switching it off.</summary>
        public bool ReduceFlashing { get; set; }

        /// <summary>Visible on/off transitions in the last second (for tests and debug overlays).</summary>
        public int TogglesInLastSecond
        {
            get
            {
                int n = 0;
                foreach (float t in _toggleTimes)
                {
                    if (_time - t < 1f)
                    {
                        n++;
                    }
                }

                return n;
            }
        }

        public string SaveKey => SaveSectionKey;

        public int SaveVersion => 1;

        /// <summary>Toggles the switch. Returns the new switch state. A dead battery still "clicks" but stays dark.</summary>
        public bool Toggle()
        {
            SetOn(!IsOn);
            return IsOn;
        }

        public void SetOn(bool on)
        {
            if (!IsAvailable)
            {
                IsOn = false;
                return;
            }

            IsOn = on;
        }

        /// <summary>Replaces the battery (inventory consumption is done by the caller).</summary>
        public void InsertFreshBattery()
        {
            Charge01 = 1f;
        }

        /// <summary>Horror/EMP interference: heavy flicker for the duration.</summary>
        public void ApplyInterference(float durationSeconds, float strength01)
        {
            _interferenceDuration = MathX.Max(_interferenceTimer, durationSeconds);
            _interferenceTimer = _interferenceDuration;
            _interferenceStrength = MathX.Clamp01(strength01);
        }

        /// <summary>Light goes completely dark for a moment regardless of the switch (scripted power surge).</summary>
        public void ForceOff(float durationSeconds)
        {
            _forcedOffTimer = MathX.Max(_forcedOffTimer, durationSeconds);
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            _time += deltaTime;
            _interferenceTimer = MathX.Max(0f, _interferenceTimer - deltaTime);
            _forcedOffTimer = MathX.Max(0f, _forcedOffTimer - deltaTime);

            if (IsOn && Charge01 > 0f)
            {
                float drainMult = _difficulty?.Current.BatteryDrainMultiplier ?? 1f;
                Charge01 = MathX.Max(0f, Charge01 - deltaTime * drainMult / MathX.Max(1f, _config.BatteryLifeSeconds));
            }

            Intensity01 = ResolveVisibleIntensity();
        }

        public void Capture(ISaveWriter writer)
        {
            writer.WriteBool("on", IsOn);
            writer.WriteBool("available", IsAvailable);
            writer.WriteFloat("charge", Charge01);
        }

        public void Restore(ISaveReader reader)
        {
            IsOn = reader.GetBool("on", false);
            IsAvailable = reader.GetBool("available", true);
            Charge01 = MathX.Clamp01(reader.GetFloat("charge", 1f));
            _interferenceTimer = 0f;
            _forcedOffTimer = 0f;
            _lit = IsOn && IsAvailable && Charge01 > 0f;
            Intensity01 = _lit ? SteadyIntensity() : 0f;
        }

        /// <summary>Applies the photosensitivity rules to the wanted state (see class summary).</summary>
        private float ResolveVisibleIntensity()
        {
            bool powered = IsOn && IsAvailable && Charge01 > 0f;
            bool wantLit = powered && !HasDropout();
            if (wantLit != _lit)
            {
                if (!powered || CanToggle())
                {
                    _lit = wantLit;
                    _toggleTimes[_toggleIndex] = _time;
                    _toggleIndex = (_toggleIndex + 1) % _toggleTimes.Length;
                }
            }

            return _lit && powered ? SteadyIntensity() : 0f;
        }

        private bool CanToggle() => TogglesInLastSecond < MaxTogglesPerSecond;

        /// <summary>Momentary blackouts: scripted outage always; flicker/interference only without reduce flashing.</summary>
        private bool HasDropout()
        {
            if (_forcedOffTimer > 0f)
            {
                return true;
            }

            if (ReduceFlashing)
            {
                return false;
            }

            if (Charge01 < _config.LowChargeThreshold)
            {
                float low = Charge01 / _config.LowChargeThreshold; // 1 -> 0
                if (MathX.PerlinNoise(_time * _config.FlickerFrequency, 0.37f) < (1f - low) * 0.6f)
                {
                    return true;
                }
            }

            if (_interferenceTimer > 0f)
            {
                float fade = MathX.Clamp01(_interferenceTimer / MathX.Max(0.01f, _interferenceDuration * 0.25f));
                if (MathX.PerlinNoise(_time * _config.FlickerFrequency * 2.3f, 7.7f) < 0.55f * _interferenceStrength * fade)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Lit intensity: dims with a low battery and wavers under interference, never below the floor.</summary>
        private float SteadyIntensity()
        {
            float floor = MathX.Clamp01(_config.MinimumDimIntensity);
            float intensity = 1f;
            if (Charge01 < _config.LowChargeThreshold)
            {
                intensity = MathX.Lerp(floor, 1f, Charge01 / _config.LowChargeThreshold);
            }

            if (_interferenceTimer > 0f)
            {
                float n = MathX.PerlinNoise(_time * _config.FlickerFrequency * 2.3f, 7.7f);
                intensity *= MathX.Lerp(1f, n, _interferenceStrength * 0.5f);
            }

            return MathX.Clamp(intensity, floor, 1f);
        }
    }
}
