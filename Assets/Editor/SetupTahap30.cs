using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 30: Pinjaman Bank Darurat &amp; Aset Mewah (idempoten,
/// tidak menjalankan setup tahap lain).
/// - BankLoanLuxurySystem di scene (gedung BANCO + 3 lahan
///   DIJUAL di Valle Inicial: Hacienda/Nightclub/Monument,
///   pinjaman cicilan harian, reputasi &amp; slot letnan, save JSON).
/// - BankLuxuryUI di scene: tombol BANK + panel, dari kode.
/// Batchmode: -executeMethod SetupTahap30.Run
/// </summary>
public static class SetupTahap30
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 30 Bank & Aset Mewah")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);
        var canvas = Object.FindFirstObjectByType<Canvas>();
        var territory = Object.FindFirstObjectByType<TerritoryManager>();
        if (territory != null) territory.Init();

        var bank = Ensure<BankLoanLuxurySystem>(
            "Tahap30BankLoanLuxurySystem");
        bank.Init();
        EditorUtility.SetDirty(bank);

        var bankUi = Ensure<BankLuxuryUI>("Tahap30BankLuxuryUI");
        bankUi.Init(canvas);
        EditorUtility.SetDirty(bankUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP30_OK saved=" + saved +
                  " aset=" + BankLoanLuxurySystem.Definitions.Length +
                  " dimiliki=" + bank.OwnedCount +
                  " maksLetnan=" + bank.MaxLieutenants +
                  " pinjamanAktif=" + bank.HasActiveLoan +
                  " posisiHacienda=" +
                  BankLoanLuxurySystem.Definitions[0].position +
                  " tombolBank=" + (bankUi.ToggleRoot != null) +
                  " panel=" + (bankUi.PanelRoot != null));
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
