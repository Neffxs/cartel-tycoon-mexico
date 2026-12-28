using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;

/// 3 foto HD models. Demo hanya memori editor, scene tidak disimpan.
public static class FotoHDModels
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
        { if (type == LogType.Error || type == LogType.Exception) { _red++; Debug.Log("HD_RED " + cond); } };
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        _cam = Object.FindFirstObjectByType<Camera>();
        _iso = _cam.GetComponent<MobileIsometricCamera>();
        var economy = Object.FindFirstObjectByType<EconomyAndHeatManager>();
        economy.Init();
        economy.RestoreState(150000, 0, 20f);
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

        // FOTO 1: vista alam/mesa/tebing HD + kota
        var sun = RenderSettings.sun;
        var shadowMode = sun != null ? sun.shadows : LightShadows.None;
        if (sun != null) { sun.shadows = LightShadows.None;
            sun.intensity = 1.5f;
            sun.transform.rotation = Quaternion.Euler(52f, -38f, 0f); }
        RenderSettings.ambientLight = new Color(0.62f, 0.6f, 0.55f);
        RenderSettings.fog = false;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None))
            if (l.type == LightType.Directional) { l.intensity = 1.5f; l.shadows = LightShadows.None; }
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            if (t.name.Contains("ModelHD_cargo") || t.name.Contains("ModelHD_Mesa0") || t.name.StartsWith("ModelHD_Rumah") || t.name.Contains("ModelHD_Gereja") || t.name.StartsWith("Landmark_NeutralTown"))
            {
                var rs = t.GetComponentsInChildren<Renderer>(true);
                if (rs.Length > 0) { var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    Debug.Log($"HD_DEBUG {t.name} pos={t.position} boundsC={b.center} boundsS={b.size} rend={rs.Length} en={rs[0].enabled}"); }
            }
        Shoot(new Vector3(-274f, 0f, 275f), 20f, 240f, 48f,
              "hd-foto1-alam-mesa.png");
        if (sun != null) sun.shadows = shadowMode;

        // FOTO 2: deretan bangunan HD beda tipe
        string[] row1 = { "Farm", "Lab", "Warehouse", "Laundromat",
            "ExportDock", "CryptoOffshoreOffice" };
        string[] row2 = { "GasStation", "FireStation", "WaterTower",
            "MediaStation", "StreetCorner", "SafeHouse" };
        for (int i = 0; i < row1.Length; i++)
            Place(row1[i], -235f + i * 27f, 28f);
        for (int i = 0; i < row2.Length; i++)
            Place(row2[i], -235f + i * 27f, -12f);
        // kendaraan HD di depan
        PlaceVehicle("CourierTruck", -220f, -38f, 90f);
        PlaceVehicle("ArmoredCashVan", -200f, -38f, 90f);
        PlaceVehicle("TransportHelicopter", -178f, -40f, 30f);
        PlaceVehicle("CargoPlane", -140f, -42f, 90f);
        var faseB = new GameObject("VisualFaseBFoto")
            .AddComponent<VisualFaseB>();
        faseB.GetType().GetMethod("Scan",
            BindingFlags.NonPublic | BindingFlags.Instance)
            ?.Invoke(faseB, null);
        foreach (var b in economy.Buildings) b.TickBuilding(0f);
        Shoot(new Vector3(-168f, 0f, -4f), 8f, 128f, 46f,
              "hd-foto2-bangunan-kendaraan.png");

        // FOTO 3: pelabuhan Costa Esmeralda + kapal kargo HD
        Shoot(new Vector3(-545f, 0f, 0f), -14f, 250f, 46f,
              "hd-foto3-pelabuhan.png");

        _cam.targetTexture = null;
        // hitung shader pink di scene
        int pink = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(
                     FindObjectsSortMode.None))
            foreach (var m in r.sharedMaterials)
                if (m == null || m.shader == null ||
                    m.shader.name.Contains("Error")) pink++;
        Debug.Log($"FOTO_HD_OK redErrors={_red} pinkMats={pink}");
    }

    static BuildingBase Place(string prefab, float x, float z)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/" + prefab + ".prefab");
        if (asset == null) { Debug.LogError("HD prefab hilang " + prefab); return null; }
        var go = Object.Instantiate(asset, new Vector3(x, 0f, z),
                                    Quaternion.identity);
        go.name = prefab + "_FotoHD";
        var bb = go.GetComponent<BuildingBase>();
        if (bb != null) bb.RegisterBuilding();
        return bb;
    }

    static void PlaceVehicle(string prefab, float x, float z, float yaw)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/" + prefab + ".prefab");
        if (asset == null) return;
        var go = Object.Instantiate(asset, new Vector3(x, 0f, z),
            Quaternion.Euler(0f, yaw, 0f));
        go.name = prefab + "_FotoHD";
    }

    static void Shoot(Vector3 target, float yaw, float zoom, float pitch,
                      string file)
    {
        _iso.SetDesired(target, yaw, zoom);
        _iso.SetCinematic(pitch, 0f);
        _iso.SnapToDesired();
        foreach (var b in Object.FindObjectsByType<BuildingBase>(
                     FindObjectsSortMode.None))
            if (b.IsPlaced) b.TickBuilding(0f);
        Canvas.ForceUpdateCanvases();
        _cam.Render();
        RenderTexture.active = _rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(_outDir, file), tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = null;
        Debug.Log("FOTO_HD_SAVED " + file);
    }
}
