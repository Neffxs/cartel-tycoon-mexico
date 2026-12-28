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
/// Tahap 24: Bandara Rahasia, Helipad Logistik &amp; Pengiriman
/// Udara (idempoten, tidak menjalankan setup tahap lain).
/// - Prefab Smuggling Airstrip (runway + hangar + menara + apron)
///   dan Logistics Helipad (pad lingkaran H + kantor + tangki BBM),
///   ditambah ke buildingOptions + tombol toolbar BANDARA/HELIPAD
///   (11 tombol dirapikan, listener lama utuh).
/// - Prefab stylized Cargo Plane (baling-baling kembar berputar,
///   muatan peti/tas uang) dan Transport Helicopter (rotor utama +
///   ekor berputar, muatan gantung).
/// - AirLogisticsSystem + AirLogisticsUI (tombol UDARA + panel
///   rute) di scene; prefab pesawat terpasang ke sistem.
/// Batchmode: -executeMethod SetupTahap24.Run
/// </summary>
public static class SetupTahap24
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 24 Bandara & Helipad")]
    public static void Run()
    {
        var airstrip = BuildAirstripPrefab();
        var helipad = BuildHelipadPrefab();
        var plane = BuildCargoPlanePrefab();
        var heli = BuildHelicopterPrefab();

        EditorSceneManager.OpenScene(MainScene);
        var placement =
            Object.FindFirstObjectByType<BuildingPlacementSystem>();

        var options = new List<GameObject>();
        if (placement.buildingOptions != null)
            foreach (var option in placement.buildingOptions)
                if (option != null) options.Add(option);
        foreach (var prefab in new[] { airstrip, helipad })
        {
            string name = prefab.GetComponent<BuildingBase>().buildingName;
            int existing = -1;
            for (int i = 0; i < options.Count; i++)
            {
                var bb = options[i].GetComponent<BuildingBase>();
                if (bb != null && bb.buildingName == name) existing = i;
            }
            if (existing >= 0) options[existing] = prefab;
            else options.Add(prefab);
        }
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

        // Toolbar: 11 tombol pilihan bangunan dirapikan ulang di
        // celah yang sama (antara tombol sistem kiri dan minimap).
        var canvas = Object.FindFirstObjectByType<Canvas>();
        // Nama tombol lama BANDARA (tidak muat) diganti PISTA.
        var oldBandara = canvas.transform.Find("TombolPilihBANDARA");
        if (oldBandara != null &&
            canvas.transform.Find("TombolPilihPISTA") == null)
        {
            oldBandara.name = "TombolPilihPISTA";
            var oldText = oldBandara.GetComponentInChildren<Text>();
            if (oldText != null) oldText.text = "PISTA";
        }
        string[] labels =
        {
            "FARM", "LAB", "GUDANG", "LAUNDRY", "EXPORT", "PACKING",
            "ALPUKAT", "BENSIN", "TEKSTIL", "PISTA", "HELIPAD",
        };
        string[] buildings =
        {
            "Farm", "Lab", "Warehouse", "Laundromat", "Export Dock",
            "Packaging", "Avocado Orchard", "Gas Station",
            "Textile Factory", "Smuggling Airstrip",
            "Logistics Helipad",
        };
        Color[] newColors =
        {
            new Color(0.08f, 0.42f, 0.50f), // PISTA teal
            new Color(0.16f, 0.52f, 0.72f), // HELIPAD biru langit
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
                go.GetComponent<Image>().color = newColors[i - 9];
                var text = go.GetComponentInChildren<Text>();
                if (text != null) text.text = labels[i];
                UnityEditor.Events.UnityEventTools
                    .AddIntPersistentListener(button.onClick,
                        placement.SelectBuilding, IndexOf(buildings[i]));
            }
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition =
                new Vector2(25f + (i - (labels.Length - 1) * 0.5f) * 66f,
                            150f);
            rect.sizeDelta = new Vector2(60f, 56f);
            var labelText = button.GetComponentInChildren<Text>();
            if (labelText != null) labelText.fontSize = 11;
            EditorUtility.SetDirty(button.gameObject);
        }

        // Sistem + UI rute udara.
        var air = Ensure<AirLogisticsSystem>("Tahap24AirLogistics");
        air.cargoPlanePrefab = plane;
        air.transportHelicopterPrefab = heli;
        air.Init();
        EditorUtility.SetDirty(air);
        var airUi = Ensure<AirLogisticsUI>("Tahap24AirLogisticsUI");
        airUi.Init(canvas);
        airUi.ClosePanel();
        EditorUtility.SetDirty(airUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP24_OK saved=" + saved +
                  " options=" + placement.buildingOptions.Length +
                  " idxBandara=" + IndexOf("Smuggling Airstrip") +
                  " idxHelipad=" + IndexOf("Logistics Helipad") +
                  " prefabPesawat=" + (plane != null) +
                  " prefabHeli=" + (heli != null) +
                  " sistem=" + (air != null) +
                  " panelUdara=" + (airUi.PanelRoot != null) +
                  " tombolUdara=" + (airUi.ToggleRoot != null));
    }

    static T Ensure<T>(string goName) where T : Component
    {
        var existing = Object.FindFirstObjectByType<T>();
        if (existing != null) return existing;
        // Bersihkan objek lama bernama sama yang komponennya hilang
        // (mis. sisa percobaan setup sebelumnya).
        var stale = GameObject.Find(goName);
        if (stale != null) Object.DestroyImmediate(stale);
        var go = new GameObject(goName);
        var component = go.AddComponent<T>();
        EditorUtility.SetDirty(go);
        return component;
    }

    // ------------------------------------------------------------ dasar
    static AirBaseBuilding MakeBaseRoot(
        string goName, string buildingName, AirBaseKind kind,
        int cost, float heat, Vector2 footprint, float labelHeight,
        Vector3 padOffset, float parkedYaw, int vaultCapacity)
    {
        var root = new GameObject(goName);
        var air = root.AddComponent<AirBaseBuilding>();
        air.buildingName = buildingName;
        air.airKind = kind;
        air.buildCost = cost;
        air.heatGeneratedPerTick = heat;
        air.footprint = footprint;
        air.labelHeight = labelHeight;
        air.padLocalOffset = padOffset;
        air.parkedYaw = parkedYaw;
        air.bufferCapacity = 60;

        var vault = root.AddComponent<CashVault>();
        vault.capacity = vaultCapacity;
        vault.collectThreshold = vaultCapacity;
        vault.bagAnchor = new Vector3(-footprint.x * 0.5f + 2.2f, 0f,
                                      footprint.y * 0.5f - 2f);

        var col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(footprint.x, 6f, footprint.y);
        col.center = new Vector3(0f, 3f, 0f);
        var obstacle = root.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = new Vector3(footprint.x, 6f, footprint.y);
        obstacle.center = new Vector3(0f, 3f, 0f);
        obstacle.carving = true;
        obstacle.carveOnlyStationary = false;
        return air;
    }

    static GameObject SavePrefab(GameObject root, string path,
                                 string tag)
    {
        GameObject prefab =
            PrefabUtility.SaveAsPrefabAsset(root, path);
        Bounds b = Measure(root);
        Debug.Log("TAHAP24_PREFAB " + tag + " bounds=" +
                  b.size.ToString("F1") + " renderers=" +
                  root.GetComponentsInChildren<Renderer>().Length);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static void Windsock(Transform v, Vector3 pos)
    {
        Cyl(v, "TiangWindsock", pos + new Vector3(0f, 2.6f, 0f),
            0.09f, 5.2f, Steel);
        var orange = Mat("WindsockOranye", new Color(0.95f, 0.45f, 0.10f),
                         0f, 0.5f);
        Cyl(v, "Windsock1", pos + new Vector3(0.75f, 5.05f, 0f),
            0.34f, 1.5f, orange, new Vector3(0f, 0f, 96f));
        Cyl(v, "Windsock2", pos + new Vector3(1.95f, 4.9f, 0f),
            0.24f, 1.1f, White, new Vector3(0f, 0f, 100f));
        Cyl(v, "Windsock3", pos + new Vector3(2.85f, 4.72f, 0f),
            0.15f, 0.9f, orange, new Vector3(0f, 0f, 104f));
    }

    static void EdgeLights(Transform v, Vector3[] positions)
    {
        var glow = Mat("LampuLandasan", new Color(1f, 0.85f, 0.4f),
                       0f, 0.5f, new Color(2.2f, 1.5f, 0.5f));
        foreach (var p in positions)
        {
            Cyl(v, "TiangLampuLandasan", p + new Vector3(0f, 0.22f, 0f),
                0.07f, 0.44f, Black);
            Ball(v, "LampuLandasan", p + new Vector3(0f, 0.55f, 0f),
                 Vector3.one * 0.34f, glow);
        }
    }

    // ------------------------------------------------------------ bandara
    static GameObject BuildAirstripPrefab()
    {
        var air = MakeBaseRoot("SmugglingAirstrip",
            "Smuggling Airstrip", AirBaseKind.Airstrip,
            8000, 0.04f, new Vector2(20f, 14f), 12.5f,
            new Vector3(3f, 0f, -3f), 90f, 12000);
        var v = Child(air.transform, "ModelVisual", Vector3.zero)
            .transform;
        Box(v, "PadTanah", new Vector3(0f, 0.07f, 0f),
            new Vector3(19.7f, 0.14f, 13.7f), DirtPad);

        // Runway aspal sepanjang X di belakang + marka tengah +
        // ambang + lampu tepi.
        Box(v, "Runway", new Vector3(0f, 0.16f, 4.2f),
            new Vector3(19.4f, 0.18f, 3.6f), Asphalt);
        for (float x = -8.4f; x <= 8.4f; x += 2.8f)
            Box(v, "MarkaRunway", new Vector3(x, 0.28f, 4.2f),
                new Vector3(1.5f, 0.05f, 0.32f), White);
        foreach (float sx in new[] { -9.2f, 9.2f })
        for (int i = -1; i <= 1; i++)
            Box(v, "AmbangRunway",
                new Vector3(sx, 0.28f, 4.2f + i * 1.1f),
                new Vector3(0.7f, 0.05f, 0.55f), Yellow);
        var lights = new List<Vector3>();
        for (float x = -9f; x <= 9f; x += 3f)
        {
            lights.Add(new Vector3(x, 0f, 2.15f));
            lights.Add(new Vector3(x, 0f, 6.25f));
        }
        EdgeLights(v, lights.ToArray());

        // Apron beton tempat pesawat parkir (pad 3,-3).
        Box(v, "Apron", new Vector3(3f, 0.15f, -3f),
            new Vector3(11f, 0.16f, 7.4f), Concrete);
        Box(v, "GarisApron", new Vector3(3f, 0.26f, -6.55f),
            new Vector3(11f, 0.05f, 0.3f), Yellow);

        // Hangar seng di kiri depan + mulut gelap + papan nama.
        var hangar = Child(v, "Hangar", new Vector3(-6.6f, 0f, -3.2f))
            .transform;
        Box(hangar, "BadanHangar", new Vector3(0f, 2.1f, 0f),
            new Vector3(6f, 4.2f, 5f), Corrugated);
        GableRoof(hangar, "AtapHangar", new Vector3(0f, 4.2f, 0f),
                  6.6f, 5.6f, 1.4f, Terracotta);
        Box(hangar, "MulutHangar", new Vector3(0f, 1.7f, -2.56f),
            new Vector3(4.6f, 3.4f, 0.14f), Black);
        Sign(hangar, "PISTA SECRETA", new Vector3(0f, 4.85f, -2.7f),
             6.2f, Black, new Color(1f, 0.85f, 0.4f), 1f);

        // Menara kontrol kecil di ujung kiri runway.
        var tower = Child(v, "MenaraKontrol",
                          new Vector3(-8.7f, 0f, 0.6f)).transform;
        Box(tower, "BadanMenara", new Vector3(0f, 2.6f, 0f),
            new Vector3(1.9f, 5.2f, 1.9f), Stucco);
        Box(tower, "KabinMenara", new Vector3(0f, 5.9f, 0f),
            new Vector3(2.5f, 1.5f, 2.5f), WindowTeal);
        Box(tower, "AtapMenara", new Vector3(0f, 6.85f, 0f),
            new Vector3(2.9f, 0.35f, 2.9f), Red);
        Cyl(tower, "AntenaMenara", new Vector3(0.8f, 7.9f, 0.8f),
            0.05f, 1.9f, Steel);
        Ball(tower, "BeaconMenara", new Vector3(0.8f, 8.9f, 0.8f),
             Vector3.one * 0.3f,
             Mat("BeaconMerah", new Color(1f, 0.2f, 0.15f), 0f, 0.5f,
                 new Color(2.4f, 0.3f, 0.2f)));

        // Tangki BBM horizontal + drum + peti muatan.
        Cyl(v, "TangkiBBM", new Vector3(-8.2f, 1.05f, -6f),
            1f, 3.6f, Red, new Vector3(0f, 0f, 90f));
        Box(v, "DudukanTangkiKiri", new Vector3(-9.2f, 0.35f, -6f),
            new Vector3(0.4f, 0.7f, 1.6f), Concrete);
        Box(v, "DudukanTangkiKanan", new Vector3(-7.2f, 0.35f, -6f),
            new Vector3(0.4f, 0.7f, 1.6f), Concrete);
        Barrels(v, new Vector3(-3.4f, 0.12f, -6.1f), 6, Red);
        Crates(v, new Vector3(7.6f, 0.2f, -6.2f), 6);
        Windsock(v, new Vector3(8.9f, 0f, 0.8f));
        Floodlight(v, new Vector3(-9.4f, 0f, -6.4f));
        Floodlight(v, new Vector3(9.4f, 0f, -6.4f));
        return SavePrefab(air.gameObject,
            "Assets/_Project/Prefabs/SmugglingAirstrip.prefab",
            "SmugglingAirstrip");
    }

    // ------------------------------------------------------------ helipad
    static GameObject BuildHelipadPrefab()
    {
        var air = MakeBaseRoot("LogisticsHelipad",
            "Logistics Helipad", AirBaseKind.Helipad,
            5000, 0.025f, new Vector2(12f, 10f), 10.5f,
            new Vector3(0.8f, 0f, -0.6f), 180f, 6000);
        var v = Child(air.transform, "ModelVisual", Vector3.zero)
            .transform;
        Box(v, "PadBeton", new Vector3(0f, 0.07f, 0f),
            new Vector3(11.7f, 0.14f, 9.7f), Concrete);

        // Pad lingkaran: cincin kuning + permukaan gelap + huruf H.
        Cyl(v, "CincinPad", new Vector3(0.8f, 0.17f, -0.6f),
            4.45f, 0.1f, Yellow);
        Cyl(v, "PermukaanPad", new Vector3(0.8f, 0.2f, -0.6f),
            4.15f, 0.1f, Asphalt);
        Box(v, "HurufHKiri", new Vector3(-0.1f, 0.28f, -0.6f),
            new Vector3(0.55f, 0.06f, 2.6f), White);
        Box(v, "HurufHKanan", new Vector3(1.7f, 0.28f, -0.6f),
            new Vector3(0.55f, 0.06f, 2.6f), White);
        Box(v, "HurufHTengah", new Vector3(0.8f, 0.28f, -0.6f),
            new Vector3(1.8f, 0.06f, 0.55f), White);
        var lights = new List<Vector3>();
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 0.25f;
            lights.Add(new Vector3(0.8f + Mathf.Cos(a) * 4.7f, 0f,
                                   -0.6f + Mathf.Sin(a) * 4.7f));
        }
        EdgeLights(v, lights.ToArray());

        // Kantor logistik kecil di belakang kiri + papan nama.
        var office = Child(v, "KantorHelipad",
                           new Vector3(-3.9f, 0f, 3.4f)).transform;
        Box(office, "BadanKantor", new Vector3(0f, 1.6f, 0f),
            new Vector3(4.2f, 3.2f, 3f), Stucco);
        GableRoof(office, "AtapKantor", new Vector3(0f, 3.2f, 0f),
                  4.7f, 3.5f, 1f, Terracotta);
        Box(office, "JendelaKantor", new Vector3(-0.9f, 1.8f, -1.56f),
            new Vector3(1.5f, 1.1f, 0.12f), WindowWarm);
        Box(office, "PintuKantor", new Vector3(1.1f, 1.15f, -1.56f),
            new Vector3(1f, 2.3f, 0.12f), DarkWood);
        Sign(office, "HELIPUERTO", new Vector3(0f, 3.85f, -1.7f),
             4.4f, Turquoise, Color.white, 0.85f);

        // Tangki BBM + drum + peti + windsock.
        Cyl(v, "TangkiBBM", new Vector3(4.3f, 0.9f, 3.9f),
            0.85f, 3f, Yellow, new Vector3(0f, 0f, 90f));
        Box(v, "DudukanTangkiKiri", new Vector3(3.5f, 0.3f, 3.9f),
            new Vector3(0.35f, 0.6f, 1.4f), Concrete);
        Box(v, "DudukanTangkiKanan", new Vector3(5.1f, 0.3f, 3.9f),
            new Vector3(0.35f, 0.6f, 1.4f), Concrete);
        Barrels(v, new Vector3(-5.2f, 0.12f, -3.9f), 4, Turquoise);
        Crates(v, new Vector3(4.2f, 0.12f, -4.1f), 5);
        Windsock(v, new Vector3(-5.3f, 0f, 0.9f));
        Floodlight(v, new Vector3(5.5f, 0f, -4.4f));
        return SavePrefab(air.gameObject,
            "Assets/_Project/Prefabs/LogisticsHelipad.prefab",
            "LogisticsHelipad");
    }

    // ------------------------------------------------------------ pesawat
    static GameObject BuildCargoPlanePrefab()
    {
        var root = new GameObject("CargoPlane");
        var aircraft = root.AddComponent<Aircraft>();
        aircraft.kind = AirBaseKind.Airstrip;
        aircraft.capacityGoods = 12;
        aircraft.capacityCash = 6000;
        aircraft.cruiseSpeed = 58f;
        aircraft.cruiseAltitude = 27f;
        aircraft.fuelBase = 140;
        aircraft.fuelPerUnit = 1.4f;

        var cream = Mat("PesawatKrem", new Color(0.88f, 0.82f, 0.68f),
                        0.15f, 0.5f);
        var stripe = Mat("PesawatOranye", new Color(0.92f, 0.45f, 0.10f),
                         0.1f, 0.5f);
        var dark = Mat("PesawatGelap", new Color(0.16f, 0.17f, 0.19f),
                       0.3f, 0.5f);
        var v = Child(root.transform, "ModelVisual", Vector3.zero)
            .transform;

        // Badan: silinder sepanjang Z (hidung +Z) + hidung bulat +
        // kokpit kaca + ekor meruncing.
        Cyl(v, "BadanPesawat", new Vector3(0f, 1.7f, -0.2f),
            1.05f, 6.4f, cream, new Vector3(90f, 0f, 0f));
        Ball(v, "HidungPesawat", new Vector3(0f, 1.7f, 3f),
             new Vector3(2.05f, 2.05f, 1.9f), cream);
        Ball(v, "KokpitPesawat", new Vector3(0f, 2.35f, 2.45f),
             new Vector3(1.55f, 1.05f, 1.5f), WindowTeal);
        Cyl(v, "EkorPesawat", new Vector3(0f, 2.05f, -4.15f),
            0.52f, 2.3f, cream, new Vector3(102f, 0f, 0f));
        Box(v, "GarisBadanKiri", new Vector3(-1.06f, 1.55f, -0.2f),
            new Vector3(0.06f, 0.5f, 5.6f), stripe);
        Box(v, "GarisBadanKanan", new Vector3(1.06f, 1.55f, -0.2f),
            new Vector3(0.06f, 0.5f, 5.6f), stripe);
        for (int i = 0; i < 4; i++)
        {
            Box(v, "JendelaKiri",
                new Vector3(-1.07f, 2.05f, 1.2f - i * 1.05f),
                new Vector3(0.05f, 0.42f, 0.55f), WindowTeal);
            Box(v, "JendelaKanan",
                new Vector3(1.07f, 2.05f, 1.2f - i * 1.05f),
                new Vector3(0.05f, 0.42f, 0.55f), WindowTeal);
        }
        // Pintu kargo belakang terbuka (gelap).
        Box(v, "PintuKargo", new Vector3(0f, 1.75f, -3.42f),
            new Vector3(1.5f, 1.6f, 0.12f), dark);

        // Sayap tinggi dua belah sedikit dihedral + ujung oranye.
        Box(v, "SayapKiri", new Vector3(-2.35f, 2.72f, 0.35f),
            new Vector3(4.7f, 0.2f, 1.85f), cream,
            new Vector3(0f, 0f, 5f));
        Box(v, "SayapKanan", new Vector3(2.35f, 2.72f, 0.35f),
            new Vector3(4.7f, 0.2f, 1.85f), cream,
            new Vector3(0f, 0f, -5f));
        Box(v, "UjungSayapKiri", new Vector3(-4.62f, 2.93f, 0.35f),
            new Vector3(0.5f, 0.24f, 1.85f), stripe,
            new Vector3(0f, 0f, 5f));
        Box(v, "UjungSayapKanan", new Vector3(4.62f, 2.93f, 0.35f),
            new Vector3(0.5f, 0.24f, 1.85f), stripe,
            new Vector3(0f, 0f, -5f));

        // Mesin kembar + baling-baling berputar (pivot spinner).
        var spinners = new List<Transform>();
        foreach (float sx in new[] { -2.45f, 2.45f })
        {
            Cyl(v, "MesinPesawat", new Vector3(sx, 2.25f, 0.75f),
                0.46f, 1.9f, stripe, new Vector3(90f, 0f, 0f));
            var pivot = Child(v, "BalingBaling",
                              new Vector3(sx, 2.25f, 1.78f)).transform;
            for (int b = 0; b < 3; b++)
                Box(pivot, "BilahBaling", Vector3.zero,
                    new Vector3(0.2f, 2.5f, 0.07f), dark,
                    new Vector3(0f, 0f, b * 60f));
            Ball(pivot, "Spinner", new Vector3(0f, 0f, 0.14f),
                 Vector3.one * 0.42f, Yellow);
            spinners.Add(pivot);
        }

        // Ekor: sirip tegak oranye + stabilizer mendatar.
        Box(v, "SiripEkor", new Vector3(0f, 3.35f, -4.7f),
            new Vector3(0.2f, 2.1f, 1.5f), stripe,
            new Vector3(-12f, 0f, 0f));
        Box(v, "StabilizerEkor", new Vector3(0f, 2.5f, -4.85f),
            new Vector3(3.6f, 0.18f, 1.15f), cream);

        // Roda pendaratan: hidung + dua utama.
        Cyl(v, "KakiRodaHidung", new Vector3(0f, 0.55f, 2.6f),
            0.09f, 1.1f, Steel);
        Cyl(v, "RodaHidung", new Vector3(0f, 0.34f, 2.6f),
            0.34f, 0.26f, Black, new Vector3(0f, 0f, 90f));
        foreach (float sx in new[] { -1.15f, 1.15f })
        {
            Cyl(v, "KakiRodaUtama", new Vector3(sx, 0.6f, -0.1f),
                0.1f, 1.2f, Steel);
            Cyl(v, "RodaUtama", new Vector3(sx, 0.42f, -0.1f),
                0.42f, 0.3f, Black, new Vector3(0f, 0f, 90f));
        }

        // Beacon merah di atas badan.
        var beacon = Ball(v, "BeaconPesawat",
                          new Vector3(0f, 2.95f, -1.6f),
                          Vector3.one * 0.34f,
                          Mat("BeaconMerah", new Color(1f, 0.2f, 0.15f),
                              0f, 0.5f, new Color(2.4f, 0.3f, 0.2f)));

        aircraft.spinners = spinners.ToArray();
        aircraft.spinAxes = new[] { Vector3.forward, Vector3.forward };
        aircraft.spinSpeeds = new[] { 1440f, -1440f };
        aircraft.beacon = beacon.transform;
        aircraft.goodsVisual = BuildCargoVisual(root.transform, false);
        aircraft.cashVisual = BuildCargoVisual(root.transform, true);
        return SavePrefab(root,
            "Assets/_Project/Prefabs/CargoPlane.prefab", "CargoPlane");
    }

    // ------------------------------------------------------------ helikopter
    static GameObject BuildHelicopterPrefab()
    {
        var root = new GameObject("TransportHelicopter");
        var aircraft = root.AddComponent<Aircraft>();
        aircraft.kind = AirBaseKind.Helipad;
        aircraft.capacityGoods = 6;
        aircraft.capacityCash = 3000;
        aircraft.cruiseSpeed = 36f;
        aircraft.cruiseAltitude = 19f;
        aircraft.fuelBase = 80;
        aircraft.fuelPerUnit = 0.9f;

        var olive = Mat("HeliOlive", new Color(0.32f, 0.44f, 0.28f),
                        0.15f, 0.45f);
        var stripe = Mat("HeliKuning", new Color(0.95f, 0.72f, 0.12f),
                         0.1f, 0.5f);
        var dark = Mat("PesawatGelap", new Color(0.16f, 0.17f, 0.19f),
                       0.3f, 0.5f);
        var v = Child(root.transform, "ModelVisual", Vector3.zero)
            .transform;

        // Kabin bulat + kaca kokpit depan + pintu geser samping.
        Ball(v, "KabinHeli", new Vector3(0f, 1.85f, 0.55f),
             new Vector3(2.7f, 2.35f, 4.3f), olive);
        Ball(v, "KokpitHeli", new Vector3(0f, 2.05f, 2.15f),
             new Vector3(2.15f, 1.7f, 1.7f), WindowTeal);
        Box(v, "GarisHeliKiri", new Vector3(-1.34f, 1.55f, 0.4f),
            new Vector3(0.06f, 0.45f, 3.2f), stripe);
        Box(v, "GarisHeliKanan", new Vector3(1.34f, 1.55f, 0.4f),
            new Vector3(0.06f, 0.45f, 3.2f), stripe);
        Box(v, "PintuHeliKiri", new Vector3(-1.33f, 2f, -0.55f),
            new Vector3(0.06f, 1.35f, 1.5f), dark);
        Box(v, "PintuHeliKanan", new Vector3(1.33f, 2f, -0.55f),
            new Vector3(0.06f, 1.35f, 1.5f), dark);
        // Cerobong mesin di atas kabin.
        Box(v, "RumahMesinHeli", new Vector3(0f, 3.05f, 0.1f),
            new Vector3(1.5f, 0.55f, 2.2f), dark);
        Cyl(v, "KnalpotKiri", new Vector3(-0.85f, 3f, -0.7f),
            0.17f, 0.9f, Steel, new Vector3(90f, 0f, 0f));
        Cyl(v, "KnalpotKanan", new Vector3(0.85f, 3f, -0.7f),
            0.17f, 0.9f, Steel, new Vector3(90f, 0f, 0f));

        // Rotor utama berputar (pivot spinner sumbu Y).
        Cyl(v, "TiangRotor", new Vector3(0f, 3.45f, 0.35f),
            0.14f, 0.7f, Steel);
        var rotor = Child(v, "RotorUtama",
                          new Vector3(0f, 3.82f, 0.35f)).transform;
        Box(rotor, "BilahRotor1", Vector3.zero,
            new Vector3(9.2f, 0.09f, 0.52f), dark);
        Box(rotor, "BilahRotor2", Vector3.zero,
            new Vector3(0.52f, 0.09f, 9.2f), dark);
        foreach (float sx in new[] { -4.45f, 4.45f })
            Box(rotor, "UjungRotor", new Vector3(sx, 0f, 0f),
                new Vector3(0.55f, 0.12f, 0.56f), stripe);
        Ball(rotor, "HubRotor", Vector3.zero, Vector3.one * 0.55f,
             Yellow);

        // Boom ekor + sirip + rotor ekor berputar (sumbu X).
        Cyl(v, "BoomEkor", new Vector3(0f, 2.25f, -3.1f),
            0.3f, 3.9f, olive, new Vector3(96f, 0f, 0f));
        Box(v, "SiripEkorHeli", new Vector3(0f, 2.95f, -4.95f),
            new Vector3(0.16f, 1.7f, 0.95f), stripe,
            new Vector3(-10f, 0f, 0f));
        Box(v, "StabilizerHeli", new Vector3(0f, 2.45f, -4.2f),
            new Vector3(2.5f, 0.14f, 0.8f), olive);
        var tailRotor = Child(v, "RotorEkor",
                              new Vector3(0.24f, 3f, -4.95f)).transform;
        Box(tailRotor, "BilahRotorEkor1", Vector3.zero,
            new Vector3(0.07f, 1.9f, 0.3f), dark);
        Box(tailRotor, "BilahRotorEkor2", Vector3.zero,
            new Vector3(0.07f, 0.3f, 1.9f), dark);
        Ball(tailRotor, "HubRotorEkor", Vector3.zero,
             Vector3.one * 0.34f, Yellow);

        // Skid pendaratan + penyangga.
        foreach (float sx in new[] { -1.15f, 1.15f })
        {
            Cyl(v, "SkidHeli", new Vector3(sx, 0.22f, 0.55f),
                0.11f, 4.4f, Steel, new Vector3(90f, 0f, 0f));
            Cyl(v, "PenyanggaSkidDepan", new Vector3(sx, 0.62f, 1.7f),
                0.08f, 0.95f, Steel, new Vector3(18f, 0f, sx > 0 ? -14f : 14f));
            Cyl(v, "PenyanggaSkidBelakang",
                new Vector3(sx, 0.62f, -0.7f),
                0.08f, 0.95f, Steel, new Vector3(-18f, 0f, sx > 0 ? -14f : 14f));
        }

        var beacon = Ball(v, "BeaconHeli", new Vector3(0f, 2.6f, -4.9f),
                          Vector3.one * 0.34f,
                          Mat("BeaconMerah", new Color(1f, 0.2f, 0.15f),
                              0f, 0.5f, new Color(2.4f, 0.3f, 0.2f)));

        aircraft.spinners = new[] { rotor, tailRotor };
        aircraft.spinAxes = new[] { Vector3.up, Vector3.right };
        aircraft.spinSpeeds = new[] { 900f, 1800f };
        aircraft.beacon = beacon.transform;
        aircraft.goodsVisual = BuildCargoVisual(root.transform, false);
        aircraft.cashVisual = BuildCargoVisual(root.transform, true);
        return SavePrefab(root,
            "Assets/_Project/Prefabs/TransportHelicopter.prefab",
            "TransportHelicopter");
    }

    /// <summary>
    /// Muatan tergantung di bawah badan: peti kayu (barang) atau
    /// tas uang hijau (cash), diikat tali ke badan.
    /// </summary>
    static GameObject BuildCargoVisual(Transform parent, bool cash)
    {
        var root = Child(parent, cash ? "MuatanTasUang" : "MuatanPeti",
                         Vector3.zero);
        var t = root.transform;
        foreach (float sx in new[] { -0.55f, 0.55f })
            Cyl(t, "TaliMuatan", new Vector3(sx, 0.85f, 0f),
                0.045f, 1.1f, Black);
        if (cash)
        {
            var bag = Mat("TasUangUdara", new Color(0.20f, 0.55f, 0.25f),
                          0f, 0.55f);
            for (int i = 0; i < 4; i++)
                Ball(t, "TasUang",
                     new Vector3(-0.55f + (i % 2) * 1.1f,
                                 0.42f + (i / 2) * 0.55f,
                                 -0.3f + (i % 2) * 0.6f),
                     new Vector3(0.95f, 0.75f, 0.95f), bag);
            Box(t, "PaletMuatan", new Vector3(0f, 0.08f, 0f),
                new Vector3(2f, 0.14f, 1.6f), DarkWood);
        }
        else
        {
            Crates(t, new Vector3(-0.95f, 0.05f, -0.45f), 4);
            Box(t, "PaletMuatan", new Vector3(0f, 0.02f, 0f),
                new Vector3(2.3f, 0.14f, 1.7f), DarkWood);
        }
        root.SetActive(false);
        return root;
    }
}
