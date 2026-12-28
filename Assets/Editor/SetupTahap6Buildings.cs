using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Logistics;
using static BuildingKit;

/// <summary>
/// TAHAP 6: upgrade 5 prefab pemain jadi model besar detail tema Meksiko
/// (footprint 4x4-6x6 sel grid 2 unit = 8-12 unit dunia, +-2,5x skala
/// primitif lama) dari aset ExternalAssets ternormalisasi + rakitan
/// multi-mesh. Script BuildingBase/child, label stok, dan biaya bangun
/// dipertahankan. Placement memakai footprint per prefab (ghost merah +
/// PASANG nonaktif saat tabrakan), zoom minimum kamera 6.
/// Batchmode: -executeMethod SetupTahap6Buildings.Run
/// </summary>
public static class SetupTahap6Buildings
{
    const string PrefabDir = "Assets/_Project/Prefabs";

    [MenuItem("GameTycoon/Setup Tahap 6 Bangunan Besar")]
    public static void Run()
    {
        var farm = BuildFarm();
        var lab = BuildLab();
        var warehouse = BuildWarehouse();
        var laundromat = BuildLaundromat();
        var export = BuildExportDock();

        // Scene: opsi bangunan urut tombol lama, tanah bangun 50x50, zoom min 6.
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var placement = Object.FindFirstObjectByType<BuildingPlacementSystem>();
        placement.buildingOptions = new[] { farm, lab, warehouse, laundromat, export };
        placement.buildingPrefab = farm;
        placement.groundHalfSize = 25f;
        placement.gridSize = 2f;
        var iso = Object.FindFirstObjectByType<MobileIsometricCamera>();
        iso.minZoom = 6f;
        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), "Assets/Scenes/Main.unity");
        AssetDatabase.SaveAssets();
        Debug.Log("TAHAP6_OK saved=" + saved + " minZoom=" + iso.minZoom +
                  " groundHalf=" + placement.groundHalfSize +
                  " options=" + placement.buildingOptions.Length);
    }

    // ------------------------------------------------------------ kerangka prefab
    static GameObject Root<T>(string name, string buildingName, int cost, float heat,
                              Vector2 footprint, float labelHeight) where T : BuildingBase
    {
        var root = new GameObject(name);
        var bb = root.AddComponent<T>();
        bb.buildingName = buildingName;
        bb.buildCost = cost;
        bb.heatGeneratedPerTick = heat;
        bb.footprint = footprint;
        bb.labelHeight = labelHeight;

        var col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(footprint.x, 6f, footprint.y);
        col.center = new Vector3(0f, 3f, 0f);

        var obstacle = root.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = new Vector3(footprint.x, 6f, footprint.y);
        obstacle.center = new Vector3(0f, 3f, 0f);
        obstacle.carving = true;
        obstacle.carveOnlyStationary = false;

        Child(root.transform, "ModelVisual", Vector3.zero);
        return root;
    }

    static GameObject Save(GameObject root)
    {
        string path = PrefabDir + "/" + root.name + ".prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Bounds b = Measure(root);
        var bb = root.GetComponent<BuildingBase>();
        Debug.Log("TAHAP6_PREFAB " + root.name +
                  " footprint=" + bb.footprint.x + "x" + bb.footprint.y +
                  " bounds=" + b.size.ToString("F1") +
                  " cost=" + bb.buildCost + " script=" + bb.GetType().Name +
                  " renderers=" + root.GetComponentsInChildren<Renderer>().Length);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static Transform Visual(GameObject root) => root.transform.Find("ModelVisual");

    static void Pad(Transform v, Vector2 fp, Material m) =>
        Box(v, "Pad", new Vector3(0f, 0.07f, 0f),
            new Vector3(fp.x - 0.3f, 0.14f, fp.y - 0.3f), m);

    static void PerimeterWall(Transform v, Vector2 fp, float h, Material m,
                              float gateWidth = 3.4f)
    {
        float hx = fp.x * 0.5f - 0.35f, hz = fp.y * 0.5f - 0.35f;
        Box(v, "DindingUtara", new Vector3(0f, h * 0.5f, hz),
            new Vector3(fp.x - 0.4f, h, 0.45f), m);
        Box(v, "DindingBarat", new Vector3(-hx, h * 0.5f, 0f),
            new Vector3(0.45f, h, fp.y - 0.4f), m);
        Box(v, "DindingTimur", new Vector3(hx, h * 0.5f, 0f),
            new Vector3(0.45f, h, fp.y - 0.4f), m);
        float seg = (fp.x - 0.4f - gateWidth) * 0.5f;
        Box(v, "DindingSelatanKiri",
            new Vector3(-(gateWidth * 0.5f + seg * 0.5f), h * 0.5f, -hz),
            new Vector3(seg, h, 0.45f), m);
        Box(v, "DindingSelatanKanan",
            new Vector3(gateWidth * 0.5f + seg * 0.5f, h * 0.5f, -hz),
            new Vector3(seg, h, 0.45f), m);
        // Lis terracotta di atas dinding + tiang gerbang.
        Box(v, "LisUtara", new Vector3(0f, h + 0.12f, hz),
            new Vector3(fp.x - 0.2f, 0.24f, 0.65f), Terracotta);
        foreach (float sx in new[] { -1f, 1f })
        {
            Cyl(v, "TiangGerbang", new Vector3(sx * gateWidth * 0.5f, (h + 0.7f) * 0.5f, -hz),
                0.34f, h + 0.7f, Adobe);
            Ball(v, "BolaGerbang", new Vector3(sx * gateWidth * 0.5f, h + 0.95f, -hz),
                 Vector3.one * 0.62f, Terracotta);
        }
    }

    // ------------------------------------------------------------ FARM 12x12
    static GameObject BuildFarm()
    {
        var root = Root<ProductionBuilding>("Farm", "Farm", 500, 0.02f,
                                            new Vector2(12f, 12f), 9.5f);
        var prod = root.GetComponent<ProductionBuilding>();
        prod.outputKind = GoodsKind.RawCrops;
        prod.inputKind = GoodsKind.None;
        prod.productionInterval = 2f;
        prod.maxCapacity = 24;
        Transform v = Visual(root);

        Pad(v, prod.footprint, DirtPad);
        PerimeterWall(v, prod.footprint, 2f, Adobe);

        // Greenhouse besar di belakang-kiri.
        External(v, "greenhouse", 6.2f, new Vector3(-2.5f, 0.12f, 2.6f));

        // Shade net di kanan: tiang + jaring miring di atas baris tanaman.
        foreach (Vector2 c in new[] { new Vector2(1.4f, -0.6f), new Vector2(5.1f, -0.6f),
                                      new Vector2(1.4f, 4.6f), new Vector2(5.1f, 4.6f) })
            Cyl(v, "TiangNet", new Vector3(c.x, 1.5f, c.y), 0.09f, 3f, Steel);
        Box(v, "ShadeNet", new Vector3(3.25f, 3.05f, 2f),
            new Vector3(4.3f, 0.07f, 5.8f), ShadeNet, new Vector3(3f, 0f, 0f));

        // Baris tanaman: guludan tanah + semak hijau berselang.
        for (int row = 0; row < 4; row++)
        {
            float x = 1.9f + row * 0.95f;
            Box(v, "Guludan", new Vector3(x, 0.28f, 2f),
                new Vector3(0.58f, 0.3f, 5.2f), Soil);
            for (int i = 0; i < 7; i++)
                Ball(v, "Tanaman", new Vector3(x, 0.72f, -0.2f + i * 0.74f),
                     new Vector3(0.62f, 0.72f, 0.62f), (row + i) % 2 == 0 ? CropA : CropB);
        }
        for (int row = 0; row < 3; row++)
        {
            float z = -4.4f + row * 1.05f;
            Box(v, "GuludanDepan", new Vector3(-3.4f, 0.28f, z),
                new Vector3(4.6f, 0.3f, 0.58f), Soil);
            for (int i = 0; i < 6; i++)
                Ball(v, "TanamanDepan", new Vector3(-5.3f + i * 0.78f, 0.72f, z),
                     new Vector3(0.62f, 0.72f, 0.62f), (row + i) % 2 == 0 ? CropB : CropA);
        }

        // Irigasi: pipa utama + tangki air turquoise.
        Cyl(v, "PipaIrigasi", new Vector3(3.25f, 0.55f, -0.85f), 0.11f, 4.2f, Steel,
            new Vector3(0f, 0f, 90f));
        Cyl(v, "TangkiAir", new Vector3(4.9f, 1.25f, -3.9f), 1f, 2.5f, Turquoise);
        Ball(v, "TutupTangki", new Vector3(4.9f, 2.55f, -3.9f),
             new Vector3(2.05f, 0.8f, 2.05f), Steel);

        Crates(v, new Vector3(2.6f, 0.12f, -4.9f), 5);
        Barrels(v, new Vector3(-0.6f, 0.12f, -4.9f), 3, Turquoise);
        External(v, "cactus", 1.5f, new Vector3(-5.2f, 0.12f, 5.1f), 30f);
        External(v, "palm", 2.6f, new Vector3(5.2f, 0.12f, 5.2f), 70f);
        Sign(v, "RANCHO", new Vector3(0f, 3.35f, -5.65f), 3.6f, DarkWood,
             new Color(1f, 0.9f, 0.7f), 0.8f);
        return Save(root);
    }

    // ------------------------------------------------------------ LAB 10x10
    static GameObject BuildLab()
    {
        var root = Root<ProductionBuilding>("Lab", "Lab", 1000, 0.10f,
                                            new Vector2(10f, 10f), 10.5f);
        var prod = root.GetComponent<ProductionBuilding>();
        prod.outputKind = GoodsKind.ProcessedGoods;
        prod.inputKind = GoodsKind.RawCrops;
        prod.inputPerCycle = 2;
        prod.productionInterval = 3.5f;
        prod.maxCapacity = 16;
        prod.inputCapacity = 24;
        Transform v = Visual(root);

        Pad(v, prod.footprint, Concrete);

        // Blok utama beton + atap seng bergelombang.
        Box(v, "BlokUtama", new Vector3(-1.3f, 2.2f, 1f),
            new Vector3(6.2f, 4.4f, 5.4f), Concrete);
        GableRoof(v, "AtapLab", new Vector3(-1.3f, 4.4f, 1f), 6.9f, 6f, 1.5f, Corrugated);
        Box(v, "Annex", new Vector3(3.3f, 1.6f, 2.2f),
            new Vector3(3f, 3.2f, 3.8f), Steel);
        Box(v, "AtapAnnex", new Vector3(3.3f, 3.35f, 2.2f),
            new Vector3(3.2f, 0.22f, 4.2f), Corrugated);

        // Pintu roll + bingkai hazard + jendela menyala.
        Box(v, "PintuLab", new Vector3(-2.4f, 1.5f, -1.78f),
            new Vector3(2.6f, 3f, 0.18f), RollDoor);
        Box(v, "HazardAtas", new Vector3(-2.4f, 3.2f, -1.82f),
            new Vector3(3f, 0.4f, 0.14f), Hazard);
        Box(v, "JendelaLabA", new Vector3(0.6f, 3.15f, -1.78f),
            new Vector3(1.5f, 0.85f, 0.12f), WindowTeal);
        Box(v, "JendelaLabB", new Vector3(3.3f, 2.3f, 0.24f),
            new Vector3(1.7f, 0.8f, 0.12f), WindowTeal);

        // Vent stack + unit AC di atap.
        foreach (Vector2 c in new[] { new Vector2(-3.4f, 2.6f), new Vector2(-1.6f, 3f),
                                      new Vector2(0.2f, 2.4f) })
        {
            Cyl(v, "Vent", new Vector3(c.x, 5.6f, c.y), 0.34f, 1.9f, Steel);
            Cyl(v, "TutupVent", new Vector3(c.x, 6.65f, c.y), 0.52f, 0.22f, Corrugated);
        }
        Box(v, "UnitAC", new Vector3(-3.6f, 4.95f, -0.4f),
            new Vector3(1.5f, 0.9f, 1.1f), Steel);
        Cyl(v, "KipasAC", new Vector3(-3.6f, 5.45f, -0.4f), 0.42f, 0.14f, Black);

        // Silo kimia + pipa + tangki horizontal.
        foreach (Vector2 c in new[] { new Vector2(3.7f, -2.7f), new Vector2(1.5f, -3.5f) })
        {
            Cyl(v, "SiloKimia", new Vector3(c.x, 3f, c.y), 1.05f, 6f, Steel);
            Ball(v, "KubahSilo", new Vector3(c.x, 6.05f, c.y),
                 new Vector3(2.15f, 1.1f, 2.15f), Turquoise);
            Cyl(v, "PitaSilo", new Vector3(c.x, 4.4f, c.y), 1.09f, 0.5f, Yellow);
        }
        Cyl(v, "PipaSilo", new Vector3(2.6f, 5.2f, -3.1f), 0.16f, 2.6f, Steel,
            new Vector3(0f, 0f, 90f));
        Cyl(v, "TangkiHorizontal", new Vector3(-3.05f, 1.15f, -3.4f), 0.95f, 3.4f, White,
            new Vector3(0f, 0f, 90f));
        Box(v, "DudukanTangki", new Vector3(-3.05f, 0.35f, -3.4f),
            new Vector3(2.6f, 0.7f, 1.2f), Concrete);

        // Pagar keamanan + kamera + lampu sorot.
        float hz = 4.65f;
        for (float x = -4.65f; x <= 4.66f; x += 1.55f)
        {
            Cyl(v, "TiangPagar", new Vector3(x, 0.95f, -hz), 0.06f, 1.9f, Steel);
            Cyl(v, "TiangPagarB", new Vector3(x, 0.95f, hz), 0.06f, 1.9f, Steel);
        }
        Box(v, "RelPagar", new Vector3(0f, 1.85f, -hz), new Vector3(9.4f, 0.07f, 0.07f), Steel);
        Box(v, "RelPagarB", new Vector3(0f, 1.85f, hz), new Vector3(9.4f, 0.07f, 0.07f), Steel);
        foreach (float sx in new[] { -4.4f, 4.4f })
        {
            Cyl(v, "TiangKamera", new Vector3(sx, 2.1f, -4.4f), 0.08f, 4.2f, Steel);
            Box(v, "KameraCCTV", new Vector3(sx, 4.3f, -4.4f),
                new Vector3(0.55f, 0.3f, 0.8f), White, new Vector3(18f, sx > 0 ? -25f : 25f, 0f));
        }
        Floodlight(v, new Vector3(-4.5f, 0f, 4.5f));
        Barrels(v, new Vector3(-4.3f, 0.12f, -1.2f), 4, Yellow);
        Crates(v, new Vector3(2.0f, 0.12f, 4.15f), 3);
        Sign(v, "LABORATORIO", new Vector3(-1.3f, 4.05f, -1.85f), 4.6f, Black,
             new Color(0.5f, 1f, 1f), 0.75f);
        return Save(root);
    }

    // ------------------------------------------------------------ WAREHOUSE 12x10
    static GameObject BuildWarehouse()
    {
        var root = Root<WarehouseBuilding>("Warehouse", "Warehouse", 600, 0f,
                                           new Vector2(12f, 10f), 9.5f);
        var wh = root.GetComponent<WarehouseBuilding>();
        wh.maxCapacity = 40;
        Transform v = Visual(root);

        Pad(v, wh.footprint, Concrete);
        // Apron truck bay + garis parkir kuning.
        Box(v, "ApronBay", new Vector3(0f, 0.16f, -3.6f),
            new Vector3(11f, 0.08f, 2.4f), Asphalt);
        for (int i = -1; i <= 1; i++)
            Box(v, "GarisBay", new Vector3(i * 3.4f, 0.22f, -3.6f),
                new Vector3(0.18f, 0.04f, 2.2f), Yellow);

        // Badan gudang aset eksternal + fasad adobe/stucco di depan.
        External(v, "warehouse", 8.6f, new Vector3(0f, 0.12f, 0.7f), 90f);
        Box(v, "Fasad", new Vector3(0f, 2f, -2.3f),
            new Vector3(10.8f, 4f, 0.55f), Stucco);
        Box(v, "Parapet", new Vector3(0f, 4.2f, -2.3f),
            new Vector3(11.1f, 0.45f, 0.8f), Terracotta);
        Box(v, "DindingSampingKiri", new Vector3(-5.45f, 1.9f, 0.6f),
            new Vector3(0.5f, 3.8f, 6.4f), Adobe);
        Box(v, "DindingSampingKanan", new Vector3(5.45f, 1.9f, 0.6f),
            new Vector3(0.5f, 3.8f, 6.4f), Adobe);
        // Kanopi seng bergelombang di atas loading bay.
        Box(v, "KanopiBay", new Vector3(0f, 3.55f, -3.35f),
            new Vector3(10.6f, 0.14f, 2f), Corrugated, new Vector3(10f, 0f, 0f));
        for (int i = -1; i <= 1; i++)
        {
            Box(v, "PintuRoll", new Vector3(i * 3.4f, 1.55f, -2.62f),
                new Vector3(2.4f, 3.1f, 0.16f), RollDoor);
            Box(v, "RampBay", new Vector3(i * 3.4f, 0.28f, -3.15f),
                new Vector3(2.6f, 0.4f, 0.9f), Concrete, new Vector3(-14f, 0f, 0f));
        }

        // Palet + peti + drum + forklift sederhana.
        for (int s = 0; s < 3; s++)
            Box(v, "Palet", new Vector3(-4.7f, 0.3f + s * 0.32f, -3.9f),
                new Vector3(1.5f, 0.16f, 1.3f), Wood);
        Crates(v, new Vector3(2.9f, 0.12f, -4.0f), 6);
        Barrels(v, new Vector3(-3.2f, 0.12f, -4.2f), 3, Steel);
        var fork = Child(v, "Forklift", new Vector3(1.8f, 0f, -3.2f));
        fork.transform.localRotation = Quaternion.Euler(0f, -18f, 0f);
        Box(fork.transform, "BadanForklift", new Vector3(0f, 0.62f, 0f),
            new Vector3(0.95f, 0.75f, 1.7f), Yellow);
        Box(fork.transform, "MastForklift", new Vector3(0f, 1.35f, -0.95f),
            new Vector3(0.9f, 2.2f, 0.14f), Black);
        Box(fork.transform, "GarpuForklift", new Vector3(0f, 0.14f, -1.55f),
            new Vector3(0.8f, 0.09f, 1.1f), Steel);
        Box(fork.transform, "AtapForklift", new Vector3(0f, 1.85f, 0.1f),
            new Vector3(0.95f, 0.12f, 1.3f), Black);
        foreach (Vector2 c in new[] { new Vector2(-0.48f, -0.55f), new Vector2(0.48f, -0.55f),
                                      new Vector2(-0.48f, 0.6f), new Vector2(0.48f, 0.6f) })
            Cyl(fork.transform, "RodaForklift", new Vector3(c.x, 0.34f, c.y),
                0.34f, 0.24f, Black, new Vector3(0f, 0f, 90f));

        External(v, "palm", 1.9f, new Vector3(-4.7f, 0.12f, 3.85f), 20f);
        External(v, "cactus", 1.2f, new Vector3(4.85f, 0.12f, 3.9f), -40f);
        Floodlight(v, new Vector3(-5.2f, 0f, -4.4f));
        Floodlight(v, new Vector3(5.2f, 0f, -4.4f));
        Sign(v, "GUDANG LOGISTIK", new Vector3(0f, 4.85f, -2.35f), 5.6f, DarkWood,
             new Color(1f, 0.88f, 0.6f), 0.85f);
        return Save(root);
    }

    // ------------------------------------------------------------ LAUNDROMAT 10x10
    static GameObject BuildLaundromat()
    {
        var root = Root<LaunderingBuilding>("Laundromat", "Laundromat", 800, 0f,
                                            new Vector2(10f, 10f), 10f);
        var launder = root.GetComponent<LaunderingBuilding>();
        launder.launderInterval = 3f;
        launder.amountPerCycle = 100;
        launder.conversionRate = 0.7f;
        launder.heatPerCycle = 2f;
        Transform v = Visual(root);

        Pad(v, launder.footprint, Stucco);

        // Villa/casino: rumah aset + annex stucco + genteng terracotta.
        External(v, "house", 6.9f, new Vector3(-1f, 0.12f, 1.7f));
        Box(v, "AnnexVilla", new Vector3(3.2f, 1.7f, 0.9f),
            new Vector3(3.2f, 3.4f, 4.8f), Stucco);
        GableRoof(v, "AtapAnnex", new Vector3(3.2f, 3.4f, 0.9f), 3.6f, 5.0f, 1.25f, Terracotta);
        GableRoof(v, "AtapVilla", new Vector3(-1f, 4.35f, 1.7f), 7.3f, 5.8f, 1.7f, Terracotta);

        // Teras depan: kolom putih + atap genteng + awning garis.
        foreach (float x in new[] { -3.9f, -1.3f, 1.3f, 3.9f })
            Cyl(v, "KolomTeras", new Vector3(x, 1.55f, -2.9f), 0.21f, 3.1f, White);
        Box(v, "AtapTeras", new Vector3(0f, 3.35f, -2.75f),
            new Vector3(9.2f, 0.22f, 2.1f), Terracotta, new Vector3(9f, 0f, 0f));
        Box(v, "PintuVilla", new Vector3(-1f, 1.35f, -1.72f),
            new Vector3(1.5f, 2.7f, 0.16f), DarkWood);
        foreach (float x in new[] { -3.1f, 1.2f, 3.2f })
        {
            Box(v, "JendelaLengkung", new Vector3(x, 1.75f, -1.72f),
                new Vector3(1.05f, 1.7f, 0.12f), WindowWarm);
            Cyl(v, "LengkungJendela", new Vector3(x, 2.62f, -1.72f), 0.53f, 0.12f,
                WindowWarm, new Vector3(90f, 0f, 0f));
            Box(v, "Awning", new Vector3(x, 2.95f, -2.05f),
                new Vector3(1.45f, 0.1f, 0.85f), Turquoise, new Vector3(22f, 0f, 0f));
        }

        // Neon sign besar menghadap jalan.
        foreach (float x in new[] { -2.5f, 2.5f })
            Cyl(v, "TiangNeon", new Vector3(x, 2.4f, -4.35f), 0.11f, 4.8f, Black);
        Box(v, "PapanNeon", new Vector3(0f, 5.15f, -4.35f),
            new Vector3(6.4f, 1.55f, 0.22f), Black);
        Box(v, "BingkaiNeon", new Vector3(0f, 5.15f, -4.5f),
            new Vector3(6.55f, 0.14f, 0.1f), NeonPink);
        Box(v, "BingkaiNeonBawah", new Vector3(0f, 4.42f, -4.5f),
            new Vector3(6.55f, 0.14f, 0.1f), NeonCyan);
        Sign(v, "LAVANDERIA", new Vector3(0f, 5.32f, -4.52f), 6.2f, Black,
             new Color(1f, 0.45f, 0.8f), 0.95f);
        Sign(v, "24 JAM", new Vector3(0f, 4.68f, -4.52f), 2.6f, Black,
             new Color(0.55f, 0.98f, 1f), 0.55f);

        // Halaman: air mancur, palem, bunga, lampu gantung.
        Cyl(v, "AirMancur", new Vector3(-3.6f, 0.42f, -3.7f), 1.15f, 0.72f, Concrete);
        Cyl(v, "AirKolam", new Vector3(-3.6f, 0.8f, -3.7f), 0.98f, 0.1f, Water);
        Cyl(v, "TiangMancur", new Vector3(-3.6f, 1.15f, -3.7f), 0.16f, 1.1f, Concrete);
        Ball(v, "BolaMancur", new Vector3(-3.6f, 1.85f, -3.7f),
             Vector3.one * 0.5f, Turquoise);
        External(v, "palm", 2.2f, new Vector3(4.0f, 0.12f, -3.45f), 55f);
        External(v, "palm", 2.0f, new Vector3(-4.0f, 0.12f, 3.55f), -25f);
        for (int i = 0; i < 8; i++)
            Ball(v, "Bunga", new Vector3(-4.2f + i * 1.2f, 0.42f, -4.65f),
                 Vector3.one * 0.52f,
                 i % 2 == 0 ? Mat("BungaMerah", new Color(0.85f, 0.2f, 0.3f))
                            : Mat("BungaPink", new Color(0.95f, 0.5f, 0.75f)));
        for (int i = 0; i <= 10; i++)
        {
            float t = i / 10f;
            float x = Mathf.Lerp(-4.3f, 4.3f, t);
            float y = 3.15f - Mathf.Sin(t * Mathf.PI) * 0.45f;
            Ball(v, "LampuGantung", new Vector3(x, y, -3.55f),
                 Vector3.one * 0.2f, LampGlow);
        }
        return Save(root);
    }

    // ------------------------------------------------------------ EXPORT DOCK 12x12
    static GameObject BuildExportDock()
    {
        var root = Root<ExportDock>("ExportDock", "Export Dock", 700, 0.05f,
                                    new Vector2(12f, 12f), 10f);
        var export = root.GetComponent<ExportDock>();
        export.pricePerGood = 300;
        Transform v = Visual(root);

        Pad(v, export.footprint, Asphalt);
        // Marka airstrip di apron selatan.
        for (int i = 0; i < 5; i++)
            Box(v, "MarkaStrip", new Vector3(-4.4f + i * 2.2f, 0.17f, -5f),
                new Vector3(1.2f, 0.04f, 0.32f), White);
        Box(v, "GarisKuning", new Vector3(0f, 0.17f, -4.15f),
            new Vector3(11f, 0.04f, 0.2f), Yellow);

        // Hangar setengah silinder seng bergelombang.
        Cyl(v, "Hangar", new Vector3(-1.7f, 0f, 1.9f), 3.6f, 7.8f, Corrugated,
            new Vector3(90f, 0f, 0f));
        Cyl(v, "DindingHangarDepan", new Vector3(-1.7f, 0f, -1.95f), 3.58f, 0.24f,
            Steel, new Vector3(90f, 0f, 0f));
        Cyl(v, "DindingHangarBelakang", new Vector3(-1.7f, 0f, 5.75f), 3.58f, 0.24f,
            Steel, new Vector3(90f, 0f, 0f));
        Box(v, "PintuHangar", new Vector3(-1.7f, 1.5f, -2.12f),
            new Vector3(4.6f, 3f, 0.18f), RollDoor);
        Box(v, "HazardHangar", new Vector3(-1.7f, 3.18f, -2.16f),
            new Vector3(5f, 0.36f, 0.14f), Hazard);

        // Pos checkpoint perbatasan + palang bergaris.
        Box(v, "PosCheckpoint", new Vector3(4.3f, 1.35f, -3.9f),
            new Vector3(1.9f, 2.7f, 1.9f), Stucco);
        GableRoof(v, "AtapPos", new Vector3(4.3f, 2.7f, -3.9f), 2.5f, 2.5f, 0.8f, Terracotta);
        Box(v, "JendelaPos", new Vector3(4.3f, 1.8f, -4.88f),
            new Vector3(1.2f, 0.85f, 0.1f), WindowWarm);
        Box(v, "PivotPalang", new Vector3(2.9f, 0.55f, -5.2f),
            new Vector3(0.5f, 1.1f, 0.5f), Red);
        Box(v, "Palang", new Vector3(0.9f, 1.25f, -5.2f),
            new Vector3(3.9f, 0.18f, 0.18f), Hazard, new Vector3(0f, 0f, 7f));

        // Menara pengawas.
        var tower = Child(v, "Menara", new Vector3(4.7f, 0f, 4.1f));
        foreach (Vector2 c in new[] { new Vector2(-0.85f, -0.85f), new Vector2(0.85f, -0.85f),
                                      new Vector2(-0.85f, 0.85f), new Vector2(0.85f, 0.85f) })
            Cyl(tower.transform, "KakiMenara", new Vector3(c.x, 2.4f, c.y),
                0.11f, 4.8f, DarkWood);
        Box(tower.transform, "KabinMenara", new Vector3(0f, 5.5f, 0f),
            new Vector3(2.3f, 1.6f, 2.3f), Wood);
        Box(tower.transform, "JendelaMenara", new Vector3(0f, 5.7f, -1.18f),
            new Vector3(1.7f, 0.8f, 0.1f), WindowWarm);
        GableRoof(tower.transform, "AtapMenara", new Vector3(0f, 6.3f, 0f),
                  2.9f, 2.9f, 0.85f, Terracotta);

        // Pesawat + pickup parkir + muatan.
        External(v, "airplane", 5.2f, new Vector3(2.9f, 0.14f, 0.2f), 32f);
        External(v, "pickup", 3.7f, new Vector3(-4.1f, 0.14f, -4.3f), 90f);
        Crates(v, new Vector3(1.6f, 0.12f, -3.4f), 6);
        Barrels(v, new Vector3(-5.1f, 0.12f, -2.9f), 4, Red);
        Floodlight(v, new Vector3(-5.4f, 0f, 5.2f), 5.4f);
        Floodlight(v, new Vector3(5.4f, 0f, -1.4f), 5.4f);
        // Windsock.
        Cyl(v, "TiangWindsock", new Vector3(5.3f, 2.2f, 5.3f), 0.07f, 4.4f, Steel);
        Ball(v, "Windsock", new Vector3(4.65f, 4.25f, 5.3f),
             new Vector3(1.5f, 0.5f, 0.5f), Mat("Oranye", new Color(0.95f, 0.45f, 0.12f)));
        foreach (float sx in new[] { -3.6f, 0.2f })
            Cyl(v, "TiangPapanExport", new Vector3(sx, 2.1f, -2.35f), 0.09f, 4.2f, Steel);
        Sign(v, "EXPORT DOCK", new Vector3(-1.7f, 4.35f, -2.35f), 4.8f, Black,
             new Color(1f, 0.85f, 0.4f), 0.8f);
        return Save(root);
    }
}
