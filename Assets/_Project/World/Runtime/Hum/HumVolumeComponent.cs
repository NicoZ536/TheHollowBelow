using HollowBelow.Core.Engine;
using HollowBelow.World.Domain;
using UnityEngine;

namespace HollowBelow.World.Hum
{
    /// <summary>
    /// Scene-placed Hum volume in addition to the layout rooms: transducer arrays with higher presence, extra shielded
    /// booths (Quiet Room), or a local dead spot. Axis-aligned box from the transform position and <see cref="_size"/>
    /// (rotation ignored). Placement rules: docs/systems/world.md §5a.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HumVolumeComponent : MonoBehaviour
    {
        [SerializeField, Tooltip("Unique id, e.g. hum.z4_array_wall")] private string _volumeId = string.Empty;
        [SerializeField] private Vector3 _size = new Vector3(4f, 3f, 4f);
        [SerializeField, Range(0f, 1f)] private float _presence = 1f;
        [SerializeField, Min(0f)] private float _falloffMeters = HumField.DefaultFalloffMeters;
        [SerializeField, Tooltip("Shielded: presence is 0 inside, overriding every other volume.")] private bool _isQuietRoom;

        private HumFieldService _service;

        private void OnEnable()
        {
            if (!Game.IsReady || !Game.Services.TryResolve(out _service) || string.IsNullOrEmpty(_volumeId))
            {
                return;
            }

            Vector3 c = transform.position;
            Vector3 h = _size * 0.5f;
            _service.AddVolume(new HumVolume(_volumeId, c.x - h.x, c.y - h.y, c.z - h.z, c.x + h.x, c.y + h.y, c.z + h.z,
                _isQuietRoom ? 0f : _presence, _falloffMeters, _isQuietRoom));
        }

        private void OnDisable()
        {
            _service?.RemoveVolume(_volumeId);
            _service = null;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = _isQuietRoom ? new Color(0.3f, 0.9f, 0.5f, 0.6f) : new Color(0.4f, 0.9f, 0.9f, 0.25f + 0.5f * _presence);
            Gizmos.DrawWireCube(transform.position, _size);
        }
    }
}
