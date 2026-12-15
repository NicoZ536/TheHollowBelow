using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HollowBelow.Rendering.Calibration
{
    /// <summary>
    /// Procedurally generated, deterministic textures, materials and meshes for the benchmark
    /// scene. Nothing is loaded from disk, so the test is identical on every machine and does
    /// not depend on the state of the art pipeline.
    /// </summary>
    public sealed class BenchmarkAssets : System.IDisposable
    {
        const int TextureSize = 512;
        readonly List<Object> m_Owned = new List<Object>();
        readonly System.Random m_Random;

        public Material Concrete { get; private set; }
        public Material Metal { get; private set; }
        public Material Wood { get; private set; }
        public Material Tiles { get; private set; }
        public Material Emissive { get; private set; }
        public Material Glass { get; private set; }
        public Material Creature { get; private set; }
        public Material Dust { get; private set; }
        public Material Steam { get; private set; }
        public Material Sparks { get; private set; }
        public Mesh Cube { get; private set; }
        public Mesh Cylinder { get; private set; }

        /// <summary>True when the project shader HollowBelow/WeatheredLit was found (otherwise URP/Lit is used).</summary>
        public bool UsesWeatheredLit { get; private set; }

        /// <param name="forceUrpLit">Use URP/Lit even when WeatheredLit exists (R-02: WeatheredLit has no GBuffer pass yet,
        /// so a Forward+/Deferred+ comparison must use a shader both paths can draw).</param>
        public BenchmarkAssets(int seed, bool forceUrpLit = false)
        {
            m_Random = new System.Random(seed);
            Cube = Own(BuildCube());
            Cylinder = Own(BuildCylinder(16));

            var lit = forceUrpLit ? null : Shader.Find(WeatheredLitMaterial.ShaderName);
            UsesWeatheredLit = lit != null;
            if (lit == null) lit = Shader.Find("Universal Render Pipeline/Lit");

            Concrete = Surface(lit, "Concrete", new Color(0.55f, 0.53f, 0.5f), 0f, 0.35f, 0.9f, 1.0f, 0.6f, 0.0f);
            Metal = Surface(lit, "Metal", new Color(0.56f, 0.57f, 0.58f), 1f, 0.55f, 0.5f, 0.8f, 0.4f, 0.7f);
            Wood = Surface(lit, "Wood", new Color(0.42f, 0.3f, 0.2f), 0f, 0.3f, 0.7f, 0.6f, 0.5f, 0.0f);
            Tiles = Surface(lit, "Tiles", new Color(0.7f, 0.72f, 0.7f), 0f, 0.7f, 0.3f, 0.9f, 0.8f, 0.0f);
            Creature = Surface(lit, "Creature", new Color(0.32f, 0.26f, 0.24f), 0f, 0.55f, 1.2f, 0.2f, 0.2f, 0.0f);
            Emissive = Surface(lit, "Emissive", new Color(0.1f, 0.1f, 0.1f), 0f, 0.6f, 0.2f, 0.2f, 0.2f, 0.0f);
            Emissive.SetColor("_EmissionColor", new Color(4f, 3.2f, 2.2f));
            Emissive.EnableKeyword("_EMISSION");
            if (UsesWeatheredLit) WeatheredLitMaterial.UpdateKeywords(Emissive);

            Glass = BuildGlass();
            var particle = Shader.Find("Hidden/HollowBelow/BenchmarkParticle");
            Dust = Particle(particle, "Dust", new Color(1f, 0.95f, 0.85f, 0.25f), true);
            Steam = Particle(particle, "Steam", new Color(0.7f, 0.72f, 0.75f, 0.18f), false);
            Sparks = Particle(particle, "Sparks", new Color(6f, 3f, 1.2f, 1f), true);
        }

        public void Dispose()
        {
            foreach (var o in m_Owned)
                if (o != null) Object.Destroy(o);
            m_Owned.Clear();
        }

        T Own<T>(T o) where T : Object
        {
            o.hideFlags = HideFlags.DontSave;
            m_Owned.Add(o);
            return o;
        }

        // ------------------------------------------------------------------ materials

        Material Surface(Shader shader, string name, Color tint, float metallic, float smoothness, float bumpStrength,
                         float weathering, float dirt, float rust)
        {
            var height = HeightField(TextureSize, 6 + m_Random.Next(4));
            var albedo = Own(AlbedoFromHeight(height, tint, name));
            var normal = Own(NormalFromHeight(height, bumpStrength, name));
            var mask = Own(MaskFromHeight(height, metallic, name));

            var m = Own(new Material(shader) { name = "HB Benchmark " + name });
            m.SetTexture("_BaseMap", albedo);
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BumpMap", normal);
            m.SetFloat("_BumpScale", 1f);
            m.SetFloat("_Metallic", 1f);
            m.SetFloat("_Smoothness", smoothness);
            m.enableInstancing = true;
            if (UsesWeatheredLit)
            {
                m.SetTexture("_MaskMap", mask);
                m.SetFloat("_Weathering", weathering);
                m.SetFloat("_DirtAmount", dirt);
                m.SetFloat("_RustAmount", rust);
                WeatheredLitMaterial.UpdateKeywords(m);
            }
            else
            {
                // URP/Lit fallback: metallic in R, smoothness in A of the metallic-gloss map.
                m.SetTexture("_MetallicGlossMap", mask);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.EnableKeyword("_NORMALMAP");
            }
            return m;
        }

        Material BuildGlass()
        {
            var m = Own(new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "HB Benchmark Glass" });
            // Transparent, alpha blend with preserved specular (URP's premultiply path).
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_BlendModePreserveSpecular", 1f);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
            m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetColor("_BaseColor", new Color(0.55f, 0.65f, 0.6f, 0.22f));
            m.SetFloat("_Smoothness", 0.95f);
            m.SetFloat("_Metallic", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("ShadowCaster", false);
            return m;
        }

        Material Particle(Shader shader, string name, Color tint, bool additive)
        {
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var m = Own(new Material(shader) { name = "HB Benchmark " + name });
            m.SetColor("_TintColor", tint);
            m.SetFloat("_SrcBlend", (float)BlendMode.One);
            m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            m.enableInstancing = true;
            return m;
        }

        // ------------------------------------------------------------------ textures

        float[] HeightField(int size, int octaves)
        {
            var h = new float[size * size];
            int seed = m_Random.Next();
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float v = 0f, amp = 0.5f, norm = 0f;
                for (int o = 0; o < octaves; o++)
                {
                    int period = 4 << o;
                    v += amp * Noise(x * period / (float)size, y * period / (float)size, period, seed + o);
                    norm += amp;
                    amp *= 0.55f;
                }
                h[y * size + x] = v / norm;
            }
            return h;
        }

        static Texture2D AlbedoFromHeight(float[] h, Color tint, string name)
        {
            int size = TextureSize;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, false) { name = name + " Albedo" };
            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++)
            {
                float v = h[i];
                float variation = 0.75f + 0.5f * v;
                float stain = Mathf.SmoothStep(0.55f, 0.75f, v) * 0.25f;
                var c = tint * variation;
                c = Color.Lerp(c, c * new Color(0.75f, 0.7f, 0.6f), stain);
                px[i] = (Color32)new Color(c.r, c.g, c.b, 1f);
            }
            return Finish(tex, px);
        }

        static Texture2D NormalFromHeight(float[] h, float strength, string name)
        {
            int size = TextureSize;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = name + " Normal" };
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float l = h[y * size + (x - 1 + size) % size];
                float r = h[y * size + (x + 1) % size];
                float d = h[((y - 1 + size) % size) * size + x];
                float u = h[((y + 1) % size) * size + x];
                var n = new Vector3((l - r) * strength * 8f, (d - u) * strength * 8f, 1f).normalized;
                px[y * size + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255), (byte)((n.y * 0.5f + 0.5f) * 255), (byte)((n.z * 0.5f + 0.5f) * 255), 255);
            }
            return Finish(tex, px);
        }

        static Texture2D MaskFromHeight(float[] h, float metallic, string name)
        {
            int size = TextureSize;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, true) { name = name + " Mask" };
            var px = new Color32[size * size];
            for (int i = 0; i < px.Length; i++)
            {
                float v = h[i];
                float ao = Mathf.Lerp(0.6f, 1f, Mathf.SmoothStep(0.2f, 0.7f, v));
                float cavity = 1f - Mathf.SmoothStep(0.3f, 0.6f, v);
                float smooth = Mathf.Lerp(0.5f, 1f, v);
                px[i] = new Color32((byte)(metallic * 255), (byte)(ao * 255), (byte)(cavity * 255), (byte)(smooth * 255));
            }
            return Finish(tex, px);
        }

        static Texture2D Finish(Texture2D tex, Color32[] px)
        {
            tex.SetPixels32(px);
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Trilinear;
            tex.anisoLevel = 4;
            tex.Apply(true, true);
            return tex;
        }

        static float Noise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            float a = Hash(x0 % period, y0 % period, seed), b = Hash((x0 + 1) % period, y0 % period, seed);
            float c = Hash(x0 % period, (y0 + 1) % period, seed), d = Hash((x0 + 1) % period, (y0 + 1) % period, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 982451653);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        // ------------------------------------------------------------------ meshes

        static Mesh BuildCube()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var mesh = Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            Object.Destroy(go);
            mesh.name = "HB Benchmark Cube";
            return mesh;
        }

        static Mesh BuildCylinder(int segments)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            var mesh = Object.Instantiate(go.GetComponent<MeshFilter>().sharedMesh);
            Object.Destroy(go);
            mesh.name = "HB Benchmark Cylinder";
            return mesh;
        }

        /// <summary>
        /// Skinned "creature" proxy: a tapered, segmented body (rings × sides) driven by a
        /// four-bone spine so the GPU/CPU skinning cost of enemies is part of the test.
        /// </summary>
        public Mesh BuildCreatureMesh(Transform[] bones, Transform root)
        {
            const int rings = 24, sides = 20;
            float height = 2.1f;
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var triangles = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float t = r / (float)rings;
                float y = t * height;
                float radius = 0.18f + 0.12f * Mathf.Sin(t * Mathf.PI) + 0.04f * Mathf.Sin(t * 19f);
                float bonePos = t * (bones.Length - 1);
                int b0 = Mathf.Clamp(Mathf.FloorToInt(bonePos), 0, bones.Length - 1);
                int b1 = Mathf.Min(b0 + 1, bones.Length - 1);
                float w1 = bonePos - b0;
                for (int s = 0; s <= sides; s++)
                {
                    float a = s / (float)sides * Mathf.PI * 2f;
                    var n = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    vertices.Add(n * radius + Vector3.up * y);
                    normals.Add(n);
                    uvs.Add(new Vector2(s / (float)sides, t));
                    weights.Add(new BoneWeight { boneIndex0 = b0, weight0 = 1f - w1, boneIndex1 = b1, weight1 = w1 });
                }
            }
            for (int r = 0; r < rings; r++)
            for (int s = 0; s < sides; s++)
            {
                int i0 = r * (sides + 1) + s, i1 = i0 + 1, i2 = i0 + sides + 1, i3 = i2 + 1;
                triangles.Add(i0); triangles.Add(i2); triangles.Add(i1);
                triangles.Add(i1); triangles.Add(i2); triangles.Add(i3);
            }
            var mesh = Own(new Mesh { name = "HB Benchmark Creature" });
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.boneWeights = weights.ToArray();
            var bindposes = new Matrix4x4[bones.Length];
            for (int i = 0; i < bones.Length; i++)
                bindposes[i] = bones[i].worldToLocalMatrix * root.localToWorldMatrix;
            mesh.bindposes = bindposes;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
