using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class AndroidApkBuild
{
    [MenuItem("ChroMapper/Build/Android ARM64 APK")]
    public static void BuildAndroidApk()
    {
        var scenes = EditorBuildSettings.scenes
            .Where(scene => scene.enabled)
            .Select(scene => scene.path)
            .ToArray();

        if (scenes.Length == 0)
            throw new BuildFailedException("No enabled scenes are configured for the Android build.");

        QuestOpenXRProjectSetup.Configure();
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetScriptingBackend(BuildTargetGroup.Android, ScriptingImplementation.Mono2x);
        EditorUserBuildSettings.buildAppBundle = false;

        var outputDirectory = Path.Combine(Directory.GetCurrentDirectory(), "Build");
        Directory.CreateDirectory(outputDirectory);
        var outputPath = Path.Combine(outputDirectory, "ChroMapper-Android-ARM64.apk");

        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenes,
            locationPathName = outputPath,
            target = BuildTarget.Android,
            options = BuildOptions.None
        });

        if (report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException($"Android APK build failed: {report.summary.result}");

        Debug.Log($"Built Android ARM64 APK at {outputPath}");
    }
}
