using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 25: Diplomasi Kartel Rival, Gencatan Senjata &amp; Perang
/// Markas (idempoten, tidak menjalankan setup tahap lain).
/// - DiplomacyTurfWarSystem di scene: saat game jalan ia membangun
///   3 compound markas rival prosedural di region tetangga (Los
///   Halcones di Llanos del Centro, Cartel Escorpion di Costa
///   Esmeralda, La Hermandad Roja di Sierra Seca). Compound sengaja
///   tidak diserialisasi ke scene agar tidak dobel saat runtime.
/// - DiplomacyUI (tombol DIPLOMASI + panel Diplomasi &amp; Turf War:
///   gencatan, pakta, sabotase, serbu markas) di scene.
/// Serangan SUV RivalCartelManager Tahap 13 tetap utuh; ia hanya
/// berhenti bila semua rival damai/direbut.
/// Batchmode: -executeMethod SetupTahap25.Run
/// </summary>
public static class SetupTahap25
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 25 Diplomasi & Turf War")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var diplomacy = Ensure<DiplomacyTurfWarSystem>(
            "Tahap25DiplomacyTurfWar");
        EditorUtility.SetDirty(diplomacy);
        var diplomacyUi = Ensure<DiplomacyUI>("Tahap25DiplomacyUI");
        diplomacyUi.Init(canvas);
        diplomacyUi.ClosePanel();
        EditorUtility.SetDirty(diplomacyUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP25_OK saved=" + saved +
                  " sistem=" + (diplomacy != null) +
                  " panelDiplomasi=" + (diplomacyUi.PanelRoot != null) +
                  " tombolDiplomasi=" + (diplomacyUi.ToggleRoot != null));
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
