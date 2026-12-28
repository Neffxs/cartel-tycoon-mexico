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
/// Tahap 38: Pencucian Uang Kripto &amp; Rekening Offshore
/// (idempoten, tidak menjalankan setup tahap lain).
/// - Prefab Crypto Exchange &amp; Offshore Shell Office (menara
///   kaca fintech + annex shell + rak server + parabola uplink +
///   koin hologram), biaya setup endgame $25.000, ditambah ke
///   buildingOptions + tombol toolbar KRIPTO (13 tombol
///   dirapikan, listener lama utuh).
/// - CryptoOffshoreSystem + CryptoOffshoreUI (tombol KRIPTO +
///   panel + banner audit siber) di scene.
/// LaunderingBuilding/Laundromat lama tidak diubah sama sekali.
/// Batchmode: -executeMethod SetupTahap38.Run
/// </summary>
public static class SetupTahap38
{
    const string MainScene = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 38 Kripto Offshore")]
    public static void Run()
    {
        var office = BuildOfficePrefab();

        EditorSceneManager.OpenScene(MainScene);
        var placement =
            Object.FindFirstObjectByType<BuildingPlacementSystem>();

        var options = new List<GameObject>();
        if (placement.buildingOptions != null)
            foreach (var option in placement.buildingOptions)
                if (option != null) options.Add(option);
        string officeName =
            office.GetComponent<BuildingBase>().buildingName;
        int existing = -1;
        for (int i = 0; i < options.Count; i++)
        {
            var bb = options[i].GetComponent<BuildingBase>();
            if (bb != null && bb.buildingName == officeName)
                existing = i;
        }
        if (existing >= 0) options[existing] = office;
        else options.Add(office);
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

        // Toolbar: 13 tombol pilihan bangunan dirapikan ulang di
        // celah yang sama (antara kolom sistem kiri dan minimap).
        var canvas = Object.FindFirstObjectByType<Canvas>();
        string[] labels =
        {
            "FARM", "LAB", "GUDANG", "LAUNDRY", "EXPORT", "PACKING",
            "ALPUKAT", "BENSIN", "TEKSTIL", "PISTA", "HELIPAD",
            "COVE", "KRIPTO",
        };
        string[] buildings =
        {
            "Farm", "Lab", "Warehouse", "Laundromat", "Export Dock",
            "Packaging", "Avocado Orchard", "Gas Station",
            "Textile Factory", "Smuggling Airstrip",
            "Logistics Helipad", "Hidden Cove Dock",
            "Crypto & Offshore",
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
                    new Color(0.55f, 0.38f, 0.04f); // KRIPTO emas
                var text = go.GetComponentInChildren<Text>();
                if (text != null) text.text = labels[i];
                UnityEditor.Events.UnityEventTools
                    .AddIntPersistentListener(button.onClick,
                        placement.SelectBuilding, IndexOf(buildings[i]));
            }
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition =
                new Vector2(30f + (i - (labels.Length - 1) * 0.5f) * 54f,
                            150f);
            rect.sizeDelta = new Vector2(50f, 52f);
            var labelText = button.GetComponentInChildren<Text>();
            if (labelText != null) labelText.fontSize = 9;
            EditorUtility.SetDirty(button.gameObject);
        }

        // Sistem + UI kripto/offshore.
        var crypto = Ensure<CryptoOffshoreSystem>("Tahap38Crypto");
        crypto.Init();
        EditorUtility.SetDirty(crypto);
        var cryptoUi = Ensure<CryptoOffshoreUI>("Tahap38CryptoUI");
        cryptoUi.Init(canvas);
        cryptoUi.ClosePanel();
        EditorUtility.SetDirty(cryptoUi);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP38_OK saved=" + saved +
                  " options=" + placement.buildingOptions.Length +
                  " idxKripto=" + IndexOf("Crypto & Offshore") +
                  " biaya=$" +
                  office.GetComponent<BuildingBase>().buildCost +
                  " sistem=" + (crypto != null) +
                  " panelKripto=" + (cryptoUi.PanelRoot != null) +
                  " tombolKripto=" + (cryptoUi.ToggleRoot != null) +
                  " banner=" + (cryptoUi.BannerRoot != null));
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

    // ------------------------------------------------------------ kantor
    static GameObject BuildOfficePrefab()
    {
        var root = new GameObject("CryptoOffshoreOffice");
        var office = root.AddComponent<CryptoOffshoreBuilding>();
        office.buildingName = "Crypto & Offshore";
        office.buildCost = CryptoOffshoreSystem.SetupCost; // $25.000
        office.heatGeneratedPerTick = 0.02f;
        office.footprint = new Vector2(14f, 12f);
        office.labelHeight = 15.5f;
        office.convertInterval = 5f;
        office.amountPerCycle = 2500;
        office.conversionRate = 0.85f;
        office.heatPerCycle = 0.5f;
        office.auditInterval = 90f;
        office.auditHeatSpike = 12f;
        office.auditFreezeSeconds = 15f;

        var col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(14f, 8f, 12f);
        col.center = new Vector3(0f, 4f, 0f);
        var obstacle = root.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = new Vector3(14f, 8f, 12f);
        obstacle.center = new Vector3(0f, 4f, 0f);
        obstacle.carving = true;
        obstacle.carveOnlyStationary = false;

        var v = Child(root.transform, "ModelVisual", Vector3.zero)
            .transform;
        var glass = Mat("KacaFintech", new Color(0.08f, 0.30f, 0.38f),
                        0.35f, 0.85f, new Color(0.02f, 0.10f, 0.12f));
        var glassLight = Mat("KacaFintechTerang",
                             new Color(0.25f, 0.62f, 0.70f),
                             0.3f, 0.85f,
                             new Color(0.05f, 0.22f, 0.25f));
        var darkFrame = Mat("RangkaFintech",
                            new Color(0.10f, 0.11f, 0.13f), 0.5f, 0.5f);
        var gold = Mat("EmasKripto", new Color(0.98f, 0.72f, 0.14f),
                       0.65f, 0.55f, new Color(0.55f, 0.34f, 0.03f));
        var serverDark = Mat("RakServer",
                             new Color(0.14f, 0.15f, 0.18f), 0.4f, 0.45f);

        // Pad beton + plaza depan + jalur kabel ke jalan.
        Box(v, "PadKantor", new Vector3(0f, 0.07f, 0f),
            new Vector3(13.7f, 0.14f, 11.7f), Concrete);
        Box(v, "PlazaDepan", new Vector3(0f, 0.16f, -4.9f),
            new Vector3(9f, 0.1f, 1.8f), Asphalt);
        Box(v, "JalurKabel", new Vector3(5.9f, 0.17f, 0f),
            new Vector3(0.5f, 0.08f, 11f), NeonCyan);

        // Menara kaca utama (barat): badan + lantai kaca terang
        // bergantian + rangka vertikal + mahkota emas.
        var tower = Child(v, "MenaraKaca", new Vector3(-2.6f, 0f, 0.6f))
            .transform;
        Box(tower, "BadanMenara", new Vector3(0f, 5f, 0f),
            new Vector3(6.4f, 10f, 6.4f), glass);
        for (int f = 0; f < 5; f++)
            Box(tower, "LantaiKaca", new Vector3(0f, 1.4f + f * 1.9f, -3.24f),
                new Vector3(5.8f, 1.15f, 0.1f),
                f % 2 == 0 ? glassLight : WindowTeal);
        foreach (float sx in new[] { -3.25f, 3.25f })
            Box(tower, "RangkaSudut", new Vector3(sx, 5f, -3.25f),
                new Vector3(0.28f, 10.1f, 0.28f), darkFrame);
        Box(tower, "MahkotaEmas", new Vector3(0f, 10.25f, 0f),
            new Vector3(6.9f, 0.5f, 6.9f), gold);
        Box(tower, "AtapMenara", new Vector3(0f, 10.65f, 0f),
            new Vector3(6.2f, 0.3f, 6.2f), darkFrame);
        Sign(tower, "CRYPTO OFFSHORE", new Vector3(0f, 8.9f, -3.45f),
             6.2f, Black, new Color(1f, 0.82f, 0.30f), 1f);
        // Lobi kaca + pintu + kanopi emas.
        Box(tower, "LobiKaca", new Vector3(0f, 1.1f, -3.5f),
            new Vector3(4.6f, 2.2f, 0.7f), glassLight);
        Box(tower, "PintuLobi", new Vector3(0f, 0.95f, -3.9f),
            new Vector3(1.8f, 1.9f, 0.12f), darkFrame);
        Box(tower, "KanopiEmas", new Vector3(0f, 2.45f, -3.95f),
            new Vector3(5.4f, 0.18f, 1.4f), gold);

        // Annex shell office (timur): kantor cangkang rendah +
        // papan nama perusahaan samaran + jendela hangat.
        var annex = Child(v, "AnnexShell", new Vector3(3.9f, 0f, 1.6f))
            .transform;
        Box(annex, "BadanAnnex", new Vector3(0f, 2f, 0f),
            new Vector3(5.2f, 4f, 5.6f), Stucco);
        Box(annex, "AtapAnnex", new Vector3(0f, 4.2f, 0f),
            new Vector3(5.7f, 0.4f, 6.1f), darkFrame);
        foreach (float wx in new[] { -1.5f, 0f, 1.5f })
            Box(annex, "JendelaAnnex", new Vector3(wx, 2.6f, -2.86f),
                new Vector3(1.1f, 1.2f, 0.12f), WindowWarm);
        Box(annex, "PintuAnnex", new Vector3(0f, 1f, -2.86f),
            new Vector3(1.3f, 2f, 0.14f), DarkWood);
        Sign(annex, "SHELL HOLDINGS", new Vector3(0f, 3.75f, -2.95f),
             4.8f, Black, new Color(0.55f, 0.95f, 1f), 0.8f);

        // Rak server di atap annex: deretan kabinet + lampu status
        // berkedip (LampuServer*, dianimasikan bangunan).
        for (int i = 0; i < 4; i++)
        {
            float x = 2.1f + i * 1.25f;
            Box(v, "KabinetServer", new Vector3(x, 5.15f, 2.6f),
                new Vector3(1.05f, 1.5f, 0.8f), serverDark);
            for (int r = 0; r < 3; r++)
                Box(v, "LampuServer" + i + "_" + r,
                    new Vector3(x, 4.75f + r * 0.42f, 2.16f),
                    new Vector3(0.55f, 0.16f, 0.1f),
                    r == 1 ? NeonPink : NeonCyan);
        }
        // Unit AC + panel surya miring di atap annex.
        Box(v, "UnitAC", new Vector3(5.6f, 4.75f, -0.4f),
            new Vector3(1.5f, 0.7f, 1.2f), Steel);
        Box(v, "PanelSurya", new Vector3(3.2f, 4.85f, -0.6f),
            new Vector3(3.2f, 0.12f, 1.9f), glass,
            new Vector3(-16f, 0f, 0f));

        // Parabola uplink offshore di atap menara (DishPutar
        // berputar) + tiang antena + beacon audit.
        Cyl(v, "TiangDish", new Vector3(-4.4f, 11.5f, 2.4f),
            0.14f, 1.6f, Steel);
        var dish = Child(v, "DishPutar", new Vector3(-4.4f, 12.35f, 2.4f))
            .transform;
        Ball(dish, "PiringDish", new Vector3(0f, 0.25f, 0.35f),
             new Vector3(2.4f, 2.4f, 0.8f), White);
        Cyl(dish, "LenganDish", new Vector3(0f, 0.25f, 1.05f),
            0.06f, 1.3f, Steel, new Vector3(90f, 0f, 0f));
        Ball(dish, "UjungDish", new Vector3(0f, 0.25f, 1.65f),
             Vector3.one * 0.34f, NeonCyan);
        Cyl(v, "TiangAntena", new Vector3(-0.8f, 12.4f, 2.8f),
            0.08f, 3.4f, Steel);
        Ball(v, "BeaconAudit", new Vector3(-0.8f, 14.25f, 2.8f),
             Vector3.one * 0.5f,
             Mat("BeaconAuditMerah", new Color(1f, 0.2f, 0.15f),
                 0f, 0.5f, new Color(2.4f, 0.3f, 0.2f)));

        // Koin hologram emas melayang di atas plaza (KoinHolo
        // berputar + naik-turun, simbol $ dua sisi).
        var coin = Child(v, "KoinHolo", new Vector3(2.8f, 12.6f, -2.6f))
            .transform;
        Cyl(coin, "BadanKoin", Vector3.zero, 1.35f, 0.32f, gold,
            new Vector3(90f, 0f, 0f));
        foreach (float sz in new[] { -0.22f, 0.22f })
        {
            var textGo = Child(coin, "SimbolKoin",
                               new Vector3(0f, 0f, sz));
            if (sz > 0f)
                textGo.transform.localRotation =
                    Quaternion.Euler(0f, 180f, 0f);
            var tm = textGo.AddComponent<TextMesh>();
            tm.text = "$";
            tm.fontSize = 96;
            tm.characterSize = 0.16f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = new Color(0.35f, 0.22f, 0.02f);
        }

        // Parkir eksekutif + mobil mewah sederhana + palem plaza.
        Box(v, "ParkirKantor", new Vector3(4.2f, 0.16f, -4.4f),
            new Vector3(5.2f, 0.1f, 2.4f), Asphalt);
        var car = Child(v, "MobilEksekutif",
                        new Vector3(4.2f, 0f, -4.4f)).transform;
        Box(car, "BadanMobil", new Vector3(0f, 0.55f, 0f),
            new Vector3(3.4f, 0.65f, 1.6f), Black);
        Box(car, "KabinMobil", new Vector3(-0.2f, 1.05f, 0f),
            new Vector3(1.9f, 0.55f, 1.45f), glass);
        foreach (float wx in new[] { -1.25f, 1.25f })
        foreach (float wz in new[] { -0.82f, 0.82f })
            Cyl(car, "RodaMobil", new Vector3(wx, 0.34f, wz),
                0.34f, 0.22f, Black, new Vector3(90f, 0f, 0f));
        External(v, "palm", 6f, new Vector3(-6.2f, 0f, -4.8f), 20f);
        External(v, "palm", 5.5f, new Vector3(6.4f, 0f, 4.9f), -35f);
        Floodlight(v, new Vector3(-6.4f, 0f, 5.2f));
        Floodlight(v, new Vector3(6.4f, 0f, -5.2f));

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root,
            "Assets/_Project/Prefabs/CryptoOffshoreOffice.prefab");
        Bounds b = Measure(root);
        Debug.Log("TAHAP38_PREFAB CryptoOffshoreOffice bounds=" +
                  b.size.ToString("F1") + " renderers=" +
                  root.GetComponentsInChildren<Renderer>().Length);
        Object.DestroyImmediate(root);
        return prefab;
    }
}
