using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace MemoryWeaver.EditorTools
{
    /// <summary>Builds the Windows demo with IL2CPP into Game/Build, which git ignores.</summary>
    public static class DemoBuild
    {
        public const string Folder = "Build/MemoryWeaverDemo";
        const string ReportFile = "Build/report.txt";

        [MenuItem("Memory Weaver/Build Windows Demo")]
        public static void Windows()
        {
            Directory.CreateDirectory(Folder);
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
                    locationPathName = $"{Folder}/MemoryWeaverDemo.exe",
                    target = BuildTarget.StandaloneWindows64,
                    options = BuildOptions.CompressWithLz4,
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
