#if UNITY_IOS
using System.IO;
using System.Linq;
using BlackHorizon.Localisation;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.iOS.Xcode;
using UnityEngine;

namespace BlackHorizon.Game.Editor
{
    /// <summary>Adds to the Xcode project what Unity has no setting for: both languages, and why the game reads the motion sensor.</summary>
    internal sealed class XcodeProject : IPostprocessBuildWithReport
    {
        private const string MotionKey = "NSMotionUsageDescription";
        private const string MotionText = "ios.motion";
        private const string InfoStrings = "InfoPlist.strings";

        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.iOS)
            {
                return;
            }

            string folder = report.summary.outputPath;
            var texts = JsonUtility.FromJson<TextFile>(File.ReadAllText(ProjectSetup.Root + "Data/Text/texts.json"));
            string[] languages = { TextTable.English, TextTable.Spanish };

            string infoPath = Path.Combine(folder, "Info.plist");
            var info = new PlistDocument();
            info.ReadFromFile(infoPath);
            info.root.SetString(MotionKey, new TextTable(texts, TextTable.English)[MotionText]);
            // The game encrypts nothing. Without this line, App Store Connect asks again for every version.
            info.root.SetBoolean("ITSAppUsesNonExemptEncryption", false);
            PlistElementArray offered = info.root.CreateArray("CFBundleLocalizations");
            foreach (string language in languages)
            {
                offered.AddString(language);
            }

            info.WriteToFile(infoPath);

            string projectPath = PBXProject.GetPBXProjectPath(folder);
            var project = new PBXProject();
            project.ReadFromFile(projectPath);
            foreach (string language in languages)
            {
                string file = $"{language}.lproj/{InfoStrings}";
                Directory.CreateDirectory(Path.Combine(folder, $"{language}.lproj"));
                File.WriteAllText(Path.Combine(folder, file), $"\"{MotionKey}\" = \"{new TextTable(texts, language)[MotionText]}\";\n");
                project.AddLocaleVariantFile(InfoStrings, language, file);
                if (language != TextTable.English)
                {
                    project.AddKnownRegion(language);
                }
            }

            project.WriteToFile(projectPath);
        }
    }
}
#endif
