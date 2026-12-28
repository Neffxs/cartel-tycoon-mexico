using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 31: Kontrol Kecepatan Waktu &amp; Analitik Grafik
/// (idempoten, tidak menjalankan setup tahap lain).
/// - TimeControlAnalyticsSystem di scene (kecepatan Pause/1x/2x/3x
///   via Time.timeScale, riwayat analitik 7 hari, save JSON).
/// - TimeControlAnalyticsUI di scene: bar waktu di HUD atas +
///   panel analitik grafik, dari kode. HUD lama tidak diubah.
/// Batchmode: -executeMethod SetupTahap31.Run
/// </summary>
public static class SetupTahap31
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 31 Kontrol Waktu & Analitik")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);
        var canvas = Object.FindFirstObjectByType<Canvas>();
        var ledger = Object.FindFirstObjectByType<DailyLedgerManager>();
        if (ledger != null) ledger.Init();

        var system = Ensure<TimeControlAnalyticsSystem>(
            "Tahap31TimeControlAnalyticsSystem");
        system.Init();
        EditorUtility.SetDirty(system);

        var ui = Ensure<TimeControlAnalyticsUI>(
            "Tahap31TimeControlAnalyticsUI");
        ui.Init(canvas);
        EditorUtility.SetDirty(ui);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP31_OK saved=" + saved +
                  " kecepatan=" + system.SelectedSpeed +
                  "x timeScale=" + Time.timeScale.ToString("F1") +
                  " riwayatHari=" + system.History.Count +
                  " barWaktu=" + (ui.BarRoot != null) +
                  " panelAnalitik=" + (ui.PanelRoot != null));
        // Setup di editor tidak meninggalkan timeScale aneh.
        Time.timeScale = 1f;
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
