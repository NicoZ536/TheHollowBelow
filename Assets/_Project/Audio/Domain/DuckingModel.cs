using System;
using System.Collections.Generic;

namespace HollowBelow.Audio.Domain
{
    /// <summary>Named ducking triggers. Raised by the runtime while the condition holds.</summary>
    public static class DuckTriggers
    {
        public const string Dialogue = "dialogue";
        public const string DialogueLog = "dialogue_log";
        public const string HorrorStinger = "horror_stinger";
        public const string CreatureNear = "creature_near";
        /// <summary>Safe room (GDD §5): the facility recedes.</summary>
        public const string SafeRoom = "safe_room";
        /// <summary>Player hides in a locker/under a bed: world behind a door.</summary>
        public const string Hiding = "hiding";
        public const string Pause = "pause";
    }

    /// <summary>Mixer buses that can be ducked. Values match exposed mixer parameter names (see MIXER_CONFIGURATION.md).</summary>
    public static class DuckTargets
    {
        public const string Music = "Duck_Music";
        public const string Ambience = "Duck_Ambience";
        /// <summary>SFX/World (environment, mechanical, phantoms).</summary>
        public const string Sfx = "Duck_SFXWorld";
        /// <summary>SFX/Enemies. Never ducked by dialogue: hearing enemies is survival.</summary>
        public const string Creatures = "Duck_SFXEnemies";
        public const string Dialogue = "Duck_Voice";
    }

    [Serializable]
    public sealed class DuckingRule
    {
        public string Trigger;
        public string Target;
        /// <summary>Attenuation in dB (negative).</summary>
        public float DepthDb;
        public float AttackSeconds;
        public float ReleaseSeconds;

        public DuckingRule(string trigger, string target, float depthDb, float attackSeconds, float releaseSeconds)
        {
            Trigger = trigger;
            Target = target;
            DepthDb = Math.Min(0f, depthDb);
            AttackSeconds = Math.Max(0f, attackSeconds);
            ReleaseSeconds = Math.Max(0f, releaseSeconds);
        }
    }

    /// <summary>
    /// Computes per-bus ducking. Several active rules on one bus combine by maximum depth, not by sum,
    /// so stacked events never punch holes into the mix.
    /// </summary>
    public sealed class DuckingModel
    {
        private readonly List<DuckingRule> _rules;
        private readonly HashSet<string> _activeTriggers = new HashSet<string>();
        private readonly Dictionary<string, float> _currentDb = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _goal = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _rate = new Dictionary<string, float>();
        private readonly Dictionary<string, float> _lastRelease = new Dictionary<string, float>();

        private readonly string[] _targets;

        public DuckingModel(IEnumerable<DuckingRule> rules)
        {
            _rules = new List<DuckingRule>(rules ?? throw new ArgumentNullException(nameof(rules)));
            var targets = new List<string>();
            foreach (var rule in _rules)
            {
                if (_currentDb.ContainsKey(rule.Target)) continue;
                _currentDb[rule.Target] = 0f;
                targets.Add(rule.Target);
            }
            _targets = targets.ToArray();
        }

        /// <summary>The rule set from AUDIO_ARCHITECTURE.md 5.1. Creatures are never ducked by dialogue.</summary>
        public static DuckingModel CreateDefault()
        {
            return new DuckingModel(new[]
            {
                new DuckingRule(DuckTriggers.Dialogue, DuckTargets.Music, -9f, 0.15f, 0.8f),
                new DuckingRule(DuckTriggers.Dialogue, DuckTargets.Ambience, -4f, 0.2f, 1.0f),
                new DuckingRule(DuckTriggers.DialogueLog, DuckTargets.Ambience, -6f, 0.3f, 1.2f),
                new DuckingRule(DuckTriggers.DialogueLog, DuckTargets.Music, -9f, 0.3f, 1.2f),
                new DuckingRule(DuckTriggers.HorrorStinger, DuckTargets.Music, -12f, 0.02f, 2.0f),
                new DuckingRule(DuckTriggers.CreatureNear, DuckTargets.Music, -6f, 0.5f, 3.0f),
                new DuckingRule(DuckTriggers.SafeRoom, DuckTargets.Music, -12f, 2.0f, 3.0f),
                new DuckingRule(DuckTriggers.SafeRoom, DuckTargets.Ambience, -12f, 2.0f, 3.0f),
                new DuckingRule(DuckTriggers.SafeRoom, DuckTargets.Sfx, -9f, 2.0f, 3.0f),
                new DuckingRule(DuckTriggers.Hiding, DuckTargets.Ambience, -6f, 0.4f, 0.6f),
                new DuckingRule(DuckTriggers.Hiding, DuckTargets.Sfx, -4f, 0.4f, 0.6f),
                new DuckingRule(DuckTriggers.Hiding, DuckTargets.Music, -6f, 0.4f, 0.6f),
                new DuckingRule(DuckTriggers.Pause, DuckTargets.Music, -20f, 0.3f, 0.3f),
                new DuckingRule(DuckTriggers.Pause, DuckTargets.Ambience, -20f, 0.3f, 0.3f),
                new DuckingRule(DuckTriggers.Pause, DuckTargets.Sfx, -20f, 0.3f, 0.3f),
                new DuckingRule(DuckTriggers.Pause, DuckTargets.Creatures, -20f, 0.3f, 0.3f),
                new DuckingRule(DuckTriggers.Pause, DuckTargets.Dialogue, -20f, 0.3f, 0.3f),
            });
        }

        public IReadOnlyList<string> Targets => _targets;

        public void SetTrigger(string trigger, bool active)
        {
            if (active) _activeTriggers.Add(trigger);
            else _activeTriggers.Remove(trigger);
        }

        public bool IsActive(string trigger) => _activeTriggers.Contains(trigger);

        public float GetCurrentDb(string target) => _currentDb.TryGetValue(target, out var db) ? db : 0f;

        /// <summary>
        /// The attenuation the target is heading to, given the active triggers. Attack comes from the deepest
        /// active rule; release from the rule that was deepest most recently, so recovery uses its own timing.
        /// </summary>
        public float GetTargetDb(string target, out float attack, out float release)
        {
            float depth = 0f;
            attack = 0f;
            DuckingRule deepest = null;
            for (int i = 0; i < _rules.Count; i++)
            {
                var rule = _rules[i];
                if (rule.Target != target || !_activeTriggers.Contains(rule.Trigger)) continue;
                if (rule.DepthDb < depth)
                {
                    depth = rule.DepthDb;
                    deepest = rule;
                }
            }
            if (deepest != null)
            {
                attack = deepest.AttackSeconds;
                _lastRelease[target] = deepest.ReleaseSeconds;
            }
            release = _lastRelease.TryGetValue(target, out float stored) ? stored : 0.5f;
            return depth;
        }

        /// <summary>
        /// Advances all buses. Movement is linear in dB. Whenever a bus gets a new goal, the rate is chosen
        /// so the remaining distance takes exactly the attack (ducking) or release (recovering) time.
        /// </summary>
        public void Update(float deltaTime)
        {
            for (int t = 0; t < _targets.Length; t++)
            {
                string target = _targets[t];
                float goal = GetTargetDb(target, out float attack, out float release);
                float current = _currentDb[target];
                if (!_goal.TryGetValue(target, out float previousGoal) || Math.Abs(previousGoal - goal) > 0.001f)
                {
                    float time = goal < current ? attack : release;
                    _rate[target] = time <= 0f ? float.PositiveInfinity : Math.Abs(goal - current) / time;
                    _goal[target] = goal;
                }
                float rate = _rate.TryGetValue(target, out float r) ? r : float.PositiveInfinity;
                _currentDb[target] = float.IsPositiveInfinity(rate) ? goal : AudioMath.MoveTowards(current, goal, rate * deltaTime);
            }
        }
    }
}
