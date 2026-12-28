using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 47: Radio Meksiko &amp; Musik Latar Dinamis
/// (Adaptive Audio), idempoten, tidak menjalankan setup
/// tahap lain.
/// - Scene Main: MexicanRadioSystem (3 kanal prosedural
///   Desert Corridos / Late Night Lounge / Tactical
///   Tension + lapisan perkusi tegangan crossfade saat
///   raid polisi / turf war / serangan rival) dan
///   MexicanRadioUI (widget radio kompak kiri-bawah HUD).
/// GameAudioManager Tahap 14 tidak diubah; radio hanya
/// meredam sumber gitar lamanya selama radio menyala.
/// Kanal/daya/statistik ikut save JSON SaveLoadManager.
/// Batchmode: -executeMethod SetupTahap47.Run
/// </summary>
public static class SetupTahap47
{
    [MenuItem("GameTycoon/Setup Tahap 47 Radio Meksiko")]
    public static void Run()
    {
        SetupScene("Assets/Scenes/Main.unity");
        AssetDatabase.SaveAssets();
    }

    static void SetupScene(string path)
    {
        EditorSceneManager.OpenScene(path);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var radio = Ensure<MexicanRadioSystem>(
            "Tahap47RadioMeksiko");
        radio.Init();
        radio.ResetRadio();
        EditorUtility.SetDirty(radio);

        var radioUi = Ensure<MexicanRadioUI>(
            "Tahap47RadioUI");
        radioUi.Init(canvas);
        radioUi.Refresh();
        EditorUtility.SetDirty(radioUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), path);
        Debug.Log("TAHAP47_OK scene=" + path + " saved=" + saved +
                  " kanal=" + radio.ChannelName +
                  " frekuensi=" + radio.ChannelFrequency +
                  " klipDetik=" + radio.ClipSeconds(0) + "/" +
                  radio.ClipSeconds(1) + "/" +
                  radio.ClipSeconds(2) +
                  " perkusiDetik=" + radio.TensionClipSeconds +
                  " widget=" + (radioUi.WidgetRoot != null) +
                  " layar=" + radioUi.DisplayText);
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
