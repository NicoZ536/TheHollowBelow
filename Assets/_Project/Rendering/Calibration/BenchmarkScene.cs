using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HollowBelow.Rendering.Calibration
{
    /// <summary>
    /// Reproducible calibration scene, built procedurally from a fixed seed into its own scene. Public for QA (ADR-028)
    /// until real zones with camera paths exist.
    ///
    /// Segments (camera spends one third of the run in each):
    /// <list type="number">
    /// <item><b>Maintenance hall</b> – interior with complex lighting: 8 warm practicals (some shadowed),
    /// 2 shadowed spots, a dim shadowed moonlight through a skylight, emissive panels, pillars,
    /// shelving with hundreds of instanced crates, ceiling pipes.</item>
    /// <item><b>Dark storage</b> – no light except the swaying flashlight (hero light, shadowed,
    /// contact shadows, volumetric), dense debris as shadow casters, fog.</item>
    /// <item><b>Flooded atrium</b> – dust/steam/spark particles, glass panes (transparent), six
    /// animated skinned creatures, rotating fans, a swinging shadowed lamp, wet floor with
    /// puddles, ~2000 small debris objects.</item>
    /// </list>
    /// Everything that moves is driven by benchmark time, not by frame count, so every run sees
    /// identical content at identical times.
    /// </summary>
    public sealed class BenchmarkScene
    {
        public const int Seed = 20261215;
        public const float HallEnd = 30f, DarkEnd = 52f, AtriumEnd = 84f;

        public Scene Scene { get; private set; }
        public Camera Camera { get; private set; }
        public Light Flashlight { get; private set; }
        public BenchmarkAnimator Animator { get; private set; }

        BenchmarkAssets m_Assets;
        readonly List<Behaviour> m_DisabledBehaviours = new List<Behaviour>();
        Scene m_PreviousActive;
        readonly System.Random m_Random = new System.Random(Seed);

        public static BenchmarkScene Build()
        {
            var s = new BenchmarkScene();
            s.BuildInternal();
            return s;
        }

        void BuildInternal()
        {
            m_PreviousActive = SceneManager.GetActiveScene();
            // Other cameras would add their cost to the measurement: disable them while the calibration owns the screen
            // (Camera.GetAllCameras – no scene search). Audio is left untouched (not this session's system); the
            // calibration camera has no AudioListener.
            var cameras = new Camera[Mathf.Max(1, Camera.allCamerasCount)];
            int count = Camera.GetAllCameras(cameras);
            for (int i = 0; i < count; i++)
                if (cameras[i] != null && cameras[i].enabled) { cameras[i].enabled = false; m_DisabledBehaviours.Add(cameras[i]); }

            Scene = SceneManager.CreateScene("HB_Benchmark_" + Seed);
            SceneManager.SetActiveScene(Scene);
            m_Assets = new BenchmarkAssets(Seed);

            var root = new GameObject("Benchmark Root");
            SceneManager.MoveGameObjectToScene(root, Scene);
            Animator = root.AddComponent<BenchmarkAnimator>();

            SetupEnvironment();
            BuildShell(root.transform);
            BuildHall(root.transform);
            BuildDarkStorage(root.transform);
            BuildAtrium(root.transform);
            BuildCamera(root.transform);
        }

        public void Dispose()
        {
            if (Scene.IsValid()) SceneManager.UnloadSceneAsync(Scene);
            m_Assets?.Dispose();
            if (m_PreviousActive.IsValid() && m_PreviousActive.isLoaded) SceneManager.SetActiveScene(m_PreviousActive);
            foreach (var b in m_DisabledBehaviours)
                if (b != null) b.enabled = true;
            m_DisabledBehaviours.Clear();
        }

        float R(float min, float max) => (float)(min + m_Random.NextDouble() * (max - min));

        // ------------------------------------------------------------------ environment

        static void SetupEnvironment()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.025f, 0.027f, 0.032f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.025f;
            RenderSettings.fogColor = new Color(0.02f, 0.022f, 0.026f);
            RenderSettings.skybox = null;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;

            var weather = new GameObject("Weathering").AddComponent<WeatheringController>();
            weather.globalWetness = 0.2f;
            weather.waterLineHeight = 0.05f;
            weather.dampBandHeight = 0.8f;
            weather.puddleCoverage = 0.45f;
            weather.Publish();
        }

        GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale, Material m, bool castShadows = true, Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = m_Assets.Cube;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        GameObject Cylinder(Transform parent, string name, Vector3 position, Vector3 scale, Quaternion rotation, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = m_Assets.Cylinder;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        Light PointLight(Transform parent, Vector3 position, Color color, float intensity, float range, bool shadows)
        {
            var go = new GameObject("Point Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            go.AddComponent<ManagedLight>();
            go.AddComponent<VolumetricLight>().intensityMultiplier = 0.6f;
            return l;
        }

        Light SpotLight(Transform parent, Vector3 position, Quaternion rotation, Color color, float intensity, float range, float angle, bool shadows)
        {
            var go = new GameObject("Spot Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.spotAngle = angle;
            l.innerSpotAngle = angle * 0.6f;
            l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            go.AddComponent<ManagedLight>();
            go.AddComponent<VolumetricLight>();
            return l;
        }

        // ------------------------------------------------------------------ shell

        void BuildShell(Transform root)
        {
            var shell = new GameObject("Shell").transform;
            shell.SetParent(root, false);
            const float width = 16f, height = 7f;
            Box(shell, "Floor", new Vector3(0, -0.25f, AtriumEnd / 2f), new Vector3(width, 0.5f, AtriumEnd), m_Assets.Tiles);
            Box(shell, "Ceiling", new Vector3(0, height + 0.25f, AtriumEnd / 2f), new Vector3(width, 0.5f, AtriumEnd), m_Assets.Concrete);
            Box(shell, "Wall L", new Vector3(-width / 2f - 0.25f, height / 2f, AtriumEnd / 2f), new Vector3(0.5f, height, AtriumEnd), m_Assets.Concrete);
            Box(shell, "Wall R", new Vector3(width / 2f + 0.25f, height / 2f, AtriumEnd / 2f), new Vector3(0.5f, height, AtriumEnd), m_Assets.Concrete);
            Box(shell, "Wall Start", new Vector3(0, height / 2f, -0.25f), new Vector3(width, height, 0.5f), m_Assets.Concrete);
            Box(shell, "Wall End", new Vector3(0, height / 2f, AtriumEnd + 0.25f), new Vector3(width, height, 0.5f), m_Assets.Concrete);
            // Partition walls with doorways between the segments.
            foreach (float z in new[] { HallEnd, DarkEnd })
            {
                Box(shell, "Partition L", new Vector3(-5f, height / 2f, z), new Vector3(6f, height, 0.4f), m_Assets.Concrete);
                Box(shell, "Partition R", new Vector3(5f, height / 2f, z), new Vector3(6f, height, 0.4f), m_Assets.Concrete);
                Box(shell, "Lintel", new Vector3(0, height - 1.5f, z), new Vector3(4f, 3f, 0.4f), m_Assets.Concrete);
            }
        }

        // ------------------------------------------------------------------ segment 1

        void BuildHall(Transform root)
        {
            var hall = new GameObject("Hall").transform;
            hall.SetParent(root, false);

            for (int i = 0; i < 6; i++)
            {
                float z = 3f + i * 5f;
                Box(hall, "Pillar", new Vector3(-4.5f, 3.5f, z), new Vector3(0.8f, 7f, 0.8f), m_Assets.Concrete);
                Box(hall, "Pillar", new Vector3(4.5f, 3.5f, z), new Vector3(0.8f, 7f, 0.8f), m_Assets.Concrete);
            }

            // Shelving with instanced crates (many shadow casters, many draw calls -> batching test).
            for (int side = -1; side <= 1; side += 2)
            for (int s = 0; s < 5; s++)
            {
                float z = 2f + s * 5.5f;
                var shelf = new GameObject("Shelf").transform;
                shelf.SetParent(hall, false);
                shelf.localPosition = new Vector3(side * 6.6f, 0f, z);
                for (int level = 0; level < 4; level++)
                {
                    Box(shelf, "Board", new Vector3(0, 0.4f + level * 1.2f, 0), new Vector3(1.6f, 0.06f, 4.6f), m_Assets.Metal);
                    for (int c = 0; c < 9; c++)
                    {
                        float size = R(0.3f, 0.55f);
                        Box(shelf, "Crate", new Vector3(R(-0.4f, 0.4f), 0.43f + level * 1.2f + size / 2f, -2f + c * 0.5f),
                            Vector3.one * size, (c + level) % 3 == 0 ? m_Assets.Metal : m_Assets.Wood, true,
                            Quaternion.Euler(0, R(-20f, 20f), 0));
                    }
                }
                foreach (float x in new[] { -0.75f, 0.75f })
                foreach (float zz in new[] { -2.25f, 2.25f })
                    Box(shelf, "Post", new Vector3(x, 2.2f, zz), new Vector3(0.06f, 4.4f, 0.06f), m_Assets.Metal);
            }

            // Ceiling pipes.
            for (int p = 0; p < 6; p++)
                Cylinder(hall, "Pipe", new Vector3(-6f + p * 2.4f, 6.3f - (p % 2) * 0.4f, HallEnd / 2f), new Vector3(0.25f, HallEnd / 2f, 0.25f),
                    Quaternion.Euler(90f, 0, 0), m_Assets.Metal);

            // Warm practicals; every second one casts shadows (more than any profile allows -> budget test).
            var warm = new Color(1f, 0.72f, 0.45f);
            for (int i = 0; i < 8; i++)
            {
                float z = 2.5f + i * 3.6f;
                float x = i % 2 == 0 ? -3f : 3f;
                PointLight(hall, new Vector3(x, 5.6f, z), warm, 6f, 9f, i % 2 == 0);
                Box(hall, "Lamp", new Vector3(x, 5.9f, z), new Vector3(0.5f, 0.1f, 0.5f), m_Assets.Emissive, false);
            }
            SpotLight(hall, new Vector3(-7f, 5.5f, 12f), Quaternion.Euler(50f, 70f, 0), new Color(0.75f, 0.85f, 1f), 18f, 16f, 55f, true);
            SpotLight(hall, new Vector3(7f, 5.5f, 22f), Quaternion.Euler(50f, -110f, 0), new Color(1f, 0.6f, 0.35f), 14f, 14f, 60f, true);

            // Moonlight through a skylight (the only directional light).
            var moonGo = new GameObject("Moonlight");
            moonGo.transform.SetParent(hall, false);
            moonGo.transform.localRotation = Quaternion.Euler(62f, 30f, 0);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.color = new Color(0.6f, 0.7f, 1f);
            moon.intensity = 0.25f;
            moon.shadows = LightShadows.Soft;
            RenderSettings.sun = moon;
            Box(hall, "Skylight Frame", new Vector3(0, 7.05f, 15f), new Vector3(3f, 0.1f, 6f), m_Assets.Metal);

            for (int i = 0; i < 4; i++)
                Box(hall, "Wall Panel", new Vector3(-7.95f, 2.2f, 5f + i * 7f), new Vector3(0.05f, 0.6f, 1.4f), m_Assets.Emissive, false);
        }

        // ------------------------------------------------------------------ segment 2

        void BuildDarkStorage(Transform root)
        {
            var dark = new GameObject("Dark Storage").transform;
            dark.SetParent(root, false);
            for (int i = 0; i < 140; i++)
            {
                var pos = new Vector3(R(-7f, 7f), 0f, R(HallEnd + 1.5f, DarkEnd - 1.5f));
                if (Mathf.Abs(pos.x) < 1.4f) pos.x = Mathf.Sign(pos.x + 0.001f) * 1.4f; // keep the camera corridor clear
                float h = R(0.3f, 2.4f);
                pos.y = h / 2f;
                Box(dark, "Debris", pos, new Vector3(R(0.3f, 1.4f), h, R(0.3f, 1.4f)), i % 4 == 0 ? m_Assets.Metal : m_Assets.Wood, true,
                    Quaternion.Euler(0, R(0f, 360f), 0));
            }
            for (int i = 0; i < 12; i++)
                Cylinder(dark, "Barrel", new Vector3(R(-6f, 6f), 0.45f, R(HallEnd + 2f, DarkEnd - 2f)), new Vector3(0.6f, 0.45f, 0.6f),
                    Quaternion.identity, m_Assets.Metal);
        }

        // ------------------------------------------------------------------ segment 3

        void BuildAtrium(Transform root)
        {
            var atrium = new GameObject("Atrium").transform;
            atrium.SetParent(root, false);

            // Many small instanced objects.
            for (int i = 0; i < 2000; i++)
            {
                float s = R(0.05f, 0.22f);
                var pos = new Vector3(R(-7.5f, 7.5f), s / 2f, R(DarkEnd + 1f, AtriumEnd - 1f));
                Box(atrium, "Rubble", pos, Vector3.one * s, i % 5 == 0 ? m_Assets.Metal : m_Assets.Concrete, i % 3 == 0,
                    Quaternion.Euler(R(0, 360), R(0, 360), R(0, 360)));
            }

            // Glass partition panes (transparent overdraw).
            for (int i = 0; i < 6; i++)
            {
                float z = DarkEnd + 5f + i * 4.5f;
                Box(atrium, "Glass", new Vector3(i % 2 == 0 ? -3.5f : 3.5f, 1.6f, z), new Vector3(3f, 3.2f, 0.04f), m_Assets.Glass, false);
                Box(atrium, "Glass Frame", new Vector3(i % 2 == 0 ? -3.5f : 3.5f, 3.25f, z), new Vector3(3.1f, 0.08f, 0.1f), m_Assets.Metal);
            }

            // Lights: cold fluorescent tubes + one swinging shadowed lamp.
            var cold = new Color(0.75f, 0.9f, 1f);
            for (int i = 0; i < 4; i++)
                PointLight(atrium, new Vector3(i % 2 == 0 ? -4f : 4f, 5.8f, DarkEnd + 5f + i * 7f), cold, 4f, 10f, i == 1);
            var lampPivot = new GameObject("Swinging Lamp Pivot").transform;
            lampPivot.SetParent(atrium, false);
            lampPivot.localPosition = new Vector3(0f, 6.8f, DarkEnd + 16f);
            var lamp = SpotLight(lampPivot, new Vector3(0, -2.5f, 0), Quaternion.Euler(90f, 0, 0), new Color(1f, 0.8f, 0.55f), 22f, 12f, 75f, true);
            lamp.GetComponent<ManagedLight>().priority = 3f;
            Box(lamp.transform, "Lamp Shade", new Vector3(0, 0, -0.15f), new Vector3(0.5f, 0.5f, 0.3f), m_Assets.Metal);
            Animator.AddSwing(lampPivot, 18f, 0.35f);

            // Rotating ventilation fans (moving shadow casters).
            for (int i = 0; i < 3; i++)
            {
                var fan = new GameObject("Fan").transform;
                fan.SetParent(atrium, false);
                fan.localPosition = new Vector3(-7.7f, 4.5f, DarkEnd + 8f + i * 9f);
                for (int b = 0; b < 4; b++)
                    Box(fan, "Blade", new Vector3(0, 0, 0), new Vector3(0.05f, 1.6f, 0.25f), m_Assets.Metal, true, Quaternion.Euler(b * 45f, 0, 0));
                Animator.AddSpin(fan, new Vector3(1f, 0, 0), 240f);
            }

            // Animated skinned creatures.
            for (int i = 0; i < 6; i++)
                BuildCreature(atrium, new Vector3(R(-5f, 5f), 0f, R(DarkEnd + 6f, AtriumEnd - 6f)), i);

            // Particles.
            Particles(atrium, "Dust", m_Assets.Dust, new Vector3(0, 3f, (DarkEnd + AtriumEnd) / 2f), new Vector3(15f, 6f, 30f), 1500, 120f, 0.05f, 12f, 0.05f, Vector3.zero);
            for (int i = 0; i < 3; i++)
                Particles(atrium, "Steam", m_Assets.Steam, new Vector3(i * 5f - 5f, 0.2f, DarkEnd + 10f + i * 8f), new Vector3(0.8f, 0.2f, 0.8f), 300, 40f, 0.8f, 4f, 0.7f, new Vector3(0, 0.6f, 0));
            Particles(atrium, "Sparks", m_Assets.Sparks, new Vector3(6.5f, 5f, DarkEnd + 20f), new Vector3(0.3f, 0.3f, 0.3f), 400, 80f, 0.03f, 1.2f, 2.5f, new Vector3(-1f, -0.5f, 0));

            // Reflection probe for the wet floor and glass (realtime, refreshed by the probe itself).
            var probeGo = new GameObject("Reflection Probe");
            probeGo.transform.SetParent(atrium, false);
            probeGo.transform.localPosition = new Vector3(0, 2f, (DarkEnd + AtriumEnd) / 2f);
            var probe = probeGo.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.OnAwake;
            probe.size = new Vector3(16f, 7f, AtriumEnd - DarkEnd);
            probe.boxProjection = true;
            probe.resolution = 128;
        }

        void BuildCreature(Transform parent, Vector3 position, int index)
        {
            var root = new GameObject("Creature " + index).transform;
            root.SetParent(parent, false);
            root.localPosition = position;
            var bones = new Transform[4];
            Transform previous = root;
            for (int b = 0; b < bones.Length; b++)
            {
                bones[b] = new GameObject("Bone " + b).transform;
                bones[b].SetParent(previous, false);
                bones[b].localPosition = b == 0 ? Vector3.zero : new Vector3(0, 0.7f, 0);
                previous = bones[b];
            }
            var skin = root.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = m_Assets.BuildCreatureMesh(bones, root);
            skin.bones = bones;
            skin.rootBone = bones[0];
            skin.sharedMaterial = m_Assets.Creature;
            skin.updateWhenOffscreen = false;
            Animator.AddCreature(root, bones, position, 2.5f + index * 0.4f, index * 1.3f);
        }

        void Particles(Transform parent, string name, Material material, Vector3 position, Vector3 boxSize, int maxParticles,
                       float rate, float size, float lifetime, float speed, Vector3 force)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.maxParticles = maxParticles;
            main.startLifetime = lifetime;
            main.startSpeed = speed;
            main.startSize = size;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.useUnscaledTime = false;
            var emission = ps.emission;
            emission.rateOverTime = rate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = boxSize;
            var forceModule = ps.forceOverLifetime;
            forceModule.enabled = force != Vector3.zero;
            forceModule.x = force.x; forceModule.y = force.y; forceModule.z = force.z;
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.2f;
            ps.useAutoRandomSeed = false;
            ps.randomSeed = (uint)(Seed + name.GetHashCode());
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = material;
            r.shadowCastingMode = ShadowCastingMode.Off;
            go.AddComponent<ParticleQualityScaler>();
            Animator.AddParticles(ps);
        }

        // ------------------------------------------------------------------ camera

        void BuildCamera(Transform root)
        {
            var camGo = new GameObject("Benchmark Camera");
            camGo.transform.SetParent(root, false);
            camGo.tag = "MainCamera";
            Camera = camGo.AddComponent<Camera>();
            Camera.fieldOfView = 70f;
            Camera.nearClipPlane = 0.05f;
            Camera.farClipPlane = 120f;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = Color.black;
            camGo.AddComponent<UniversalAdditionalCameraData>();

            var flashGo = new GameObject("Flashlight");
            flashGo.transform.SetParent(camGo.transform, false);
            flashGo.transform.localPosition = new Vector3(0.25f, -0.2f, 0.1f);
            Flashlight = flashGo.AddComponent<Light>();
            Flashlight.type = LightType.Spot;
            Flashlight.color = new Color(1f, 0.93f, 0.82f);
            Flashlight.intensity = 30f;
            Flashlight.range = 22f;
            Flashlight.spotAngle = 48f;
            Flashlight.innerSpotAngle = 22f;
            Flashlight.shadows = LightShadows.Soft;
            flashGo.AddComponent<HeroLight>();
            flashGo.AddComponent<VolumetricLight>().intensityMultiplier = 0.8f;
            flashGo.AddComponent<VolumetricBeam>();

            Animator.SetCamera(Camera.transform, flashGo.transform);
        }
    }
}
