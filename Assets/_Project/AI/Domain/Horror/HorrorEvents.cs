using System;
using System.Collections.Generic;
using HollowBelow.Core.Events;
using HollowBelow.Core.Save;
using HollowBelow.Gameplay;

namespace HollowBelow.AI.Horror
{
    /// <summary>
    /// Visual / world horror events staged by gameplay-ai. Purely acoustic phantoms (steps behind the player, false
    /// sounds, voices) are owned by story-audio's audio HorrorDirector (ADR-020) and are not part of this list.
    /// </summary>
    public enum HorrorEventKind
    {
        /// <summary>A figure at the far end of a corridor that steps out of view.</summary>
        CorridorFigure = 0,

        /// <summary>A silhouette passing behind frosted glass / a window.</summary>
        ShadowBehindGlass = 1,

        /// <summary>A door the player left open is now closed (or the other way round) when they return.</summary>
        DoorChange = 2,

        /// <summary>Objects moved/swapped while unobserved (chair turned, photo replaced).</summary>
        EnvironmentChange = 3,

        /// <summary>A brief, real glimpse of a creature crossing a distant opening.</summary>
        CreatureGlimpse = 4,

        /// <summary>Lights in the area flicker briefly.</summary>
        LightFlicker = 5,

        /// <summary>Power grid fails for a while (lights, electric doors).</summary>
        PowerOutage = 6,

        /// <summary>Starts a chase sequence with a creature (story-bound).</summary>
        ChaseSequence = 7
    }

    [Flags]
    public enum PhaseMask
    {
        None = 0,
        Calm = 1 << 0,
        BuildUp = 1 << 1,
        Peak = 1 << 2,
        Relief = 1 << 3
    }

    /// <summary>Authored horror event (ScriptableObject in the Runtime, plain data here).</summary>
    [Serializable]
    public sealed class HorrorEventDefinition
    {
        public string Id = "horror.event";
        public HorrorEventKind Kind;

        /// <summary>Major = shock moment (max one per ~10 minutes, GDD §2.3); minor = unease.</summary>
        public bool Major;
        public PhaseMask AllowedPhases = PhaseMask.BuildUp;
        public float Weight = 1f;
        public float CooldownSeconds = 300f;

        /// <summary>Never repeated (default for major shocks: "never the same trick twice").</summary>
        public bool OneShot;

        /// <summary>Only fired by story triggers (exact story moments), never randomly.</summary>
        public bool Scripted;
        public List<string> TriggerIds = new List<string>();

        /// <summary>Empty = any zone.</summary>
        public List<string> ZoneIds = new List<string>();
        public List<string> RequiredFlags = new List<string>();
        public List<string> BlockedFlags = new List<string>();
        public float StressAmount = 0.1f;

        /// <summary>Allowed while a creature hunts the player (only chase starters and power outages make sense).</summary>
        public bool AllowDuringEncounter;

        /// <summary>Executor parameters: duration, power grid, enemy id, anchor tag.</summary>
        public float Duration = 3f;
        public string PowerGridId = string.Empty;
        public string EnemyId = string.Empty;
        public string AnchorTag = string.Empty;
    }

    /// <summary>What executors need to know about the current moment.</summary>
    public struct HorrorSituation
    {
        public Vec3 PlayerPosition;
        public Vec3 PlayerForward;
        public string ZoneId;
        public ThreatTier Threat;
        public bool InSafeRoom;
        public bool PlayerHidden;

        /// <summary>Cutscene/dialogue: no random events at all.</summary>
        public bool Suppressed;
    }

    /// <summary>
    /// Stages one kind of event in the world (Runtime: anchors, apparition actors, door/power control).
    /// CanExecute must check that staging is possible without breaking rules (e.g. an apparition anchor that is out of
    /// view right now so nothing pops into existence in front of the player).
    /// </summary>
    public interface IHorrorExecutor
    {
        HorrorEventKind Kind { get; }

        bool CanExecute(HorrorEventDefinition definition, in HorrorSituation situation);

        bool Execute(HorrorEventDefinition definition, in HorrorSituation situation);
    }

    public readonly struct WorldHorrorEventStaged
    {
        public WorldHorrorEventStaged(string eventId, HorrorEventKind kind, bool major, bool scripted)
        {
            EventId = eventId ?? string.Empty;
            Kind = kind;
            Major = major;
            Scripted = scripted;
        }

        public string EventId { get; }

        public HorrorEventKind Kind { get; }

        public bool Major { get; }

        public bool Scripted { get; }
    }

    /// <summary>
    /// Decides which world horror event happens when. Random events are rare and paced by <see cref="PacingModel"/>:
    /// none in calm or recovery, a few minor ones spaced out during build-up (growing more likely as it builds), one
    /// major event to deliver a peak, never two shocks within <see cref="MajorGapSeconds"/>, variety by penalizing
    /// recently used kinds. Scripted events fire exactly on their story trigger (queued until they can be staged).
    /// </summary>
    public sealed class HorrorEventDirector : ISaveable
    {
        public const string SaveSectionKey = "horror";

        private readonly List<HorrorEventDefinition> _definitions = new List<HorrorEventDefinition>();
        private readonly Dictionary<HorrorEventKind, IHorrorExecutor> _executors = new Dictionary<HorrorEventKind, IHorrorExecutor>();
        private readonly Dictionary<string, float> _lastFired = new Dictionary<string, float>(StringComparer.Ordinal);
        private readonly HashSet<string> _firedOneShots = new HashSet<string>(StringComparer.Ordinal);
        private readonly List<HorrorEventKind> _recentKinds = new List<HorrorEventKind>();
        private readonly List<(HorrorEventDefinition def, float expires)> _scriptedQueue = new List<(HorrorEventDefinition, float)>();
        private readonly List<HorrorEventDefinition> _candidates = new List<HorrorEventDefinition>();
        private readonly PacingModel _pacing;
        private readonly IRandomSource _random;
        private readonly IEventBus _eventBus;
        private readonly IFlagPort _flags;
        private float[] _weights = new float[16];
        private float _time;
        private float _checkTimer;
        private float _lastEventTime = -10000f;
        private float _lastMajorTime = -10000f;
        private float _nextMinorGap;

        public HorrorEventDirector(PacingModel pacing, IRandomSource random, IEventBus eventBus, IFlagPort flags)
        {
            _pacing = pacing ?? throw new ArgumentNullException(nameof(pacing));
            _random = random ?? new DeterministicRandom(5);
            _eventBus = eventBus;
            _flags = flags;
            _nextMinorGap = RollMinorGap();
        }

        public float CheckIntervalSeconds { get; set; } = 4f;

        public float MinorGapMinSeconds { get; set; } = 30f;

        public float MinorGapMaxSeconds { get; set; } = 60f;

        /// <summary>GDD §2.3: at most one big shock per ~10 minutes.</summary>
        public float MajorGapSeconds { get; set; } = 600f;

        public float ScriptedQueueTimeoutSeconds { get; set; } = 30f;

        /// <summary>Even a due peak event waits this long after the previous event (no double scares).</summary>
        public float MinGapBeforeMajorSeconds { get; set; } = 20f;

        public PacingModel Pacing => _pacing;

        public float LastEventTime => _lastEventTime;

        public string SaveKey => SaveSectionKey;

        public int SaveVersion => 1;

        public void AddDefinition(HorrorEventDefinition definition)
        {
            if (definition != null)
            {
                _definitions.Add(definition);
            }
        }

        public void RegisterExecutor(IHorrorExecutor executor)
        {
            if (executor != null)
            {
                _executors[executor.Kind] = executor;
            }
        }

        public bool HasFired(string eventId) => _lastFired.ContainsKey(eventId);

        /// <summary>Story trigger/beat id arrived: queue every scripted event bound to it.</summary>
        public int OnStoryTrigger(string triggerId)
        {
            int queued = 0;
            foreach (HorrorEventDefinition def in _definitions)
            {
                if (def.TriggerIds.Contains(triggerId) && !(def.OneShot && _firedOneShots.Contains(def.Id)))
                {
                    _scriptedQueue.Add((def, _time + ScriptedQueueTimeoutSeconds));
                    queued++;
                }
            }

            return queued;
        }

        public void Tick(float deltaTime, in HorrorSituation situation)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            _time += deltaTime;
            _pacing.Suspended = situation.Suppressed;
            _pacing.Tick(deltaTime, situation.Threat);
            ProcessScripted(situation);

            _checkTimer -= deltaTime;
            if (_checkTimer > 0f || situation.Suppressed || situation.InSafeRoom)
            {
                return;
            }

            _checkTimer = CheckIntervalSeconds;
            TryRandomEvent(situation);
        }

        public void Capture(ISaveWriter writer)
        {
            writer.WriteStringList("oneshots", new List<string>(_firedOneShots));
            writer.WriteInt("phase", (int)_pacing.Phase);
        }

        public void Restore(ISaveReader reader)
        {
            _firedOneShots.Clear();
            _lastFired.Clear();
            _scriptedQueue.Clear();
            _recentKinds.Clear();
            if (reader.TryGetStringList("oneshots", out IReadOnlyList<string> ids))
            {
                foreach (string id in ids)
                {
                    _firedOneShots.Add(id);
                    _lastFired[id] = -10000f;
                }
            }

            // After loading, the player gets a calm moment instead of an immediate scare.
            _pacing.Restore(PacingPhase.Calm);
            _lastEventTime = _time;
        }

        private void ProcessScripted(in HorrorSituation situation)
        {
            for (int i = _scriptedQueue.Count - 1; i >= 0; i--)
            {
                (HorrorEventDefinition def, float expires) = _scriptedQueue[i];
                if (_time > expires)
                {
                    _scriptedQueue.RemoveAt(i);
                    continue;
                }

                if (situation.Threat >= ThreatTier.Hunting && !def.AllowDuringEncounter)
                {
                    continue;
                }

                if (TryExecute(def, situation, scripted: true))
                {
                    _scriptedQueue.RemoveAt(i);
                }
            }
        }

        private void TryRandomEvent(in HorrorSituation situation)
        {
            PacingPhase phase = _pacing.Phase;
            bool peakDue = _pacing.PeakDue;
            bool majorAllowed = peakDue && _time - _lastMajorTime >= MajorGapSeconds && _time - _lastEventTime >= MinGapBeforeMajorSeconds;
            bool minorAllowed = phase == PacingPhase.BuildUp && _time - _lastEventTime >= _nextMinorGap;
            if (!majorAllowed && !minorAllowed)
            {
                return;
            }

            // Minor events become more likely as the build-up progresses.
            if (!majorAllowed && !_random.Chance(0.25f + 0.6f * _pacing.PhaseProgress01))
            {
                return;
            }

            PhaseMask mask = MaskOf(phase);
            _candidates.Clear();
            foreach (HorrorEventDefinition def in _definitions)
            {
                if (def.Scripted || def.Major != majorAllowed || (def.AllowedPhases & mask) == 0)
                {
                    continue;
                }

                if (!IsEligible(def, situation))
                {
                    continue;
                }

                _candidates.Add(def);
            }

            if (_candidates.Count == 0)
            {
                return;
            }

            if (_weights.Length < _candidates.Count)
            {
                _weights = new float[_candidates.Count * 2];
            }

            for (int i = 0; i < _candidates.Count; i++)
            {
                float w = _candidates[i].Weight;
                int recent = _recentKinds.IndexOf(_candidates[i].Kind);
                if (recent >= 0)
                {
                    w *= recent == _recentKinds.Count - 1 ? 0.1f : 0.35f; // variety
                }

                _weights[i] = w;
            }

            int pick = _random.WeightedIndex(_weights, _candidates.Count);
            if (pick >= 0)
            {
                TryExecute(_candidates[pick], situation, scripted: false);
            }
        }

        private bool IsEligible(HorrorEventDefinition def, in HorrorSituation situation)
        {
            if (def.OneShot && _firedOneShots.Contains(def.Id))
            {
                return false;
            }

            if (_lastFired.TryGetValue(def.Id, out float last) && _time - last < def.CooldownSeconds)
            {
                return false;
            }

            if (situation.Threat >= ThreatTier.Searching && !def.AllowDuringEncounter)
            {
                return false;
            }

            if (def.ZoneIds.Count > 0 && !def.ZoneIds.Contains(situation.ZoneId ?? string.Empty))
            {
                return false;
            }

            foreach (string flag in def.RequiredFlags)
            {
                if (_flags == null || !_flags.GetFlag(flag))
                {
                    return false;
                }
            }

            foreach (string flag in def.BlockedFlags)
            {
                if (_flags != null && _flags.GetFlag(flag))
                {
                    return false;
                }
            }

            return _executors.TryGetValue(def.Kind, out IHorrorExecutor executor) && executor.CanExecute(def, situation);
        }

        private bool TryExecute(HorrorEventDefinition def, in HorrorSituation situation, bool scripted)
        {
            if (!_executors.TryGetValue(def.Kind, out IHorrorExecutor executor) || !executor.CanExecute(def, situation))
            {
                return false;
            }

            if (!executor.Execute(def, situation))
            {
                return false;
            }

            _lastFired[def.Id] = _time;
            _lastEventTime = _time;
            _nextMinorGap = RollMinorGap();
            if (def.OneShot)
            {
                _firedOneShots.Add(def.Id);
            }

            if (def.Major)
            {
                _lastMajorTime = _time;
            }

            _recentKinds.Remove(def.Kind);
            _recentKinds.Add(def.Kind);
            if (_recentKinds.Count > 3)
            {
                _recentKinds.RemoveAt(0);
            }

            _pacing.NotifyScare(def.Major);
            _eventBus?.Publish(new WorldHorrorEventStaged(def.Id, def.Kind, def.Major, scripted));
            if (def.StressAmount > 0f)
            {
                _eventBus?.Publish(new StressRaised(def.StressAmount, def.Id));
            }

            return true;
        }

        private float RollMinorGap() => _random.Range(MinorGapMinSeconds, MinorGapMaxSeconds);

        private static PhaseMask MaskOf(PacingPhase phase) => (PhaseMask)(1 << (int)phase);
    }
}
