using System;
using HollowBelow.Core.Logging;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HollowBelow.World.Streaming
{
    /// <summary>Scene loading backend of <see cref="LevelStreamingService"/>. Abstracted for edit-mode tests.</summary>
    public interface ISceneLoader
    {
        /// <summary>True if the scene is in the build (or the editor play-mode scene list) and can be loaded.</summary>
        bool CanLoad(string sceneName);

        bool IsLoaded(string sceneName);

        /// <summary>Loads additively. <paramref name="onComplete"/> is invoked on the main thread when the scene is active.</summary>
        void LoadAdditive(string sceneName, Action onComplete);

        void Unload(string sceneName, Action onComplete);
    }

    /// <summary>Additive async scene loading through <see cref="SceneManager"/>.</summary>
    public sealed class UnitySceneLoader : ISceneLoader
    {
        public bool CanLoad(string sceneName) => Application.CanStreamedLevelBeLoaded(sceneName);

        public bool IsLoaded(string sceneName) => SceneManager.GetSceneByName(sceneName).isLoaded;

        public void LoadAdditive(string sceneName, Action onComplete)
        {
            AsyncOperation operation = SceneManager.LoadSceneAsync(sceneName, LoadSceneMode.Additive);
            if (operation == null)
            {
                Log.Error(WorldLog.Channel, "LoadSceneAsync returned null for '" + sceneName + "'.");
                onComplete?.Invoke();
                return;
            }

            // Background priority keeps streaming within the main-thread budget (FrameBudget.StreamingMainThreadMs).
            operation.priority = (int)ThreadPriority.BelowNormal;
            operation.completed += _ => onComplete?.Invoke();
        }

        public void Unload(string sceneName, Action onComplete)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (!scene.isLoaded)
            {
                onComplete?.Invoke();
                return;
            }

            AsyncOperation operation = SceneManager.UnloadSceneAsync(scene);
            if (operation == null)
            {
                onComplete?.Invoke();
                return;
            }

            operation.completed += _ => onComplete?.Invoke();
        }
    }
}
