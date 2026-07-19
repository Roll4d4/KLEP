using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Roll4d4.Klep.ZombieTest.Editor
{
    /// <summary>
    /// Builds the public Windows showcase from its explicit scene without
    /// depending on the project's current Build Settings or active profile.
    /// </summary>
    public static class KLEPZombieShowcaseBuild
    {
        private const string ScenePath =
            "Assets/Scenes/KLEPZombieTest.unity";
        private const string RelativeOutputPath =
            "Builds/KLEPZombieShowcase/KLEPZombieShowcase.exe";

        [MenuItem("KLEP/Build Windows Zombie Showcase")]
        public static void BuildWindowsShowcase()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath) == null)
            {
                throw new FileNotFoundException(
                    $"The KLEP Zombie showcase scene was not found at '{ScenePath}'. " +
                    "Run KLEP > Rebuild Zombie Test Scene first.",
                    ScenePath);
            }

            string projectRoot = Path.GetFullPath(
                Path.Combine(Application.dataPath, ".."));
            string outputPath = Path.GetFullPath(
                Path.Combine(projectRoot, RelativeOutputPath));
            string outputDirectory = Path.GetDirectoryName(outputPath);
            if (string.IsNullOrEmpty(outputDirectory))
            {
                throw new InvalidOperationException(
                    $"Could not resolve the showcase output directory for '{outputPath}'.");
            }

            Directory.CreateDirectory(outputDirectory);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outputPath,
                target = BuildTarget.StandaloneWindows64,
                subtarget = (int)StandaloneBuildSubtarget.Player,
                options = BuildOptions.StrictMode
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException(
                    $"KLEP Zombie showcase build ended with {summary.result}: " +
                    $"{summary.totalErrors} error(s), " +
                    $"{summary.totalWarnings} warning(s). Output: '{outputPath}'.");
            }

            Debug.Log(
                $"Built KLEP Zombie showcase at '{outputPath}' " +
                $"({summary.totalSize} bytes, {summary.totalTime}).");
        }
    }
}
