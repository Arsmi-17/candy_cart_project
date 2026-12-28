using System;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace CandyKart.EditorTools
{
    /// <summary>Builds a throwaway Windows player used only for capturing screenshots.</summary>
    public static class DevBuild
    {
        public static void BuildWindows()
        {
            string output = ReadArgument("-candyOutput");
            if (string.IsNullOrEmpty(output))
                throw new Exception("pass -candyOutput <path to exe>");

            var options = new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,

                // Deliberately not a development build: that one draws the on-screen
                // console over the game, and every warning the project already logs would
                // end up baked into the screenshots.
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[build] {report.summary.result} :: {report.summary.totalSize} bytes :: " +
                      $"{report.summary.totalErrors} errors");
            if (report.summary.result != BuildResult.Succeeded)
                throw new Exception("build failed");
        }

        private static string ReadArgument(string key)
        {
            string[] args = Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
                if (args[i] == key) return args[i + 1];
            return null;
        }
    }
}
