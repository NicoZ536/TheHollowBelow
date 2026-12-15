// Greybox/test-scene helper only: compiled into the editor and development builds, never into release builds (G-14).
#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System.Collections.Generic;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Engine;
using HollowBelow.Core.Events;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// Greybox test scenes only (GB_GameplaySandbox): registers a minimal in-memory power grid when world-environment's
    /// IPowerGridService is not present, so fuse boxes and electric doors can be tried in isolation. In real scenes the
    /// world service is registered first and this component does nothing. Not part of the shipped game: excluded from release builds by UNITY_EDITOR || DEVELOPMENT_BUILD.
    /// </summary>
    [DefaultExecutionOrder(-400)]
    public sealed class SandboxWorldServices : MonoBehaviour
    {
        [SerializeField] private List<string> _initiallyPoweredGrids = new List<string>();

        private SandboxPowerGrid _grid;

        private void Awake()
        {
            if (!Game.IsReady || Game.Services.IsRegistered<IPowerGridService>())
            {
                return;
            }

            _grid = new SandboxPowerGrid(Game.Events);
            foreach (string grid in _initiallyPoweredGrids)
            {
                _grid.SetPowered(grid, true);
            }

            Game.Services.Register<IPowerGridService>(_grid);
            Debug.Log("[Gameplay] Sandbox power grid registered (no IPowerGridService in this scene).");
        }

        private void OnDestroy()
        {
            if (_grid != null && Game.IsReady)
            {
                Game.Services.Unregister<IPowerGridService>(_grid);
            }
        }

        private sealed class SandboxPowerGrid : IPowerGridService
        {
            private readonly HashSet<string> _powered = new HashSet<string>();
            private readonly IEventBus _bus;

            public SandboxPowerGrid(IEventBus bus)
            {
                _bus = bus;
            }

            public bool IsPowered(string gridId) => gridId != null && _powered.Contains(gridId);

            public void SetPowered(string gridId, bool powered)
            {
                if (string.IsNullOrEmpty(gridId))
                {
                    return;
                }

                bool changed = powered ? _powered.Add(gridId) : _powered.Remove(gridId);
                if (changed)
                {
                    _bus?.Publish(new PowerStateChanged(gridId, powered));
                }
            }
        }
    }
}
#endif
