using System;
using System.Collections.Generic;
using HollowBelow.AI.Brain;
using HollowBelow.Core.Logging;
using HollowBelow.Gameplay;

namespace HollowBelow.AI.Director
{
    public enum EnemyCommand
    {
        Enable = 0,

        /// <summary>Duration 0 = until enabled again.</summary>
        Disable = 1,
        Retreat = 2,
        StartChase = 3,
        EndChase = 4,

        /// <summary>Sends the creature to check <see cref="EnemyReaction.Position"/>.</summary>
        Investigate = 5
    }

    /// <summary>One authored reaction: when story id X happens, enemy Y does Z.</summary>
    [Serializable]
    public sealed class EnemyReaction
    {
        /// <summary>Story trigger, beat or flag id ("trigger.z3_generator_start", "beat.act2_lockdown", "flag.lights_out").</summary>
        public string StoryId = string.Empty;

        /// <summary>"enemy.hunter" etc. Empty = all active enemies.</summary>
        public string EnemyId = string.Empty;

        public EnemyCommand Command;
        public float Duration;
        public Vec3 Position;
        public float Strength = 0.5f;
    }

    /// <summary>
    /// Story-driven enemy reactions (lead requirement: enemies react to specific story events). The Runtime forwards
    /// StoryTriggerActivated, StoryBeatReached and StoryFlagChanged(true) ids to <see cref="Handle"/>.
    /// </summary>
    public sealed class EnemyStoryBinder
    {
        private readonly AIDirector _director;
        private readonly List<EnemyReaction> _reactions = new List<EnemyReaction>();

        public EnemyStoryBinder(AIDirector director)
        {
            _director = director ?? throw new ArgumentNullException(nameof(director));
        }

        public int Count => _reactions.Count;

        public void Add(EnemyReaction reaction)
        {
            if (reaction != null && !string.IsNullOrEmpty(reaction.StoryId))
            {
                _reactions.Add(reaction);
            }
        }

        /// <summary>Applies all reactions bound to <paramref name="storyId"/>. Returns the number of commands executed.</summary>
        public int Handle(string storyId)
        {
            if (string.IsNullOrEmpty(storyId))
            {
                return 0;
            }

            int executed = 0;
            foreach (EnemyReaction reaction in _reactions)
            {
                if (reaction.StoryId != storyId)
                {
                    continue;
                }

                IReadOnlyList<EnemyBrain> enemies = _director.Enemies;
                for (int i = 0; i < enemies.Count; i++)
                {
                    EnemyBrain brain = enemies[i];
                    if (!string.IsNullOrEmpty(reaction.EnemyId) && brain.Id != reaction.EnemyId)
                    {
                        continue;
                    }

                    Apply(brain, reaction);
                    executed++;
                }
            }

            if (executed > 0)
            {
                Log.Debug("AI", "Story '" + storyId + "' triggered " + executed + " enemy command(s).");
            }

            return executed;
        }

        private static void Apply(EnemyBrain brain, EnemyReaction reaction)
        {
            switch (reaction.Command)
            {
                case EnemyCommand.Enable:
                    brain.Enable();
                    break;
                case EnemyCommand.Disable:
                    brain.Disable(reaction.Duration);
                    break;
                case EnemyCommand.Retreat:
                    brain.RequestRetreat();
                    break;
                case EnemyCommand.StartChase:
                    brain.StartChaseSequence();
                    break;
                case EnemyCommand.EndChase:
                    brain.EndChaseSequence(true);
                    break;
                case EnemyCommand.Investigate:
                    brain.Hint(reaction.Position, reaction.Strength);
                    break;
            }
        }
    }
}
