using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 35: Sistem Pencapaian &amp; Hadiah Buka Skin
/// (idempoten, tidak menjalankan setup tahap lain).
/// - AchievementManager di scene: 20 pencapaian jangka panjang
///   dari statistik nyata Tahap 1-34, hadiah CleanCash, dan
///   skin emas/taktis kendaraan + markas.
/// - AchievementUI di scene: chip n/20 + toast popup antre +
///   panel daftar pencapaian &amp; tombol skin, dari kode.
/// - Save lama tidak dihapus; progres disimpan ke save JSON.
/// Batchmode: -executeMethod SetupTahap35.Run
/// </summary>
public static class SetupTahap35
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 35 Pencapaian Skin")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var system = Ensure<AchievementManager>(
            "Tahap35AchievementManager");
        system.Init();
        EditorUtility.SetDirty(system);

        var ui = Ensure<AchievementUI>("Tahap35AchievementUI");
        ui.Init(canvas);
        EditorUtility.SetDirty(ui);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP35_OK saved=" + saved +
                  " pencapaian=" +
                  AchievementManager.Definitions.Length +
                  " terbuka=" + system.UnlockedCount +
                  " chip=" + (ui.ChipRoot != null) +
                  " toast=" + (ui.ToastRoot != null) +
                  " panel=" + (ui.PanelRoot != null));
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
