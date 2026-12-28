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
/// Tahap 53: Bencana Alam, Moral Pekerja, Kereta Api
/// &amp; Sistem Vassal (idempoten, tidak menjalankan setup
/// tahap lain).
/// - Prefab Fire Station $5.000 (pos pemadam + truk),
///   Water Tower $4.000 (menara air), Freight Station
///   $9.000 (stasiun kereta + rel), ditambah ke
///   buildingOptions + tombol toolbar PEMADAM/AIR/KERETA
///   (17 tombol dirapikan, listener lama utuh).
/// - DisasterMoraleVassalSystem (kebakaran/kekeringan,
///   moral/gaji/mogok, kontrak kereta, vassal/upeti) +
///   DisasterMoraleUI (tombol BENCANA &amp; VASSAL + panel).
/// Peta &amp; bangunan lama tidak diubah strukturnya.
/// Batchmode: -executeMethod SetupTahap53.Run
/// </summary>
public static class SetupTahap53
{
    const string MainScene = "Assets/Scenes/Main.unity";
    public const int FireStationCost = 5000;
    public const int WaterTowerCost = 4000;
    public const int FreightStationCost = 9000;

    [MenuItem("GameTycoon/Setup Tahap 53 Bencana Vassal")]
    public static void Run()
    {
        var fire = BuildFireStationPrefab();
        var water = BuildWaterTowerPrefab();
        var freight = BuildFreightStationPrefab();

        EditorSceneManager.OpenScene(MainScene);
        var placement =
            Object.FindFirstObjectByType<BuildingPlacementSystem>();

        var options = new List<GameObject>();
        if (placement.buildingOptions != null)
            foreach (var option in placement.buildingOptions)
                if (option != null) options.Add(option);
        foreach (var prefab in new[] { fire, water, freight })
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

        // Toolbar: 17 tombol pilihan bangunan dirapikan ulang
        // di celah yang sama (antara kolom sistem kiri dan
        // minimap), sedikit lebih ramping dari Tahap 52.
        var canvas = Object.FindFirstObjectByType<Canvas>();
        string[] labels =
        {
            "FARM", "LAB", "GUDANG", "LAUNDRY", "EXPORT", "PACKING",
            "ALPUKAT", "BENSIN", "TEKSTIL", "PISTA", "HELIPAD",
            "COVE", "KRIPTO", "SAFE", "PEMADAM", "AIR", "KERETA",
        };
        string[] buildings =
        {
            "Farm", "Lab", "Warehouse", "Laundromat", "Export Dock",
            "Packaging", "Avocado Orchard", "Gas Station",
            "Textile Factory", "Smuggling Airstrip",
            "Logistics Helipad", "Hidden Cove Dock",
            "Crypto & Offshore", "Safe House", "Fire Station",
            "Water Tower", "Freight Station",
        };
        var newColors = new Dictionary<string, Color>
        {
            { "PEMADAM", new Color(0.72f, 0.18f, 0.12f) },
            { "AIR", new Color(0.12f, 0.45f, 0.62f) },
            { "KERETA", new Color(0.14f, 0.30f, 0.52f) },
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
                new Vector2(10f + (i - (labels.Length - 1) * 0.5f) * 44f,
                            150f);
            rect.sizeDelta = new Vector2(42f, 52f);
            var labelText = button.GetComponentInChildren<Text>();
            if (labelText != null) labelText.fontSize = 7;
            EditorUtility.SetDirty(button.gameObject);
        }

        // Sistem + UI bencana/moral/kereta/vassal.
        var disaster = Ensure<DisasterMoraleVassalSystem>(
            "Tahap53DisasterMoraleVassal");
        disaster.Init();
        EditorUtility.SetDirty(disaster);
        var disasterUi = Ensure<DisasterMoraleUI>(
            "Tahap53DisasterMoraleUI");
        disasterUi.Init(canvas);
        disasterUi.ClosePanel();
        disasterUi.Refresh();
        EditorUtility.SetDirty(disasterUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP53_OK saved=" + saved +
                  " options=" + placement.buildingOptions.Length +
                  " idxPemadam=" + IndexOf("Fire Station") +
                  " idxAir=" + IndexOf("Water Tower") +
                  " idxKereta=" + IndexOf("Freight Station") +
                  " biaya=$" + FireStationCost + "/$" +
                  WaterTowerCost + "/$" + FreightStationCost +
                  " sistem=" + (disaster != null) +
                  " panel=" + (disasterUi.PanelRoot != null) +
                  " tombol=" +
                  (disasterUi.DisasterButtonRoot != null));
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

    // ------------------------------------------------------------ pemadam
    static GameObject BuildFireStationPrefab()
    {
        var root = new GameObject("FireStation");
        var station = root.AddComponent<FireStationBuilding>();
        station.buildingName = "Fire Station";
        station.buildCost = FireStationCost; // $5.000
        station.heatGeneratedPerTick = 0f;
        station.footprint = new Vector2(14f, 12f);
        station.labelHeight = 12.5f;
        station.protectionRadius = 70f;
        AddColliderObstacle(root, new Vector3(14f, 8f, 12f));

        var v = Child(root.transform, "ModelVisual", Vector3.zero)
            .transform;
        var redBrick = Mat("BataPemadam",
            new Color(0.68f, 0.26f, 0.18f), 0f, 0.25f);
        var cream = Mat("KremPemadam",
            new Color(0.94f, 0.88f, 0.72f), 0f, 0.3f);

        Box(v, "PadBeton", new Vector3(0f, 0.08f, 0f),
            new Vector3(13.8f, 0.16f, 11.8f), Concrete);
        // Gedung utama + lis krem + atap datar.
        Box(v, "GedungPemadam", new Vector3(-1f, 2.6f, 1.2f),
            new Vector3(10.5f, 5.2f, 7.6f), redBrick);
        Box(v, "LisKrem", new Vector3(-1f, 5.35f, 1.2f),
            new Vector3(11f, 0.35f, 8.1f), cream);
        Box(v, "AtapPemadam", new Vector3(-1f, 5.75f, 1.2f),
            new Vector3(10.8f, 0.45f, 7.9f), Terracotta);
        // Dua pintu garasi truk + jendela atas.
        foreach (float dx in new[] { -3.6f, 1.6f })
        {
            Box(v, "PintuGarasiTruk", new Vector3(dx, 1.75f, -2.68f),
                new Vector3(3.6f, 3.5f, 0.16f), RollDoor);
            Box(v, "KusenGarasi", new Vector3(dx, 3.62f, -2.70f),
                new Vector3(3.9f, 0.28f, 0.18f), cream);
        }
        foreach (float wx in new[] { -4.6f, -1f, 2.6f })
            Box(v, "JendelaAtas", new Vector3(wx, 4.45f, -2.68f),
                new Vector3(1.5f, 1.0f, 0.14f), WindowWarm);
        Sign(v, "PEMADAM", new Vector3(-1f, 6.45f, -2.4f), 6.4f,
             Red, Color.white, 1.1f);
        // Menara pengering selang + sirene + antena.
        var tower = Child(v, "MenaraSelang",
                          new Vector3(5.2f, 0f, 2.6f)).transform;
        Box(tower, "BadanMenara", new Vector3(0f, 5f, 0f),
            new Vector3(2.6f, 10f, 2.6f), redBrick);
        Box(tower, "AtapMenara", new Vector3(0f, 10.35f, 0f),
            new Vector3(3.1f, 0.5f, 3.1f), cream);
        GableRoof(tower, "PuncakMenara", new Vector3(0f, 10.6f, 0f),
                  3.2f, 3.2f, 1.3f, Terracotta);
        Box(tower, "JendelaMenara", new Vector3(0f, 8.4f, -1.36f),
            new Vector3(1.2f, 1.6f, 0.14f), WindowTeal);
        Ball(tower, "Sirene", new Vector3(0f, 12.35f, 0f),
             Vector3.one * 0.65f, NeonPink);
        // Truk pemadam parkir di depan.
        var truck = Child(v, "TrukPemadam",
                          new Vector3(-1f, 0f, -4.55f)).transform;
        Box(truck, "BadanTruk", new Vector3(-0.6f, 1.25f, 0f),
            new Vector3(5.6f, 1.9f, 2.3f), Red);
        Box(truck, "KabinTruk", new Vector3(3.1f, 1.15f, 0f),
            new Vector3(1.9f, 1.7f, 2.25f), Red);
        Box(truck, "KacaTruk", new Vector3(3.55f, 1.55f, 0f),
            new Vector3(1.0f, 0.8f, 2.0f), WindowTeal);
        Box(truck, "GarisPutih", new Vector3(-0.6f, 1.55f, -1.18f),
            new Vector3(5.6f, 0.42f, 0.08f), White);
        Box(truck, "TanggaTruk", new Vector3(-0.8f, 2.55f, 0f),
            new Vector3(5.2f, 0.28f, 0.9f), Steel);
        Ball(truck, "LampuSirene", new Vector3(3.1f, 2.35f, 0f),
             new Vector3(0.9f, 0.45f, 0.9f), NeonPink);
        foreach (float wx in new[] { -2.6f, 0.6f, 3.1f })
            foreach (float wz in new[] { -1.15f, 1.15f })
                Cyl(truck, "RodaTruk", new Vector3(wx, 0.55f, wz),
                    0.55f, 0.35f, Black, new Vector3(90f, 0f, 0f));
        // Kerucut lalu lintas + hidran + selang gulung.
        foreach (float cx in new[] { -5.8f, 3.8f, 5.6f })
        {
            Cyl(v, "Kerucut", new Vector3(cx, 0.5f, -5.3f),
                0.38f, 1.0f,
                Mat("OranyeKerucut", new Color(0.95f, 0.45f, 0.10f),
                    0f, 0.4f));
            Box(v, "AlasKerucut", new Vector3(cx, 0.08f, -5.3f),
                new Vector3(0.85f, 0.14f, 0.85f), White);
        }
        Cyl(v, "Hidran", new Vector3(6.1f, 0.65f, -3.4f),
            0.34f, 1.3f, Yellow);
        Ball(v, "KepalaHidran", new Vector3(6.1f, 1.45f, -3.4f),
             Vector3.one * 0.55f, Red);
        Barrels(v, new Vector3(-6.2f, 0f, 3.8f), 2, Red);
        Floodlight(v, new Vector3(-6.4f, 0f, -5.2f), 4.2f);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root,
            "Assets/_Project/Prefabs/FireStation.prefab");
        Bounds b = Measure(root);
        Debug.Log("TAHAP53_PREFAB FireStation bounds=" +
                  b.size.ToString("F1") + " renderers=" +
                  root.GetComponentsInChildren<Renderer>().Length);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ------------------------------------------------------------ menara air
    static GameObject BuildWaterTowerPrefab()
    {
        var root = new GameObject("WaterTower");
        var tower = root.AddComponent<WaterTowerBuilding>();
        tower.buildingName = "Water Tower";
        tower.buildCost = WaterTowerCost; // $4.000
        tower.heatGeneratedPerTick = 0f;
        tower.footprint = new Vector2(10f, 10f);
        tower.labelHeight = 15.5f;
        tower.protectionRadius = 70f;
        AddColliderObstacle(root, new Vector3(10f, 13f, 10f));

        var v = Child(root.transform, "ModelVisual", Vector3.zero)
            .transform;
        var tankBlue = Mat("TangkiAir",
            new Color(0.20f, 0.55f, 0.72f), 0.25f, 0.55f);
        var tankBand = Mat("PitaTangki",
            new Color(0.94f, 0.90f, 0.80f), 0.1f, 0.4f);

        Cyl(v, "PadMenara", new Vector3(0f, 0.10f, 0f),
            4.9f, 0.2f, Concrete);
        // Empat kaki baja miring + palang silang.
        foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                Cyl(v, "KakiMenara",
                    new Vector3(sx * 2.7f, 4.2f, sz * 2.7f),
                    0.30f, 8.8f, Steel,
                    new Vector3(sz * 7f, 0f, -sx * 7f));
        foreach (float y in new[] { 2.4f, 5.2f })
        {
            Box(v, "PalangDepan", new Vector3(0f, y, -3.05f),
                new Vector3(6.4f, 0.28f, 0.28f), Steel);
            Box(v, "PalangBelakang", new Vector3(0f, y, 3.05f),
                new Vector3(6.4f, 0.28f, 0.28f), Steel);
            Box(v, "PalangKiri", new Vector3(-3.05f, y, 0f),
                new Vector3(0.28f, 0.28f, 6.4f), Steel);
            Box(v, "PalangKanan", new Vector3(3.05f, y, 0f),
                new Vector3(0.28f, 0.28f, 6.4f), Steel);
        }
        // Tangki besar + pita + kerucut atap + pipa tengah.
        Cyl(v, "Tangki", new Vector3(0f, 10.3f, 0f),
            3.6f, 4.4f, tankBlue);
        Cyl(v, "PitaTangkiAtas", new Vector3(0f, 11.9f, 0f),
            3.68f, 0.55f, tankBand);
        Cyl(v, "PitaTangkiBawah", new Vector3(0f, 8.7f, 0f),
            3.68f, 0.55f, tankBand);
        Cyl(v, "AtapTangki", new Vector3(0f, 13.15f, 0f),
            2.2f, 1.4f, Terracotta);
        Ball(v, "PuncakTangki", new Vector3(0f, 14.05f, 0f),
             Vector3.one * 0.6f, Yellow);
        Cyl(v, "PipaTengah", new Vector3(0f, 4.1f, 0f),
            0.42f, 8.2f, Turquoise);
        Sign(v, "AIR", new Vector3(0f, 10.3f, -3.78f), 3.4f,
             tankBand, new Color(0.10f, 0.35f, 0.55f), 1.2f);
        // Tangga + pompa + tandon kecil + pagar.
        for (int i = 0; i < 6; i++)
            Box(v, "AnakTangga",
                new Vector3(3.35f, 1.2f + i * 1.25f, -1.2f),
                new Vector3(0.16f, 0.14f, 1.1f), Yellow);
        Box(v, "RumahPompa", new Vector3(-3.4f, 1.05f, -3.2f),
            new Vector3(2.6f, 2.1f, 2.2f), Adobe);
        GableRoof(v, "AtapPompa", new Vector3(-3.4f, 2.1f, -3.2f),
                  3.0f, 2.6f, 0.9f, Terracotta);
        Cyl(v, "TandonKecil", new Vector3(3.7f, 0.95f, 3.4f),
            1.05f, 1.9f, Black);
        foreach (float fx in new[] { -3.4f, 0f, 3.4f })
            Box(v, "PagarDepan", new Vector3(fx, 0.55f, -4.8f),
                new Vector3(3.2f, 1.1f, 0.14f), Wood);
        Barrels(v, new Vector3(-4.2f, 0f, 2.6f), 3, Turquoise);
        External(v, "palm", 4.6f, new Vector3(4.4f, 0f, -3.8f), 20f);
        Floodlight(v, new Vector3(-4.5f, 0f, -4.4f), 3.8f);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root,
            "Assets/_Project/Prefabs/WaterTower.prefab");
        Bounds b = Measure(root);
        Debug.Log("TAHAP53_PREFAB WaterTower bounds=" +
                  b.size.ToString("F1") + " renderers=" +
                  root.GetComponentsInChildren<Renderer>().Length);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // ------------------------------------------------------------ stasiun kereta
    static GameObject BuildFreightStationPrefab()
    {
        var root = new GameObject("FreightStation");
        var station = root.AddComponent<FreightStationBuilding>();
        station.buildingName = "Freight Station";
        station.buildCost = FreightStationCost; // $9.000
        station.heatGeneratedPerTick = 0.02f;
        station.footprint = new Vector2(16f, 12f);
        station.labelHeight = 11.5f;
        AddColliderObstacle(root, new Vector3(16f, 7f, 12f));

        var v = Child(root.transform, "ModelVisual", Vector3.zero)
            .transform;
        var shedWall = Mat("DindingStasiun",
            new Color(0.82f, 0.64f, 0.42f), 0f, 0.25f);
        var canopy = Mat("KanopiStasiun",
            new Color(0.16f, 0.42f, 0.40f), 0.2f, 0.45f);

        Box(v, "PadStasiun", new Vector3(0f, 0.08f, 0.8f),
            new Vector3(15.8f, 0.16f, 9.6f), Concrete);
        // Gudang stasiun panjang + atap pelana + pintu geser.
        Box(v, "GudangStasiun", new Vector3(0f, 2.5f, 2.6f),
            new Vector3(13.5f, 5f, 5.6f), shedWall);
        GableRoof(v, "AtapStasiun", new Vector3(0f, 5f, 2.6f),
                  14.2f, 6.4f, 2.0f, Corrugated);
        foreach (float dx in new[] { -4.4f, 0f, 4.4f })
        {
            Box(v, "PintuGeser", new Vector3(dx, 1.8f, -0.28f),
                new Vector3(3.2f, 3.6f, 0.16f), RollDoor);
            Box(v, "JendelaStasiun", new Vector3(dx, 4.35f, -0.28f),
                new Vector3(2.2f, 0.8f, 0.14f), WindowWarm);
        }
        Sign(v, "KERETA", new Vector3(0f, 6.15f, -0.55f), 6.8f,
             Mat("PapanKereta", new Color(0.14f, 0.30f, 0.52f),
                 0f, 0.4f),
             Color.white, 1.15f);
        // Peron + kanopi + tiang.
        Box(v, "Peron", new Vector3(0f, 0.42f, -2.2f),
            new Vector3(15.4f, 0.65f, 3.2f), Concrete);
        Box(v, "GarisPeron", new Vector3(0f, 0.78f, -3.55f),
            new Vector3(15.4f, 0.08f, 0.4f), Yellow);
        Box(v, "KanopiPeron", new Vector3(0f, 4.55f, -2.2f),
            new Vector3(14.6f, 0.22f, 3.6f), canopy,
            new Vector3(6f, 0f, 0f));
        foreach (float px in new[] { -6.6f, -2.2f, 2.2f, 6.6f })
            Cyl(v, "TiangKanopi", new Vector3(px, 2.5f, -3.55f),
                0.14f, 4.2f, Steel);
        // Rel kereta di depan peron: bantalan + dua rel baja
        // memanjang timur-barat melewati footprint.
        Box(v, "BantalanRel", new Vector3(0f, 0.14f, -7.5f),
            new Vector3(34f, 0.18f, 3.4f),
            Mat("KerikilRel", new Color(0.45f, 0.42f, 0.40f),
                0f, 0.2f));
        for (int i = 0; i < 17; i++)
            Box(v, "BantalanKayu",
                new Vector3(-16f + i * 2f, 0.28f, -7.5f),
                new Vector3(0.55f, 0.14f, 3.0f), DarkWood);
        foreach (float rz in new[] { -8.75f, -6.25f })
            Box(v, "RelBaja", new Vector3(0f, 0.42f, rz),
                new Vector3(34f, 0.16f, 0.22f), Steel);
        // Sinyal kereta + kontainer + peti + forklift sederhana.
        Cyl(v, "TiangSinyal", new Vector3(8.6f, 1.9f, -5.2f),
            0.13f, 3.8f, Steel);
        Box(v, "KotakSinyal", new Vector3(8.6f, 4.05f, -5.2f),
            new Vector3(0.65f, 1.25f, 0.5f), Black);
        Ball(v, "LampuSinyalHijau", new Vector3(8.6f, 4.35f, -5.5f),
             Vector3.one * 0.34f, NeonCyan);
        Ball(v, "LampuSinyalMerah", new Vector3(8.6f, 3.78f, -5.5f),
             Vector3.one * 0.34f, NeonPink);
        var containerA = Mat("KontainerMerah",
            new Color(0.68f, 0.24f, 0.16f), 0.3f, 0.45f);
        var containerB = Mat("KontainerHijau",
            new Color(0.16f, 0.50f, 0.40f), 0.3f, 0.45f);
        Box(v, "KontainerA", new Vector3(-6.2f, 1.65f, 5.0f),
            new Vector3(5.6f, 2.7f, 2.4f), containerA);
        Box(v, "KontainerB", new Vector3(5.9f, 1.65f, 5.0f),
            new Vector3(5.6f, 2.7f, 2.4f), containerB);
        Crates(v, new Vector3(-5.6f, 0.75f, -2.0f), 4);
        Crates(v, new Vector3(5.8f, 0.75f, -2.0f), 3);
        Barrels(v, new Vector3(7.2f, 0f, 1.8f), 3, Yellow);
        Floodlight(v, new Vector3(-7.4f, 0f, -4.6f), 4.6f);
        Floodlight(v, new Vector3(7.4f, 0f, -4.6f), 4.6f);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root,
            "Assets/_Project/Prefabs/FreightStation.prefab");
        Bounds b = Measure(root);
        Debug.Log("TAHAP53_PREFAB FreightStation bounds=" +
                  b.size.ToString("F1") + " renderers=" +
                  root.GetComponentsInChildren<Renderer>().Length);
        Object.DestroyImmediate(root);
        return prefab;
    }
}
