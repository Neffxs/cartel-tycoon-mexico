using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 40: Tutorial Interaktif 3 Menit Pertama (Guided
/// Onboarding) (idempoten, tidak menjalankan setup tahap lain).
/// - Scene Main: GuidedTutorialManager + GuidedTutorialUI
///   (kartu tooltip + panah/bingkai sorot tombol HUD + tombol
///   SKIP TUTORIAL + tombol TUTORIAL di atas SKENARIO).
/// UI & gameplay lama tidak diubah; overlay tidak menghalangi
/// input. Batchmode: -executeMethod SetupTahap40.Run
/// </summary>
public static class SetupTahap40
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 40 Tutorial Terpandu")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var tutorial = Ensure<GuidedTutorialManager>(
            "Tahap40Tutorial");
        tutorial.Init();
        EditorUtility.SetDirty(tutorial);

        var tutorialUi = Ensure<GuidedTutorialUI>(
            "Tahap40TutorialUI");
        tutorialUi.Init(canvas);
        tutorialUi.Refresh();
        EditorUtility.SetDirty(tutorialUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();
        Debug.Log("TAHAP40_OK saved=" + saved +
                  " sistem=" + (tutorial != null) +
                  " langkah=" + tutorial.CurrentStep +
                  " kartu=" + (tutorialUi.CardRoot != null) +
                  " sorot=" + (tutorialUi.HighlightRoot != null) +
                  " panah=" + (tutorialUi.ArrowRoot != null) +
                  " tombol=" + (tutorialUi.ToggleRoot != null) +
                  " target=" + tutorialUi.HighlightedTarget);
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
