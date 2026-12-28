using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 16: kampanye cerita 5 bab / 15 misi + dialog karakter
/// (idempoten, tidak menjalankan setup tahap lain).
/// Memasang StoryCampaignManager + StoryDialogueUI di GO
/// "Tahap16Story". Objektif misi membaca sistem nyata Tahap 1-15,
/// hadiah/pilihan mengubah ekonomi/heat/rival nyata, dan keadaan
/// cerita disimpan SaveLoadManager ke save JSON yang sama.
/// </summary>
public static class SetupTahap16
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 16 Kampanye Cerita")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);

        var old = GameObject.Find("Tahap16Story");
        if (old != null) Object.DestroyImmediate(old);
        var go = new GameObject("Tahap16Story");
        var story = go.AddComponent<StoryCampaignManager>();
        var ui = go.AddComponent<StoryDialogueUI>();
        story.Init();
        var canvas = Object.FindFirstObjectByType<Canvas>();
        ui.Init(canvas);
        EditorUtility.SetDirty(go);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP16_OK saved=" + saved +
                  " bab=" + StoryCampaignManager.ChapterTitles.Length +
                  " misi=" + StoryCampaignManager.Missions.Length +
                  " karakter=" + StoryCampaignManager.Characters.Length +
                  " tracker=" + (ui.TrackerRoot != null) +
                  " dialog=" + (ui.DialogueRoot != null) +
                  " modalBab=" + (ui.ModalRoot != null) +
                  " misiAktif=" + (story.MissionIndex + 1) +
                  " tahap=" + story.CurrentStage);
    }
}
