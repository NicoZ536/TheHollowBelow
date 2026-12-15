using System;
using HollowBelow.Core.Logging;
using HollowBelow.Core.Services;
using UnityEngine;

namespace HollowBelow.Story
{
    /// <summary>
    /// Instantiates the story overlay prefab (Resources "HollowBelow/StoryOverlay", DontDestroyOnLoad) once all story
    /// services are registered. Skipped in headless/batch runs.
    /// </summary>
    internal sealed class StoryOverlayHost : IInitializable, IDisposable
    {
        public const string PrefabResourcesPath = "HollowBelow/StoryOverlay";

        private readonly bool _isHeadless;
        private GameObject _instance;

        public StoryOverlayHost(bool isHeadless)
        {
            _isHeadless = isHeadless;
        }

        public void Initialize()
        {
            if (_isHeadless || _instance != null)
            {
                return;
            }

            GameObject prefab = Resources.Load<GameObject>(PrefabResourcesPath);
            if (prefab == null)
            {
                Log.Warning(StoryLog.Channel, "Story overlay prefab missing at Resources/" + PrefabResourcesPath +
                    ". Create it via the editor menu 'Hollow Below/Story/Create Overlay Prefab'. Subtitles, choices and documents are not shown.");
                return;
            }

            _instance = UnityEngine.Object.Instantiate(prefab);
            _instance.name = "[HollowBelow.StoryOverlay]";
            UnityEngine.Object.DontDestroyOnLoad(_instance);
        }

        public void Dispose()
        {
            if (_instance != null)
            {
                UnityEngine.Object.Destroy(_instance);
                _instance = null;
            }
        }
    }
}
