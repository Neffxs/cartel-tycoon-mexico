using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 20: sistem 5 bintang Teror Nasional + kontrak pasar
/// dinamis (idempoten, tidak menjalankan setup tahap lain).
/// EconomyAndHeatManager diperluas (skor teror 0-100 di samping
/// heat lokal, raid lama utuh): 1-2 bintang patroli polisi lokal,
/// 3 bintang van SWAT taktis, 4-5 bintang helikopter DEA federal
/// yang memblokade jalan dan memperlambat kurir. DynamicContract-
/// Manager menawarkan kontrak ekspor berwaktu berkala (bonus
/// CleanCash + reputasi). Keadaan disimpan SaveLoadManager ke
/// save JSON yang sama. Setup ini hanya memastikan komponen
/// sistem + UI ada di scene Main.
/// Batchmode: -executeMethod SetupTahap20.Run
/// </summary>
public static class SetupTahap20
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 20 Teror Nasional & Kontrak")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);

        var response = Object.FindFirstObjectByType<TerrorResponseSystem>();
        var contracts = Object.FindFirstObjectByType<DynamicContractManager>();
        var ui = Object.FindFirstObjectByType<TerrorContractUI>();
        if (response == null || contracts == null || ui == null)
        {
            var go = new GameObject("Tahap20TerrorContract");
            if (response == null)
                response = go.AddComponent<TerrorResponseSystem>();
            if (contracts == null)
                contracts = go.AddComponent<DynamicContractManager>();
            if (ui == null) ui = go.AddComponent<TerrorContractUI>();
            EditorUtility.SetDirty(go);
        }
        var eco = Object.FindFirstObjectByType<EconomyAndHeatManager>();
        if (eco != null) eco.Init();
        response.Init();
        contracts.Init();
        var canvas = Object.FindFirstObjectByType<Canvas>();
        ui.Init(canvas);
        ui.ClosePanel();
        ui.CloseBanner();
        EditorUtility.SetDirty(response);
        EditorUtility.SetDirty(contracts);
        EditorUtility.SetDirty(ui);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP20_OK saved=" + saved +
                  " ambangBintang=" +
                  string.Join("/", EconomyAndHeatManager
                      .TerrorStarThresholds) +
                  " terorPerHeat=" +
                  EconomyAndHeatManager.TerrorPerHeat +
                  " terorPerRaid=" +
                  EconomyAndHeatManager.TerrorPerRaid +
                  " blokadeFaktor=" +
                  TerrorResponseSystem.BlockadeSpeedFactor +
                  " tawaranPertamaDetik=" +
                  DynamicContractManager.FirstOfferDelaySeconds +
                  " intervalTawaranDetik=" +
                  DynamicContractManager.OfferIntervalSeconds +
                  " panelBintang=" + (ui.StarsRoot != null) +
                  " panelKontrak=" + (ui.PanelRoot != null) +
                  " banner=" + (ui.BannerRoot != null));
    }
}
