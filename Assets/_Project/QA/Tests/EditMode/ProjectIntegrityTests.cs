// THE HOLLOW BELOW - QA (Owner: qa-integration, Session 6)
// Editor-side integration checks that need the Unity asset database (complements Tools/qa/qa_integration_check.py).
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace HollowBelow.QA.Tests
{
    public class ProjectIntegrityTests
    {
        private const string ProjectRoot = "Assets/_Project";

        [Test]
        public void BuildSettingsContainAtLeastOneEnabledSceneAndAllExist()
        {
            var scenes = EditorBuildSettings.scenes;
            Assert.That(scenes.Any(s => s.enabled), Is.True, "no enabled scene in Build Settings: the game cannot start");
            var missing = scenes.Where(s => AssetDatabase.LoadAssetAtPath<SceneAsset>(s.path) == null).Select(s => s.path).ToList();
            Assert.That(missing, Is.Empty, "Build Settings reference missing scenes");
        }

        [Test]
        public void BuildScenesHaveNoMissingScripts()
        {
            var setup = EditorSceneManager.GetSceneManagerSetup();
            var problems = new List<string>();
            try
            {
                foreach (var entry in EditorBuildSettings.scenes.Where(s => s.enabled))
                {
                    Scene scene = EditorSceneManager.OpenScene(entry.path, OpenSceneMode.Single);
                    foreach (var root in scene.GetRootGameObjects())
                        CollectMissingScripts(root, entry.path, problems);
                }
            }
            finally
            {
                if (setup.Length > 0) EditorSceneManager.RestoreSceneManagerSetup(setup);
                else EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            }
            Assert.That(problems, Is.Empty, "GameObjects with missing scripts");
        }

        [Test]
        public void ProjectPrefabsHaveNoMissingScripts()
        {
            var problems = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets("t:Prefab", new[] { ProjectRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) problems.Add($"{path}: cannot be loaded");
                else CollectMissingScripts(prefab, path, problems);
            }
            Assert.That(problems, Is.Empty, "prefabs with missing scripts");
        }

        [Test]
        public void EveryQualityLevelResolvesARenderPipeline()
        {
            if (GraphicsSettings.defaultRenderPipeline == null)
                Assert.Ignore("Project does not use a scriptable render pipeline asset");
            int original = QualitySettings.GetQualityLevel();
            var missing = new List<string>();
            try
            {
                for (int i = 0; i < QualitySettings.names.Length; i++)
                {
                    QualitySettings.SetQualityLevel(i, false);
                    if (QualitySettings.renderPipeline == null && GraphicsSettings.defaultRenderPipeline == null)
                        missing.Add(QualitySettings.names[i]);
                }
            }
            finally
            {
                QualitySettings.SetQualityLevel(original, false);
            }
            Assert.That(missing, Is.Empty, "quality levels without a render pipeline asset");
        }

        [Test]
        public void FrameTimingStatsAreEnabledForGpuMeasurements()
        {
            Assert.That(PlayerSettings.enableFrameTimingStats, Is.True,
                "Player Settings > Frame Timing Stats must be on, otherwise benchmark and QA logs have no CPU/GPU frame times");
        }

        private static void CollectMissingScripts(GameObject go, string context, List<string> problems)
        {
            int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(go);
            if (missing > 0) problems.Add($"{context}: '{GetPath(go.transform)}' has {missing} missing script(s)");
            foreach (Transform child in go.transform) CollectMissingScripts(child.gameObject, context, problems);
        }

        private static string GetPath(Transform t) => t.parent == null ? t.name : GetPath(t.parent) + "/" + t.name;
    }
}
