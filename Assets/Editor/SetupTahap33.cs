using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 33: Siklus Siang-Malam &amp; Badai Pasir Gurun
/// (idempoten, tidak menjalankan setup tahap lain).
/// - DayNightCycleManager di scene (keyframe pagi/siang
///   panas/senja/malam menggerakkan matahari, skybox salinan
///   runtime, ambient, fog URP yang sudah ada; badai pasir acak
///   2-4 hari: kendaraan -30%, deteksi polisi -45%; save JSON).
///   Pencahayaan TIDAK diterapkan saat setup agar scene tersimpan
///   tetap memakai pencahayaan Tahap 5 apa adanya.
/// - DayNightWeatherUI di scene: chip jam/cuaca + banner badai
///   + panel detail, dari kode. HUD lama tidak diubah.
/// Batchmode: -executeMethod SetupTahap33.Run
/// </summary>
public static class SetupTahap33
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 33 Siang Malam Cuaca")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var system = Ensure<DayNightCycleManager>(
            "Tahap33DayNightCycleManager");
        system.Init();
        EditorUtility.SetDirty(system);

        var ui = Ensure<DayNightWeatherUI>(
            "Tahap33DayNightWeatherUI");
        ui.Init(canvas);
        EditorUtility.SetDirty(ui);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP33_OK saved=" + saved +
                  " fase=" + system.PhaseName +
                  " jam=" + system.ClockText +
                  " badai=" + system.SandstormActive +
                  " jadwalHari=" +
                  system.NextSandstormDaysLeft.ToString("F1") +
                  " chip=" + (ui.ChipRoot != null) +
                  " banner=" + (ui.BannerRoot != null) +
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
