using HollowBelow.Audio.Domain;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Unity custom rolloff curves sampled once from the Domain AttenuationModel (normalised distance 0..1 of maxDistance).
    /// Sampling uses minDistance = 2.5 % of maxDistance; AudioSource.minDistance still scales the curve per cue.
    /// </summary>
    internal static class RolloffCurves
    {
        private const int Samples = 24;
        private static readonly AnimationCurve[] Curves = new AnimationCurve[4];

        public static AnimationCurve Get(AttenuationCurve curve)
        {
            int index = (int)curve;
            if (Curves[index] != null) return Curves[index];
            var points = AttenuationModel.SampleCurve(curve, 0.025f, 1f, Samples);
            var keys = new Keyframe[Samples];
            for (int i = 0; i < Samples; i++) keys[i] = new Keyframe(points[i * 2], points[i * 2 + 1]);
            var animationCurve = new AnimationCurve(keys);
            for (int i = 0; i < Samples; i++) animationCurve.SmoothTangents(i, 0f);
            Curves[index] = animationCurve;
            return animationCurve;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            for (int i = 0; i < Curves.Length; i++) Curves[i] = null;
        }
    }
}
