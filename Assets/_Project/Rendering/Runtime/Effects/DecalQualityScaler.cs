using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Scales a <see cref="DecalProjector"/>'s draw distance with the profile (<c>decalDistanceScale</c>). Part of decal
    /// prefabs; registers itself (no scene search) and always derives from the authored distance, so repeated profile
    /// changes never compound.
    /// </summary>
    [RequireComponent(typeof(DecalProjector))]
    [DisallowMultipleComponent]
    public sealed class DecalQualityScaler : MonoBehaviour
    {
        static readonly List<DecalQualityScaler> s_All = new List<DecalQualityScaler>(128);
        static float s_Scale = 1f;

        DecalProjector m_Projector;
        float m_AuthoredDistance = -1f;

        public static void ApplyAll(float scale)
        {
            s_Scale = scale;
            for (int i = 0; i < s_All.Count; i++) s_All[i].Apply();
        }

        void Awake()
        {
            m_Projector = GetComponent<DecalProjector>();
            m_AuthoredDistance = m_Projector.drawDistance;
        }

        void OnEnable()
        {
            s_All.Add(this);
            Apply();
        }

        void OnDisable()
        {
            s_All.Remove(this);
            if (m_Projector != null && m_AuthoredDistance >= 0f) m_Projector.drawDistance = m_AuthoredDistance;
        }

        void Apply()
        {
            if (m_Projector != null && m_AuthoredDistance >= 0f) m_Projector.drawDistance = m_AuthoredDistance * s_Scale;
        }
    }
}
