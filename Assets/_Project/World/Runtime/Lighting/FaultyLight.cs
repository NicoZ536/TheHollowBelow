using HollowBelow.Core.Engine;
using HollowBelow.World.Domain;
using UnityEngine;

namespace HollowBelow.World.Lighting
{
    /// <summary>
    /// Defective fixture (fluorescent tube, failing bulb). Driven centrally by <see cref="FlickerDriver"/> (one tick for all
    /// flickering lights, distance-culled) instead of one Update per light.
    /// Rule (docs/systems/world.md §6.5): never more than 2 flickering shadow-casting lights in view.
    /// </summary>
    [RequireComponent(typeof(Light))]
    [DisallowMultipleComponent]
    public sealed class FaultyLight : MonoBehaviour
    {
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private FlickerMode _mode = FlickerMode.Sputter;

        [SerializeField, Tooltip("0 = derived from the position (stable between sessions).")]
        private uint _seed;

        [SerializeField, Tooltip("Optional tube/bulb mesh whose emission follows the light.")]
        private Renderer _emissiveRenderer;

        [SerializeField, ColorUsage(false, true)]
        private Color _emission = new Color(4f, 4.2f, 4.6f);

        private Light _light;
        private float _baseIntensity;
        private FlickerPattern _pattern;
        private MaterialPropertyBlock _block;
        private FlickerDriver _driver;

        public FlickerPattern Pattern => _pattern;

        private void Awake()
        {
            _light = GetComponent<Light>();
            _baseIntensity = _light.intensity;
            uint seed = _seed != 0 ? _seed : (uint)(transform.position.GetHashCode() | 1);
            _pattern = new FlickerPattern(_mode, seed);
        }

        private void OnEnable()
        {
            if (Game.IsReady && Game.Services.TryResolve(out _driver))
            {
                _driver.Register(this);
            }
        }

        private void OnDisable()
        {
            _driver?.Unregister(this);
            _driver = null;
            if (_light != null)
            {
                _light.intensity = _baseIntensity;
            }
        }

        /// <summary>Called by <see cref="FlickerDriver"/>.</summary>
        internal void Step(float deltaTime, bool reduceFlashing)
        {
            if (!_light.enabled)
            {
                return; // Switched off by its power group: nothing to flicker.
            }

            _pattern.ReduceFlashing = reduceFlashing;
            float k = _pattern.Evaluate(deltaTime);
            _light.intensity = _baseIntensity * k;
            if (_emissiveRenderer != null)
            {
                _block ??= new MaterialPropertyBlock();
                _emissiveRenderer.GetPropertyBlock(_block);
                _block.SetColor(EmissionColorId, _emission * k);
                _emissiveRenderer.SetPropertyBlock(_block);
            }
        }
    }
}
