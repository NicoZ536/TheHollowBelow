using UnityEngine;

namespace HollowBelow.World.Enemies
{
    /// <summary>
    /// Editor visualisation of a patrol route ("route.*") in a zone scene. The route data used at runtime comes from
    /// FacilityLayout.json via <see cref="EnemySpawnMarkerService"/>; this component only draws it (no runtime cost).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PatrolRouteMarker : MonoBehaviour
    {
        [SerializeField] private string _routeId = string.Empty;
        [SerializeField] private bool _loop;
        [SerializeField] private Vector3[] _points = new Vector3[0];

        public string RouteId => _routeId;

        private void OnDrawGizmos()
        {
            if (_points == null || _points.Length < 2)
            {
                return;
            }

            Gizmos.color = new Color(1f, 0.3f, 0.2f, 0.9f);
            Vector3 lift = Vector3.up * 0.1f;
            for (int i = 0; i < _points.Length - 1; i++)
            {
                Gizmos.DrawLine(_points[i] + lift, _points[i + 1] + lift);
            }

            if (_loop)
            {
                Gizmos.DrawLine(_points[_points.Length - 1] + lift, _points[0] + lift);
            }

            for (int i = 0; i < _points.Length; i++)
            {
                Gizmos.DrawWireCube(_points[i] + lift, new Vector3(0.3f, 0.2f, 0.3f));
            }
        }

#if UNITY_EDITOR
        public void EditorConfigure(string routeId, bool loop, Vector3[] points)
        {
            _routeId = routeId ?? string.Empty;
            _loop = loop;
            _points = points ?? new Vector3[0];
        }
#endif
    }
}
