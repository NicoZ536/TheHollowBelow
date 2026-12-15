namespace HollowBelow.Audio.Domain
{
    public struct SoundscapeInputs
    {
        public float Tension;
        /// <summary>0..1, how strongly the Choir reaches the player (zone influence combined with player stress).</summary>
        public float ChoirInfluence;
        /// <summary>0..1 zone property: how many incidental details the room produces.</summary>
        public float ZoneLiveliness;
        /// <summary>0..1 zone property: presence of the resonance array's infrasonic hum (GDD §3.2).</summary>
        public float ZoneHumPresence;
        /// <summary>The director or a script asked for an ambient dropout ("the room holds its breath").</summary>
        public bool SilenceRequested;
        /// <summary>Safe room (GDD §5): the outside world fades, the music box and the body remain.</summary>
        public bool InSafeRoom;
        /// <summary>Player is hiding (locker, under a bed): world muffled, own breath and heartbeat forward.</summary>
        public bool Hiding;
        /// <summary>Player wears hearing protection / a dampening headset: hum and choir strongly reduced.</summary>
        public bool Dampened;
    }

    public struct SoundscapeWeights
    {
        public float Base;
        public float Detail;
        public float TensionLayer;
        public float Hum;
        public float Choir;
        /// <summary>Multiplier for the random detail scheduler rate.</summary>
        public float DetailRate;
        /// <summary>Body sounds (heart, breath, tinnitus) emphasis 0..1.</summary>
        public float Body;
    }

    /// <summary>
    /// Layer weights for adaptive ambience. Smoothing per layer, so drop-outs are deliberate and fades are musical.
    /// See AUDIO_ARCHITECTURE.md section 7.
    /// </summary>
    public sealed class AdaptiveSoundscapeModel
    {
        public float FadeTau = 1.2f;
        /// <summary>Dropouts must feel sudden: the world goes quiet almost instantly, returns slowly.</summary>
        public float DropoutTau = 0.08f;
        public float ReturnTau = 4f;

        private SoundscapeWeights _current;
        private bool _initialised;

        public SoundscapeWeights Current => _current;

        public static SoundscapeWeights Target(SoundscapeInputs inputs)
        {
            float tension = AudioMath.Clamp01(inputs.Tension);
            float choir = AudioMath.Clamp01(inputs.ChoirInfluence);
            var w = new SoundscapeWeights();

            if (inputs.InSafeRoom)
            {
                // Safe room: the facility recedes to a faint base bed; no details, no hum, no choir.
                w.Base = 0.25f;
                w.Body = 0.6f;
                return w;
            }

            float dropout = inputs.SilenceRequested ? 0f : 1f;
            w.Base = dropout;
            // Under tension the facility "holds its breath": fewer incidental sounds.
            w.Detail = dropout * AudioMath.Clamp01(inputs.ZoneLiveliness) * (1f - 0.7f * tension);
            w.DetailRate = AudioMath.Lerp(1f, 0.35f, tension);
            w.TensionLayer = SmoothStep(0.2f, 0.8f, tension);
            float hum = AudioMath.Clamp01(inputs.ZoneHumPresence) * AudioMath.Lerp(0.35f, 1f, choir);
            // The hum is the last thing to go quiet.
            w.Hum = hum * (inputs.SilenceRequested ? 0.4f : 1f) * (inputs.Hiding ? 0.6f : 1f) * (inputs.Dampened ? 0.25f : 1f);
            w.Choir = SmoothStep(0.6f, 1f, choir) * dropout * (inputs.Dampened ? 0.2f : 1f);
            w.Body = AudioMath.Clamp01(0.15f + 0.6f * tension + (inputs.SilenceRequested ? 0.3f : 0f) + (inputs.Hiding ? 0.4f : 0f));
            if (inputs.Hiding)
            {
                // Inside a locker the world is behind a door: fewer details, own body in front.
                w.Detail *= 0.5f;
            }
            return w;
        }

        public SoundscapeWeights Update(SoundscapeInputs inputs, float deltaTime)
        {
            var target = Target(inputs);
            if (!_initialised)
            {
                _current = target;
                _initialised = true;
                return _current;
            }
            bool dropout = inputs.SilenceRequested;
            _current.Base = Smooth(_current.Base, target.Base, deltaTime, dropout);
            _current.Detail = Smooth(_current.Detail, target.Detail, deltaTime, dropout);
            _current.TensionLayer = AudioMath.ExpSmooth(_current.TensionLayer, target.TensionLayer, FadeTau, deltaTime);
            _current.Hum = Smooth(_current.Hum, target.Hum, deltaTime, dropout);
            _current.Choir = AudioMath.ExpSmooth(_current.Choir, target.Choir, FadeTau * 2f, deltaTime);
            _current.DetailRate = target.DetailRate;
            _current.Body = AudioMath.ExpSmooth(_current.Body, target.Body, FadeTau, deltaTime);
            return _current;
        }

        /// <summary>Drop-outs fall almost instantly; everything returns slowly; other decreases fade.</summary>
        private float Smooth(float current, float target, float deltaTime, bool dropout)
        {
            float tau = target < current ? (dropout ? DropoutTau : FadeTau) : ReturnTau;
            return AudioMath.ExpSmooth(current, target, tau, deltaTime);
        }

        public static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = AudioMath.InverseLerp(edge0, edge1, x);
            return t * t * (3f - 2f * t);
        }
    }
}
