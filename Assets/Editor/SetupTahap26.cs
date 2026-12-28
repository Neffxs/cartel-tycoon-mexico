using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 26: Perawatan, Kerusakan Fisik &amp; Perbaikan (idempoten,
/// tidak menjalankan setup tahap lain).
/// - MaintenanceSystem di scene (statistik repair bangunan/jalan
///   + total CleanCash perbaikan; kondisi hidup di BuildingBase
///   dan RoadNetwork, tersimpan di save JSON).
/// - Popup inspector BuildingUpgradeUI dibangun ulang agar baris
///   REPAIR bangunan + PERBAIKI JALAN SEKITAR tampil.
/// Prefab bangunan tidak diubah: visual retak/asap/puing dan
/// papan RUSAK/DIPERBAIKI dibangun prosedural saat runtime.
/// Batchmode: -executeMethod SetupTahap26.Run
/// </summary>
public static class SetupTahap26
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 26 Perawatan & Perbaikan")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var maintenance = Ensure<MaintenanceSystem>(
            "Tahap26MaintenanceSystem");
        maintenance.Init();
        EditorUtility.SetDirty(maintenance);

        var inspector = Object.FindFirstObjectByType<BuildingUpgradeUI>();
        if (inspector != null)
        {
            inspector.Init(canvas);
            inspector.Close();
            EditorUtility.SetDirty(inspector);
        }

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP26_OK saved=" + saved +
                  " sistem=" + (maintenance != null) +
                  " popupInspector=" +
                  (inspector != null && inspector.PanelRoot != null));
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
