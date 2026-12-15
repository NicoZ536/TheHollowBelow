using System;

namespace HollowBelow.Audio.Domain
{
    /// <summary>
    /// Distance attenuation shared by playback and gameplay hearing so that what the player hears
    /// and what the AI hears follow the same physics.
    /// </summary>
    public static class AttenuationModel
    {
        /// <summary>Linear gain (0..1) at <paramref name="distance"/>.</summary>
        public static float Evaluate(AttenuationCurve curve, float distance, float minDistance, float maxDistance)
        {
            if (minDistance <= 0f) minDistance = 0.01f;
            if (maxDistance <= minDistance) maxDistance = minDistance + 0.01f;
            if (distance <= minDistance) return 1f;
            if (distance >= maxDistance) return 0f;

            float t = (distance - minDistance) / (maxDistance - minDistance);
            float gain;
            switch (curve)
            {
                case AttenuationCurve.Linear:
                    gain = 1f - t;
                    break;
                case AttenuationCurve.Logarithmic:
                    // Gentle: -6 dB per doubling relative to min distance, faded to zero at max.
                    gain = (minDistance / distance) * (1f - t * t);
                    break;
                case AttenuationCurve.SteepPhantom:
                    gain = (float)Math.Pow(1f - t, 4.0);
                    break;
                default:
                    // Inverse square law in pressure terms (1/r), with a smooth fade to zero at max distance
                    // so sounds do not pop out at the boundary.
                    float inverse = minDistance / distance;
                    gain = inverse * (1f - t * t * t);
                    break;
            }
            return AudioMath.Clamp01(gain);
        }

        /// <summary>Samples the curve into normalised (distance/maxDistance, gain) points for Unity's custom rolloff.</summary>
        public static float[] SampleCurve(AttenuationCurve curve, float minDistance, float maxDistance, int samples)
        {
            if (samples < 2) throw new ArgumentOutOfRangeException(nameof(samples));
            var result = new float[samples * 2];
            for (int i = 0; i < samples; i++)
            {
                float normalised = i / (float)(samples - 1);
                float distance = normalised * maxDistance;
                result[i * 2] = normalised;
                result[i * 2 + 1] = Evaluate(curve, distance, minDistance, maxDistance);
            }
            return result;
        }

        /// <summary>Air absorption: high frequencies decay with distance. Returns a low-pass cutoff in Hz.</summary>
        public static float AirAbsorptionCutoffHz(float distance)
        {
            const float maxCutoff = 22000f;
            const float minCutoff = 2000f;
            const float decayDistance = 60f;
            float cutoff = maxCutoff * (float)Math.Exp(-Math.Max(0f, distance) / decayDistance);
            return Math.Max(minCutoff, cutoff);
        }
    }
}
