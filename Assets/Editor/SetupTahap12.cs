using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 12: pasang LieutenantSystem + LieutenantUI di scene Main
/// (idempoten). UI dibangun dari kode saat runtime, jadi setup hanya
/// menaruh komponennya; panel upgrade bangunan dibangun ulang agar
/// tombol LETNAN-nya ikut tersimpan. HUD/toolbar lama tidak disentuh.
/// Tidak menjalankan setup tahap lain.
/// </summary>
public static class SetupTahap12
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 12 Letnan")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath);

        var old = GameObject.Find("LetnanTahap12");
        if (old != null) Object.DestroyImmediate(old);

        var go = new GameObject("LetnanTahap12");
        var system = go.AddComponent<LieutenantSystem>();
        system.Init();
        var lieutenantUi = go.AddComponent<LieutenantUI>();
        var canvas = Object.FindFirstObjectByType<Canvas>();
        lieutenantUi.Init(canvas);

        // Panel tap-bangunan (Tahap 11) dibangun ulang dari kode agar
        // tombol LETNAN Tahap 12 ada di scene tersimpan juga.
        var upgradeUi = Object.FindFirstObjectByType<BuildingUpgradeUI>();
        if (upgradeUi != null) upgradeUi.Init(canvas);

        EditorUtility.SetDirty(go);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("TAHAP12_OK saved=" + saved +
                  " letnan=" + LieutenantSystem.Definitions.Length +
                  " capo=" + system.CapoName +
                  " modal=" + (lieutenantUi.ModalRoot != null) +
                  " layarSuksesi=" + (lieutenantUi.SuccessionRoot != null) +
                  " panelUpgrade=" +
                  (upgradeUi != null && upgradeUi.PanelRoot != null));
    }
}
