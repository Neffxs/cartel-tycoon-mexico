using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 50: Tampilan Heatmap Taktis &amp; Konfigurasi
/// Balancing JSON, idempoten, tidak menjalankan setup
/// tahap lain.
/// - Scene Main: GameBalanceManager (muat
///   GameBalanceConfig.json eksternal: biaya bangun, laju
///   produksi, harga suap), TacticalMapOverlaySystem
///   (tint heatmap per wilayah: Normal/Heat Polisi/Arus
///   Logistik/Kemakmuran Kota), dan TacticalMapUI (tombol
///   PETA TAKTIS + panel mode/legenda/muat ulang JSON).
///   Render peta lama tidak diubah; overlay DontSave
///   dibuat ulang tiap sesi. Mode + statistik ikut save.
/// Batchmode: -executeMethod SetupTahap50.Run
/// </summary>
public static class SetupTahap50
{
    [MenuItem("GameTycoon/Setup Tahap 50 Heatmap Balancing")]
    public static void Run()
    {
        SetupScene("Assets/Scenes/Main.unity");
        AssetDatabase.SaveAssets();
    }

    static void SetupScene(string path)
    {
        EditorSceneManager.OpenScene(path);
        var canvas = Object.FindFirstObjectByType<Canvas>();
        var territory = Object.FindFirstObjectByType<TerritoryManager>();
        if (territory != null) territory.Init();

        var balance = Ensure<GameBalanceManager>("Tahap50Balancing");
        balance.Init();
        EditorUtility.SetDirty(balance);

        var tactical = Ensure<TacticalMapOverlaySystem>(
            "Tahap50Heatmap");
        tactical.Init();
        tactical.SetMode(TacticalMapMode.Normal);
        EditorUtility.SetDirty(tactical);

        var tacticalUi = Ensure<TacticalMapUI>("Tahap50TaktisUI");
        tacticalUi.Init(canvas);
        tacticalUi.ClosePanel();
        tacticalUi.Refresh();
        EditorUtility.SetDirty(tacticalUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), path);
        var cfg = GameBalanceConfig.Current;
        Debug.Log("TAHAP50_OK scene=" + path + " saved=" + saved +
                  " sumberJson=" + GameBalanceConfig.Source +
                  " bangunanJson=" + cfg.buildings.Count +
                  " farm=$" + cfg.EntryFor("Farm").buildCost +
                  " lab=$" + cfg.EntryFor("Lab").buildCost +
                  " suapPejabat=$" + cfg.bribe.officialBaseCost +
                  " suapPos=$" + cfg.bribe.checkpointBaseCost +
                  " quadOverlay=" + tactical.OverlayQuadCount +
                  " mode=" + tactical.Mode +
                  " tombol=" +
                  (tacticalUi.TacticalButtonRoot != null) +
                  " panel=" + (tacticalUi.PanelRoot != null));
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
