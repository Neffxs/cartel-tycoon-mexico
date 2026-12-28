using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;

/// <summary>
/// FASE C visual overhaul: 3 foto preview PNG 1920x1080 saja
/// (tanpa APK/video). Demo bangunan/drone/selam hanya di memori
/// editor, scene TIDAK disimpan.
/// Batchmode: -executeMethod FotoVisualV8.Run
/// </summary>
public static class FotoVisualV8
{
    const int W = 1920, H = 1080;
    static Camera _cam;
    static MobileIsometricCamera _iso;
    static RenderTexture _rt;
    static string _outDir;

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        _cam = Object.FindFirstObjectByType<Camera>();
        _iso = _cam.GetComponent<MobileIsometricCamera>();
        var economy = Object.FindFirstObjectByType<EconomyAndHeatManager>();
        economy.Init();
        economy.RestoreState(150000, 0, 20f);

        // HUD/canvas disembunyikan: foto bersih fokus dunia.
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

        // ---- FOTO 1: vista peta 1200 + region/sungai/highway/mesa
        // Shadow cascade URP tidak menjangkau vista 900+: tanpa ini
        // seluruh peta jatuh ke bayangan (gelap). Khusus foto.
        var sun = RenderSettings.sun;
        var shadowMode = sun != null ? sun.shadows : LightShadows.None;
        if (sun != null) sun.shadows = LightShadows.None;
        Shoot(new Vector3(0f, 0f, -10f), 45f, 920f, 56f,
              "visual-v8-foto1-peta1200.png");
        if (sun != null) sun.shadows = shadowMode;

        // ---- FOTO 2: deretan bangunan beda tipe + badge + cincin Media
        Place("Farm", -198f, 20f);
        Place("Lab", -174f, 20f);
        Place("MediaStation", -148f, 20f);
        Place("CryptoOffshoreOffice", -120f, 14f);
        Place("WaterTower", -96f, 14f);
        Place("FireStation", -186f, -16f);
        Place("Laundromat", -160f, -16f);
        var warehouse = Place("Warehouse", -134f, -16f);
        if (warehouse is WarehouseBuilding ware)
            ware.RestoreStock(0, 40, 0);

        // Visual Fase B (identitas + cincin sinyal) seperti runtime.
        var faseB = new GameObject("VisualFaseBFoto")
            .AddComponent<VisualFaseB>();
        InvokePrivate(faseB, "Scan");
        SetPrivate(faseB, "_time", 0.9f);
        InvokePrivate(faseB, "Update");
        // Fase cincin dipilih agar terbaca sebagai cincin sinyal
        // transparan, bukan cakram pekat menutupi label Media.
        foreach (var ring in Object.FindObjectsByType<Transform>(
                     FindObjectsSortMode.None))
            if (ring.name == "CincinSinyalFaseB")
            {
                ring.localScale = new Vector3(11f, 0.12f, 11f);
                var lp = ring.localPosition; lp.y = 10f;
                ring.localPosition = lp;
                var r = ring.GetComponent<Renderer>();
                if (r != null)
                {
                    var c = r.material.GetColor("_BaseColor");
                    c.a = 0.35f;
                    r.material.SetColor("_BaseColor", c);
                    // Blend props URP Lit agar alpha benar-benar
                    // transparan di foto (bukan cakram pekat).
                    r.material.SetFloat("_Surface", 1f);
                    r.material.SetFloat("_Blend", 0f);
                    r.material.SetFloat("_SrcBlend", 5f);
                    r.material.SetFloat("_DstBlend", 10f);
                    r.material.SetFloat("_ZWrite", 0f);
                    r.material.EnableKeyword(
                        "_SURFACE_TYPE_TRANSPARENT");
                    r.material.renderQueue = 3000;
                    r.material.DisableKeyword("_EMISSION");
                    r.material.SetColor("_EmissionColor",
                                        Color.black);
                }
            }

        RefreshLabels(economy);
        Shoot(new Vector3(-152f, 0f, 0f), 16f, 94f, 48f,
              "visual-v8-foto2-bangunan.png");

        // ---- FOTO 3: drone kargo terbang + kapal selam di sungai/pantai
        Place("DronePad", -512f, -168f);
        Place("HiddenCoveDock", -522f, -188f);
        InvokePrivate(faseB, "Scan");
        var endgame = Object.FindFirstObjectByType<EndgameSmugglingSystem>();
        endgame.Init();
        endgame.ResetEndgame();
        bool droneOk = endgame.LaunchDrone();
        bool subOk = endgame.LaunchSubmarine();
        for (int i = 0; i < 32; i++) endgame.Tick(0.1f); // 3,2 dtk
        SetPrivate(faseB, "_time", 1.7f);
        InvokePrivate(faseB, "Update");
        RefreshLabels(economy);
        Shoot(new Vector3(-497f, 0f, -193f), 10f, 84f, 44f,
              "visual-v8-foto3-drone-selam.png");

        _cam.targetTexture = null;
        Debug.Log("FOTO_VISUAL_V8_OK drone=" + droneOk +
                  " droneProgress=" + endgame.DroneProgress.ToString("F2") +
                  " sub=" + subOk +
                  " subProgress=" + endgame.SubProgress.ToString("F2") +
                  " buildings=" + economy.Buildings.Count);
        // Scene sengaja tidak disimpan: demo hanya untuk foto.
    }

    static BuildingBase Place(string prefab, float x, float z)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/" + prefab + ".prefab");
        if (asset == null)
        {
            Debug.LogError("FOTO_V8 prefab hilang: " + prefab);
            return null;
        }
        var go = Object.Instantiate(asset, new Vector3(x, 0f, z),
                                    Quaternion.identity);
        go.name = prefab + "_FotoV8";
        var bb = go.GetComponent<BuildingBase>();
        if (bb != null) bb.RegisterBuilding();
        return bb;
    }

    static void RefreshLabels(EconomyAndHeatManager economy)
    {
        foreach (var b in economy.Buildings) b.TickBuilding(0f);
    }

    static void Shoot(Vector3 target, float yaw, float zoom, float pitch,
                      string file)
    {
        _iso.SetDesired(target, yaw, zoom);
        _iso.SetCinematic(pitch, 0f);
        _iso.SnapToDesired();
        // Label badge menghadap kamera + aturan zona HUD per framing.
        foreach (var b in Object.FindObjectsByType<BuildingBase>(
                     FindObjectsSortMode.None))
            if (b.IsPlaced) b.TickBuilding(0f);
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
        Debug.Log("FOTO_V8_SAVED " + file);
    }

    static void InvokePrivate(object obj, string method) =>
        obj.GetType().GetMethod(method,
            BindingFlags.NonPublic | BindingFlags.Instance)
           ?.Invoke(obj, null);

    static void SetPrivate(object obj, string field, object value) =>
        obj.GetType().GetField(field,
            BindingFlags.NonPublic | BindingFlags.Instance)
           ?.SetValue(obj, value);
}
