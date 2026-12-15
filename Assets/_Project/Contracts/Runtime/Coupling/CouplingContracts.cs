namespace HollowBelow.Contracts.Coupling
{
    /// <summary>
    /// How strongly the player is coupled to the Choir (docs/narrative/STORY_BIBLE.md §3.4).
    /// Authoritative value: gameplay-ai (player state, saved with the player, reduced by the Quiet Cap).
    /// Inputs: hum presence (<c>World.IHumField</c>), Quiet Rooms, story floor (story-audio via <see cref="SetStoryFloor"/>).
    /// Consumers: story-audio (phantoms, Ada's sound labels, Hum layer), gameplay-ai AI (Watcher), rendering (effects).
    /// </summary>
    public interface ICouplingState
    {
        /// <summary>Current coupling 0..1, never below <see cref="StoryFloor01"/>.</summary>
        float Coupling01 { get; }

        /// <summary>Minimum coupling set by the story so authored chapters stay coupled.</summary>
        float StoryFloor01 { get; }

        /// <summary>True while the Quiet Cap is worn (coupling gain reduced; audio applies its dampened mix).</summary>
        bool IsDampened { get; }

        /// <summary>Called by story-audio when chapters/events change the floor (values outside 0..1 are clamped).</summary>
        void SetStoryFloor(float floor01);
    }

    /// <summary>Published by gameplay-ai when coupling changes by ≥ 0.01 or the dampened state toggles (max. 10 Hz).</summary>
    public readonly struct CouplingChanged
    {
        public CouplingChanged(float coupling01, bool isDampened)
        {
            Coupling01 = coupling01;
            IsDampened = isDampened;
        }

        public float Coupling01 { get; }

        public bool IsDampened { get; }
    }

    /// <summary>
    /// Shared thresholds so all systems react at the same coupling levels. Tuning requests via interface-change issue.
    /// </summary>
    public static class CouplingThresholds
    {
        /// <summary>Phantom sounds begin (story-audio HorrorDirector).</summary>
        public const float PhantomsBegin = 0.25f;

        /// <summary>Ada's sound labels may be wrong; visual perception effects start.</summary>
        public const float LabelsUnreliable = 0.5f;

        /// <summary>The Choir perceives through the player (Watcher always knows the player's position).</summary>
        public const float ChoirPerceivesPlayer = 0.75f;
    }
}
