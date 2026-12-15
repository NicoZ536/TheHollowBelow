using HollowBelow.Audio.Domain;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// A playable audio cue: Stable ID, clip variations and playback settings (docs/systems/audio.md §3.2).
    /// Created/updated from Content/audio_cues.tsv by the editor importer (Hollow Below/Audio/Import Cue Manifest).
    /// </summary>
    [CreateAssetMenu(menuName = "Hollow Below/Audio/Cue Definition", fileName = "SO_Cue_New")]
    public sealed class AudioCueDefinition : ScriptableObject
    {
        [SerializeField] private string _id = string.Empty;
        [SerializeField] private MixerGroup _group = MixerGroup.SfxWorld;
        [SerializeField] private AudioClip[] _clips = new AudioClip[0];
        [SerializeField] private SelectionMode _selection = SelectionMode.RandomNoRepeat;
        [SerializeField, Range(0, 8)] private int _noRepeatDepth = 1;
        [SerializeField, Range(-60f, 0f)] private float _volumeDb;
        [SerializeField, Range(0f, 12f)] private float _volumeRandomDb = 1.5f;
        [SerializeField, Range(-24f, 24f)] private float _pitchSemitones;
        [SerializeField, Range(0f, 12f)] private float _pitchRandomSemitones = 0.5f;
        [SerializeField] private SpatialMode _spatial = SpatialMode.ThreeD;
        [SerializeField] private AttenuationCurve _curve = AttenuationCurve.InverseSquare;
        [SerializeField, Min(0.01f)] private float _minDistance = 1f;
        [SerializeField, Min(0.02f)] private float _maxDistance = 25f;
        [SerializeField] private bool _occludable = true;
        [SerializeField, Range(0f, 1f)] private float _occlusionStrength = 1f;
        [SerializeField, Range(0f, 360f)] private float _spread = 30f;
        [SerializeField] private bool _loop;
        [SerializeField, Range(0, 255)] private int _priority = 128;
        [SerializeField, Min(0f)] private float _cooldownSeconds;
        [SerializeField, Range(1, 16)] private int _maxInstances = 4;
        [SerializeField] private StealPolicy _steal = StealPolicy.StealOldest;
        [Tooltip("Localization key of the sound caption (cap.*), empty = no caption.")]
        [SerializeField] private string _captionKey = string.Empty;

        private AudioCueSpec _spec;

        public string Id => _id;
        public MixerGroup Group => _group;
        public AudioClip[] Clips => _clips;
        public float Spread => _spread;
        public string CaptionKey => _captionKey;

        /// <summary>Engine-free settings (cached; rebuilt in OnValidate).</summary>
        public AudioCueSpec Spec => _spec ?? (_spec = BuildSpec());

        /// <summary>Editor import: overwrite settings from a manifest row.</summary>
        public void ApplyManifest(CueManifestEntry entry, AudioClip[] clips)
        {
            var spec = entry.ToSpec();
            _id = entry.Id;
            _group = entry.Group;
            _selection = spec.Selection;
            _volumeDb = spec.VolumeDb;
            _spatial = spec.Spatial;
            _minDistance = spec.MinDistance;
            _maxDistance = spec.MaxDistance;
            _occludable = spec.Occludable;
            _loop = spec.Loop;
            _priority = spec.Priority;
            _maxInstances = spec.MaxInstances;
            if (spec.Loop) _volumeRandomDb = 0f;
            if (spec.Loop || entry.Group == MixerGroup.Music || entry.Group == MixerGroup.Voice) _pitchRandomSemitones = 0f;
            if (clips != null) _clips = clips;
            _spec = null;
        }

        private AudioCueSpec BuildSpec()
        {
            return new AudioCueSpec
            {
                Id = _id,
                Category = CueManifestEntry.CategoryFor(_group, _id ?? string.Empty),
                Selection = _selection,
                NoRepeatDepth = _noRepeatDepth,
                VolumeDb = _volumeDb,
                VolumeRandomDb = _volumeRandomDb,
                PitchSemitones = _pitchSemitones,
                PitchRandomSemitones = _pitchRandomSemitones,
                Spatial = _spatial,
                Curve = _curve,
                MinDistance = _minDistance,
                MaxDistance = _maxDistance,
                Occludable = _occludable,
                OcclusionStrength = _occlusionStrength,
                Loop = _loop,
                Priority = _priority,
                CooldownSeconds = _cooldownSeconds,
                MaxInstances = _maxInstances,
                Steal = _steal,
                CaptionKey = _captionKey ?? string.Empty
            };
        }

        private void OnValidate()
        {
            _spec = null;
            string problem = Spec.Validate();
            if (problem != null) Debug.LogWarning("[Audio] " + name + ": " + problem, this);
        }
    }
}
