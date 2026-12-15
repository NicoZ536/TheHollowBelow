using HollowBelow.Contracts.Coupling;
using HollowBelow.Contracts.Puzzles;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Services;
using HollowBelow.Core.Ticking;
using HollowBelow.Gameplay.Player;
using HollowBelow.Gameplay.Puzzles;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// Contract <see cref="ICouplingState"/> (ADR-021) over the domain <see cref="CouplingModel"/>. Ticked at 10 Hz:
    /// samples world-environment's <see cref="IHumField"/> at the player (presence + Quiet Room).
    /// </summary>
    public sealed class CouplingService : ICouplingState, ITickable
    {
        private readonly IServiceRegistry _services;
        private readonly PlayerRegistry _players;
        private IHumField _hum;

        public CouplingService(CouplingModel model, IServiceRegistry services, PlayerRegistry players)
        {
            Model = model;
            _services = services;
            _players = players;
        }

        public CouplingModel Model { get; }

        public float Coupling01 => Model.Coupling01;

        public float StoryFloor01 => Model.StoryFloor01;

        public bool IsDampened => Model.IsDampened;

        public void SetStoryFloor(float floor01) => Model.SetStoryFloor(floor01);

        public void Tick(float deltaTime)
        {
            PlayerController player = _players.Current;
            if (player == null || !player.isActiveAndEnabled || !player.IsAlive)
            {
                return;
            }

            if (_hum == null && !_services.TryResolve(out _hum))
            {
                return; // no hum field in this scene (menus, tests): coupling stays unchanged
            }

            Vector3 head = player.transform.position + Vector3.up * player.EyeHeight;
            Model.Tick(deltaTime, _hum.GetPresence(head), _hum.IsQuietRoom(head));
        }
    }

    /// <summary>Contract <see cref="IPuzzleQuery"/> over the PuzzleRegistry (ADR-023).</summary>
    public sealed class PuzzleQueryService : IPuzzleQuery
    {
        private readonly PuzzleRegistry _registry;

        public PuzzleQueryService(PuzzleRegistry registry)
        {
            _registry = registry;
        }

        public bool IsKnown(string puzzleId) => _registry.TryGet(puzzleId, out _);

        public bool IsSolved(string puzzleId) => _registry.IsSolved(puzzleId);
    }
}
