using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 28: Wali Kota Wilayah, Pemilu &amp; Dana Kampanye Politik
/// (idempoten, tidak menjalankan setup tahap lain).
/// - RegionalMayorSystem di scene (wali kota + sifat per region,
///   balai kota prosedural, pemilu berkala, dana kampanye,
///   efek sekutu ke raid &amp; pos pemeriksaan, save JSON).
/// - RegionalMayorUI di scene: tombol WALI KOTA + panel pemilu,
///   dibangun dari kode.
/// Logika suap lama tidak diubah setup-nya.
/// Batchmode: -executeMethod SetupTahap28.Run
/// </summary>
public static class SetupTahap28
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 28 Wali Kota")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);
        var canvas = Object.FindFirstObjectByType<Canvas>();
        var territory = Object.FindFirstObjectByType<TerritoryManager>();
        if (territory != null) territory.Init();

        var mayors = Ensure<RegionalMayorSystem>(
            "Tahap28RegionalMayorSystem");
        mayors.Init();
        EditorUtility.SetDirty(mayors);

        var mayorUi = Ensure<RegionalMayorUI>("Tahap28RegionalMayorUI");
        mayorUi.Init(canvas);
        EditorUtility.SetDirty(mayorUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        int corrupt = 0, pragmatic = 0, reformist = 0;
        foreach (var m in mayors.Mayors)
        {
            if (m.trait == MayorTrait.Corrupt) corrupt++;
            else if (m.trait == MayorTrait.Reformist) reformist++;
            else pragmatic++;
        }
        Debug.Log("TAHAP28_OK saved=" + saved +
                  " waliKota=" + mayors.Mayors.Count +
                  " korup=" + corrupt +
                  " pragmatis=" + pragmatic +
                  " reformis=" + reformist +
                  " tombolWaliKota=" + (mayorUi.ToggleRoot != null) +
                  " panel=" + (mayorUi.PanelRoot != null));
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
