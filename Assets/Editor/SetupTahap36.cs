using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Logistics;
using GameTycoon.UI;
using static BuildingKit;

/// <summary>
/// Tahap 36: Penyelundupan Laut, Dermaga Rahasia &amp; Speedboat
/// Malam (idempoten, tidak menjalankan setup tahap lain).
/// - Prefab Hidden Cove Dock (gudang teluk + dermaga kayu
///   menjorok ke laut barat + tangki BBM + peti + lampu),
///   ditambah ke buildingOptions + tombol toolbar COVE
///   (12 tombol dirapikan, listener lama utuh). Hanya sah di
///   garis pantai x &lt;= -350 (ghost merah di darat).
/// - Prefab stylized Smuggling Speedboat (3 motor tempel, radar,
///   lampu navigasi, wake buih, muatan peti) dan Night Cargo
///   Vessel (lambung besar, kontainer, crane, cerobong, radar).
/// - SeaSmugglingSystem + SeaSmugglingUI (tombol LAUT + panel
///   rute) di scene; prefab kapal terpasang ke sistem.
/// Terrain pesisir &amp; pelabuhan lama tidak diubah.
/// Batchmode: -executeMethod SetupTahap36.Run
/// </summary>
public static class SetupTahap36
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 36 Dermaga Rahasia Laut")]
    public static void Run()
    {
        var dock = BuildDockPrefab();
        var speedboat = BuildSpeedboatPrefab();
        var cargoVessel = BuildCargoVesselPrefab();

        EditorSceneManager.OpenScene(MainScene);
        var placement =
            Object.FindFirstObjectByType<BuildingPlacementSystem>();

        var options = new List<GameObject>();
        if (placement.buildingOptions != null)
            foreach (var option in placement.buildingOptions)
                if (option != null) options.Add(option);
        string dockName = dock.GetComponent<BuildingBase>().buildingName;
        int existing = -1;
        for (int i = 0; i < options.Count; i++)
        {
            var bb = options[i].GetComponent<BuildingBase>();
            if (bb != null && bb.buildingName == dockName) existing = i;
        }
        if (existing >= 0) options[existing] = dock;
        else options.Add(dock);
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

        // Toolbar: 12 tombol pilihan bangunan dirapikan ulang di
        // celah yang sama (antara tombol sistem kiri dan minimap).
        var canvas = Object.FindFirstObjectByType<Canvas>();
        string[] labels =
        {
            "FARM", "LAB", "GUDANG", "LAUNDRY", "EXPORT", "PACKING",
            "ALPUKAT", "BENSIN", "TEKSTIL", "PISTA", "HELIPAD",
            "COVE",
        };
        string[] buildings =
        {
            "Farm", "Lab", "Warehouse", "Laundromat", "Export Dock",
            "Packaging", "Avocado Orchard", "Gas Station",
            "Textile Factory", "Smuggling Airstrip",
            "Logistics Helipad", "Hidden Cove Dock",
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
                    new Color(0.05f, 0.40f, 0.55f); // COVE biru laut
                var text = go.GetComponentInChildren<Text>();
                if (text != null) text.text = labels[i];
                UnityEditor.Events.UnityEventTools
                    .AddIntPersistentListener(button.onClick,
                        placement.SelectBuilding, IndexOf(buildings[i]));
            }
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition =
                new Vector2(25f + (i - (labels.Length - 1) * 0.5f) * 62f,
                            150f);
            rect.sizeDelta = new Vector2(56f, 56f);
            var labelText = button.GetComponentInChildren<Text>();
            if (labelText != null) labelText.fontSize = 10;
            EditorUtility.SetDirty(button.gameObject);
        }

        // Kamera boleh pan mengikuti kapal sampai perairan
        // internasional (x=-520), melewati tepi peta barat.
        var iso = Object.FindFirstObjectByType<
            GameTycoon.Camera.MobileIsometricCamera>();
        if (iso != null && iso.panLimit < 560f)
        {
            iso.panLimit = 560f;
            EditorUtility.SetDirty(iso);
        }

        // Sistem + UI rute laut.
        var sea = Ensure<SeaSmugglingSystem>("Tahap36SeaSmuggling");
        sea.speedboatPrefab = speedboat;
        sea.nightCargoVesselPrefab = cargoVessel;
        sea.Init();
        EditorUtility.SetDirty(sea);
        var seaUi = Ensure<SeaSmugglingUI>("Tahap36SeaSmugglingUI");
        seaUi.Init(canvas);
        seaUi.ClosePanel();
        EditorUtility.SetDirty(seaUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP36_OK saved=" + saved +
                  " options=" + placement.buildingOptions.Length +
                  " idxCove=" + IndexOf("Hidden Cove Dock") +
                  " prefabSpeedboat=" + (speedboat != null) +
                  " prefabKargo=" + (cargoVessel != null) +
                  " sistem=" + (sea != null) +
                  " panelLaut=" + (seaUi.PanelRoot != null) +
                  " tombolLaut=" + (seaUi.ToggleRoot != null));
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

    static GameObject SavePrefab(GameObject root, string path,
                                 string tag)
    {
        GameObject prefab =
            PrefabUtility.SaveAsPrefabAsset(root, path);
        Bounds b = Measure(root);
        Debug.Log("TAHAP36_PREFAB " + tag + " bounds=" +
                  b.size.ToString("F1") + " renderers=" +
                  root.GetComponentsInChildren<Renderer>().Length);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ------------------------------------------------------------ dermaga
    static GameObject BuildDockPrefab()
    {
        var root = new GameObject("HiddenCoveDock");
        var dock = root.AddComponent<HiddenCoveDock>();
        dock.buildingName = "Hidden Cove Dock";
        dock.buildCost = 9000;
        dock.heatGeneratedPerTick = 0.03f;
        dock.footprint = new Vector2(16f, 12f);
        dock.labelHeight = 11f;
        dock.berthLocalOffset = new Vector3(-26f, 0f, 0f);
        dock.bufferCapacity = 80;

        var vault = root.AddComponent<CashVault>();
        vault.capacity = 18000;
        vault.collectThreshold = 3000;
        vault.bagAnchor = new Vector3(5.6f, 0f, 3.8f);

        var col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(16f, 6f, 12f);
        col.center = new Vector3(0f, 3f, 0f);
        var obstacle = root.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = new Vector3(16f, 6f, 12f);
        obstacle.center = new Vector3(0f, 3f, 0f);
        obstacle.carving = true;
        obstacle.carveOnlyStationary = false;

        var v = Child(root.transform, "ModelVisual", Vector3.zero)
            .transform;
        var sand = Mat("PasirTeluk", new Color(0.88f, 0.76f, 0.52f),
                       0f, 0.15f);
        Box(v, "PadPasir", new Vector3(0f, 0.07f, 0f),
            new Vector3(15.7f, 0.14f, 11.7f), sand);

        // Gudang teluk di sisi darat (timur) + papan nama.
        var hut = Child(v, "GudangTeluk", new Vector3(3.6f, 0f, 1.8f))
            .transform;
        Box(hut, "BadanGudang", new Vector3(0f, 1.9f, 0f),
            new Vector3(7.4f, 3.8f, 5.6f), Corrugated);
        GableRoof(hut, "AtapGudang", new Vector3(0f, 3.8f, 0f),
                  8f, 6.2f, 1.3f, Terracotta);
        Box(hut, "PintuGudang", new Vector3(-1.6f, 1.5f, -2.86f),
            new Vector3(2.6f, 3f, 0.14f), RollDoor);
        Box(hut, "JendelaGudang", new Vector3(2f, 2.4f, -2.86f),
            new Vector3(1.6f, 1.1f, 0.12f), WindowWarm);
        Sign(hut, "CALETA SECRETA", new Vector3(0f, 4.55f, -2.95f),
             7.2f, Black, new Color(0.55f, 0.95f, 1f), 1f);

        // Dermaga kayu menjorok ke laut barat: dek menurun
        // bertahap, tiang pancang turun ke air, ujung platform
        // labuh di x=-26 (titik berth kapal).
        for (int i = 0; i < 7; i++)
        {
            float x = -6f - i * 3f;
            float y = 0.85f - i * 0.11f;
            Box(v, "DekDermaga", new Vector3(x, y, 0f),
                new Vector3(3.1f, 0.22f, 3.4f),
                i % 2 == 0 ? Wood : DarkWood);
            foreach (float sz in new[] { -1.45f, 1.45f })
                Cyl(v, "TiangDermaga", new Vector3(x, y - 1.3f, sz),
                    0.17f, 2.8f, DarkWood);
        }
        Box(v, "PlatformLabuh", new Vector3(-26f, 0.18f, 0f),
            new Vector3(4.6f, 0.24f, 5.2f), DarkWood);
        foreach (float sz in new[] { -2.3f, 2.3f })
        foreach (float sx in new[] { -27.9f, -24.1f })
            Cyl(v, "TiangLabuh", new Vector3(sx, -0.9f, sz),
                0.2f, 2.6f, DarkWood);
        // Bollard + ban bekas fender di sisi labuh.
        foreach (float sz in new[] { -2.2f, 2.2f })
        {
            Cyl(v, "Bollard", new Vector3(-24.4f, 0.62f, sz),
                0.22f, 0.7f, Black);
            Cyl(v, "BanFender", new Vector3(-28.2f, -0.15f, sz),
                0.55f, 0.32f, Black, new Vector3(0f, 0f, 90f));
        }
        // Lampu dermaga menyala (penanda malam).
        foreach (float lx in new[] { -12f, -20f, -26f })
        {
            Cyl(v, "TiangLampuDermaga", new Vector3(lx, 1.9f, 1.7f),
                0.08f, 3.2f, Steel);
            Ball(v, "LampuDermaga", new Vector3(lx, 3.6f, 1.7f),
                 Vector3.one * 0.42f, LampGlow);
        }

        // Tangki BBM + drum + peti muatan + jaring kamuflase.
        Cyl(v, "TangkiBBM", new Vector3(6.4f, 1f, -3.9f),
            0.95f, 3.4f, Turquoise, new Vector3(0f, 0f, 90f));
        Box(v, "DudukanTangkiKiri", new Vector3(5.5f, 0.32f, -3.9f),
            new Vector3(0.38f, 0.64f, 1.5f), Concrete);
        Box(v, "DudukanTangkiKanan", new Vector3(7.3f, 0.32f, -3.9f),
            new Vector3(0.38f, 0.64f, 1.5f), Concrete);
        Barrels(v, new Vector3(-4.6f, 0.12f, 4.2f), 6, Red);
        Crates(v, new Vector3(-4.2f, 0.12f, -4.4f), 8);
        Crates(v, new Vector3(0.6f, 0.12f, 4.5f), 5);
        foreach (float px in new[] { -5.6f, -1.2f })
            Cyl(v, "TiangKamuflase", new Vector3(px, 1.7f, -4.6f),
                0.09f, 3.4f, DarkWood);
        Box(v, "JaringKamuflase", new Vector3(-3.4f, 3.45f, -4.6f),
            new Vector3(5.2f, 0.08f, 2.6f), ShadeNet,
            new Vector3(4f, 0f, 2f));

        // Batu karang teluk + palem pesisir.
        var rock = Mat("KarangTeluk", new Color(0.45f, 0.43f, 0.40f),
                       0f, 0.2f);
        Ball(v, "Karang1", new Vector3(-9f, -0.4f, -6.5f),
             new Vector3(4.4f, 2.2f, 3.2f), rock);
        Ball(v, "Karang2", new Vector3(-13f, -0.7f, 6.8f),
             new Vector3(5.2f, 2.6f, 3.6f), rock);
        Ball(v, "Karang3", new Vector3(-20f, -1f, -7.5f),
             new Vector3(4f, 2f, 3f), rock);
        External(v, "palm", 7f, new Vector3(6.8f, 0f, 4.6f), 30f);
        External(v, "palm", 6f, new Vector3(-6.2f, 0f, 5.2f), -50f);
        Floodlight(v, new Vector3(7.4f, 0f, -5.2f));
        Floodlight(v, new Vector3(-7.4f, 0f, -5.2f));

        return SavePrefab(root,
            "Assets/_Project/Prefabs/HiddenCoveDock.prefab",
            "HiddenCoveDock");
    }

    // ------------------------------------------------------------ kapal
    static GameObject Wake(Transform parent, Vector3 pos, float scale)
    {
        var foam = Mat("BuihBuritan",
            new Color(0.92f, 0.98f, 1f, 0.55f), 0f, 0.6f);
        var root = Child(parent, "WakeBuih", pos);
        var t = root.transform;
        Box(t, "BuihTengah", new Vector3(0f, 0f, -1.6f),
            new Vector3(1.5f, 0.06f, 3.4f), foam);
        Box(t, "BuihKiri", new Vector3(-1.1f, 0f, -1.8f),
            new Vector3(0.7f, 0.06f, 3.8f), foam,
            new Vector3(0f, 18f, 0f));
        Box(t, "BuihKanan", new Vector3(1.1f, 0f, -1.8f),
            new Vector3(0.7f, 0.06f, 3.8f), foam,
            new Vector3(0f, -18f, 0f));
        root.transform.localScale = Vector3.one * scale;
        root.SetActive(false);
        return root;
    }

    static GameObject CargoCrates(Transform parent, Vector3 pos,
                                  int count, float spread)
    {
        var root = Child(parent, "MuatanPetiLaut", pos);
        var t = root.transform;
        for (int i = 0; i < count; i++)
            Box(t, "PetiLaut",
                new Vector3((i % 3 - 1) * spread,
                            0.45f + (i / 6) * 0.92f,
                            (i / 3 % 2 - 0.5f) * spread * 1.6f),
                new Vector3(0.9f, 0.9f, 0.9f),
                i % 2 == 0 ? Wood : DarkWood,
                new Vector3(0f, (i * 17) % 24 - 12, 0f));
        root.SetActive(false);
        return root;
    }

    static GameObject BuildSpeedboatPrefab()
    {
        var root = new GameObject("SmugglingSpeedboat");
        var vessel = root.AddComponent<SeaVessel>();
        vessel.kind = SeaVesselKind.Speedboat;
        vessel.capacityGoods = 16;
        vessel.cruiseSpeed = 46f;
        vessel.pricePerGood = 430;
        vessel.fuelBase = 120;
        vessel.fuelPerUnit = 0.55f;
        vessel.baseDetection = 0.20f;

        var hull = Mat("SpeedboatTeal", new Color(0.06f, 0.38f, 0.48f),
                       0.2f, 0.6f);
        var stripe = Mat("SpeedboatOranye",
            new Color(0.95f, 0.48f, 0.10f), 0.1f, 0.55f,
            new Color(0.55f, 0.22f, 0.03f));
        var dark = Mat("KapalGelap", new Color(0.13f, 0.14f, 0.16f),
                       0.3f, 0.5f);
        var v = Child(root.transform, "ModelVisual", Vector3.zero)
            .transform;

        // Lambung: badan + haluan meruncing (dua bidang miring) +
        // dek + garis oranye. Haluan ke +Z.
        Box(v, "Lambung", new Vector3(0f, 0.75f, -0.7f),
            new Vector3(2.5f, 1.15f, 6.2f), hull);
        Box(v, "HaluanKiri", new Vector3(-0.62f, 0.82f, 3.1f),
            new Vector3(1.35f, 1.05f, 2.6f), hull,
            new Vector3(0f, 24f, 0f));
        Box(v, "HaluanKanan", new Vector3(0.62f, 0.82f, 3.1f),
            new Vector3(1.35f, 1.05f, 2.6f), hull,
            new Vector3(0f, -24f, 0f));
        Box(v, "Dek", new Vector3(0f, 1.38f, -0.4f),
            new Vector3(2.3f, 0.16f, 7.6f), White);
        Box(v, "GarisKiri", new Vector3(-1.27f, 0.95f, -0.7f),
            new Vector3(0.06f, 0.42f, 5.8f), stripe);
        Box(v, "GarisKanan", new Vector3(1.27f, 0.95f, -0.7f),
            new Vector3(0.06f, 0.42f, 5.8f), stripe);

        // Konsol kemudi + kaca depan + jok + lengkung radar.
        Box(v, "Konsol", new Vector3(0f, 1.95f, 0.9f),
            new Vector3(1.7f, 1.05f, 0.9f), dark);
        Box(v, "KacaDepan", new Vector3(0f, 2.62f, 1.25f),
            new Vector3(1.8f, 0.85f, 0.1f), WindowTeal,
            new Vector3(-18f, 0f, 0f));
        Box(v, "Jok", new Vector3(0f, 1.75f, -0.15f),
            new Vector3(1.8f, 0.55f, 0.7f), Red);
        foreach (float sx in new[] { -1f, 1f })
            Cyl(v, "TiangRadar", new Vector3(sx, 2.6f, -0.7f),
                0.07f, 2.3f, Steel, new Vector3(0f, 0f, sx * 8f));
        Box(v, "PalangRadar", new Vector3(0f, 3.78f, -0.7f),
            new Vector3(2.2f, 0.14f, 0.3f), dark);
        var radar = Child(v, "RadarPutar", new Vector3(0f, 3.95f, -0.7f))
            .transform;
        Box(radar, "BilahRadar", Vector3.zero,
            new Vector3(1.5f, 0.1f, 0.28f), White);
        var beacon = Ball(v, "BeaconKapal", new Vector3(0f, 4.2f, -0.7f),
            Vector3.one * 0.36f,
            Mat("BeaconMerah", new Color(1f, 0.2f, 0.15f), 0f, 0.5f,
                new Color(2.4f, 0.3f, 0.2f)));

        // Tiga motor tempel di buritan (ciri speedboat penyelundup).
        foreach (float sx in new[] { -0.8f, 0f, 0.8f })
        {
            Box(v, "MotorTempel", new Vector3(sx, 1.35f, -4.05f),
                new Vector3(0.55f, 1.15f, 0.7f), dark);
            Box(v, "SiripMotor", new Vector3(sx, 0.35f, -4.15f),
                new Vector3(0.14f, 0.9f, 0.55f), Steel);
        }
        // Drum BBM cadangan + lampu navigasi merah/hijau.
        Barrels(v, new Vector3(-0.75f, 1.45f, -2.6f), 2, Turquoise);
        var navRed = Ball(v, "LampuNavMerah",
            new Vector3(-1.15f, 1.75f, 2.2f), Vector3.one * 0.3f,
            Mat("LampuNavMerah", new Color(1f, 0.15f, 0.1f), 0f, 0.5f,
                new Color(2.2f, 0.25f, 0.15f)));
        var navGreen = Ball(v, "LampuNavHijau",
            new Vector3(1.15f, 1.75f, 2.2f), Vector3.one * 0.3f,
            Mat("LampuNavHijau", new Color(0.15f, 1f, 0.35f), 0f, 0.5f,
                new Color(0.25f, 2.2f, 0.5f)));

        vessel.radar = radar;
        vessel.beacon = beacon.transform;
        vessel.navLights = new[] { navRed.transform, navGreen.transform };
        vessel.goodsVisual = CargoCrates(root.transform,
            new Vector3(0f, 1.45f, -1.7f), 6, 0.95f);
        vessel.wake = Wake(root.transform,
            new Vector3(0f, 0.12f, -4.3f), 1f).transform;
        return SavePrefab(root,
            "Assets/_Project/Prefabs/SmugglingSpeedboat.prefab",
            "SmugglingSpeedboat");
    }

    static GameObject BuildCargoVesselPrefab()
    {
        var root = new GameObject("NightCargoVessel");
        var vessel = root.AddComponent<SeaVessel>();
        vessel.kind = SeaVesselKind.NightCargoVessel;
        vessel.capacityGoods = 40;
        vessel.cruiseSpeed = 27f;
        vessel.pricePerGood = 390;
        vessel.fuelBase = 260;
        vessel.fuelPerUnit = 1.1f;
        vessel.baseDetection = 0.30f;

        var hull = Mat("KargoMalam", new Color(0.16f, 0.20f, 0.26f),
                       0.35f, 0.45f);
        var rust = Mat("KargoKarat", new Color(0.55f, 0.28f, 0.16f),
                       0.2f, 0.4f);
        var dark = Mat("KapalGelap", new Color(0.13f, 0.14f, 0.16f),
                       0.3f, 0.5f);
        var v = Child(root.transform, "ModelVisual", Vector3.zero)
            .transform;

        // Lambung besar + haluan + dek. Haluan ke +Z.
        Box(v, "Lambung", new Vector3(0f, 1.5f, -1f),
            new Vector3(5.2f, 2.6f, 13f), hull);
        Box(v, "GarisAir", new Vector3(0f, 0.55f, -1f),
            new Vector3(5.3f, 0.7f, 13.1f), rust);
        Box(v, "HaluanKiri", new Vector3(-1.3f, 1.6f, 6.6f),
            new Vector3(2.9f, 2.5f, 3.6f), hull,
            new Vector3(0f, 26f, 0f));
        Box(v, "HaluanKanan", new Vector3(1.3f, 1.6f, 6.6f),
            new Vector3(2.9f, 2.5f, 3.6f), hull,
            new Vector3(0f, -26f, 0f));
        Box(v, "Dek", new Vector3(0f, 2.88f, -0.6f),
            new Vector3(4.9f, 0.18f, 14.6f), dark);

        // Kontainer bertumpuk di dek tengah (muatan samaran).
        Color[] containerColors =
        {
            new Color(0.65f, 0.25f, 0.18f), new Color(0.15f, 0.45f, 0.55f),
            new Color(0.25f, 0.55f, 0.30f), new Color(0.80f, 0.55f, 0.15f),
        };
        for (int i = 0; i < 6; i++)
        {
            var cm = Mat("KontainerLaut" + i, containerColors[i % 4],
                         0.3f, 0.45f);
            Box(v, "Kontainer",
                new Vector3(i % 2 == 0 ? -1.25f : 1.25f,
                            3.95f + (i / 4) * 2.05f,
                            2.6f - (i / 2 % 2) * 4.6f),
                new Vector3(2.3f, 2f, 4.2f), cm);
        }

        // Anjungan buritan + jendela menyala + cerobong + radar.
        var bridge = Child(v, "Anjungan", new Vector3(0f, 0f, -6.2f))
            .transform;
        Box(bridge, "BadanAnjungan", new Vector3(0f, 4.6f, 0f),
            new Vector3(4.4f, 3.6f, 3.2f), White);
        Box(bridge, "JendelaAnjungan", new Vector3(0f, 5.7f, 1.66f),
            new Vector3(3.8f, 1f, 0.12f), WindowWarm);
        Box(bridge, "AtapAnjungan", new Vector3(0f, 6.55f, 0f),
            new Vector3(4.8f, 0.3f, 3.6f), dark);
        Cyl(bridge, "Cerobong", new Vector3(0f, 7.6f, -0.9f),
            0.55f, 2.2f, rust);
        Cyl(bridge, "TiangRadar", new Vector3(0f, 7.3f, 0.9f),
            0.09f, 1.6f, Steel);
        var radar = Child(bridge, "RadarPutar",
                          new Vector3(0f, 8.2f, 0.9f)).transform;
        Box(radar, "BilahRadar", Vector3.zero,
            new Vector3(2.4f, 0.12f, 0.4f), White);
        var beacon = Ball(bridge, "BeaconKapal",
            new Vector3(0f, 8.85f, -0.9f), Vector3.one * 0.36f,
            Mat("BeaconMerah", new Color(1f, 0.2f, 0.15f), 0f, 0.5f,
                new Color(2.4f, 0.3f, 0.2f)));

        // Crane dek + tiang haluan + lampu navigasi.
        Cyl(v, "TiangCrane", new Vector3(0f, 5.2f, 4.9f),
            0.22f, 4.6f, Yellow);
        Box(v, "LenganCrane", new Vector3(0f, 7.3f, 3.4f),
            new Vector3(0.3f, 0.3f, 4.4f), Yellow,
            new Vector3(16f, 0f, 0f));
        Cyl(v, "KabelCrane", new Vector3(0f, 5.9f, 1.6f),
            0.045f, 3f, Black);
        Cyl(v, "TiangHaluan", new Vector3(0f, 5f, 7.6f),
            0.1f, 4.4f, Steel);
        Ball(v, "LampuHaluan", new Vector3(0f, 7.3f, 7.6f),
             Vector3.one * 0.34f, LampGlow);
        var navRed = Ball(v, "LampuNavMerah",
            new Vector3(-2.5f, 3.4f, 5.4f), Vector3.one * 0.3f,
            Mat("LampuNavMerah", new Color(1f, 0.15f, 0.1f), 0f, 0.5f,
                new Color(2.2f, 0.25f, 0.15f)));
        var navGreen = Ball(v, "LampuNavHijau",
            new Vector3(2.5f, 3.4f, 5.4f), Vector3.one * 0.3f,
            Mat("LampuNavHijau", new Color(0.15f, 1f, 0.35f), 0f, 0.5f,
                new Color(0.25f, 2.2f, 0.5f)));

        vessel.radar = radar;
        vessel.beacon = beacon.transform;
        vessel.navLights = new[] { navRed.transform, navGreen.transform };
        vessel.goodsVisual = CargoCrates(root.transform,
            new Vector3(0f, 2.95f, -3.4f), 9, 1.05f);
        vessel.wake = Wake(root.transform,
            new Vector3(0f, 0.12f, -8.2f), 1.7f).transform;
        return SavePrefab(root,
            "Assets/_Project/Prefabs/NightCargoVessel.prefab",
            "NightCargoVessel");
    }
}
