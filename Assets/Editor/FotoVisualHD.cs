using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;

/// 3 foto upgrade HD: vista golden hour, bangunan+jalan PBR
/// dekat, pelabuhan/air/kota. Scene tidak disimpan.
/// Batchmode: -executeMethod FotoVisualHD.Run
public static class FotoVisualHD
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
          { _red++; Debug.Log("VISHD_RED " + cond); } };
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

        // Deretan bangunan untuk foto dekat (sebelum VisualHD
        // agar alas beton/peti/AC ikut terpasang).
        string[] row1 = { "Farm", "Lab", "Warehouse", "Laundromat",
            "ExportDock", "CryptoOffshoreOffice" };
        string[] row2 = { "GasStation", "FireStation", "WaterTower",
            "MediaStation", "StreetCorner", "SafeHouse" };
        for (int i = 0; i < row1.Length; i++)
            Place(row1[i], -235f + i * 27f, 28f);
        for (int i = 0; i < row2.Length; i++)
            Place(row2[i], -235f + i * 27f, -12f);

        var hd = new GameObject("VisualHDFoto").AddComponent<VisualHD>();
        hd.Apply(); // Awake tidak jalan di edit-mode
        hd.GetType().GetMethod("EnablePost",
            BindingFlags.NonPublic | BindingFlags.Instance)
            ?.Invoke(hd, null);
        // Post-processing di batchmode -nographics menghasilkan
        // frame abu polos (terbukti 2x); foto dirender tanpa
        // post, ACES/Bloom/SMAA runtime tetap aktif di player.
        var camData = _cam.GetComponent<
            UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        if (camData != null)
        {
            camData.renderPostProcessing = false;
            camData.antialiasing =
                UnityEngine.Rendering.Universal.AntialiasingMode.None;
        }

        // Golden hour: matahari sore hangat, bayangan soft on,
        // haze tipis kejauhan.
        foreach (var l in Object.FindObjectsByType<Light>(
                     FindObjectsSortMode.None))
            if (l.type == LightType.Directional)
            {
                l.color = new Color(1f, 0.886f, 0.69f);
                l.intensity = 1.35f;
                l.shadows = LightShadows.Soft;
                l.shadowStrength = 0.82f;
                l.transform.rotation = Quaternion.Euler(40f, -32f, 0f);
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
        RenderSettings.fogColor = new Color(0.93f, 0.77f, 0.57f);
        RenderSettings.fogStartDistance = 280f;
        RenderSettings.fogEndDistance = 900f;

        // Pad grid hanya tampil saat mode bangun di game.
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

        foreach (var r in Object.FindObjectsByType<Renderer>(
                     FindObjectsSortMode.None))
            if (r.bounds.size.x > 200f && r.bounds.size.z > 200f)
                Debug.Log("VISHD_BIG " + r.gameObject.name +
                          " mat=" + (r.sharedMaterial != null
                              ? r.sharedMaterial.name : "null") +
                          " size=" + r.bounds.size);
        // FOTO 1: vista golden hour HD
        Shoot(new Vector3(-310f, 0f, 30f), 18f, 430f, 46f,
              "visualhd-foto1-vista-golden.png");
        // FOTO 2: bangunan + jalan PBR dekat
        Shoot(new Vector3(-168f, 0f, -2f), 8f, 112f, 44f,
              "visualhd-foto2-bangunan-jalan.png");
        // FOTO 3: pelabuhan / air / kota
        Shoot(new Vector3(-540f, 0f, 0f), -14f, 235f, 46f,
              "visualhd-foto3-pelabuhan-air.png");

        _cam.targetTexture = null;
        int pink = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(
                     FindObjectsSortMode.None))
            foreach (var m in r.sharedMaterials)
                if (m == null || m.shader == null ||
                    m.shader.name.Contains("Error")) pink++;
        Debug.Log($"FOTO_VISHD_OK redErrors={_red} pinkMats={pink}");
    }

    static void Place(string prefab, float x, float z)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/" + prefab + ".prefab");
        if (asset == null)
        { Debug.LogError("VISHD prefab hilang " + prefab); return; }
        var go = Object.Instantiate(asset, new Vector3(x, 0f, z),
                                    Quaternion.identity);
        go.name = prefab + "_FotoVisHD";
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
        Debug.Log("FOTO_VISHD_SAVED " + file);
    }
}
