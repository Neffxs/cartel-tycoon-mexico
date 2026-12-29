using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;
using GameTycoon.Logistics;

/// <summary>
/// FASE A visual overhaul: peta 800x800 -> 1200x1200 (skala 1,5x).
/// 10 region proporsional (zona 315x315 baris utara/selatan,
/// 240x300 baris tengah), zona bangun datar lebih lega (lereng
/// landai, canyon tengah diperdangkal), grid snap 2x2 tetap.
/// Terrain/props gurun Sinaloa oker hangat, mesa kemerahan,
/// kaktus + palem di luar zona bangun; material URP Lit +
/// GPU Instancing. NavMesh per region dibake ke data EKSTERNAL
/// Assets/_Project/Data/NavMesh/*.asset (tidak ditanam ke scene).
/// HUD/onClick/fitur Tahap 1-54, collider grid, NavMeshAgent dan
/// logika kurir tidak diubah; kecepatan dasar kurir +30% (9,1).
/// Idempoten: aman dijalankan ulang.
/// Batchmode: -executeMethod SetupWorldMap1200.Run
/// </summary>
public static class SetupWorldMap1200
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string EnvDir = "Assets/_Project/Environment";
    const string MatDir = "Assets/_Project/Materials";

    public struct Region
    {
        public string Name; public Vector2 Center; public Vector2 Half;
        public string Landmark;
        public Region(string n, float cx, float cz, float hx, float hz, string lm)
        { Name = n; Center = new Vector2(cx, cz); Half = new Vector2(hx, hz); Landmark = lm; }
    }

    // Peta 1200x1200 = layout 800 diskala 1,5x: zona bangun
    // 315x315 (baris utara/selatan) dan 240x300 (baris tengah).
    public static readonly Region[] Regions =
    {
        new Region("Frontera Oeste",    -390f,  393f, 157.5f, 157.5f, "NeutralTown"),
        new Region("Paso Fronterizo",      0f,  393f, 157.5f, 157.5f, "BorderCrossing"),
        new Region("Mesa Alta",          390f,  393f, 157.5f, 157.5f, "NeutralTown"),
        new Region("Costa Esmeralda",   -450f,    0f, 120f, 150f, "CoastalPort"),
        new Region("Valle Inicial",     -150f,    0f, 120f, 150f, "Starting"),
        new Region("Llanos del Centro",  150f,    0f, 120f, 150f, "NeutralTown"),
        new Region("Sierra Seca",        450f,    0f, 120f, 150f, "Airstrip"),
        new Region("Bahia del Sur",     -390f, -393f, 157.5f, 157.5f, "NeutralTown"),
        new Region("Rio del Sur",          0f, -393f, 157.5f, 157.5f, "RiverPier"),
        new Region("Canon Rojo",         390f, -393f, 157.5f, 157.5f, "Canyon"),
    };

    static float RiverNorthZ(float x) => 210f + Mathf.Sin(x * 0.0067f) * 15f;
    static float RiverSouthZ(float x) => -210f + Mathf.Sin(x * 0.006f + 2f) * 15f;
    static float HighwayNsX(float z) => 24f * Mathf.Sin(z * 0.0053f);
    static float HighwayEwNorthZ(float x) => 174f + 18f * Mathf.Sin(x * 0.0053f);
    static float HighwayEwSouthZ(float x) => -174f + 18f * Mathf.Sin(x * 0.0053f + 1f);

    static float DistOutsideZones(float x, float z)
    {
        float best = float.MaxValue;
        foreach (Region r in Regions)
        {
            float dx = Mathf.Max(0f, Mathf.Abs(x - r.Center.x) - r.Half.x);
            float dz = Mathf.Max(0f, Mathf.Abs(z - r.Center.y) - r.Half.y);
            best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz));
        }
        return best;
    }

    static float Smooth(float a, float b, float v)
    {
        float t = Mathf.Clamp01((v - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    // Patch15 TAHAP 2: rumus IDENTIK dengan
    // ContinuousMapMexico.HeightAt (runtime). Dune besar
    // Perlin 0,006x22 + 0,025x5 (terpusat -0,5 seperti
    // helper lama), rim tepi Smooth(470,600)x35, canyon
    // -5exp(-d2/200)+3exp(-(d-24)2/260), sungai
    // Lerp(-4,5,h,Smooth(10,30,d)), highway
    // h*=Smooth(9,27,dHwy), laut barat
    // Lerp(-4,h,Smooth(-600,-558,x)), zona bangun h=0
    // mutlak. Rise Smooth(6,90,dOut) + basis 2,5
    // dipertahankan dari helper lama agar tepi zona
    // bangun tidak jadi tebing vertikal.
    public static float HeightAt(float x, float z)
    {
        float dOut = DistOutsideZones(x, z);
        float rise = Smooth(6f, 90f, dOut); // landai: zona datar lebih lega
        float dunes = (Mathf.PerlinNoise(x * 0.006f + 13f, z * 0.006f + 7f) - 0.5f) * 22f
                    + (Mathf.PerlinNoise(x * 0.025f + 3f, z * 0.025f + 9f) - 0.5f) * 5f;
        float rim = Smooth(470f, 600f, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z))) * 35f;
        float h = (dunes + rim + 2.5f) * rise;
        // Canyon vertikal di pemisah antar-region (saluran dalam + bahu batu).
        foreach (float cx in new[] { -300f, 300f, -195f, 195f })
        {
            float d = Mathf.Abs(x - cx - Mathf.Sin(z * 0.0067f + cx) * 9f);
            if (dOut > 1f)
            {
                h -= 5f * Mathf.Exp(-(d * d) / 200f);
                h += 3f * Mathf.Exp(-Mathf.Pow(d - 24f, 2f) / 260f);
            }
        }
        // Saluran sungai utara & selatan.
        foreach (float rz in new[] { RiverNorthZ(x), RiverSouthZ(x) })
        {
            float d = Mathf.Abs(z - rz);
            h = Mathf.Lerp(-4.5f, h, Smooth(10f, 30f, d));
        }
        // Koridor highway diratakan.
        float dHwy = Mathf.Min(Mathf.Abs(x - HighwayNsX(z)),
                     Mathf.Min(Mathf.Abs(z - HighwayEwNorthZ(x)),
                               Mathf.Abs(z - HighwayEwSouthZ(x))));
        h *= Smooth(9f, 27f, dHwy);
        // Pantai barat turun ke laut.
        h = Mathf.Lerp(-4f, h, Smooth(-600f, -558f, x));
        if (dOut <= 0.01f) h = 0f; // zona bangun datar mutlak
        return h;
    }

    [MenuItem("GameTycoon/Setup World Map 1200")]
    public static void Run()
    {
        Random.InitState(20261224);
        Directory.CreateDirectory(EnvDir);
        EditorSceneManager.OpenScene(ScenePath);

        foreach (string n in new[] { "Environment_Tahap5", "GridPad",
                                     "Environment_Peta800", "Environment_Peta1200", "PropCulling" })
        {
            var old = GameObject.Find(n);
            if (old != null) Object.DestroyImmediate(old);
        }

        var env = new GameObject("Environment_Peta1200");
        Transform terrainRoot = Child(env.transform, "Terrain");
        Transform padsRoot = Child(env.transform, "ZonaBangun");
        Transform roadsRoot = Child(env.transform, "Highways");
        Transform riversRoot = Child(env.transform, "SungaiJembatan");
        Transform landmarksRoot = Child(env.transform, "Landmarks");
        Transform mesasRoot = Child(env.transform, "MesaCanyon");
        Transform scatterRoot = Child(env.transform, "Scatter");
        Transform signsRoot = Child(env.transform, "PapanRegion");

        // ---------------------------------------------------------- terrain 1200
        Mesh terrainMesh = BuildTerrainMesh();
        SaveMeshAsset(terrainMesh, EnvDir + "/TerrainPeta1200.asset");
        Material terrainMat = MakeMaterial("Peta1200_Terrain", PaintTerrainTexture(),
                                           Color.white, Vector2.one);
        // Patch15 TAHAP 2: bump terrain 1,2 (runtime final
        // di BiomeMexico.PaintTerrain/ContinuousMapMexico).
        if (terrainMat.HasProperty("_BumpScale"))
            terrainMat.SetFloat("_BumpScale", 1.2f);
        var ground = GameObject.Find("Ground");
        if (ground == null) { Debug.LogError("PETA1200_GAGAL Ground hilang"); return; }
        ground.transform.position = Vector3.zero;
        ground.transform.rotation = Quaternion.identity;
        ground.transform.localScale = Vector3.one;
        ground.GetComponent<MeshFilter>().sharedMesh = terrainMesh;
        ground.GetComponent<Renderer>().sharedMaterial = terrainMat;
        var groundCol = ground.GetComponent<MeshCollider>();
        if (groundCol != null)
        {
            groundCol.sharedMesh = null; // paksa rebuild collider
            groundCol.sharedMesh = terrainMesh;
        }
        var oldSurface = ground.GetComponent<NavMeshSurface>();
        if (oldSurface != null) Object.DestroyImmediate(oldSurface);

        // Laut barat (pesisir).
        Material oceanMat = BuildingKit.Mat("OceanPeta", new Color(0.08f, 0.42f, 0.62f, 0.92f),
                                            0f, 0.9f, new Color(0.02f, 0.12f, 0.2f));
        var ocean = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ocean.name = "LautBarat";
        ocean.transform.SetParent(terrainRoot, false);
        ocean.transform.position = new Vector3(-810f, -1.6f, 0f);
        ocean.transform.localScale = new Vector3(42f, 1f, 165f);
        ocean.GetComponent<Renderer>().sharedMaterial = oceanMat;
        Object.DestroyImmediate(ocean.GetComponent<Collider>());

        // ---------------------------------------------------------- pad zona bangun
        Material padMat = MakeMaterial("Peta1200_PadGrid", PaintGridTexture(),
                                       Color.white, Vector2.one);
        foreach (Region r in Regions)
        {
            var pad = GameObject.CreatePrimitive(PrimitiveType.Plane);
            pad.name = "Pad_" + r.Name;
            pad.transform.SetParent(padsRoot, false);
            pad.transform.position = new Vector3(r.Center.x, 0.04f, r.Center.y);
            pad.transform.localScale = new Vector3(r.Half.x * 2f / 10f, 1f,
                                                   r.Half.y * 2f / 10f);
            var mr = pad.GetComponent<Renderer>();
            // Material per-pad agar tiling grid sel 2 unit tepat.
            var m = new Material(padMat);
            m.SetTextureScale("_BaseMap",
                new Vector2(r.Half.x, r.Half.y)); // 1 sel tekstur = 2 unit
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            Object.DestroyImmediate(pad.GetComponent<Collider>());
            RegionSign(signsRoot, r);
        }

        // ---------------------------------------------------------- sungai + jembatan
        Material riverMat = BuildingKit.Mat("SungaiPeta", new Color(0.12f, 0.55f, 0.68f, 0.88f),
                                            0f, 0.9f, new Color(0.03f, 0.2f, 0.28f));
        AddRibbon(riversRoot, "SungaiUtara", RiverPoints(true), 19f, -1.1f, riverMat);
        AddRibbon(riversRoot, "SungaiSelatan", RiverPoints(false), 19f, -1.1f, riverMat);
        BuildBridge(riversRoot, HighwayNsX(RiverNorthZ(24f)), RiverNorthZ(24f));
        BuildBridge(riversRoot, HighwayNsX(RiverSouthZ(24f)), RiverSouthZ(24f));

        // ---------------------------------------------------------- highways berkelok
        Material asphalt = MakeMaterial("Peta1200_Highway", PaintHighwayTexture(),
                                        Color.white, Vector2.one);
        AddRibbon(roadsRoot, "HighwayUtaraSelatan", HighwayNsPoints(), 12f, 0.22f, asphalt);
        AddRibbon(roadsRoot, "HighwayTimurBaratUtara", HighwayEwPoints(true), 12f, 0.22f, asphalt);
        AddRibbon(roadsRoot, "HighwayTimurBaratSelatan", HighwayEwPoints(false), 12f, 0.22f, asphalt);
        Material dirt = BuildingKit.Mat("JalanTanahPeta", new Color(0.62f, 0.47f, 0.30f), 0f, 0.12f);
        foreach (Region r in Regions)
        {
            // Jalan tanah penghubung pusat region ke highway terdekat.
            Vector3 from = new Vector3(r.Center.x, 0f, r.Center.y);
            Vector3 to = Mathf.Abs(r.Center.y) < 10f
                ? new Vector3(HighwayNsX(r.Center.y), 0f, r.Center.y)
                : new Vector3(r.Center.x, 0f,
                      r.Center.y > 0 ? HighwayEwNorthZ(r.Center.x)
                                     : HighwayEwSouthZ(r.Center.x));
            var pts = new List<Vector3>();
            for (int i = 0; i <= 8; i++)
            {
                Vector3 p = Vector3.Lerp(from, to, i / 8f);
                p.x += Mathf.Sin(i * 1.1f + r.Center.x) * 3f * Mathf.Sin(i / 8f * Mathf.PI);
                pts.Add(p);
            }
            AddRibbon(roadsRoot, "Jalan_" + r.Name, pts, 7f, 0.14f, dirt);
        }

        // ---------------------------------------------------------- mesa & canyon rim
        BuildMesas(mesasRoot);

        // ---------------------------------------------------------- landmarks
        int towns = 0;
        foreach (Region r in Regions)
        {
            switch (r.Landmark)
            {
                case "CoastalPort": BuildCoastalPort(landmarksRoot, r); break;
                case "BorderCrossing": BuildBorderCrossing(landmarksRoot, r); break;
                case "RiverPier": BuildRiverPier(landmarksRoot, r); break;
                case "Airstrip": BuildAirstrip(landmarksRoot, r); break;
                case "NeutralTown": BuildNeutralTown(landmarksRoot, r); towns++; break;
                case "Canyon": BuildCanyonGate(landmarksRoot, r); break;
            }
        }

        // ---------------------------------------------------------- scatter prop
        int scatter = BuildScatter(scatterRoot);
        var ignore = scatterRoot.gameObject.AddComponent<NavMeshModifier>();
        ignore.ignoreFromBuild = true;
        ignore.applyToChildren = true;

        // ---------------------------------------------------------- kamera/fog/shadow
        var camGo = GameObject.Find("Main Camera");
        var cam = camGo.GetComponent<Camera>();
        cam.farClipPlane = 3600f;
        var iso = camGo.GetComponent<MobileIsometricCamera>();
        iso.panLimit = 840f; // 560 (scene v7) x 1,5
        iso.minZoom = 6f;
        iso.maxZoom = 1275f; // 850 x 1,5, vista peta penuh 1200
        iso.target = new Vector3(-100f, 0f, 0f); // compound awal Valle Inicial
        iso.zoom = 62f;
        iso.yaw = 45f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 975f;
        RenderSettings.fogEndDistance = 3600f;
        var pipeline = AssetDatabase.LoadAssetAtPath<
            UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset>(
            "Assets/Settings/URP-Pipeline.asset");
        if (pipeline != null)
        {
            pipeline.shadowDistance = 280f;
            pipeline.shadowCascadeCount = 4;
            EditorUtility.SetDirty(pipeline);
        }

        // ---------------------------------------------------------- placement multi-zona
        var placement = Object.FindFirstObjectByType<BuildingPlacementSystem>();
        if (placement != null)
        {
            placement.buildableZones = new Vector4[Regions.Length];
            for (int i = 0; i < Regions.Length; i++)
                placement.buildableZones[i] = new Vector4(
                    Regions[i].Center.x, Regions[i].Center.y,
                    Regions[i].Half.x, Regions[i].Half.y);
            EditorUtility.SetDirty(placement);
        }

        // Armada kurir spawn di Valle Inicial.
        var fleet = Object.FindFirstObjectByType<CourierFleet>();
        if (fleet != null)
        {
            fleet.spawnPoints = new[]
            {
                new Vector3(-108f, 0f, -40f), new Vector3(-92f, 0f, -40f),
            };
            EditorUtility.SetDirty(fleet);
        }

        // ---------------------------------------------------------- papan nama + prefab kurir
        int signsFlipped = FlipBuildingSigns();
        UpdateCourierPrefab();
        UpdateArmoredVanPrefab();
        int relocated = RelocateRegionAnchors();

        // ---------------------------------------------------------- prop culling
        var cullGo = new GameObject("PropCulling");
        var culling = cullGo.AddComponent<PropCullingManager>();
        culling.cullRoots = new[] { scatterRoot, landmarksRoot, mesasRoot };
        culling.minVisibleRadius = 135f; // 90 x 1,5
        culling.zoomRadiusFactor = 2.2f;
        culling.Init();
        iso.SetDesired(new Vector3(-100f, 0f, 0f), 45f, 62f);
        culling.Refresh();
        int culledGameplay = culling.CulledProps;
        iso.SetDesired(Vector3.zero, 45f, 630f);
        culling.Refresh();
        int culledVista = culling.CulledProps;
        iso.SetDesired(new Vector3(-100f, 0f, 0f), 45f, 62f);
        iso.SnapToDesired();
        culling.Refresh();

        // ---------------------------------------------------------- NavMesh per region
        int navOk = 0;
        foreach (Region r in Regions)
        {
            var go = new GameObject("NavMesh_" + r.Name);
            go.transform.SetParent(env.transform, false);
            var surface = go.AddComponent<NavMeshSurface>();
            surface.agentTypeID = CourierVehicle.CourierAgentTypeId;
            surface.collectObjects = CollectObjects.Volume;
            surface.center = new Vector3(r.Center.x, 2f, r.Center.y);
            surface.size = new Vector3(r.Half.x * 2f + 54f, 26f, r.Half.y * 2f + 54f);
            surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
            surface.BuildNavMesh();
            if (surface.navMeshData != null)
            {
                // WAJIB eksternal .asset: NavMeshData tertanam di
                // scene adalah penyebab crash APK v1-v5.
                string navDir = "Assets/_Project/Data/NavMesh";
                Directory.CreateDirectory(navDir);
                string navPath = navDir + "/NavMesh_" + r.Name + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<NavMeshData>(navPath);
                if (existing != null && existing != surface.navMeshData)
                {
                    EditorUtility.CopySerialized(surface.navMeshData, existing);
                    existing.name = "NavMesh_" + r.Name;
                    EditorUtility.SetDirty(existing);
                    surface.navMeshData = existing;
                }
                else if (existing == null)
                {
                    surface.navMeshData.name = "NavMesh_" + r.Name;
                    AssetDatabase.CreateAsset(surface.navMeshData, navPath);
                }
                NavMesh.AddNavMeshData(surface.navMeshData);
                navOk++;
            }
            Debug.Log("PETA1200_NAV " + r.Name + " data=" + (surface.navMeshData != null));
        }
        var path = new NavMeshPath();
        bool pathOk = NavMesh.CalculatePath(new Vector3(-240f, 0f, -90f),
                                            new Vector3(-60f, 0f, 90f),
                                            NavMesh.AllAreas, path);
        int sampleOk = 0;
        foreach (Region r in Regions)
            if (NavMesh.SamplePosition(new Vector3(r.Center.x, 0f, r.Center.y),
                                       out NavMeshHit hit, 6f, NavMesh.AllAreas))
                sampleOk++;

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("PETA1200_OK saved=" + saved + " map=1200x1200 regions=" + Regions.Length +
                  " zonaUtaraSelatan=315x315 zonaTengah=240x300 towns=" + towns +
                  " landmarks=CoastalPort,BorderCrossing,RiverPier,Airstrip" +
                  " scatter=" + scatter + " signsFlipped=" + signsFlipped +
                  " relocated=" + relocated +
                  " cullingTotal=" + culling.TotalProps +
                  " culledGameplay=" + culledGameplay + " culledVista=" + culledVista +
                  " navSurfaces=" + navOk + " sampleRegions=" + sampleOk + "/10" +
                  " pathOk=" + pathOk + " pathStatus=" + path.status +
                  " panLimit=" + iso.panLimit + " maxZoom=" + iso.maxZoom);
    }

    // ================================================================ landmark
    static Transform LandmarkRoot(Transform parent, Region r, Vector3 offset)
    {
        var go = Child(parent, "Landmark_" + r.Landmark + "_" + r.Name);
        go.position = new Vector3(r.Center.x + offset.x, 0f, r.Center.y + offset.z);
        return go;
    }

    static void BuildCoastalPort(Transform parent, Region r)
    {
        Transform t = LandmarkRoot(parent, r, new Vector3(-87f, 0f, 0f));
        // Dermaga menjorok ke laut barat + gudang + kontainer + crane + kapal.
        BuildingKit.Box(t, "Dermaga", new Vector3(-26f, 0.7f, 0f),
                        new Vector3(56f, 1.4f, 26f), BuildingKit.Concrete);
        foreach (float z in new[] { -11f, 11f })
            for (int i = 0; i < 6; i++)
                BuildingKit.Cyl(t, "TiangDermaga", new Vector3(-50f + i * 10f, -0.6f, z),
                                0.55f, 3.4f, BuildingKit.DarkWood);
        BuildingKit.External(t, "warehouse", 30f, new Vector3(6f, 0f, -26f), 90f);
        Color[] contColors = { new Color(0.75f, 0.3f, 0.2f), new Color(0.15f, 0.45f, 0.7f),
                               new Color(0.2f, 0.6f, 0.35f), new Color(0.9f, 0.6f, 0.15f) };
        for (int i = 0; i < 14; i++)
        {
            var m = BuildingKit.Mat("Kontainer" + (i % 4), contColors[i % 4], 0.35f, 0.5f);
            BuildingKit.Box(t, "Kontainer",
                new Vector3(-6f + (i % 4) * 13f, 1.6f + (i / 8) * 3.2f,
                             14f + (i / 4 % 2) * 6.5f),
                new Vector3(12f, 3.1f, 5.6f), m);
        }
        // Crane pelabuhan.
        foreach (Vector2 c in new[] { new Vector2(-5, -5), new Vector2(5, -5),
                                      new Vector2(-5, 5), new Vector2(5, 5) })
            BuildingKit.Box(t, "KakiCrane", new Vector3(-30f + c.x, 11f, c.y),
                            new Vector3(0.9f, 22f, 0.9f), BuildingKit.Yellow);
        BuildingKit.Box(t, "BoomCrane", new Vector3(-42f, 22.6f, 0f),
                        new Vector3(38f, 1.4f, 1.6f), BuildingKit.Yellow);
        BuildingKit.Box(t, "KabinCrane", new Vector3(-26f, 20.4f, 0f),
                        new Vector3(4f, 3f, 4f), BuildingKit.WindowTeal);
        BuildingKit.Cyl(t, "KabelCrane", new Vector3(-56f, 15f, 0f), 0.09f, 14f,
                        BuildingKit.Black);
        BuildingKit.Box(t, "KontainerGantung", new Vector3(-56f, 6.4f, 0f),
                        new Vector3(11f, 3f, 5.4f), BuildingKit.Red);
        // Kapal kargo.
        var ship = Child(t, "KapalKargo");
        ship.position = new Vector3(-72f, 0f, 6f);
        BuildingKit.Box(ship, "Lambung", new Vector3(0f, 1.6f, 0f),
                        new Vector3(14f, 5f, 58f), BuildingKit.Red);
        BuildingKit.Box(ship, "Anjungan", new Vector3(0f, 7.5f, -22f),
                        new Vector3(11f, 8f, 10f), BuildingKit.White);
        for (int i = 0; i < 6; i++)
            BuildingKit.Box(ship, "KontainerKapal",
                new Vector3(0f, 5.8f + (i / 3) * 3.2f, -8f + (i % 3) * 13f),
                new Vector3(11.5f, 3f, 12f),
                BuildingKit.Mat("Kontainer" + (i % 4), contColors[i % 4], 0.35f, 0.5f));
        BuildingKit.Sign(t, "PUERTO COSTA", new Vector3(0f, 7f, -44f), 22f,
                         BuildingKit.DarkWood, Color.white, 3.2f);
        foreach (float x in new[] { -9f, 9f })
            BuildingKit.Cyl(t, "TiangPapan", new Vector3(x, 3f, -44f), 0.35f, 6f,
                            BuildingKit.DarkWood);
        // Patch15 1D: Box/Cyl landmark digabung per material.
        CombineByMaterial(t, "CoastalPort_" + r.Name, 0f, true, false);
    }

    static void BuildBorderCrossing(Transform parent, Region r)
    {
        Transform t = LandmarkRoot(parent, r, new Vector3(0f, 0f, 93f));
        // Gerbang perbatasan di ujung utara highway N-S + pos pemeriksaan.
        foreach (float x in new[] { -13f, 13f })
            BuildingKit.Box(t, "TiangGerbang", new Vector3(x, 7f, 0f),
                            new Vector3(2.2f, 14f, 2.2f), BuildingKit.Concrete);
        BuildingKit.Box(t, "BalokGerbang", new Vector3(0f, 14.6f, 0f),
                        new Vector3(30f, 2.6f, 2.6f), BuildingKit.Turquoise);
        BuildingKit.Sign(t, "FRONTERA", new Vector3(0f, 14.6f, -1.6f), 20f,
                         BuildingKit.Black, new Color(0.4f, 1f, 1f), 2.6f);
        for (int i = -1; i <= 1; i++)
        {
            var booth = Child(t, "PosPemeriksaan");
            booth.position = new Vector3(i * 11f, 0f, -12f);
            BuildingKit.Box(booth, "Bilik", new Vector3(0f, 2f, 0f),
                            new Vector3(4.4f, 4f, 5f), BuildingKit.Stucco);
            BuildingKit.Box(booth, "Jendela", new Vector3(0f, 2.7f, -2.55f),
                            new Vector3(3.6f, 1.5f, 0.12f), BuildingKit.WindowTeal);
            BuildingKit.Box(booth, "Atap", new Vector3(0f, 4.35f, 0f),
                            new Vector3(5.6f, 0.5f, 6.2f), BuildingKit.Terracotta);
            BuildingKit.Box(booth, "Palang", new Vector3(3.4f, 1.25f, -4f),
                            new Vector3(7f, 0.32f, 0.32f), BuildingKit.Hazard,
                            new Vector3(0f, 0f, i == 0 ? 24f : 0f));
        }
        // Pagar perbatasan memanjang timur-barat.
        for (float x = -142f; x <= 142f; x += 7.6f)
        {
            if (Mathf.Abs(x) < 16f) continue;
            BuildingKit.Box(t, "TiangPagar", new Vector3(x, 1.9f, 8f),
                            new Vector3(0.28f, 3.8f, 0.28f), BuildingKit.Steel);
        }
        foreach (float y in new[] { 1.4f, 2.8f, 3.7f })
            foreach (float cx in new[] { -82f, 82f })
                BuildingKit.Box(t, "KawatPagar", new Vector3(cx, y, 8f),
                                new Vector3(124f, 0.07f, 0.07f), BuildingKit.Steel);
        WatchTower(t, new Vector3(24f, 0f, 4f));
        WatchTower(t, new Vector3(-24f, 0f, 4f));
        BuildingKit.External(t, "suv", 5.2f, new Vector3(6f, 0f, -24f), 0f);
        BuildingKit.External(t, "pickup", 5.2f, new Vector3(-7f, 0f, -32f), 0f);
        CombineByMaterial(t, "BorderCrossing_" + r.Name, 0f, true, false);
    }

    static void WatchTower(Transform parent, Vector3 pos)
    {
        var t = Child(parent, "MenaraPengawas");
        t.position = pos;
        foreach (Vector2 c in new[] { new Vector2(-1, -1), new Vector2(1, -1),
                                      new Vector2(-1, 1), new Vector2(1, 1) })
        {
            var leg = BuildingKit.Box(t, "Kaki", new Vector3(c.x * 1.7f, 4.5f, c.y * 1.7f),
                                      new Vector3(0.36f, 9.4f, 0.36f), BuildingKit.Wood);
            leg.transform.rotation = Quaternion.Euler(c.y * 8f, 0f, -c.x * 8f);
        }
        BuildingKit.Box(t, "Kabin", new Vector3(0f, 10.2f, 0f),
                        new Vector3(5.2f, 3.2f, 5.2f), BuildingKit.Wood);
        BuildingKit.Box(t, "Jendela", new Vector3(0f, 10.7f, -2.66f),
                        new Vector3(4.2f, 1.3f, 0.12f), BuildingKit.WindowWarm);
        BuildingKit.GableRoof(t, "AtapMenara", new Vector3(0f, 11.9f, 0f),
                              6.4f, 6.4f, 1.9f, BuildingKit.Terracotta);
    }

    static void BuildRiverPier(Transform parent, Region r)
    {
        // Dermaga sungai di tepi utara region, menjorok ke sungai selatan.
        Transform t = LandmarkRoot(parent, r, new Vector3(-45f, 0f, 132f));
        BuildingKit.Box(t, "DermagaKayu", new Vector3(0f, 0.9f, 16f),
                        new Vector3(10f, 0.7f, 38f), BuildingKit.Wood);
        for (int i = 0; i < 5; i++)
            foreach (float x in new[] { -4.4f, 4.4f })
                BuildingKit.Cyl(t, "TiangDermaga", new Vector3(x, -0.4f, 2f + i * 8f),
                                0.4f, 3.6f, BuildingKit.DarkWood);
        for (int i = 0; i < 3; i++)
        {
            var boat = Child(t, "Perahu");
            boat.position = new Vector3(i % 2 == 0 ? -11f : 11f, -0.7f, 12f + i * 11f);
            boat.rotation = Quaternion.Euler(0f, i * 14f - 10f, 0f);
            BuildingKit.Box(boat, "Lambung", new Vector3(0f, 0.9f, 0f),
                            new Vector3(3.6f, 1.8f, 10f),
                            i == 1 ? BuildingKit.Turquoise : BuildingKit.Red);
            BuildingKit.Box(boat, "Kabin", new Vector3(0f, 2.6f, -2.4f),
                            new Vector3(2.8f, 1.9f, 3.2f), BuildingKit.White);
            BuildingKit.Crates(boat, new Vector3(-0.8f, 1.8f, 1.6f), 4);
        }
        BuildingKit.External(t, "warehouse", 24f, new Vector3(20f, 0f, -8f), 0f);
        BuildingKit.Crates(t, new Vector3(-14f, 0f, -4f), 9);
        BuildingKit.Barrels(t, new Vector3(10f, 0f, 2f), 6, BuildingKit.Turquoise);
        BuildingKit.Sign(t, "MUELLE DEL RIO", new Vector3(0f, 6.4f, -14f), 20f,
                         BuildingKit.DarkWood, Color.white, 3f);
        foreach (float x in new[] { -8f, 8f })
            BuildingKit.Cyl(t, "TiangPapan", new Vector3(x, 2.6f, -14f), 0.35f, 5.2f,
                            BuildingKit.DarkWood);
        CombineByMaterial(t, "RiverPier_" + r.Name, 0f, true, false);
    }

    static void BuildAirstrip(Transform parent, Region r)
    {
        Transform t = LandmarkRoot(parent, r, new Vector3(27f, 0f, 0f));
        Material strip = MakeMaterial("Peta1200_Runway", PaintRunwayTexture(),
                                      Color.white, Vector2.one);
        var runway = GameObject.CreatePrimitive(PrimitiveType.Plane);
        runway.name = "Runway";
        runway.transform.SetParent(t, false);
        runway.transform.position = new Vector3(0f, 0.09f, 0f);
        runway.transform.localScale = new Vector3(1.7f, 1f, 24f); // 17 x 240
        runway.GetComponent<Renderer>().sharedMaterial = strip;
        Object.DestroyImmediate(runway.GetComponent<Collider>());
        // Hangar setengah silinder.
        var hangar = Child(t, "Hangar");
        hangar.position = new Vector3(-26f, 0f, 34f);
        var shell = BuildingKit.Cyl(hangar, "CangkangHangar", new Vector3(0f, 0f, 0f),
                                    11f, 30f, BuildingKit.Corrugated,
                                    new Vector3(90f, 0f, 0f));
        shell.transform.localScale = new Vector3(22f, 15f, 11f);
        BuildingKit.Box(hangar, "MulutHangar", new Vector3(0f, 4.6f, -15.2f),
                        new Vector3(17f, 9.2f, 0.5f), BuildingKit.Black);
        BuildingKit.Sign(hangar, "AERODROMO", new Vector3(0f, 12.6f, -13f), 17f,
                         BuildingKit.Black, new Color(1f, 0.85f, 0.4f), 2.8f);
        BuildingKit.External(t, "airplane", 17f, new Vector3(0f, 0.1f, -34f), 180f);
        BuildingKit.External(t, "helicopter", 11f, new Vector3(-24f, 0f, -30f), 40f);
        BuildingKit.External(t, "pickup", 5.2f, new Vector3(13f, 0f, 18f), 90f);
        // Menara kontrol + windsock.
        BuildingKit.Box(t, "MenaraKontrol", new Vector3(16f, 7f, 44f),
                        new Vector3(4.4f, 14f, 4.4f), BuildingKit.Concrete);
        BuildingKit.Box(t, "KabinKontrol", new Vector3(16f, 15.4f, 44f),
                        new Vector3(6.4f, 2.8f, 6.4f), BuildingKit.WindowTeal);
        var sock = Child(t, "Windsock");
        sock.position = new Vector3(13f, 0f, -58f);
        BuildingKit.Cyl(sock, "Tiang", new Vector3(0f, 4f, 0f), 0.14f, 8f, BuildingKit.Steel);
        BuildingKit.Cyl(sock, "Kerucut", new Vector3(1.8f, 7.7f, 0f), 0.75f, 3.6f,
                        BuildingKit.Mat("OranyePeta", new Color(0.95f, 0.45f, 0.12f)),
                        new Vector3(0f, 0f, 84f));
        for (int i = 0; i < 8; i++)
            BuildingKit.Barrels(t, new Vector3(-16f + (i % 4) * 2.2f, 0f, 8f + (i / 4) * 2.2f),
                                1, BuildingKit.Red);
        CombineByMaterial(t, "Airstrip_" + r.Name, 0f, true, false);
    }

    static void BuildNeutralTown(Transform parent, Region r)
    {
        // Kota netral di sudut zona agar lahan bangun pemain tetap luas.
        Vector3 corner = new Vector3(
            (r.Center.x < 0 ? 1f : -1f) * (r.Half.x - 42f), 0f,
            (r.Center.y < 0 ? 1f : -1f) * (r.Half.y - 40f));
        Transform t = LandmarkRoot(parent, r, corner);
        // Plaza + gereja menara lonceng.
        var plaza = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        plaza.name = "Plaza";
        plaza.transform.SetParent(t, false);
        plaza.transform.localPosition = new Vector3(0f, 0.12f, 0f);
        plaza.transform.localScale = new Vector3(30f, 0.12f, 30f);
        plaza.GetComponent<Renderer>().sharedMaterial = BuildingKit.DirtPad;
        Object.DestroyImmediate(plaza.GetComponent<Collider>());
        BuildingKit.Cyl(t, "AirMancur", new Vector3(0f, 0.8f, 0f), 3.4f, 1.2f,
                        BuildingKit.Concrete);
        BuildingKit.Cyl(t, "AirPlaza", new Vector3(0f, 1.45f, 0f), 3f, 0.18f,
                        BuildingKit.Water);
        var church = Child(t, "Gereja");
        church.position = new Vector3(0f, 0f, 22f);
        BuildingKit.Box(church, "Nave", new Vector3(0f, 4.4f, 0f),
                        new Vector3(13f, 8.8f, 20f), BuildingKit.Stucco);
        BuildingKit.GableRoof(church, "AtapGereja", new Vector3(0f, 8.8f, 0f),
                              14.6f, 21.6f, 4.2f, BuildingKit.Terracotta);
        BuildingKit.Box(church, "MenaraLonceng", new Vector3(-8.5f, 10f, -7f),
                        new Vector3(5f, 20f, 5f), BuildingKit.Adobe);
        BuildingKit.Box(church, "LubangLonceng", new Vector3(-8.5f, 17.4f, -9.6f),
                        new Vector3(2.6f, 3.6f, 0.3f), BuildingKit.Black);
        BuildingKit.Cyl(church, "Kubah", new Vector3(-8.5f, 21.6f, -7f), 2.6f, 3.4f,
                        BuildingKit.Turquoise);
        BuildingKit.Box(church, "SalibV", new Vector3(-8.5f, 24.6f, -7f),
                        new Vector3(0.32f, 3f, 0.32f), BuildingKit.White);
        BuildingKit.Box(church, "SalibH", new Vector3(-8.5f, 25f, -7f),
                        new Vector3(1.9f, 0.32f, 0.32f), BuildingKit.White);
        // Rumah-rumah adobe mengelilingi plaza.
        for (int i = 0; i < 9; i++)
        {
            float ang = i / 9f * Mathf.PI * 2f + 0.35f;
            if (Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, 90f)) < 26f) continue;
            Vector3 pos = new Vector3(Mathf.Cos(ang) * 27f, 0f, Mathf.Sin(ang) * 27f);
            if (i % 3 == 0)
                BuildingKit.External(t, "house", 11f + (i % 2) * 2.5f, pos,
                                     -ang * Mathf.Rad2Deg + 90f);
            else
            {
                var house = Child(t, "RumahAdobe");
                house.position = pos;
                house.rotation = Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + 90f, 0f);
                float w = 9f + (i % 3) * 1.6f;
                BuildingKit.Box(house, "Dinding", new Vector3(0f, 2.7f, 0f),
                                new Vector3(w, 5.4f, 8.5f),
                                i % 2 == 0 ? BuildingKit.Stucco : BuildingKit.Adobe);
                BuildingKit.GableRoof(house, "Atap", new Vector3(0f, 5.4f, 0f),
                                      w + 1.4f, 9.8f, 2.6f, BuildingKit.Terracotta);
                BuildingKit.Box(house, "Pintu", new Vector3(0f, 1.7f, -4.32f),
                                new Vector3(1.7f, 3.4f, 0.16f), BuildingKit.DarkWood);
                foreach (float x in new[] { -w * 0.3f, w * 0.3f })
                    BuildingKit.Box(house, "Jendela", new Vector3(x, 3.2f, -4.32f),
                                    new Vector3(1.5f, 1.7f, 0.14f), BuildingKit.WindowWarm);
            }
        }
        for (int i = 0; i < 6; i++)
        {
            float ang = i / 6f * Mathf.PI * 2f + 0.7f;
            BuildingKit.External(t, "palm", 8.5f,
                new Vector3(Mathf.Cos(ang) * 17f, 0f, Mathf.Sin(ang) * 17f), i * 47f);
        }
        BuildingKit.Sign(t, r.Name.ToUpperInvariant(), new Vector3(0f, 6.2f, -34f), 24f,
                         BuildingKit.DarkWood, Color.white, 3.4f);
        foreach (float x in new[] { -10f, 10f })
            BuildingKit.Cyl(t, "TiangPapan", new Vector3(x, 2.8f, -34f), 0.35f, 5.6f,
                            BuildingKit.DarkWood);
        CombineByMaterial(t, "NeutralTown_" + r.Name, 0f, true, false);
    }

    static void BuildCanyonGate(Transform parent, Region r)
    {
        Transform t = LandmarkRoot(parent, r, new Vector3(60f, 0f, -60f));
        Material strata = MakeMaterial("Peta1200_Mesa", PaintStrataTexture(),
                                       Color.white, new Vector2(3f, 1f));
        Mesa(t, new Vector3(-18f, 0f, 0f), 26f, 30f, strata);
        Mesa(t, new Vector3(20f, 0f, 6f), 22f, 24f, strata);
        Mesa(t, new Vector3(2f, 0f, 30f), 30f, 36f, strata);
        BuildingKit.Sign(t, "CANON ROJO", new Vector3(0f, 6.4f, -26f), 20f,
                         BuildingKit.DarkWood, Color.white, 3.2f);
        foreach (float x in new[] { -8f, 8f })
            BuildingKit.Cyl(t, "TiangPapan", new Vector3(x, 2.8f, -26f), 0.35f, 5.6f,
                            BuildingKit.DarkWood);
    }

    static void Mesa(Transform parent, Vector3 pos, float radius, float height,
                     Material mat)
    {
        var t = Child(parent, "Mesa");
        t.position = pos;
        int layers = 4;
        for (int i = 0; i < layers; i++)
        {
            float f = i / (float)layers;
            float r = radius * (1f - f * 0.42f);
            float h = height / layers;
            var layer = BuildingKit.Cyl(t, "LapisanMesa",
                new Vector3(Mathf.Sin(i * 2.1f + pos.x) * radius * 0.05f,
                            h * (i + 0.5f) - 1.5f, Mathf.Cos(i * 1.7f) * radius * 0.05f),
                r, h + 0.6f, mat);
            layer.transform.localScale = new Vector3(r * 2f, (h + 0.6f) * 0.5f, r * 1.55f);
        }
    }

    static void BuildMesas(Transform parent)
    {
        Material strata = MakeMaterial("Peta1200_Mesa", PaintStrataTexture(),
                                       Color.white, new Vector2(3f, 1f));
        float[][] defs =
        {
            new[]{-552f,552f,55f,34f}, new[]{-180f,567f,47f,28f}, new[]{195f,567f,52f,32f},
            new[]{552f,540f,57f,36f},  new[]{-579f,285f,34f,24f}, new[]{579f,375f,36f,26f},
            new[]{-579f,-293f,35f,25f},new[]{308f,-285f,34f,23f},new[]{-558f,-552f,52f,30f},
            new[]{-188f,-570f,49f,30f},new[]{203f,-567f,55f,34f},new[]{558f,-540f,60f,38f},
            new[]{579f,180f,39f,26f},  new[]{579f,-180f,39f,26f},
        };
        foreach (float[] d in defs)
            Mesa(parent, new Vector3(d[0], HeightAt(d[0], d[1]) - 2f, d[1]),
                 d[2], d[3], strata);
    }

    static int BuildScatter(Transform parent)
    {
        int placed = 0;
        placed += ScatterAsset(parent, "cactus", 260, 2.2f, 4.6f);
        placed += ScatterAsset(parent, "rock", 230, 1.8f, 5.5f);
        placed += ScatterAsset(parent, "palm", 85, 7f, 11f);
        Material shrub = BuildingKit.Mat("SemakKering", new Color(0.42f, 0.44f, 0.24f), 0f, 0.15f);
        int shrubs = 0, guard = 0;
        while (shrubs < 330 && guard++ < 6000)
        {
            if (!ScatterPoint(out Vector3 p)) continue;
            float s = Random.Range(1.4f, 3.2f);
            BuildingKit.Ball(parent, "Semak", p + Vector3.up * s * 0.32f,
                             new Vector3(s, s * 0.62f, s), shrub);
            shrubs++;
        }
        // Patch15 1D: scatter individual (kaktus/batu/palem/
        // semak) digabung per material per sel 300 m agar
        // PropCulling root Scatter tetap bisa menculling per
        // sel (bukan 1 mesh se-peta yang selalu tergambar).
        CombineByMaterial(parent, "Scatter", 300f, true, true);
        return placed + shrubs;
    }

    static int ScatterAsset(Transform parent, string asset, int count,
                            float minSize, float maxSize)
    {
        int placed = 0, guard = 0;
        while (placed < count && guard++ < count * 30)
        {
            if (!ScatterPoint(out Vector3 p)) continue;
            BuildingKit.External(parent, asset, Random.Range(minSize, maxSize), p,
                                 Random.Range(0f, 360f));
            placed++;
        }
        return placed;
    }

    static bool ScatterPoint(out Vector3 p)
    {
        float x = Random.Range(-594f, 594f);
        float z = Random.Range(-594f, 594f);
        p = Vector3.zero;
        if (DistOutsideZones(x, z) < 7f) return false;      // jangan di zona bangun
        if (Mathf.Abs(z - RiverNorthZ(x)) < 22f) return false;
        if (Mathf.Abs(z - RiverSouthZ(x)) < 22f) return false;
        if (Mathf.Abs(x - HighwayNsX(z)) < 16f) return false;
        if (Mathf.Abs(z - HighwayEwNorthZ(x)) < 16f) return false;
        if (Mathf.Abs(z - HighwayEwSouthZ(x)) < 16f) return false;
        p = new Vector3(x, HeightAt(x, z) - 0.15f, z);
        return true;
    }

    // ================================================================ geometri
    static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static Mesh BuildTerrainMesh()
    {
        // Patch15 TAHAP 2: seg 240 = 241x241 vertex
        // (syarat min 200x200 terpenuhi), RecalculateNormals
        // di bawah, MeshCollider diperbarui di Run().
        // Runtime TIDAK menjalankan setup ini (scene tidak
        // disimpan ulang): mesh yang sama dibangun runtime
        // oleh ContinuousMapMexico/Prompt12VisualFinal.
        const int seg = 240;
        const float size = 1200f;
        var verts = new Vector3[(seg + 1) * (seg + 1)];
        var uvs = new Vector2[verts.Length];
        var tris = new int[seg * seg * 6];
        for (int j = 0; j <= seg; j++)
        for (int i = 0; i <= seg; i++)
        {
            float x = -size * 0.5f + size * i / seg;
            float z = -size * 0.5f + size * j / seg;
            int idx = j * (seg + 1) + i;
            verts[idx] = new Vector3(x, HeightAt(x, z), z);
            uvs[idx] = new Vector2(i / (float)seg, j / (float)seg);
        }
        int t = 0;
        for (int j = 0; j < seg; j++)
        for (int i = 0; i < seg; i++)
        {
            int a = j * (seg + 1) + i, b = a + 1, c = a + seg + 1, d = c + 1;
            tris[t++] = a; tris[t++] = c; tris[t++] = b;
            tris[t++] = b; tris[t++] = c; tris[t++] = d;
        }
        var mesh = new Mesh { name = "TerrainPeta1200" };
        mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris;
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    static List<Vector3> RiverPoints(bool north)
    {
        var pts = new List<Vector3>();
        for (float x = -600f; x <= 600f; x += 20f)
            pts.Add(new Vector3(x, 0f, north ? RiverNorthZ(x) : RiverSouthZ(x)));
        return pts;
    }

    static List<Vector3> HighwayNsPoints()
    {
        var pts = new List<Vector3>();
        for (float z = -600f; z <= 600f; z += 20f)
            pts.Add(new Vector3(HighwayNsX(z), 0f, z));
        return pts;
    }

    static List<Vector3> HighwayEwPoints(bool north)
    {
        var pts = new List<Vector3>();
        for (float x = -600f; x <= 600f; x += 20f)
            pts.Add(new Vector3(x, 0f, north ? HighwayEwNorthZ(x) : HighwayEwSouthZ(x)));
        return pts;
    }

    /// <summary>Pita datar mengikuti polyline (jalan/sungai), UV u = panjang.</summary>
    static void AddRibbon(Transform parent, string name, List<Vector3> pts,
                          float width, float y, Material mat)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        float length = 0f;
        for (int i = 0; i < pts.Count; i++)
        {
            Vector3 dir;
            if (i == 0) dir = pts[1] - pts[0];
            else if (i == pts.Count - 1) dir = pts[i] - pts[i - 1];
            else dir = pts[i + 1] - pts[i - 1];
            dir.y = 0f;
            dir.Normalize();
            Vector3 side = new Vector3(-dir.z, 0f, dir.x) * (width * 0.5f);
            if (i > 0) length += Vector3.Distance(pts[i], pts[i - 1]);
            Vector3 c = pts[i];
            float groundY = Mathf.Max(y, HeightAt(c.x, c.z) + 0.18f);
            if (y < 0f) groundY = y; // sungai di bawah tebing
            verts.Add(new Vector3(c.x - side.x, groundY, c.z - side.z));
            verts.Add(new Vector3(c.x + side.x, groundY, c.z + side.z));
            uvs.Add(new Vector2(length / 12f, 0f));
            uvs.Add(new Vector2(length / 12f, 1f));
            if (i > 0)
            {
                int a = (i - 1) * 2;
                tris.Add(a); tris.Add(a + 2); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(a + 2); tris.Add(a + 3);
            }
        }
        var mesh = new Mesh { name = name };
        mesh.vertices = verts.ToArray();
        mesh.uv = uvs.ToArray();
        mesh.triangles = tris.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        SaveMeshAsset(mesh, EnvDir + "/" + name + ".asset");
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static void BuildBridge(Transform parent, float x, float z)
    {
        var t = Child(parent, "JembatanSungai");
        t.position = new Vector3(x, 0f, z);
        BuildingKit.Box(t, "DekJembatan", new Vector3(0f, 1.15f, 0f),
                        new Vector3(13f, 0.8f, 46f), BuildingKit.Concrete);
        foreach (float sx in new[] { -6.2f, 6.2f })
        {
            BuildingKit.Box(t, "PagarJembatan", new Vector3(sx, 2.3f, 0f),
                            new Vector3(0.4f, 1.5f, 46f), BuildingKit.Steel);
            foreach (float sz in new[] { -14f, 0f, 14f })
                BuildingKit.Cyl(t, "PilarJembatan", new Vector3(sx * 0.72f, -1.2f, sz),
                                1.1f, 4.6f, BuildingKit.Concrete);
        }
        foreach (float sz in new[] { -27f, 27f })
            BuildingKit.Box(t, "RampJembatan", new Vector3(0f, 0.45f, sz),
                            new Vector3(12.4f, 0.5f, 10f), BuildingKit.Asphalt,
                            new Vector3(sz < 0 ? -7f : 7f, 0f, 0f));
        BuildingKit.Box(t, "MarkaJembatan", new Vector3(0f, 1.58f, 0f),
                        new Vector3(0.55f, 0.06f, 45f), BuildingKit.Yellow);
    }

    static void RegionSign(Transform parent, Region r)
    {
        var t = Child(parent, "Papan_" + r.Name);
        t.position = new Vector3(r.Center.x, 0f, r.Center.y - r.Half.y + 4f);
        foreach (float x in new[] { -13f, 13f })
            BuildingKit.Cyl(t, "Tiang", new Vector3(x, 3.4f, 0f), 0.4f, 6.8f,
                            BuildingKit.DarkWood);
        BuildingKit.Sign(t, r.Name.ToUpperInvariant(), new Vector3(0f, 7.6f, 0f),
                         30f, BuildingKit.DarkWood, Color.white, 4f);
    }

    // ================================================================ prefab lama
    static int FlipBuildingSigns()
    {
        int flipped = 0;
        foreach (string name in new[] { "Farm", "Lab", "Warehouse",
                                        "Laundromat", "ExportDock" })
        {
            string path = "Assets/_Project/Prefabs/" + name + ".prefab";
            var contents = PrefabUtility.LoadPrefabContents(path);
            if (contents == null) continue;
            foreach (TextMesh tm in contents.GetComponentsInChildren<TextMesh>(true))
            {
                // Balik 180 derajat sumbu Y dari orientasi lama (180 -> 0):
                // muka TextMesh menghadap -Z, terbaca benar dari selatan.
                if (Mathf.Abs(Mathf.DeltaAngle(tm.transform.localEulerAngles.y, 180f)) < 1f)
                {
                    tm.transform.localRotation = Quaternion.identity;
                    flipped++;
                }
            }
            PrefabUtility.SaveAsPrefabAsset(contents, path);
            PrefabUtility.UnloadPrefabContents(contents);
        }
        return flipped;
    }

    static void UpdateCourierPrefab()
    {
        string path = "Assets/_Project/Prefabs/CourierTruck.prefab";
        var contents = PrefabUtility.LoadPrefabContents(path);
        if (contents == null) return;
        var agent = contents.GetComponent<NavMeshAgent>();
        if (agent != null)
        {
            agent.radius = CourierVehicle.AgentRadius; // 1,3 avoidance lebar
            agent.angularSpeed = 130f;
            agent.acceleration = 7f;
            agent.obstacleAvoidanceType =
                ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        }
        var courier = contents.GetComponent<CourierVehicle>();
        if (courier != null)
        {
            courier.speed = 9.1f; // 7 x 1,3 (Fase A)
            courier.turnSpeed = 130f;
            courier.acceleration = 7f;
            courier.bodyVisual = contents.transform.Find("ModelVisual");
        }
        PrefabUtility.SaveAsPrefabAsset(contents, path);
        PrefabUtility.UnloadPrefabContents(contents);
    }

    /// <summary>
    /// Pindahkan objek terikat region ke layout 1200: data
    /// TerritoryManager (center/half), border/marker/reveal,
    /// BalaiKota, PasarKota, markas rival. Compound awal Valle
    /// Inicial TIDAK digeser (tetap di dalam zona barunya yang
    /// lebih lega). Idempoten: penskalaan anak border/reveal
    /// hanya bila half lama belum sama dengan half baru.
    /// </summary>
    static int RelocateRegionAnchors()
    {
        int moved = 0;
        var territory = Object.FindFirstObjectByType<TerritoryManager>();
        if (territory != null && territory.regions != null)
        {
            foreach (var info in territory.regions)
            {
                Region? match = null;
                foreach (Region r in Regions)
                    if (r.Name == info.regionName) match = r;
                if (match == null) continue;
                Region reg = match.Value;
                bool needsScale = Vector2.Distance(info.half, reg.Half) > 0.01f;
                Vector3 center = new Vector3(reg.Center.x, 0f, reg.Center.y);
                if (info.borderRoot != null)
                {
                    info.borderRoot.transform.position = center;
                    if (needsScale)
                        foreach (Transform child in info.borderRoot.transform)
                        {
                            Vector3 p = child.localPosition;
                            child.localPosition = new Vector3(p.x * 1.5f, p.y, p.z * 1.5f);
                            if (child.name.StartsWith("Border") ||
                                child.name.StartsWith("Tint"))
                            {
                                Vector3 sc = child.localScale;
                                child.localScale = new Vector3(sc.x * 1.5f, sc.y, sc.z * 1.5f);
                            }
                        }
                    moved++;
                }
                if (info.markerRoot != null)
                {
                    Vector3 p = info.markerRoot.transform.position;
                    info.markerRoot.transform.position =
                        new Vector3(center.x, p.y, center.z);
                    moved++;
                }
                if (info.revealRoot != null)
                {
                    info.revealRoot.transform.position = center;
                    if (needsScale)
                        foreach (Transform child in info.revealRoot.transform)
                        {
                            Vector3 p = child.localPosition;
                            child.localPosition = new Vector3(p.x * 1.5f, p.y, p.z * 1.5f);
                        }
                    moved++;
                }
                info.center = reg.Center;
                info.half = reg.Half;
            }
            EditorUtility.SetDirty(territory);
        }
        // BalaiKota/PasarKota: posisi absolut rumus runtime-nya.
        foreach (Region reg in Regions)
        {
            var hall = GameObject.Find("BalaiKota_" + reg.Name);
            if (hall != null)
            {
                hall.transform.position = new Vector3(
                    reg.Center.x + 28f, 0f, reg.Center.y + 34f);
                moved++;
            }
            var market = GameObject.Find("PasarKota_" + reg.Name);
            if (market != null)
            {
                market.transform.position = new Vector3(
                    reg.Center.x + (reg.Center.x < 0 ? 1f : -1f) * (reg.Half.x - 42f),
                    0f,
                    reg.Center.y + (reg.Center.y < 0 ? 1f : -1f) * (reg.Half.y - 40f));
                moved++;
            }
        }
        // Markas rival: posisi absolut baru (x1,5 dari 800).
        var rivals = new Dictionary<string, Vector3>
        {
            { "MarkasRival_Los Halcones", new Vector3(222f, 0f, 78f) },
            { "MarkasRival_Cartel Escorpion", new Vector3(-495f, 0f, 78f) },
            { "MarkasRival_La Hermandad Roja", new Vector3(498f, 0f, -78f) },
        };
        foreach (var kv in rivals)
        {
            var go = GameObject.Find(kv.Key);
            if (go != null) { go.transform.position = kv.Value; moved++; }
        }
        return moved;
    }

    static void UpdateArmoredVanPrefab()
    {
        string path = "Assets/_Project/Prefabs/ArmoredCashVan.prefab";
        var contents = PrefabUtility.LoadPrefabContents(path);
        if (contents == null) return;
        var courier = contents.GetComponent<CourierVehicle>();
        if (courier != null) courier.speed = 8.06f; // 6,2 x 1,3
        PrefabUtility.SaveAsPrefabAsset(contents, path);
        PrefabUtility.UnloadPrefabContents(contents);
    }

    // ================================================================ material/tekstur
    static Material MakeMaterial(string name, Texture2D tex, Color color, Vector2 tiling)
    {
        Directory.CreateDirectory(MatDir);
        string path = MatDir + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.enableInstancing = true; // GPU Instancing (Fase A)
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0.22f);
        if (tex != null)
        {
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", tiling);
        }
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Texture2D PaintTexture(string name, int size,
                                  System.Func<float, float, Color> pixel)
    {
        Directory.CreateDirectory(MatDir);
        string path = MatDir + "/" + name + ".png";
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        var px = new Color[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
            px[y * size + x] = pixel(x / (float)(size - 1), y / (float)(size - 1));
        tex.SetPixels(px);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.wrapMode = TextureWrapMode.Repeat;
        imp.maxTextureSize = 1024;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Texture2D PaintTerrainTexture() => PaintTexture("Peta1200_TerrainTex", 1024,
        (u, v) =>
        {
            float x = (u - 0.5f) * 1200f;
            float z = (v - 0.5f) * 1200f;
            float n = Mathf.PerlinNoise(x * 0.013f + 5f, z * 0.013f + 9f);
            float n2 = Mathf.PerlinNoise(x * 0.073f, z * 0.073f);
            Color sand = new Color(0.85f, 0.66f, 0.42f); // oker hangat Sinaloa
            Color ochre = new Color(0.76f, 0.54f, 0.31f);
            Color rocky = new Color(0.52f, 0.29f, 0.18f); // kemerahan
            Color scrub = new Color(0.55f, 0.52f, 0.30f);
            Color c = Color.Lerp(ochre, sand, n);
            if (n2 > 0.68f) c = Color.Lerp(c, scrub, 0.55f);
            float dOut = DistOutsideZones(x, z);
            if (dOut > 6f) c = Color.Lerp(c, rocky, Smooth(6f, 60f, dOut) * 0.7f);
            else c = Color.Lerp(new Color(0.86f, 0.70f, 0.48f), c, 0.35f);
            foreach (float rz in new[] { RiverNorthZ(x), RiverSouthZ(x) })
                if (Mathf.Abs(z - rz) < 20f)
                    c = Color.Lerp(new Color(0.16f, 0.48f, 0.60f), c,
                                   Smooth(12f, 20f, Mathf.Abs(z - rz)));
            if (x < -567f) c = Color.Lerp(new Color(0.90f, 0.78f, 0.55f), c,
                                          Smooth(-600f, -567f, x));
            float shade = 0.92f + n2 * 0.14f;
            return new Color(c.r * shade, c.g * shade, c.b * shade);
        });

    static Texture2D PaintGridTexture() => PaintTexture("Peta1200_GridTex", 128,
        (u, v) =>
        {
            bool line = u < 0.045f || v < 0.045f;
            float n = Mathf.PerlinNoise(u * 9f, v * 9f) * 0.08f;
            return line ? new Color(0.42f, 0.30f, 0.17f)
                        : new Color(0.76f + n, 0.58f + n, 0.36f + n);
        });

    static Texture2D PaintHighwayTexture() => PaintTexture("Peta1200_HighwayTex", 256,
        (u, v) =>
        {
            float n = Mathf.PerlinNoise(u * 22f, v * 22f) * 0.07f;
            Color c = new Color(0.20f + n, 0.20f + n, 0.22f + n);
            if (Mathf.Abs(v - 0.5f) < 0.022f && (u * 4f) % 1f < 0.55f)
                c = new Color(0.95f, 0.75f, 0.18f); // marka tengah putus-putus
            if (v < 0.035f || v > 0.965f) c = new Color(0.88f, 0.88f, 0.86f);
            return c;
        });

    static Texture2D PaintRunwayTexture() => PaintTexture("Peta1200_RunwayTex", 256,
        (u, v) =>
        {
            float n = Mathf.PerlinNoise(u * 18f, v * 18f) * 0.06f;
            Color c = new Color(0.24f + n, 0.24f + n, 0.26f + n);
            if (Mathf.Abs(u - 0.5f) < 0.03f && (v * 10f) % 1f < 0.55f)
                c = Color.white;
            if (u < 0.04f || u > 0.96f) c = Color.white;
            return c;
        });

    static Texture2D PaintStrataTexture() => PaintTexture("Peta1200_StrataTex", 512,
        (u, v) =>
        {
            float band = Mathf.Sin(v * 44f + Mathf.PerlinNoise(u * 7f, v * 7f) * 2.4f);
            Color a = new Color(0.70f, 0.40f, 0.25f); // mesa kemerahan
            Color b = new Color(0.53f, 0.29f, 0.18f);
            Color c = Color.Lerp(a, b, band * 0.5f + 0.5f);
            float n = Mathf.PerlinNoise(u * 30f, v * 30f) * 0.12f;
            return new Color(c.r + n, c.g + n * 0.7f, c.b + n * 0.5f);
        });

    // ================================================================ Patch15 1D
    /// <summary>
    /// Gabungkan MeshFilter anak root menjadi 1 mesh per
    /// material (per sel spasial bila cellSize > 0). Hanya
    /// grup berisi >= 2 renderer yang digabung; singleton,
    /// papan/teks, runway/plaza, dan bagian crane pelabuhan
    /// lama (disembunyikan BiomeMexico.PortDetail berdasarkan
    /// nama) dibiarkan. Aset External hanya ikut bila
    /// includeExternal (scatter). Mesh disimpan sebagai aset
    /// eksternal EnvDir/Gabungan_*.asset (bukan tertanam di
    /// scene YAML) bila saveMeshAssets. Mengembalikan jumlah
    /// mesh gabungan yang dibuat. CATATAN: method ini hanya
    /// berjalan saat SetupWorldMap1200.Run dijalankan ulang;
    /// Patch15 tidak menjalankan setup (scene tidak ditimpa).
    /// </summary>
    static int CombineByMaterial(Transform root, string label,
                                 float cellSize, bool saveMeshAssets,
                                 bool includeExternal)
    {
        var exclude = new HashSet<string>
        {
            "KakiCrane", "BoomCrane", "KabinCrane", "KabelCrane",
            "KontainerGantung", "Runway", "Plaza",
        };
        // Kunci grup: material + sel.
        var groups = new Dictionary<string, List<MeshFilter>>();
        var groupMat = new Dictionary<string, Material>();
        foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.transform == root || mf.sharedMesh == null) continue;
            if (!mf.gameObject.activeInHierarchy) continue;
            var rend = mf.GetComponent<MeshRenderer>();
            if (rend == null) continue;
            if (exclude.Contains(mf.name) ||
                mf.name.StartsWith("Papan_") ||
                mf.name.StartsWith("Teks_") ||
                mf.name.StartsWith("Gabungan_")) continue;
            bool external = false;
            for (Transform t = mf.transform; t != null && t != root;
                 t = t.parent)
                if (t.name.StartsWith("Aset_")) external = true;
            if (external && !includeExternal) continue;
            var mats = rend.sharedMaterials;
            if (mats.Length == 0) continue;
            bool bad = false;
            foreach (var m in mats) if (m == null) bad = true;
            if (bad) continue;
            Vector3 wp = mf.transform.position;
            string cell = cellSize > 0f
                ? "_" + Mathf.FloorToInt(wp.x / cellSize) +
                  "_" + Mathf.FloorToInt(wp.z / cellSize)
                : "";
            // Satu MeshFilter bisa multi-submesh/material:
            // daftarkan ke grup tiap materialnya.
            for (int sub = 0; sub < mf.sharedMesh.subMeshCount &&
                            sub < mats.Length; sub++)
            {
                string key = mats[sub].GetInstanceID() + cell;
                if (!groups.TryGetValue(key, out var list))
                {
                    groups[key] = list = new List<MeshFilter>();
                    groupMat[key] = mats[sub];
                }
                if (!list.Contains(mf)) list.Add(mf);
            }
        }

        int made = 0, removed = 0;
        var toDestroy = new HashSet<GameObject>();
        foreach (var pair in groups)
        {
            var filters = pair.Value;
            if (filters.Count < 2) continue; // singleton biarkan
            Material mat = groupMat[pair.Key];
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();
            foreach (var mf in filters)
            {
                Mesh src = mf.sharedMesh;
                Matrix4x4 mtx = root.worldToLocalMatrix *
                                mf.transform.localToWorldMatrix;
                Matrix4x4 nmtx = mtx.inverse.transpose;
                var srcV = src.vertices;
                var srcN = src.normals;
                var srcUv = src.uv;
                var rend = mf.GetComponent<MeshRenderer>();
                for (int sub = 0; sub < src.subMeshCount &&
                                sub < rend.sharedMaterials.Length;
                     sub++)
                {
                    if (rend.sharedMaterials[sub] != mat) continue;
                    int offset = verts.Count;
                    for (int i = 0; i < srcV.Length; i++)
                    {
                        verts.Add(mtx.MultiplyPoint3x4(srcV[i]));
                        norms.Add(i < srcN.Length
                            ? nmtx.MultiplyVector(srcN[i]).normalized
                            : Vector3.up);
                        uvs.Add(i < srcUv.Length
                            ? srcUv[i] : Vector2.zero);
                    }
                    foreach (int idx in src.GetTriangles(sub))
                        tris.Add(offset + idx);
                }
                toDestroy.Add(mf.gameObject);
            }
            if (tris.Count == 0) continue;
            string safeLabel = label.Replace(" ", "_");
            string safeMat = mat.name.Replace(" ", "_")
                                     .Replace("/", "_");
            string cellSuffix = cellSize > 0f
                ? pair.Key.Substring(pair.Key.IndexOf('_'))
                : "";
            var mesh = new Mesh
            {
                name = "Gabungan_" + safeLabel + "_" + safeMat +
                       cellSuffix,
            };
            if (verts.Count > 65000)
                mesh.indexFormat =
                    UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            if (saveMeshAssets)
                SaveMeshAsset(mesh, EnvDir + "/" + mesh.name +
                                    ".asset");
            var go = new GameObject(mesh.name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.On;
            r.receiveShadows = true;
            made++;
        }
        foreach (var go in toDestroy)
        {
            Object.DestroyImmediate(go);
            removed++;
        }
        Debug.Log("PETA1200_COMBINE " + label +
                  " meshGabungan=" + made +
                  " rendererDigabung=" + removed);
        return made;
    }

    static void SaveMeshAsset(Mesh mesh, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
        if (existing != null)
        {
            EditorUtility.CopySerialized(mesh, existing);
            EditorUtility.SetDirty(existing);
        }
        else AssetDatabase.CreateAsset(mesh, path);
    }
}
