using HollowBelow.Gameplay.Player;
using UnityEngine;

namespace HollowBelow.Gameplay.Engine
{
    /// <summary>
    /// Visual flashlight: drives the spot light from the domain model (battery dimming, flicker, interference),
    /// lags slightly behind the camera (weight in the hand) and trembles with stress (ARCHITECTURE §10.5).
    /// Driven by <see cref="PlayerController"/> in LateUpdate.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FlashlightController : MonoBehaviour
    {
        [SerializeField] private Light _light;
        [SerializeField, Tooltip("Transform the flashlight follows (camera).")] private Transform _follow;
        [SerializeField] private float _baseIntensity = 18f;
        [SerializeField] private float _followSharpness = 14f;
        [SerializeField, Tooltip("Max tremble in degrees at full stress.")] private float _stressTremble = 0.8f;

        private float _time;
        private Quaternion _rotation = Quaternion.identity;

        public Light Light => _light;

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
            transform.SetPositionAndRotation(_follow.position, _rotation);
        }
    }
}
