namespace HollowBelow.Contracts.Flow
{
    /// <summary>
    /// Save slot ids (ADR-022). Writing policy: only the gameplay-ai CheckpointService writes "autosave"/"checkpoint"
    /// (manual saves at Quiet-Room terminals included); the lead session flow only loads. Other sessions request saves via
    /// <c>Story.AutosaveRequested</c> or <see cref="CheckpointReached"/>.
    /// </summary>
    public static class SaveSlots
    {
        public const string Autosave = "autosave";
        public const string Checkpoint = "checkpoint";

        /// <summary>Manual slots "slot_1" … "slot_5".</summary>
        public const int ManualSlotCount = 5;

        public static string Manual(int index1Based)
        {
            if (index1Based < 1 || index1Based > ManualSlotCount)
            {
                throw new System.ArgumentOutOfRangeException(nameof(index1Based));
            }

            return "slot_" + index1Based.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }

    /// <summary>
    /// Published by checkpoint trigger volumes (placed by world-environment) when the player passes them.
    /// Consumer: gameplay-ai CheckpointService (decides whether it is safe to save). Ids: "checkpoint.&lt;zone&gt;_&lt;name&gt;".
    /// </summary>
    public readonly struct CheckpointReached
    {
        public CheckpointReached(string checkpointId, bool forceSave)
        {
            CheckpointId = checkpointId ?? string.Empty;
            ForceSave = forceSave;
        }

        public string CheckpointId { get; }

        /// <summary>Ignore the minimum autosave interval (chapter starts, before chases).</summary>
        public bool ForceSave { get; }
    }

    /// <summary>
    /// Session flow (owner lead-architecture, HollowBelow.Flow; ADR-022: loads only, never writes saves).
    /// Called by the menus of rendering-performance (R-06) and by QA tools. All calls are main-thread only.
    /// Progress is visible through <c>Core.Flow.GameStateChanged</c> (Loading → Playing) and <see cref="SessionFlowFailed"/>.
    /// </summary>
    public interface ISessionFlow
    {
        /// <summary>True while a new game or load is in progress.</summary>
        bool IsBusy { get; }

        /// <summary>Resets the world state and starts CH00 at <see cref="SessionFlowDefaults.NewGameSpawnId"/>. False if not allowed now.</summary>
        bool StartNewGame();

        /// <summary>Loads a slot (<see cref="SaveSlots"/>) and activates its zone. False if not allowed now or the slot is unreadable.</summary>
        bool LoadSlot(string slotId);

        /// <summary>Most recent readable slot of "checkpoint", "autosave" and the manual slots by save time; null if none.</summary>
        string FindContinueSlot();

        /// <summary>Leaves the session (despawns the player) and returns to the main menu state.</summary>
        void ReturnToMainMenu();
    }

    /// <summary>Published when a new game or load fails; the flow has already returned to the main menu.</summary>
    public readonly struct SessionFlowFailed
    {
        public SessionFlowFailed(string reason, string slotId)
        {
            Reason = reason ?? string.Empty;
            SlotId = slotId ?? string.Empty;
        }

        /// <summary>English diagnostic text (UI shows a localized generic message).</summary>
        public string Reason { get; }

        public string SlotId { get; }
    }

    /// <summary>
    /// Canonical start/fallback spawn per zone (ids from world-environment's FacilityLayout.json; verified by a lead test).
    /// The player's exact position after a load is restored by gameplay-ai's "player" save section; the fallback is used
    /// only to place the player before that restore and when a save has no player position.
    /// </summary>
    public static class SessionFlowDefaults
    {
        public const string NewGameZoneId = Ids.ZoneIds.Studio;
        public const string NewGameSpawnId = "spawn.z0_studio_start";

        /// <summary>Seconds the GameOver state is shown before the checkpoint is reloaded.</summary>
        public const float GameOverSeconds = 4f;

        /// <summary>Zone activation timeout before the flow gives up.</summary>
        public const float ZoneActivationTimeoutSeconds = 60f;

        private static readonly System.Collections.Generic.Dictionary<string, string> Fallback =
            new System.Collections.Generic.Dictionary<string, string>(System.StringComparer.Ordinal)
            {
                { Ids.ZoneIds.Studio, NewGameSpawnId },
                { Ids.ZoneIds.Headframe, "spawn.z1_guard_hut" },
                { Ids.ZoneIds.Level1, "spawn.z2_lift_landing" },
                { Ids.ZoneIds.Clinical, "spawn.z3_quiet_room_1" },
                { Ids.ZoneIds.SignalLab, "spawn.z4_osei_office" },
                { Ids.ZoneIds.Memory, "spawn.z5_fire_hallway" },
                { Ids.ZoneIds.Galleries, "spawn.z6_weather_lock" },
                { Ids.ZoneIds.Choir, "spawn.z7_vox_relay" }
            };

        public static System.Collections.Generic.IReadOnlyDictionary<string, string> FallbackSpawns => Fallback;

        /// <summary>Fallback spawn for a zone, or the new-game spawn for unknown/empty zones.</summary>
        public static string FallbackSpawnFor(string zoneId) =>
            zoneId != null && Fallback.TryGetValue(zoneId, out string spawn) ? spawn : NewGameSpawnId;
    }
}
