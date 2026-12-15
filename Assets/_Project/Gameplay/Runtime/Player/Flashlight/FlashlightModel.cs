using System;
using HollowBelow.Core.Save;
using HollowBelow.Gameplay.Progression;
using UnityEngine;

namespace HollowBelow.Gameplay.Player
{
    [Serializable]
    public sealed class FlashlightConfig
    {
        /// <summary>Seconds a fresh battery lasts on Standard difficulty.</summary>
        public float BatteryLifeSeconds = 420f;

        /// <summary>Below this charge the light starts to flicker and dims.</summary>
        public float LowChargeThreshold = 0.15f;

        /// <summary>Intensity at zero charge just before it dies (relative).</summary>
        public float MinimumDimIntensity = 0.35f;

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

        public bool IsEmittingLight => IsOn && Intensity01 > 0.2f;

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
            _interferenceDuration = Mathf.Max(_interferenceTimer, durationSeconds);
            _interferenceTimer = _interferenceDuration;
            _interferenceStrength = Mathf.Clamp01(strength01);
        }

        /// <summary>Light goes completely dark for a moment regardless of the switch (scripted power surge).</summary>
        public void ForceOff(float durationSeconds)
        {
            _forcedOffTimer = Mathf.Max(_forcedOffTimer, durationSeconds);
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            _time += deltaTime;
            _interferenceTimer = Mathf.Max(0f, _interferenceTimer - deltaTime);
            _forcedOffTimer = Mathf.Max(0f, _forcedOffTimer - deltaTime);

            if (IsOn && Charge01 > 0f)
            {
                float drainMult = _difficulty?.Current.BatteryDrainMultiplier ?? 1f;
                Charge01 = Mathf.Max(0f, Charge01 - deltaTime * drainMult / Mathf.Max(1f, _config.BatteryLifeSeconds));
            }

            Intensity01 = ComputeIntensity();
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
            Charge01 = Mathf.Clamp01(reader.GetFloat("charge", 1f));
            _interferenceTimer = 0f;
            _forcedOffTimer = 0f;
            Intensity01 = ComputeIntensity();
        }

        private float ComputeIntensity()
        {
            if (!IsOn || !IsAvailable || Charge01 <= 0f || _forcedOffTimer > 0f)
            {
                return 0f;
            }

            float intensity = 1f;
            if (Charge01 < _config.LowChargeThreshold)
            {
                float low = Charge01 / _config.LowChargeThreshold; // 1 -> 0
                intensity = Mathf.Lerp(_config.MinimumDimIntensity, 1f, low);

                // Sporadic drop-outs that become more frequent as the battery dies.
                float n = Mathf.PerlinNoise(_time * _config.FlickerFrequency, 0.37f);
                if (n < (1f - low) * 0.6f)
                {
                    intensity *= 0.15f;
                }
            }

            if (_interferenceTimer > 0f)
            {
                float n = Mathf.PerlinNoise(_time * _config.FlickerFrequency * 2.3f, 7.7f);
                float fade = Mathf.Clamp01(_interferenceTimer / Mathf.Max(0.01f, _interferenceDuration * 0.25f));
                if (n < 0.55f * _interferenceStrength * fade)
                {
                    intensity *= 0.05f;
                }
                else
                {
                    intensity *= Mathf.Lerp(1f, n, _interferenceStrength * 0.5f);
                }
            }

            return Mathf.Clamp01(intensity);
        }
    }
}
