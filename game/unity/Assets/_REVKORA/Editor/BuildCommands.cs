using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Revkora.Editor
{
    /// <summary>Entry points for tools/windows/build.ps1. Development builds only; no signing material is used.</summary>
    public static class BuildCommands
    {
        public static void Windows() => Build(BuildTarget.StandaloneWindows64,
            "Builds/" + (Environment.GetEnvironmentVariable("REVKORA_BUILD_DIR") ?? "Windows") + "/REVKORA.exe");

        public static void Android()
        {
            EditorUserBuildSettings.buildAppBundle = false;
            PlayerSettings.Android.useCustomKeystore = false;
            Build(BuildTarget.Android, "Builds/Android/REVKORA-dev.apk");
        }

        /// <summary>Writes an Xcode project. Signing happens on the Mac, with the owner's own account.</summary>
        public static void IOS() => Build(BuildTarget.iOS, "Builds/iOS/REVKORA");

        private static void Build(BuildTarget target, string output)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = output,
                target = target,
                options = BuildOptions.Development
            });
            var s = report.summary;
            Debug.Log($"REVKORA_BUILD {target} {s.result} {s.totalSize / 1048576} MB errors={s.totalErrors} warnings={s.totalWarnings}");
            if (s.result != BuildResult.Succeeded) throw new BuildFailedException("Build failed: " + target);
        }
    }
}
