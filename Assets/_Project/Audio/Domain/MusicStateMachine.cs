using System;
using System.Collections.Generic;

namespace HollowBelow.Audio.Domain
{
    public enum MusicState
    {
        Silence,
        Exploration,
        Unease,
        Suspense,
        Investigation,
        Threat,
        Chase,
        Climax,
        Aftermath
    }

    public enum MusicTransitionStyle
    {
        /// <summary>Equal-power crossfade over the given seconds, immediately.</summary>
        Crossfade,
        /// <summary>Crossfade starting at the next bar line.</summary>
        OnNextBar,
        /// <summary>Stinger on the next beat, then cut to the new state.</summary>
        Stinger,
        /// <summary>Fade the current state out and leave silence.</summary>
        FadeToSilence
    }

    public struct MusicTransition
    {
        public MusicState From;
        public MusicState To;
        public MusicTransitionStyle Style;
        public float FadeSeconds;
        public string StingerEventId;
    }

    /// <summary>Per-frame inputs. Filled by the runtime from gameplay signals (Session 3) and scripts.</summary>
    public struct MusicInputs
    {
        /// <summary>0..1 from TensionModel.</summary>
        public float Tension;
        public bool ChaseActive;
        /// <summary>A creature is alert/hunting towards the player.</summary>
        public bool CreatureAware;
        /// <summary>Reading a document, terminal or solving a puzzle.</summary>
        public bool InvestigationContext;
        /// <summary>Quiet Room / safe room: music must be silent.</summary>
        public bool InSafeRoom;
        /// <summary>Finale context (CH07).</summary>
        public bool ClimaxContext;
        /// <summary>Scripted request (MUSIC command, set-piece). Null = no override.</summary>
        public MusicState? ScriptOverride;
    }

    [Serializable]
    public sealed class MusicStateConfig
    {
        public float UneaseEnter = 0.30f, UneaseExit = 0.22f;
        public float SuspenseEnter = 0.55f, SuspenseExit = 0.45f;
        public float ThreatEnter = 0.80f, ThreatExit = 0.65f;

        /// <summary>Minimum seconds before a state may de-escalate. Escalation is always immediate.</summary>
        public float MinExploration = 20f, MinUnease = 8f, MinSuspense = 10f, MinInvestigation = 10f, MinThreat = 6f;
        public float ChaseReleaseDelay = 4f;
        public float AftermathMin = 12f, AftermathMax = 25f;

        /// <summary>After any threat, enforce at least this much silence before exploration music may return.</summary>
        public float SilenceAfterThreat = 45f;
        /// <summary>Exploration music never plays longer than this in one stretch …</summary>
        public float ExplorationMaxStretch = 90f;
        /// <summary>… and then rests at least this long. Silence is the default, music is the exception.</summary>
        public float ExplorationRest = 120f;

        public float MinDuration(MusicState state)
        {
            switch (state)
            {
                case MusicState.Exploration: return MinExploration;
                case MusicState.Unease: return MinUnease;
                case MusicState.Suspense: return MinSuspense;
                case MusicState.Investigation: return MinInvestigation;
                case MusicState.Threat: return MinThreat;
                case MusicState.Aftermath: return AftermathMin;
                default: return 0f;
            }
        }
    }

    /// <summary>
    /// Decides the music state. Pure logic; the MusicDirector plays stems accordingly.
    /// See Docs/Audio/MUSIC_DESIGN.md for the musical meaning of each state.
    /// </summary>
    public sealed class MusicStateMachine
    {
        private readonly MusicStateConfig _config;
        private float _timeInState;
        private float _chaseEndedFor = float.PositiveInfinity;
        private float _silenceLock;          // seconds of enforced silence remaining
        private float _explorationPlayed;    // seconds of exploration in the current stretch
        private float _explorationRestLeft;  // rest time remaining before exploration may play again

        public MusicStateMachine(MusicStateConfig config = null)
        {
            _config = config ?? new MusicStateConfig();
            Current = MusicState.Silence;
        }

        public MusicState Current { get; private set; }
        public float TimeInState => _timeInState;
        public float SilenceLockRemaining => _silenceLock;

        public event Action<MusicTransition> StateChanged;

        /// <summary>Intensity rank: higher = more intense. Escalations bypass minimum durations.</summary>
        public static int Rank(MusicState state)
        {
            switch (state)
            {
                case MusicState.Silence: return 0;
                case MusicState.Exploration: return 1;
                case MusicState.Investigation: return 1;
                case MusicState.Aftermath: return 1;
                case MusicState.Unease: return 2;
                case MusicState.Suspense: return 3;
                case MusicState.Threat: return 4;
                case MusicState.Chase: return 5;
                case MusicState.Climax: return 6;
                default: return 0;
            }
        }

        public void Update(MusicInputs inputs, float deltaTime)
        {
            _timeInState += deltaTime;
            if (_silenceLock > 0f) _silenceLock = Math.Max(0f, _silenceLock - deltaTime);
            if (_explorationRestLeft > 0f) _explorationRestLeft = Math.Max(0f, _explorationRestLeft - deltaTime);
            if (Current == MusicState.Exploration)
            {
                _explorationPlayed += deltaTime;
            }

            if (inputs.ChaseActive) _chaseEndedFor = 0f;
            else if (!float.IsPositiveInfinity(_chaseEndedFor)) _chaseEndedFor += deltaTime;

            MusicState desired = Desired(inputs);
            if (desired == Current) return;

            bool scripted = inputs.ScriptOverride.HasValue;
            bool escalation = Rank(desired) > Rank(Current);
            if (!scripted && !escalation && _timeInState < _config.MinDuration(Current)) return;

            Enter(desired);
        }

        /// <summary>Forces a state immediately (save/load, debug). Does not raise transition stingers.</summary>
        public void ForceState(MusicState state)
        {
            Current = state;
            _timeInState = 0f;
        }

        private MusicState Desired(MusicInputs inputs)
        {
            if (inputs.ScriptOverride.HasValue) return inputs.ScriptOverride.Value;
            if (inputs.InSafeRoom) return MusicState.Silence;
            if (inputs.ClimaxContext) return MusicState.Climax;

            if (inputs.ChaseActive) return MusicState.Chase;
            if (Current == MusicState.Chase && _chaseEndedFor < _config.ChaseReleaseDelay) return MusicState.Chase;

            bool inThreat = Current == MusicState.Threat || Current == MusicState.Chase;
            float threatThreshold = inThreat ? _config.ThreatExit : _config.ThreatEnter;
            if (inputs.CreatureAware || inputs.Tension >= threatThreshold) return MusicState.Threat;

            // Coming down from a threat always passes through Aftermath, then enforced silence.
            if (inThreat) return MusicState.Aftermath;
            if (Current == MusicState.Aftermath && inputs.Tension < _config.UneaseEnter)
            {
                // Aftermath resolves into enforced silence, never straight back into exploration music.
                return _timeInState < _config.AftermathMax ? MusicState.Aftermath : MusicState.Silence;
            }

            float suspenseThreshold = Current == MusicState.Suspense ? _config.SuspenseExit : _config.SuspenseEnter;
            if (inputs.Tension >= suspenseThreshold) return MusicState.Suspense;

            float uneaseThreshold = Current == MusicState.Unease ? _config.UneaseExit : _config.UneaseEnter;
            if (inputs.Tension >= uneaseThreshold) return MusicState.Unease;

            if (_silenceLock > 0f) return MusicState.Silence;

            if (inputs.InvestigationContext) return MusicState.Investigation;

            if (Current == MusicState.Exploration && _explorationPlayed < _config.ExplorationMaxStretch) return MusicState.Exploration;
            if (Current != MusicState.Exploration && _explorationRestLeft <= 0f) return MusicState.Exploration;
            return MusicState.Silence;
        }

        private void Enter(MusicState next)
        {
            var previous = Current;
            if (previous == MusicState.Exploration && next != MusicState.Exploration)
            {
                // Any end of an exploration stretch starts the rest period.
                _explorationRestLeft = _config.ExplorationRest;
                _explorationPlayed = 0f;
            }
            if (previous == MusicState.Aftermath)
            {
                _silenceLock = Math.Max(_silenceLock, _config.SilenceAfterThreat);
            }
            if (next == MusicState.Exploration) _explorationPlayed = 0f;

            Current = next;
            _timeInState = 0f;
            StateChanged?.Invoke(DescribeTransition(previous, next));
        }

        /// <summary>The musical transition between two states. Central table, see MUSIC_DESIGN.md section 4.</summary>
        public static MusicTransition DescribeTransition(MusicState from, MusicState to)
        {
            var t = new MusicTransition { From = from, To = to, Style = MusicTransitionStyle.Crossfade, FadeSeconds = 4f, StingerEventId = null };
            if (to == MusicState.Silence)
            {
                t.Style = MusicTransitionStyle.FadeToSilence;
                t.FadeSeconds = from == MusicState.Aftermath ? 8f : 5f;
            }
            else if (to == MusicState.Chase)
            {
                t.Style = MusicTransitionStyle.Stinger;
                t.FadeSeconds = 0.05f;
                t.StingerEventId = "mus.stinger.chase_start";
            }
            else if (to == MusicState.Threat)
            {
                t.Style = from == MusicState.Chase ? MusicTransitionStyle.OnNextBar : MusicTransitionStyle.Stinger;
                t.FadeSeconds = from == MusicState.Chase ? 2f : 0.5f;
                t.StingerEventId = from == MusicState.Chase ? null : "mus.stinger.threat";
            }
            else if (to == MusicState.Aftermath)
            {
                t.Style = MusicTransitionStyle.OnNextBar;
                t.FadeSeconds = 3f;
            }
            else if (to == MusicState.Climax)
            {
                t.Style = MusicTransitionStyle.OnNextBar;
                t.FadeSeconds = 6f;
            }
            else if (Rank(to) > Rank(from))
            {
                t.Style = MusicTransitionStyle.OnNextBar;
                t.FadeSeconds = 3f;
            }
            else
            {
                t.Style = MusicTransitionStyle.Crossfade;
                t.FadeSeconds = 6f;
            }
            return t;
        }

        public static bool TryParse(string value, out MusicState state)
        {
            return Enum.TryParse(value, true, out state) && Enum.IsDefined(typeof(MusicState), state);
        }

        public static IReadOnlyList<MusicState> AllStates => (MusicState[])Enum.GetValues(typeof(MusicState));
    }
}
