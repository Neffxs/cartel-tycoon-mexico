using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 19: gaji harian letnan, loyalitas & risiko pengkhianatan
/// (idempoten, tidak menjalankan setup tahap lain).
/// Sistemnya memperluas LieutenantSystem yang sudah ada di scene
/// (bonus trait Tahap 12 tidak diubah): 60 detik = 1 hari game,
/// gaji harian dibayar dari CleanCash, loyalitas 0-100% turun bila
/// gaji terlewat / bertugas di zona heat tinggi tanpa istirahat,
/// dan loyalitas 0% memicu pengkhianatan (curi DirtyCash dari
/// brankas atau bocorkan lokasi bangunan ke polisi). UI modal
/// LETNAN mendapat bar loyalitas + banner pengkhianatan; keadaan
/// disimpan SaveLoadManager ke save JSON yang sama.
/// Setup ini hanya memastikan komponen sistem + UI ada di scene.
/// Batchmode: -executeMethod SetupTahap19.Run
/// </summary>
public static class SetupTahap19
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 19 Loyalitas Letnan")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);

        var system = Object.FindFirstObjectByType<LieutenantSystem>();
        var ui = Object.FindFirstObjectByType<LieutenantUI>();
        if (system == null || ui == null)
        {
            var go = new GameObject("Tahap19LieutenantLoyalty");
            if (system == null) system = go.AddComponent<LieutenantSystem>();
            if (ui == null) ui = go.AddComponent<LieutenantUI>();
            EditorUtility.SetDirty(go);
        }
        system.Init();
        var canvas = Object.FindFirstObjectByType<Canvas>();
        ui.Init(canvas);
        ui.CloseModal();
        ui.CloseBetrayalBanner();
        EditorUtility.SetDirty(system);
        EditorUtility.SetDirty(ui);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        int totalDaily = 0;
        foreach (var def in LieutenantSystem.Definitions)
            totalDaily += def.dailySalary;
        Debug.Log("TAHAP19_OK saved=" + saved +
                  " letnan=" + LieutenantSystem.Definitions.Length +
                  " gajiHarianSemua=" + totalDaily +
                  " hariDetik=" + LieutenantSystem.DayLengthSeconds +
                  " loyalitasAwal=" + LieutenantSystem.InitialLoyalty +
                  " telatGaji=-" +
                  LieutenantSystem.MissedSalaryLoyaltyLoss +
                  " ambangHeat=" + LieutenantSystem.HighHeatThreshold +
                  " modal=" + (ui.ModalRoot != null) +
                  " bannerPengkhianatan=" + (ui.BetrayalRoot != null));
    }
}
