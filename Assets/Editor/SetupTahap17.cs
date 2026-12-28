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
/// Tahap 17: penyelundupan &amp; penyamaran komoditas legal
/// (idempoten, tidak menjalankan setup tahap lain).
/// - Prefab PackagingAndConcealment "Packaging" (pabrik pengemasan
///   EMPAQUE: peti alpukat, kaleng kopi, suku cadang, conveyor).
/// - Prefab ditambah ke buildingOptions + tombol toolbar PACKING
///   (6 tombol dirapikan ulang, listener lama dipertahankan).
/// - GO "Tahap17Concealment": ConcealmentSystem + ConcealmentUI
///   (panel SAMARAN). Rantai kurir Lab/Warehouse -> Packaging ->
///   Export Dock dan inspeksi checkpoint ada di script runtime;
///   keadaan disimpan SaveLoadManager ke save JSON yang sama.
/// Batchmode: -executeMethod SetupTahap17.Run
/// </summary>
public static class SetupTahap17
{
    const string MainScene = "Assets/Scenes/Main.unity";
    const string PrefabPath =
        "Assets/_Project/Prefabs/PackagingAndConcealment.prefab";

    [MenuItem("GameTycoon/Setup Tahap 17 Penyamaran Komoditas")]
    public static void Run()
    {
        GameObject prefab = BuildPackagingPrefab();

        EditorSceneManager.OpenScene(MainScene);
        var placement =
            Object.FindFirstObjectByType<BuildingPlacementSystem>();

        // buildingOptions: tambah Packaging bila belum ada.
        var options = new List<GameObject>();
        if (placement.buildingOptions != null)
            options.AddRange(placement.buildingOptions);
        bool hasPackaging = false;
        foreach (var option in options)
        {
            var bb = option != null
                ? option.GetComponent<BuildingBase>() : null;
            if (bb != null && bb.buildingName == "Packaging")
                hasPackaging = true;
        }
        if (!hasPackaging) options.Add(prefab);
        placement.buildingOptions = options.ToArray();
        int packagingIndex = options.Count - 1;
        for (int i = 0; i < options.Count; i++)
        {
            var bb = options[i].GetComponent<BuildingBase>();
            if (bb != null && bb.buildingName == "Packaging")
                packagingIndex = i;
        }
        EditorUtility.SetDirty(placement);

        // Toolbar: tombol PACKING + rapikan 6 tombol pilihan.
        var canvas = Object.FindFirstObjectByType<Canvas>();
        string[] labels =
            { "FARM", "LAB", "GUDANG", "LAUNDRY", "EXPORT", "PACKING" };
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
                // Kloning tombol EXPORT sebagai templat gaya, lalu
                // ganti label/warna/listener jadi PACKING.
                var template =
                    canvas.transform.Find("TombolPilihEXPORT");
                var go = Object.Instantiate(template.gameObject,
                                            canvas.transform);
                go.name = "TombolPilih" + labels[i];
                button = go.GetComponent<Button>();
                button.onClick = new Button.ButtonClickedEvent();
                go.GetComponent<Image>().color =
                    new Color(0.16f, 0.48f, 0.20f);
                var text = go.GetComponentInChildren<Text>();
                if (text != null) text.text = labels[i];
                UnityEditor.Events.UnityEventTools
                    .AddIntPersistentListener(button.onClick,
                        placement.SelectBuilding, packagingIndex);
            }
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            // 6 tombol dirampingkan agar PACKING tidak tertutup
            // panel minimap di kanan bawah.
            rect.anchoredPosition =
                new Vector2((i - (labels.Length - 1) * 0.5f) * 132f,
                            150f);
            rect.sizeDelta = new Vector2(124f, 64f);
            var labelText = button.GetComponentInChildren<Text>();
            if (labelText != null) labelText.fontSize = 22;
            EditorUtility.SetDirty(button.gameObject);
        }

        // Manager + UI penyamaran.
        var old = GameObject.Find("Tahap17Concealment");
        if (old != null) Object.DestroyImmediate(old);
        var go2 = new GameObject("Tahap17Concealment");
        var system = go2.AddComponent<ConcealmentSystem>();
        var ui = go2.AddComponent<ConcealmentUI>();
        system.Init();
        ui.Init(canvas);
        EditorUtility.SetDirty(go2);

        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP17_OK saved=" + saved +
                  " options=" + placement.buildingOptions.Length +
                  " packagingIndex=" + packagingIndex +
                  " cover=" + system.SelectedCover +
                  " ratingAlpukat=" +
                  ConcealmentSystem.RatingFor(CoverKind.AvocadoCrates, 1) +
                  " ratingKopi=" +
                  ConcealmentSystem.RatingFor(CoverKind.CoffeeCans, 1) +
                  " ratingSukuCadang=" +
                  ConcealmentSystem.RatingFor(CoverKind.AutoParts, 1) +
                  " ratingTanpaSamaran=" +
                  ConcealmentSystem.UnpackedRating +
                  " panel=" + (ui.PanelRoot != null) +
                  " toggle=" + (ui.ToggleRoot != null));
    }

    // ------------------------------------------------------------ prefab
    static GameObject BuildPackagingPrefab()
    {
        var root = new GameObject("PackagingAndConcealment");
        var pack = root.AddComponent<PackagingAndConcealment>();
        pack.buildingName = "Packaging";
        pack.buildCost = 900;
        pack.heatGeneratedPerTick = 0.03f;
        pack.footprint = new Vector2(12f, 10f);
        pack.labelHeight = 10f;
        pack.packInterval = 1.4f;
        pack.inputCapacity = 24;
        pack.outputCapacity = 20;

        var col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(12f, 6f, 10f);
        col.center = new Vector3(0f, 3f, 0f);
        var obstacle = root.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.size = new Vector3(12f, 6f, 10f);
        obstacle.center = new Vector3(0f, 3f, 0f);
        obstacle.carving = true;
        obstacle.carveOnlyStationary = false;

        var v = Child(root.transform, "ModelVisual", Vector3.zero).transform;
        Box(v, "Pad", new Vector3(0f, 0.07f, 0f),
            new Vector3(11.7f, 0.14f, 9.7f), Concrete);
        Box(v, "ApronBay", new Vector3(0f, 0.16f, -3.7f),
            new Vector3(11f, 0.08f, 2.2f), Asphalt);
        for (int i = -1; i <= 1; i++)
            Box(v, "GarisBay", new Vector3(i * 3.4f, 0.22f, -3.7f),
                new Vector3(0.18f, 0.04f, 2f), Yellow);

        // Aula pengemasan utama + atap seng + parapet turquoise.
        Box(v, "AulaUtama", new Vector3(-0.8f, 2.1f, 1.2f),
            new Vector3(8.6f, 4.2f, 5.6f), Stucco);
        GableRoof(v, "AtapAula", new Vector3(-0.8f, 4.2f, 1.2f),
                  9.3f, 6.2f, 1.4f, Corrugated);
        Box(v, "Parapet", new Vector3(-0.8f, 4.35f, -1.65f),
            new Vector3(8.9f, 0.4f, 0.5f), Turquoise);
        // Annex kantor kanan.
        Box(v, "Annex", new Vector3(4.2f, 1.6f, 1.6f),
            new Vector3(2.8f, 3.2f, 4.2f), Adobe);
        GableRoof(v, "AtapAnnex", new Vector3(4.2f, 3.2f, 1.6f),
                  3.2f, 4.6f, 1f, Terracotta);
        Box(v, "JendelaAnnex", new Vector3(4.2f, 1.9f, -0.55f),
            new Vector3(1.5f, 0.9f, 0.12f), WindowWarm);

        // Pintu roll ganda + kanopi + jendela menyala.
        foreach (float x in new[] { -3.4f, -0.2f })
        {
            Box(v, "PintuRoll", new Vector3(x, 1.5f, -1.68f),
                new Vector3(2.4f, 3f, 0.16f), RollDoor);
            Box(v, "HazardPintu", new Vector3(x, 3.18f, -1.72f),
                new Vector3(2.7f, 0.34f, 0.14f), Hazard);
        }
        Box(v, "KanopiBay", new Vector3(-1.8f, 3.55f, -2.5f),
            new Vector3(7.4f, 0.14f, 1.9f), Corrugated,
            new Vector3(10f, 0f, 0f));
        Box(v, "JendelaAula", new Vector3(2.6f, 3f, -1.68f),
            new Vector3(1.6f, 0.85f, 0.12f), WindowTeal);

        // Conveyor keluar dari pintu kanan menuju apron.
        var belt = Child(v, "Conveyor", new Vector3(2.6f, 0f, -2.9f));
        Box(belt.transform, "SabukConveyor", new Vector3(0f, 0.95f, 0f),
            new Vector3(1.1f, 0.16f, 3.4f), Black);
        foreach (float z in new[] { -1.5f, 0f, 1.5f })
            foreach (float x in new[] { -0.45f, 0.45f })
                Cyl(belt.transform, "KakiConveyor",
                    new Vector3(x, 0.45f, z), 0.07f, 0.9f, Steel);
        for (int i = 0; i < 3; i++)
            Box(belt.transform, "PetiConveyor",
                new Vector3(0f, 1.35f, -1.2f + i * 1.15f),
                new Vector3(0.85f, 0.65f, 0.85f), Wood);

        // Peti alpukat: peti kayu + buah hijau menumpuk (kiri depan).
        var avocado = Mat("Avocado", new Color(0.22f, 0.55f, 0.18f),
                          0f, 0.35f);
        var avocadoLight = Mat("AvocadoMuda",
                               new Color(0.45f, 0.72f, 0.25f), 0f, 0.35f);
        for (int c = 0; c < 4; c++)
        {
            float x = -5f + (c % 2) * 1.35f;
            float z = -3.9f + (c / 2) * 1.3f;
            Box(v, "PetiAlpukat", new Vector3(x, 0.45f, z),
                new Vector3(1.2f, 0.65f, 1.2f), Wood);
            for (int i = 0; i < 4; i++)
                Ball(v, "Alpukat",
                     new Vector3(x - 0.28f + (i % 2) * 0.56f, 0.92f,
                                 z - 0.28f + (i / 2) * 0.56f),
                     Vector3.one * 0.5f,
                     i % 2 == 0 ? avocado : avocadoLight);
        }

        // Kaleng kopi: drum cokelat berlabel krem (tengah depan).
        var coffee = Mat("Coffee", new Color(0.36f, 0.20f, 0.10f),
                         0.25f, 0.45f);
        var coffeeLabel = Mat("CoffeeLabel",
                              new Color(0.92f, 0.82f, 0.60f), 0f, 0.4f);
        for (int i = 0; i < 6; i++)
        {
            float x = -1.6f + (i % 3) * 0.85f;
            float z = -4.15f + (i / 3) * 0.85f;
            Cyl(v, "KalengKopi", new Vector3(x, 0.55f, z),
                0.34f, 1.1f, coffee);
            Cyl(v, "LabelKopi", new Vector3(x, 0.62f, z),
                0.355f, 0.42f, coffeeLabel);
            Cyl(v, "TutupKopi", new Vector3(x, 1.14f, z),
                0.36f, 0.09f, Steel);
        }

        // Suku cadang: tumpukan ban + peti baja + gir (kanan depan).
        for (int s = 0; s < 3; s++)
        {
            Cyl(v, "Ban", new Vector3(4.9f, 0.28f + s * 0.52f, -3.6f),
                0.52f, 0.48f, Black);
            Cyl(v, "VelgBan", new Vector3(4.9f, 0.28f + s * 0.52f, -3.6f),
                0.26f, 0.5f, Steel);
        }
        Box(v, "PetiSukuCadang", new Vector3(3.6f, 0.5f, -4.1f),
            new Vector3(1.3f, 0.85f, 1.1f), Steel);
        Cyl(v, "Gir", new Vector3(3.6f, 1.15f, -4.1f),
            0.42f, 0.22f, Yellow);

        Crates(v, new Vector3(-5.1f, 0.12f, 3.6f), 5);
        Barrels(v, new Vector3(5f, 0.12f, 3.8f), 4, Turquoise);
        Floodlight(v, new Vector3(-5.4f, 0f, -4.4f));
        Floodlight(v, new Vector3(5.4f, 0f, -4.4f));
        External(v, "palm", 2f, new Vector3(-5.2f, 0.12f, 4.3f), 40f);
        Sign(v, "EMPAQUE", new Vector3(-0.8f, 4.95f, -1.8f), 5.2f,
             DarkWood, new Color(0.65f, 0.95f, 0.55f), 0.9f);
        Sign(v, "ALPUKAT - KOPI - SUKU CADANG",
             new Vector3(-0.8f, 3.95f, -1.82f), 6.4f, Black,
             new Color(1f, 0.88f, 0.55f), 0.55f);

        GameObject prefab =
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Bounds b = Measure(root);
        Debug.Log("TAHAP17_PREFAB Packaging footprint=12x10 bounds=" +
                  b.size.ToString("F1") + " cost=" + pack.buildCost +
                  " renderers=" +
                  root.GetComponentsInChildren<Renderer>().Length);
        Object.DestroyImmediate(root);
        return prefab;
    }
}
