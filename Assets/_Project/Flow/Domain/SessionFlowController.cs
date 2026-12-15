using System;
using System.Collections.Generic;
using HollowBelow.Core.Flow;
using HollowBelow.Core.Ids;
using HollowBelow.Core.Save;

namespace HollowBelow.Flow.Domain
{
    /// <summary>Engine actions the flow needs. Implemented by the runtime adapter on top of the contracts.</summary>
    public interface ISessionFlowHost
    {
        /// <summary>Starts activating a zone (asynchronous; progress via <see cref="IsZoneActive"/>).</summary>
        void ActivateZone(string zoneId);

        bool IsZoneActive(string zoneId);

        /// <summary>Spawns or teleports the player to a named spawn point. False if the spawn is unknown or no player can be placed.</summary>
        bool TryPlacePlayer(string spawnId);

        void DespawnPlayer();

        /// <summary>Reports a failed new game/load (the controller has already returned to the main menu).</summary>
        void ReportFailure(string reason, string slotId);
    }

    public enum FlowPhase
    {
        Idle = 0,
        ActivatingZone = 1,
        PlacingPlayer = 2,
        Running = 3,
        GameOver = 4
    }

    /// <summary>Tunables; defaults mirror <c>Contracts.Flow.SessionFlowDefaults</c>.</summary>
    public sealed class SessionFlowOptions
    {
        public string NewGameZoneId = "zone.z0_studio";
        public string NewGameSpawnId = "spawn.z0_studio_start";
        public float GameOverSeconds = 4f;
        public float ZoneActivationTimeoutSeconds = 60f;
        public string CheckpointSlotId = "checkpoint";
        public string AutosaveSlotId = "autosave";

        /// <summary>Slots considered by <see cref="SessionFlowController.FindContinueSlot"/> (checkpoint, autosave, manual).</summary>
        public List<string> ContinueSlotIds = new List<string> { "checkpoint", "autosave", "slot_1", "slot_2", "slot_3", "slot_4", "slot_5" };

        /// <summary>Maps a zone id to the spawn used to place the player before the saved position is restored.</summary>
        public Func<string, string> FallbackSpawnForZone = _ => "spawn.z0_studio_start";
    }

    /// <summary>
    /// Session flow (ARCHITECTURE §6, ADR-022): new game, load, death → checkpoint reload, return to menu.
    /// Never writes save games (the gameplay-ai CheckpointService is the only writer).
    /// Drive with <see cref="Tick"/> once per frame; all methods are main-thread only.
    /// </summary>
    public sealed class SessionFlowController
    {
        private readonly ISessionFlowHost _host;
        private readonly ISaveService _saves;
        private readonly IGameStateService _state;
        private readonly SessionFlowOptions _options;
        private string _targetZoneId = string.Empty;
        private string _targetSpawnId = string.Empty;
        private string _activeSlotId = string.Empty;
        private float _phaseSeconds;

        public SessionFlowController(ISessionFlowHost host, ISaveService saves, IGameStateService state, SessionFlowOptions options = null)
        {
            _host = host ?? throw new ArgumentNullException(nameof(host));
            _saves = saves ?? throw new ArgumentNullException(nameof(saves));
            _state = state ?? throw new ArgumentNullException(nameof(state));
            _options = options ?? new SessionFlowOptions();
        }

        public FlowPhase Phase { get; private set; } = FlowPhase.Idle;

        public bool IsBusy => Phase == FlowPhase.ActivatingZone || Phase == FlowPhase.PlacingPlayer;

        /// <summary>Zone the current/last session runs in.</summary>
        public string CurrentZoneId => _targetZoneId;

        public bool StartNewGame()
        {
            if (IsBusy || !_state.CanTransition(GameState.Loading))
            {
                return false;
            }

            _saves.ResetWorldState();
            _activeSlotId = string.Empty;
            return BeginLoading(_options.NewGameZoneId, _options.NewGameSpawnId);
        }

        public bool LoadSlot(string slotId)
        {
            if (IsBusy || !StableIds.IsValid(slotId) || !_state.CanTransition(GameState.Loading))
            {
                return false;
            }

            _state.TryTransition(GameState.Loading);
            _host.DespawnPlayer();
            SaveOperationResult result = _saves.Load(slotId);
            if (!result.Success)
            {
                Fail("Loading slot failed: " + result.ErrorMessage, slotId);
                return false;
            }

            _activeSlotId = slotId;
            string zone = string.IsNullOrEmpty(_saves.LoadedZoneId) ? _options.NewGameZoneId : _saves.LoadedZoneId;
            StartZone(zone, _options.FallbackSpawnForZone(zone));
            return true;
        }

        /// <summary>Newest readable continue slot by save time (ISO-8601 UTC strings sort chronologically), or null.</summary>
        public string FindContinueSlot()
        {
            string best = null;
            string bestTime = null;
            foreach (string slot in _options.ContinueSlotIds)
            {
                if (!_saves.TryGetSlotInfo(slot, out SaveSlotInfo info))
                {
                    continue;
                }

                if (best == null || string.CompareOrdinal(info.SavedAtUtc, bestTime) > 0)
                {
                    best = slot;
                    bestTime = info.SavedAtUtc ?? string.Empty;
                }
            }

            return best;
        }

        public void ReturnToMainMenu()
        {
            _host.DespawnPlayer();
            Phase = FlowPhase.Idle;
            _phaseSeconds = 0f;
            if (_state.Current == GameState.Playing || _state.Current == GameState.Cutscene)
            {
                _state.TryTransition(GameState.Paused); // Playing → MainMenu is not a direct transition
            }

            if (_state.Current != GameState.MainMenu)
            {
                _state.TryTransition(GameState.MainMenu);
            }
        }

        /// <summary>Call when the player dies (Contracts.Health.PlayerDied).</summary>
        public void OnPlayerDied()
        {
            if (Phase != FlowPhase.Running || !_state.CanTransition(GameState.GameOver))
            {
                return;
            }

            _state.TryTransition(GameState.GameOver);
            Phase = FlowPhase.GameOver;
            _phaseSeconds = 0f;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime < 0f || float.IsNaN(deltaTime))
            {
                return;
            }

            switch (Phase)
            {
                case FlowPhase.ActivatingZone:
                    _phaseSeconds += deltaTime;
                    if (_host.IsZoneActive(_targetZoneId))
                    {
                        Phase = FlowPhase.PlacingPlayer;
                        _phaseSeconds = 0f;
                        PlacePlayer();
                    }
                    else if (_phaseSeconds >= _options.ZoneActivationTimeoutSeconds)
                    {
                        Fail("Zone activation timed out: " + _targetZoneId, _activeSlotId);
                    }

                    break;

                case FlowPhase.PlacingPlayer:
                    PlacePlayer();
                    break;

                case FlowPhase.GameOver:
                    _phaseSeconds += deltaTime;
                    if (_phaseSeconds >= _options.GameOverSeconds)
                    {
                        ReloadAfterDeath();
                    }

                    break;
            }
        }

        private bool BeginLoading(string zoneId, string spawnId)
        {
            _state.TryTransition(GameState.Loading);
            _host.DespawnPlayer();
            StartZone(zoneId, spawnId);
            return true;
        }

        private void StartZone(string zoneId, string spawnId)
        {
            _targetZoneId = zoneId;
            _targetSpawnId = spawnId;
            _phaseSeconds = 0f;
            Phase = FlowPhase.ActivatingZone;
            _host.ActivateZone(zoneId);
        }

        private void PlacePlayer()
        {
            if (!_host.TryPlacePlayer(_targetSpawnId))
            {
                Fail("Player could not be placed at " + _targetSpawnId, _activeSlotId);
                return;
            }

            Phase = FlowPhase.Running;
            _phaseSeconds = 0f;
            _state.TryTransition(GameState.Playing);
        }

        private void ReloadAfterDeath()
        {
            // Newest safe point of checkpoint/autosave (same rule as gameplay-ai's CheckpointService).
            string slot = NewestOf(_options.CheckpointSlotId, _options.AutosaveSlotId);
            Phase = FlowPhase.Idle;
            if (slot != null)
            {
                LoadSlot(slot);
            }
            else
            {
                StartNewGame();
            }
        }

        private string NewestOf(params string[] slots)
        {
            string best = null;
            string bestTime = null;
            foreach (string slot in slots)
            {
                if (_saves.TryGetSlotInfo(slot, out SaveSlotInfo info) &&
                    (best == null || string.CompareOrdinal(info.SavedAtUtc ?? string.Empty, bestTime) > 0))
                {
                    best = slot;
                    bestTime = info.SavedAtUtc ?? string.Empty;
                }
            }

            return best;
        }

        private void Fail(string reason, string slotId)
        {
            Phase = FlowPhase.Idle;
            _phaseSeconds = 0f;
            _host.DespawnPlayer();
            if (_state.Current != GameState.MainMenu)
            {
                _state.TryTransition(GameState.MainMenu);
            }

            _host.ReportFailure(reason, slotId ?? string.Empty);
        }
    }
}
