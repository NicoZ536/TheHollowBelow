using System.Collections.Generic;
using HollowBelow.Gameplay;
using HollowBelow.Gameplay.Engine;
using HollowBelow.Gameplay.Player;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowBelow.AI.Engine
{
    /// <summary>
    /// Engine implementation of the AI perception queries (ARCHITECTURE §10.7): line of sight and sound occlusion
    /// via raycasts against WorldStatic/WorldDynamic, ambient light from light probes plus registered
    /// <see cref="AILightSource"/>s (lamps that can be switched off by power outages).
    /// </summary>
    public sealed class UnityPerceptionWorld : IPerceptionWorld
    {
        private const int MaxOccluders = 4;

        private readonly RaycastHit[] _hits = new RaycastHit[MaxOccluders];
        private readonly List<AILightSource> _lights = new List<AILightSource>();
        private readonly Vector3[] _probeDirections = { Vector3.up };
        private readonly Color[] _probeResults = new Color[1];

        public UnityPerceptionWorld(LayerMask occluders)
        {
            Occluders = occluders;
        }

        public LayerMask Occluders { get; set; }

        /// <summary>Probe luminance that counts as fully lit.</summary>
        public float ProbeLuminanceForFullLight { get; set; } = 0.6f;

        public void Register(AILightSource light)
        {
            if (light != null && !_lights.Contains(light))
            {
                _lights.Add(light);
            }
        }

        public void Unregister(AILightSource light) => _lights.Remove(light);

        public bool HasLineOfSight(Vec3 from, Vec3 to) => !Physics.Linecast(from.ToUnity(), to.ToUnity(), Occluders, QueryTriggerInteraction.Ignore);

        public float GetSoundOcclusion(Vec3 from, Vec3 to)
        {
            Vector3 a = from.ToUnity();
            Vector3 delta = to.ToUnity() - a;
            float distance = delta.magnitude;
            if (distance < 0.01f)
            {
                return 0f;
            }

            int count = Physics.RaycastNonAlloc(a, delta / distance, _hits, distance, Occluders, QueryTriggerInteraction.Ignore);
            return Mathf.Clamp01(count * 0.4f);
        }

        public float GetAmbientLight(Vec3 position)
        {
            Vector3 p = position.ToUnity();
            float level = 0f;
            LightProbes.GetInterpolatedProbe(p, null, out SphericalHarmonicsL2 sh);
            sh.Evaluate(_probeDirections, _probeResults);
            Color c = _probeResults[0];
            level = Mathf.Clamp01((0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / Mathf.Max(0.01f, ProbeLuminanceForFullLight));

            for (int i = 0; i < _lights.Count; i++)
            {
                level = Mathf.Max(level, _lights[i].LightAt(p));
            }

            return level;
        }
    }

    /// <summary>
    /// Marks a light that matters for stealth (public asset for world-environment): enemies see the player better in
    /// its range while it is on. Put it on lamps whose state changes at runtime (power grids, flicker events).
    /// </summary>
    [RequireComponent(typeof(Light))]
    public sealed class AILightSource : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float _lightLevel = 0.8f;
        private Light _light;
        private UnityPerceptionWorld _world;

        public Light Light => _light;

        private void Awake() => _light = GetComponent<Light>();

        private void OnEnable()
        {
            if (Core.Engine.Game.IsReady && Core.Engine.Game.Services.TryResolve(out _world))
            {
                _world.Register(this);
            }
        }

        private void OnDisable() => _world?.Unregister(this);

        public float LightAt(Vector3 position)
        {
            if (_light == null || !_light.enabled || _light.intensity <= 0.01f)
            {
                return 0f;
            }

            float range = _light.range;
            float distance = Vector3.Distance(position, transform.position);
            return distance >= range ? 0f : _lightLevel * (1f - distance / range);
        }
    }

    /// <summary>Builds the AI's view of the player from the gameplay player rig.</summary>
    public sealed class PlayerSignatureSource : IPlayerSignatureSource
    {
        private readonly PlayerRegistry _players;

        public PlayerSignatureSource(PlayerRegistry players)
        {
            _players = players;
        }

        public bool TryGetSignature(out PlayerSignature signature)
        {
            PlayerController player = _players != null ? _players.Current : null;
            if (player == null || !player.isActiveAndEnabled)
            {
                signature = default;
                return false;
            }

            Vector3 eye = player.CameraRig != null ? player.CameraRig.CameraPosition : player.transform.position + Vector3.up * player.EyeHeight;
            Vector3 forward = player.CameraRig != null ? player.CameraRig.CameraForward : player.transform.forward;
            Camera cam = player.CameraRig != null ? player.CameraRig.Camera : null;
            FlashlightModel light = player.Flashlight;
            signature = new PlayerSignature
            {
                Position = player.transform.position.ToDomain(),
                EyePosition = eye.ToDomain(),
                Forward = forward.ToDomain(),
                Velocity = player.Velocity.ToDomain(),
                IsCrouching = player.Movement.Stance == PlayerStance.Crouching,
                IsHidden = player.Mode == PlayerMode.Hiding,
                FlashlightOn = light != null && light.IsOn,
                FlashlightIntensity01 = light != null ? light.Intensity01 : 0f,
                FlashlightDirection = forward.ToDomain(),
                IsAlive = player.IsAlive,
                CameraFovDegrees = cam != null ? cam.fieldOfView : 70f
            };
            return true;
        }
    }
}
