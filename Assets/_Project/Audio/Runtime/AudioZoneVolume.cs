using System.Collections.Generic;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// Public component (placed by world-environment): an acoustic room. Trigger collider on layer "Triggers".
    /// Defines reverb preset, optional ambience override, hum presence, liveliness and safe/quiet-room state.
    /// docs/systems/audio.md §4.3, §7, §11.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [DisallowMultipleComponent]
    public sealed class AudioZoneVolume : MonoBehaviour
    {
        private static readonly List<AudioZoneVolume> Active = new List<AudioZoneVolume>();

        [SerializeField] private string _reverbPreset = ReverbPresetLibrary.Default;
        [Tooltip("Optional ambience cue id (amb.*) replacing the zone bed while inside. Empty = zone default.")]
        [SerializeField] private string _bedOverride = string.Empty;
        [SerializeField, Range(0f, 1f)] private float _humPresence = 0.5f;
        [SerializeField, Range(0f, 1f)] private float _liveliness = 0.5f;
        [SerializeField, Min(0.1f)] private float _blendWidth = 2f;
        [SerializeField] private int _priority;
        [SerializeField] private bool _safeRoom;
        [Tooltip("Shielded MEG chamber (STORY_BIBLE 3.3): world nearly silent, body sounds and tinnitus forward.")]
        [SerializeField] private bool _quietRoom;

        private Collider _collider;

        public static IReadOnlyList<AudioZoneVolume> ActiveVolumes => Active;
        public string ReverbPreset => _reverbPreset;
        public string BedOverride => _bedOverride;
        public float HumPresence => _humPresence;
        public float Liveliness => _liveliness;
        public float BlendWidth => _blendWidth;
        public int Priority => _priority;
        public bool IsSafeRoom => _safeRoom || _quietRoom;
        public bool IsQuietRoom => _quietRoom;

        /// <summary>Signed penetration depth of a point (positive inside), approximated with the collider bounds.</summary>
        public float Penetration(Vector3 point)
        {
            var bounds = _collider.bounds;
            Vector3 closest = bounds.ClosestPoint(point);
            if (closest != point) return -Vector3.Distance(closest, point);
            Vector3 d = Vector3.Min(point - bounds.min, bounds.max - point);
            return Mathf.Min(d.x, Mathf.Min(d.y, d.z));
        }

        private void Awake()
        {
            _collider = GetComponent<Collider>();
            _collider.isTrigger = true;
        }

        private void OnEnable() => Active.Add(this);

        private void OnDisable() => Active.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Active.Clear();

        private void OnValidate()
        {
            if (!ReverbPresetLibrary.TryGet(_reverbPreset, out _)) Debug.LogWarning("[Audio] Unknown reverb preset '" + _reverbPreset + "' on " + name, this);
        }
    }
}
