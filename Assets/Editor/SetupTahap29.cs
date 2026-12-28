using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 29: Kemakmuran Kota Netral &amp; Opini Penduduk Lokal
/// (idempoten, tidak menjalankan setup tahap lain).
/// - TownProsperityManager di scene (4 kota netral existing,
///   overlay pasar prosedural, pasokan barang legal, efek cap
///   pencucian uang &amp; laporan warga, save JSON).
/// - TownProsperityUI di scene: tombol KOTA + panel pasokan,
///   dibangun dari kode.
/// Bangunan kota netral lama tidak diubah setup-nya.
/// Batchmode: -executeMethod SetupTahap29.Run
/// </summary>
public static class SetupTahap29
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 29 Kota Netral")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);
        var canvas = Object.FindFirstObjectByType<Canvas>();
        var territory = Object.FindFirstObjectByType<TerritoryManager>();
        if (territory != null) territory.Init();

        var towns = Ensure<TownProsperityManager>(
            "Tahap29TownProsperityManager");
        towns.Init();
        EditorUtility.SetDirty(towns);

        var townUi = Ensure<TownProsperityUI>("Tahap29TownProsperityUI");
        townUi.Init(canvas);
        EditorUtility.SetDirty(townUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        var llanos = towns.TownNamed("Llanos del Centro");
        Debug.Log("TAHAP29_OK saved=" + saved +
                  " kota=" + towns.Towns.Count +
                  " llanos=" + (llanos != null) +
                  " kemakmuranAwal=" +
                  (llanos != null
                      ? llanos.prosperity.ToString("F0") : "-") +
                  " opiniAwal=" +
                  (llanos != null
                      ? llanos.opinion.ToString("F0") : "-") +
                  " posisiLlanos=" + (llanos != null ? llanos.position.ToString() : "-") +
                  " tombolKota=" + (townUi.ToggleRoot != null) +
                  " panel=" + (townUi.PanelRoot != null));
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
