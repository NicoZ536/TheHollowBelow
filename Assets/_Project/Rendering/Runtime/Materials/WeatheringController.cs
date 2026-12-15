using HollowBelow.Rendering.Domain;
using UnityEngine;

namespace HollowBelow.Rendering
{
    /// <summary>
    /// Global weathering state for every HollowBelow/WeatheredLit material: wetness (e.g. a flooded level or a burst
    /// pipe), water line and damp band, puddle coverage, dirt and streak multipliers. One per zone scene (world-environment
    /// places it; public component, docs/systems/rendering.md). Without one, neutral defaults are published.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class WeatheringController : MonoBehaviour
    {
        static readonly int s_Global = Shader.PropertyToID("_HB_WeatheringGlobal");
        static readonly int s_Global2 = Shader.PropertyToID("_HB_WeatheringGlobal2");
        static readonly int s_Noise = Shader.PropertyToID("_HB_WeatheringNoise");
        static Texture2D s_FallbackNoise;
        static Texture2D s_DefaultNoise;
        static WeatheringController s_Active;

        [Range(0f, 1f)] public float globalWetness = 0.15f;
        [Tooltip("World height of standing water / the wettest level of the area.")]
        public float waterLineHeight = 0f;
        [Tooltip("Height above the water line over which rising damp fades out (m).")]
        [Min(0.01f)] public float dampBandHeight = 0.6f;
        [Range(0f, 1f)] public float puddleCoverage = 0.35f;
        [Range(0f, 2f)] public float dirtMultiplier = 1f;
        [Range(0f, 2f)] public float streakMultiplier = 1f;
        [Tooltip("Optional tileable noise (R). A procedural fallback is used if empty.")]
        public Texture2D noiseTexture;

        void OnEnable()
        {
            s_Active = this;
            Publish();
        }

        void OnDisable()
        {
            if (s_Active != this) return;
            s_Active = null;
            PublishDefaults();
        }

        void OnValidate()
        {
            if (isActiveAndEnabled) Publish();
        }

        /// <summary>Re-publishes the global shader state (call after changing fields from code).</summary>
        public void Publish()
        {
            var current = RenderingQualityState.Current;
            bool detail = current == null || current.textureMipmapLimit == 0;
            PublishGlobals(globalWetness, waterLineHeight, dampBandHeight, puddleCoverage, dirtMultiplier, streakMultiplier, detail,
                noiseTexture != null ? noiseTexture : ConfigNoise());
        }

        /// <summary>
        /// Neutral defaults so WeatheredLit materials render correctly in levels without a controller. Called by
        /// <see cref="QualityService"/> at start-up and when the active controller is disabled.
        /// </summary>
        public static void PublishDefaults()
        {
            if (s_Active != null)
            {
                s_Active.Publish();
                return;
            }
            PublishGlobals(0.1f, -1000f, 0.5f, 0.25f, 1f, 1f, true, ConfigNoise());
        }

        /// <summary>Noise texture from the RenderingConfig (set by <see cref="QualityService"/>).</summary>
        public static void SetDefaultNoise(Texture2D noise) => s_DefaultNoise = noise;

        static Texture2D ConfigNoise() => s_DefaultNoise != null ? s_DefaultNoise : FallbackNoise();

        static void PublishGlobals(float wetness, float waterLine, float dampBand, float puddles, float dirt, float streaks, bool detail, Texture noise)
        {
            Shader.SetGlobalVector(s_Global, new Vector4(wetness, dirt, waterLine, dampBand));
            Shader.SetGlobalVector(s_Global2, new Vector4(puddles, streaks, detail ? 1f : 0f, 1f));
            Shader.SetGlobalTexture(s_Noise, noise);
        }

        /// <summary>Deterministic tileable value-noise texture (256², R8, mipmapped).</summary>
        public static Texture2D FallbackNoise()
        {
            if (s_FallbackNoise != null) return s_FallbackNoise;
            const int size = 256;
            var tex = new Texture2D(size, size, TextureFormat.R8, true, true)
            {
                name = "HB Weathering Noise (procedural)",
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 4,
                hideFlags = HideFlags.DontSave,
            };
            var pixels = new byte[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float v = 0f, amp = 0.5f, norm = 0f;
                for (int octave = 0; octave < 5; octave++)
                {
                    int period = 8 << octave;
                    v += amp * TileableValueNoise(x * period / (float)size, y * period / (float)size, period, octave);
                    norm += amp;
                    amp *= 0.5f;
                }
                pixels[y * size + x] = (byte)Mathf.Clamp(Mathf.RoundToInt(v / norm * 255f), 0, 255);
            }
            tex.SetPixelData(pixels, 0);
            tex.Apply(true, true);
            s_FallbackNoise = tex;
            return tex;
        }

        static float TileableValueNoise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(x0 % period, y0 % period, seed);
            float b = Hash((x0 + 1) % period, y0 % period, seed);
            float c = Hash(x0 % period, (y0 + 1) % period, seed);
            float d = Hash((x0 + 1) % period, (y0 + 1) % period, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }
    }

    /// <summary>Keyword maintenance for HollowBelow/WeatheredLit materials created from code or edited in the inspector.</summary>
    public static class WeatheredLitMaterial
    {
        public const string ShaderName = "HollowBelow/WeatheredLit";

        public static void UpdateKeywords(Material m)
        {
            if (m == null) return;
            SetKeyword(m, "_NORMALMAP", m.HasProperty("_BumpMap") && m.GetTexture("_BumpMap") != null);
            SetKeyword(m, "_MASKMAP", m.HasProperty("_MaskMap") && m.GetTexture("_MaskMap") != null);
            bool emission = m.HasProperty("_EmissionColor") && m.GetColor("_EmissionColor").maxColorComponent > 0.0001f;
            SetKeyword(m, "_EMISSION", emission);
            m.globalIlluminationFlags = emission ? MaterialGlobalIlluminationFlags.BakedEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack;
            bool clip = m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") > 0.5f;
            SetKeyword(m, "_ALPHATEST_ON", clip);
            m.renderQueue = clip ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : (int)UnityEngine.Rendering.RenderQueue.Geometry;
            SetKeyword(m, "_RECEIVE_SHADOWS_OFF", m.HasProperty("_ReceiveShadows") && m.GetFloat("_ReceiveShadows") < 0.5f);
        }

        static void SetKeyword(Material m, string keyword, bool on)
        {
            if (on) m.EnableKeyword(keyword);
            else m.DisableKeyword(keyword);
        }
    }
}
