using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 27: Mode Foto &amp; Kamera Sinematik Bebas (idempoten,
/// tidak menjalankan setup tahap lain).
/// - PhotoModeSystem di scene (sembunyikan HUD, preset kamera
///   sinematik, ambil foto PNG bersih, statistik save JSON).
/// - PhotoModeUI di scene: tombol MODE FOTO menu atas + bar
///   sinematik + tombol TAMPILKAN UI, dibangun dari kode.
/// Kamera &amp; HUD lama tidak diubah setup-nya.
/// Batchmode: -executeMethod SetupTahap27.Run
/// </summary>
public static class SetupTahap27
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 27 Mode Foto")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var photo = Ensure<PhotoModeSystem>("Tahap27PhotoModeSystem");
        photo.Init();
        EditorUtility.SetDirty(photo);

        var photoUi = Ensure<PhotoModeUI>("Tahap27PhotoModeUI");
        photoUi.Init(canvas);
        EditorUtility.SetDirty(photoUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP27_OK saved=" + saved +
                  " sistem=" + (photo != null) +
                  " tombolFoto=" + (photoUi.ToggleRoot != null) +
                  " barFoto=" + (photoUi.BarRoot != null) +
                  " tombolTampilkan=" + (photoUi.RestoreRoot != null));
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
