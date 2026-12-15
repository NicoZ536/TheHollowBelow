using System;
using System.Collections.Generic;
using System.Globalization;
using HollowBelow.Core.Events;
using HollowBelow.Core.Ids;
using HollowBelow.Core.Save;

namespace HollowBelow.Gameplay.Progression
{
    public enum SaveKind
    {
        Autosave = 0,
        Manual = 1
    }

    public readonly struct GameSaved
    {
        public GameSaved(string slotId, SaveKind kind, string reasonId, bool success)
        {
            SlotId = slotId ?? string.Empty;
            Kind = kind;
            ReasonId = reasonId ?? string.Empty;
            Success = success;
        }

        public string SlotId { get; }

        public SaveKind Kind { get; }

        public string ReasonId { get; }

        public bool Success { get; }
    }

    public enum ManualSaveResult
    {
        Saved = 0,

        /// <summary>Enemies are searching/hunting nearby.</summary>
        UnsafeThreat = 1,

        /// <summary>Hard difficulty: no tape reel in the inventory.</summary>
        MissingItem = 2,
        InvalidSlot = 3,
        WriteFailed = 4,
        PlayerUnavailable = 5
    }

    /// <summary>
    /// Persistent progress: difficulty of this playthrough, playtime, deaths, reached story beats and checkpoint.
    /// </summary>
    public sealed class ProgressionState : ISaveable
    {
        public const string SaveSectionKey = "progression";

        private readonly IDifficultyService _difficulty;
        private readonly List<string> _beats = new List<string>();
        private readonly HashSet<string> _beatSet = new HashSet<string>(StringComparer.Ordinal);

        public ProgressionState(IDifficultyService difficulty)
        {
            _difficulty = difficulty;
        }

        public double PlaytimeSeconds { get; private set; }

        public int Deaths { get; private set; }

        public int ManualSaves { get; private set; }

        public string LastCheckpointId { get; private set; } = string.Empty;

        public IReadOnlyList<string> ReachedBeats => _beats;

        public string SaveKey => SaveSectionKey;

        public int SaveVersion => 1;

        public void AddPlaytime(float seconds)
        {
            if (seconds > 0f && seconds < 3600f)
            {
                PlaytimeSeconds += seconds;
            }
        }

        public void RecordDeath() => Deaths++;

        /// <summary>Deaths survive reloading an older save (the counter never goes backwards).</summary>
        public void CarryOverDeaths(int deaths) => Deaths = Math.Max(Deaths, deaths);

        public void RecordManualSave() => ManualSaves++;

        public void SetCheckpoint(string checkpointId) => LastCheckpointId = checkpointId ?? string.Empty;

        public bool RecordBeat(string beatId)
        {
            if (!StableIds.IsValid(beatId) || !_beatSet.Add(beatId))
            {
                return false;
            }

            _beats.Add(beatId);
            return true;
        }

        public bool HasReachedBeat(string beatId) => beatId != null && _beatSet.Contains(beatId);

        public void ResetForNewGame()
        {
            PlaytimeSeconds = 0;
            Deaths = 0;
            ManualSaves = 0;
            LastCheckpointId = string.Empty;
            _beats.Clear();
            _beatSet.Clear();
        }

        public void Capture(ISaveWriter writer)
        {
            writer.WriteInt("difficulty", (int)(_difficulty?.Current.Level ?? DifficultyLevel.Standard));
            // Stored as string: float precision is not enough for long playthroughs.
            writer.WriteString("playtime", PlaytimeSeconds.ToString("R", CultureInfo.InvariantCulture));
            writer.WriteInt("deaths", Deaths);
            writer.WriteInt("manual_saves", ManualSaves);
            writer.WriteString("checkpoint", LastCheckpointId);
            writer.WriteStringList("beats", _beats);
        }

        public void Restore(ISaveReader reader)
        {
            ResetForNewGame();
            if (reader.Version == 0)
            {
                return;
            }

            int level = reader.GetInt("difficulty", (int)DifficultyLevel.Standard);
            if (level >= 0 && level <= 2)
            {
                _difficulty?.SetLevel((DifficultyLevel)level);
            }

            if (double.TryParse(reader.GetString("playtime", "0"), NumberStyles.Float, CultureInfo.InvariantCulture, out double playtime) && playtime >= 0)
            {
                PlaytimeSeconds = playtime;
            }

            Deaths = Math.Max(0, reader.GetInt("deaths", 0));
            ManualSaves = Math.Max(0, reader.GetInt("manual_saves", 0));
            LastCheckpointId = reader.GetString("checkpoint", string.Empty);
            if (reader.TryGetStringList("beats", out IReadOnlyList<string> beats))
            {
                foreach (string beat in beats)
                {
                    RecordBeat(beat);
                }
            }
        }
    }

    /// <summary>Conditions the checkpoint service needs from the running game (implemented by the engine session flow).</summary>
    public interface ISaveSafetyQuery
    {
        /// <summary>Player exists, is alive and not in a cutscene/transition.</summary>
        bool CanSaveNow { get; }

        /// <summary>Zone id stored in the save header.</summary>
        string CurrentZoneId { get; }
    }

    /// <summary>
    /// The only writer of game saves (ADR-022). Slots mirror Contracts.Flow.SaveSlots: "autosave" (story beats,
    /// chapters, AutosaveRequested), "checkpoint" (checkpoint volumes, before chases) and "slot_1".."slot_5" (manual saves
    /// at save points; Hard consumes a tape reel). Saving only happens when no enemy is searching/hunting and the player is
    /// free; requests are queued until it is safe. Core storage keeps a backup variant of every slot.
    /// </summary>
    public sealed class CheckpointService : IDisposable
    {
        public const string AutosaveSlot = "autosave";
        public const string CheckpointSlot = "checkpoint";
        public const int ManualSlotCount = 5;

        private readonly ISaveService _saves;
        private readonly IEventBus _eventBus;
        private readonly IDifficultyService _difficulty;
        private readonly ProgressionState _progress;
        private readonly ISaveSafetyQuery _safety;
        private readonly List<IDisposable> _subscriptions = new List<IDisposable>();

        private ThreatTier _threat;
        private bool _pending;
        private bool _pendingForced;
        private string _pendingReason = string.Empty;
        private double _lastAutosaveTime = double.NegativeInfinity;
        private double _time;
        private bool _pendingCheckpoint;

        public CheckpointService(ISaveService saves, IEventBus eventBus, IDifficultyService difficulty, ProgressionState progress, ISaveSafetyQuery safety)
        {
            _saves = saves ?? throw new ArgumentNullException(nameof(saves));
            _eventBus = eventBus;
            _difficulty = difficulty;
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _safety = safety;
            if (eventBus != null)
            {
                // Contract events (AutosaveRequested, StoryBeatReached, ChapterChanged, CheckpointReached) are forwarded
                // by the Runtime to RequestAutosave/OnStoryBeat/OnChapterChanged/OnCheckpointReached.
                _subscriptions.Add(eventBus.Subscribe<ThreatTierChanged>(e => _threat = e.Current));
                _subscriptions.Add(eventBus.Subscribe<PlayerKilled>(_ => OnPlayerDied()));
            }
        }

        public bool HasPendingAutosave => _pending;

        public ThreatTier CurrentThreat => _threat;

        public bool IsThreatSafe => _threat < ThreatTier.Searching;

        /// <summary>Same ids as Contracts.Flow.SaveSlots.Manual ("slot_1".."slot_5").</summary>
        public static string ManualSlotId(int index) => "slot_" + Math.Max(1, Math.Min(ManualSlotCount, index)).ToString(CultureInfo.InvariantCulture);

        public void RequestAutosave(string reasonId, bool force)
        {
            _pending = true;
            _pendingForced |= force;
            _pendingReason = string.IsNullOrEmpty(reasonId) ? "autosave" : reasonId;
        }

        /// <summary>Advances time, accumulates playtime and performs a pending autosave as soon as it is safe.</summary>
        public void Tick(float deltaTime)
        {
            _time += deltaTime;
            _progress.AddPlaytime(deltaTime);
            if (!_pending || !IsThreatSafe || (_safety != null && !_safety.CanSaveNow))
            {
                return;
            }

            float minInterval = _difficulty?.Current.AutosaveMinIntervalSeconds ?? 90f;
            if (!_pendingForced && _time - _lastAutosaveTime < minInterval)
            {
                return;
            }

            PerformAutosave();
        }

        public ManualSaveResult ManualSave(int slotIndex, string savePointId, IItemStore inventory)
        {
            if (slotIndex < 1 || slotIndex > ManualSlotCount)
            {
                return ManualSaveResult.InvalidSlot;
            }

            if (_safety != null && !_safety.CanSaveNow)
            {
                return ManualSaveResult.PlayerUnavailable;
            }

            if (!IsThreatSafe)
            {
                return ManualSaveResult.UnsafeThreat;
            }

            DifficultyProfile difficulty = _difficulty?.Current;
            bool needsItem = difficulty != null && difficulty.ManualSaveRequiresItem && !string.IsNullOrEmpty(difficulty.ManualSaveItemId);
            if (needsItem && (inventory == null || !inventory.HasItem(difficulty.ManualSaveItemId)))
            {
                return ManualSaveResult.MissingItem;
            }

            if (needsItem)
            {
                inventory.TryRemove(difficulty.ManualSaveItemId);
            }

            _progress.RecordManualSave();
            if (!string.IsNullOrEmpty(savePointId))
            {
                _progress.SetCheckpoint(savePointId);
            }

            string slot = ManualSlotId(slotIndex);
            SaveOperationResult result = _saves.Save(slot, Metadata(savePointId));
            if (!result.Success && needsItem)
            {
                inventory.TryAdd(difficulty.ManualSaveItemId); // do not punish write errors
            }

            _eventBus?.Publish(new GameSaved(slot, SaveKind.Manual, savePointId, result.Success));
            return result.Success ? ManualSaveResult.Saved : ManualSaveResult.WriteFailed;
        }

        /// <summary>Manual slot for a quick save at a save point: the first empty slot, otherwise the oldest one.</summary>
        public int NextManualSlot()
        {
            int oldest = 1;
            string oldestTime = null;
            for (int i = 1; i <= ManualSlotCount; i++)
            {
                if (!_saves.TryGetSlotInfo(ManualSlotId(i), out SaveSlotInfo info))
                {
                    return i;
                }

                if (oldestTime == null || string.CompareOrdinal(info.SavedAtUtc, oldestTime) < 0)
                {
                    oldestTime = info.SavedAtUtc;
                    oldest = i;
                }
            }

            return oldest;
        }

        /// <summary>Newest slot by save time among autosaves and manual saves (null if none).</summary>
        public string FindLatestSlot()
        {
            string best = null;
            string bestTime = null;
            foreach (string slot in _saves.GetSlotIds())
            {
                if (!IsGameSlot(slot) || !_saves.TryGetSlotInfo(slot, out SaveSlotInfo info))
                {
                    continue;
                }

                // ISO-8601 "o" format sorts chronologically as a string.
                if (bestTime == null || string.CompareOrdinal(info.SavedAtUtc, bestTime) > 0)
                {
                    best = slot;
                    bestTime = info.SavedAtUtc;
                }
            }

            return best;
        }

        /// <summary>Loads the newest save. Returns false when there is none or it failed (caller starts a new game).</summary>
        public bool ReloadLatest()
        {
            string slot = FindLatestSlot();
            if (slot == null)
            {
                return false;
            }

            int deaths = _progress.Deaths;
            SaveOperationResult result = _saves.Load(slot);
            if (result.Success)
            {
                _progress.CarryOverDeaths(deaths);
                _pending = false;
                _pendingForced = false;
                _threat = ThreatTier.None;
                _lastAutosaveTime = _time;
            }

            return result.Success;
        }

        public void Dispose()
        {
            foreach (IDisposable s in _subscriptions)
            {
                s.Dispose();
            }

            _subscriptions.Clear();
        }

        private void PerformAutosave()
        {
            string slot = _pendingCheckpoint ? CheckpointSlot : AutosaveSlot;
            SaveOperationResult result = _saves.Save(slot, Metadata(_pendingReason));
            _eventBus?.Publish(new GameSaved(slot, SaveKind.Autosave, _pendingReason, result.Success));
            if (result.Success)
            {
                _lastAutosaveTime = _time;
                _pending = false;
                _pendingForced = false;
                _pendingCheckpoint = false;
            }
            else
            {
                // Retry later instead of hammering the disk every frame.
                _lastAutosaveTime = _time - (_difficulty?.Current.AutosaveMinIntervalSeconds ?? 90f) + 10f;
                _pendingForced = false;
            }
        }

        private SaveMetadata Metadata(string label) =>
            new SaveMetadata(label ?? string.Empty, _safety?.CurrentZoneId ?? string.Empty, _progress.PlaytimeSeconds);

        /// <summary>Story milestone (Contracts.Story.StoryBeatReached): recorded once and saved immediately when safe.</summary>
        public void OnStoryBeat(string beatId)
        {
            if (_progress.RecordBeat(beatId))
            {
                RequestAutosave(beatId, true);
            }
        }

        /// <summary>Threat from outside the domain bus (tests, scripted sequences).</summary>
        public void SetThreat(ThreatTier threat) => _threat = threat;

        /// <summary>Contracts.Flow.CheckpointReached: saves the "checkpoint" slot (once per checkpoint id in a row).</summary>
        public void OnCheckpointReached(string checkpointId, bool forceSave)
        {
            if (string.IsNullOrEmpty(checkpointId) || checkpointId == _progress.LastCheckpointId)
            {
                return;
            }

            _progress.SetCheckpoint(checkpointId);
            _pendingCheckpoint = true;
            RequestAutosave(checkpointId, forceSave);
        }

        /// <summary>Contracts.Story.ChapterChanged: chapter starts are always saved (when safe).</summary>
        public void OnChapterChanged(string chapterId)
        {
            if (!string.IsNullOrEmpty(chapterId))
            {
                RequestAutosave(chapterId, true);
            }
        }

        private void OnPlayerDied()
        {
            _progress.RecordDeath();
            _pending = false; // never autosave a dead player
            _pendingForced = false;
            _pendingCheckpoint = false;
        }

        private static bool IsGameSlot(string slot) =>
            slot == AutosaveSlot || slot == CheckpointSlot || (slot != null && slot.StartsWith("slot_", StringComparison.Ordinal));
    }
}
