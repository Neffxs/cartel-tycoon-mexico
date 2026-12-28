using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Camera;
using GameTycoon.Core;

/// Foto QA rumah detail Sketchfab: staging 5 model +
/// 3 foto final kota. Scene tidak disimpan.
public static class FotoRumahDetail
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
          { _red++; Debug.Log("RD_RED " + cond); } };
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
        Debug.Log("RD placed=" + sf.Placed);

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
        foreach (var l in Object.FindObjectsByType<Light>(
                     FindObjectsSortMode.None))
            if (l.type == LightType.Directional)
            {
                l.color = new Color(1f, 0.90f, 0.74f);
                l.intensity = 1.35f;
                l.shadows = LightShadows.Soft;
                l.shadowStrength = 0.78f;
                l.transform.rotation =
                    Quaternion.Euler(42f, -32f, 0f);
            }
        RenderSettings.ambientMode =
            UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor =
            new Color(0.40f, 0.50f, 0.68f);
        RenderSettings.ambientEquatorColor =
            new Color(0.60f, 0.54f, 0.44f);
        RenderSettings.ambientGroundColor =
            new Color(0.36f, 0.30f, 0.24f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.92f, 0.80f, 0.64f);
        RenderSettings.fogStartDistance = 700f;
        RenderSettings.fogEndDistance = 2300f;

        // Pemanasan shader transparan.
        _iso.SetDesired(new Vector3(-60f, 0f, 120f), 16f, 620f);
        _iso.SetCinematic(50f, 0f);
        _iso.SnapToDesired();
        _cam.Render(); _cam.Render();

        Report();
        // Etalase Valle NE di (-188,92).
        Shoot(new Vector3(-90f, 0f, 100f), 0f, 78f, 42f,
              "rumahdetail-foto1-fasad-rumah.png");
        Shoot(new Vector3(-90f, 0f, 116f), 0f, 74f, 34f,
              "rumahdetail-foto2-gereja-industrial.png");
        // Foto final 3: vista kota.
        Shoot(new Vector3(-60f, 0f, 120f), 16f, 620f, 50f,
              "rumahdetail-foto3-vista-kota.png");
        _cam.targetTexture = null;
        Debug.Log("FOTO_RUMAHDETAIL_OK redErrors=" + _red);
    }

    static void Report()
    {
        int renderers = 0, pink = 0;
        long tris = 0;
        var mats = new System.Collections.Generic.HashSet<int>();
        foreach (var r in Object.FindObjectsByType<Renderer>(
                     FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy)
                continue;
            renderers++;
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
                tris += mf.sharedMesh.triangles.Length / 3;
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || m.shader == null ||
                    m.shader.name.Contains("Error")) pink++;
                else mats.Add(m.GetInstanceID());
            }
        }
        Debug.Log("RD_BUKTI renderersAktif=" + renderers +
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
        Debug.Log("RD_SAVED " + file);
    }
}
