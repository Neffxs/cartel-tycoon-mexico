using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;

/// 3 foto diversifikasi bioma Meksiko: vista 4 bioma,
/// Valle hijau + Sierra pinus, pesisir berkelok + crane.
/// Scene tidak disimpan.
/// Batchmode: -executeMethod FotoBioma.Run
public static class FotoBioma
{
    const int W = 1920, H = 1080;
    static Camera _cam;
    static MobileIsometricCamera _iso;
    static RenderTexture _rt;
    static string _outDir;
    static int _red;

    public static void Run()
    {
        Application.logMessageReceived += (cond, stack, type) =>
        { if (type == LogType.Error || type == LogType.Exception)
          { _red++; Debug.Log("BIOMA_RED " + cond); } };
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        _cam = Object.FindFirstObjectByType<Camera>();
        _iso = _cam.GetComponent<MobileIsometricCamera>();
        var economy = Object.FindFirstObjectByType<EconomyAndHeatManager>();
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

        // Bangunan contoh di Valle Inicial (sebelum VisualHD
        // agar alas beton/peti/AC ikut terpasang).
        string[] row = { "Farm", "Lab", "Warehouse", "Laundromat",
            "ExportDock" };
        for (int i = 0; i < row.Length; i++)
            Place(row[i], -235f + i * 30f, 24f);

        var hd = new GameObject("VisualHDFoto").AddComponent<VisualHD>();
        hd.Apply();
        var biome = new GameObject("BiomeFoto")
            .AddComponent<BiomeMexico>();
        biome.Apply();
        var camData = _cam.GetComponent<
            UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        if (camData != null)
        {
            camData.renderPostProcessing = false;
            camData.antialiasing =
                UnityEngine.Rendering.Universal.AntialiasingMode.None;
        }
        foreach (var l in Object.FindObjectsByType<Light>(
                     FindObjectsSortMode.None))
            if (l.type == LightType.Directional)
            {
                l.color = new Color(1f, 0.886f, 0.69f);
                l.intensity = 1.35f;
                l.shadows = LightShadows.Soft;
                l.shadowStrength = 0.82f;
                l.transform.rotation = Quaternion.Euler(42f, -32f, 0f);
            }
        RenderSettings.ambientMode =
            UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.42f, 0.50f, 0.66f);
        RenderSettings.ambientEquatorColor =
            new Color(0.62f, 0.54f, 0.44f);
        RenderSettings.ambientGroundColor =
            new Color(0.38f, 0.30f, 0.22f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.93f, 0.80f, 0.62f);
        RenderSettings.fogStartDistance = 750f;
        RenderSettings.fogEndDistance = 2400f;

        foreach (var t in Object.FindObjectsByType<Transform>(
                     FindObjectsSortMode.None))
            if (t.name.StartsWith("Pad_"))
                foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    r.enabled = false;
        var faseB = new GameObject("VisualFaseBFoto")
            .AddComponent<VisualFaseB>();
        faseB.GetType().GetMethod("Scan",
            BindingFlags.NonPublic | BindingFlags.Instance)
            ?.Invoke(faseB, null);
        foreach (var b in economy.Buildings) b.TickBuilding(0f);

        // Bukti: tint oranye penuh mati, garis putus ada,
        // bioma dominan per region benar.
        int tintOn = 0, dashes = 0, faceted = 0, pines = 0, palms = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(
                     FindObjectsSortMode.None))
        {
            if (t.name == "TintTerkunci")
            {
                var r = t.GetComponent<Renderer>();
                if (r != null && r.enabled) tintOn++;
            }
            if (t.name == "GarisPutus") dashes++;
            if (t.name == "BukitBatuFaceted") faceted++;
            if (t.name == "PinusDaun") pines++;
            if (t.name == "PalemBatang") palms++;
        }
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
        {
            if (t.name.Contains("Crane") || t.name.StartsWith("ModelHD_gantry"))
                Debug.Log("BIOMA_CRANE " + t.name + " pos=" + t.position + " rend=" + (t.GetComponent<Renderer>() != null && t.GetComponent<Renderer>().enabled));
            if (t.name == "BukitBatuFaceted" || t.name == "Mesa")
                Debug.Log("BIOMA_OBJ " + t.name + " pos=" + t.position);
        }
        Debug.Log("BIOMA_BUKTI tintOranyeAktif=" + tintOn +
                  " garisPutus=" + dashes + " mesaFaceted=" + faceted +
                  " pinus=" + pines + " palem=" + palms +
                  " Valle=" + BiomeMexico.DominantBiome(-150f, 0f) +
                  " Sierra=" + BiomeMexico.DominantBiome(450f, 0f) +
                  " Paso=" + BiomeMexico.DominantBiome(0f, 393f) +
                  " Costa=" + BiomeMexico.DominantBiome(-450f, 0f) +
                  " Canon=" + BiomeMexico.DominantBiome(390f, -393f) +
                  " Bahia=" + BiomeMexico.DominantBiome(-390f, -393f));

        Shoot(new Vector3(0f, 0f, 0f), 16f, 760f, 48f,
              "bioma-foto1-vista4bioma.png");
        Shoot(new Vector3(140f, 0f, -30f), 22f, 470f, 45f,
              "bioma-foto2-valle-sierra.png");
        Shoot(new Vector3(-495f, 0f, -70f), -16f, 320f, 45f,
              "bioma-foto3-pesisir-crane.png");

        _cam.targetTexture = null;
        int pink = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(
                     FindObjectsSortMode.None))
            foreach (var m in r.sharedMaterials)
                if (m == null || m.shader == null ||
                    m.shader.name.Contains("Error")) pink++;
        Debug.Log($"FOTO_BIOMA_OK redErrors={_red} pinkMats={pink}");
    }

    static void Place(string prefab, float x, float z)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/" + prefab + ".prefab");
        if (asset == null)
        { Debug.LogError("BIOMA prefab hilang " + prefab); return; }
        var go = Object.Instantiate(asset, new Vector3(x, 0f, z),
                                    Quaternion.identity);
        go.name = prefab + "_FotoBioma";
        var bb = go.GetComponent<BuildingBase>();
        if (bb != null) bb.RegisterBuilding();
    }

    static void Shoot(Vector3 target, float yaw, float zoom,
                      float pitch, string file)
    {
        _iso.SetDesired(target, yaw, zoom);
        _iso.SetCinematic(pitch, 0f);
        _iso.SnapToDesired();
        var culling = Object.FindFirstObjectByType<PropCullingManager>();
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
        Debug.Log("FOTO_BIOMA_SAVED " + file);
    }
}
