using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 39: Generator Kode Peta Acak &amp; Kustomisasi Skenario
/// (Map Seed) (idempoten, tidak menjalankan setup tahap lain).
/// - Scene Main: CustomScenarioSystem + CustomScenarioUI
///   (tombol SKENARIO di atas KRIPTO + panel seed/slider).
/// - Scene MainMenu: sistem + UI yang sama dalam mode menu
///   (tombol SKENARIO KUSTOM kanan atas; menu New Game lama
///   Career/Hardcore/Sandbox/Lanjutkan tidak diubah).
/// Node resource/kota tidak dibake ke scene: digenerasi
/// deterministik dari seed saat game/perekam berjalan.
/// Batchmode: -executeMethod SetupTahap39.Run
/// </summary>
public static class SetupTahap39
{
    const string MainScene = "Assets/Scenes/Main.unity";
    const string MenuScene = "Assets/Scenes/MainMenu.unity";

    [MenuItem("GameTycoon/Setup Tahap 39 Map Seed Skenario")]
    public static void Run()
    {
        string main = SetupScene(MainScene, false);
        string menu = SetupScene(MenuScene, true);
        Debug.Log("TAHAP39_OK main[" + main + "] menu[" + menu + "]");
    }

    static string SetupScene(string scenePath, bool menu)
    {
        EditorSceneManager.OpenScene(scenePath);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var scenario = Ensure<CustomScenarioSystem>(
            "Tahap39Skenario");
        scenario.Init();
        EditorUtility.SetDirty(scenario);

        var scenarioUi = Ensure<CustomScenarioUI>(
            "Tahap39SkenarioUI");
        scenarioUi.Init(canvas);
        scenarioUi.ClosePanel();
        EditorUtility.SetDirty(scenarioUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), scenePath);
        AssetDatabase.SaveAssets();

        return "saved=" + saved +
               " sistem=" + (scenario != null) +
               " menuMode=" + scenarioUi.MenuMode +
               " panel=" + (scenarioUi.PanelRoot != null) +
               " tombol=" + (scenarioUi.ToggleRoot != null) +
               " inputSeed=" + (scenarioUi.SeedInput != null) +
               " slider=" + (scenarioUi.CleanSlider != null &&
                             scenarioUi.PoliceSlider != null &&
                             scenarioUi.RivalSlider != null) +
               " menuDiharapkan=" + menu;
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
