namespace HollowBelow.Audio.Domain
{
    /// <summary>Top-level audio categories. Determines default mixer routing and voice limits.</summary>
    public enum AudioCategory
    {
        Ambience,
        RoomTone,
        Footsteps,
        PlayerFoley,
        Creature,
        Environment,
        Mechanical,
        Music,
        Dialogue,
        HorrorEvent,
        UI
    }

    public enum SelectionMode
    {
        /// <summary>Pure random; repeats allowed.</summary>
        Random,
        /// <summary>Random, but never one of the last N picks (N = NoRepeatDepth).</summary>
        RandomNoRepeat,
        /// <summary>Every variation once per cycle in random order; no repeat across cycle boundaries.</summary>
        ShuffleBag,
        /// <summary>In order, wrapping around.</summary>
        Sequential
    }

    public enum SpatialMode
    {
        TwoD,
        ThreeD,
        /// <summary>3D with near-field treatment below ~0.6 m (breath next to the ear).</summary>
        ThreeDNearField
    }

    public enum AttenuationCurve
    {
        InverseSquare,
        Linear,
        Logarithmic,
        /// <summary>Steep curve for phantom sounds that should feel very close and vanish quickly.</summary>
        SteepPhantom
    }

    public enum StealPolicy
    {
        StealOldest,
        StealQuietest,
        Reject
    }
}
