using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 15: peta raksasa + minimap interaktif + optimasi HP
/// (idempoten, tidak menjalankan setup tahap lain).
/// Adaptasi jujur blueprint: peta yang sudah ada 800x800 dengan 10
/// wilayah bernama + 3 highway penghubung + PropCullingManager +
/// GPU Instancing material (Tahap 5 redesign + Tahap 14), lebih
/// besar dari blueprint 500x500/8 wilayah, jadi peta TIDAK dikecilkan
/// dan bangunan/manager Tahap 1-14 tidak disentuh. Yang dipasang:
/// 1) MinimapUI di GO "Tahap15Minimap" (panel kanan atas di bawah
///    kolom tombol HUD, ketuk/seret untuk meluncurkan kamera).
/// 2) PropCullingManager diperketat: minVisibleRadius 260 -> 90,
///    zoomRadiusFactor 1,7 -> 2,2, interval 0,5 -> 0,35 detik
///    (hysteresis ada di kode).
/// 3) GPU Instancing diverifikasi/diaktifkan di semua material
///    Assets/_Project; wilayah + highway diverifikasi keberadaannya.
/// </summary>
public static class SetupTahap15
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 15 Minimap Peta Raksasa")]
    public static void Run()
    {
        int instancingFixed = EnableGpuInstancing(out int materialsTotal,
                                                 out int instancingOn);

        EditorSceneManager.OpenScene(MainScene);

        // ---- verifikasi peta/wilayah/highway yang sudah ada
        var territory = Object.FindFirstObjectByType<TerritoryManager>();
        int regionCount = territory != null && territory.regions != null
            ? territory.regions.Length : 0;
        string regionNames = "";
        if (regionCount > 0)
            foreach (var r in territory.regions)
                regionNames += (regionNames.Length > 0 ? ", " : "") +
                               r.regionName;
        int highways = 0;
        foreach (string name in new[]
                 { "HighwayUtaraSelatan", "HighwayTimurBaratUtara",
                   "HighwayTimurBaratSelatan" })
            if (GameObject.Find(name) != null) highways++;

        // ---- culling diperketat
        var culling = Object.FindFirstObjectByType<PropCullingManager>();
        if (culling != null)
        {
            culling.minVisibleRadius = 90f;
            culling.zoomRadiusFactor = 2.2f;
            culling.checkInterval = 0.35f;
            EditorUtility.SetDirty(culling);
        }

        // ---- minimap
        var old = GameObject.Find("Tahap15Minimap");
        if (old != null) Object.DestroyImmediate(old);
        var go = new GameObject("Tahap15Minimap");
        var minimap = go.AddComponent<MinimapUI>();
        var canvas = Object.FindFirstObjectByType<Canvas>();
        minimap.Init(canvas);
        EditorUtility.SetDirty(go);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP15_OK saved=" + saved +
                  " regions=" + regionCount +
                  " highways=" + highways + "/3" +
                  " minimapPanel=" + (minimap.PanelRoot != null) +
                  " minimapRegions=" + minimap.RegionRectCount +
                  " culling=" + (culling != null) +
                  " cullRoots=" + (culling != null && culling.cullRoots != null
                      ? culling.cullRoots.Length : 0) +
                  " minVisibleRadius=" + (culling != null
                      ? culling.minVisibleRadius : -1f) +
                  " zoomRadiusFactor=" + (culling != null
                      ? culling.zoomRadiusFactor : -1f) +
                  " materials=" + materialsTotal +
                  " instancingOn=" + instancingOn +
                  " instancingFixed=" + instancingFixed +
                  " wilayah=[" + regionNames + "]");
    }

    static int EnableGpuInstancing(out int total, out int on)
    {
        total = 0;
        on = 0;
        int fixedCount = 0;
        foreach (string guid in AssetDatabase.FindAssets(
                     "t:Material", new[] { "Assets/_Project" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;
            total++;
            if (!mat.enableInstancing)
            {
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                fixedCount++;
            }
            if (mat.enableInstancing) on++;
        }
        return fixedCount;
    }
}
