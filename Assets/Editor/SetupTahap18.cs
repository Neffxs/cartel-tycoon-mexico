using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using static BuildingKit;

/// <summary>
/// Tahap 18: aliran tas uang fisik &amp; konvoi uang (idempoten, tidak
/// menjalankan setup tahap lain).
/// - Prefab ExportDock + Laundromat dipasangi CashVault (brankas tas
///   uang terlihat; Export cap $6.000 ambang jemput $1.500,
///   Laundromat cap $9.000 tujuan konvoi).
/// - Prefab CourierTruck: visual tumpukan tas uang di bak +
///   cashCapacity $1.500 (kurir biasa ikut menjemput tas).
/// - Prefab baru ArmoredCashVan: varian van lapis baja dari truk
///   kurir (pelat baja gelap, garis emas, papan $, tas uang besar,
///   cashCapacity $4.500, khusus konvoi uang).
/// - Scene: CourierFleet.armoredVanPrefab terisi (1 van otomatis)
///   + GO "Tahap18CashConvoy" (CashConvoySystem).
/// Batchmode: -executeMethod SetupTahap18.Run
/// </summary>
public static class SetupTahap18
{
    const string MainScene = "Assets/Scenes/Main.unity";
    const string ExportPrefab = "Assets/_Project/Prefabs/ExportDock.prefab";
    const string LaundryPrefab = "Assets/_Project/Prefabs/Laundromat.prefab";
    const string CourierPrefab = "Assets/_Project/Prefabs/CourierTruck.prefab";
    const string VanPrefab = "Assets/_Project/Prefabs/ArmoredCashVan.prefab";

    [MenuItem("GameTycoon/Setup Tahap 18 Konvoi Tas Uang")]
    public static void Run()
    {
        PatchVaultPrefab(ExportPrefab, 6000, 1500);
        PatchVaultPrefab(LaundryPrefab, 9000, int.MaxValue);
        PatchCourierPrefab();
        GameObject van = BuildArmoredVanPrefab();

        EditorSceneManager.OpenScene(MainScene);
        var fleet = Object.FindFirstObjectByType<CourierFleet>();
        fleet.armoredVanPrefab = van;
        if (fleet.armoredVanCount < 1) fleet.armoredVanCount = 1;
        EditorUtility.SetDirty(fleet);

        var old = GameObject.Find("Tahap18CashConvoy");
        if (old != null) Object.DestroyImmediate(old);
        var go = new GameObject("Tahap18CashConvoy");
        var system = go.AddComponent<CashConvoySystem>();
        system.Init();
        EditorUtility.SetDirty(go);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        var vanCourier = van.GetComponent<CourierVehicle>();
        Debug.Log("TAHAP18_OK saved=" + saved +
                  " vanPrefab=" + (van != null) +
                  " vanLapisBaja=" + vanCourier.isArmoredCashVan +
                  " vanKapasitasUang=" + vanCourier.cashCapacity +
                  " vanDiScene=" + fleet.armoredVanCount +
                  " convoy=" + (CashConvoySystem.Instance != null));
    }

    // ------------------------------------------------------------ brankas
    static void PatchVaultPrefab(string path, int capacity, int threshold)
    {
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        var vault = root.GetComponent<CashVault>();
        if (vault == null) vault = root.AddComponent<CashVault>();
        vault.capacity = capacity;
        vault.collectThreshold = threshold;
        vault.bagValue = 500;
        vault.maxVisibleBags = 12;
        PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log("TAHAP18_PREFAB " + path + " brankas cap=" + capacity +
                  " ambang=" + threshold);
    }

    // ------------------------------------------------- tas uang di truk
    static Transform BuildCashCargo(Transform visual, float scale)
    {
        var old = visual.Find("MuatanTasUang");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var cargo = Child(visual, "MuatanTasUang",
                          new Vector3(0f, 1.02f, -1.15f));
        var bagMat = Mat("TasUang", new Color(0.30f, 0.45f, 0.20f),
                         0f, 0.4f);
        var bandMat = Mat("PitaTasUang", new Color(0.85f, 0.65f, 0.15f),
                          0.4f, 0.45f);
        // 6 tas terlihat dua lapis di bak belakang.
        for (int i = 0; i < 6; i++)
        {
            float x = -0.45f + (i % 2) * 0.9f;
            float z = -0.35f + ((i / 2) % 2) * 0.7f;
            float y = 0.30f + (i / 4) * 0.62f;
            var bag = Child(cargo.transform, "TasUangBak_" + (i + 1),
                            new Vector3(x, y, z));
            Ball(bag.transform, "BadanTas", Vector3.zero,
                 new Vector3(0.85f, 0.68f, 0.85f), bagMat);
            Cyl(bag.transform, "PitaTas", new Vector3(0f, 0.02f, 0f),
                0.44f, 0.10f, bandMat);
            Cyl(bag.transform, "LeherTas", new Vector3(0f, 0.40f, 0f),
                0.16f, 0.16f, bandMat);
        }
        cargo.transform.localScale = Vector3.one * scale;
        cargo.SetActive(false);
        return cargo.transform;
    }

    static void PatchCourierPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(CourierPrefab);
        var courier = root.GetComponent<CourierVehicle>();
        courier.cashCapacity = 1500;
        var visual = root.transform.Find("ModelVisual");
        courier.cashCargoRoot = BuildCashCargo(visual, 1f);
        PrefabUtility.SaveAsPrefabAsset(root, CourierPrefab);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log("TAHAP18_PREFAB CourierTruck kapasitasUang=1500");
    }

    // ------------------------------------------------------ van lapis baja
    static GameObject BuildArmoredVanPrefab()
    {
        GameObject root = PrefabUtility.LoadPrefabContents(CourierPrefab);
        root.name = "ArmoredCashVan";
        var courier = root.GetComponent<CourierVehicle>();
        courier.isArmoredCashVan = true;
        courier.cashCapacity = 4500;
        courier.speed = 6.2f; // lebih berat, sedikit lebih lambat

        var visual = root.transform.Find("ModelVisual");
        var oldArmor = visual.Find("LapisBaja");
        if (oldArmor != null) Object.DestroyImmediate(oldArmor.gameObject);
        var armor = Child(visual, "LapisBaja", Vector3.zero);
        var plate = Mat("PelatBaja", new Color(0.16f, 0.18f, 0.22f),
                        0.65f, 0.4f);
        var gold = Mat("GarisEmasVan", new Color(0.85f, 0.65f, 0.15f),
                       0.55f, 0.45f);

        // Kotak kargo lapis baja menutup bak belakang (tas di dalam,
        // tetap terlihat dari atas saat bak terbuka di visual tas).
        foreach (float sx in new[] { -0.92f, 0.92f })
        {
            Box(armor.transform, "PelatSamping",
                new Vector3(sx, 1.15f, -1.15f),
                new Vector3(0.14f, 1.15f, 2.1f), plate);
            Box(armor.transform, "GarisEmas",
                new Vector3(sx * 1.01f, 1.52f, -1.15f),
                new Vector3(0.16f, 0.16f, 2.1f), gold);
            // Papan $ emas di kedua sisi kotak kargo.
            var signGo = Child(armor.transform, "TandaDolar",
                               new Vector3(sx * 1.08f, 1.12f, -1.15f));
            signGo.transform.localRotation =
                Quaternion.Euler(0f, sx < 0f ? -90f : 90f, 0f);
            var tm = signGo.AddComponent<TextMesh>();
            tm.text = "$";
            tm.fontSize = 96;
            tm.characterSize = 0.09f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = new Color(0.95f, 0.78f, 0.25f);
        }
        Box(armor.transform, "PelatBelakang", new Vector3(0f, 1.15f, -2.18f),
            new Vector3(1.95f, 1.15f, 0.14f), plate);
        Box(armor.transform, "PelatDepanBak", new Vector3(0f, 1.15f, -0.12f),
            new Vector3(1.95f, 1.15f, 0.14f), plate);
        // Pelat atap kabin + light bar amber besar.
        Box(armor.transform, "PelatAtapKabin", new Vector3(0f, 1.98f, 0.55f),
            new Vector3(1.8f, 0.14f, 1.5f), plate);
        Box(armor.transform, "LightBarVan", new Vector3(0f, 2.16f, 0.55f),
            new Vector3(1.35f, 0.22f, 0.4f),
            Mat("LightBarAmberVan", new Color(1f, 0.62f, 0.08f), 0f, 0.4f,
                new Color(2.4f, 1.25f, 0.15f)));
        // Bumper baja depan.
        Box(armor.transform, "BumperBaja", new Vector3(0f, 0.45f, 2.25f),
            new Vector3(1.95f, 0.5f, 0.22f), plate);

        // Tas uang van lebih besar dari kurir biasa.
        courier.cashCargoRoot = BuildCashCargo(visual, 1.18f);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, VanPrefab);
        Bounds b = Measure(root);
        Debug.Log("TAHAP18_PREFAB ArmoredCashVan bounds=" +
                  b.size.ToString("F1") + " kapasitasUang=" +
                  courier.cashCapacity + " renderers=" +
                  root.GetComponentsInChildren<Renderer>().Length);
        PrefabUtility.UnloadPrefabContents(root);
        return prefab;
    }
}
