using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 43: Pendapatan Offline Terbatas (Idle Return),
/// idempoten, tidak menjalankan setup tahap lain.
/// - Scene Main: OfflineEarningsManager + OfflineEarningsUI
///   (tombol OFFLINE di atas BRAND + laporan Welcome Back
///   yang muncul otomatis sesudah load save lama).
/// SaveLoadManager tidak diganti: ia meneruskan savedAtUtc
/// ke manager sesudah bangunan pulih, dan pending/statistik
/// offline ikut save JSON.
/// Batchmode: -executeMethod SetupTahap43.Run
/// </summary>
public static class SetupTahap43
{
    [MenuItem("GameTycoon/Setup Tahap 43 Pendapatan Offline")]
    public static void Run()
    {
        SetupScene("Assets/Scenes/Main.unity");
        AssetDatabase.SaveAssets();
    }

    static void SetupScene(string path)
    {
        EditorSceneManager.OpenScene(path);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var offline = Ensure<OfflineEarningsManager>(
            "Tahap43OfflineEarnings");
        offline.Init();
        EditorUtility.SetDirty(offline);

        var offlineUi = Ensure<OfflineEarningsUI>(
            "Tahap43OfflineEarningsUI");
        offlineUi.Init(canvas);
        offlineUi.Refresh();
        EditorUtility.SetDirty(offlineUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), path);
        Debug.Log("TAHAP43_OK scene=" + path + " saved=" + saved +
                  " sistem=" + (offline != null) +
                  " capJam=" +
                  (OfflineEarningsManager.MaxOfflineSeconds / 3600) +
                  " efisiensi=" +
                  OfflineEarningsManager.OfflineEfficiency +
                  " panel=" + (offlineUi.PanelRoot != null) +
                  " tombol=" + (offlineUi.ToggleRoot != null));
    }

    static T Ensure<T>(string goName) where T : Component
    {
        var existing = Object.FindFirstObjectByType<T>();
        if (existing != null) return existing;
        var stale = GameObject.Find(goName);
        if (stale != null) Object.DestroyImmediate(stale);
        var go = new GameObject(goName);
        var component = go.AddComponent<T>();
        EditorUtility.SetDirty(go);
        return component;
    }
}
