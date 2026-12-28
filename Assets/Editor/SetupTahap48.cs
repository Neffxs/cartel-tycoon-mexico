using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 48: Kamera Aksi Otomatis &amp; Ensiklopedia Dalam
/// Game (Cartel Codex), idempoten, tidak menjalankan setup
/// tahap lain.
/// - Scene Main: ActionCameraCodexSystem (banner raid/
///   rival/pos bisa diketuk -> kamera meluncur halus ke
///   lokasi kejadian + cincin penanda; data Codex dari
///   bangunan/ambang teror/skill letnan nyata) dan
///   CartelCodexUI (tombol CODEX, banner aksi, panel
///   ensiklopedia bisa dicari + filter kategori).
/// Script HUD &amp; kamera lama tidak diubah. Statistik
/// ikut save JSON SaveLoadManager.
/// Batchmode: -executeMethod SetupTahap48.Run
/// </summary>
public static class SetupTahap48
{
    [MenuItem("GameTycoon/Setup Tahap 48 Codex Kamera Aksi")]
    public static void Run()
    {
        SetupScene("Assets/Scenes/Main.unity");
        AssetDatabase.SaveAssets();
    }

    static void SetupScene(string path)
    {
        EditorSceneManager.OpenScene(path);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var codex = Ensure<ActionCameraCodexSystem>(
            "Tahap48CodexKameraAksi");
        codex.Init();
        codex.ResetCodex();
        EditorUtility.SetDirty(codex);

        var codexUi = Ensure<CartelCodexUI>("Tahap48CodexUI");
        codexUi.Init(canvas);
        codexUi.ClosePanel();
        codexUi.Refresh();
        EditorUtility.SetDirty(codexUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), path);
        Debug.Log("TAHAP48_OK scene=" + path + " saved=" + saved +
                  " entri=" + codex.Entries.Count +
                  " bangunan=" + codex.Search("", 0).Count +
                  " selundup=" + codex.Search("", 1).Count +
                  " teror=" + codex.Search("", 2).Count +
                  " letnan=" + codex.Search("", 3).Count +
                  " cariHantu=" + codex.Search("hantu", -1).Count +
                  " bannerTerpasang=" + codex.AttachedBannerCount +
                  " tombol=" + (codexUi.CodexButtonRoot != null) +
                  " panel=" + (codexUi.PanelRoot != null));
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
