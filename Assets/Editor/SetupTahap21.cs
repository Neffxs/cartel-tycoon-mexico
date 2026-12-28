using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 21: Pos Pemeriksaan Jalan Raya (idempoten, tidak
/// menjalankan setup tahap lain). PoliceCheckpointSystem
/// mendirikan pos sementara (barikade + mobil patroli + petugas)
/// di jalan raya utama saat bintang Teror Nasional >= 2
/// (1/2/3/4 pos di 2/3/4/5 bintang, berpindah tiap 75 detik).
/// Kurir bermuatan yang lewat dihentikan & diperiksa berdasar
/// rating penyamaran + status suap petugas: gagal = muatan
/// disita, gagal telak = penyergapan (sita semua + denda).
/// Statistik + sisa suap disimpan SaveLoadManager ke save JSON.
/// Setup ini hanya memastikan komponen sistem + UI ada di Main.
/// Batchmode: -executeMethod SetupTahap21.Run
/// </summary>
public static class SetupTahap21
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 21 Pos Pemeriksaan")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);

        var system = Object.FindFirstObjectByType<PoliceCheckpointSystem>();
        var ui = Object.FindFirstObjectByType<CheckpointUI>();
        if (system == null || ui == null)
        {
            var go = new GameObject("Tahap21Checkpoint");
            if (system == null)
                system = go.AddComponent<PoliceCheckpointSystem>();
            if (ui == null) ui = go.AddComponent<CheckpointUI>();
            EditorUtility.SetDirty(go);
        }
        var eco = Object.FindFirstObjectByType<EconomyAndHeatManager>();
        if (eco != null) eco.Init();
        system.Init();
        var canvas = Object.FindFirstObjectByType<Canvas>();
        ui.Init(canvas);
        ui.ClosePanel();
        ui.CloseBanner();
        EditorUtility.SetDirty(system);
        EditorUtility.SetDirty(ui);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP21_OK saved=" + saved +
                  " bintangMin=" + PoliceCheckpointSystem.MinStars +
                  " posPerBintang2-5=" +
                  PoliceCheckpointSystem.DesiredCount(2) + "/" +
                  PoliceCheckpointSystem.DesiredCount(3) + "/" +
                  PoliceCheckpointSystem.DesiredCount(4) + "/" +
                  PoliceCheckpointSystem.DesiredCount(5) +
                  " radiusPeriksa=" +
                  PoliceCheckpointSystem.InspectionRadius +
                  " relokasiDetik=" +
                  PoliceCheckpointSystem.RelocateSeconds +
                  " suapDasar=$" + PoliceCheckpointSystem.BribeBaseCost +
                  " suapDurasi=" +
                  PoliceCheckpointSystem.BribeDurationSeconds +
                  " tombol=" + (ui.ToggleRoot != null) +
                  " panel=" + (ui.PanelRoot != null) +
                  " banner=" + (ui.BannerRoot != null));
    }
}
