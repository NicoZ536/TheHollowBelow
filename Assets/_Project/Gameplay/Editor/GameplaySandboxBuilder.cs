using System.Collections.Generic;
using HollowBelow.AI;
using HollowBelow.AI.Engine;
using HollowBelow.Gameplay.Doors;
using HollowBelow.Gameplay.Engine;
using HollowBelow.Gameplay.Hiding;
using HollowBelow.Gameplay.Items;
using HollowBelow.Gameplay.Puzzles;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;

namespace HollowBelow.Gameplay.EditorTools
{
    /// <summary>
    /// Builds the greybox player rig prefab and a self-contained gameplay test scene (all GB_ assets, ASSET_PIPELINE
    /// greybox rule) so every gameplay-ai system can be tried in the editor without the real levels:
    /// movement/stealth, doors (normal, keycard, jammed), drawer, pickups, document + knowledge, body search, locker,
    /// seat, fuse box powering an electric door, keypad with code document, save point, checkpoint, Hunter + Listener.
    /// </summary>
    public static class GameplaySandboxBuilder
    {
        private const string Root = "Assets/_Project/Gameplay/Sandbox";
        private const string AiData = "Assets/_Project/AI/Data";
        /// <summary>Rendering's light profile (#124); generated in the editor via Hollow Below > Rendering > Generate LightProfile Prefabs.</summary>
        private const string FlashlightProfilePath = "Assets/_Project/Rendering/Prefabs/LightProfiles/LP_Flashlight.prefab";
        private const string ControlsPath = "Assets/_Project/Gameplay/Input/HollowBelowControls.inputactions";
        private const int PlayerLayer = HollowBelow.Contracts.Ids.GameLayers.Player;
        private const int EnemyLayer = HollowBelow.Contracts.Ids.GameLayers.Enemy;
        private const int InteractableLayer = HollowBelow.Contracts.Ids.GameLayers.Interactable;
        private const int WorldStaticLayer = HollowBelow.Contracts.Ids.GameLayers.WorldStatic;
        private const int TriggersLayer = HollowBelow.Contracts.Ids.GameLayers.Trigger;

        [MenuItem("Hollow Below/Gameplay/Create Player Rig Prefab")]
        public static GameObject CreatePlayerRigPrefab()
        {
            EnsureFolder(Root);
            GameObject rig = BuildPlayerRig();
            string path = Root + "/GB_PlayerRig.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(rig, path);
            Object.DestroyImmediate(rig);
            Debug.Log("[Gameplay] Player rig prefab written to " + path, prefab);
            return prefab;
        }

        [MenuItem("Hollow Below/Gameplay/Build Gameplay Test Scene")]
        public static void BuildTestScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            EnsureFolder(Root);
            EnsureFolder(AiData);
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var lightGo = new GameObject("GB_MoonLight");
            Light moon = lightGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            moon.intensity = 0.05f;
            moon.color = new Color(0.55f, 0.6f, 0.75f);
            lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            var services = new GameObject("GB_SandboxServices").AddComponent<SandboxWorldServices>();
            services.name = "GB_SandboxServices";

            var level = new GameObject("GB_Level");
            BuildGeometry(level.transform);
            BuildInteractables(level.transform);

            GameObject player = BuildPlayerRig();
            player.transform.position = new Vector3(0f, 0.05f, -8f);

            NavMeshSurface surface = level.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.layerMask = 1 << WorldStaticLayer;
            surface.BuildNavMesh();

            BuildEnemies();

            string path = Root + "/GB_GameplaySandbox.unity";
            EditorSceneManager.SaveScene(scene, path);
            Debug.Log("[Gameplay] Test scene written to " + path + ". Press Play: WASD/mouse, Shift sprint, C crouch, Alt sneak, E use, F flashlight, H heal, RMB hold breath.");
        }

        private static GameObject BuildPlayerRig()
        {
            var rig = new GameObject("GB_PlayerRig") { layer = PlayerLayer };
            CharacterController cc = rig.AddComponent<CharacterController>();
            cc.radius = 0.3f;
            cc.height = 1.8f;
            cc.center = new Vector3(0f, 0.9f, 0f);
            cc.stepOffset = 0.35f;
            cc.slopeLimit = 50f;

            PlayerInputReader reader = rig.AddComponent<PlayerInputReader>();
            SetRef(reader, "_actions", AssetDatabase.LoadAssetAtPath<InputActionAsset>(ControlsPath));

            var pivot = new GameObject("CameraPivot");
            pivot.transform.SetParent(rig.transform, false);
            pivot.transform.localPosition = new Vector3(0f, 1.68f, 0f);
            var camGo = new GameObject("PlayerCamera") { tag = "MainCamera" };
            camGo.transform.SetParent(pivot.transform, false);
            Camera cam = camGo.AddComponent<Camera>();
            cam.nearClipPlane = 0.05f;
            cam.fieldOfView = 70f;
            camGo.AddComponent<AudioListener>();

            GameObject flashGo = CreateFlashlight(rig.transform, out Light spot);
            FlashlightController flashlight = flashGo.AddComponent<FlashlightController>();
            SetRef(flashlight, "_light", spot);
            SetRef(flashlight, "_follow", camGo.transform);

            PlayerCameraRig cameraRig = rig.AddComponent<PlayerCameraRig>();
            SetRef(cameraRig, "_pivot", pivot.transform);
            SetRef(cameraRig, "_camera", cam);

            PlayerController controller = rig.AddComponent<PlayerController>();
            SetRef(controller, "_cameraRig", cameraRig);
            SetRef(controller, "_flashlightView", flashlight);
            rig.AddComponent<PlayerInteractor>();
            rig.AddComponent<PlayerHidingDriver>();
            rig.AddComponent<ItemInspector>();
            rig.AddComponent<EquipmentController>();
            rig.AddComponent<GameplayContentLoader>();
            rig.AddComponent<AIContentLoader>();

            var hudGo = new GameObject("HUD");
            hudGo.transform.SetParent(rig.transform, false);
            UIDocument document = hudGo.AddComponent<UIDocument>();
            document.panelSettings = HudPanelSettings();
            // ThemedDocument (rendering-performance, docs/systems/ui.md §2) applies ui scale/contrast/CVD classes.
            // Added by type name: gameplay assemblies must not reference HollowBelow.UI.
            System.Type themed = System.Type.GetType("HollowBelow.UI.ThemedDocument, HollowBelow.UI");
            if (themed != null)
            {
                hudGo.AddComponent(themed);
            }
            else
            {
                Debug.LogWarning("[Gameplay] HollowBelow.UI.ThemedDocument not found; the HUD will not follow ui scale/contrast settings.");
            }

            hudGo.AddComponent<GameplayHud>();
            return rig;
        }

        /// <summary>
        /// The shared reference panel settings of the UI theme (R-08) when generated (Hollow Below → UI → Generate Theme Assets);
        /// otherwise greybox settings that use HollowBelowTheme.tss (or any runtime theme) so text renders.
        /// </summary>
        private static PanelSettings HudPanelSettings()
        {
            var shared = AssetDatabase.LoadAssetAtPath<PanelSettings>("Assets/_Project/UI/Theme/HB_PanelSettings.asset");
            if (shared != null)
            {
                return shared;
            }

            string path = Root + "/GB_HudPanelSettings.asset";
            var settings = AssetDatabase.LoadAssetAtPath<PanelSettings>(path);
            if (settings != null)
            {
                return settings;
            }

            settings = ScriptableObject.CreateInstance<PanelSettings>();
            settings.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            settings.referenceResolution = new Vector2Int(1920, 1080);
            settings.match = 0.5f;
            var theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>("Assets/_Project/UI/Theme/HollowBelowTheme.tss");
            string[] themes = theme == null ? AssetDatabase.FindAssets("t:ThemeStyleSheet") : System.Array.Empty<string>();
            if (theme == null && themes.Length > 0)
            {
                theme = AssetDatabase.LoadAssetAtPath<ThemeStyleSheet>(AssetDatabase.GUIDToAssetPath(themes[0]));
            }

            if (theme != null)
            {
                settings.themeStyleSheet = theme;
            }
            else
            {
                Debug.LogWarning("[Gameplay] No ThemeStyleSheet in the project: create one (Assets > Create > UI Toolkit > Default Runtime Theme File) and assign it to " + path + ".");
            }

            AssetDatabase.CreateAsset(settings, path);
            AssetDatabase.SaveAssets();
            return settings;
        }

        private static void BuildGeometry(Transform parent)
        {
            // Floor 30 x 30 m, a corridor (x -2..2) north to south and two side rooms.
            Block(parent, "Floor", new Vector3(0f, -0.1f, 0f), new Vector3(30f, 0.2f, 30f));
            Block(parent, "Ceiling", new Vector3(0f, 3.1f, 0f), new Vector3(30f, 0.2f, 30f));
            Block(parent, "Wall_N", new Vector3(0f, 1.5f, 15f), new Vector3(30f, 3f, 0.3f));
            Block(parent, "Wall_S", new Vector3(0f, 1.5f, -15f), new Vector3(30f, 3f, 0.3f));
            Block(parent, "Wall_E", new Vector3(15f, 1.5f, 0f), new Vector3(0.3f, 3f, 30f));
            Block(parent, "Wall_W", new Vector3(-15f, 1.5f, 0f), new Vector3(0.3f, 3f, 30f));

            // Corridor walls with door gaps at z = 0 (east room) and z = 6 (west room).
            Block(parent, "Corridor_E_South", new Vector3(2f, 1.5f, -7.75f), new Vector3(0.3f, 3f, 14.5f));
            Block(parent, "Corridor_E_North", new Vector3(2f, 1.5f, 7.75f), new Vector3(0.3f, 3f, 14.5f));
            Block(parent, "Corridor_W_South", new Vector3(-2f, 1.5f, -4.75f), new Vector3(0.3f, 3f, 20.5f));
            Block(parent, "Corridor_W_North", new Vector3(-2f, 1.5f, 10.75f), new Vector3(0.3f, 3f, 8.5f));
            Block(parent, "Lintel_E", new Vector3(2f, 2.6f, 0f), new Vector3(0.3f, 0.8f, 1f));
            Block(parent, "Lintel_W", new Vector3(-2f, 2.6f, 6f), new Vector3(0.3f, 0.8f, 1f));

            var lampGo = new GameObject("GB_CorridorLamp");
            lampGo.transform.SetParent(parent, false);
            lampGo.transform.localPosition = new Vector3(0f, 2.8f, 4f);
            Light lamp = lampGo.AddComponent<Light>();
            lamp.type = LightType.Point;
            lamp.range = 7f;
            lamp.intensity = 1.2f;
            lamp.color = new Color(1f, 0.85f, 0.6f);
            lampGo.AddComponent<AILightSource>();
        }

        private static void BuildInteractables(Transform parent)
        {
            // East room door (normal), west room door (electric: needs the fuse box).
            Door(parent, "door.gb_east_room", new Vector3(2f, 0f, -0.5f), OpenableLock.None, string.Empty, string.Empty);
            Door(parent, "door.gb_west_lab", new Vector3(-2f, 0f, 5.5f), OpenableLock.None, string.Empty, "grid.gb_lab");
            // Test doors set against the outer walls (lock mechanics only; they open onto the wall).
            Door(parent, "door.gb_storage", new Vector3(6f, 0f, 14.6f), OpenableLock.Key, ItemIds.KeycardLevel1, string.Empty, rotateY: 90f);
            Door(parent, "door.gb_jammed", new Vector3(10f, 0f, -14.6f), OpenableLock.Jammed, string.Empty, string.Empty, rotateY: 90f);

            Pickup(parent, "pickup.gb_battery_1", ItemIds.Battery, new Vector3(0.8f, 0.9f, -4f));
            Pickup(parent, "pickup.gb_fuse_1", ItemIds.Fuse, new Vector3(8f, 0.9f, 4f));
            Pickup(parent, "pickup.gb_fuse_2", ItemIds.Fuse, new Vector3(12f, 0.9f, -6f));
            Pickup(parent, "pickup.gb_keycard_1", ItemIds.KeycardLevel1, new Vector3(9f, 0.9f, -10f));
            Pickup(parent, "pickup.gb_crowbar", ItemIds.Crowbar, new Vector3(-8f, 0.9f, 12f));
            Pickup(parent, "pickup.gb_medkit", ItemIds.Medkit, new Vector3(-0.8f, 0.9f, 10f));

            Table(parent, new Vector3(0.8f, 0f, -4f));
            Table(parent, new Vector3(8f, 0f, 4f));
            Table(parent, new Vector3(-0.8f, 0f, 10f));

            DocumentInteractable doc = Interactable<DocumentInteractable>(parent, "GB_Note_KeypadCode", "doc.gb_keypad_note", new Vector3(11f, 0.9f, 2f), new Vector3(0.3f, 0.02f, 0.4f));
            SetList(doc, "_unlocksKnowledge", new[] { "info.gb_keypad_code" });
            SetString(doc, "_contentId", "doc.gb_keypad_note");
            Table(parent, new Vector3(11f, 0f, 2f));

            SearchableInteractable body = Interactable<SearchableInteractable>(parent, "GB_Body", "container.gb_body_guard", new Vector3(6f, 0.15f, -8f), new Vector3(0.6f, 0.3f, 1.8f));
            SetBool(body, "_isBody", true);
            var bodySo = new SerializedObject(body);
            SerializedProperty contents = bodySo.FindProperty("_contents");
            contents.arraySize = 2;
            contents.GetArrayElementAtIndex(0).FindPropertyRelative("ItemId").stringValue = ItemIds.Bandage;
            contents.GetArrayElementAtIndex(0).FindPropertyRelative("Count").intValue = 2;
            contents.GetArrayElementAtIndex(1).FindPropertyRelative("ItemId").stringValue = ItemIds.Battery;
            contents.GetArrayElementAtIndex(1).FindPropertyRelative("Count").intValue = 1;
            bodySo.ApplyModifiedPropertiesWithoutUndo();

            HidingSpotInteractable locker = Interactable<HidingSpotInteractable>(parent, "GB_Locker", "hide.gb_locker", new Vector3(14f, 1f, 8f), new Vector3(0.8f, 2f, 0.6f));
            // Anchors are siblings (not children of the scaled cube) with world positions.
            Transform view = Anchor(parent, "GB_Locker_View", new Vector3(14f, 1.6f, 8f), -90f);
            Transform exit = Anchor(parent, "GB_Locker_Exit", new Vector3(13f, 0f, 8f), -90f);
            Transform search = Anchor(parent, "GB_Locker_SearchPoint", new Vector3(12.9f, 0f, 8f), 90f);
            SetRef(locker, "_viewAnchor", view);
            SetRef(locker, "_exitPoint", exit);
            SetRef(locker, "_searchPoint", search);

            SavePointInteractable save = Interactable<SavePointInteractable>(parent, "GB_SavePoint", "savepoint.gb_intercom", new Vector3(-1.85f, 1.4f, -10f), new Vector3(0.1f, 0.4f, 0.3f));
            save.name = "GB_SavePoint";

            var checkpoint = GameObject.CreatePrimitive(PrimitiveType.Cube);
            checkpoint.name = "GB_CheckpointTrigger";
            checkpoint.layer = TriggersLayer;
            checkpoint.transform.SetParent(parent, false);
            checkpoint.transform.localPosition = new Vector3(0f, 1.5f, -1f);
            checkpoint.transform.localScale = new Vector3(3.6f, 3f, 0.5f);
            Object.DestroyImmediate(checkpoint.GetComponent<MeshRenderer>());
            checkpoint.GetComponent<Collider>().isTrigger = true;
            CheckpointTrigger trigger = checkpoint.AddComponent<CheckpointTrigger>();
            SetString(trigger, "_checkpointId", "checkpoint.gb_corridor");

            // Fuse box: slot 0 good, slot 1 burnt, slot 2 empty -> powers grid.gb_lab (west lab door).
            var fuseRoot = new GameObject("GB_FuseBox");
            fuseRoot.transform.SetParent(parent, false);
            fuseRoot.transform.localPosition = new Vector3(14.8f, 1.3f, -2f);
            FuseBoxBehaviour fuseBox = fuseRoot.AddComponent<FuseBoxBehaviour>();
            SetString(fuseBox, "_puzzleId", "puzzle.gb_fusebox");
            var so = new SerializedObject(fuseBox);
            SerializedProperty grids = so.FindProperty("_outcome.PowerGridsOn");
            grids.arraySize = 1;
            grids.GetArrayElementAtIndex(0).stringValue = "grid.gb_lab";
            so.ApplyModifiedPropertiesWithoutUndo();
            for (int i = 0; i < 3; i++)
            {
                Control(fuseRoot.transform, fuseBox, "Slot" + i + "_Remove", FuseBoxBehaviour.ActionRemove, i, new Vector3(0f, 0.25f, -0.3f + i * 0.3f));
                Control(fuseRoot.transform, fuseBox, "Slot" + i + "_Insert", FuseBoxBehaviour.ActionInsert, i, new Vector3(-0.05f, 0.25f, -0.3f + i * 0.3f));
            }

            Control(fuseRoot.transform, fuseBox, "MainBreaker", FuseBoxBehaviour.ActionBreaker, 0, new Vector3(0f, -0.25f, 0f));

            // Keypad (code 2741 from the note) opening the storage room 2 door.
            var keypadRoot = new GameObject("GB_Keypad");
            keypadRoot.transform.SetParent(parent, false);
            keypadRoot.transform.localPosition = new Vector3(-1.85f, 1.3f, 13f);
            KeypadBehaviour keypad = keypadRoot.AddComponent<KeypadBehaviour>();
            SetString(keypad, "_puzzleId", "puzzle.gb_keypad");
            SetString(keypad, "_code", "2741");
            SetList(keypad, "_fragmentKnowledge", new[] { "info.gb_keypad_code" });
            Door(parent, "door.gb_vault", new Vector3(-6f, 0f, 14.6f), OpenableLock.Sealed, string.Empty, string.Empty, rotateY: 90f);
            var keypadSo = new SerializedObject(keypad);
            SerializedProperty opens = keypadSo.FindProperty("_outcome.OpenOpenables");
            opens.arraySize = 1;
            opens.GetArrayElementAtIndex(0).stringValue = "door.gb_vault";
            keypadSo.ApplyModifiedPropertiesWithoutUndo();
            for (int d = 0; d <= 9; d++)
            {
                int row = d == 0 ? 3 : (d - 1) / 3;
                int col = d == 0 ? 1 : (d - 1) % 3;
                Control(keypadRoot.transform, keypad, "Key" + d, KeypadBehaviour.ActionDigit, d, new Vector3(0f, 0.15f - row * 0.08f, -0.08f + col * 0.08f), 0.06f);
            }

            Control(keypadRoot.transform, keypad, "KeyClear", KeypadBehaviour.ActionClear, 0, new Vector3(0f, -0.09f, -0.08f), 0.06f);
            Control(keypadRoot.transform, keypad, "KeyEnter", KeypadBehaviour.ActionEnter, 0, new Vector3(0f, -0.09f, 0.08f), 0.06f);
        }

        private static void BuildEnemies()
        {
            EnemyArchetypeAsset hunter = Archetype("ENEMY_Hunter", "enemy.hunter", CreatureProfile.DefaultHunter());
            EnemyArchetypeAsset listener = Archetype("ENEMY_Listener", "enemy.listener", CreatureProfile.DefaultListener());
            Archetype("ENEMY_Watcher", "enemy.watcher", CreatureProfile.DefaultWatcher());

            Enemy("GB_Hunter", "enemy.hunter", hunter, new Vector3(0f, 0f, 12f), "sfx.hunter",
                new[] { new Vector3(0f, 0f, 12f), new Vector3(0f, 0f, -12f), new Vector3(8f, 0f, 10f), new Vector3(8f, 0f, -12f) });
            Enemy("GB_Listener", "enemy.listener", listener, new Vector3(-9f, 0f, 9f), "sfx.listener",
                new[] { new Vector3(-9f, 0f, 9f), new Vector3(-12f, 0f, 2f), new Vector3(-6f, 0f, 12f) });
        }

        private static void Enemy(string name, string id, EnemyArchetypeAsset archetype, Vector3 position, string cuePrefix, Vector3[] route)
        {
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = name;
            body.layer = EnemyLayer;
            body.transform.position = position + Vector3.up;
            NavMeshAgent agent = body.AddComponent<NavMeshAgent>();
            agent.baseOffset = 1f;
            agent.radius = 0.35f;
            agent.height = 2f;
            agent.angularSpeed = 300f;
            agent.acceleration = 10f;
            EnemyController controller = body.AddComponent<EnemyController>();
            SetString(controller, "_enemyId", id);
            SetRef(controller, "_archetype", archetype);
            SetString(controller, "_cuePrefix", cuePrefix);

            var routeGo = new GameObject(name + "_Route");
            foreach (Vector3 p in route)
            {
                var wp = new GameObject("Waypoint");
                wp.transform.SetParent(routeGo.transform, false);
                wp.transform.position = p;
            }

            SetRef(controller, "_route", routeGo.AddComponent<PatrolRouteComponent>());
        }

        private static EnemyArchetypeAsset Archetype(string fileName, string id, CreatureProfile profile)
        {
            string path = AiData + "/" + fileName + ".asset";
            var asset = AssetDatabase.LoadAssetAtPath<EnemyArchetypeAsset>(path);
            if (asset != null)
            {
                return asset;
            }

            asset = ScriptableObject.CreateInstance<EnemyArchetypeAsset>();
            asset.ArchetypeId = id;
            asset.Profile = profile;
            AssetDatabase.CreateAsset(asset, path);
            AssetDatabase.SaveAssets();
            return asset;
        }

        private static void Door(Transform parent, string id, Vector3 position, OpenableLock lockKind, string key, string grid, float rotateY = 0f)
        {
            var hinge = new GameObject("GB_Door_" + id);
            hinge.transform.SetParent(parent, false);
            hinge.transform.localPosition = position;
            hinge.transform.localRotation = Quaternion.Euler(0f, rotateY, 0f);
            GameObject panel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            panel.name = "Panel";
            panel.layer = InteractableLayer;
            panel.transform.SetParent(hinge.transform, false);
            panel.transform.localPosition = new Vector3(0f, 1.05f, 0.5f);
            panel.transform.localScale = new Vector3(0.06f, 2.1f, 1f);
            NavMeshObstacle obstacle = panel.AddComponent<NavMeshObstacle>();
            obstacle.carving = false;
            OpenableInteractable door = hinge.AddComponent<OpenableInteractable>();
            SetString(door, "_id", id);
            SetRef(door, "_moving", hinge.transform);
            SetRef(door, "_focusPoint", panel.transform);
            SetRef(door, "_obstacle", obstacle);
            var so = new SerializedObject(door);
            so.FindProperty("_lock").enumValueIndex = (int)lockKind;
            so.FindProperty("_keyItemId").stringValue = key;
            so.FindProperty("_powerGridId").stringValue = grid;
            so.FindProperty("_breakable").boolValue = lockKind == OpenableLock.Jammed;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Pickup(Transform parent, string id, string itemId, Vector3 position)
        {
            PickupInteractable pickup = Interactable<PickupInteractable>(parent, "GB_" + itemId, id, position + Vector3.up * 0.05f, new Vector3(0.15f, 0.1f, 0.15f));
            SetString(pickup, "_itemId", itemId);
        }

        private static T Interactable<T>(Transform parent, string name, string id, Vector3 position, Vector3 size) where T : InteractableBehaviour
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = InteractableLayer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
            T component = go.AddComponent<T>();
            SetString(component, "_id", id);
            return component;
        }

        private static void Control(Transform parent, PuzzleBehaviour puzzle, string name, int action, int index, Vector3 localPosition, float size = 0.12f)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.layer = InteractableLayer;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPosition;
            go.transform.localScale = Vector3.one * size;
            PuzzleControlInteractable control = go.AddComponent<PuzzleControlInteractable>();
            SetRef(control, "_puzzle", puzzle);
            var so = new SerializedObject(control);
            so.FindProperty("_action").intValue = action;
            so.FindProperty("_index").intValue = index;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Block(Transform parent, string name, Vector3 position, Vector3 size)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "GB_" + name;
            go.layer = WorldStaticLayer;
            go.isStatic = true;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = size;
        }

        private static Transform Anchor(Transform parent, string name, Vector3 position, float yaw)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            return go.transform;
        }

        private static void Table(Transform parent, Vector3 position) => Block(parent, "Table", position + new Vector3(0f, 0.42f, 0f), new Vector3(1f, 0.84f, 0.6f));

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int slash = path.LastIndexOf('/');
            EnsureFolder(path.Substring(0, slash));
            AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
        }

        /// <summary>
        /// Player flashlight: nested instance of rendering's LP_Flashlight when it exists (loaded by path, no code
        /// dependency), otherwise a spot light with the same spec values (55°/24.75°, 18 m, 5600 K, 3.2, soft shadows,
        /// near plane 0.08 m). The mount offset relative to the camera is applied by FlashlightController.
        /// </summary>
        private static GameObject CreateFlashlight(Transform parent, out Light spot)
        {
            var profile = AssetDatabase.LoadAssetAtPath<GameObject>(FlashlightProfilePath);
            if (profile != null)
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(profile, parent);
                instance.name = "Flashlight";
                spot = instance.GetComponentInChildren<Light>(true);
                if (spot != null)
                {
                    spot.enabled = false;
                    return instance;
                }

                Debug.LogWarning($"[GameplaySandbox] {FlashlightProfilePath} has no Light; using the built-in spec light.");
                Object.DestroyImmediate(instance);
            }
            else
            {
                Debug.Log($"[GameplaySandbox] {FlashlightProfilePath} not generated yet; using the built-in spec light.");
            }

            var go = new GameObject("Flashlight");
            go.transform.SetParent(parent, false);
            spot = go.AddComponent<Light>();
            spot.type = LightType.Spot;
            spot.range = 18f;
            spot.spotAngle = 55f;
            spot.innerSpotAngle = 24.75f;
            spot.intensity = 3.2f;
            spot.useColorTemperature = true;
            spot.colorTemperature = 5600f;
            spot.color = Color.white;
            spot.shadows = LightShadows.Soft;
            spot.shadowNearPlane = 0.08f;
            spot.enabled = false;
            return go;
        }

        private static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            if (p == null)
            {
                Debug.LogError("[Gameplay] Field '" + field + "' not found on " + target.GetType().Name);
                return;
            }

            p.objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetString(Object target, string field, string value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).stringValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetBool(Object target, string field, bool value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).boolValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetList(Object target, string field, IList<string> values)
        {
            var so = new SerializedObject(target);
            SerializedProperty p = so.FindProperty(field);
            p.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
            {
                p.GetArrayElementAtIndex(i).stringValue = values[i];
            }

            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
