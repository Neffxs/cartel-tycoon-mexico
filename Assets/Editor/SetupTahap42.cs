using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 42: Kustomisasi Nama, Bendera & Warna Armada Kartel
/// (idempoten, tidak menjalankan setup tahap lain).
/// - Scene Main: CartelBrandingSystem + CartelBrandingUI
///   (tombol BRAND di atas LEGACY + popup branding).
/// - Scene MainMenu: komponen yang sama (tombol BRAND di
///   bawah LEGACY kanan atas) agar branding bisa diatur
///   sebelum game mulai; tersimpan di file branding JSON.
/// Prefab kendaraan/bangunan tidak diubah (tint runtime).
/// Batchmode: -executeMethod SetupTahap42.Run
/// </summary>
public static class SetupTahap42
{
    [MenuItem("GameTycoon/Setup Tahap 42 Branding Kartel")]
    public static void Run()
    {
        SetupScene("Assets/Scenes/Main.unity");
        SetupScene("Assets/Scenes/MainMenu.unity");
        AssetDatabase.SaveAssets();
    }

    static void SetupScene(string path)
    {
        EditorSceneManager.OpenScene(path);
        var canvas = Object.FindFirstObjectByType<Canvas>();

        var branding = Ensure<CartelBrandingSystem>(
            "Tahap42CartelBranding");
        branding.Init();
        EditorUtility.SetDirty(branding);

        var brandingUi = Ensure<CartelBrandingUI>(
            "Tahap42CartelBrandingUI");
        brandingUi.Init(canvas);
        brandingUi.Refresh();
        EditorUtility.SetDirty(brandingUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), path);
        Debug.Log("TAHAP42_OK scene=" + path + " saved=" + saved +
                  " sistem=" + (branding != null) +
                  " nama=" + branding.CartelName +
                  " emblem=" + branding.EmblemName +
                  " utama=" +
                  CartelBrandingSystem.ColorNames[
                      branding.PrimaryIndex] +
                  " sekunder=" +
                  CartelBrandingSystem.ColorNames[
                      branding.SecondaryIndex] +
                  " panel=" + (brandingUi.PanelRoot != null) +
                  " tombol=" + (brandingUi.ToggleRoot != null));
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
