using System.Collections.Generic;

namespace HollowBelow.Story
{
    /// <summary>
    /// A dialogue CHOICE is waiting for the player. The overlay shows the options and answers through
    /// <see cref="SequencePlayer.Choose"/> with <see cref="ChoiceToken"/>. Timeouts are handled by the player
    /// (<see cref="SequencePlayer.ChoiceRemainingSeconds"/>); the overlay only visualises them.
    /// </summary>
    public readonly struct ChoiceRequested
    {
        public ChoiceRequested(int choiceToken, string sequenceId, IReadOnlyList<string> optionIds, IReadOnlyList<string> optionTexts, float timeoutSeconds, int defaultIndex)
        {
            ChoiceToken = choiceToken;
            SequenceId = sequenceId ?? string.Empty;
            OptionIds = optionIds;
            OptionTexts = optionTexts;
            TimeoutSeconds = timeoutSeconds < 0f ? 0f : timeoutSeconds;
            DefaultIndex = defaultIndex;
        }

        /// <summary>Identifies this choice; stale answers with an older token are ignored.</summary>
        public int ChoiceToken { get; }

        public string SequenceId { get; }

        /// <summary>Option ids ("choice.*"). Immutable snapshot owned by the event.</summary>
        public IReadOnlyList<string> OptionIds { get; }

        /// <summary>Localized option texts, same order as <see cref="OptionIds"/>.</summary>
        public IReadOnlyList<string> OptionTexts { get; }

        /// <summary>0 = no timeout.</summary>
        public float TimeoutSeconds { get; }

        /// <summary>Index of the option chosen on timeout (-1 if none).</summary>
        public int DefaultIndex { get; }

        public int OptionCount => OptionIds == null ? 0 : OptionIds.Count;
    }
}
