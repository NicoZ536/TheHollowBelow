using System;
using UnityEditor;

namespace HollowBelow.Story.EditorTools
{
    /// <summary>
    /// Rebuilds the story content set whenever files under Assets/_Project/Story/Content are imported, deleted or moved.
    /// The rebuild runs once per import batch on the next editor update (assets must not be created during import).
    /// </summary>
    internal sealed class StoryContentPostprocessor : AssetPostprocessor
    {
        private static bool _scheduled;

        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets, string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (_scheduled)
            {
                return;
            }

            if (Touches(importedAssets) || Touches(deletedAssets) || Touches(movedAssets) || Touches(movedFromAssetPaths))
            {
                _scheduled = true;
                EditorApplication.delayCall += RebuildDeferred;
            }
        }

        private static bool Touches(string[] paths)
        {
            if (paths == null)
            {
                return false;
            }

            string prefix = StoryContentSetBuilder.ContentRoot + "/";
            string sharedPrefix = StoryContentSetBuilder.SharedLocalizationRoot + "/";
            for (int i = 0; i < paths.Length; i++)
            {
                string path = paths[i];
                if (path != null && (path.StartsWith(prefix, StringComparison.Ordinal) || path.StartsWith(sharedPrefix, StringComparison.Ordinal)))
                {
                    return true;
                }
            }

            return false;
        }

        private static void RebuildDeferred()
        {
            _scheduled = false;
            if (StoryContentSetBuilder.Rebuild(false))
            {
                UnityEngine.Debug.Log("[Story] Content set rebuilt after content change.");
            }
        }
    }
}
