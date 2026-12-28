using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 44: Misi Harian & Hadiah Login Beruntun,
/// idempoten, tidak menjalankan setup tahap lain.
/// - Scene Main: DailyQuestManager + DailyQuestUI
///   (tombol MISI HARIAN di samping OFFLINE + panel 3 misi
///   hari ini, streak login & tombol klaim).
/// Misi/streak/statistik ikut save JSON SaveLoadManager;
/// sistem misi lama (cerita/kontrak/teror) tidak diubah.
/// Batchmode: -executeMethod SetupTahap44.Run
/// </summary>
public static class SetupTahap44
{
    [MenuItem("GameTycoon/Setup Tahap 44 Misi Harian")]
    public static void Run()
    {
        SetupScene("Assets/Scenes/Main.unity");
        AssetDatabase.SaveAssets();
    }

    static void SetupScene(string path)
    {
        EditorSceneManager.OpenScene(path);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var daily = Ensure<DailyQuestManager>(
            "Tahap44DailyQuest");
        daily.Init();
        EditorUtility.SetDirty(daily);

        var dailyUi = Ensure<DailyQuestUI>(
            "Tahap44DailyQuestUI");
        dailyUi.Init(canvas);
        dailyUi.Refresh();
        EditorUtility.SetDirty(dailyUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), path);
        Debug.Log("TAHAP44_OK scene=" + path + " saved=" + saved +
                  " sistem=" + (daily != null) +
                  " tanggal=" + daily.QuestDate +
                  " misi=" + daily.Quests.Count +
                  " streak=" + daily.LoginStreak +
                  " panel=" + (dailyUi.PanelRoot != null) +
                  " tombol=" + (dailyUi.ToggleRoot != null));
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
