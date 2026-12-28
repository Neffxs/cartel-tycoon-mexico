using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 23: Efek Visual Dunia Hidup & Laporan Keuangan Harian
/// (idempoten, tidak menjalankan setup tahap lain).
/// - DailyLedgerManager: buku harian 60 detik/hari (selaras gaji
///   Tahap 19) mencatat transaksi nyata ekspor/legal/cuci/suap/
///   gaji/pengeluaran lain; akhir hari menutup buku + popup.
/// - WorldAmbienceSystem: lampu kendaraan senja/malam + peredupan
///   matahari lembut, asap partikel Lab/Laundromat beroperasi,
///   sirene merah-biru berkedip di bangunan kena raid.
/// - DailyLedgerUI: tombol LEDGER + popup collapsible.
/// Batchmode: -executeMethod SetupTahap23.Run
/// </summary>
public static class SetupTahap23
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 23 Dunia Hidup & Ledger")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var ledger = Ensure<DailyLedgerManager>("Tahap23DailyLedger");
        ledger.Init();
        var ambience = Ensure<WorldAmbienceSystem>("Tahap23WorldAmbience");
        ambience.Init();
        var ledgerUi = Ensure<DailyLedgerUI>("Tahap23DailyLedgerUI");
        ledgerUi.Init(canvas);
        ledgerUi.ClosePanel();
        EditorUtility.SetDirty(ledger);
        EditorUtility.SetDirty(ambience);
        EditorUtility.SetDirty(ledgerUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP23_OK saved=" + saved +
                  " ledger=" + (ledger != null) +
                  " hariDetik=" + DailyLedgerManager.DayLengthSeconds +
                  " ambience=" + (ambience != null) +
                  " fase=" + ambience.PhaseName +
                  " lampuKendaraan=" + ambience.HeadlightsOn +
                  " panelLedger=" + (ledgerUi.PanelRoot != null) +
                  " tombolLedger=" + (ledgerUi.ToggleRoot != null));
    }

    static T Ensure<T>(string goName) where T : Component
    {
        var existing = Object.FindFirstObjectByType<T>();
        if (existing != null) return existing;
        var go = new GameObject(goName);
        var component = go.AddComponent<T>();
        EditorUtility.SetDirty(go);
        return component;
    }
}
