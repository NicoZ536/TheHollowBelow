using HollowBelow.Contracts.Flow;
using HollowBelow.Contracts.Ids;
using HollowBelow.Contracts.Player;
using HollowBelow.Core.Engine;
using UnityEngine;

namespace HollowBelow.World.Triggers
{
    /// <summary>
    /// Checkpoint trigger ("checkpoint.*" from FacilityLayout.json). Publishes <see cref="CheckpointReached"/> when the player
    /// enters; the gameplay-ai CheckpointService decides whether saving is safe (ADR-022). Re-arms when the player leaves.
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [DisallowMultipleComponent]
    public sealed class CheckpointVolume : MonoBehaviour
    {
        [SerializeField, Tooltip("e.g. checkpoint.z3_airlock")] private string _checkpointId = string.Empty;
        [SerializeField, Tooltip("Chapter starts and positions right before chases.")] private bool _forceSave;

        private IPlayerLocator _player;
        private bool _inside;

        public string CheckpointId => _checkpointId;

        private void Awake()
        {
            gameObject.layer = GameLayers.Trigger;
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnEnable()
        {
            if (Game.IsReady)
            {
                Game.Services.TryResolve(out _player);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_inside || !IsPlayer(other) || !Game.IsReady)
            {
                return;
            }

            _inside = true;
            Game.Events.Publish(new CheckpointReached(_checkpointId, _forceSave));
        }

        private void OnTriggerExit(Collider other)
        {
            if (IsPlayer(other))
            {
                _inside = false;
            }
        }

        private bool IsPlayer(Collider other)
        {
            Transform root = _player != null ? _player.PlayerRoot : null;
            return root != null && other.transform.IsChildOf(root);
        }

#if UNITY_EDITOR
        public void EditorConfigure(string checkpointId, bool forceSave)
        {
            _checkpointId = checkpointId ?? string.Empty;
            _forceSave = forceSave;
        }
#endif
    }
}
