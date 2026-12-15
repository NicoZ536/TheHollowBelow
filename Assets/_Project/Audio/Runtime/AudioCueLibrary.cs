using System.Collections.Generic;
using UnityEngine;

namespace HollowBelow.Audio
{
    /// <summary>
    /// All cue definitions of the game. Loaded at boot from Resources/HollowBelow/AudioCueLibrary
    /// (created by the editor menu Hollow Below/Audio/Import Cue Manifest).
    /// </summary>
    [CreateAssetMenu(menuName = "Hollow Below/Audio/Cue Library", fileName = "AudioCueLibrary")]
    public sealed class AudioCueLibrary : ScriptableObject
    {
        public const string ResourcePath = "HollowBelow/AudioCueLibrary";

        [SerializeField] private List<AudioCueDefinition> _cues = new List<AudioCueDefinition>();

        private Dictionary<string, AudioCueDefinition> _byId;

        public IReadOnlyList<AudioCueDefinition> Cues => _cues;

        public bool TryGet(string cueId, out AudioCueDefinition definition)
        {
            if (_byId == null) Build();
            if (cueId == null)
            {
                definition = null;
                return false;
            }
            return _byId.TryGetValue(cueId, out definition);
        }

        /// <summary>Editor import: replace the cue list.</summary>
        public void SetCues(List<AudioCueDefinition> cues)
        {
            _cues = cues ?? new List<AudioCueDefinition>();
            _byId = null;
        }

        private void Build()
        {
            _byId = new Dictionary<string, AudioCueDefinition>(_cues.Count);
            for (int i = 0; i < _cues.Count; i++)
            {
                var cue = _cues[i];
                if (cue == null || string.IsNullOrEmpty(cue.Id)) continue;
                if (_byId.ContainsKey(cue.Id))
                {
                    Debug.LogWarning("[Audio] Duplicate cue id in library: " + cue.Id, this);
                    continue;
                }
                _byId.Add(cue.Id, cue);
            }
        }

        private void OnValidate() => _byId = null;
    }
}
