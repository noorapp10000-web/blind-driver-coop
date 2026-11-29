using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace BlindDriver.EditorTools
{
    public static class BuildScript
    {
        public static void BuildAndroid()
        {
            PlayerSettings.productName = "Blind Driver Coop";
            PlayerSettings.companyName = "Seif";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.seif.blinddriver");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            AssetDatabase.SaveAssets();
            Debug.Log($"[BuildScript] backend={PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android)} arch={PlayerSettings.Android.targetArchitectures}");

            var report = BuildPipeline.BuildPlayer(
                new[] { "Assets/Scenes/Main.unity" },
                "build/BlindDriver.apk",
                BuildTarget.Android,
                BuildOptions.None);

            if (report.summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        public static void BuildAndroidX86()
        {
            PlayerSettings.productName = "Blind Driver Coop";
            PlayerSettings.companyName = "Seif";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.seif.blinddriver");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.X86_64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
            PlayerSettings.Android.forceInternetPermission = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            PlayerSettings.SetScriptingDefineSymbols(NamedBuildTarget.Android, "BD_DEMO_AUTOSTART");
            AssetDatabase.SaveAssets();

            var report = BuildPipeline.BuildPlayer(
                new[] { "Assets/Scenes/Main.unity" },
                "build/BlindDriver-x86.apk",
                BuildTarget.Android,
                BuildOptions.None);

            if (report.summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        public static void BuildLinux()
        {
            PlayerSettings.productName = "Blind Driver Coop";
            PlayerSettings.companyName = "Seif";
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.IL2CPP);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
            AssetDatabase.SaveAssets();
            Debug.Log($"[BuildScript] linux backend={PlayerSettings.GetScriptingBackend(NamedBuildTarget.Standalone)}");

            var report = BuildPipeline.BuildPlayer(
                new[] { "Assets/Scenes/Main.unity" },
                "build/BlindDriver.x86_64",
                BuildTarget.StandaloneLinux64,
                BuildOptions.None);

            if (report.summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
    }
}
