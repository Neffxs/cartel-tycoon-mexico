using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 32: Peristiwa Dunia Acak &amp; Krisis Dinamis
/// (idempoten, tidak menjalankan setup tahap lain).
/// - DynamicWorldEventManager di scene (jadwal acak 3-5 hari,
///   durasi 2 hari: Border Crackdown inspeksi gagal 2x, Black
///   Market Boom ekspor +50%, Corruption Scandal suap nonaktif;
///   save JSON).
/// - DynamicWorldEventUI di scene: banner peringatan + chip
///   status + panel detail, dari kode. HUD lama tidak diubah.
/// Batchmode: -executeMethod SetupTahap32.Run
/// </summary>
public static class SetupTahap32
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 32 Peristiwa Dunia")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var system = Ensure<DynamicWorldEventManager>(
            "Tahap32DynamicWorldEventManager");
        system.Init();
        EditorUtility.SetDirty(system);

        var ui = Ensure<DynamicWorldEventUI>(
            "Tahap32DynamicWorldEventUI");
        ui.Init(canvas);
        EditorUtility.SetDirty(ui);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP32_OK saved=" + saved +
                  " aktif=" + system.ActiveEvent +
                  " jadwalHari=" +
                  system.NextEventDaysLeft.ToString("F1") +
                  " banner=" + (ui.BannerRoot != null) +
                  " chip=" + (ui.ChipRoot != null) +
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
