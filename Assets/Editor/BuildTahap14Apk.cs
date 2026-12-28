using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

/// <summary>
/// Tahap 14: build Android APK (IL2CPP, ARM64, landscape — diatur
/// SetupTahap14) ke ~/workspace/your_files/game-tycoon-preview/
/// cartel-tycoon-tahap14.apk. Development build dimatikan; tanda
/// tangan debug bawaan Unity (belum keystore rilis).
/// Batchmode: -executeMethod BuildTahap14Apk.Run
/// </summary>
public static class BuildTahap14Apk
{
    public static void Run()
    {
        string outDir = System.Environment.GetFolderPath(
            System.Environment.SpecialFolder.UserProfile) +
            "/workspace/your_files/game-tycoon-preview";
        Directory.CreateDirectory(outDir);
        string apkPath = Path.Combine(outDir, "cartel-tycoon-tahap14.apk");

        // Jangan cek update SDK online (sdkmanager --list): platform
        // target 35 + build-tools sudah terpasang lokal.
        EditorPrefs.SetBool("AskUpdateSdk", false);
        EditorUserBuildSettings.buildAppBundle = false;
        EditorUserBuildSettings.androidBuildSystem =
            AndroidBuildSystem.Gradle;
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
        Debug.Log("BUILD_TAHAP14_APK result=" + summary.result +
                  " errors=" + summary.totalErrors +
                  " warnings=" + summary.totalWarnings +
                  " sizeBytes=" + bytes +
                  " durationSec=" + summary.totalTime.TotalSeconds.ToString("F0") +
                  " path=" + apkPath);
        if (summary.result != BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }
}
