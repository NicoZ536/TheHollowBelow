using HollowBelow.Contracts.World;
using HollowBelow.Core.Engine;
using UnityEngine;

namespace HollowBelow.World.Spawning
{
    /// <summary>
    /// Placed in zone scenes for every "spawn.*" id of the facility layout (player start, checkpoints, enemy markers).
    /// Forward (blue axis) is the facing direction. Registers itself while enabled.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SpawnPoint : MonoBehaviour
    {
        [SerializeField, Tooltip("Spawn id from FacilityLayout.json, e.g. spawn.z3_watcher_observation")]
        private string _spawnId = string.Empty;

        private SpawnPointRegistry _registry;

        public string SpawnId => _spawnId;

        private void OnEnable()
        {
            if (Game.IsReady && Game.Services.TryResolve(out ISpawnPointRegistry registry))
            {
                _registry = registry as SpawnPointRegistry;
                _registry?.Register(_spawnId, transform);
            }
        }

        private void OnDisable()
        {
            _registry?.Unregister(_spawnId, transform);
            _registry = null;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = _spawnId.Contains("enemy") ? new Color(0.9f, 0.2f, 0.2f) : new Color(0.2f, 0.8f, 0.3f);
            Vector3 p = transform.position;
            Gizmos.DrawWireCube(p + Vector3.up * 0.9f, new Vector3(0.6f, 1.8f, 0.6f));
            Gizmos.DrawLine(p + Vector3.up * 1.5f, p + Vector3.up * 1.5f + transform.forward * 0.8f);
        }

#if UNITY_EDITOR
        public void EditorConfigure(string spawnId) => _spawnId = spawnId ?? string.Empty;
#endif
    }
}
