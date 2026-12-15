using System.Collections.Generic;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Public component (placed by world-environment on wall speakers): source position for PA announcements, VOX voices and
    /// "voice from a switched-off speaker" events (docs/systems/audio.md §9, §11).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PaSpeakerMarker : MonoBehaviour
    {
        private static readonly List<PaSpeakerMarker> Active = new List<PaSpeakerMarker>();

        [Tooltip("Powered speakers play announcements; unpowered ones are used for phantom/VOX events.")]
        [SerializeField] private bool _powered;

        public bool Powered => _powered;

        /// <summary>Nearest speaker to a point within range, or null.</summary>
        public static PaSpeakerMarker FindNearest(Vector3 point, float maxRange, bool requireUnpowered) =>
            FindNearest(point, maxRange, requireUnpowered, false);

        /// <summary>Nearest powered speaker (PA announcements), or null.</summary>
        public static PaSpeakerMarker FindNearestPowered(Vector3 point, float maxRange) => FindNearest(point, maxRange, false, true);

        private static PaSpeakerMarker FindNearest(Vector3 point, float maxRange, bool requireUnpowered, bool requirePowered)
        {
            PaSpeakerMarker best = null;
            float bestSqr = maxRange * maxRange;
            for (int i = 0; i < Active.Count; i++)
            {
                var speaker = Active[i];
                if (requireUnpowered && speaker._powered) continue;
                if (requirePowered && !speaker._powered) continue;
                float sqr = (speaker.transform.position - point).sqrMagnitude;
                if (sqr < bestSqr) { bestSqr = sqr; best = speaker; }
            }
            return best;
        }

        private void OnEnable() => Active.Add(this);

        private void OnDisable() => Active.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Active.Clear();
    }
}
