using HollowBelow.Contracts.Audio;
using HollowBelow.Core.Engine;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Public component (placed by world-environment): plays a looping cue at this transform while enabled
    /// (transformer hum, generator, ventilation). Goes through IAudioCueService, so pooling and limits apply.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AudioLoopEmitter : MonoBehaviour
    {
        [SerializeField] private string _cueId = "sfx.env.vent_loop";
        [SerializeField, Range(0f, 1f)] private float _volume = 1f;
        [SerializeField, Min(0f)] private float _fadeOutSeconds = 0.5f;

        private IAudioCueService _audio;
        private AudioHandle _handle;

        private void OnEnable()
        {
            if (_audio == null && Game.IsReady) Game.Services.TryResolve(out _audio);
            if (_audio != null) _handle = _audio.Play(AudioCueRequest.Attached(_cueId, transform, _volume));
        }

        private void OnDisable()
        {
            if (_audio != null && _handle.IsValid) _audio.Stop(_handle, _fadeOutSeconds);
            _handle = default;
        }
    }
}
