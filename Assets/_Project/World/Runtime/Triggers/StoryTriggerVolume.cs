using System;
using HollowBelow.Contracts.Ids;
using HollowBelow.Contracts.Player;
using HollowBelow.Contracts.Story;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Engine;
using UnityEngine;

namespace HollowBelow.World.Triggers
{
    /// <summary>
    /// Trigger volume for story beats, scares and tension cues ("trigger.*" ids of the facility layout).
    /// Publishes <see cref="StoryTriggerActivated"/> when the player enters; story-audio maps the id to its event,
    /// world reactions (<see cref="Lighting.TriggeredLightReaction"/>) react to the same id.
    /// Needs a trigger collider on the same GameObject (layer GameLayers.Trigger, set in Awake; collision matrix: Player and Enemy only).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    [DisallowMultipleComponent]
    public sealed class StoryTriggerVolume : MonoBehaviour
    {
        [SerializeField, Tooltip("Trigger id from FacilityLayout.json, e.g. trigger.l1_canteen_listener")]
        private string _triggerId = string.Empty;

        [SerializeField, Tooltip("Fire only once. Persistent triggers remember this across save/load (save section world.triggers).")]
        private bool _once = true;

        [SerializeField, Tooltip("Store the 'fired' state in the save game.")]
        private bool _persistent = true;

        [SerializeField, Tooltip("All of these story flags must be set (e.g. only after the power is back).")]
        private string[] _requiredFlags = Array.Empty<string>();

        [SerializeField, Tooltip("None of these story flags may be set.")]
        private string[] _blockingFlags = Array.Empty<string>();

        [SerializeField, Tooltip("Seconds the player must stay inside before the trigger fires (0 = immediately).")]
        private float _dwellSeconds;

        private IPlayerLocator _player;
        private IStoryState _story;
        private TriggerMemory _memory;
        private bool _firedThisSession;
        private float _insideSince = -1f;

        public string TriggerId => _triggerId;

        private void Awake()
        {
            gameObject.layer = GameLayers.Trigger;
            Collider volume = GetComponent<Collider>();
            if (!volume.isTrigger)
            {
                Log.Warning(WorldLog.Channel, name + ": StoryTriggerVolume collider was not a trigger; fixed at runtime.");
                volume.isTrigger = true;
            }
        }

        private void OnEnable()
        {
            if (Game.IsReady)
            {
                Game.Services.TryResolve(out _player);
                Game.Services.TryResolve(out _story);
                Game.Services.TryResolve(out _memory);
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!IsPlayer(other))
            {
                return;
            }

            _insideSince = Time.time;
            if (_dwellSeconds <= 0f)
            {
                TryFire();
            }
        }

        private void OnTriggerStay(Collider other)
        {
            if (_dwellSeconds > 0f && _insideSince >= 0f && Time.time - _insideSince >= _dwellSeconds && IsPlayer(other))
            {
                TryFire();
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (IsPlayer(other))
            {
                _insideSince = -1f;
            }
        }

        private bool IsPlayer(Collider other)
        {
            Transform root = _player != null ? _player.PlayerRoot : null;
            return root != null && other.transform.IsChildOf(root);
        }

        private void TryFire()
        {
            if (_once && (_firedThisSession || (_persistent && _memory != null && _memory.HasFired(_triggerId))))
            {
                return;
            }

            if (_story != null)
            {
                for (int i = 0; i < _requiredFlags.Length; i++)
                {
                    if (!_story.GetFlag(_requiredFlags[i]))
                    {
                        return;
                    }
                }

                for (int i = 0; i < _blockingFlags.Length; i++)
                {
                    if (_story.GetFlag(_blockingFlags[i]))
                    {
                        return;
                    }
                }
            }

            _firedThisSession = true;
            _insideSince = -1f;
            if (_once && _persistent)
            {
                _memory?.MarkFired(_triggerId);
            }

            Log.Debug(WorldLog.Channel, "Trigger " + _triggerId);
            Game.Events.Publish(new StoryTriggerActivated(_triggerId));
        }

        private void OnDrawGizmos()
        {
            Collider volume = GetComponent<Collider>();
            if (volume == null)
            {
                return;
            }

            Gizmos.color = new Color(1f, 0.55f, 0f, 0.25f);
            Bounds bounds = volume.bounds;
            Gizmos.DrawCube(bounds.center, bounds.size);
        }

#if UNITY_EDITOR
        public void EditorConfigure(string triggerId) => _triggerId = triggerId ?? string.Empty;
#endif
    }
}
