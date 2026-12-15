namespace HollowBelow.Audio.Domain
{
    /// <summary>Result of the near-field computation for a single emitter.</summary>
    public struct NearFieldResult
    {
        /// <summary>0..1 blend between full 3D (0) and the close-to-the-ear 2D treatment (1).</summary>
        public float NearBlend;
        /// <summary>Stereo pan (-1 left .. +1 right) for the 2D component.</summary>
        public float Pan;
        /// <summary>Interaural level difference applied by the pan, in dB (informational, for debugging).</summary>
        public float IldDb;
        /// <summary>Low-shelf boost below 200 Hz (proximity effect).</summary>
        public float BassBoostDb;
        /// <summary>Reverb send change.</summary>
        public float ReverbSendDb;
        /// <summary>Spread in degrees for the 3D component.</summary>
        public float SpreadDegrees;
    }

    /// <summary>
    /// Simulates sounds "right next to the ear" without depending on an HRTF plugin.
    /// See AUDIO_ARCHITECTURE.md 4.6.
    /// </summary>
    public static class NearFieldModel
    {
        public const float NearFieldRadius = 0.6f;
        public const float MaxIldDb = 9f;

        /// <param name="distance">Distance listener → emitter in metres.</param>
        /// <param name="lateral">Signed lateral component of the direction in listener space (-1 left .. +1 right).</param>
        /// <param name="baseSpread">Spread configured for the event.</param>
        public static NearFieldResult Evaluate(float distance, float lateral, float baseSpread)
        {
            float blend = 1f - AudioMath.InverseLerp(NearFieldRadius * 0.25f, NearFieldRadius, distance);
            lateral = AudioMath.Clamp(lateral, -1f, 1f);
            return new NearFieldResult
            {
                NearBlend = blend,
                // Interaural level difference grows as the source gets closer.
                Pan = lateral * AudioMath.Lerp(0.35f, 1f, blend),
                IldDb = MaxIldDb * System.Math.Abs(lateral) * blend,
                BassBoostDb = 3f * blend,
                ReverbSendDb = -12f * blend,
                SpreadDegrees = AudioMath.Lerp(baseSpread, 0f, blend)
            };
        }
    }
}
