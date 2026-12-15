namespace HollowBelow.Audio.Core
{
    public struct SoundscapeInputs
    {
        public float Tension;
        /// <summary>0..1, how far the player is coupled to the Choir (STORY_BIBLE 3.4).</summary>
        public float Coupling;
        /// <summary>0..1 zone property: how many incidental details the room produces.</summary>
        public float ZoneLiveliness;
        /// <summary>0..1 zone property: presence of the entrainment array (the Hum).</summary>
        public float ZoneHumPresence;
        /// <summary>The director or a script asked for an ambient dropout ("the room holds its breath").</summary>
        public bool SilenceRequested;
        public bool InQuietRoom;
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
            float coupling = AudioMath.Clamp01(inputs.Coupling);
            var w = new SoundscapeWeights();

            if (inputs.InQuietRoom)
            {
                // Shielded room: nothing from outside. Only the body.
                w.Body = 1f;
                return w;
            }

            float dropout = inputs.SilenceRequested ? 0f : 1f;
            w.Base = dropout;
            // Under tension the facility "holds its breath": fewer incidental sounds.
            w.Detail = dropout * AudioMath.Clamp01(inputs.ZoneLiveliness) * (1f - 0.7f * tension);
            w.DetailRate = AudioMath.Lerp(1f, 0.35f, tension);
            w.TensionLayer = SmoothStep(0.2f, 0.8f, tension);
            float hum = AudioMath.Clamp01(inputs.ZoneHumPresence) * AudioMath.Lerp(0.35f, 1f, coupling);
            // The Hum is the last thing to go quiet and the dampener removes most of it.
            w.Hum = hum * (inputs.Dampened ? 0.25f : 1f) * (inputs.SilenceRequested ? 0.4f : 1f);
            w.Choir = SmoothStep(0.6f, 1f, coupling) * dropout * (inputs.Dampened ? 0.2f : 1f);
            w.Body = AudioMath.Clamp01(0.15f + 0.6f * tension + (inputs.SilenceRequested ? 0.3f : 0f));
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
