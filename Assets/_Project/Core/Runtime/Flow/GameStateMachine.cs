using System;
using System.Collections.Generic;
using HollowBelow.Core.Events;
using HollowBelow.Core.Logging;

namespace HollowBelow.Core.Flow
{
    /// <summary>Top-level application state. Owned by lead-architecture; see ARCHITECTURE.md §6.</summary>
    public enum GameState
    {
        Boot = 0,
        MainMenu = 1,
        Loading = 2,
        Playing = 3,
        Paused = 4,
        Cutscene = 5,
        GameOver = 6,
        Benchmark = 7
    }

    public readonly struct GameStateChanged
    {
        public GameStateChanged(GameState previous, GameState current)
        {
            Previous = previous;
            Current = current;
        }

        public GameState Previous { get; }

        public GameState Current { get; }
    }

    public interface IGameStateService
    {
        GameState Current { get; }

        /// <summary>State before the last transition (e.g. what Paused returns to).</summary>
        GameState Previous { get; }

        bool CanTransition(GameState next);

        /// <summary>Performs the transition if allowed and publishes <see cref="GameStateChanged"/>. Returns false otherwise.</summary>
        bool TryTransition(GameState next);
    }

    /// <summary>State machine with an explicit, documented transition table.</summary>
    public sealed class GameStateMachine : IGameStateService
    {
        private static readonly Dictionary<GameState, GameState[]> Allowed = new Dictionary<GameState, GameState[]>
        {
            { GameState.Boot, new[] { GameState.MainMenu, GameState.Loading, GameState.Benchmark } },
            { GameState.MainMenu, new[] { GameState.Loading, GameState.Benchmark } },
            { GameState.Loading, new[] { GameState.Playing, GameState.MainMenu, GameState.Cutscene, GameState.Benchmark } },
            { GameState.Playing, new[] { GameState.Paused, GameState.Cutscene, GameState.GameOver, GameState.Loading } },
            { GameState.Paused, new[] { GameState.Playing, GameState.Cutscene, GameState.MainMenu, GameState.Loading } },
            { GameState.Cutscene, new[] { GameState.Playing, GameState.Paused, GameState.Loading, GameState.GameOver } },
            { GameState.GameOver, new[] { GameState.Loading, GameState.MainMenu } },
            { GameState.Benchmark, new[] { GameState.MainMenu, GameState.Loading } }
        };

        private readonly IEventBus _eventBus;

        public GameStateMachine(IEventBus eventBus, GameState initial = GameState.Boot)
        {
            _eventBus = eventBus;
            Current = initial;
            Previous = initial;
        }

        public GameState Current { get; private set; }

        public GameState Previous { get; private set; }

        public bool CanTransition(GameState next)
        {
            return Allowed.TryGetValue(Current, out GameState[] targets) && Array.IndexOf(targets, next) >= 0;
        }

        public bool TryTransition(GameState next)
        {
            if (!CanTransition(next))
            {
                Log.Warning(LogChannels.Flow, "Rejected game state transition " + Current + " -> " + next + ".");
                return false;
            }

            Previous = Current;
            Current = next;
            _eventBus?.Publish(new GameStateChanged(Previous, Current));
            return true;
        }
    }
}
