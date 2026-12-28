using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.UI;
using static BuildingKit;

/// <summary>
/// Tahap 52: Rumah Persembunyian (Safe Houses), Terowongan
/// Bawah Tanah &amp; Mata-Mata (idempoten, tidak menjalankan
/// setup tahap lain).
/// - Prefab Safe House (rumah tinggal stucco beratap genteng
///   + garasi + teras + pagar + parabola + tandon air),
///   biaya $6.000, ditambah ke buildingOptions + tombol
///   toolbar SAFE (14 tombol dirapikan, listener lama utuh).
/// - UndergroundNetworkSystem (penyelamatan 50% sitaan raid,
///   terowongan antar bangunan, agen ganda) +
///   UndergroundUI (tombol SAFE HOUSE + panel) di scene.
/// Peta &amp; bangunan lama tidak diubah strukturnya.
/// Batchmode: -executeMethod SetupTahap52.Run
/// </summary>
public static class SetupTahap52
{
    const string MainScene = "Assets/Scenes/Main.unity";
    public const int SafeHouseCost = 6000;

    [MenuItem("GameTycoon/Setup Tahap 52 Safe House")]
    public static void Run()
    {
        var house = BuildSafeHousePrefab();

        EditorSceneManager.OpenScene(MainScene);
        var placement =
            Object.FindFirstObjectByType<BuildingPlacementSystem>();

        var options = new List<GameObject>();
        if (placement.buildingOptions != null)
            foreach (var option in placement.buildingOptions)
                if (option != null) options.Add(option);
        string houseName =
            house.GetComponent<BuildingBase>().buildingName;
        int existing = -1;
        for (int i = 0; i < options.Count; i++)
        {
            var bb = options[i].GetComponent<BuildingBase>();
            if (bb != null && bb.buildingName == houseName)
                existing = i;
        }
        if (existing >= 0) options[existing] = house;
        else options.Add(house);
        placement.buildingOptions = options.ToArray();
        EditorUtility.SetDirty(placement);

        int IndexOf(string buildingName)
        {
            for (int i = 0; i < options.Count; i++)
            {
                var bb = options[i].GetComponent<BuildingBase>();
                if (bb != null && bb.buildingName == buildingName)
                    return i;
            }
            return -1;
        }

        // Toolbar: 14 tombol pilihan bangunan dirapikan ulang di
        // celah yang sama (antara kolom sistem kiri dan minimap).
        var canvas = Object.FindFirstObjectByType<Canvas>();
        string[] labels =
        {
            "FARM", "LAB", "GUDANG", "LAUNDRY", "EXPORT", "PACKING",
            "ALPUKAT", "BENSIN", "TEKSTIL", "PISTA", "HELIPAD",
            "COVE", "KRIPTO", "SAFE",
        };
        string[] buildings =
        {
            "Farm", "Lab", "Warehouse", "Laundromat", "Export Dock",
            "Packaging", "Avocado Orchard", "Gas Station",
            "Textile Factory", "Smuggling Airstrip",
            "Logistics Helipad", "Hidden Cove Dock",
            "Crypto & Offshore", "Safe House",
        };
        for (int i = 0; i < labels.Length; i++)
        {
            var t = canvas.transform.Find("TombolPilih" + labels[i]);
            Button button;
            if (t != null)
            {
                button = t.GetComponent<Button>();
            }
            else
            {
                var template =
                    canvas.transform.Find("TombolPilihEXPORT");
                var go = Object.Instantiate(template.gameObject,
                                            canvas.transform);
                go.name = "TombolPilih" + labels[i];
                button = go.GetComponent<Button>();
                button.onClick = new Button.ButtonClickedEvent();
                go.GetComponent<Image>().color =
                    new Color(0.36f, 0.22f, 0.42f); // SAFE ungu
                var text = go.GetComponentInChildren<Text>();
                if (text != null) text.text = labels[i];
                UnityEditor.Events.UnityEventTools
                    .AddIntPersistentListener(button.onClick,
                        placement.SelectBuilding, IndexOf(buildings[i]));
            }
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition =
                new Vector2(30f + (i - (labels.Length - 1) * 0.5f) * 50f,
                            150f);
            rect.sizeDelta = new Vector2(46f, 52f);
            var labelText = button.GetComponentInChildren<Text>();
            if (labelText != null) labelText.fontSize = 8;
            EditorUtility.SetDirty(button.gameObject);
        }

        // Sistem + UI jaringan bawah tanah.
        var underground = Ensure<UndergroundNetworkSystem>(
            "Tahap52Underground");
        underground.Init();
        EditorUtility.SetDirty(underground);
        var undergroundUi = Ensure<UndergroundUI>("Tahap52UndergroundUI");
        undergroundUi.Init(canvas);
        undergroundUi.ClosePanel();
        undergroundUi.Refresh();
        EditorUtility.SetDirty(undergroundUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP52_OK saved=" + saved +
                  " options=" + placement.buildingOptions.Length +
                  " idxSafe=" + IndexOf("Safe House") +
                  " biaya=$" +
                  house.GetComponent<BuildingBase>().buildCost +
                  " sistem=" + (underground != null) +
                  " panel=" + (undergroundUi.PanelRoot != null) +
                  " tombol=" +
                  (undergroundUi.UndergroundButtonRoot != null));
    }

    static T Ensure<T>(string goName) where T : Component
    {
        var existing = Object.FindFirstObjectByType<T>();
        if (existing != null) return existing;
        var stale = GameObject.Find(goName);
        if (stale != null) Object.DestroyImmediate(stale);
        var go = new GameObject(goName);
        var component = go.AddComponent<T>();
        EditorUtility.SetDirty(go);
        return component;
    }

    // ------------------------------------------------------------ rumah
    static GameObject BuildSafeHousePrefab()
    {
        var root = new GameObject("SafeHouse");
        var house = root.AddComponent<SafeHouseBuilding>();
        house.buildingName = "Safe House";
        house.buildCost = SafeHouseCost; // $6.000
        house.heatGeneratedPerTick = 0f; // tampak rumah biasa
        house.footprint = new Vector2(12f, 10f);
        house.labelHeight = 10.5f;
        house.rescueRadius = 65f;
        house.rescuedStockCapacity = 60;

        var vault = root.AddComponent<CashVault>();
        vault.capacity = 8000;
        vault.collectThreshold = 2000;
        vault.bagValue = 500;
        vault.maxVisibleBags = 12;
        vault.bagAnchor = new Vector3(3.9f, 0.15f, 2.9f);

        var col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(12f, 7f, 10f);
        col.center = new Vector3(0f, 3.5f, 0f);
        var obstacle = root.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = new Vector3(12f, 7f, 10f);
        obstacle.center = new Vector3(0f, 3.5f, 0f);
        obstacle.carving = true;
        obstacle.carveOnlyStationary = false;

        var v = Child(root.transform, "ModelVisual", Vector3.zero)
            .transform;
        var stuccoWarm = Mat("StuccoSafeHouse",
            new Color(0.93f, 0.80f, 0.58f), 0f, 0.25f);
        var trim = Mat("TrimSafeHouse",
            new Color(0.42f, 0.20f, 0.12f), 0f, 0.3f);
        var lawn = Mat("RumputSafeHouse",
            new Color(0.30f, 0.55f, 0.24f), 0f, 0.2f);

        // Halaman rumput + jalan masuk beton + pad rumah.
        Box(v, "Halaman", new Vector3(0f, 0.06f, 0f),
            new Vector3(11.8f, 0.12f, 9.8f), lawn);
        Box(v, "JalanMasuk", new Vector3(3.9f, 0.13f, -2.2f),
            new Vector3(3.4f, 0.1f, 5.2f), Concrete);
        Box(v, "JalanSetapak", new Vector3(-1.6f, 0.13f, -3.4f),
            new Vector3(1.4f, 0.1f, 2.8f), Concrete);

        // Badan rumah utama (barat) dua lantai + atap genteng.
        var main = Child(v, "RumahUtama", new Vector3(-1.7f, 0f, 0.7f))
            .transform;
        Box(main, "BadanRumah", new Vector3(0f, 2.6f, 0f),
            new Vector3(6.6f, 5.2f, 6.2f), stuccoWarm);
        Box(main, "Lisplang", new Vector3(0f, 5.32f, 0f),
            new Vector3(7.1f, 0.28f, 6.7f), trim);
        GableRoof(main, "AtapGenteng", new Vector3(0f, 5.45f, 0f),
                  7.3f, 6.9f, 2.1f, Terracotta);
        // Jendela hangat + kusen (tampak dihuni biasa).
        foreach (float wx in new[] { -2.1f, 0.2f, 2.3f })
        {
            Box(main, "JendelaAtas", new Vector3(wx, 4.1f, -3.14f),
                new Vector3(1.15f, 1.25f, 0.12f), WindowWarm);
            Box(main, "KusenAtas", new Vector3(wx, 4.82f, -3.16f),
                new Vector3(1.35f, 0.16f, 0.14f), trim);
        }
        foreach (float wx in new[] { -2.4f, 1.9f })
            Box(main, "JendelaBawah", new Vector3(wx, 1.9f, -3.14f),
                new Vector3(1.3f, 1.5f, 0.12f), WindowTeal);
        // Pintu depan + teras beratap + tiang.
        Box(main, "PintuDepan", new Vector3(-0.1f, 1.25f, -3.16f),
            new Vector3(1.25f, 2.5f, 0.14f), DarkWood);
        Ball(main, "KenopPintu", new Vector3(0.32f, 1.25f, -3.28f),
             Vector3.one * 0.16f, Yellow);
        Box(main, "AtapTeras", new Vector3(-0.1f, 3.05f, -3.95f),
            new Vector3(3.4f, 0.16f, 1.7f), Terracotta,
            new Vector3(-10f, 0f, 0f));
        foreach (float px in new[] { -1.55f, 1.35f })
            Cyl(main, "TiangTeras", new Vector3(px, 1.45f, -4.55f),
                0.11f, 2.9f, White);
        Box(main, "LantaiTeras", new Vector3(-0.1f, 0.18f, -3.95f),
            new Vector3(3.4f, 0.22f, 1.8f), Concrete);
        // Cerobong + parabola + antena radio di atap.
        Box(main, "Cerobong", new Vector3(2.2f, 7.3f, 1.6f),
            new Vector3(0.8f, 1.7f, 0.8f), Adobe);
        Cyl(main, "TiangParabola", new Vector3(-2.4f, 7.5f, -1.4f),
            0.09f, 1.1f, Steel);
        Ball(main, "Parabola", new Vector3(-2.4f, 8.15f, -1.15f),
             new Vector3(1.5f, 1.5f, 0.5f), White);
        Cyl(main, "AntenaRadio", new Vector3(0.6f, 8.2f, 2.2f),
            0.05f, 2.6f, Steel);
        Ball(main, "LampuAntena", new Vector3(0.6f, 9.55f, 2.2f),
             Vector3.one * 0.28f, NeonPink);

        // Garasi (timur): pintu roll + atap datar + tandon air.
        var garage = Child(v, "Garasi", new Vector3(3.9f, 0f, 1.9f))
            .transform;
        Box(garage, "BadanGarasi", new Vector3(0f, 1.7f, 0f),
            new Vector3(3.9f, 3.4f, 5.4f), Adobe);
        Box(garage, "AtapGarasi", new Vector3(0f, 3.55f, 0f),
            new Vector3(4.3f, 0.3f, 5.8f), trim);
        Box(garage, "PintuRoll", new Vector3(0f, 1.35f, -2.74f),
            new Vector3(3.0f, 2.7f, 0.14f), RollDoor);
        Box(garage, "JendelaGarasi", new Vector3(0f, 2.95f, -2.74f),
            new Vector3(2.6f, 0.5f, 0.12f), WindowWarm);
        Cyl(garage, "TandonAir", new Vector3(1.1f, 4.45f, 1.6f),
            0.85f, 1.5f, Black);
        Box(garage, "PanelSurya", new Vector3(-0.9f, 3.85f, -0.9f),
            new Vector3(2.2f, 0.12f, 1.5f),
            Mat("PanelSuryaSafe", new Color(0.10f, 0.22f, 0.42f),
                0.3f, 0.8f),
            new Vector3(-14f, 0f, 0f));

        // Pagar keliling rendah + gerbang + semak + palem.
        foreach (float fx in new[] { -4.5f, -1.5f, 1.5f })
            Box(v, "PagarDepan", new Vector3(fx, 0.55f, -4.85f),
                new Vector3(2.9f, 1.1f, 0.14f), White);
        Box(v, "Gerbang", new Vector3(4.6f, 0.6f, -4.85f),
            new Vector3(2.2f, 1.2f, 0.12f), Steel);
        foreach (float sx in new[] { -5.2f, -3.4f, 0.4f, 5.3f })
            Ball(v, "Semak", new Vector3(sx, 0.55f, -4.25f),
                 new Vector3(1.15f, 0.95f, 1.15f), CropA);
        External(v, "palm", 5.5f, new Vector3(-5.3f, 0f, 3.9f), 15f);
        External(v, "palm", 4.8f, new Vector3(5.4f, 0f, -3.6f), -30f);
        Crates(v, new Vector3(5.0f, 0f, 4.2f), 3);
        Barrels(v, new Vector3(-5.1f, 0f, -1.2f), 2, Turquoise);
        Floodlight(v, new Vector3(-5.5f, 0f, -4.4f), 3.6f);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root,
            "Assets/_Project/Prefabs/SafeHouse.prefab");
        Bounds b = Measure(root);
        Debug.Log("TAHAP52_PREFAB SafeHouse bounds=" +
                  b.size.ToString("F1") + " renderers=" +
                  root.GetComponentsInChildren<Renderer>().Length);
        Object.DestroyImmediate(root);
        return prefab;
    }
}
