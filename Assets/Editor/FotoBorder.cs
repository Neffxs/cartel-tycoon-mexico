using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Camera;
using GameTycoon.Core;

/// Foto QA garis batas putus-putus transparan.
/// Setup visual sama FotoPatch15, scene tidak disimpan.
public static class FotoBorder
{
    const int W = 1920, H = 1080;
    static UnityEngine.Camera _cam;
    static MobileIsometricCamera _iso;
    static RenderTexture _rt;
    static string _outDir;
    static int _red;
    static ContinuousMapMexico _kontinu;
    static Prompt12VisualFinal _p12;

    public static void Run()
    {
        Application.logMessageReceived += (cond, stack, type) =>
        { if (type == LogType.Error || type == LogType.Exception)
          { _red++; Debug.Log("BORDER_RED " + cond); } };
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        _cam = Object.FindFirstObjectByType<UnityEngine.Camera>();
        _iso = _cam.GetComponent<MobileIsometricCamera>();
        Object.FindFirstObjectByType<EconomyAndHeatManager>()?.Init();
        foreach (var canvas in Object.FindObjectsByType<Canvas>(
                     FindObjectsSortMode.None))
            canvas.enabled = false;
        _outDir = System.Environment.GetFolderPath(
                      System.Environment.SpecialFolder.UserProfile)
                  + "/workspace/your_files/game-tycoon-preview";
        Directory.CreateDirectory(_outDir);
        _rt = new RenderTexture(W, H, 24,
            RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        _cam.targetTexture = _rt;
        _cam.aspect = (float)W / H;

        new GameObject("VisualHDFoto").AddComponent<VisualHD>().Apply();
        new GameObject("BiomeFoto").AddComponent<BiomeMexico>().Apply();
        _kontinu = new GameObject("KontinuFoto")
            .AddComponent<ContinuousMapMexico>();
        _kontinu.Apply();
        _kontinu.RefreshDynamic(true);
        var faseB = new GameObject("VisualFaseBFoto")
            .AddComponent<VisualFaseB>();
        faseB.GetType().GetMethod("Scan",
            BindingFlags.NonPublic | BindingFlags.Instance)
            ?.Invoke(faseB, null);
        _kontinu.RefreshDynamic(true);
        _p12 = new GameObject("Prompt12Foto")
            .AddComponent<Prompt12VisualFinal>();
        _p12.Apply();
        _p12.Enforce();
        new GameObject("SketchfabFoto")
            .AddComponent<SketchfabBestVisual>().Apply();
        new GameObject("TownRivalFoto")
            .AddComponent<TownAndRivalVisual>().Apply();
        new GameObject("Master2Foto")
            .AddComponent<MasterOverhaulVisual>().Apply();
        _p12.Enforce();
        _kontinu.RefreshDynamic(true);

        var camData = _cam.GetComponent<
            UnityEngine.Rendering.Universal
                .UniversalAdditionalCameraData>();
        if (camData != null)
        {
            camData.renderPostProcessing = false;
            camData.antialiasing =
                UnityEngine.Rendering.Universal
                    .AntialiasingMode.None;
        }

        ReportBorders("AWAL");
        Shoot(new Vector3(0f, 0f, -20f), 0f, 1400f, 72f,
              _outDir + "/border-foto1-topdown.png");
        Shoot(new Vector3(28f, 0f, 118f), 0f, 85f, 46f,
              _outDir + "/border-foto2-gameplay.png");

        // Uji unlock: paksa region 1 unlocked (scene tidak
        // disimpan), refresh, material border harus jadi
        // hijau pemain di kedua sistem.
        var mgr = Object.FindFirstObjectByType<TerritoryManager>();
        if (mgr != null && mgr.regions != null &&
            mgr.regions.Length > 1)
        {
            mgr.regions[1].unlocked = true;
            _kontinu.RefreshDynamic(true);
            _p12.Enforce();
            ReportBorders("UNLOCK1");
        }
        _cam.targetTexture = null;
        Debug.Log("FOTO_BORDER_OK redErrors=" + _red);
    }

    static void ReportBorders(string label)
    {
        int pink = 0, border = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(
                     FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy)
                continue;
            foreach (var m in r.sharedMaterials)
                if (m == null || m.shader == null ||
                    m.shader.name.Contains("Error")) pink++;
            if (r.name.StartsWith("PitaBatasP12") ||
                r.name.StartsWith("BatasOrganik_") ||
                r.name.StartsWith("RibbonBatas_"))
            {
                border++;
                var m = r.sharedMaterial;
                var mf = r.GetComponent<MeshFilter>();
                int tris = mf != null && mf.sharedMesh != null
                    ? mf.sharedMesh.triangles.Length / 3 : 0;
                Debug.Log("BORDER_" + label + " " + r.name +
                          " mat=" + (m != null ? m.name : "null") +
                          " alpha=" + (m != null
                              ? m.GetColor("_BaseColor").a
                                  .ToString("0.00") : "-") +
                          " tris=" + tris);
            }
        }
        Debug.Log("BORDER_REPORT_" + label +
                  " borderRenderers=" + border + " pink=" + pink);
    }

    static void Shoot(Vector3 target, float yaw, float zoom,
                      float pitch, string path)
    {
        _iso.SetDesired(target, yaw, zoom);
        _iso.SetCinematic(pitch, 0f);
        _iso.SnapToDesired();
        var economy =
            Object.FindFirstObjectByType<EconomyAndHeatManager>();
        if (economy != null)
            foreach (var b in economy.Buildings) b.TickBuilding(0f);
        _kontinu.TickTraffic(0.01f);
        _p12.Enforce();
        _kontinu.RefreshDynamic(true);
        var culling =
            Object.FindFirstObjectByType<PropCullingManager>();
        if (culling != null) culling.Refresh();
        Canvas.ForceUpdateCanvases();
        _cam.Render();
        RenderTexture.active = _rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = null;
        Debug.Log("BORDER_SAVED " + path);
    }
}
