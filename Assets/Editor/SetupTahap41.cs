using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 41: Hall of Fame & Buku Sejarah Dinasti Capo
/// (idempoten, tidak menjalankan setup tahap lain).
/// - Scene Main: CartelHallOfFame + HallOfFameUI (tombol
///   LEGACY di atas TUTORIAL + panel Legacy Ledger).
/// - Scene MainMenu: komponen yang sama (tombol LEGACY kanan
///   atas) agar buku sejarah bisa dibuka dari menu utama.
/// SaveLoadManager utuh; catatan permanen di file legacy
/// terpisah. Batchmode: -executeMethod SetupTahap41.Run
/// </summary>
public static class SetupTahap41
{
    [MenuItem("GameTycoon/Setup Tahap 41 Hall of Fame")]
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

        var hall = Ensure<CartelHallOfFame>("Tahap41HallOfFame");
        hall.Init();
        EditorUtility.SetDirty(hall);

        var hallUi = Ensure<HallOfFameUI>("Tahap41HallOfFameUI");
        hallUi.Init(canvas);
        hallUi.Refresh();
        EditorUtility.SetDirty(hallUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), path);
        Debug.Log("TAHAP41_OK scene=" + path + " saved=" + saved +
                  " sistem=" + (hall != null) +
                  " catatan=" + hall.EntryCount +
                  " capo=" + hall.ReignCapoName +
                  " panel=" + (hallUi.PanelRoot != null) +
                  " tombol=" + (hallUi.ToggleRoot != null));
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
