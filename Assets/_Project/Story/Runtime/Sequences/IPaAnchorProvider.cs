using UnityEngine;

namespace HollowBelow.Story
{
    /// <summary>
    /// Port owned by story-audio: where PA announcements (<c>@channel pa</c>) are heard from. Implemented in HollowBelow.Audio
    /// (which references Story) on top of <c>PaSpeakerMarker</c>s placed by world-environment, registered as a service.
    /// Not a cross-session contract: both sides belong to story-audio.
    /// </summary>
    public interface IPaAnchorProvider
    {
        /// <summary>Nearest powered PA speaker to <paramref name="listenerPosition"/> within audible range; false if none.</summary>
        bool TryGetPaAnchor(Vector3 listenerPosition, out Transform speaker);
    }
}
