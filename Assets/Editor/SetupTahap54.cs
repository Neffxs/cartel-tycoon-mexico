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
/// Tahap 54 (TERAKHIR): Drone/Kapal Selam, Media
/// Propaganda, Ekstradisi & Kurs Inflasi (idempoten,
/// tidak menjalankan setup tahap lain).
/// - Prefab Drone Pad $12.000, Media Station $8.000,
///   Street Corner $1.500, ditambah ke buildingOptions +
///   tombol toolbar DRONE/MEDIA/JALANAN (20 tombol
///   dirapikan, listener lama utuh).
/// - EndgameSmugglingSystem + EndgameUI (tombol DRONE &
///   MEDIA + panel).
/// Peta & bangunan lama tidak diubah strukturnya.
/// Batchmode: -executeMethod SetupTahap54.Run
/// </summary>
public static class SetupTahap54
{
    const string MainScene = "Assets/Scenes/Main.unity";
    public const int DronePadCost = 12000;
    public const int MediaStationCost = 8000;
    public const int StreetCornerCost = 1500;

    [MenuItem("GameTycoon/Setup Tahap 54 Endgame")]
    public static void Run()
    {
        var drone = BuildDronePadPrefab();
        var media = BuildMediaStationPrefab();
        var street = BuildStreetCornerPrefab();

        EditorSceneManager.OpenScene(MainScene);
        var placement =
            Object.FindFirstObjectByType<BuildingPlacementSystem>();

        var options = new List<GameObject>();
        if (placement.buildingOptions != null)
            foreach (var option in placement.buildingOptions)
                if (option != null) options.Add(option);
        foreach (var prefab in new[] { drone, media, street })
        {
            string name =
                prefab.GetComponent<BuildingBase>().buildingName;
            int existing = -1;
            for (int i = 0; i < options.Count; i++)
            {
                var bb = options[i].GetComponent<BuildingBase>();
                if (bb != null && bb.buildingName == name)
                    existing = i;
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

        // Toolbar: 20 tombol pilihan bangunan dirapikan ulang
        // di celah yang sama, sedikit lebih ramping.
        var canvas = Object.FindFirstObjectByType<Canvas>();
        string[] labels =
        {
            "FARM", "LAB", "GUDANG", "LAUNDRY", "EXPORT", "PACKING",
            "ALPUKAT", "BENSIN", "TEKSTIL", "PISTA", "HELIPAD",
            "COVE", "KRIPTO", "SAFE", "PEMADAM", "AIR", "KERETA",
            "DRONE", "MEDIA", "JALANAN",
        };
        string[] buildings =
        {
            "Farm", "Lab", "Warehouse", "Laundromat", "Export Dock",
            "Packaging", "Avocado Orchard", "Gas Station",
            "Textile Factory", "Smuggling Airstrip",
            "Logistics Helipad", "Hidden Cove Dock",
            "Crypto & Offshore", "Safe House", "Fire Station",
            "Water Tower", "Freight Station", "Drone Pad",
            "Media Station", "Street Corner",
        };
        var newColors = new Dictionary<string, Color>
        {
            { "DRONE", new Color(0.72f, 0.38f, 0.08f) },
            { "MEDIA", new Color(0.58f, 0.16f, 0.46f) },
            { "JALANAN", new Color(0.62f, 0.42f, 0.10f) },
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
                if (newColors.TryGetValue(labels[i], out var color))
                    go.GetComponent<Image>().color = color;
                var text = go.GetComponentInChildren<Text>();
                if (text != null) text.text = labels[i];
                UnityEditor.Events.UnityEventTools
                    .AddIntPersistentListener(button.onClick,
                        placement.SelectBuilding, IndexOf(buildings[i]));
            }
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition =
                new Vector2(10f + (i - (labels.Length - 1) * 0.5f) * 38f,
                            150f);
            rect.sizeDelta = new Vector2(36f, 52f);
            var labelText = button.GetComponentInChildren<Text>();
            if (labelText != null) labelText.fontSize = 6;
            EditorUtility.SetDirty(button.gameObject);
        }

        var endgame = Ensure<EndgameSmugglingSystem>(
            "Tahap54EndgameSmuggling");
        endgame.Init();
        EditorUtility.SetDirty(endgame);
        var endgameUi = Ensure<EndgameUI>("Tahap54EndgameUI");
        endgameUi.Init(canvas);
        endgameUi.ClosePanel();
        endgameUi.Refresh();
        EditorUtility.SetDirty(endgameUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP54_OK saved=" + saved +
                  " options=" + placement.buildingOptions.Length +
                  " idxDrone=" + IndexOf("Drone Pad") +
                  " idxMedia=" + IndexOf("Media Station") +
                  " idxJalanan=" + IndexOf("Street Corner") +
                  " biaya=$" + DronePadCost + "/$" +
                  MediaStationCost + "/$" + StreetCornerCost +
                  " sistem=" + (endgame != null) +
                  " panel=" + (endgameUi.PanelRoot != null) +
                  " tombol=" +
                  (endgameUi.EndgameButtonRoot != null) +
                  " targetFps=" + Application.targetFrameRate);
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

    static void AddColliderObstacle(GameObject root, Vector3 size)
    {
        var col = root.AddComponent<BoxCollider>();
        col.size = size;
        col.center = new Vector3(0f, size.y * 0.5f, 0f);
        var obstacle = root.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = size;
        obstacle.center = new Vector3(0f, size.y * 0.5f, 0f);
        obstacle.carving = true;
        obstacle.carveOnlyStationary = false;
    }

    static GameObject SavePrefab(GameObject root, string path)
    {
        GameObject prefab =
            PrefabUtility.SaveAsPrefabAsset(root, path);
        Bounds b = Measure(root);
        Debug.Log("TAHAP54_PREFAB " + root.name + " bounds=" +
                  b.size.ToString("F1") + " renderers=" +
                  root.GetComponentsInChildren<Renderer>().Length);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ------------------------------------------------ drone pad
    static GameObject BuildDronePadPrefab()
    {
        var root = new GameObject("DronePad");
        var pad = root.AddComponent<DronePadBuilding>();
        pad.buildingName = "Drone Pad";
        pad.buildCost = DronePadCost;
        pad.heatGeneratedPerTick = 0.02f;
        pad.footprint = new Vector2(14f, 12f);
        pad.labelHeight = 9f;
        pad.droneCapacity = 4;
        AddColliderObstacle(root, new Vector3(14f, 5f, 12f));

        var v = Child(root.transform, "ModelVisual", Vector3.zero)
            .transform;
        var orange = Mat("OranyeDrone",
            new Color(0.92f, 0.48f, 0.10f), 0.1f, 0.45f);
        var dark = Mat("GelapDrone",
            new Color(0.16f, 0.18f, 0.22f), 0.3f, 0.5f);

        Box(v, "PadBeton", new Vector3(0f, 0.08f, 0f),
            new Vector3(13.8f, 0.16f, 11.8f), Concrete);
        // Landasan bundar + huruf H dari balok + cincin lampu.
        Cyl(v, "Landasan", new Vector3(-1.5f, 0.35f, 0f),
            4.6f, 0.5f, Asphalt);
        Cyl(v, "CincinLandasan", new Vector3(-1.5f, 0.62f, 0f),
            4.0f, 0.08f, orange);
        Box(v, "HurufHKiri", new Vector3(-2.6f, 0.68f, 0f),
            new Vector3(0.55f, 0.1f, 3.4f), White);
        Box(v, "HurufHKanan", new Vector3(-0.4f, 0.68f, 0f),
            new Vector3(0.55f, 0.1f, 3.4f), White);
        Box(v, "HurufHTengah", new Vector3(-1.5f, 0.68f, 0f),
            new Vector3(2.2f, 0.1f, 0.55f), White);
        for (int i = 0; i < 8; i++)
        {
            float a = i * Mathf.PI * 0.25f;
            Ball(v, "LampuLandasan",
                 new Vector3(-1.5f + Mathf.Cos(a) * 4.55f, 0.75f,
                             Mathf.Sin(a) * 4.55f),
                 Vector3.one * 0.38f, NeonCyan);
        }
        // Drone parkir di landasan.
        var drone = Child(v, "DroneParkir",
                          new Vector3(-1.5f, 1.35f, 0f)).transform;
        Box(drone, "BodiDrone", Vector3.zero,
            new Vector3(2.4f, 0.8f, 2.4f), dark);
        Box(drone, "PaketDrone", new Vector3(0f, -0.85f, 0f),
            new Vector3(1.5f, 0.9f, 1.5f), orange);
        Ball(drone, "MataDrone", new Vector3(1.25f, 0.1f, 0f),
             Vector3.one * 0.5f, NeonPink);
        foreach (float dx in new[] { -1.7f, 1.7f })
            foreach (float dz in new[] { -1.7f, 1.7f })
            {
                Box(drone, "LenganDrone",
                    new Vector3(dx * 0.7f, 0.3f, dz * 0.7f),
                    new Vector3(1.8f, 0.2f, 0.2f), dark,
                    new Vector3(0f, dx * dz > 0 ? -45f : 45f, 0f));
                Cyl(drone, "RotorDrone",
                    new Vector3(dx, 0.65f, dz), 0.95f, 0.1f,
                    orange);
            }
        // Hanggar kecil + kontainer + antena kontrol.
        var hangar = Child(v, "Hanggar",
                           new Vector3(4.6f, 0f, 2.6f)).transform;
        Box(hangar, "BadanHanggar", new Vector3(0f, 1.9f, 0f),
            new Vector3(4.6f, 3.8f, 5.6f), Corrugated);
        GableRoof(hangar, "AtapHanggar", new Vector3(0f, 3.8f, 0f),
                  5.0f, 6.0f, 1.2f, orange);
        Box(hangar, "PintuHanggar", new Vector3(-2.35f, 1.5f, 0f),
            new Vector3(0.16f, 3.0f, 3.6f), RollDoor);
        Sign(v, "DRONE PAD", new Vector3(-1.5f, 3.4f, -5.2f),
             6.2f, dark, Color.white, 1.1f);
        foreach (float px in new[] { -4.2f, 1.2f })
            Cyl(v, "TiangPapan", new Vector3(px, 1.6f, -5.2f),
                0.14f, 3.2f, Steel);
        Crates(v, new Vector3(4.8f, 0f, -3.6f), 3);
        Barrels(v, new Vector3(-6.0f, 0f, 4.2f), 2, orange);
        Floodlight(v, new Vector3(6.2f, 0f, -5.0f), 4.6f);
        Cyl(v, "AntenaKontrol", new Vector3(6.0f, 3.4f, 4.6f),
            0.09f, 6.8f, Steel);
        Ball(v, "LampuAntena", new Vector3(6.0f, 6.9f, 4.6f),
             Vector3.one * 0.42f, NeonPink);

        return SavePrefab(root,
            "Assets/_Project/Prefabs/DronePad.prefab");
    }

    // ------------------------------------------------ media
    static GameObject BuildMediaStationPrefab()
    {
        var root = new GameObject("MediaStation");
        var station = root.AddComponent<MediaStationBuilding>();
        station.buildingName = "Media Station";
        station.buildCost = MediaStationCost;
        station.heatGeneratedPerTick = 0f;
        station.footprint = new Vector2(14f, 12f);
        station.labelHeight = 14f;
        station.broadcastRadius = 90f;
        AddColliderObstacle(root, new Vector3(14f, 8f, 12f));

        var v = Child(root.transform, "ModelVisual", Vector3.zero)
            .transform;
        var magenta = Mat("MagentaMedia",
            new Color(0.62f, 0.16f, 0.48f), 0f, 0.4f);
        var cream = Mat("KremMedia",
            new Color(0.94f, 0.88f, 0.78f), 0f, 0.3f);

        Box(v, "PadBeton", new Vector3(0f, 0.08f, 0f),
            new Vector3(13.8f, 0.16f, 11.8f), Concrete);
        Box(v, "Studio", new Vector3(-1.6f, 2.7f, 1.0f),
            new Vector3(9.6f, 5.4f, 7.8f), cream);
        Box(v, "LisMagenta", new Vector3(-1.6f, 5.55f, 1.0f),
            new Vector3(10.1f, 0.4f, 8.3f), magenta);
        Box(v, "AtapStudio", new Vector3(-1.6f, 5.95f, 1.0f),
            new Vector3(9.9f, 0.45f, 8.1f), Terracotta);
        // Dinding kaca studio + pintu.
        Box(v, "KacaStudio", new Vector3(-3.4f, 2.9f, -2.96f),
            new Vector3(5.6f, 3.4f, 0.16f), WindowTeal);
        Box(v, "PintuStudio", new Vector3(1.2f, 1.6f, -2.96f),
            new Vector3(1.8f, 3.2f, 0.16f), magenta);
        foreach (float wx in new[] { -5.2f, -3.4f, -1.6f })
            Box(v, "KusenKaca", new Vector3(wx, 2.9f, -3.02f),
                new Vector3(0.18f, 3.5f, 0.1f), White);
        Sign(v, "MEDIA TV", new Vector3(-1.6f, 6.9f, -2.6f),
             6.4f, magenta, Color.white, 1.15f);
        // Layar raksasa di atap menampilkan wajah siaran.
        var screen = Child(v, "LayarRaksasa",
                           new Vector3(-1.6f, 8.6f, 1.6f)).transform;
        Box(screen, "BingkaiLayar", Vector3.zero,
            new Vector3(6.4f, 3.6f, 0.35f), Black);
        Box(screen, "LayarSiaran", new Vector3(0f, 0f, -0.22f),
            new Vector3(5.9f, 3.1f, 0.1f), NeonCyan);
        Ball(screen, "WajahSiaran", new Vector3(-1.4f, 0.35f, -0.35f),
             new Vector3(1.5f, 1.7f, 0.3f),
             Mat("KulitSiaran", new Color(0.92f, 0.72f, 0.55f),
                 0f, 0.4f));
        Box(screen, "GarisBerita", new Vector3(0.9f, -1.05f, -0.35f),
            new Vector3(3.6f, 0.55f, 0.1f), Red);
        foreach (float px in new[] { -4.0f, 0.8f })
            Cyl(v, "TiangLayar", new Vector3(px, 6.9f, 1.6f),
                0.16f, 2.4f, Steel);
        // Menara pemancar + parabola + lampu merah.
        var tower = Child(v, "MenaraPemancar",
                          new Vector3(4.9f, 0f, 2.8f)).transform;
        foreach (float dx in new[] { -0.8f, 0.8f })
            foreach (float dz in new[] { -0.8f, 0.8f })
                Cyl(tower, "KakiMenara",
                    new Vector3(dx, 5f, dz), 0.13f, 10f, Steel);
        foreach (float hy in new[] { 2.5f, 5f, 7.5f, 9.8f })
            Box(tower, "RangkaMenara", new Vector3(0f, hy, 0f),
                new Vector3(1.9f, 0.22f, 1.9f), Steel);
        Cyl(tower, "PuncakPemancar", new Vector3(0f, 11.4f, 0f),
            0.09f, 3.0f, Steel);
        Ball(tower, "LampuPemancar", new Vector3(0f, 13.0f, 0f),
             Vector3.one * 0.55f, NeonPink);
        Ball(tower, "Parabola", new Vector3(-1.3f, 6.4f, -0.6f),
             new Vector3(2.2f, 2.2f, 0.7f), White);
        // Van siaran parkir.
        var van = Child(v, "VanSiaran",
                        new Vector3(2.6f, 0f, -4.2f)).transform;
        Box(van, "BadanVan", new Vector3(-0.4f, 1.35f, 0f),
            new Vector3(5.2f, 2.1f, 2.3f), White);
        Box(van, "KabinVan", new Vector3(2.9f, 1.1f, 0f),
            new Vector3(1.7f, 1.6f, 2.2f), magenta);
        Box(van, "GarisVan", new Vector3(-0.4f, 1.7f, -1.18f),
            new Vector3(5.2f, 0.5f, 0.08f), magenta);
        Cyl(van, "AntenaVan", new Vector3(-1.6f, 3.4f, 0f),
            0.07f, 2.0f, Steel);
        Ball(van, "ParabolaVan", new Vector3(-1.6f, 4.5f, 0f),
             new Vector3(1.3f, 1.3f, 0.45f), White);
        foreach (float wx in new[] { -2.2f, 0.8f, 2.9f })
            foreach (float wz in new[] { -1.12f, 1.12f })
                Cyl(van, "RodaVan", new Vector3(wx, 0.55f, wz),
                    0.55f, 0.35f, Black, new Vector3(90f, 0f, 0f));
        Barrels(v, new Vector3(-6.2f, 0f, 4.4f), 2, magenta);
        Floodlight(v, new Vector3(-6.4f, 0f, -5.0f), 4.4f);

        return SavePrefab(root,
            "Assets/_Project/Prefabs/MediaStation.prefab");
    }

    // ------------------------------------------------ jalanan
    static GameObject BuildStreetCornerPrefab()
    {
        var root = new GameObject("StreetCorner");
        var corner = root.AddComponent<StreetCornerBuilding>();
        corner.buildingName = "Street Corner";
        corner.buildCost = StreetCornerCost;
        corner.heatGeneratedPerTick = 0.03f;
        corner.footprint = new Vector2(10f, 9f);
        corner.labelHeight = 7f;
        corner.salePrice = 180;
        AddColliderObstacle(root, new Vector3(10f, 4f, 9f));

        var v = Child(root.transform, "ModelVisual", Vector3.zero)
            .transform;
        var teal = Mat("TealJalanan",
            new Color(0.10f, 0.55f, 0.52f), 0f, 0.4f);
        var pink = Mat("PinkJalanan",
            new Color(0.90f, 0.35f, 0.55f), 0f, 0.4f);

        Box(v, "Trotoar", new Vector3(0f, 0.1f, 0f),
            new Vector3(9.8f, 0.2f, 8.8f), Concrete);
        Box(v, "JalanAspal", new Vector3(0f, 0.06f, -3.4f),
            new Vector3(9.8f, 0.12f, 2.2f), Asphalt);
        Box(v, "GarisJalan", new Vector3(0f, 0.14f, -3.4f),
            new Vector3(9.8f, 0.04f, 0.28f), Yellow);
        // Kios kecil berdinding warna-warni.
        Box(v, "Kios", new Vector3(-1.8f, 1.7f, 1.6f),
            new Vector3(5.6f, 3.4f, 4.2f), teal);
        Box(v, "LisKios", new Vector3(-1.8f, 3.55f, 1.6f),
            new Vector3(6.0f, 0.35f, 4.6f), pink);
        GableRoof(v, "AtapKios", new Vector3(-1.8f, 3.7f, 1.6f),
                  6.2f, 4.8f, 1.1f, Terracotta);
        Box(v, "EtalaseKios", new Vector3(-2.8f, 1.9f, -0.56f),
            new Vector3(3.2f, 1.9f, 0.16f), WindowWarm);
        Box(v, "PintuKios", new Vector3(0.2f, 1.4f, -0.56f),
            new Vector3(1.4f, 2.8f, 0.16f), pink);
        Sign(v, "TIENDA", new Vector3(-1.8f, 4.35f, -0.7f),
             4.6f, pink, Color.white, 1.0f);
        // Tenda pasar bergaris + meja dagangan.
        var tent = Child(v, "TendaPasar",
                         new Vector3(3.1f, 0f, 0.6f)).transform;
        foreach (float dx in new[] { -1.7f, 1.7f })
            foreach (float dz in new[] { -1.4f, 1.4f })
                Cyl(tent, "TiangTenda", new Vector3(dx, 1.5f, dz),
                    0.09f, 3.0f, Wood);
        for (int i = 0; i < 4; i++)
            Box(tent, "GarisTenda",
                new Vector3(-1.5f + i * 1.0f, 3.35f, 0f),
                new Vector3(1.02f, 0.16f, 3.6f),
                i % 2 == 0 ? Red : White,
                new Vector3(0f, 0f, 8f));
        Box(tent, "MejaDagang", new Vector3(0f, 0.95f, 0f),
            new Vector3(3.4f, 0.22f, 2.2f), Wood);
        foreach (float dx in new[] { -1.4f, 1.4f })
            Box(tent, "KakiMeja", new Vector3(dx, 0.45f, 0f),
                new Vector3(0.24f, 0.9f, 1.9f), DarkWood);
        foreach (float dx in new[] { -1.1f, 0f, 1.1f })
            Ball(tent, "BuahDagang", new Vector3(dx, 1.35f, 0.3f),
                 Vector3.one * 0.62f,
                 dx == 0f ? Yellow : CropA);
        // Motor kurir + peti + lampu jalan.
        var bike = Child(v, "MotorKurir",
                         new Vector3(3.4f, 0f, -2.6f)).transform;
        Box(bike, "BodiMotor", new Vector3(0f, 0.85f, 0f),
            new Vector3(2.2f, 0.55f, 0.6f), Red);
        Box(bike, "BoxKurir", new Vector3(-1.15f, 1.35f, 0f),
            new Vector3(0.95f, 0.95f, 0.95f), Yellow);
        foreach (float wx in new[] { -1.05f, 1.05f })
            Cyl(bike, "RodaMotor", new Vector3(wx, 0.45f, 0f),
                0.45f, 0.22f, Black, new Vector3(90f, 0f, 0f));
        Crates(v, new Vector3(-4.2f, 0f, -1.8f), 3);
        Barrels(v, new Vector3(4.4f, 0f, 3.4f), 2, teal);
        Cyl(v, "TiangLampuJalan", new Vector3(-4.5f, 2.6f, -3.2f),
            0.11f, 5.2f, Steel);
        Box(v, "LenganLampu", new Vector3(-3.9f, 5.2f, -3.2f),
            new Vector3(1.4f, 0.16f, 0.16f), Steel);
        Ball(v, "LampuJalan", new Vector3(-3.3f, 5.05f, -3.2f),
             Vector3.one * 0.5f, LampGlow);

        return SavePrefab(root,
            "Assets/_Project/Prefabs/StreetCorner.prefab");
    }
}
