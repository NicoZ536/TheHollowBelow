using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace HollowBelow.Story.EditorTools
{
    /// <summary>
    /// Rebuilds the content set before every player build so the build never ships stale story text,
    /// and reports content diagnostics (errors are logged, the build is not blocked).
    /// </summary>
    internal sealed class StoryContentBuildPreprocessor : IPreprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report)
        {
            StoryContentSetBuilder.Rebuild(true);
            StoryContentDatabase database = StoryContentSetBuilder.ReadContentFiles().BuildDatabase();
            if (database.ErrorCount > 0)
            {
                Debug.LogError("[Story] Building with " + database.ErrorCount + " story content error(s). Run 'Hollow Below/Story/Validate Content'.");
            }
        }
    }
}
