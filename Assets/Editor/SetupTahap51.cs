using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 51: Jalur Ekspor Global, Upgrade Armada &amp;
/// Kalender Pajak Tahunan, idempoten, tidak menjalankan
/// setup tahap lain.
/// - Scene Main: GlobalTradeSystem (3 pasar Amerika
///   Utara/Eropa/Asia berkuota + demand fluktuatif, garasi
///   armada lapis baja/mesin cepat/kompartemen rahasia,
///   kalender tahunan panen boom + audit pajak Front
///   Business) dan GlobalExportUI (tombol EKSPOR GLOBAL +
///   panel pasar/garasi/kalender). Rute ExportDock dan
///   kurir lama tidak diubah strukturnya; keadaan ikut save.
/// Batchmode: -executeMethod SetupTahap51.Run
/// </summary>
public static class SetupTahap51
{
    [MenuItem("GameTycoon/Setup Tahap 51 Ekspor Global")]
    public static void Run()
    {
        SetupScene("Assets/Scenes/Main.unity");
        AssetDatabase.SaveAssets();
    }

    static void SetupScene(string path)
    {
        EditorSceneManager.OpenScene(path);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var global = Ensure<GlobalTradeSystem>("Tahap51Global");
        global.Init();
        EditorUtility.SetDirty(global);

        var globalUi = Ensure<GlobalExportUI>("Tahap51GlobalUI");
        globalUi.Init(canvas);
        globalUi.ClosePanel();
        globalUi.Refresh();
        EditorUtility.SetDirty(globalUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), path);
        Debug.Log("TAHAP51_OK scene=" + path + " saved=" + saved +
                  " pasar=" + global.Selected +
                  " pengali=" +
                  global.CurrentPriceMultiplier.ToString("F2") +
                  " kuotaNA=" + global.QuotaRemainingOf(0) +
                  " kuotaEU=" + global.QuotaRemainingOf(1) +
                  " kuotaAsia=" + global.QuotaRemainingOf(2) +
                  " kalender=" + global.CalendarText(false) +
                  " tombol=" +
                  (globalUi.GlobalButtonRoot != null) +
                  " panel=" + (globalUi.PanelRoot != null));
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
