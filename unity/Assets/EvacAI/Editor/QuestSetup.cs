using UnityEditor;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEngine;

public static class QuestSetup
{
    [MenuItem("EvacAI/Configure Android OpenXR")]
    public static void Configure()
    {
        const string key="com.unity.xr.management.loader_settings";
        const BuildTargetGroup group=BuildTargetGroup.Android;
        XRGeneralSettingsPerBuildTarget settings;
        if(!EditorBuildSettings.TryGetConfigObject(key,out settings) || !settings)
        {
            settings=ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(settings,AssetDatabase.GenerateUniqueAssetPath(
                "Assets/XR/EvacAI XR General Settings.asset"));
            EditorBuildSettings.AddConfigObject(key,settings,true);
        }
        if(!settings.HasSettingsForBuildTarget(group))
            settings.CreateDefaultSettingsForBuildTarget(group);
        if(!settings.HasManagerSettingsForBuildTarget(group))
            settings.CreateDefaultManagerSettingsForBuildTarget(group);
        var manager=settings.ManagerSettingsForBuildTarget(group);
        if(!XRPackageMetadataStore.AssignLoader(manager,"UnityEngine.XR.OpenXR.OpenXRLoader",group))
            throw new System.InvalidOperationException("Check Android Build Support and OpenXR installation.");
        EditorUtility.SetDirty(settings);
        EditorUtility.SetDirty(manager);
        AssetDatabase.SaveAssets();
    }
}
