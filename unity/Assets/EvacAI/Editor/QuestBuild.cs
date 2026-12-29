using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

public static class QuestBuild
{
    [MenuItem("EvacAI/Build Quest 2 test APK")]
    public static void Run()
    {
        if (EditorUserBuildSettings.activeBuildTarget != BuildTarget.Android)
            throw new BuildFailedException("Switch to Android and configure Quest OpenXR first.");

        if (UnityEngine.Application.isBatchMode) QuestSetup.Configure();
        // OpenXR 1.9 requires linear color when Android includes OpenGLES.
        PlayerSettings.colorSpace = UnityEngine.ColorSpace.Linear;
        PlayerSettings.productName = "EvacAI VR";
        PlayerSettings.bundleVersion = "1.6";
        PlayerSettings.Android.bundleVersionCode = 7;
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.evacai.lab.ev40quest2");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        EditorUserBuildSettings.buildAppBundle = false;
        Directory.CreateDirectory("Builds");
        var result = BuildPipeline.BuildPlayer(
            new[] { "Assets/EvacAI/Scenes/Building_SingleFloor.unity" },
            "Builds/EvacAI-Campus.apk", BuildTarget.Android, BuildOptions.None);
        if (result.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("Quest build failed. See Unity log.");
    }
}
