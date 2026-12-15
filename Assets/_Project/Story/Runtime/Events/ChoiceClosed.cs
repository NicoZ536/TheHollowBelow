namespace HollowBelow.Story
{
    /// <summary>The choice with <see cref="ChoiceToken"/> was answered, timed out or aborted; the view hides it.</summary>
    public readonly struct ChoiceClosed
    {
        public ChoiceClosed(int choiceToken, string chosenOptionId, bool timedOut)
        {
            ChoiceToken = choiceToken;
            ChosenOptionId = chosenOptionId ?? string.Empty;
            TimedOut = timedOut;
        }

        public int ChoiceToken { get; }

        /// <summary>Selected option, empty when the sequence was interrupted.</summary>
        public string ChosenOptionId { get; }

        public bool TimedOut { get; }
    }
}
