using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;

/// <summary>
/// Tahap 10: ekspansi wilayah di peta 800x800 (10 region).
/// Valle Inicial terbuka; 9 region lain terkunci: border tint merah +
/// rangka menyala + marker melayang harga unlock. Di balik kunci sudah
/// terpasang launderette kota netral (prefab Laundromat) + airstrip
/// penyelundupan (runway + hangar + pesawat), tersembunyi sampai unlock.
/// Idempoten: root lama "TerritoriesTahap10" dibuang lalu dibangun ulang.
/// Tidak menjalankan setup tahap lain.
/// </summary>
public static class SetupTahap10
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    // Harga unlock bertingkat dari Valle Inicial (blueprint: 5rb/12rb/25rb,
    // lalu naik). Urutan sama dengan SetupWorldMap800.Regions.
    static readonly int[] Prices =
    {
        75000,  // Frontera Oeste
        40000,  // Paso Fronterizo
        100000, // Mesa Alta
        12000,  // Costa Esmeralda
        0,      // Valle Inicial (terbuka)
        5000,   // Llanos del Centro
        130000, // Sierra Seca
        25000,  // Bahia del Sur
        55000,  // Rio del Sur
        170000, // Canon Rojo
    };

    [MenuItem("GameTycoon/Setup Tahap 10 Territories")]
    public static void Run()
    {
        EditorSceneManager.OpenScene(ScenePath);

        var old = GameObject.Find("TerritoriesTahap10");
        if (old != null) Object.DestroyImmediate(old);
        var oldMgr = Object.FindFirstObjectByType<TerritoryManager>();
        if (oldMgr != null) Object.DestroyImmediate(oldMgr.gameObject);

        var laundromat = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/Laundromat.prefab");

        var root = new GameObject("TerritoriesTahap10");
        var mgrGo = new GameObject("TerritoryManager");
        var mgr = mgrGo.AddComponent<TerritoryManager>();
        mgr.viewCamera = Camera.main;

        var regions = SetupWorldMap800.Regions;
        mgr.regions = new TerritoryManager.RegionInfo[regions.Length];
        int locked = 0, reveals = 0;

        for (int i = 0; i < regions.Length; i++)
        {
            var r = regions[i];
            bool startOpen = r.Name == "Valle Inicial";
            var info = new TerritoryManager.RegionInfo
            {
                regionName = r.Name,
                center = r.Center,
                half = r.Half,
                unlockPrice = Prices[i],
                unlocked = startOpen,
            };
            mgr.regions[i] = info;
            if (startOpen) continue;
            locked++;

            info.borderRoot = BuildBorder(root.transform, r);
            info.markerRoot = BuildMarker(root.transform, r, i, Prices[i]);
            info.revealRoot = BuildReveal(root.transform, r, laundromat);
            reveals++;
        }

        mgr.ApplyStates();
        EditorUtility.SetDirty(mgr);
        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), ScenePath);
        AssetDatabase.SaveAssets();

        string priceList = "";
        for (int i = 0; i < regions.Length; i++)
            priceList += regions[i].Name + "=" +
                         (mgr.regions[i].unlocked ? "TERBUKA" : "$" + Prices[i]) +
                         (i < regions.Length - 1 ? ", " : "");
        Debug.Log("TAHAP10_OK saved=" + saved + " regions=" + regions.Length +
                  " locked=" + locked + " reveals=" + reveals +
                  " harga: " + priceList);
    }

    static GameObject Child(Transform parent, string name, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        return go;
    }

    static GameObject BuildBorder(Transform parent, SetupWorldMap800.Region r)
    {
        var root = Child(parent, "Border_" + r.Name,
                         new Vector3(r.Center.x, 0f, r.Center.y));

        // Tint merah transparan menutupi zona bangun.
        var tintMat = BuildingKit.Mat("TerritoryTint",
            new Color(0.85f, 0.15f, 0.12f, 0.26f), 0f, 0.1f);
        var tint = GameObject.CreatePrimitive(PrimitiveType.Plane);
        tint.name = "TintTerkunci";
        tint.transform.SetParent(root.transform, false);
        tint.transform.localPosition = new Vector3(0f, 0.55f, 0f);
        tint.transform.localScale = new Vector3(
            r.Half.x * 2f / 10f, 1f, r.Half.y * 2f / 10f);
        tint.GetComponent<Renderer>().sharedMaterial = tintMat;
        Object.DestroyImmediate(tint.GetComponent<Collider>());

        // Rangka border menyala di tepi zona + tiang sudut.
        var edgeMat = BuildingKit.Mat("TerritoryEdge",
            new Color(0.9f, 0.25f, 0.1f), 0f, 0.4f,
            new Color(1f, 0.3f, 0.08f) * 1.6f);
        float hx = r.Half.x, hz = r.Half.y;
        BuildingKit.Box(root.transform, "BorderUtara",
            new Vector3(0f, 0.9f, hz), new Vector3(hx * 2f, 1.8f, 1.2f), edgeMat);
        BuildingKit.Box(root.transform, "BorderSelatan",
            new Vector3(0f, 0.9f, -hz), new Vector3(hx * 2f, 1.8f, 1.2f), edgeMat);
        BuildingKit.Box(root.transform, "BorderTimur",
            new Vector3(hx, 0.9f, 0f), new Vector3(1.2f, 1.8f, hz * 2f), edgeMat);
        BuildingKit.Box(root.transform, "BorderBarat",
            new Vector3(-hx, 0.9f, 0f), new Vector3(1.2f, 1.8f, hz * 2f), edgeMat);
        foreach (Vector2 c in new[] { new Vector2(-hx, -hz), new Vector2(hx, -hz),
                                      new Vector2(-hx, hz), new Vector2(hx, hz) })
        {
            BuildingKit.Cyl(root.transform, "TiangSudut",
                new Vector3(c.x, 4f, c.y), 0.7f, 8f, edgeMat);
            BuildingKit.Ball(root.transform, "BolaSudut",
                new Vector3(c.x, 8.6f, c.y), new Vector3(2.2f, 2.2f, 2.2f),
                BuildingKit.Yellow);
        }
        return root;
    }

    static GameObject BuildMarker(Transform parent, SetupWorldMap800.Region r,
                                  int index, int price)
    {
        var root = Child(parent, "MarkerUnlock_" + r.Name,
                         new Vector3(r.Center.x, 16f, r.Center.y));
        var marker = root.AddComponent<TerritoryMarker>();
        marker.regionIndex = index;
        var col = root.AddComponent<BoxCollider>();
        col.size = new Vector3(40f, 16f, 6f);
        col.isTrigger = true;

        BuildingKit.Box(root.transform, "PapanUnlock", Vector3.zero,
                        new Vector3(38f, 11f, 0.6f), BuildingKit.Black);
        BuildingKit.Box(root.transform, "BingkaiEmas", new Vector3(0f, 5.8f, 0f),
                        new Vector3(39f, 0.7f, 0.7f), BuildingKit.Yellow);
        BuildingKit.Box(root.transform, "BingkaiEmasBawah",
                        new Vector3(0f, -5.8f, 0f),
                        new Vector3(39f, 0.7f, 0.7f), BuildingKit.Yellow);
        // Gembok sederhana di atas papan.
        BuildingKit.Box(root.transform, "Gembok", new Vector3(0f, 8.6f, 0f),
                        new Vector3(4.4f, 3.6f, 1.2f), BuildingKit.Yellow);
        BuildingKit.Cyl(root.transform, "LengkungGembok",
                        new Vector3(0f, 11f, 0f), 1.7f, 0.7f,
                        BuildingKit.Steel, new Vector3(90f, 0f, 0f));

        SignText(root.transform, "TERKUNCI", new Vector3(0f, 3.4f, -0.45f),
                 2.6f, new Color(1f, 0.45f, 0.3f));
        SignText(root.transform, r.Name.ToUpperInvariant(),
                 new Vector3(0f, 0.2f, -0.45f), 2.9f, Color.white);
        SignText(root.transform, "BUKA $" + price.ToString("N0"),
                 new Vector3(0f, -3.4f, -0.45f), 3.1f,
                 new Color(1f, 0.85f, 0.35f));
        return root;
    }

    static void SignText(Transform parent, string text, Vector3 pos,
                         float height, Color color)
    {
        var go = Child(parent, "Teks_" + text, Vector3.zero);
        go.transform.localPosition = pos;
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 72;
        tm.characterSize = height / 7.2f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = color;
    }

    static GameObject BuildReveal(Transform parent, SetupWorldMap800.Region r,
                                  GameObject laundromatPrefab)
    {
        var root = Child(parent, "Ungkap_" + r.Name,
                         new Vector3(r.Center.x, 0f, r.Center.y));

        // Sudut berlawanan kota netral (kota di sudut menghadap pusat peta).
        float sx = r.Center.x < 0 ? -1f : 1f;
        float sz = r.Center.y < 0 ? -1f : 1f;

        // --- Launderette kota netral (beroperasi setelah unlock).
        if (laundromatPrefab != null)
        {
            var laundry = (GameObject)PrefabUtility.InstantiatePrefab(
                laundromatPrefab, root.transform);
            laundry.name = "Launderette_" + r.Name;
            laundry.transform.localPosition = new Vector3(
                sx * (r.Half.x - 20f), 0f, sz * (r.Half.y - 20f));
            var bb = laundry.GetComponent<BuildingBase>();
            if (bb != null)
            {
                bb.buildingName = "Launderette " + r.Name;
                bb.enabled = false; // diaktifkan TerritoryManager saat unlock
            }
        }

        // --- Airstrip penyelundupan kapasitas besar di tepi jauh dari kota.
        var strip = Child(root.transform, "Airstrip_" + r.Name, Vector3.zero);
        strip.transform.localPosition = new Vector3(0f, 0f, -sz * (r.Half.y - 18f));
        float runwayLen = Mathf.Min(120f, r.Half.x * 2f - 30f);
        BuildingKit.Box(strip.transform, "Runway", new Vector3(0f, 0.18f, 0f),
                        new Vector3(runwayLen, 0.36f, 15f), BuildingKit.Asphalt);
        for (float x = -runwayLen * 0.5f + 6f; x < runwayLen * 0.5f - 4f; x += 12f)
            BuildingKit.Box(strip.transform, "MarkaRunway",
                new Vector3(x, 0.42f, 0f), new Vector3(6f, 0.08f, 0.9f),
                BuildingKit.White);
        // Hangar + menara kecil + pesawat + kontainer.
        var hangar = Child(strip.transform, "Hangar", Vector3.zero);
        hangar.transform.localPosition = new Vector3(
            -runwayLen * 0.5f + 14f, 0f, sz * 17f);
        BuildingKit.Box(hangar.transform, "BadanHangar", new Vector3(0f, 4.5f, 0f),
                        new Vector3(24f, 9f, 16f), BuildingKit.Corrugated);
        BuildingKit.GableRoof(hangar.transform, "AtapHangar",
                              new Vector3(0f, 9f, 0f), 25f, 17f, 3.4f,
                              BuildingKit.Terracotta);
        BuildingKit.Box(hangar.transform, "MulutHangar",
                        new Vector3(0f, 4f, -sz * 8.2f),
                        new Vector3(18f, 8f, 0.4f), BuildingKit.Black);
        BuildingKit.Sign(hangar.transform, "PISTA SECRETA",
                         new Vector3(0f, 11.6f, -sz * 8.4f), 20f,
                         BuildingKit.Black, new Color(1f, 0.85f, 0.4f), 2.4f);
        BuildingKit.External(strip.transform, "airplane", 15f,
                             new Vector3(runwayLen * 0.28f, 0.2f, 0f), 90f);
        BuildingKit.External(strip.transform, "pickup", 5.2f,
                             new Vector3(runwayLen * 0.5f - 10f, 0f, sz * 13f), 0f);
        BuildingKit.Crates(strip.transform,
                           new Vector3(runwayLen * 0.5f - 18f, 0f, sz * 13f), 6);
        BuildingKit.Barrels(strip.transform,
                            new Vector3(-runwayLen * 0.5f + 30f, 0f, sz * 13f),
                            4, BuildingKit.Red);

        root.SetActive(false);
        return root;
    }
}
