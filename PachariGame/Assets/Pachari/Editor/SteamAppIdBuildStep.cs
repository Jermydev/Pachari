using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Copies steam_appid.txt (the app ID Steam starts the game under; 480, Valve's test app,
    /// until Pachari has its own) next to a built PC game, so a build started outside Steam
    /// (a zip sent to a tester) still connects to Steam. Android builds are left alone.
    /// </summary>
    public sealed class SteamAppIdBuildStep : IPostprocessBuildWithReport
    {
        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            var target = report.summary.platform;
            if (target != BuildTarget.StandaloneWindows64 && target != BuildTarget.StandaloneWindows
                && target != BuildTarget.StandaloneLinux64 && target != BuildTarget.StandaloneOSX) return;
            string source = Path.Combine(Directory.GetCurrentDirectory(), "steam_appid.txt");
            if (!File.Exists(source))
            {
                Debug.LogWarning("steam_appid.txt is missing from the project folder; the build won't find Steam when started outside it.");
                return;
            }
            string folder = Path.GetDirectoryName(report.summary.outputPath);
            if (string.IsNullOrEmpty(folder)) return;
            File.Copy(source, Path.Combine(folder, "steam_appid.txt"), true);
        }
    }
}
