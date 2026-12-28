using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.UI;
using static BuildingKit;

/// <summary>
/// Tahap 22: Prioritas Rute Logistik, Pause Gedung & Bisnis Legal
/// (idempoten, tidak menjalankan setup tahap lain).
/// - Popup inspector = panel tap bangunan yang sudah ada
///   (BuildingUpgradeUI) diperluas baris Prioritas kurir
///   RENDAH/NORMAL/TINGGI + saklar AKTIF/PAUSE; logika prioritas
///   ada di CourierVehicle, Pause+pendinginan Heat di BuildingBase.
/// - 3 prefab Front Business murni legal (Heat 0, CleanCash stabil,
///   redam kecurigaan tetangga): Avocado Orchard, Gas Station,
///   Textile Factory; ditambah ke buildingOptions + tombol toolbar
///   ALPUKAT/BENSIN/TEKSTIL (9 tombol dirapikan, listener lama utuh).
/// - Keadaan prioritas/Pause/total legal disimpan SaveLoadManager.
/// Batchmode: -executeMethod SetupTahap22.Run
/// </summary>
public static class SetupTahap22
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 22 Inspector & Bisnis Legal")]
    public static void Run()
    {
        var orchard = BuildOrchardPrefab();
        var gas = BuildGasStationPrefab();
        var textile = BuildTextilePrefab();

        EditorSceneManager.OpenScene(MainScene);
        var placement =
            Object.FindFirstObjectByType<BuildingPlacementSystem>();

        // buildingOptions: tambah 3 bisnis legal bila belum ada
        // (ganti referensi lama nama sama agar prefab terbaru dipakai).
        var options = new List<GameObject>();
        if (placement.buildingOptions != null)
            foreach (var option in placement.buildingOptions)
                if (option != null) options.Add(option);
        foreach (var prefab in new[] { orchard, gas, textile })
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
                if (bb != null && bb.buildingName == buildingName) return i;
            }
            return -1;
        }

        // Toolbar: 9 tombol pilihan bangunan dirapikan ulang.
        var canvas = Object.FindFirstObjectByType<Canvas>();
        string[] labels =
        {
            "FARM", "LAB", "GUDANG", "LAUNDRY", "EXPORT", "PACKING",
            "ALPUKAT", "BENSIN", "TEKSTIL",
        };
        string[] buildings =
        {
            "Farm", "Lab", "Warehouse", "Laundromat", "Export Dock",
            "Packaging", "Avocado Orchard", "Gas Station",
            "Textile Factory",
        };
        Color[] newColors =
        {
            new Color(0.18f, 0.52f, 0.20f), // ALPUKAT hijau
            new Color(0.72f, 0.30f, 0.10f), // BENSIN oranye
            new Color(0.42f, 0.24f, 0.58f), // TEKSTIL ungu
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
                go.GetComponent<Image>().color = newColors[i - 6];
                var text = go.GetComponentInChildren<Text>();
                if (text != null) text.text = labels[i];
                UnityEditor.Events.UnityEventTools
                    .AddIntPersistentListener(button.onClick,
                        placement.SelectBuilding, IndexOf(buildings[i]));
            }
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            // 9 tombol dirampingkan di celah antara tombol sistem
            // kiri (SAMARAN/KONTRAK) dan minimap kanan bawah,
            // agar FARM dan TEKSTIL tidak tertutup UI lain.
            rect.anchoredPosition =
                new Vector2(25f + (i - (labels.Length - 1) * 0.5f) * 82f,
                            150f);
            rect.sizeDelta = new Vector2(76f, 56f);
            var labelText = button.GetComponentInChildren<Text>();
            if (labelText != null) labelText.fontSize = 14;
            EditorUtility.SetDirty(button.gameObject);
        }

        // Popup inspector (panel tap bangunan + baris Tahap 22).
        var inspector = Object.FindFirstObjectByType<BuildingUpgradeUI>();
        if (inspector == null)
        {
            var go = new GameObject("Tahap22Inspector");
            inspector = go.AddComponent<BuildingUpgradeUI>();
            EditorUtility.SetDirty(go);
        }
        inspector.Init(canvas);
        inspector.Close();
        EditorUtility.SetDirty(inspector);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP22_OK saved=" + saved +
                  " options=" + placement.buildingOptions.Length +
                  " idxAlpukat=" + IndexOf("Avocado Orchard") +
                  " idxBensin=" + IndexOf("Gas Station") +
                  " idxTekstil=" + IndexOf("Textile Factory") +
                  " panelInspector=" + (inspector.PanelRoot != null) +
                  " pauseCoolPerDetik=" +
                  BuildingBase.PauseHeatCoolPerSecond);
    }

    // ------------------------------------------------------------ prefab
    static FrontBusinessBuilding MakeRoot(
        string goName, string buildingName, FrontBusinessKind kind,
        int cost, int income)
    {
        var root = new GameObject(goName);
        var front = root.AddComponent<FrontBusinessBuilding>();
        front.buildingName = buildingName;
        front.frontKind = kind;
        front.buildCost = cost;
        front.heatGeneratedPerTick = 0f; // bisnis legal murni
        front.footprint = new Vector2(12f, 10f);
        front.labelHeight = 10.5f;
        front.incomePerCycle = income;
        front.cycleSeconds = 6f;
        front.suspicionRadius = 42f;
        front.suspicionReductionPerSecond = 0.10f;
        front.maxSuspicionReduction = 0.30f;

        var col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(12f, 6f, 10f);
        col.center = new Vector3(0f, 3f, 0f);
        var obstacle = root.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = new Vector3(12f, 6f, 10f);
        obstacle.center = new Vector3(0f, 3f, 0f);
        obstacle.carving = true;
        obstacle.carveOnlyStationary = false;
        return front;
    }

    static GameObject SavePrefab(GameObject root, string path, string tag)
    {
        GameObject prefab =
            PrefabUtility.SaveAsPrefabAsset(root, path);
        Bounds b = Measure(root);
        var front = root.GetComponent<FrontBusinessBuilding>();
        Debug.Log("TAHAP22_PREFAB " + tag + " footprint=12x10 bounds=" +
                  b.size.ToString("F1") + " cost=" + front.buildCost +
                  " income=" + front.incomePerCycle + "/" +
                  front.cycleSeconds + "dtk heat=" +
                  front.heatGeneratedPerTick + " renderers=" +
                  root.GetComponentsInChildren<Renderer>().Length);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static GameObject BuildOrchardPrefab()
    {
        var front = MakeRoot("AvocadoOrchard", "Avocado Orchard",
                             FrontBusinessKind.AvocadoOrchard, 900, 45);
        var v = Child(front.transform, "ModelVisual", Vector3.zero).transform;
        Box(v, "PadTanah", new Vector3(0f, 0.07f, 0f),
            new Vector3(11.7f, 0.14f, 9.7f), DirtPad);
        // Baris tanah kebun.
        for (int r = 0; r < 3; r++)
            Box(v, "BarisTanah", new Vector3(-1.2f, 0.18f, -2.6f + r * 2.6f),
                new Vector3(8.6f, 0.22f, 1.5f), Soil);

        var leaf = Mat("DaunAlpukat", new Color(0.16f, 0.46f, 0.18f),
                       0f, 0.3f);
        var leafLight = Mat("DaunAlpukatMuda",
                            new Color(0.34f, 0.64f, 0.24f), 0f, 0.3f);
        var fruit = Mat("BuahAlpukat", new Color(0.24f, 0.58f, 0.20f),
                        0f, 0.4f);
        // 9 pohon alpukat: batang + tajuk bola + buah kecil.
        for (int r = 0; r < 3; r++)
        for (int c = 0; c < 3; c++)
        {
            float x = -4.4f + c * 3.2f;
            float z = -2.6f + r * 2.6f;
            Cyl(v, "BatangPohon", new Vector3(x, 0.9f, z),
                0.16f, 1.8f, DarkWood);
            Ball(v, "TajukPohon", new Vector3(x, 2.6f, z),
                 new Vector3(2.3f, 1.9f, 2.3f),
                 (r + c) % 2 == 0 ? leaf : leafLight);
            Ball(v, "TajukAtas", new Vector3(x + 0.5f, 3.4f, z - 0.3f),
                 new Vector3(1.5f, 1.2f, 1.5f), leafLight);
            for (int f = 0; f < 4; f++)
                Ball(v, "AlpukatGantung",
                     new Vector3(x - 0.8f + (f % 2) * 1.6f,
                                 1.95f + (f / 2) * 0.5f,
                                 z - 0.85f),
                     Vector3.one * 0.34f, fruit);
        }

        // Gudang panen kecil + peti alpukat di kanan.
        Box(v, "GudangPanen", new Vector3(4.3f, 1.5f, 2.6f),
            new Vector3(3f, 3f, 3.6f), Stucco);
        GableRoof(v, "AtapGudang", new Vector3(4.3f, 3f, 2.6f),
                  3.5f, 4f, 1f, Terracotta);
        Box(v, "PintuGudang", new Vector3(4.3f, 1.1f, 0.75f),
            new Vector3(1.4f, 2.2f, 0.14f), DarkWood);
        Crates(v, new Vector3(3.4f, 0.12f, -3.6f), 6);
        for (int i = 0; i < 4; i++)
            Ball(v, "AlpukatPeti",
                 new Vector3(3.7f + (i % 2) * 0.6f, 1.15f,
                             -3.5f + (i / 2) * 0.6f),
                 Vector3.one * 0.42f, fruit);
        Barrels(v, new Vector3(-5.2f, 0.12f, 3.9f), 3, Turquoise);
        Floodlight(v, new Vector3(5.4f, 0f, -4.4f));
        Sign(v, "HUERTA DE AGUACATE", new Vector3(-1.2f, 4.6f, -4.2f),
             7.6f, DarkWood, new Color(0.70f, 1f, 0.55f), 0.95f);
        Cyl(v, "TiangPapanKiri", new Vector3(-4.4f, 2.1f, -4.2f),
            0.09f, 4.2f, DarkWood);
        Cyl(v, "TiangPapanKanan", new Vector3(2f, 2.1f, -4.2f),
            0.09f, 4.2f, DarkWood);
        return SavePrefab(front.gameObject,
            "Assets/_Project/Prefabs/AvocadoOrchard.prefab",
            "AvocadoOrchard");
    }

    static GameObject BuildGasStationPrefab()
    {
        var front = MakeRoot("GasStation", "Gas Station",
                             FrontBusinessKind.GasStation, 1400, 70);
        var v = Child(front.transform, "ModelVisual", Vector3.zero).transform;
        Box(v, "PadAspal", new Vector3(0f, 0.07f, 0f),
            new Vector3(11.7f, 0.14f, 9.7f), Asphalt);
        for (int i = -1; i <= 1; i++)
            Box(v, "GarisParkir", new Vector3(i * 3.4f, 0.17f, -3.4f),
                new Vector3(0.18f, 0.05f, 2.6f), Yellow);

        // Toko minimarket di belakang.
        Box(v, "Toko", new Vector3(0f, 1.9f, 3.1f),
            new Vector3(9.6f, 3.8f, 3.4f), White);
        Box(v, "AtapToko", new Vector3(0f, 3.95f, 3.1f),
            new Vector3(10f, 0.3f, 3.8f), Red);
        for (int i = -1; i <= 1; i++)
            Box(v, "KacaToko", new Vector3(i * 3f, 1.7f, 1.35f),
                new Vector3(2.4f, 2.2f, 0.14f), WindowTeal);
        Sign(v, "GASOLINERA", new Vector3(0f, 4.7f, 1.5f), 6.4f,
             Red, Color.white, 1f);

        // Kanopi pompa di depan + 4 tiang.
        Box(v, "Kanopi", new Vector3(0f, 4.5f, -2.2f),
            new Vector3(10.4f, 0.35f, 4.6f), White);
        Box(v, "LisKanopi", new Vector3(0f, 4.28f, -4.42f),
            new Vector3(10.4f, 0.5f, 0.18f), Red);
        foreach (float x in new[] { -4.6f, 4.6f })
        foreach (float z in new[] { -4f, -0.5f })
            Cyl(v, "TiangKanopi", new Vector3(x, 2.2f, z),
                0.17f, 4.4f, Steel);
        // 3 pompa bensin merah-putih + selang hitam.
        for (int i = -1; i <= 1; i++)
        {
            float x = i * 3.2f;
            Box(v, "PulauPompa", new Vector3(x, 0.22f, -2.2f),
                new Vector3(1.7f, 0.3f, 1.1f), Concrete);
            Box(v, "Pompa", new Vector3(x, 1.25f, -2.2f),
                new Vector3(0.95f, 1.9f, 0.6f), Red);
            Box(v, "LayarPompa", new Vector3(x, 1.65f, -2.54f),
                new Vector3(0.65f, 0.55f, 0.08f), WindowWarm);
            Box(v, "PanelPompa", new Vector3(x, 0.95f, -2.54f),
                new Vector3(0.65f, 0.6f, 0.08f), White);
            Cyl(v, "SelangPompa", new Vector3(x + 0.58f, 1.15f, -2.2f),
                0.07f, 1.5f, Black);
        }
        // Totem harga di sudut depan kanan.
        Cyl(v, "TiangTotem", new Vector3(5.2f, 2.6f, -4.2f),
            0.13f, 5.2f, Steel);
        Box(v, "PapanHarga", new Vector3(5.2f, 5.6f, -4.2f),
            new Vector3(1.7f, 2.1f, 0.18f), Red);
        Sign(v, "24.50", new Vector3(5.2f, 5.35f, -4.32f), 1.5f,
             Black, new Color(0.45f, 1f, 0.55f), 0.7f);
        Barrels(v, new Vector3(-5.1f, 0.12f, 0.6f), 4, Red);
        Floodlight(v, new Vector3(-5.4f, 0f, -4.4f));
        return SavePrefab(front.gameObject,
            "Assets/_Project/Prefabs/GasStation.prefab", "GasStation");
    }

    static GameObject BuildTextilePrefab()
    {
        var front = MakeRoot("TextileFactory", "Textile Factory",
                             FrontBusinessKind.TextileFactory, 2200, 110);
        var v = Child(front.transform, "ModelVisual", Vector3.zero).transform;
        Box(v, "Pad", new Vector3(0f, 0.07f, 0f),
            new Vector3(11.7f, 0.14f, 9.7f), Concrete);

        // Aula pabrik + atap seng + cerobong.
        Box(v, "AulaPabrik", new Vector3(-0.6f, 2.4f, 1.4f),
            new Vector3(9.2f, 4.8f, 5.8f), Adobe);
        GableRoof(v, "AtapPabrik", new Vector3(-0.6f, 4.8f, 1.4f),
                  9.9f, 6.4f, 1.5f, Corrugated);
        Cyl(v, "Cerobong", new Vector3(3.6f, 4.6f, 3.4f),
            0.5f, 5.4f, Red);
        Cyl(v, "BibCerobong", new Vector3(3.6f, 7.35f, 3.4f),
            0.62f, 0.35f, Black);
        // Jendela pabrik berjajar + pintu roll.
        for (int i = 0; i < 4; i++)
            Box(v, "JendelaPabrik",
                new Vector3(-4.2f + i * 2.1f, 3.3f, -1.55f),
                new Vector3(1.5f, 1.2f, 0.14f), WindowTeal);
        Box(v, "PintuRoll", new Vector3(2.8f, 1.5f, -1.55f),
            new Vector3(2.6f, 3f, 0.16f), RollDoor);
        Sign(v, "TEXTILERA", new Vector3(-1.6f, 5.35f, -1.7f), 6.2f,
             Turquoise, Color.white, 1f);

        // Gulungan kain warna-warni di apron depan.
        Color[] fabricColors =
        {
            new Color(0.85f, 0.20f, 0.35f), new Color(0.15f, 0.55f, 0.85f),
            new Color(0.95f, 0.70f, 0.15f), new Color(0.25f, 0.70f, 0.35f),
            new Color(0.60f, 0.30f, 0.80f), new Color(0.95f, 0.45f, 0.15f),
        };
        for (int i = 0; i < 6; i++)
        {
            var fabric = Mat("Kain" + i, fabricColors[i], 0f, 0.55f);
            float x = -4.8f + (i % 3) * 1.5f;
            float z = -3.9f + (i / 3) * 1.3f;
            Cyl(v, "GulunganKain", new Vector3(x, 0.55f, z),
                0.5f, 1.1f, fabric);
            Cyl(v, "IntiKain", new Vector3(x, 1.14f, z),
                0.18f, 0.1f, Wood);
        }
        // Kain terbentang di jemuran samping.
        Cyl(v, "TiangJemuranKiri", new Vector3(4.9f, 1.4f, -3.9f),
            0.08f, 2.8f, Steel);
        Cyl(v, "TiangJemuranKanan", new Vector3(4.9f, 1.4f, -1.1f),
            0.08f, 2.8f, Steel);
        var cloth = Mat("KainJemuran", new Color(0.90f, 0.30f, 0.45f),
                        0f, 0.6f);
        Box(v, "KainTerbentang", new Vector3(4.9f, 2.05f, -2.5f),
            new Vector3(0.08f, 1.4f, 2.6f), cloth);
        Crates(v, new Vector3(-5.2f, 0.12f, 3.8f), 5);
        Barrels(v, new Vector3(5.1f, 0.12f, 3.9f), 3, Turquoise);
        Floodlight(v, new Vector3(-5.4f, 0f, -4.4f));
        Floodlight(v, new Vector3(5.4f, 0f, -4.4f));
        return SavePrefab(front.gameObject,
            "Assets/_Project/Prefabs/TextileFactory.prefab",
            "TextileFactory");
    }
}
