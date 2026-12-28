using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 46: Ekspor / Impor Kode Simpanan (Base64 Cloud
/// Backup String), idempoten, tidak menjalankan setup
/// tahap lain.
/// - Scene Main + MainMenu: SettingsUI dibangun ulang agar
///   modal Pengaturan memuat baris Kode Simpanan (kolom
///   teks + tombol EKSPOR KODE / IMPOR KODE Tahap 46).
/// - Scene MainMenu: SaveLoadManager ditambahkan bila belum
///   ada agar ekspor/impor file save bisa dari menu utama
///   (guard scene di SaveLoadManager mencegah save lokal
///   tertimpa keadaan kosong menu).
/// Save JSON lokal tidak diubah formatnya; kode adalah
/// GZip+Base64+checksum dari file JSON yang sama.
/// Batchmode: -executeMethod SetupTahap46.Run
/// </summary>
public static class SetupTahap46
{
    [MenuItem("GameTycoon/Setup Tahap 46 Kode Simpanan")]
    public static void Run()
    {
        SetupScene("Assets/Scenes/Main.unity", false);
        SetupScene("Assets/Scenes/MainMenu.unity", true);
        AssetDatabase.SaveAssets();
    }

    static void SetupScene(string path, bool mainMenu)
    {
        EditorSceneManager.OpenScene(path);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var settings = Ensure<GameSettingsManager>(
            "Tahap45GameSettings");
        settings.Init();
        EditorUtility.SetDirty(settings);

        var saveManager = Ensure<SaveLoadManager>(
            "Tahap46SaveLoad");
        saveManager.Init();
        EditorUtility.SetDirty(saveManager);

        var settingsUi = Ensure<SettingsUI>(
            "Tahap45SettingsUI");
        settingsUi.Init(canvas);
        settingsUi.Refresh();
        EditorUtility.SetDirty(settingsUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), path);
        Debug.Log("TAHAP46_OK scene=" + path + " saved=" + saved +
                  " menuUtama=" + mainMenu +
                  " saveManager=" + (saveManager != null) +
                  " panel=" + (settingsUi.PanelRoot != null) +
                  " kolomKode=" + (settingsUi.CodeInput != null) +
                  " saveAda=" + SaveLoadManager.SaveExists +
                  " awalanKode=" + SaveLoadManager.SaveCodePrefix);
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
