using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;

/// 3 foto peta kontinu: (1) vista daratan kontinu batas
/// organik, (2) jalan raya + NPC lalu-lalang, (3) bangunan
/// earthy + pin bulat. Scene tidak disimpan.
/// Batchmode: -executeMethod FotoKontinu.Run
public static class FotoKontinu
{
    const int W = 1920, H = 1080;
    static Camera _cam;
    static MobileIsometricCamera _iso;
    static RenderTexture _rt;
    static string _outDir;
    static int _red;
    static ContinuousMapMexico _kontinu;

    public static void Run()
    {
        Application.logMessageReceived += (cond, stack, type) =>
        { if (type == LogType.Error || type == LogType.Exception)
          { _red++; Debug.Log("KONTINU_RED " + cond); } };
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

        // Bangunan contoh di Valle Inicial (pin + earthy).
        string[] row = { "Farm", "Lab", "Warehouse", "Laundromat" };
        for (int i = 0; i < row.Length; i++)
            Place(row[i], -225f + i * 34f, 28f);
        Place("SafeHouse", -190f, -28f);
        Place("FireStation", -140f, -28f);

        var hd = new GameObject("VisualHDFoto").AddComponent<VisualHD>();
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
        // Earthy lagi sesudah aksen FaseB.
        _kontinu.RefreshDynamic(true);
        foreach (var b in economy.Buildings) b.TickBuilding(0f);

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

        // Bukti angka: batas organik, kotak lama mati, NPC,
        // pin, seed jalan.
        int organik = 0, kotakAktif = 0, padAktif = 0, npc = 0,
            pin = 0, jembatanSpur = 0, hutan = 0, kota = 0,
            cabangAktif = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            if (t.name.StartsWith("BatasOrganik_")) organik++;
            if (t.name == "BatasPutusBioma" &&
                t.gameObject.activeInHierarchy) kotakAktif++;
            if (t.name.StartsWith("Pad_") &&
                t.gameObject.activeInHierarchy) padAktif++;
            if (t.name.StartsWith("NpcTraffic_")) npc++;
            if (t.name == "PinLingkaran") pin++;
            if (t.name == "JembatanSpurKontinu") jembatanSpur++;
            if (t.name == "TajukHutanGelap") hutan++;
            if (t.name == "DindingKapur") kota++;
            if (t.name.StartsWith("Jalan_") && t.name.Contains(" ") &&
                t.gameObject.activeInHierarchy) cabangAktif++;
        }
        Debug.Log("KONTINU_BUKTI batasOrganik=" + organik +
                  " kotakLamaAktif=" + kotakAktif +
                  " padAktif=" + padAktif + " npc=" + npc +
                  " pinBulat=" + pin +
                  " jembatanSpur=" + jembatanSpur +
                  " hutanMesh=" + hutan + " kotaMesh=" + kota +
                  " cabangLamaAktif=" + cabangAktif +
                  " roadSeeded=" + RoadNetwork.SeededTileCount +
                  " roadTotal=" + RoadNetwork.TileCount);

        // Foto 1 vista daratan kontinu.
        _kontinu.StageTrafficForPhoto(new Vector3(0f, 0f, 0f));
        Shoot(new Vector3(-60f, 0f, 0f), 16f, 620f, 48f,
              "kontinu-foto1-vista.png");
        // Foto 2 jalan raya NS + NPC + jembatan sungai utara.
        _kontinu.StageTrafficForPhoto(new Vector3(10f, 0f, 190f));
        _kontinu.TickTraffic(1.2f);
        Shoot(new Vector3(10f, 0f, 185f), 24f, 240f, 44f,
              "kontinu-foto2-jalanraya-npc.png");
        // Foto 3 bangunan earthy + pin bulat di Valle.
        Shoot(new Vector3(-185f, 0f, 2f), 32f, 150f, 42f,
              "kontinu-foto3-earthy-pin.png");
        // Vista diulang terakhir (render pertama bisa gelap
        // karena shadow map belum hangat di edit mode).
        _kontinu.StageTrafficForPhoto(new Vector3(0f, 0f, 0f));
        Shoot(new Vector3(-60f, 0f, 0f), 16f, 620f, 48f,
              "kontinu-foto1-vista.png");

        _cam.targetTexture = null;
        int pink = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(
                     FindObjectsSortMode.None))
            foreach (var m in r.sharedMaterials)
                if (m == null || m.shader == null ||
                    m.shader.name.Contains("Error")) pink++;
        Debug.Log($"FOTO_KONTINU_OK redErrors={_red} pinkMats={pink}");
    }

    static void Place(string prefab, float x, float z)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/" + prefab + ".prefab");
        if (asset == null)
        { Debug.LogError("KONTINU prefab hilang " + prefab); return; }
        var go = Object.Instantiate(asset, new Vector3(x, 0f, z),
                                    Quaternion.identity);
        go.name = prefab + "_FotoKontinu";
        var bb = go.GetComponent<BuildingBase>();
        if (bb != null) bb.RegisterBuilding();
    }

    static void Shoot(Vector3 target, float yaw, float zoom,
                      float pitch, string file)
    {
        _iso.SetDesired(target, yaw, zoom);
        _iso.SetCinematic(pitch, 0f);
        _iso.SnapToDesired();
        // Pin billboard + NPC menghadap kamera foto.
        var economy = Object.FindFirstObjectByType<EconomyAndHeatManager>();
        if (economy != null)
            foreach (var b in economy.Buildings) b.TickBuilding(0f);
        _kontinu.TickTraffic(0.01f);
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
        Debug.Log("FOTO_KONTINU_SAVED " + file);
    }
}
