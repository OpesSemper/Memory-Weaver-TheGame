using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MemoryWeaver.EditorTools
{
    /// <summary>
    /// Builds the Windows demo with IL2CPP into Game/Build, which git ignores. Each version has its own folder, so a new
    /// build does not break the one that somebody is playing.
    /// </summary>
    public static class DemoBuild
    {
        static string Folder => "Build/MemoryWeaverDemo_" + PlayerSettings.bundleVersion;
        const string ReportFile = "Build/report.txt";

        [MenuItem("Memory Weaver/Build Windows Demo")]
        public static void Windows() => Build(Folder, BuildOptions.None);

        /// <summary>The same game with the automatic player inside; start it with -pilot to check screens in the real build.</summary>
        [MenuItem("Memory Weaver/Build Windows Demo With Pilot")]
        public static void WindowsWithPilot() => Build("Build/PilotDemo", BuildOptions.IncludeTestAssemblies);

        static void Build(string folder, BuildOptions options)
        {
            Directory.CreateDirectory(folder);
            File.Delete(ReportFile);
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.IL2CPP);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Standalone, Il2CppCodeGeneration.OptimizeSize);
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.resizableWindow = true;
            string result;
            try
            {
                var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
                {
                    scenes = new[] { DemoBuilder.ScenePath },
                    locationPathName = $"{folder}/MemoryWeaverDemo.exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.CompressWithLz4 | options,
                });
                var summary = report.summary;
                result = $"{summary.result}: {summary.totalErrors} errors, {summary.totalWarnings} warnings, "
                    + $"{summary.totalSize / 1048576} MB, {summary.totalTime.TotalSeconds:0} s";
            }
            catch (Exception error)
            {
                result = "Failed: " + error.Message;
            }
            File.WriteAllText(ReportFile, result);
            Debug.Log("Demo build " + result);
        }
    }
}
