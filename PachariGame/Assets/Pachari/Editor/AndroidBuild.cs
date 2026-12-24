using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Pachari.Editor
{
    /// <summary>
    /// Makes the APK from the command line, never from the menu, in a copy of the project that is already switched to Android:
    ///   Unity -batchmode -projectPath ... -buildTarget Android -executeMethod Pachari.Editor.AndroidBuild.Run -apk out.apk -test
    /// With -test it has the debug menu (TestTools). With -zip it is packed smaller and opens pictures more slowly.
    /// The app must stay the one that is already on the phone, or Android would refuse it as an update and the save would be gone
    /// with the old app: same id, same key, a higher version code. What does not fit stops the build before it begins.
    /// </summary>
    public static class AndroidBuild
    {
        private const string AppId = "com.pachari.game", AppName = "Pachari";
        /// <summary>The version code of the APK of December 16, 2026.</summary>
        private const int CodeOnThePhone = 1;

        public static void Run()
        {
            int code = 1;
            try { code = Build(Argument("-apk")) ? 0 : 1; }
            catch (Exception e) { Debug.LogError($"APK: {e}"); }
            EditorApplication.Exit(code);
        }

        /// <summary>Everything that would keep the APK from being an update of the installed app; empty when all is well.</summary>
        internal static string WhyNot()
        {
            var android = NamedBuildTarget.Android;
            if (PlayerSettings.GetApplicationIdentifier(android) != AppId) return $"The app id is not {AppId}.";
            if (PlayerSettings.productName != AppName) return $"The name is {PlayerSettings.productName}, not {AppName}: this copy is set up for trying things out.";
            if (PlayerSettings.Android.bundleVersionCode <= CodeOnThePhone) return $"The version code must be above {CodeOnThePhone}.";
            if (PlayerSettings.Android.targetArchitectures != AndroidArchitecture.ARM64) return "Only ARM64 is wanted.";
            if (PlayerSettings.GetScriptingBackend(android) != ScriptingImplementation.IL2CPP) return "ARM64 needs IL2CPP.";
            if (PlayerSettings.Android.useCustomKeystore) return "The app on the phone is signed with this computer's debug key.";
            return "";
        }

        private static bool Build(string apk)
        {
            if (string.IsNullOrEmpty(apk)) throw new ArgumentException("-apk is missing.");
            if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android) throw new InvalidOperationException("Start Unity with -buildTarget Android.");
            if (WhyNot() is { Length: > 0 } why) throw new InvalidOperationException(why);
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(apk)));
            EditorUserBuildSettings.buildAppBundle = false;
            bool test = Environment.GetCommandLineArgs().Contains("-test"), zip = Environment.GetCommandLineArgs().Contains("-zip");
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = apk,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = zip ? BuildOptions.None : BuildOptions.CompressWithLz4HC,
                extraScriptingDefines = test ? new[] { "PACHARI_TEST" } : null,
            });
            var result = report.summary;
            Debug.Log($"APK: {result.result}, {result.totalErrors} errors, {result.totalWarnings} warnings, {result.totalTime:mm\\:ss}, version code {PlayerSettings.Android.bundleVersionCode}");
            foreach (var step in report.steps) Debug.Log($"APK step: {step.duration:mm\\:ss} {new string(' ', step.depth * 2)}{step.name}");
            return result.result == BuildResult.Succeeded;
        }

        private static string Argument(string name)
        {
            var all = Environment.GetCommandLineArgs();
            int at = Array.IndexOf(all, name);
            return at >= 0 && at + 1 < all.Length ? all[at + 1] : null;
        }
    }
}
