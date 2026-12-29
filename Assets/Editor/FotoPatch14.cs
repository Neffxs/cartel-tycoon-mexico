using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Camera;
using GameTycoon.Core;

/// Foto QA Patch14: 4 screenshot 1920x1080 + hitungan
/// pohon/bangunan kota/markas rival/tris/drawcall/pink.
/// Scene tidak disimpan.
public static class FotoPatch14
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
          { _red++; Debug.Log("P14_RED " + cond); } };
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        _cam = Object.FindFirstObjectByType<UnityEngine.Camera>();
        _iso = _cam.GetComponent<MobileIsometricCamera>();
        var economy =
            Object.FindFirstObjectByType<EconomyAndHeatManager>();
        economy.Init();
        foreach (var canvas in Object.FindObjectsByType<Canvas>(
                     FindObjectsSortMode.None))
            canvas.enabled = false;
        _outDir = System.Environment.GetFolderPath(
                      System.Environment.SpecialFolder.UserProfile)
                  + "/workspace/your_files/game-tycoon-preview";
        Directory.CreateDirectory(_outDir);
        _rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        _cam.targetTexture = _rt;
        _cam.aspect = (float)W / H;

        var hd = new GameObject("VisualHDFoto")
            .AddComponent<VisualHD>();
        hd.Apply();
        var biome = new GameObject("BiomeFoto")
            .AddComponent<BiomeMexico>();
        biome.Apply();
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
        var sf = new GameObject("SketchfabFoto")
            .AddComponent<SketchfabBestVisual>();
        sf.Apply();
        var town = new GameObject("TownRivalFoto")
            .AddComponent<TownAndRivalVisual>();
        town.Apply();
        _p12.Enforce();
        Debug.Log("P14_COUNTS pohon=" + _p12.ForestTrees +
                  " sfPlaced=" + sf.Placed +
                  " kotaBangunanP14=" + town.TownBuildings +
                  " markasRival=" + town.RivalBases +
                  " tiang=" + town.Poles);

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

        _iso.SetDesired(new Vector3(-60f, 0f, 120f), 16f, 620f);
        _iso.SetCinematic(50f, 0f);
        _iso.SnapToDesired();
        _cam.Render(); _cam.Render();

        Report();
        // 1: zoom out 10 region.
        Shoot(new Vector3(0f, 0f, -10f), 0f, 1180f, 56f,
              "patch14-foto1-peta.png");
        // 2: kota Valle Inicial (plaza -90,108; fasilitas z~70).
        Shoot(new Vector3(-88f, 0f, 72f), 0f, 118f, 44f,
              "patch14-foto2-kota-valle.png");
        // 3: markas rival Llanos del Centro NW (104,96).
        Shoot(new Vector3(84f, 0f, 92f), 0f, 98f, 44f,
              "patch14-foto3-markas-rival.png");
        // 4: Port Costa Esmeralda + pantai/kapal.
        Shoot(new Vector3(-532f, 0f, 2f), 0f, 178f, 46f,
              "patch14-foto4-port-aerodromo.png");
        _cam.targetTexture = null;
        Debug.Log("FOTO_PATCH14_OK redErrors=" + _red);
    }

    static void Report()
    {
        int renderers = 0, pink = 0, drawEst = 0;
        long tris = 0;
        var mats = new System.Collections.Generic.HashSet<int>();
        foreach (var r in Object.FindObjectsByType<Renderer>(
                     FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy)
                continue;
            renderers++;
            drawEst += r.sharedMaterials.Length;
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
                tris += (long)(mf.sharedMesh.triangles.Length / 3) *
                        Mathf.Max(1, r.sharedMaterials.Length);
            var smr = r as SkinnedMeshRenderer;
            if (smr != null && smr.sharedMesh != null)
                tris += smr.sharedMesh.triangles.Length / 3;
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || m.shader == null ||
                    m.shader.name.Contains("Error")) pink++;
                else mats.Add(m.GetInstanceID());
            }
        }
        Debug.Log("P14_BUKTI renderersAktif=" + renderers +
                  " trisAktifSemua=" + tris +
                  " drawCallEstSemua=" + drawEst +
                  " materialUnik=" + mats.Count +
                  " pink=" + pink);
    }

    static void Shoot(Vector3 target, float yaw, float zoom,
                      float pitch, string file)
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
        var culling =
            Object.FindFirstObjectByType<PropCullingManager>();
        if (culling != null) culling.Refresh();
        Canvas.ForceUpdateCanvases();
        _cam.Render();
        RenderTexture.active = _rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(_outDir, file),
                           tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = null;
        Debug.Log("P14_SAVED " + file);
    }
}
