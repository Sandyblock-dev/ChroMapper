using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

public static class QuestOpenXRProjectSetup
{
    private const string SettingsAssetPath = "Assets/XR/Settings/XRGeneralSettingsPerBuildTarget.asset";
    private const string OpenXRLoaderType = "UnityEngine.XR.OpenXR.OpenXRLoader";

    public static void Configure()
    {
        var targetGroup = BuildTargetGroup.Android;
        var settings = LoadOrCreateGeneralSettings();

        if (!settings.HasSettingsForBuildTarget(targetGroup))
            settings.CreateDefaultSettingsForBuildTarget(targetGroup);

        if (!settings.HasManagerSettingsForBuildTarget(targetGroup))
            settings.CreateDefaultManagerSettingsForBuildTarget(targetGroup);

        var generalSettings = settings.SettingsForBuildTarget(targetGroup);
        var managerSettings = settings.ManagerSettingsForBuildTarget(targetGroup);
        generalSettings.Manager = managerSettings;
        generalSettings.InitManagerOnStart = true;

        if (!XRPackageMetadataStore.AssignLoader(managerSettings, OpenXRLoaderType, targetGroup))
            throw new BuildFailedException("Could not assign the OpenXR loader for Android.");

        FeatureHelpers.RefreshFeatures(targetGroup);
        var openXRSettings = OpenXRSettings.GetSettingsForBuildTargetGroup(targetGroup);
        if (openXRSettings == null)
            throw new BuildFailedException("Could not create OpenXR settings for Android.");

        EnableFeature<MetaQuestFeature>(openXRSettings, "Meta Quest Support");
        EnableFeature<OculusTouchControllerProfile>(openXRSettings, "Oculus Touch controller profile");

        EditorUtility.SetDirty(settings);
        EditorUtility.SetDirty(generalSettings);
        EditorUtility.SetDirty(managerSettings);
        EditorUtility.SetDirty(openXRSettings);
        AssetDatabase.SaveAssets();
    }

    private static XRGeneralSettingsPerBuildTarget LoadOrCreateGeneralSettings()
    {
        var settings = AssetDatabase.LoadAssetAtPath<XRGeneralSettingsPerBuildTarget>(SettingsAssetPath);
        if (settings != null)
            return settings;

        EnsureAssetFolder("Assets/XR");
        EnsureAssetFolder("Assets/XR/Settings");

        settings = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
        AssetDatabase.CreateAsset(settings, SettingsAssetPath);
        return settings;
    }

    private static void EnsureAssetFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path))
            return;

        var parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
        var folderName = Path.GetFileName(path);
        if (string.IsNullOrEmpty(parent) || !AssetDatabase.IsValidFolder(parent))
            throw new BuildFailedException($"Could not create XR settings folder: {path}");

        AssetDatabase.CreateFolder(parent, folderName);
    }

    private static void EnableFeature<TFeature>(OpenXRSettings settings, string featureName)
        where TFeature : OpenXRFeature
    {
        var feature = settings.GetFeature(typeof(TFeature));
        if (feature == null)
            throw new BuildFailedException($"OpenXR feature '{featureName}' was not found.");

        feature.enabled = true;
        EditorUtility.SetDirty(feature);
    }
}
