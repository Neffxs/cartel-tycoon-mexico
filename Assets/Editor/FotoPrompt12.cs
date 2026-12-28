using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;

/// 3 screenshot Prompt12: (1) zoom out peta 4 bioma +
/// sungai berkelok + hutan + batas lembut, (2) Farm ->
/// jalan tanah -> Lab -> Gudang + pohon alpha baru,
/// (3) jembatan + perempatan + kota tepi jalan.
/// Plus 1 foto QA internal Aerodromo (tidak dikirim).
/// Scene tidak disimpan. Batchmode:
/// -executeMethod FotoPrompt12.Run
public static class FotoPrompt12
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
          { _red++; Debug.Log("P12_RED " + cond); } };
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

        // Bangunan contoh Valle: Farm-Lab-Gudang + jalan tanah.
        Place("Farm", -228f, 30f);
        Place("Lab", -192f, 30f);
        Place("Warehouse", -156f, 30f);
        var roads =
            Object.FindFirstObjectByType<RoadPlacementSystem>();
        if (roads != null)
        {
            roads.Init();
            for (float x = -232f; x <= -148f; x += 2f)
                foreach (float zz in new[] { 12f, 14f, 16f })
                    roads.PlaceTile(
                        RoadNetwork.CellOf(new Vector3(x, 0f, zz)),
                        RoadNetwork.RoadKind.Dirt,
                        charge: false, force: true);
            for (float z = 16f; z <= 24f; z += 2f)
                foreach (float x in new[] { -228f, -192f, -156f })
                    roads.PlaceTile(
                        RoadNetwork.CellOf(new Vector3(x, 0f, z)),
                        RoadNetwork.RoadKind.Dirt,
                        charge: false, force: true);
        }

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
        // Prompt12 terakhir: menimpa lapisan lama.
        _p12 = new GameObject("Prompt12Foto")
            .AddComponent<Prompt12VisualFinal>();
        _p12.Apply();
        _p12.Enforce();
        foreach (var b in economy.Buildings) b.TickBuilding(0f);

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

        Report();

        _kontinu.StageTrafficForPhoto(new Vector3(0f, 0f, 0f));
        Shoot(new Vector3(-30f, 0f, -35f), 16f, 1040f, 52f,
              "prompt12-foto1-peta4bioma.png");
        Shoot(new Vector3(-192f, 0f, 22f), 30f, 128f, 43f,
              "prompt12-foto2-farm-lab-gudang.png");
        _kontinu.StageTrafficForPhoto(new Vector3(10f, 0f, 190f));
        _kontinu.TickTraffic(1.2f);
        Shoot(new Vector3(8f, 0f, 186f), 24f, 235f, 44f,
              "prompt12-foto3-jembatan-perempatan.png");
        // QA internal Aerodromo (bukan foto kiriman).
        Shoot(new Vector3(462f, 0f, 18f), 28f, 190f, 44f,
              "prompt12-qa-aerodromo.png");
        // Vista diulang terakhir (shadow map hangat).
        _kontinu.StageTrafficForPhoto(new Vector3(0f, 0f, 0f));
        Shoot(new Vector3(-30f, 0f, -35f), 16f, 1040f, 52f,
              "prompt12-foto1-peta4bioma.png");

        _cam.targetTexture = null;
        Debug.Log("FOTO_PROMPT12_OK redErrors=" + _red);
    }

    static void Report()
    {
        int renderers = 0, pink = 0, oldActive = 0,
            whiteCubeAero = 0, borders = 0, names = 0;
        long tris = 0;
        var mats = new HashSet<int>();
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
            string n = r.gameObject.name;
            if (n == "HighwayUtaraSelatan" ||
                n == "SungaiUtara" || n == "TajukHutanGelap" ||
                n.StartsWith("BatasOrganik_")) oldActive++;
            if (n.StartsWith("PitaBatasP12_")) borders++;
            if (n.StartsWith("NamaDatar_")) names++;
            Vector3 p = r.transform.position;
            if ((n == "Cube" || n == "Kontainer") &&
                p.x > 360f && p.x < 585f &&
                p.z > -170f && p.z < 170f &&
                r.bounds.size.x > 3.5f)
            {
                var m = r.sharedMaterial;
                if (m == null || !m.HasProperty("_BaseMap") ||
                    m.GetTexture("_BaseMap") == null)
                    whiteCubeAero++;
            }
        }
        Debug.Log("PROMPT12_BUKTI renderersAktif=" + renderers +
                  " trisAktif=" + tris +
                  " materialUnik=" + mats.Count +
                  " pink=" + pink +
                  " lapisanLamaAktif=" + oldActive +
                  " kubusPolosAerodromo=" + whiteCubeAero +
                  " pitaBatas=" + borders +
                  " namaDatar=" + names +
                  " hutanPohon=" + _p12.ForestTrees +
                  " lamaDisembunyikan=" + _p12.HiddenOld);
    }

    static void Place(string prefab, float x, float z)
    {
        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/" + prefab + ".prefab");
        if (asset == null)
        { Debug.LogError("P12 prefab hilang " + prefab); return; }
        var go = Object.Instantiate(asset,
            new Vector3(x, 0f, z), Quaternion.identity);
        go.name = prefab + "_FotoP12";
        var bb = go.GetComponent<BuildingBase>();
        if (bb != null) bb.RegisterBuilding();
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
        Debug.Log("FOTO_PROMPT12_SAVED " + file);
    }
}
