using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Beshbarmak.EditorTools
{
    /// <summary>Browser build for itch.io: Builds/Web is the folder to push with butler (see index.html at its root).</summary>
    public static class WebBuild
    {
        public const string Output = "Builds/Web";

        [MenuItem("Beshbarmak/Build Web (itch.io)")]
        public static void Build()
        {
            var group = EditorUserBuildSettings.selectedBuildTargetGroup;
            var target = EditorUserBuildSettings.activeBuildTarget;

            // itch.io serves .gz files with the right header, so the slower JavaScript fallback isn't needed.
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
            PlayerSettings.WebGL.decompressionFallback = false;
            PlayerSettings.WebGL.template = "PROJECT:Dastarkhan";
            AssetDatabase.SaveAssets();

            if (Directory.Exists(Output)) Directory.Delete(Output, true); // no leftovers from older builds
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Game.unity" },
                locationPathName = Output,
                target = BuildTarget.WebGL,
                targetGroup = BuildTargetGroup.WebGL,
            });
            var s = report.summary;
            string line = $"Web build {s.result}: {s.totalErrors} errors, {s.totalTime.TotalMinutes:F1} min, {Output}";
            if (s.result == BuildResult.Succeeded) Debug.Log(line);
            else Debug.LogError(line);

            if (EditorUserBuildSettings.activeBuildTarget != target) EditorUserBuildSettings.SwitchActiveBuildTarget(group, target);
        }
    }
}
