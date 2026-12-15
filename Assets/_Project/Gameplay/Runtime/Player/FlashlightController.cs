using HollowBelow.Gameplay.Player;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// Visual flashlight: drives the spot light from the domain model (battery dimming, flicker, interference),
    /// lags slightly behind the camera (weight in the hand) and trembles with stress (ARCHITECTURE §10.5).
    /// Driven by <see cref="PlayerController"/> in LateUpdate. Light values follow the rendering spec (#124, LP_Flashlight):
    /// mounted 0.18 m right, 0.12 m down, 0.25 m in front of the camera; on/off and intensity only via
    /// <see cref="Light.enabled"/>/<see cref="Light.intensity"/> (no code dependency on Rendering).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FlashlightController : MonoBehaviour
    {
        [SerializeField] private Light _light;
        [SerializeField, Tooltip("Transform the flashlight follows (camera).")] private Transform _follow;
        [SerializeField, Tooltip("Full-charge intensity; replaced by the light's authored intensity when Base From Light is set.")]
        private float _baseIntensity = 3.2f;
        [SerializeField, Tooltip("Use the light's authored intensity (LP_Flashlight: 3.2) as full-charge intensity.")]
        private bool _baseFromLight = true;
        [SerializeField, Tooltip("Mount offset in camera space (right, up, forward) in metres.")]
        private Vector3 _mountOffset = new Vector3(0.18f, -0.12f, 0.25f);
        [SerializeField] private float _followSharpness = 14f;
        [SerializeField, Tooltip("Max tremble in degrees at full stress.")] private float _stressTremble = 0.8f;

        private float _time;
        private Quaternion _rotation = Quaternion.identity;

        public Light Light => _light;

        private void Awake()
        {
            if (_baseFromLight && _light != null && _light.intensity > 0f)
            {
                _baseIntensity = _light.intensity;
            }
        }

        public void Apply(FlashlightModel model, float stress01, float deltaTime)
        {
            if (_light == null)
            {
                return;
            }

            float intensity = model.Intensity01;
            bool visible = intensity > 0.001f;
            if (_light.enabled != visible)
            {
                _light.enabled = visible;
            }

            _light.intensity = _baseIntensity * intensity;
            if (_follow == null)
            {
                return;
            }

            _time += deltaTime;
            float tremble = _stressTremble * Mathf.Clamp01((stress01 - 0.3f) / 0.7f);
            Quaternion target = _follow.rotation * Quaternion.Euler(
                (Mathf.PerlinNoise(_time * 3.1f, 0.5f) - 0.5f) * 2f * tremble,
                (Mathf.PerlinNoise(1.7f, _time * 2.7f) - 0.5f) * 2f * tremble,
                0f);
            float t = 1f - Mathf.Exp(-_followSharpness * deltaTime);
            _rotation = Quaternion.Slerp(_rotation == Quaternion.identity ? target : _rotation, target, t);
            transform.SetPositionAndRotation(_follow.TransformPoint(_mountOffset), _rotation);
        }
    }
}
