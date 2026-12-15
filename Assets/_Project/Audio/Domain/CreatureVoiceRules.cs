namespace HollowBelow.Audio.Domain
{
    /// <summary>Engine-free mirror of Contracts.Perception.EnemyBehaviourState.</summary>
    public enum CreatureState
    {
        Idle = 0,
        Patrol = 1,
        Investigate = 2,
        Search = 3,
        Stalk = 4,
        Chase = 5,
        Attack = 6,
        Retreat = 7,
        Disabled = 8,
        Listen = 9
    }

    public enum CreatureArchetype
    {
        Unknown,
        Listener,
        Watcher,
        Hunter
    }

    /// <summary>How a creature's breathing and voice behave in one state (docs/systems/audio.md §8).</summary>
    public struct CreatureVoiceSettings
    {
        /// <summary>Breathing is audible at all.</summary>
        public bool Breathes;
        /// <summary>Holds the breath (Listener listening): silence is the warning.</summary>
        public bool HoldBreath;
        public float Exertion;
        public float Irregularity;
        /// <summary>Bark pool for vocalisations (dialogue sequences with @pool), empty = none.</summary>
        public string BarkPool;
        /// <summary>Mean seconds between barks (Poisson).</summary>
        public float BarkInterval;
        /// <summary>Looping layer while in this state (e.g. Hunter radio static, Watcher distortion), empty = none.</summary>
        public string LoopCue;
        /// <summary>One-shot on entering the state, empty = none.</summary>
        public string EnterCue;
    }

    /// <summary>State → voice rules for the Listener, Watcher and Hunter. Locomotion sounds are played by gameplay-ai (ADR-029).</summary>
    public static class CreatureVoiceRules
    {
        public static CreatureArchetype ArchetypeFromId(string enemyId)
        {
            switch (enemyId)
            {
                case "enemy.listener": return CreatureArchetype.Listener;
                case "enemy.watcher": return CreatureArchetype.Watcher;
                case "enemy.hunter": return CreatureArchetype.Hunter;
                default: return CreatureArchetype.Unknown;
            }
        }

        public static string BreathInCue(CreatureArchetype a) =>
            a == CreatureArchetype.Listener ? "sfx.enemy.listener.breath_in" : a == CreatureArchetype.Hunter ? "sfx.enemy.hunter.breath_aggr" : string.Empty;

        public static string BreathOutCue(CreatureArchetype a) =>
            a == CreatureArchetype.Listener ? "sfx.enemy.listener.breath_out" : a == CreatureArchetype.Hunter ? "sfx.enemy.hunter.breath_aggr" : string.Empty;

        public static string BreathCatchCue(CreatureArchetype a) =>
            a == CreatureArchetype.Listener ? "sfx.enemy.listener.breath_catch" : a == CreatureArchetype.Hunter ? "sfx.enemy.hunter.vocal_strain" : string.Empty;

        public static string HoldReleaseCue(CreatureArchetype a) =>
            a == CreatureArchetype.Listener ? "sfx.enemy.listener.breath_hold_release" : string.Empty;

        /// <summary>Caption for a creature's state change (cap.*), empty = none. Real sources: shown without a question mark.</summary>
        public static string CaptionFor(CreatureArchetype archetype, CreatureState state)
        {
            switch (archetype)
            {
                case CreatureArchetype.Listener:
                    return state == CreatureState.Listen ? "cap.breathing_stops" : state == CreatureState.Chase ? "cap.running_barefoot" : string.Empty;
                case CreatureArchetype.Watcher:
                    return state == CreatureState.Stalk ? "cap.clicking" : string.Empty;
                case CreatureArchetype.Hunter:
                    return state == CreatureState.Chase ? "cap.radio_static" : state == CreatureState.Search ? "cap.keys" : string.Empty;
                default:
                    return string.Empty;
            }
        }

        public static CreatureVoiceSettings For(CreatureArchetype archetype, CreatureState state)
        {
            var s = new CreatureVoiceSettings { Breathes = true, Irregularity = 0.5f, BarkPool = string.Empty, LoopCue = string.Empty, EnterCue = string.Empty };
            if (state == CreatureState.Disabled) { s.Breathes = false; return s; }
            switch (archetype)
            {
                case CreatureArchetype.Listener:
                    s.Irregularity = 0.7f;
                    s.Exertion = state == CreatureState.Chase || state == CreatureState.Attack ? 1f : state == CreatureState.Search || state == CreatureState.Stalk ? 0.4f : 0.1f;
                    s.HoldBreath = state == CreatureState.Listen;
                    s.EnterCue = state == CreatureState.Listen ? "sfx.enemy.listener.head_tick" : state == CreatureState.Search ? "sfx.enemy.listener.tongue_click" : string.Empty;
                    s.BarkPool = state == CreatureState.Idle || state == CreatureState.Patrol ? "listener_vox" : string.Empty;
                    s.BarkInterval = 45f;
                    break;
                case CreatureArchetype.Watcher:
                    // The Watcher barely makes sound of her own: whispers, and the world around her distorts.
                    s.Breathes = false;
                    s.BarkPool = state == CreatureState.Chase || state == CreatureState.Attack ? string.Empty : "watcher";
                    s.BarkInterval = state == CreatureState.Stalk ? 12f : 30f;
                    s.LoopCue = state == CreatureState.Stalk || state == CreatureState.Search || state == CreatureState.Investigate ? "sfx.enemy.watcher.distortion_field" : string.Empty;
                    s.EnterCue = state == CreatureState.Stalk ? "sfx.enemy.watcher.shutter_click" : string.Empty;
                    break;
                case CreatureArchetype.Hunter:
                    s.Irregularity = 0.35f;
                    s.Exertion = state == CreatureState.Chase || state == CreatureState.Attack ? 1f : state == CreatureState.Search || state == CreatureState.Investigate ? 0.5f : 0.25f;
                    s.LoopCue = "sfx.enemy.hunter.radio_static";
                    s.EnterCue = state == CreatureState.Chase ? "sfx.enemy.hunter.radio_chirp" : string.Empty;
                    s.BarkPool = state == CreatureState.Chase || state == CreatureState.Attack ? "hunter_chase"
                        : state == CreatureState.Search || state == CreatureState.Stalk ? "hunter_search"
                        : state == CreatureState.Investigate ? "hunter_alert"
                        : state == CreatureState.Retreat ? "hunter_lost" : string.Empty;
                    s.BarkInterval = state == CreatureState.Chase ? 6f : 14f;
                    break;
                default:
                    s.Breathes = false;
                    break;
            }
            return s;
        }
    }
}
