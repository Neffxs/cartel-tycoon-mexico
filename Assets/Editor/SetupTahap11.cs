using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 11: pasang ResearchTreeManager + ResearchTreeUI +
/// BuildingUpgradeUI di scene Main (idempoten). UI dibangun dari kode
/// saat runtime, jadi setup hanya menaruh komponennya; HUD/toolbar
/// lama tidak disentuh. Tidak menjalankan setup tahap lain.
/// </summary>
public static class SetupTahap11
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 11 Research")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath);

        var old = GameObject.Find("ResearchTahap11");
        if (old != null) Object.DestroyImmediate(old);

        var go = new GameObject("ResearchTahap11");
        var manager = go.AddComponent<ResearchTreeManager>();
        manager.Init();
        var researchUi = go.AddComponent<ResearchTreeUI>();
        var upgradeUi = go.AddComponent<BuildingUpgradeUI>();
        // Bangun UI sekali di editor agar tombol/modal terlihat & tersimpan.
        var canvas = Object.FindFirstObjectByType<Canvas>();
        researchUi.Init(canvas);
        upgradeUi.Init(canvas);

        EditorUtility.SetDirty(go);
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("TAHAP11_OK saved=" + saved +
                  " definitions=" + ResearchTreeManager.Definitions.Length +
                  " modal=" + (researchUi.ModalRoot != null) +
                  " panelUpgrade=" + (upgradeUi.PanelRoot != null));
    }
}
