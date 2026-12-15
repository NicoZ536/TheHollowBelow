using System;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Engine;
using UnityEngine;

namespace HollowBelow.World.Lighting
{
    /// <summary>
    /// A set of fixtures fed by one power grid. Powered: main lights + emissive surfaces on, emergency lights off.
    /// Unpowered: main lights off, emissive surfaces dark, emergency lights (battery-backed) on.
    /// Light budgets: see docs/systems/world.md §7.2 (max realtime shadowed lights per room).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PoweredLightGroup : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField, Tooltip("Power grid id, e.g. grid.lab_main")]
        private string _gridId = string.Empty;

        [SerializeField] private Light[] _mainLights = Array.Empty<Light>();
        [SerializeField] private Light[] _emergencyLights = Array.Empty<Light>();

        [SerializeField, Tooltip("Fixture meshes whose emission follows the main power (tubes, monitors, signage).")]
        private Renderer[] _emissiveRenderers = Array.Empty<Renderer>();

        [SerializeField, ColorUsage(false, true)]
        private Color _emissionPowered = new Color(4f, 4.2f, 4.6f);

        private IDisposable _subscription;
        private MaterialPropertyBlock _block;
        private bool? _applied;

        public string GridId => _gridId;

        public bool IsPowered => _applied ?? false;

        private void OnEnable()
        {
            if (!Game.IsReady)
            {
                Apply(true);
                return;
            }

            _subscription = Game.Events.Subscribe<PowerStateChanged>(OnPowerStateChanged);
            bool powered = Game.Services.TryResolve(out IPowerGridService grid) && grid.IsPowered(_gridId);
            Apply(powered);
        }

        private void OnDisable()
        {
            _subscription?.Dispose();
            _subscription = null;
        }

        private void OnPowerStateChanged(PowerStateChanged evt)
        {
            if (string.Equals(evt.GridId, _gridId, StringComparison.Ordinal))
            {
                Apply(evt.Powered);
            }
        }

        /// <summary>Applies a power state immediately (also used by <see cref="TriggeredLightReaction"/> to restore).</summary>
        public void Apply(bool powered)
        {
            _applied = powered;
            SetEnabled(_mainLights, powered);
            SetEnabled(_emergencyLights, !powered);

            _block ??= new MaterialPropertyBlock();
            Color emission = powered ? _emissionPowered : Color.black;
            for (int i = 0; i < _emissiveRenderers.Length; i++)
            {
                Renderer r = _emissiveRenderers[i];
                if (r == null)
                {
                    continue;
                }

                r.GetPropertyBlock(_block);
                _block.SetColor(EmissionColorId, emission);
                r.SetPropertyBlock(_block);
            }
        }

        public Light[] MainLights => _mainLights;

        private static void SetEnabled(Light[] lights, bool enabled)
        {
            for (int i = 0; i < lights.Length; i++)
            {
                if (lights[i] != null)
                {
                    lights[i].enabled = enabled;
                }
            }
        }

#if UNITY_EDITOR
        public void EditorConfigure(string gridId, Light[] main, Light[] emergency)
        {
            _gridId = gridId ?? string.Empty;
            _mainLights = main ?? Array.Empty<Light>();
            _emergencyLights = emergency ?? Array.Empty<Light>();
        }
#endif
    }
}
