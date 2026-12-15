namespace HollowBelow.Core.Flow
{
    /// <summary>
    /// Single owner of the global time scale (ARCHITECTURE §5.6, issue #134): the time scale follows the game state.
    /// Paused freezes simulation; every other state runs at normal speed. Applied by Core.Engine on GameStateChanged;
    /// no other system writes UnityEngine.Time.timeScale.
    /// </summary>
    public static class TimeScalePolicy
    {
        public static float For(GameState state) => state == GameState.Paused ? 0f : 1f;
    }
}
