using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 34: Pohon Skill Letnan &amp; Spesialisasi Peran
/// (idempoten, tidak menjalankan setup tahap lain).
/// - Tidak ada objek scene baru: LieutenantSystem yang sudah ada
///   diperluas XP/level + pohon skill 3 cabang (Smuggler /
///   Enforcer / Negotiator x 3 tier), LieutenantUI yang sudah
///   ada mendapat tombol SKILL per baris roster + panel pohon
///   skill + toast naik level, dibangun ulang dari kode.
/// - Data letnan lama (rekrut/tugas/loyalitas/Capo) tidak
///   dihapus; progres skill disimpan ke save JSON.
/// Batchmode: -executeMethod SetupTahap34.Run
/// </summary>
public static class SetupTahap34
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 34 Pohon Skill Letnan")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(MainScene);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var system = Object.FindFirstObjectByType<LieutenantSystem>();
        if (system != null) system.Init();

        var ui = Object.FindFirstObjectByType<LieutenantUI>();
        if (ui != null) ui.Init(canvas);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP34_OK saved=" + saved +
                  " sistem=" + (system != null) +
                  " letnan=" + LieutenantSystem.Definitions.Length +
                  " skillNode=" +
                  LieutenantSystem.SkillDefinitions.Length +
                  " modal=" + (ui != null && ui.ModalRoot != null) +
                  " panelSkill=" + (ui != null && ui.SkillRoot != null) +
                  " toastLevel=" +
                  (ui != null && ui.LevelUpRoot != null));
    }
}
