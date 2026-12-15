using UnityEngine;

namespace HollowBelow.World.Streaming
{
    /// <summary>
    /// Identifies the root object of a room inside a zone scene (one per "room.*" id). Used by tools (layout ↔ scene
    /// consistency check, debug overlay) and by rendering-performance to attach the room's local fog/post volume.
    /// Carries no runtime logic.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RoomMarker : MonoBehaviour
    {
        [SerializeField] private string _roomId = string.Empty;
        [SerializeField] private string _lightingProfileId = string.Empty;

        [SerializeField, Tooltip("Exponential fog density from the lighting profile (for the room's local volume).")]
        private float _fogDensity;

        [SerializeField, Tooltip("True while this room is still greybox geometry generated from FacilityLayout.json.")]
        private bool _isBlockout = true;

        public string RoomId => _roomId;

        public string LightingProfileId => _lightingProfileId;

        public float FogDensity => _fogDensity;

        public bool IsBlockout => _isBlockout;

#if UNITY_EDITOR
        public void EditorConfigure(string roomId, string lightingProfileId, float fogDensity, bool isBlockout)
        {
            _roomId = roomId ?? string.Empty;
            _lightingProfileId = lightingProfileId ?? string.Empty;
            _fogDensity = fogDensity;
            _isBlockout = isBlockout;
        }
#endif
    }
}
