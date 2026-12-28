using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 49: Log Riwayat Kejadian &amp; Optimasi Object
/// Pooling (Zero-GC), idempoten, tidak menjalankan setup
/// tahap lain.
/// - Scene Main: ObjectPoolManager (pool generik
///   proyektil/ledakan/tas uang/teks melayang, prewarm
///   24/8/16/16), EventHistorySystem (koran kronologis
///   transaksi besar/raid/pertempuran/dunia dari event
///   nyata + efek pool), dan EventHistoryUI (tombol
///   KORAN, panel surat kabar + tab filter + statistik
///   pool). Script gameplay lama tidak diubah. Log +
///   statistik pool ikut save JSON SaveLoadManager.
/// Batchmode: -executeMethod SetupTahap49.Run
/// </summary>
public static class SetupTahap49
{
    [MenuItem("GameTycoon/Setup Tahap 49 Koran Pooling")]
    public static void Run()
    {
        SetupScene("Assets/Scenes/Main.unity");
        AssetDatabase.SaveAssets();
    }

    static void SetupScene(string path)
    {
        EditorSceneManager.OpenScene(path);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var pool = Ensure<ObjectPoolManager>("Tahap49Pool");
        pool.Init();
        pool.ResetPools();
        EditorUtility.SetDirty(pool);

        var history = Ensure<EventHistorySystem>(
            "Tahap49Riwayat");
        history.Init();
        history.ResetHistory();
        EditorUtility.SetDirty(history);

        var historyUi = Ensure<EventHistoryUI>("Tahap49KoranUI");
        historyUi.Init(canvas);
        historyUi.ClosePanel();
        historyUi.Refresh();
        EditorUtility.SetDirty(historyUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), path);
        Debug.Log("TAHAP49_OK scene=" + path + " saved=" + saved +
                  " poolDibuat=" + pool.TotalCreated +
                  " proyektil=" + pool.Projectiles.IdleCount +
                  " ledakan=" + pool.Explosions.IdleCount +
                  " tasUang=" + pool.CashBags.IdleCount +
                  " teks=" + pool.FloatingTexts.IdleCount +
                  " entri=" + history.Entries.Count +
                  " tombol=" +
                  (historyUi.NewspaperButtonRoot != null) +
                  " panel=" + (historyUi.PanelRoot != null));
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
