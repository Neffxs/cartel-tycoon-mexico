using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Build APK v9 Cartel Tycoon Mexico: IL2CPP, ARM64, Min API 25,
/// Target API 35, landscape saja (autorotate kiri/kanan), Gradle,
/// SafeArea runtime (SafeAreaFitter). Output:
/// ~/workspace/your_files/game-tycoon-preview/cartel-tycoon-v9.apk
/// Batchmode: -executeMethod BuildApkFinal.Run
/// CATATAN VM ini: Gradle daemon mati karena socket
/// localhost IPv6-mapped terblokir approval egress. Jalankan
/// Unity dengan JAVA_TOOL_OPTIONS=-Djava.net.preferIPv4Stack=true
/// agar daemon memakai 127.0.0.1 dan build lolos.
/// </summary>
public static class BuildApkFinal
{
    public static void Run()
    {
        PlayerSettings.SetScriptingBackend(
            NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures =
            AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion =
            AndroidSdkVersions.AndroidApiLevel25;
        PlayerSettings.Android.targetSdkVersion =
            AndroidSdkVersions.AndroidApiLevel35;
        PlayerSettings.defaultInterfaceOrientation =
            UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        // useCustomGradlePropertiesTemplate=1 di ProjectSettings.asset
        // Fix crash Android v2 (S10 Lite, driver Vulkan lama):
        // OpenGLES3 SAJA, stripping Minimal, write Internal.
        PlayerSettings.SetUseDefaultGraphicsAPIs(
            BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,
            new[] { GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.SetManagedStrippingLevel(
            NamedBuildTarget.Android,
            ManagedStrippingLevel.Disabled);
        // v5: Strip Engine Code OFF. v4 masih stripEngineCode=1
        // dan level1 gagal deserialisasi di Android
        // ("corrupted [Position out of bounds!]") walau managed
        // stripping sudah Disabled + link.xml lengkap.
        PlayerSettings.stripEngineCode = false;
        // Write Permission Internal (Unity 6: SD card off).
        PlayerSettings.Android.forceSDCardPermission = false;
        PlayerSettings.bundleVersion = "1.8";
        PlayerSettings.Android.bundleVersionCode = 9;

        EditorPrefs.SetBool("AskUpdateSdk", false);
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.androidBuildSystem =
            AndroidBuildSystem.Gradle;
        // Fix crash Android v4: stripping Disabled (tipe collider
        // engine ter-strip -> level1 corrupted). Subtarget ASTC.
        EditorUserBuildSettings.androidBuildSubtarget =
            MobileTextureSubtarget.ASTC;
        // Export project dimatikan: Unity langsung menjalankan Gradle.
        EditorUserBuildSettings.exportAsGoogleAndroidProject = false;

        string outDir = System.Environment.GetFolderPath(
            System.Environment.SpecialFolder.UserProfile) +
            "/workspace/your_files/game-tycoon-preview";
        Directory.CreateDirectory(outDir);
        string apkPath = Path.Combine(outDir, "cartel-tycoon-v9.apk");
        if (File.Exists(apkPath)) File.Delete(apkPath);

        Debug.Log("BUILD_APK_FINAL_START backend=" +
            PlayerSettings.GetScriptingBackend(NamedBuildTarget.Android) +
            " arch=" + PlayerSettings.Android.targetArchitectures +
            " minSdk=" + PlayerSettings.Android.minSdkVersion +
            " targetSdk=" + PlayerSettings.Android.targetSdkVersion +
            " orientation=" + PlayerSettings.defaultInterfaceOrientation +
            " graphicsAPIs=" + string.Join(",",
                PlayerSettings.GetGraphicsAPIs(BuildTarget.Android)) +
            " stripping=" + PlayerSettings.GetManagedStrippingLevel(
                NamedBuildTarget.Android) +
            " forceSDCard=" + PlayerSettings.Android.forceSDCardPermission +
            " version=" + PlayerSettings.bundleVersion +
            " code=" + PlayerSettings.Android.bundleVersionCode);

        var options = new BuildPlayerOptions
        {
            scenes = new[]
            {
                "Assets/Scenes/MainMenu.unity",
                "Assets/Scenes/Main.unity",
            },
            locationPathName = apkPath,
            target = BuildTarget.Android,
            options = BuildOptions.None,
        };
        BuildReport report = BuildPipeline.BuildPlayer(options);
        var summary = report.summary;
        long bytes = File.Exists(apkPath)
            ? new FileInfo(apkPath).Length : 0;
        Debug.Log("BUILD_APK_FINAL result=" + summary.result +
                  " errors=" + summary.totalErrors +
                  " warnings=" + summary.totalWarnings +
                  " sizeBytes=" + bytes +
                  " durationSec=" +
                  summary.totalTime.TotalSeconds.ToString("F0") +
                  " path=" + apkPath);
        if (summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
