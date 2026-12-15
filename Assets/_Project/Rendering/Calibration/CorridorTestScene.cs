using System.Collections.Generic;
using HollowBelow.Rendering.Domain;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace HollowBelow.Rendering.Calibration
{
    /// <summary>
    /// R-02 test scene: a 64 m service corridor with 8, 16 or 32 realtime lights over the same geometry (so only the
    /// light density changes), shelves, crates, ceiling pipes, door frames and the player's flashlight. Procedural and
    /// deterministic; materials use URP/Lit so Forward+ and Deferred+ draw identical content. Lights follow the
    /// LightProfile rules (ceiling spots for the fluorescent fixtures, unshadowed point practicals).
    /// </summary>
    public sealed class CorridorTestScene : System.IDisposable
    {
        public const int Seed = 20261216;
        public const float Length = 64f, Width = 4f, Height = 3.2f;

        public Scene Scene { get; private set; }
        public Camera Camera { get; private set; }
        public int LightCount { get; private set; }

        BenchmarkAssets m_Assets;
        Transform m_CameraRig;
        readonly List<Behaviour> m_DisabledBehaviours = new List<Behaviour>();
        Scene m_PreviousActive;
        System.Random m_Random;

        public static CorridorTestScene Build(int lightCount)
        {
            var s = new CorridorTestScene();
            s.BuildInternal(lightCount);
            return s;
        }

        void BuildInternal(int lightCount)
        {
            LightCount = lightCount;
            m_Random = new System.Random(Seed);
            m_PreviousActive = SceneManager.GetActiveScene();
            var cameras = new Camera[Mathf.Max(1, Camera.allCamerasCount)];
            int count = Camera.GetAllCameras(cameras);
            for (int i = 0; i < count; i++)
                if (cameras[i] != null && cameras[i].enabled) { cameras[i].enabled = false; m_DisabledBehaviours.Add(cameras[i]); }

            Scene = SceneManager.CreateScene("HB_R02_Corridor_" + lightCount + "L");
            SceneManager.SetActiveScene(Scene);
            m_Assets = new BenchmarkAssets(Seed, forceUrpLit: true);

            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.02f, 0.022f, 0.026f);
            RenderSettings.fog = false;
            RenderSettings.skybox = null;

            var root = new GameObject("Corridor Root").transform;
            SceneManager.MoveGameObjectToScene(root.gameObject, Scene);
            BuildShell(root);
            BuildProps(root);
            BuildLights(root, lightCount);
            BuildCamera(root);
        }

        /// <summary>Camera position at normalized time t (0..1): walks the corridor and back, looking ahead with a slow sway.</summary>
        public void Evaluate(float t)
        {
            if (m_CameraRig == null) return;
            float u = t < 0.5f ? t * 2f : 2f - t * 2f;          // there and back
            float z = Mathf.Lerp(2f, Length - 2f, Mathf.SmoothStep(0f, 1f, u));
            float sway = Mathf.Sin(t * Mathf.PI * 6f);
            m_CameraRig.localPosition = new Vector3(0.3f * sway, 1.65f, z);
            float yaw = t < 0.5f ? 0f : 180f;
            m_CameraRig.localRotation = Quaternion.Euler(4f + 3f * Mathf.Sin(t * Mathf.PI * 4f), yaw + 18f * sway, 0f);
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

        // ------------------------------------------------------------------ geometry

        void BuildShell(Transform root)
        {
            Box(root, "Floor", new Vector3(0, -0.1f, Length / 2f), new Vector3(Width, 0.2f, Length), m_Assets.Tiles);
            Box(root, "Ceiling", new Vector3(0, Height + 0.1f, Length / 2f), new Vector3(Width, 0.2f, Length), m_Assets.Concrete);
            Box(root, "Wall L", new Vector3(-Width / 2f - 0.1f, Height / 2f, Length / 2f), new Vector3(0.2f, Height, Length), m_Assets.Concrete);
            Box(root, "Wall R", new Vector3(Width / 2f + 0.1f, Height / 2f, Length / 2f), new Vector3(0.2f, Height, Length), m_Assets.Concrete);
            Box(root, "Wall Start", new Vector3(0, Height / 2f, -0.1f), new Vector3(Width, Height, 0.2f), m_Assets.Concrete);
            Box(root, "Wall End", new Vector3(0, Height / 2f, Length + 0.1f), new Vector3(Width, Height, 0.2f), m_Assets.Concrete);
            // Door frames every 8 m (occluders, many edges for shadows).
            for (float z = 8f; z < Length; z += 8f)
            {
                Box(root, "Frame L", new Vector3(-Width / 2f + 0.25f, Height / 2f, z), new Vector3(0.5f, Height, 0.3f), m_Assets.Metal);
                Box(root, "Frame R", new Vector3(Width / 2f - 0.25f, Height / 2f, z), new Vector3(0.5f, Height, 0.3f), m_Assets.Metal);
                Box(root, "Frame Top", new Vector3(0, Height - 0.2f, z), new Vector3(Width, 0.4f, 0.3f), m_Assets.Metal);
            }
            // Two pipes along the ceiling.
            for (int i = 0; i < 2; i++)
                Cylinder(root, "Pipe", new Vector3(i == 0 ? -1.3f : 1.1f, Height - 0.35f, Length / 2f), new Vector3(0.18f, Length / 2f, 0.18f),
                         Quaternion.Euler(90f, 0f, 0f), m_Assets.Metal);
        }

        void BuildProps(Transform root)
        {
            for (float z = 2f; z < Length - 2f; z += 4f)
            {
                bool left = ((int)z / 4) % 2 == 0;
                float x = left ? -Width / 2f + 0.35f : Width / 2f - 0.35f;
                // Shelf with boxes.
                Box(root, "Shelf", new Vector3(x, 1f, z), new Vector3(0.6f, 2f, 1.6f), m_Assets.Wood);
                for (int b = 0; b < 3; b++)
                    Box(root, "Box", new Vector3(x + R(-0.1f, 0.1f), 0.5f + b * 0.6f, z + R(-0.5f, 0.5f)), new Vector3(0.4f, 0.35f, 0.45f), m_Assets.Wood,
                        rotation: Quaternion.Euler(0, R(-15f, 15f), 0));
                // Crate on the floor opposite side.
                Box(root, "Crate", new Vector3(-x * 0.7f, 0.3f, z + 1.5f), new Vector3(0.6f, 0.6f, 0.6f), m_Assets.Metal,
                    rotation: Quaternion.Euler(0, R(0f, 90f), 0));
            }
        }

        void BuildLights(Transform root, int lightCount)
        {
            var lights = new GameObject("Lights").transform;
            lights.SetParent(root, false);
            float spacing = Length / lightCount;
            var cold = Mathf.CorrelatedColorTemperatureToRGB(4500f);
            var warm = Mathf.CorrelatedColorTemperatureToRGB(2700f);
            var fluorescent = LightFixtureCatalog.Get(LightFixtureKind.CeilingFluorescent);
            var practical = LightFixtureCatalog.Get(LightFixtureKind.Practical);
            for (int i = 0; i < lightCount; i++)
            {
                float z = spacing * (i + 0.5f);
                var go = new GameObject("Light " + i);
                go.transform.SetParent(lights, false);
                var l = go.AddComponent<Light>();
                bool ceiling = i % 2 == 0;
                if (ceiling)
                {
                    go.transform.localPosition = new Vector3(0f, Height - 0.05f, z);
                    go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    l.type = LightType.Spot;
                    l.spotAngle = fluorescent.outerAngle;
                    l.innerSpotAngle = fluorescent.outerAngle * fluorescent.innerFraction;
                    l.range = fluorescent.range;
                    l.color = cold;
                    l.intensity = fluorescent.intensity;
                    // Every fourth ceiling light is authored with shadows; the budget grants slots per tier.
                    l.shadows = i % 8 == 0 ? LightShadows.Soft : LightShadows.None;
                }
                else
                {
                    go.transform.localPosition = new Vector3((i / 2) % 2 == 0 ? -Width / 2f + 0.15f : Width / 2f - 0.15f, 2.2f, z);
                    l.type = LightType.Point;
                    l.range = practical.range;
                    l.color = warm;
                    l.intensity = practical.intensity;
                    l.shadows = LightShadows.None;
                }
                var managed = go.AddComponent<ManagedLight>();
                managed.allowCulling = false; // the light count is the experiment variable
                managed.priority = ceiling ? fluorescent.priority : practical.priority;
                go.AddComponent<VolumetricLight>().intensityMultiplier = ceiling ? fluorescent.volumetric : practical.volumetric;
            }
        }

        void BuildCamera(Transform root)
        {
            var rig = new GameObject("Camera Rig");
            rig.transform.SetParent(root, false);
            m_CameraRig = rig.transform;
            var camGo = new GameObject("R02 Camera");
            camGo.transform.SetParent(rig.transform, false);
            camGo.tag = "MainCamera";
            Camera = camGo.AddComponent<Camera>();
            Camera.fieldOfView = 70f;
            Camera.nearClipPlane = 0.05f;
            Camera.farClipPlane = 80f;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = Color.black;
            camGo.AddComponent<UniversalAdditionalCameraData>();

            var spec = FlashlightSpec.Light;
            var flashGo = new GameObject("Flashlight");
            flashGo.transform.SetParent(camGo.transform, false);
            flashGo.transform.localPosition = new Vector3(FlashlightSpec.OffsetRight, -FlashlightSpec.OffsetDown, FlashlightSpec.OffsetForward);
            var flash = flashGo.AddComponent<Light>();
            flash.type = LightType.Spot;
            flash.spotAngle = spec.outerAngle;
            flash.innerSpotAngle = spec.outerAngle * spec.innerFraction;
            flash.range = spec.range;
            flash.color = Mathf.CorrelatedColorTemperatureToRGB(spec.colorTemperature);
            flash.intensity = spec.intensity;
            flash.shadows = LightShadows.Soft;
            flash.shadowNearPlane = spec.shadowNearPlane;
            flashGo.AddComponent<HeroLight>();
            flashGo.AddComponent<VolumetricLight>().intensityMultiplier = spec.volumetric;
            Evaluate(0f);
        }

        GameObject Box(Transform parent, string name, Vector3 position, Vector3 scale, Material m, Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = m_Assets.Cube;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        void Cylinder(Transform parent, string name, Vector3 position, Vector3 scale, Quaternion rotation, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = m_Assets.Cylinder;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
        }
    }
}
