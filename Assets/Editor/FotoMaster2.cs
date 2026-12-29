using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Camera;
using GameTycoon.Core;

/// Foto QA Master Overhaul TAHAP 2: 5 screenshot 1920x1080
/// (render 2560x1440 downscale) + hitungan bangunan kota/
/// markas rival/draw call zoom-out/active tris/material
/// unik/pink. Scene tidak disimpan.
public static class FotoMaster2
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
          { _red++; Debug.Log("M2_RED " + cond); } };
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
        _rt = new RenderTexture(W, H, 24,
            RenderTextureFormat.ARGB32) { antiAliasing = 4 };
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
        var master = new GameObject("Master2Foto")
            .AddComponent<MasterOverhaulVisual>();
        master.Apply();
        _p12.Enforce();
        Debug.Log("M2_COUNTS pohon=" + _p12.ForestTrees +
                  " kotaBangunan=" + master.CityBuildings +
                  " perKota=" +
                  string.Join(",", master.BuildingsPerCity) +
                  " markasRival=" + master.RivalBases +
                  " combineMesh=" + master.CombinedMeshes +
                  " combineTris=" + master.CombinedTris);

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

        // Zoom-out penuh dulu untuk ukur draw call aktif.
        _iso.SetDesired(new Vector3(0f, 0f, -10f), 0f, 1180f);
        _iso.SetCinematic(56f, 0f);
        _iso.SnapToDesired();
        var culling =
            Object.FindFirstObjectByType<PropCullingManager>();
        if (culling != null) culling.Refresh();
        _cam.Render(); _cam.Render();
        Report("ZOOMOUT");

        Shoot(new Vector3(0f, 0f, -10f), 0f, 1180f, 56f,
              "master2-foto1-fullmap.png");
        Shoot(new Vector3(-112f, 0f, 82f), 0f, 205f, 46f,
              "master2-foto2-valle.png");
        Shoot(new Vector3(72f, 0f, 92f), 0f, 105f, 44f,
              "master2-foto3-rival.png");
        Shoot(new Vector3(-528f, 0f, 0f), 0f, 185f, 46f,
              "master2-foto4-puerto.png");
        Shoot(new Vector3(448f, 0f, -12f), 0f, 195f, 46f,
              "master2-foto5-aerodromo.png");
        _cam.targetTexture = null;
        Debug.Log("FOTO_MASTER2_OK redErrors=" + _red);
    }

    static void Report(string label)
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
            drawEst += Mathf.Max(1, r.sharedMaterials.Length);
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
                tris += mf.sharedMesh.triangles.Length / 3;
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
        var byRoot = new System.Collections.Generic
            .Dictionary<string, int>();
        foreach (var r in Object.FindObjectsByType<Renderer>(
                     FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy)
                continue;
            Transform top = r.transform;
            while (top.parent != null) top = top.parent;
            byRoot.TryGetValue(top.name, out int c);
            byRoot[top.name] = c + 1;
        }
        var sorted = new System.Collections.Generic
            .List<System.Collections.Generic
                .KeyValuePair<string, int>>(byRoot);
        sorted.Sort((a, b) => b.Value.CompareTo(a.Value));
        for (int i = 0; i < Mathf.Min(18, sorted.Count); i++)
            Debug.Log("M2_ROOT " + sorted[i].Key + "=" +
                      sorted[i].Value);
        Debug.Log("M2_BUKTI_" + label +
                  " renderersAktif=" + renderers +
                  " drawCallEst=" + drawEst +
                  " trisAktif=" + tris +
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
        Debug.Log("M2_SAVED " + file);
    }
}
