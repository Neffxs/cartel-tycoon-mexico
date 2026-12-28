using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 45: Menu Pengaturan Lengkap & Pilihan Bahasa
/// (ID / EN), idempoten, tidak menjalankan setup tahap lain.
/// - Scene Main: GameSettingsManager + SettingsUI
///   (tombol JEDA -> Menu Jeda -> modal Pengaturan).
/// - Scene MainMenu: komponen yang sama (tombol PENGATURAN
///   kanan atas di bawah BRAND) agar pengaturan bisa diubah
///   sebelum game mulai.
/// Pengaturan tersimpan di PlayerPrefs + save JSON
/// SaveLoadManager; canvas/UI lama tidak diubah.
/// Batchmode: -executeMethod SetupTahap45.Run
/// </summary>
public static class SetupTahap45
{
    [MenuItem("GameTycoon/Setup Tahap 45 Pengaturan")]
    public static void Run()
    {
        SetupScene("Assets/Scenes/Main.unity");
        SetupScene("Assets/Scenes/MainMenu.unity");
        AssetDatabase.SaveAssets();
    }

    static void SetupScene(string path)
    {
        EditorSceneManager.OpenScene(path);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var settings = Ensure<GameSettingsManager>(
            "Tahap45GameSettings");
        settings.Init();
        EditorUtility.SetDirty(settings);

        var settingsUi = Ensure<SettingsUI>(
            "Tahap45SettingsUI");
        settingsUi.Init(canvas);
        settingsUi.Refresh();
        EditorUtility.SetDirty(settingsUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), path);
        Debug.Log("TAHAP45_OK scene=" + path + " saved=" + saved +
                  " sistem=" + (settings != null) +
                  " master=" + settings.MasterVolume.ToString("F2") +
                  " musik=" + settings.MusicVolume.ToString("F2") +
                  " sfx=" + settings.SfxVolume.ToString("F2") +
                  " pan=" + settings.PanSensitivity.ToString("F2") +
                  " zoom=" + settings.ZoomSensitivity.ToString("F2") +
                  " grafis=" + settings.Quality +
                  " bahasa=" + settings.Language +
                  " menuUtama=" + settingsUi.InMainMenu +
                  " panel=" + (settingsUi.PanelRoot != null) +
                  " jeda=" + (settingsUi.PauseRoot != null) +
                  " tombol=" + (settingsUi.ToggleRoot != null));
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
