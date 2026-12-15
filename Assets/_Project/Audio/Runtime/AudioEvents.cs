namespace HollowBelow.Audio
{
    /// <summary>Requests an ambient drop-out ("the room holds its breath") for the given seconds. Published by Story/Audio.</summary>
    public readonly struct AmbientSilenceRequested
    {
        public AmbientSilenceRequested(float seconds) { Seconds = seconds < 0f ? 0f : seconds; }

        public float Seconds { get; }
    }

    /// <summary>Scripted tension 0..1 (set-pieces). 0 releases it.</summary>
    public readonly struct ScriptedTensionRequested
    {
        public ScriptedTensionRequested(float tension01) { Tension01 = tension01; }

        public float Tension01 { get; }
    }

    /// <summary>Scripted music state (MUSIC command). State name as in docs/systems/audio.md §6; "release" returns control.</summary>
    public readonly struct MusicStateRequested
    {
        public MusicStateRequested(string state) { State = state ?? string.Empty; }

        public string State { get; }
    }
}
