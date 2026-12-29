using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;

/// Foto + ukur Patch 15 TAHAP 1. Metode ukur SAMA dengan
/// FotoMaster2: setup visual yang sama persis, zoom-out penuh
/// (target 0,-10 zoom 1180 pitch 56), lalu hitung renderer
/// aktif + drawCallEst (jumlah sharedMaterials) + tris aktif.
/// -p15Mode sebelum : ukur saja.
/// -p15Mode sesudah : ukur + 2 screenshot 1920x1080 +
///   QA ekstra /tmp (pelabuhan, kendaraan) + uji combine 1D
///   di hierarki sementara (scene tidak disimpan).
public static class FotoPatch15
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
        string mode = "sesudah";
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-p15Mode") mode = args[i + 1];

        Application.logMessageReceived += (cond, stack, type) =>
        { if (type == LogType.Error || type == LogType.Exception)
          { _red++; Debug.Log("P15_RED " + cond); } };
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

        // Urutan setup sama persis FotoMaster2.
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

        _iso.SetDesired(new Vector3(0f, 0f, -10f), 0f, 1180f);
        _iso.SetCinematic(56f, 0f);
        _iso.SnapToDesired();
        var culling =
            Object.FindFirstObjectByType<PropCullingManager>();
        if (culling != null) culling.Refresh();
        _cam.Render(); _cam.Render();
        Report(mode.ToUpperInvariant());

        if (mode == "sesudah")
        {
            CombineTest();
            // Tile jalan uji (runtime saja, sesudah ukur):
            // aspal lurus + tanah + 1 tile rusak berat
            // (retak/lubang/kerucut) dekat highway N-S.
            var roads =
                Object.FindFirstObjectByType<RoadPlacementSystem>();
            if (roads != null)
            {
                roads.Init();
                for (int i = 0; i < 7; i++)
                    roads.PlaceTile(new Vector2Int(14 + i, 62),
                        RoadNetwork.RoadKind.Asphalt,
                        charge: false, force: true);
                for (int i = 1; i < 5; i++)
                    roads.PlaceTile(new Vector2Int(17, 62 - i),
                        RoadNetwork.RoadKind.Dirt,
                        charge: false, force: true);
                RoadNetwork.SetCondition(
                    new Vector2Int(19, 62), 10f);
                int tileRend = 0, tileDraw = 0;
                var tileRoot = GameObject.Find("JalanPemain");
                if (tileRoot != null)
                    foreach (var r in tileRoot
                                 .GetComponentsInChildren<Renderer>())
                    {
                        tileRend++;
                        tileDraw += Mathf.Max(1,
                            r.sharedMaterials.Length);
                    }
                Debug.Log("P15_TILE renderers=" + tileRend +
                          " drawEst=" + tileDraw +
                          " tiles=" + roads.TilesBuilt);
            }
            _kontinu.StageTrafficForPhoto(
                new Vector3(20f, 0f, 140f));
            Shoot(new Vector3(0f, 0f, -20f), 0f, 1400f, 72f,
                  _outDir + "/patch15-foto1-topdown.png");
            Shoot(new Vector3(28f, 0f, 118f), 0f, 85f, 46f,
                  _outDir + "/patch15-foto2-gameplay.png");
            // QA ekstra internal (tidak dikirim): crane
            // pelabuhan + kendaraan dekat.
            Shoot(new Vector3(-528f, 0f, 8f), 0f, 150f, 46f,
                  "/tmp/patch15-qa-port.png");
            Shoot(new Vector3(6f, 0f, 150f), 0f, 55f, 42f,
                  "/tmp/patch15-qa-vehicle.png");
        }
        _cam.targetTexture = null;
        Debug.Log("FOTO_PATCH15_OK mode=" + mode +
                  " redErrors=" + _red);
    }

    static void Report(string label)
    {
        int renderers = 0, pink = 0, drawEst = 0;
        long tris = 0;
        var mats = new HashSet<int>();
        var byRoot = new Dictionary<string, int>();
        int tint = 0, ribbon = 0, batasPutus = 0, biomeRend = 0;
        int dermaga = 0, kendaraan = 0, pohonBioma = 0;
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
            Transform top = r.transform;
            bool inBiome = false, inTraffic = false;
            for (Transform t = r.transform; t != null;
                 t = t.parent)
            {
                if (t.name == "BiomeMexicoProps") inBiome = true;
                if (t.name == "NpcTrafficKontinu")
                    inTraffic = true;
                if (t.name == "BatasPutusBioma") batasPutus++;
                top = t;
            }
            byRoot.TryGetValue(top.name, out int c);
            byRoot[top.name] = c + 1;
            if (r.name.StartsWith("TintOrganik")) tint++;
            if (r.name.StartsWith("RibbonBatas")) ribbon++;
            if (inBiome) biomeRend++;
            if (inTraffic) kendaraan++;
            if (inBiome && (r.name.Contains("Kontainer") ||
                r.name.Contains("Crane") ||
                r.name.Contains("Rusuk") ||
                r.name.Contains("BalokTruss") ||
                r.name.Contains("DermagaGabungan") ||
                r.name.Contains("Kabel") ||
                r.name.Contains("Penyebar") ||
                r.name.Contains("Penyeimbang") ||
                r.name.Contains("Troli") ||
                r.name.Contains("Menara") ||
                r.name.Contains("KakiTruss") ||
                r.name.Contains("AtapKabin")))
                dermaga++;
            if (inBiome && (r.name.Contains("Pinus") ||
                r.name.Contains("Pohon") ||
                r.name.Contains("Palem") ||
                r.name.Contains("Saguaro")))
                pohonBioma++;
        }
        int goTotal = 0, goAktif = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            goTotal++;
            if (t.gameObject.activeInHierarchy) goAktif++;
        }
        var sorted = new List<KeyValuePair<string, int>>(byRoot);
        sorted.Sort((a, b) => b.Value.CompareTo(a.Value));
        for (int i = 0; i < Mathf.Min(18, sorted.Count); i++)
            Debug.Log("P15_ROOT " + sorted[i].Key + "=" +
                      sorted[i].Value);
        Debug.Log("P15_BUKTI_" + label +
                  " gameObjects=" + goTotal +
                  " gameObjectsAktif=" + goAktif +
                  " renderersAktif=" + renderers +
                  " drawCallEst=" + drawEst +
                  " trisAktif=" + tris +
                  " materialUnik=" + mats.Count +
                  " pink=" + pink +
                  " tintOrganik=" + tint +
                  " ribbonBatas=" + ribbon +
                  " batasPutusBioma=" + batasPutus +
                  " biomeRenderers=" + biomeRend +
                  " pohonBioma=" + pohonBioma +
                  " dermagaCrane=" + dermaga +
                  " kendaraanRenderers=" + kendaraan);
    }

    /// Uji CombineByMaterial 1D di hierarki sementara:
    /// 12 box/cyl 3 material -> harus jadi 3 renderer,
    /// bounds sama. Tanpa simpan mesh asset / scene.
    static void CombineTest()
    {
        var method = typeof(SetupWorldMap1200).GetMethod(
            "CombineByMaterial",
            BindingFlags.NonPublic | BindingFlags.Static);
        if (method == null)
        {
            Debug.Log("P15_COMBINE_TEST methodHilang");
            return;
        }
        var root = new GameObject("P15CombineTest");
        root.transform.position = new Vector3(0f, -500f, 0f);
        var mats = new[]
        {
            BuildingKit.Stucco, BuildingKit.Terracotta,
            BuildingKit.DarkWood,
        };
        for (int i = 0; i < 12; i++)
        {
            if (i % 3 == 2)
                BuildingKit.Cyl(root.transform, "UjiCyl",
                    new Vector3(i * 3f, 1f, 0f), 0.8f, 2f,
                    mats[i % 3]);
            else
                BuildingKit.Box(root.transform, "UjiBox",
                    new Vector3(i * 3f, 1f, 0f),
                    new Vector3(2f, 2f, 2f), mats[i % 3],
                    new Vector3(0f, i * 15f, 0f));
        }
        Bounds before = BuildingKit.Measure(root);
        int rendBefore =
            root.GetComponentsInChildren<Renderer>().Length;
        int made = (int)method.Invoke(null, new object[]
            { root.transform, "UjiPatch15", 0f, false, false });
        Bounds after = BuildingKit.Measure(root);
        int rendAfter =
            root.GetComponentsInChildren<Renderer>().Length;
        Debug.Log("P15_COMBINE_TEST sebelum=" + rendBefore +
                  " sesudah=" + rendAfter +
                  " meshGabungan=" + made +
                  " boundsSebelum=" + before.size +
                  " boundsSesudah=" + after.size);
        Object.DestroyImmediate(root);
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
        Debug.Log("P15_SAVED " + path);
    }
}
