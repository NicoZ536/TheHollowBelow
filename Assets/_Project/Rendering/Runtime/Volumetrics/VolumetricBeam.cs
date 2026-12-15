using HollowBelow.Rendering.Domain;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Cheap "volumetric-looking" light shaft for spot lights: a procedurally generated open
    /// cone rendered with HollowBelow/VolumetricBeam (additive, soft depth intersection,
    /// view-angle and distance falloff, drifting dust). Works on every profile, including those
    /// with the raymarched fog switched off.
    ///
    /// For a first-person flashlight with volumetric fog active, the fog already renders the
    /// beam correctly from inside; <see cref="hideWhenFogActive"/> then hides the mesh.
    /// </summary>
    [RequireComponent(typeof(Light))]
    [DisallowMultipleComponent]
    public sealed class VolumetricBeam : MonoBehaviour
    {
        const int Segments = 24;
        static Mesh s_ConeMesh;

        /// <summary>Default beam material from the RenderingConfig (set by QualityService; included in builds).</summary>
        internal static Material DefaultMaterial;

        public Material beamMaterial;
        [Range(0.05f, 1f)] public float lengthFraction = 0.6f;
        [Range(0f, 5f)] public float intensity = 0.6f;
        public bool hideWhenFogActive = true;

        Light m_Light;
        VolumetricLight m_Volumetric;
        GameObject m_BeamObject;
        MeshRenderer m_Renderer;
        MaterialPropertyBlock m_Props;
        static readonly int s_Color = Shader.PropertyToID("_BeamColor");
        static readonly int s_Params = Shader.PropertyToID("_BeamParams");

        void OnEnable()
        {
            m_Light = GetComponent<Light>();
            m_Volumetric = GetComponent<VolumetricLight>();
            if (m_Light.type != LightType.Spot)
            {
                Debug.LogWarning("[HollowBelow.Rendering] VolumetricBeam requires a spot light: " + name, this);
                enabled = false;
                return;
            }
            if (beamMaterial == null)
                beamMaterial = DefaultMaterial;
            if (beamMaterial == null)
            {
                var shader = Shader.Find("HollowBelow/VolumetricBeam");
                if (shader == null) { enabled = false; return; }
                beamMaterial = new Material(shader) { hideFlags = HideFlags.DontSave };
            }
            if (m_BeamObject == null)
            {
                m_BeamObject = new GameObject("Volumetric Beam") { hideFlags = HideFlags.DontSave | HideFlags.NotEditable };
                m_BeamObject.transform.SetParent(transform, false);
                m_BeamObject.AddComponent<MeshFilter>().sharedMesh = GetConeMesh();
                m_Renderer = m_BeamObject.AddComponent<MeshRenderer>();
                m_Renderer.sharedMaterial = beamMaterial;
                m_Renderer.shadowCastingMode = ShadowCastingMode.Off;
                m_Renderer.receiveShadows = false;
                m_Renderer.lightProbeUsage = LightProbeUsage.Off;
                m_Renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                m_Renderer.allowOcclusionWhenDynamic = false;
            }
            m_BeamObject.SetActive(true);
            m_Props = m_Props ?? new MaterialPropertyBlock();
        }

        void OnDisable()
        {
            if (m_BeamObject != null) m_BeamObject.SetActive(false);
        }

        void OnDestroy()
        {
            if (m_BeamObject != null) Destroy(m_BeamObject);
        }

        void LateUpdate()
        {
            bool fogActive = RenderingQualityState.Current.volumetrics != EffectQuality.Off && m_Volumetric != null && m_Volumetric.isActiveAndEnabled;
            bool show = m_Light.isActiveAndEnabled && m_Light.intensity > 0f && !(hideWhenFogActive && fogActive);
            if (m_Renderer.enabled != show) m_Renderer.enabled = show;
            if (!show) return;

            float length = m_Light.range * lengthFraction;
            float radius = Mathf.Tan(Mathf.Deg2Rad * m_Light.spotAngle * 0.5f) * length;
            m_BeamObject.transform.localScale = new Vector3(radius, radius, length);

            Color c = m_Light.color.linear * (m_Light.intensity * intensity);
            if (m_Light.useColorTemperature) c *= Mathf.CorrelatedColorTemperatureToRGB(m_Light.colorTemperature);
            m_Props.SetColor(s_Color, c);
            m_Props.SetVector(s_Params, new Vector4(length, 0f, 0f, 0f));
            m_Renderer.SetPropertyBlock(m_Props);
        }

        /// <summary>Unit open cone: apex at origin, base circle of radius 1 at z = 1. uv.y = axial distance 0..1.</summary>
        static Mesh GetConeMesh()
        {
            if (s_ConeMesh != null) return s_ConeMesh;
            var vertices = new Vector3[(Segments + 1) * 2];
            var normals = new Vector3[vertices.Length];
            var uvs = new Vector2[vertices.Length];
            var indices = new int[Segments * 6];
            for (int i = 0; i <= Segments; i++)
            {
                float a = i / (float)Segments * Mathf.PI * 2f;
                var ring = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 1f);
                var normal = new Vector3(Mathf.Cos(a), Mathf.Sin(a), -1f).normalized;
                vertices[i * 2] = Vector3.zero;
                vertices[i * 2 + 1] = ring;
                normals[i * 2] = normal;
                normals[i * 2 + 1] = normal;
                uvs[i * 2] = new Vector2(i / (float)Segments, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)Segments, 1f);
            }
            for (int i = 0; i < Segments; i++)
            {
                int k = i * 6, v = i * 2;
                indices[k] = v; indices[k + 1] = v + 1; indices[k + 2] = v + 3;
                indices[k + 3] = v; indices[k + 4] = v + 3; indices[k + 5] = v + 2;
            }
            s_ConeMesh = new Mesh { name = "HB Volumetric Beam Cone", hideFlags = HideFlags.DontSave };
            s_ConeMesh.vertices = vertices;
            s_ConeMesh.normals = normals;
            s_ConeMesh.uv = uvs;
            s_ConeMesh.triangles = indices;
            s_ConeMesh.bounds = new Bounds(new Vector3(0, 0, 0.5f), new Vector3(2f, 2f, 1f));
            return s_ConeMesh;
        }
    }
}
