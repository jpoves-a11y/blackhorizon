using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BlackHorizon.Game.Editor
{
    /// <summary>
    /// Makes the Xcode project for the iPhone. From a command line, for example on a build server:
    /// Unity -batchmode -quit -projectPath . -buildTarget iOS -executeMethod BlackHorizon.Game.Editor.PhoneBuild.Run
    /// </summary>
    internal static class PhoneBuild
    {
        private const string Folder = "Builds/iOS";

        [MenuItem("Black Horizon/Build for iPhone", priority = 20)]
        private static void RunFromMenu()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.iOS, BuildTarget.iOS))
            {
                EditorUtility.DisplayDialog("Black Horizon", "This Unity has no iOS Build Support. Add the module in Unity Hub under Installs, then open the project again.", "Close");
                return;
            }

            // Changing the platform compiles everything again, so the build itself has to wait for a second click.
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.iOS)
            {
                if (EditorUtility.DisplayDialog("Black Horizon", "Unity first has to convert the textures for the iPhone. This takes a few minutes. Then choose Build for iPhone again.", "Convert", "Cancel"))
                {
                    EditorUserBuildSettings.SwitchActiveBuildTarget(BuildTargetGroup.iOS, BuildTarget.iOS);
                }

                return;
            }

            Run();
            EditorUtility.RevealInFinder(Folder + "/Unity-iPhone.xcodeproj");
        }

        public static void Run()
        {
            ProjectSetup.Run();
            if (ProjectChecks.Find().Count > 0)
            {
                throw new BuildFailedException("The project is not complete. The errors above say what is missing.");
            }

            Directory.CreateDirectory(Folder);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { ProjectSetup.ScenePath },
                locationPathName = Folder,
                target = BuildTarget.iOS,
                // Follows the check box in Unity's Build Profiles window. Development builds can be connected to the Profiler.
                options = EditorUserBuildSettings.development ? BuildOptions.Development : BuildOptions.None,
            });
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new BuildFailedException($"The build ended with {report.summary.totalErrors} errors.");
            }

            Debug.Log($"Black Horizon: open {Folder}/Unity-iPhone.xcodeproj in Xcode, choose your team under Signing & Capabilities, and run it on an iPhone.");
        }
    }
}
