using System;
using System.Collections.Generic;

namespace HollowBelow.Audio.Domain
{
    /// <summary>Where a psychological event is placed. Resolved to a world position by the runtime.</summary>
    public enum HorrorPlacement
    {
        /// <summary>1.5–4 m behind the player, outside the view cone.</summary>
        BehindPlayer,
        /// <summary>0.2–0.4 m from one ear, near-field.</summary>
        NearEar,
        /// <summary>Inside the nearest wall (occluded by that wall).</summary>
        InsideWall,
        /// <summary>At a vertical coupling point (vent, stairwell) as structure-borne sound from another floor.</summary>
        OtherFloor,
        /// <summary>In a neighbouring zone, propagated through a portal.</summary>
        AdjacentRoom,
        /// <summary>From a PA speaker or radio that has no power.</summary>
        OffSpeaker,
        /// <summary>Far away in the current zone.</summary>
        Distant,
        /// <summary>No sound: ambient beds drop out for a few seconds.</summary>
        AmbientDropout,
        /// <summary>The player's own footsteps are echoed and stop half a step late.</summary>
        PlayerEcho
    }

    public enum HorrorEventKind
    {
        /// <summary>Nothing is there. Explained by the Choir's infrasound and Adrian's stress (GDD §3.2, §6.4).</summary>
        Phantom,
        /// <summary>A real, harmless source (pipe, settling rock, a pump starting) that sounds threatening.</summary>
        Ambiguous
    }

    [Serializable]
    public sealed class HorrorEventSpec
    {
        public string Id = string.Empty;
        /// <summary>Audio event to play. Empty for AmbientDropout.</summary>
        public string AudioEventId = string.Empty;
        public HorrorEventKind Kind = HorrorEventKind.Phantom;
        public HorrorPlacement Placement = HorrorPlacement.Distant;
        /// <summary>1 = subtle, 2 = noticeable, 3 = shock. Costs budget and enforces lulls.</summary>
        public int Escalation = 1;
        public float MinTension;
        public float MaxTension = 0.7f;
        /// <summary>Minimum susceptibility (max of player stress and zone choir influence).</summary>
        public float MinSusceptibility;
        public float Weight = 1f;
        public float CooldownSeconds = 120f;
        /// <summary>Story flag that must be set (empty = always), e.g. "flag.met_listener".</summary>
        public string RequiresFlag = string.Empty;
        /// <summary>Sound caption key (cap.*), shown with a question mark because the source is uncertain.</summary>
        public string CaptionKey = string.Empty;
        public bool RequiresPlayerMoving;
        public bool RequiresPlayerStill;
    }

    public struct HorrorContext
    {
        /// <summary>Authoritative pacing phase from gameplay-ai (TensionPhaseChanged, ADR-029).</summary>
        public PacingPhase Phase;
        /// <summary>Intensity of the current phase 0..1.</summary>
        public float PhaseIntensity;
        /// <summary>Highest AI alert state toward the player (ThreatLevelChanged).</summary>
        public ThreatTier Threat;
        public float Tension;
        /// <summary>0..1: max(player stress, zone choir influence). GDD §6.4: phantom sounds from stress ≥ 0.7.</summary>
        public float Susceptibility;
        public bool ChaseActive;
        /// <summary>A real creature is audible right now. Phantoms must never mask it.</summary>
        public bool CreatureAudible;
        public bool CriticalDialogueActive;
        public bool InSafeRoom;
        public bool PlayerMoving;
        /// <summary>Scripted sequences can suppress the director entirely.</summary>
        public bool Suppressed;
        public Func<string, bool> HasFlag;
    }

    public struct HorrorDecision
    {
        public HorrorEventSpec Spec;
    }

    /// <summary>
    /// Schedules psychological sound events. Its job is to make the player distrust sounds without making
    /// sounds meaningless: it keeps a trust budget so real creature cues remain the majority over time,
    /// it never plays phantoms that could mask a real threat, and it guarantees lulls after strong events.
    /// See docs/systems/audio.md, section "Psychological sound design".
    /// </summary>
    public sealed class HorrorDirector
    {
        public float MinGapSeconds = 25f;
        public float LullAfterShockSeconds = 90f;
        /// <summary>Max share of phantom cues among the last <see cref="TrustWindow"/> cues (real + phantom).</summary>
        public float MaxPhantomShare = 0.6f;
        public int TrustWindow = 10;
        /// <summary>Events per minute at susceptibility 0 and 1 (before tension shaping).</summary>
        public float RateAtNoSusceptibility = 0.35f, RateAtFullSusceptibility = 2.0f;
        public float BudgetMax = 6f, BudgetRefillPerMinute = 2f;

        private readonly List<HorrorEventSpec> _catalog;
        private readonly IRandomSource _random;
        private readonly float[] _cooldowns;
        private readonly List<HorrorEventSpec> _eligible = new List<HorrorEventSpec>();
        private readonly Queue<bool> _recentCues = new Queue<bool>(); // true = phantom
        private readonly Queue<string> _recentIds = new Queue<string>();
        private float _sinceLast = float.PositiveInfinity;
        private float _lull;
        private float _budget;

        public HorrorDirector(IEnumerable<HorrorEventSpec> catalog, IRandomSource random)
        {
            _catalog = new List<HorrorEventSpec>(catalog ?? throw new ArgumentNullException(nameof(catalog)));
            _cooldowns = new float[_catalog.Count];
            _random = random ?? throw new ArgumentNullException(nameof(random));
            _budget = BudgetMax * 0.5f;
        }

        public float Budget => _budget;
        public float LullRemaining => _lull;
        public IReadOnlyList<HorrorEventSpec> Catalog => _catalog;

        /// <summary>Creatures report every real audible cue so the trust budget stays honest.</summary>
        public void RegisterRealCue() => PushCue(false);

        public float PhantomShare
        {
            get
            {
                if (_recentCues.Count == 0) return 0f;
                int phantoms = 0;
                foreach (var cue in _recentCues) if (cue) phantoms++;
                return phantoms / (float)_recentCues.Count;
            }
        }

        /// <summary>Advances time and possibly returns an event to play.</summary>
        public HorrorDecision? Update(HorrorContext context, float deltaTime)
        {
            _sinceLast += deltaTime;
            if (_lull > 0f) _lull = Math.Max(0f, _lull - deltaTime);
            _budget = Math.Min(BudgetMax, _budget + BudgetRefillPerMinute * deltaTime / 60f);
            for (int i = 0; i < _cooldowns.Length; i++) if (_cooldowns[i] > 0f) _cooldowns[i] = Math.Max(0f, _cooldowns[i] - deltaTime);

            if (!IsAllowed(context)) return null;

            float rate = AudioMath.Lerp(RateAtNoSusceptibility, RateAtFullSusceptibility, context.Susceptibility) * PhaseRateFactor(context);
            // Phantoms thrive in "quiet tension" and vanish under real threat.
            rate *= 1f - AudioMath.InverseLerp(0.55f, 0.8f, context.Tension) * 0.9f;
            float probability = 1f - (float)Math.Exp(-rate * deltaTime / 60f);
            if (_random.NextFloat() >= probability) return null;

            var spec = Pick(context);
            if (spec == null) return null;
            Commit(spec);
            return new HorrorDecision { Spec = spec };
        }

        /// <summary>
        /// Phase budget (ADR-029): Calm = rare and subtle, BuildUp = the phantom window (scaled by intensity),
        /// Peak = none (real danger must stay readable), Relief = none (breathing room).
        /// </summary>
        public static float PhaseRateFactor(HorrorContext context)
        {
            switch (context.Phase)
            {
                case PacingPhase.BuildUp: return 0.6f + 0.8f * AudioMath.Clamp01(context.PhaseIntensity);
                case PacingPhase.Peak:
                case PacingPhase.Relief: return 0f;
                default: return 0.4f;
            }
        }

        /// <summary>Highest escalation level the current phase allows.</summary>
        public static int MaxEscalation(HorrorContext context)
        {
            switch (context.Phase)
            {
                case PacingPhase.BuildUp: return context.PhaseIntensity >= 0.6f ? 3 : 2;
                case PacingPhase.Calm: return 1;
                default: return 0;
            }
        }

        /// <summary>Global gating rules. Public for tests and the debug overlay.</summary>
        public bool IsAllowed(HorrorContext context)
        {
            if (context.Suppressed || context.ChaseActive || context.InSafeRoom || context.CriticalDialogueActive) return false;
            if (MaxEscalation(context) == 0) return false;
            // ADR-025 fairness: from ThreatLevel.Searching on, real danger must stay readable – no new phantoms.
            if (context.Threat >= ThreatTier.Searching) return false;
            if (_lull > 0f || _sinceLast < MinGapSeconds) return false;
            return true;
        }

        public bool IsEligible(HorrorEventSpec spec, HorrorContext context)
        {
            if (spec.Escalation > _budget || spec.Escalation > MaxEscalation(context)) return false;
            int index = _catalog.IndexOf(spec);
            if (index >= 0 && _cooldowns[index] > 0f) return false;
            if (_recentIds.Contains(spec.Id)) return false;
            if (context.Tension < spec.MinTension || context.Tension > spec.MaxTension) return false;
            if (context.Susceptibility < spec.MinSusceptibility) return false;
            if (spec.RequiresPlayerMoving && !context.PlayerMoving) return false;
            if (spec.RequiresPlayerStill && context.PlayerMoving) return false;
            if (!string.IsNullOrEmpty(spec.RequiresFlag) && (context.HasFlag == null || !context.HasFlag(spec.RequiresFlag))) return false;
            // Never mask a real creature. A sudden drop-out is allowed: it un-masks.
            if (context.CreatureAudible && spec.Placement != HorrorPlacement.AmbientDropout) return false;
            // Trust budget: too many lies recently → only ambiguous (real-source) events.
            if (spec.Kind == HorrorEventKind.Phantom && _recentCues.Count >= 3 && PhantomShare >= MaxPhantomShare) return false;
            return true;
        }

        private HorrorEventSpec Pick(HorrorContext context)
        {
            float total = 0f;
            var eligible = _eligible;
            eligible.Clear();
            for (int i = 0; i < _catalog.Count; i++)
            {
                var spec = _catalog[i];
                if (!IsEligible(spec, context) || spec.Weight <= 0f) continue;
                eligible.Add(spec);
                total += spec.Weight;
            }
            if (eligible.Count == 0) return null;
            float roll = _random.NextFloat() * total;
            for (int i = 0; i < eligible.Count; i++)
            {
                roll -= eligible[i].Weight;
                if (roll <= 0f) return eligible[i];
            }
            return eligible[eligible.Count - 1];
        }

        private void Commit(HorrorEventSpec spec)
        {
            _sinceLast = 0f;
            _budget -= spec.Escalation;
            int index = _catalog.IndexOf(spec);
            if (index >= 0) _cooldowns[index] = spec.CooldownSeconds;
            _recentIds.Enqueue(spec.Id);
            while (_recentIds.Count > 3) _recentIds.Dequeue();
            if (spec.Escalation >= 3) _lull = LullAfterShockSeconds;
            PushCue(spec.Kind == HorrorEventKind.Phantom);
        }

        private void PushCue(bool phantom)
        {
            _recentCues.Enqueue(phantom);
            while (_recentCues.Count > TrustWindow) _recentCues.Dequeue();
        }
    }
}
