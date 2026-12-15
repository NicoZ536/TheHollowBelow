using System;
using HollowBelow.Contracts.World;
using HollowBelow.Core.Engine;
using UnityEngine;

namespace HollowBelow.World.Streaming
{
    /// <summary>
    /// Root object of every zone scene ("Z3_Clinical" or greybox "GB_Z3_Clinical"). Identifies the zone and switches expensive content
    /// (realtime lights, particle systems, ambient emitters, reflection probes with realtime updates) off while the zone is
    /// only preloaded as a neighbour (<see cref="ZoneState.Loaded"/>) and on when it becomes <see cref="ZoneState.Active"/>.
    /// Static geometry stays visible so that open doors into neighbour zones never show holes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ZoneSceneRoot : MonoBehaviour
    {
        [SerializeField, Tooltip("Zone id from FacilityLayout.json, e.g. zone.z3_clinical")]
        private string _zoneId = string.Empty;

        [SerializeField, Tooltip("Objects enabled only while the player is in this zone (realtime lights, VFX, emitters).")]
        private GameObject[] _activeZoneOnly = Array.Empty<GameObject>();

        private IDisposable _subscription;

        public string ZoneId => _zoneId;

        private void OnEnable()
        {
            if (!Game.IsReady)
            {
                // Scene opened directly in the editor without bootstrap: show everything.
                SetActiveContent(true);
                return;
            }

            _subscription = Game.Events.Subscribe<ZoneStateChanged>(OnZoneStateChanged);
            bool active = Game.Services.TryResolve(out ILevelStreamingService streaming) && streaming.GetZoneState(_zoneId) == ZoneState.Active;
            SetActiveContent(active);
        }

        private void OnDisable()
        {
            _subscription?.Dispose();
            _subscription = null;
        }

        private void OnZoneStateChanged(ZoneStateChanged evt)
        {
            if (string.Equals(evt.ZoneId, _zoneId, StringComparison.Ordinal))
            {
                SetActiveContent(evt.State == ZoneState.Active);
            }
        }

        private void SetActiveContent(bool active)
        {
            for (int i = 0; i < _activeZoneOnly.Length; i++)
            {
                if (_activeZoneOnly[i] != null && _activeZoneOnly[i].activeSelf != active)
                {
                    _activeZoneOnly[i].SetActive(active);
                }
            }
        }

#if UNITY_EDITOR
        /// <summary>Editor/blockout generator setup.</summary>
        public void EditorConfigure(string zoneId, GameObject[] activeZoneOnly)
        {
            _zoneId = zoneId ?? string.Empty;
            _activeZoneOnly = activeZoneOnly ?? Array.Empty<GameObject>();
        }
#endif
    }
}
