namespace HollowBelow.Audio.Domain
{
    /// <summary>Port for the authoritative coupling (Contracts ICouplingState, owned by gameplay-ai, ADR-021).</summary>
    public interface ICouplingReading
    {
        float Coupling01 { get; }
        bool IsDampened { get; }
    }

    /// <summary>
    /// Ada's whispered sound labels ("Metal. Left. Three metres. Not a footstep.") – the forensic habit that makes her a guide
    /// in Act 1 and an unreliable narrator later (STORY_BIBLE §5.1). Pools are dialogue bark pools.
    /// Thresholds mirror Contracts.Coupling.CouplingThresholds (labels unreliable from 0.5, Choir perceives the player from 0.75).
    /// </summary>
    public sealed class SoundLabelPolicy
    {
        public const string CorrectPool = "ada_label_correct";
        public const string UnsurePool = "ada_label_unsure";
        public const float LabelsUnreliable = 0.5f;
        public const float ChoirPerceives = 0.75f;
        public const float CooldownSeconds = 20f;
        /// <summary>Chance that Ada comments on a noticeable sound at all (she is not a narrator machine).</summary>
        public const float CommentChance = 0.35f;

        private readonly IRandomSource _random;
        private float _cooldown;

        public SoundLabelPolicy(IRandomSource random)
        {
            _random = random;
        }

        public void Update(float deltaTime)
        {
            if (_cooldown > 0f) _cooldown -= deltaTime;
        }

        /// <summary>
        /// Pool to play after a noticeable sound, or null for silence. Real sounds get correct labels until coupling makes her
        /// doubt (50 % unsure from 0.5, 80 % from 0.75). Phantoms are only ever commented with doubt – a confident label on a
        /// phantom would turn the game unfair. Under real threat Ada stays silent (hearing the creature matters more).
        /// </summary>
        public string Choose(ICouplingReading coupling, bool soundIsPhantom, bool underThreat)
        {
            if (_cooldown > 0f || underThreat) return null;
            if (_random.NextFloat() >= CommentChance) return null;
            float c = coupling != null ? coupling.Coupling01 : 0f;
            string pool;
            if (soundIsPhantom) pool = c >= LabelsUnreliable ? UnsurePool : null;
            else if (c >= ChoirPerceives) pool = _random.NextFloat() < 0.8f ? UnsurePool : CorrectPool;
            else if (c >= LabelsUnreliable) pool = _random.NextFloat() < 0.5f ? UnsurePool : CorrectPool;
            else pool = CorrectPool;
            if (pool != null) _cooldown = CooldownSeconds;
            return pool;
        }
    }
}
