namespace HollowBelow.Audio.Core
{
    /// <summary>
    /// How strongly the player is coupled to the Choir (STORY_BIBLE 3.4). Drives phantom density,
    /// the Hum, the choir layer and Ada's unreliable sound labels.
    /// Gameplay (Session 3) may own the authoritative value; then it feeds it via ICouplingSource and this model is unused.
    /// </summary>
    public sealed class CouplingModel
    {
        /// <summary>Per minute of exposure to the Hum at full presence without the Quiet Cap.</summary>
        public float GainPerMinute = 0.025f;
        /// <summary>The Quiet Cap reduces the gain to this fraction.</summary>
        public float DampenedGainFactor = 0.15f;
        /// <summary>Decay per minute inside a Quiet Room.</summary>
        public float QuietRoomDecayPerMinute = 0.08f;
        /// <summary>Story chapters raise the floor so the arc stays authored (Act 2 cannot be fully "clean").</summary>
        public float Floor;

        public float Value { get; private set; }

        public void SetValue(float value) => Value = AudioMath.Clamp(value, Floor, 1f);

        public void SetFloor(float floor)
        {
            Floor = AudioMath.Clamp01(floor);
            if (Value < Floor) Value = Floor;
        }

        public float Update(float humPresence, bool dampened, bool inQuietRoom, float deltaTime)
        {
            float minutes = deltaTime / 60f;
            if (inQuietRoom)
            {
                Value -= QuietRoomDecayPerMinute * minutes;
            }
            else
            {
                float gain = GainPerMinute * AudioMath.Clamp01(humPresence) * (dampened ? DampenedGainFactor : 1f);
                Value += gain * minutes;
            }
            Value = AudioMath.Clamp(Value, Floor, 1f);
            return Value;
        }
    }

    /// <summary>
    /// Ada's tinnitus (left ear, ~6 kHz). Rises after loud events and with coupling; becomes clearly audible
    /// in silence because nothing masks it. Output is a gain in dB for the tinnitus loop.
    /// </summary>
    public sealed class TinnitusModel
    {
        public float Baseline = 0.05f;
        public float DecayTau = 20f;
        public float CouplingContribution = 0.25f;
        public float SilenceUnmasking = 0.3f;
        public float MaxDb = -22f;

        private float _trauma;

        public float Level { get; private set; }

        /// <summary>Register a loud event (0..1 from its loudness at the listener). Gunshot-like peaks ≈ 1.</summary>
        public void RegisterLoudEvent(float intensity)
        {
            _trauma = AudioMath.Clamp01(_trauma + AudioMath.Clamp01(intensity) * 0.6f);
        }

        /// <param name="ambientMasking">0..1, how loud the surroundings are (1 masks the tinnitus).</param>
        public float Update(float coupling, float ambientMasking, float deltaTime)
        {
            _trauma = AudioMath.ExpSmooth(_trauma, 0f, DecayTau, deltaTime);
            float unmasked = (1f - AudioMath.Clamp01(ambientMasking)) * SilenceUnmasking;
            Level = AudioMath.Clamp01(Baseline + _trauma + coupling * CouplingContribution + unmasked);
            return Level;
        }

        public float GainDb => Level <= 0.001f ? AudioMath.SilenceDb : MaxDb + AudioMath.LinearToDb(Level);
    }
}
