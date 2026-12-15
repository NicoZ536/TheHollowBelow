using System;
using System.Collections.Generic;
using System.IO;
using HollowBelow.Contracts.Ids;
using HollowBelow.World.Domain;
using HollowBelow.World.Enemies;
using HollowBelow.World.Lighting;
using HollowBelow.World.Spawning;
using HollowBelow.World.Streaming;
using HollowBelow.World.Triggers;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HollowBelow.World.Editor
{
    /// <summary>
    /// Generates one greybox scene per streaming zone ("GB_{prefix}.unity" in Levels/Greybox) from FacilityLayout.json:
    /// floors/walls/ceilings with door openings, switchback stairs, door frames + sockets, shaft markers, spawn points,
    /// story trigger volumes, checkpoint volumes, enemy markers with patrol routes, hide sockets, a NavMeshSurface,
    /// PM_ surface physics materials, optional EditorOnly reverb preview (off by default, #116) and a first lighting pass from the lighting profiles.
    /// Everything generated is greybox (GB_ prefix on scenes and materials, ASSET_PIPELINE §3) and is replaced by the zone's
    /// art scene "{prefix}". Re-running overwrites only GB_ scenes; art scenes are never touched.
    /// </summary>
    public static class BlockoutSceneGenerator
    {
        public const string LayoutAssetPath = "Assets/_Project/World/Resources/World/FacilityLayout.json";
        public const string SceneFolder = "Assets/_Project/Levels/Greybox";
        public const string MaterialFolder = "Assets/_Project/Environment/Greybox/Materials";

        private const int MaxLightsPerRoom = 4;
        private const float LightSpacing = 10f;

        private static readonly Dictionary<string, Material> MaterialCache = new Dictionary<string, Material>(StringComparer.Ordinal);

        [MenuItem("Hollow Below/World/Validate Facility Layout", priority = 100)]
        public static void ValidateMenu()
        {
            FacilityLayout layout = LoadLayout();
            List<LayoutIssue> issues = LayoutValidator.Validate(layout);
            foreach (LayoutIssue issue in issues)
            {
                if (issue.Severity == LayoutIssueSeverity.Error)
                {
                    Debug.LogError("[World] " + issue);
                }
                else
                {
                    Debug.LogWarning("[World] " + issue);
                }
            }

            ProgressionResult result = ProgressionSolver.Solve(layout);
            Debug.Log("[World] Layout: " + layout.Zones.Count + " zones, " + layout.Rooms.Count + " rooms, " + layout.Connections.Count +
                      " connections. Goal reachable: " + result.GoalReached + ". Issues: " + issues.Count + ".");
            foreach (ProgressionStep step in result.Steps)
            {
                Debug.Log("[World] Progression " + step);
            }
        }

        [MenuItem("Hollow Below/World/Generate Blockout Scenes", priority = 110)]
        public static void GenerateAllMenu()
        {
            FacilityLayout layout = LoadLayout();
            int errors = LayoutValidator.CountErrors(LayoutValidator.Validate(layout));
            if (errors > 0)
            {
                EditorUtility.DisplayDialog("Blockout", "FacilityLayout.json has " + errors + " validation errors. Run 'Validate Facility Layout' and fix them first.", "OK");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            if (!EditorUtility.DisplayDialog("Blockout", "Generate " + layout.Zones.Count + " blockout scenes in " + SceneFolder + "?\nExisting GB_ scenes are overwritten. Art scenes are not touched.", "Generate", "Cancel"))
            {
                return;
            }

            try
            {
                for (int i = 0; i < layout.Zones.Count; i++)
                {
                    ZoneDefinition zone = layout.Zones[i];
                    EditorUtility.DisplayProgressBar("Blockout", zone.Name, i / (float)layout.Zones.Count);
                    GenerateZone(layout, zone);
                    BakeNavMesh(SceneManager.GetActiveScene());
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[World] Generated " + layout.Zones.Count + " blockout scenes in " + SceneFolder + ".");
        }

        [MenuItem("Hollow Below/World/Bake NavMesh In Open Scenes", priority = 115)]
        public static void BakeNavMeshMenu()
        {
            int baked = 0;
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                baked += BakeNavMesh(SceneManager.GetSceneAt(i));
            }

            Debug.Log("[World] Baked " + baked + " NavMeshSurface(s).");
        }

        /// <summary>Builds every NavMeshSurface of the scene and stores the data next to the scene ("NavMesh_&lt;scene&gt;.asset").</summary>
        public static int BakeNavMesh(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(scene.path))
            {
                return 0;
            }

            int baked = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (NavMeshSurface surface in root.GetComponentsInChildren<NavMeshSurface>(true))
                {
                    surface.BuildNavMesh();
                    if (surface.navMeshData == null)
                    {
                        continue;
                    }

                    string folder = Path.GetDirectoryName(scene.path)?.Replace('\\', '/');
                    string path = folder + "/NavMesh_" + scene.name + (baked > 0 ? "_" + baked : string.Empty) + ".asset";
                    AssetDatabase.DeleteAsset(path);
                    AssetDatabase.CreateAsset(surface.navMeshData, path);
                    EditorUtility.SetDirty(surface);
                    baked++;
                }
            }

            if (baked > 0)
            {
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }

            return baked;
        }

        private const string PreviewReverbPref = "HollowBelow.World.PreviewReverb";
        private const string PreviewReverbMenu = "Hollow Below/World/Preview Reverb In Greybox (editor only)";

        /// <summary>
        /// Off by default (#116): room acoustics belong to story-audio (AmbienceDirector blends presets on AudioZoneChanged).
        /// When on, generated scenes get EditorOnly-tagged AudioReverbZones for listening tests; they never ship in builds.
        /// </summary>
        public static bool PreviewReverb
        {
            get => EditorPrefs.GetBool(PreviewReverbPref, false);
            set => EditorPrefs.SetBool(PreviewReverbPref, value);
        }

        [MenuItem(PreviewReverbMenu, priority = 125)]
        public static void TogglePreviewReverb()
        {
            PreviewReverb = !PreviewReverb;
            Debug.Log("[World] Greybox reverb preview " + (PreviewReverb ? "ON (EditorOnly)" : "OFF") + "; regenerate scenes to apply.");
        }

        [MenuItem(PreviewReverbMenu, true)]
        public static bool TogglePreviewReverbValidate()
        {
            Menu.SetChecked(PreviewReverbMenu, PreviewReverb);
            return true;
        }

        [MenuItem("Hollow Below/World/Add World Scenes To Build Settings", priority = 120)]
        public static void AddScenesToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            var known = new HashSet<string>(StringComparer.Ordinal);
            foreach (EditorBuildSettingsScene s in scenes)
            {
                known.Add(s.path);
            }

            int added = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/_Project/Levels" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (known.Add(path))
                {
                    scenes.Add(new EditorBuildSettingsScene(path, true));
                    added++;
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
            Debug.Log("[World] Added " + added + " world scenes to the build settings (central file: coordinate with lead-architecture).");
        }

        public static FacilityLayout LoadLayout()
        {
            TextAsset asset = AssetDatabase.LoadAssetAtPath<TextAsset>(LayoutAssetPath);
            if (asset == null)
            {
                throw new FileNotFoundException("Facility layout not found", LayoutAssetPath);
            }

            return FacilityLayoutReader.Parse(asset.text);
        }

        public static string GenerateZone(FacilityLayout layout, ZoneDefinition zone)
        {
            EnsureFolder(SceneFolder);
            EnsureFolder(MaterialFolder);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var root = new GameObject(LevelStreamingService.GreyboxPrefix + zone.ScenePrefix);
            var geometry = Child(root, "Geometry");
            var lights = Child(root, "Lights (active zone only)");
            var doors = Child(root, "Doors");
            var markers = Child(root, "Markers");
            var audio = Child(root, "Audio");

            foreach (RoomDefinition room in layout.GetRoomsInZone(zone.Id))
            {
                BuildRoom(layout, zone, room, geometry, lights, audio);
            }

            foreach (ConnectionDefinition connection in layout.Connections)
            {
                if (layout.TryGetRoom(connection.RoomA, out RoomDefinition a) && a.ZoneId == zone.Id &&
                    layout.TryGetRoom(connection.RoomB, out RoomDefinition b))
                {
                    BuildConnectionMarker(connection, a, b, doors);
                }
            }

            foreach (SpawnDefinition spawn in layout.Spawns)
            {
                if (layout.TryGetRoom(spawn.RoomId, out RoomDefinition room) && room.ZoneId == zone.Id)
                {
                    var go = Child(markers, spawn.Id);
                    go.transform.position = spawn.HasPosition
                        ? new Vector3(spawn.X, spawn.Y, spawn.Z)
                        : new Vector3(room.Rect.CenterX, room.Floor, room.Rect.CenterZ);
                    go.transform.rotation = Quaternion.Euler(0f, spawn.YawDegrees, 0f);
                    go.AddComponent<SpawnPoint>().EditorConfigure(spawn.Id);
                }
            }

            const int triggerLayer = GameLayers.Trigger;
            foreach (TriggerDefinition trigger in layout.Triggers)
            {
                if (layout.TryGetRoom(trigger.RoomId, out RoomDefinition room) && room.ZoneId == zone.Id)
                {
                    var go = Child(markers, trigger.Id);
                    float height = Math.Min(room.Height, 3f);
                    go.transform.position = new Vector3(room.Rect.CenterX, room.Floor + height * 0.5f, room.Rect.CenterZ);
                    go.layer = triggerLayer;

                    BoxCollider box = go.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.size = new Vector3(Math.Max(1f, room.Rect.Width - 1f), height, Math.Max(1f, room.Rect.Depth - 1f));
                    go.AddComponent<StoryTriggerVolume>().EditorConfigure(trigger.Id);
                }
            }

            foreach (CheckpointDefinition checkpoint in layout.Checkpoints)
            {
                if (layout.TryGetRoom(checkpoint.RoomId, out RoomDefinition room) && room.ZoneId == zone.Id)
                {
                    var go = Child(markers, checkpoint.Id);
                    float height = Math.Min(room.Height, 3f);
                    go.transform.position = new Vector3(room.Rect.CenterX, room.Floor + height * 0.5f, room.Rect.CenterZ);
                    go.layer = triggerLayer;

                    BoxCollider box = go.AddComponent<BoxCollider>();
                    box.isTrigger = true;
                    box.size = new Vector3(Math.Max(1f, room.Rect.Width - 1f), height, Math.Max(1f, room.Rect.Depth - 1f));
                    go.AddComponent<CheckpointVolume>().EditorConfigure(checkpoint.Id, checkpoint.ForceSave);
                }
            }

            foreach (PatrolRouteDefinition route in layout.Routes)
            {
                if (route.ZoneId != zone.Id)
                {
                    continue;
                }

                var points = new Vector3[route.Points.Count];
                for (int i = 0; i < points.Length; i++)
                {
                    points[i] = new Vector3(route.Points[i].X, route.Points[i].Y, route.Points[i].Z);
                }

                Child(markers, route.Id).AddComponent<PatrolRouteMarker>().EditorConfigure(route.Id, route.Loop, points);
            }

            foreach (RoomDefinition room in layout.GetRoomsInZone(zone.Id))
            {
                if (room.HasTag("hiding"))
                {
                    // Socket for gameplay-ai's hide prefab (locker, bed, shelf); placed in the room corner away from the door line.
                    var socket = Child(markers, "HideSocket " + room.Id);
                    socket.transform.position = new Vector3(room.Rect.X1 - 0.8f, room.Floor, room.Rect.Z1 - 0.8f);
                }
            }

            NavMeshSurface surface = root.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;

            root.AddComponent<ZoneSceneRoot>().EditorConfigure(zone.Id, new[] { lights });

            string path = SceneFolder + "/" + LevelStreamingService.GreyboxPrefix + zone.ScenePrefix + ".unity";
            EditorSceneManager.SaveScene(scene, path);
            return path;
        }

        private static void BuildRoom(FacilityLayout layout, ZoneDefinition zone, RoomDefinition room, GameObject geometry, GameObject lights, GameObject audio)
        {
            layout.TryGetLightingProfile(room.LightingId, out LightingProfileDefinition profile);
            var roomRoot = Child(geometry, room.Id);
            roomRoot.AddComponent<RoomMarker>().EditorConfigure(room.Id, room.LightingId, profile != null ? profile.FogDensity : 0f, true);

            Material shell = GetMaterial("GB_M_" + room.Type, RoomTypeColor(room.Type));
            Material floor = GetMaterial("GB_M_" + room.Type + "_Floor", RoomTypeColor(room.Type) * 0.6f);
            foreach (BlockoutBox box in BlockoutGeometry.BuildRoomShell(layout, room))
            {
                Material material = box.Part == BlockoutPart.Floor ? floor : box.Part == BlockoutPart.Landing ? GetMaterial("GB_M_Stair", new Color(0.85f, 0.75f, 0.2f)) : shell;
                GameObject part = CreateBox(roomRoot, box.Part.ToString(), box, material);
                string surface = box.Part == BlockoutPart.Floor ? room.FloorSurface : box.Part == BlockoutPart.Landing ? "surface.metal_grate" : room.WallSurface;
                part.GetComponent<BoxCollider>().sharedMaterial = PhysicsMaterialLibrary.Get(surface);
            }

            if (room.Type == "stairwell" && StairwellPlanner.TryPlan(layout, room, out StairwellPlan plan, out _))
            {
                CreateRamp(roomRoot, "Flight Lower", plan.LowerFlight);
                CreateRamp(roomRoot, "Flight Upper", plan.UpperFlight);
            }

            if (profile != null)
            {
                BuildRoomLights(zone, room, profile, lights);
            }

            if (PreviewReverb)
            {
                // Editor preview only (#116): in the game story-audio applies room acoustics per audiozone.* (ADR-030).
                var reverb = Child(audio, "GB_PreviewReverb " + room.Id);
                reverb.tag = "EditorOnly";
                reverb.transform.position = new Vector3(room.Rect.CenterX, room.Floor + Math.Min(room.Height, 3f) * 0.5f, room.Rect.CenterZ);
                AudioReverbZone zoneReverb = reverb.AddComponent<AudioReverbZone>();
                float radius = Math.Max(room.Rect.Width, room.Rect.Depth) * 0.5f;
                zoneReverb.reverbPreset = ReverbFor(room);
                zoneReverb.minDistance = radius * 0.7f;
                zoneReverb.maxDistance = radius + 2f;
            }
        }

        private static void BuildRoomLights(ZoneDefinition zone, RoomDefinition room, LightingProfileDefinition profile, GameObject lights)
        {
            bool hasGrid = zone.GridId.Length > 0;
            if (!profile.Powered.IsLit && !(hasGrid && profile.Unpowered.IsLit))
            {
                return;
            }

            var group = Child(lights, "Lights " + room.Id);
            var mainLights = new List<Light>();
            var emergencyLights = new List<Light>();
            float y = room.Type == "exterior" ? room.Floor + 6f : room.Ceiling - 0.3f;

            if (profile.Powered.IsLit)
            {
                int nx = Math.Max(1, Math.Min(MaxLightsPerRoom, (int)Math.Ceiling(room.Rect.Width / LightSpacing)));
                int nz = Math.Max(1, Math.Min(MaxLightsPerRoom / nx, (int)Math.Ceiling(room.Rect.Depth / LightSpacing)));
                for (int ix = 0; ix < nx; ix++)
                {
                    for (int iz = 0; iz < nz; iz++)
                    {
                        float x = room.Rect.X0 + room.Rect.Width * (ix + 0.5f) / nx;
                        float z = room.Rect.Z0 + room.Rect.Depth * (iz + 0.5f) / nz;
                        Light light = CreateLight(group, "Main", new Vector3(x, y, z), profile.Powered, room);
                        mainLights.Add(light);
                        if (profile.Powered.Flicker != "none" && ix == 0 && iz == 0)
                        {
                            light.gameObject.AddComponent<FaultyLight>(); // Mode set below via SerializedObject.
                            SetFlickerMode(light.gameObject.GetComponent<FaultyLight>(), profile.Powered.Flicker);
                        }
                    }
                }
            }

            if (hasGrid && profile.Unpowered.IsLit)
            {
                Vector3 position = new Vector3(room.Rect.X0 + 0.4f, room.Floor + Math.Min(2.4f, room.Height - 0.3f), room.Rect.CenterZ);
                emergencyLights.Add(CreateLight(group, "Emergency", position, profile.Unpowered, room));
            }

            if (hasGrid)
            {
                group.AddComponent<PoweredLightGroup>().EditorConfigure(zone.GridId, mainLights.ToArray(), emergencyLights.ToArray());
            }
        }

        private static Light CreateLight(GameObject parent, string name, Vector3 position, LightSpec spec, RoomDefinition room)
        {
            var go = Child(parent, name);
            go.transform.position = position;
            Light light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(spec.R, spec.G, spec.B);
            light.intensity = spec.Intensity;
            light.range = Math.Max(4f, Math.Min(LightSpacing * 1.2f, Math.Max(room.Rect.Width, room.Rect.Depth) * 0.9f));
            light.shadows = LightShadows.None; // Shadow budget is assigned during the lighting pass (docs/systems/world.md §7.2).
            light.lightmapBakeType = LightmapBakeType.Realtime;
            return light;
        }

        private static void SetFlickerMode(FaultyLight light, string flicker)
        {
            var serialized = new SerializedObject(light);
            SerializedProperty mode = serialized.FindProperty("_mode");
            if (mode != null)
            {
                mode.enumValueIndex = flicker == "dying" ? (int)FlickerMode.Dying : flicker == "unstable" ? (int)FlickerMode.Unstable : (int)FlickerMode.Sputter;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        private static void BuildConnectionMarker(ConnectionDefinition connection, RoomDefinition a, RoomDefinition b, GameObject doors)
        {
            var go = Child(doors, connection.Id);
            WorldPoint anchor = ZoneGraph.GetConnectionAnchor(a, b, connection);
            go.transform.position = new Vector3(anchor.X, anchor.Y, anchor.Z);
            Material material = MarkerMaterial(connection);

            if (connection.IsNonSpatial)
            {
                return; // Scene transition: handled by story-audio/session flow, no geometry.
            }

            if (connection.IsVertical)
            {
                float top = Math.Max(a.Floor, b.Floor);
                float bottom = Math.Min(a.Floor, b.Floor);
                float size = connection.Type == ConnectionType.Elevator ? 2.4f : 0.8f;
                var shaft = new BlockoutBox(BlockoutPart.Wall, new WorldPoint(anchor.X, (top + bottom) * 0.5f, anchor.Z), size, top - bottom, size);
                GameObject marker = CreateBox(go, connection.Type + " (marker)", shaft, material);
                UnityEngine.Object.DestroyImmediate(marker.GetComponent<BoxCollider>()); // Traversal is an interaction, not geometry.
                return;
            }

            FacilityLayout.TryGetSharedEdge(a, b, out SharedEdge edge);
            float width = ConnectionTypes.OpeningWidth(connection.Type);
            float height = ConnectionTypes.OpeningHeight(connection.Type);
            float depth = BlockoutGeometry.WallThickness * 2f + 0.1f;
            const float Post = 0.12f;

            // Forward points from a to b.
            float sign = edge.AlongX ? Math.Sign(b.Rect.CenterZ - a.Rect.CenterZ) : Math.Sign(b.Rect.CenterX - a.Rect.CenterX);
            go.transform.rotation = edge.AlongX
                ? Quaternion.LookRotation(new Vector3(0f, 0f, sign))
                : Quaternion.LookRotation(new Vector3(sign, 0f, 0f));

            BlockoutBox Frame(float along, float y, float sizeAlong, float sizeY) => edge.AlongX
                ? new BlockoutBox(BlockoutPart.Wall, new WorldPoint(anchor.X + along, anchor.Y + y, anchor.Z), sizeAlong, sizeY, depth)
                : new BlockoutBox(BlockoutPart.Wall, new WorldPoint(anchor.X, anchor.Y + y, anchor.Z + along), depth, sizeY, sizeAlong);

            PhysicsMaterial doorSurface = PhysicsMaterialLibrary.Get("surface.door");
            CreateBox(go, "Frame L", Frame(-width * 0.5f - Post * 0.5f, height * 0.5f, Post, height), material).GetComponent<BoxCollider>().sharedMaterial = doorSurface;
            CreateBox(go, "Frame R", Frame(width * 0.5f + Post * 0.5f, height * 0.5f, Post, height), material).GetComponent<BoxCollider>().sharedMaterial = doorSurface;
            CreateBox(go, "Frame Top", Frame(0f, height + Post * 0.5f, width + Post * 2f, Post), material).GetComponent<BoxCollider>().sharedMaterial = doorSurface;

            var socket = Child(go, "DoorSocket");
            socket.transform.localPosition = Vector3.zero;
        }

        private static Material MarkerMaterial(ConnectionDefinition connection)
        {
            if (!connection.Requirement.IsEmpty)
            {
                return GetMaterial("GB_M_Door_Locked", new Color(0.85f, 0.15f, 0.12f));
            }

            if (connection.Reverse != ReverseRule.Same)
            {
                return GetMaterial("GB_M_Door_OneWay", new Color(0.95f, 0.55f, 0.1f));
            }

            return GetMaterial("GB_M_Door_Open", new Color(0.2f, 0.75f, 0.3f));
        }

        private static GameObject CreateBox(GameObject parent, string name, BlockoutBox box, Material material)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.position = new Vector3(box.Center.X, box.Center.Y, box.Center.Z);
            go.transform.localScale = new Vector3(box.SizeX, box.SizeY, box.SizeZ);
            go.GetComponent<MeshRenderer>().sharedMaterial = material;
            go.layer = GameLayers.WorldStatic;
            GameObjectUtility.SetStaticEditorFlags(go,
                StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccluderStatic | StaticEditorFlags.OccludeeStatic |
                StaticEditorFlags.ContributeGI | StaticEditorFlags.ReflectionProbeStatic);
            return go;
        }

        private static void CreateRamp(GameObject parent, string name, RampSegment ramp)
        {
            float run = ramp.Length;
            float slopeLength = (float)Math.Sqrt(run * run + ramp.Rise * ramp.Rise);
            float angle = (float)(Math.Atan2(ramp.Rise, run) * 180.0 / Math.PI);
            bool alongX = Math.Abs(ramp.To.X - ramp.From.X) > Math.Abs(ramp.To.Z - ramp.From.Z);
            float direction = alongX ? Math.Sign(ramp.To.X - ramp.From.X) : Math.Sign(ramp.To.Z - ramp.From.Z);

            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent.transform, false);
            go.transform.position = new Vector3(
                (ramp.From.X + ramp.To.X) * 0.5f,
                (ramp.From.Y + ramp.To.Y) * 0.5f - StairwellPlanner.SlabThickness * 0.5f,
                (ramp.From.Z + ramp.To.Z) * 0.5f);
            go.transform.rotation = alongX
                ? Quaternion.Euler(0f, 0f, angle * direction)
                : Quaternion.Euler(-angle * direction, 0f, 0f);
            go.transform.localScale = alongX
                ? new Vector3(slopeLength, StairwellPlanner.SlabThickness, ramp.Width)
                : new Vector3(ramp.Width, StairwellPlanner.SlabThickness, slopeLength);
            go.GetComponent<MeshRenderer>().sharedMaterial = GetMaterial("GB_M_Stair", new Color(0.85f, 0.75f, 0.2f));
            go.GetComponent<BoxCollider>().sharedMaterial = PhysicsMaterialLibrary.Get("surface.metal_grate");
            go.layer = GameLayers.WorldStatic;
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ContributeGI);
        }

        private static string Pascal(string value)
        {
            var parts = value.Split('_');
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] = parts[i].Length == 0 ? parts[i] : char.ToUpperInvariant(parts[i][0]) + parts[i].Substring(1);
            }

            return string.Join(string.Empty, parts);
        }

        private static GameObject Child(GameObject parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            return go;
        }

        private static Material GetMaterial(string name, Color color)
        {
            if (MaterialCache.TryGetValue(name, out Material cached) && cached != null)
            {
                return cached;
            }

            string path = MaterialFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                material = new Material(shader) { name = name };
                material.SetColor("_BaseColor", color);
                material.color = color;
                material.SetFloat("_Smoothness", 0.15f);
                AssetDatabase.CreateAsset(material, path);
            }

            MaterialCache[name] = material;
            return material;
        }

        private static Color RoomTypeColor(string type)
        {
            switch (type)
            {
                case "exterior": return new Color(0.32f, 0.38f, 0.30f);
                case "corridor": return new Color(0.62f, 0.62f, 0.60f);
                case "tunnel": return new Color(0.45f, 0.42f, 0.38f);
                case "office": return new Color(0.70f, 0.66f, 0.58f);
                case "medical":
                case "ward":
                case "morgue": return new Color(0.62f, 0.72f, 0.72f);
                case "lab":
                case "chamber": return new Color(0.55f, 0.62f, 0.75f);
                case "industrial":
                case "workshop":
                case "control": return new Color(0.58f, 0.52f, 0.42f);
                case "archive":
                case "vault": return new Color(0.60f, 0.52f, 0.40f);
                case "bedroom":
                case "lounge":
                case "cantine":
                case "kitchen":
                case "chapel":
                case "washroom": return new Color(0.72f, 0.60f, 0.52f);
                case "cell": return new Color(0.68f, 0.68f, 0.68f);
                case "cavern": return new Color(0.35f, 0.33f, 0.36f);
                case "stairwell": return new Color(0.55f, 0.58f, 0.52f);
                default: return new Color(0.6f, 0.6f, 0.6f);
            }
        }

        private static AudioReverbPreset ReverbFor(RoomDefinition room)
        {
            float size = Math.Max(room.Rect.Width, room.Rect.Depth);
            switch (room.Type)
            {
                case "exterior": return AudioReverbPreset.Forest;
                case "corridor": return AudioReverbPreset.Hallway;
                case "tunnel": return AudioReverbPreset.SewerPipe;
                case "stairwell": return AudioReverbPreset.StoneCorridor;
                case "washroom": return AudioReverbPreset.Bathroom;
                case "cavern": return AudioReverbPreset.Cave;
                case "archive": return AudioReverbPreset.Livingroom;
                case "bedroom": return AudioReverbPreset.Room;
                case "industrial": return size > 20f ? AudioReverbPreset.Hangar : AudioReverbPreset.StoneCorridor;
                case "atrium":
                case "cantine": return AudioReverbPreset.Auditorium;
                case "cell":
                case "chamber": return AudioReverbPreset.PaddedCell;
                default: return size > 14f ? AudioReverbPreset.Stoneroom : AudioReverbPreset.Room;
            }
        }

        /// <summary>Creates the folder chain under Assets/ if missing (shared with other world editor tools).</summary>
        public static void EnsureFolderPublic(string path) => EnsureFolder(path);

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            if (!string.IsNullOrEmpty(parent))
            {
                EnsureFolder(parent);
            }

            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
