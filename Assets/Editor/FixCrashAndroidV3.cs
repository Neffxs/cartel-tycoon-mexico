using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Fix crash Android v3 (persiapan aset, dijalankan sekali
/// sebelum build v3):
/// - Semua tekstur proyek: override platform Android ASTC 6x6,
///   maxTextureSize dibatasi 1024 (sebelumnya format otomatis
///   ETC2 dan batas 2048; tekstur terbesar 1024x1024).
/// - VolumeProfile MeksikoSore: 5 komponennya null semua
///   (sub-asset Bloom/Tonemapping/dll tidak pernah tersimpan
///   ke file .asset sejak Tahap 5) -> dibersihkan agar URP
///   tidak memproses komponen kosong di Android.
/// </summary>
public static class FixCrashAndroidV3
{
    public static void Run()
    {
        int textures = 0;
        foreach (string guid in AssetDatabase.FindAssets(
                     "t:Texture2D", new[] { "Assets/_Project" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(path)
                as TextureImporter;
            if (importer == null) continue;
            var settings = importer.GetPlatformTextureSettings(
                "Android");
            settings.overridden = true;
            settings.format = TextureImporterFormat.ASTC_6x6;
            settings.maxTextureSize =
                Mathf.Min(settings.maxTextureSize, 1024);
            settings.compressionQuality = 50;
            importer.SetPlatformTextureSettings(settings);
            importer.SaveAndReimport();
            textures++;
        }

        int removed = 0;
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(
            "Assets/_Project/Environment/MeksikoSoreVolumeProfile.asset");
        if (profile != null)
        {
            removed = profile.components.RemoveAll(c => c == null);
            EditorUtility.SetDirty(profile);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("FIXV3_ASET texturesASTC=" + textures +
                  " volumeNullDibuang=" + removed);
    }
}
