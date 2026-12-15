namespace HollowBelow.Contracts.Puzzles
{
    /// <summary>
    /// Read access to puzzle state (owner: gameplay-ai PuzzleRegistry). Ids: category "puzzle", e.g. "puzzle.z4_vox_patchbay".
    /// Story terminals, world machinery and QA query it; puzzle logic itself stays in gameplay-ai (ADR-023).
    /// </summary>
    public interface IPuzzleQuery
    {
        bool IsKnown(string puzzleId);

        bool IsSolved(string puzzleId);
    }

    /// <summary>Published once when a puzzle becomes solved during play (not when a save restores a solved state).</summary>
    public readonly struct PuzzleSolved
    {
        public PuzzleSolved(string puzzleId)
        {
            PuzzleId = puzzleId ?? string.Empty;
        }

        public string PuzzleId { get; }
    }
}
