using HollowBelow.Story;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// PA announcements (<c>@channel pa</c>) come from the nearest powered <see cref="PaSpeakerMarker"/> (docs/systems/audio.md §9).
    /// Allocation-free linear search over the active markers (a few dozen per scene); called once per PA line, never per frame.
    /// </summary>
    public sealed class PaAnchorProvider : IPaAnchorProvider
    {
        /// <summary>Beyond this distance a wall speaker is not plausible as the source; the line plays 2D instead.</summary>
        public const float MaxRangeMetres = 40f;

        public bool TryGetPaAnchor(Vector3 listenerPosition, out Transform speaker)
        {
            PaSpeakerMarker marker = PaSpeakerMarker.FindNearestPowered(listenerPosition, MaxRangeMetres);
            speaker = marker != null ? marker.transform : null;
            return speaker != null;
        }
    }
}
