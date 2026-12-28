using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 37: Jaringan Informan &amp; Sadap Radar Polisi
/// (idempoten, tidak menjalankan setup tahap lain).
/// - InformantNetworkSystem di scene: 20 lokasi informan
///   (kantor polisi + kota rival di 10 region) dibangun dari
///   TerritoryManager saat Init, lengkap dengan prop kantor
///   polisi POLICIA / kota rival dan penanda informan aktif.
/// - InformantNetworkUI: tombol INTEL + panel retainer mingguan
///   + banner peringatan dini 2 menit.
/// Minimap &amp; sistem raid lama tidak diubah setup-nya; lapisan
/// jalur konvoi intelijen digambar MinimapUI dari sistem ini.
/// Batchmode: -executeMethod SetupTahap37.Run
/// </summary>
public static class SetupTahap37
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 37 Jaringan Informan")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var territory = Object.FindFirstObjectByType<TerritoryManager>();
        if (territory != null) territory.Init();

        var intel = Ensure<InformantNetworkSystem>(
            "Tahap37InformantNetwork");
        intel.Init();
        EditorUtility.SetDirty(intel);

        var intelUi = Ensure<InformantNetworkUI>(
            "Tahap37InformantNetworkUI");
        intelUi.Init(canvas);
        intelUi.ClosePanel();
        EditorUtility.SetDirty(intelUi);

        var minimap = Object.FindFirstObjectByType<MinimapUI>();
        if (minimap != null) minimap.Init(canvas);

        // Prop lokasi informan dibangun runtime saat game jalan;
        // jangan simpan prop + material runtime ke file scene.
        int siteCount = intel.Sites.Count;
        intel.ClearSitePropsForEditor();

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP37_OK saved=" + saved +
                  " lokasi=" + siteCount +
                  " aktif=" + intel.ActiveInformants +
                  " panelIntel=" + (intelUi.PanelRoot != null) +
                  " tombolIntel=" + (intelUi.ToggleRoot != null) +
                  " banner=" + (intelUi.BannerRoot != null) +
                  " minimap=" + (minimap != null));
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
