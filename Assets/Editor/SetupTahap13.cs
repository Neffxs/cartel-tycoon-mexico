using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 13: pasang RivalCartelManager + RivalThreatUI (tombol SUAP,
/// banner serangan rival, tebusan) di scene Main (idempoten). UI
/// dibangun dari kode saat runtime; panel tap-bangunan dibangun ulang
/// agar tombol PENJAGA ikut tersimpan. HUD/toolbar lama tidak disentuh.
/// Tidak menjalankan setup tahap lain.
/// </summary>
public static class SetupTahap13
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 13 Suap & Rival")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath);

        var old = GameObject.Find("AncamanTahap13");
        if (old != null) Object.DestroyImmediate(old);

        var go = new GameObject("AncamanTahap13");
        var manager = go.AddComponent<RivalCartelManager>();
        manager.Init();
        var threatUi = go.AddComponent<RivalThreatUI>();
        var canvas = Object.FindFirstObjectByType<Canvas>();
        threatUi.Init(canvas);

        // Panel tap-bangunan dibangun ulang dari kode agar tombol
        // PENJAGA Tahap 13 ada di scene tersimpan juga.
        var upgradeUi = Object.FindFirstObjectByType<BuildingUpgradeUI>();
        if (upgradeUi != null) upgradeUi.Init(canvas);

        EditorUtility.SetDirty(go);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("TAHAP13_OK saved=" + saved +
                  " bribeCost=" + manager.BribeCost +
                  " bribeButton=" + (threatUi.BribeButtonRoot != null) +
                  " banner=" + (threatUi.BannerRoot != null) +
                  " panelUpgrade=" +
                  (upgradeUi != null && upgradeUi.PanelRoot != null) +
                  " guardButton=" +
                  (upgradeUi != null && upgradeUi.PanelRoot != null &&
                   upgradeUi.PanelRoot.transform.Find("TombolPenjaga") != null));
    }
}
