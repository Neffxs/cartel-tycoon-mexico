using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pasang model HD CC0/CC-BY (ExternalAssets/HD_Models) ke prefab
/// bangunan/kendaraan + lingkungan scene Main (pelabuhan, mesa,
/// kota netral, scatter). Visual-only: collider/NavMeshObstacle/
/// script root tidak disentuh, renderer primitif lama disembunyikan
/// (referensi pivot/sign tetap hidup), model HD tanpa collider.
/// Scene tetap YAML, NavMesh tetap aset eksternal.
/// Batchmode: -executeMethod SetupHDModels.Run -quit
/// </summary>
public static class SetupHDModels
{
    const string HD = "Assets/_Project/ExternalAssets/HD_Models/";
    const string MatDir = HD + "Materials_HD";
    static readonly Dictionary<string, Material> MatCache =
        new Dictionary<string, Material>();
    static int _placed, _pink;

    struct Spec
    {
        public string file; public float size; public float yaw;
        public Vector3 offset; public float maxHeight;
        public Spec(string f, float s, float y = 0f,
            Vector3 o = default, float mh = 0f)
        { file = f; size = s; yaw = y; offset = o; maxHeight = mh; }
    }

    // size = faktor terhadap footprint.x bangunan
    static readonly Dictionary<string, Spec[]> Buildings =
        new Dictionary<string, Spec[]>
    {
        ["Farm"] = new[] { new Spec("greenhouse_cidade", 0.98f) },
        ["Lab"] = new[] { new Spec("factory_cidade", 0.9f),
            new Spec("chemical_tank_kenney", 0.42f, 0,
                new Vector3(0.32f, 0, -0.3f)) },
        ["Warehouse"] = new[] { new Spec("warehouse_cidade", 0.98f),
            new Spec("shipping_container_kenney", 0.4f, 90,
                new Vector3(-0.34f, 0, 0.36f)) },
        ["Laundromat"] = new[] { new Spec("villa_modern_cidade", 0.95f) },
        ["ExportDock"] = new[] { new Spec("port_crane_containers_cidade", 0.98f),
            new Spec("shipping_container_quaternius", 0.45f, 0,
                new Vector3(0.3f, 0, 0.34f)) },
        ["PackagingAndConcealment"] = new[] {
            new Spec("industrial_building_a_kenney", 0.92f),
            new Spec("shipping_container_kenney", 0.42f, 90,
                new Vector3(0.34f, 0, 0.34f)) },
        ["AvocadoOrchard"] = new[] {
            new Spec("hacienda_ranch_house_cidade", 0.9f),
            new Spec("palm_tall_kenney", 0.3f, 0,
                new Vector3(-0.38f, 0, 0.36f), 7f) },
        ["GasStation"] = new[] { new Spec("gas_station_cidade", 0.98f) },
        ["TextileFactory"] = new[] {
            new Spec("industrial_building_m_kenney", 0.9f),
            new Spec("factory_chimney_kenney", 0.3f, 0,
                new Vector3(0.36f, 0, -0.32f), 11f) },
        ["SmugglingAirstrip"] = new[] {
            new Spec("airport_with_airplane_cidade", 0.98f) },
        ["LogisticsHelipad"] = new[] {
            new Spec("helicopter_kazuma", 0.62f, 0,
                new Vector3(0, 0.25f, 0)) },
        ["HiddenCoveDock"] = new[] {
            new Spec("port_crane_containers_cidade", 0.9f, 180),
            new Spec("speedboat_kenney", 0.45f, 90,
                new Vector3(0.32f, 0, 0.4f)) },
        ["CryptoOffshoreOffice"] = new[] {
            new Spec("glass_office_cidade", 0.8f, 0, default, 17f) },
        ["SafeHouse"] = new[] {
            new Spec("hacienda_ranch_house_cidade", 0.95f, 180) },
        ["FireStation"] = new[] { new Spec("fire_station_cidade", 0.95f),
            new Spec("fire_truck_kenney", 0.5f, 90,
                new Vector3(0.3f, 0, 0.42f)) },
        ["WaterTower"] = new[] {
            new Spec("water_tower_town_cidade", 0.85f, 0, default, 15f) },
        ["FreightStation"] = new[] {
            new Spec("train_station_cidade", 0.95f),
            new Spec("locomotive_diesel_kenney", 0.62f, 90,
                new Vector3(0, 0, 0.4f)),
            new Spec("freight_wagon_container_kenney", 0.55f, 90,
                new Vector3(-0.42f, 0, 0.4f)) },
        ["DronePad"] = new[] {
            new Spec("cell_tv_tower_cidade", 0.4f, 0,
                new Vector3(-0.36f, 0, -0.36f), 12f),
            new Spec("drone_quadcopter_nategazzard", 0.34f, 30,
                new Vector3(0.1f, 1.2f, 0.1f)) },
        ["MediaStation"] = new[] {
            new Spec("social_club_cidade", 0.92f),
            new Spec("tv_tower_quaternius", 0.45f, 0,
                new Vector3(0.36f, 0, -0.34f), 19f) },
        ["StreetCorner"] = new[] {
            new Spec("nightclub_club_poly_by_google", 0.95f) },
    };

    // size = panjang target unit dunia
    static readonly Dictionary<string, Spec> Vehicles =
        new Dictionary<string, Spec>
    {
        ["CourierTruck"] = new Spec("box_truck_kenney", 7.6f),
        ["ArmoredCashVan"] = new Spec("armored_truck_quaternius", 7.8f),
        ["TransportHelicopter"] = new Spec("helicopter_kazuma", 10f),
        ["SmugglingSpeedboat"] = new Spec("speedboat_kenney", 8f),
        ["NightCargoVessel"] = new Spec("cargo_ship_kenney", 20f),
        ["CargoPlane"] = new Spec("seaplane_neil_m", 13f),
    };

    public static void Run()
    {
        Directory.CreateDirectory(MatDir);
        AssetDatabase.Refresh();
        foreach (var kv in Buildings) DoBuilding(kv.Key, kv.Value);
        foreach (var kv in Vehicles) DoVehicle(kv.Key, kv.Value);
        DoResourcesPrefabs();
        DoSceneEnv();
        AssetDatabase.SaveAssets();
        Debug.Log($"HD_SETUP_OK placed={_placed} pinkFixed={_pink}");
    }

    static GameObject LoadModel(string file)
    {
        var go = AssetDatabase.LoadAssetAtPath<GameObject>(HD + file + ".glb");
        if (go == null) Debug.LogError("HD_MISSING " + file);
        return go;
    }

    static Bounds BoundsOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        var b = new Bounds(go.transform.position, Vector3.zero);
        bool first = true;
        foreach (var r in rs)
        {
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    static Material UrpClone(Material src)
    {
        if (src == null) return null;
        Color baseCol = Color.white;
        if (src.HasProperty("baseColorFactor"))
            baseCol = src.GetColor("baseColorFactor");
        else if (src.HasProperty("_BaseColor"))
            baseCol = src.GetColor("_BaseColor");
        else if (src.HasProperty("_Color"))
            baseCol = src.GetColor("_Color");
        Texture tex = null;
        if (src.HasProperty("baseColorTexture"))
            tex = src.GetTexture("baseColorTexture");
        if (tex == null && src.HasProperty("_BaseMap"))
            tex = src.GetTexture("_BaseMap");
        if (tex == null && src.HasProperty("_MainTex"))
            tex = src.GetTexture("_MainTex");
        string key = src.name + "_" +
            ColorUtility.ToHtmlStringRGBA(baseCol) + "_" +
            (tex != null ? tex.name : "notex");
        if (MatCache.TryGetValue(key, out var cached)) return cached;
        string path = MatDir + "/" + key.Replace('/', '_') + "_HD.mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) { MatCache[key] = existing; return existing; }
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var m = new Material(shader) { name = key + "_HD" };
        m.SetColor("_BaseColor", baseCol);
        if (tex != null) m.SetTexture("_BaseMap", tex);
        Texture nrm = null;
        if (src.HasProperty("normalTexture"))
            nrm = src.GetTexture("normalTexture");
        if (nrm == null && src.HasProperty("_BumpMap"))
            nrm = src.GetTexture("_BumpMap");
        if (nrm != null)
        {
            m.SetTexture("_BumpMap", nrm);
            m.EnableKeyword("_NORMALMAP");
        }
        if (src.HasProperty("metallicFactor"))
            m.SetFloat("_Metallic", src.GetFloat("metallicFactor"));
        else if (src.HasProperty("_Metallic"))
            m.SetFloat("_Metallic", src.GetFloat("_Metallic"));
        if (src.HasProperty("roughnessFactor"))
            m.SetFloat("_Smoothness",
                1f - src.GetFloat("roughnessFactor"));
        else if (src.HasProperty("_Smoothness"))
            m.SetFloat("_Smoothness", src.GetFloat("_Smoothness"));
        Color emis = Color.black;
        if (src.HasProperty("emissiveFactor"))
            emis = src.GetColor("emissiveFactor");
        else if (src.HasProperty("_EmissionColor"))
            emis = src.GetColor("_EmissionColor");
        if (emis.maxColorComponent > 0.01f)
        {
            m.SetColor("_EmissionColor", emis);
            m.EnableKeyword("_EMISSION");
        }
        if (baseCol.a < 0.98f)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = 3000;
        }
        m.enableInstancing = true;
        AssetDatabase.CreateAsset(m, path);
        MatCache[key] = m;
        return m;
    }

    /// Instantiate model HD di parent, normalisasi pivot bawah-tengah
    /// Y=0, ukuran XZ terbesar = targetSize (dibatasi maxHeight).
    static GameObject PlaceHD(Transform parent, Spec spec, float targetSize,
        Vector3 localOffset)
    {
        var asset = LoadModel(spec.file);
        if (asset == null) return null;
        var holder = new GameObject("ModelHD_" + spec.file);
        holder.transform.SetParent(parent, false);
        var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
        go.transform.SetParent(holder.transform, false);
        go.transform.localRotation = Quaternion.Euler(0f, spec.yaw, 0f);
        // strip collider/obstacle: visual-only
        foreach (var c in go.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(c);
        foreach (var o in go.GetComponentsInChildren<
                     UnityEngine.AI.NavMeshObstacle>(true))
            Object.DestroyImmediate(o);
        // material URP + instancing, hitung pink
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                if (mats[i] == null ||
                    mats[i].shader == null ||
                    mats[i].shader.name.Contains("Error") ||
                    mats[i].shader.name.Contains("InternalError"))
                { _pink++; mats[i] = UrpClone(new Material(
                    Shader.Find("Universal Render Pipeline/Lit"))); }
                else mats[i] = UrpClone(mats[i]);
            }
            r.sharedMaterials = mats;
        }
        var b = BoundsOf(go);
        float maxXZ = Mathf.Max(b.size.x, b.size.z);
        float s = maxXZ > 0.001f ? targetSize / maxXZ : 1f;
        if (spec.maxHeight > 0f && b.size.y * s > spec.maxHeight)
            s = spec.maxHeight / Mathf.Max(b.size.y, 0.001f);
        go.transform.localScale *= s;
        b = BoundsOf(go);
        // geser agar center XZ = offset, min.y = offset.y
        var delta = new Vector3(localOffset.x - (b.center.x -
            holder.transform.position.x),
            localOffset.y - (b.min.y - holder.transform.position.y),
            localOffset.z - (b.center.z - holder.transform.position.z));
        go.transform.position += holder.transform.TransformVector(delta);
        _placed++;
        return holder;
    }

    static void HideLegacy(Transform root, bool keepPadMarks)
    {
        var mv = root.Find("ModelVisual");
        if (mv == null) return;
        foreach (var r in mv.GetComponentsInChildren<Renderer>(true))
        {
            string n = r.gameObject.name;
            bool keep = n.StartsWith("Papan_") || n.StartsWith("Teks_") ||
                (keepPadMarks && (n.Contains("Pad") || n.Contains("Marka") ||
                 n.Contains("Garis") || n.Contains("Lingkaran")));
            if (!keep) r.enabled = false;
        }
    }

    static void DoBuilding(string prefabName, Spec[] specs)
    {
        string path = "Assets/_Project/Prefabs/" + prefabName + ".prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            // bersihkan ModelHD lama (idempoten)
            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                var ch = root.transform.GetChild(i);
                if (ch.name.StartsWith("ModelHD_"))
                    Object.DestroyImmediate(ch.gameObject);
            }
            var bb = root.GetComponent<GameTycoon.Building.BuildingBase>();
            float fp = bb != null ? bb.footprint.x : 10f;
            bool pad = prefabName.Contains("Helipad") ||
                       prefabName.Contains("DronePad");
            HideLegacy(root.transform, pad);
            foreach (var spec in specs)
                PlaceHD(root.transform, spec, fp * spec.size * 1.28f,
                    new Vector3(spec.offset.x * fp, spec.offset.y,
                                spec.offset.z * fp));
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log($"HD_BUILDING {prefabName} fp={fp} models={specs.Length}");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    static void DoVehicle(string prefabName, Spec spec)
    {
        string path = "Assets/_Project/Prefabs/" + prefabName + ".prefab";
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            for (int i = root.transform.childCount - 1; i >= 0; i--)
            {
                var ch = root.transform.GetChild(i);
                if (ch.name.StartsWith("ModelHD_"))
                    Object.DestroyImmediate(ch.gameObject);
            }
            HideLegacy(root.transform, false);
            PlaceHD(root.transform, spec, spec.size, Vector3.zero);
            PrefabUtility.SaveAsPrefabAsset(root, path);
            Debug.Log($"HD_VEHICLE {prefabName} len={spec.size}");
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    /// Prefab ternormalisasi di Resources/HD untuk spawn runtime
    /// (rival SUV, markas, polisi, drone/selam bila model ada).
    static void DoResourcesPrefabs()
    {
        Directory.CreateDirectory("Assets/Resources/HD");
        var wanted = new Dictionary<string, Spec>
        {
            ["suv_luxury"] = new Spec("suv_luxury_kenney", 6.4f),
            ["police_car"] = new Spec("police_car_kenney", 6.2f),
            ["armored_pickup"] = new Spec("armored_pickup_quaternius", 6.6f),
            ["hacienda"] = new Spec("hacienda_ranch_house_cidade", 16f),
            ["villa"] = new Spec("villa_modern_cidade", 15f),
            ["hotel"] = new Spec("casino_poly_by_google", 17f, 0, default, 20f),
            ["truck"] = new Spec("truck_kenney", 7.6f),
            ["van"] = new Spec("van_kenney", 6.8f),
        };
        // drone/selam/pesawat CC-BY bila file sudah ada
        foreach (var f in Directory.GetFiles(HD, "*.glb"))
        {
            string n = Path.GetFileNameWithoutExtension(f).ToLowerInvariant();
            if (n.Contains("drone")) wanted["drone"] = new Spec(
                Path.GetFileNameWithoutExtension(f), 3.2f);
            if (n.Contains("submarine") || n.Contains("sub_"))
                wanted["submarine"] = new Spec(
                    Path.GetFileNameWithoutExtension(f), 14f);
            if (n.Contains("airplane") || n.Contains("plane"))
                wanted["airplane"] = new Spec(
                    Path.GetFileNameWithoutExtension(f), 13f);
            if (n.Contains("casino") || n.Contains("nightclub"))
                wanted["casino"] = new Spec(
                    Path.GetFileNameWithoutExtension(f), 16f);
            if (n.Contains("prickly") || n.Contains("nopal"))
                wanted["prickly"] = new Spec(
                    Path.GetFileNameWithoutExtension(f), 2.6f);
        }
        foreach (var kv in wanted)
        {
            var holder = new GameObject("HD_" + kv.Key);
            PlaceHD(holder.transform, kv.Value, kv.Value.size, Vector3.zero);
            // pindahkan anak ModelHD jadi isi prefab langsung
            PrefabUtility.SaveAsPrefabAsset(holder,
                "Assets/Resources/HD/" + kv.Key + ".prefab");
            Object.DestroyImmediate(holder);
            Debug.Log("HD_RESOURCE " + kv.Key + " <- " + kv.Value.file);
        }
    }

    static Transform FindDeep(Transform root, string namePart)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name.Contains(namePart)) return t;
        return null;
    }

    static void HideRenderers(Transform t)
    {
        if (t == null) return;
        foreach (var r in t.GetComponentsInChildren<Renderer>(true))
            if (!r.gameObject.name.StartsWith("Papan_") &&
                !r.gameObject.name.StartsWith("Teks_"))
                r.enabled = false;
    }

    static void DoSceneEnv()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var env = GameObject.Find("Environment_Peta1200");
        if (env == null) { Debug.LogError("HD_ENV tidak ketemu"); return; }
        // idempoten: hapus ModelHD lama di env
        var olds = new List<GameObject>();
        foreach (var t in env.GetComponentsInChildren<Transform>(true))
            if (t.name.StartsWith("ModelHD_")) olds.Add(t.gameObject);
        foreach (var o in olds) Object.DestroyImmediate(o);

        // --- Pelabuhan Costa Esmeralda: ganti balok merah-kuning-putih
        var port = FindDeep(env.transform, "Landmark_CoastalPort");
        if (port != null)
        {
            var ship = FindDeep(port, "KapalKargo");
            Vector3 shipPos = ship != null ? ship.position : port.position;
            float shipYaw = ship != null ? ship.eulerAngles.y : 0f;
            HideRenderers(ship);
            foreach (var t in port.GetComponentsInChildren<Transform>(true))
            {
                if (t.name.StartsWith("Kontainer") ||
                    t.name.Contains("Crane"))
                    HideRenderers(t);
            }
            var holder = new GameObject("ModelHD_Port");
            holder.transform.SetParent(port, false);
            holder.transform.position = shipPos;
            PlaceHD(holder.transform,
                new Spec("cargo_ship_kenney", 56f, shipYaw), 56f,
                Vector3.zero);
            PlaceHD(port, new Spec("gantry_crane_kenney", 22f, 0,
                default, 24f), 22f, new Vector3(6f, 0, 0));
            for (int i = 0; i < 5; i++)
                PlaceHD(port, new Spec(i % 2 == 0
                    ? "shipping_container_kenney"
                    : "shipping_container_quaternius", 11f, i * 7f),
                    11f, new Vector3(-14f + (i % 3) * 12f,
                        (i / 3) * 3.2f, 16f));
            PlaceHD(port, new Spec("tugboat_kenney", 13f, 40f), 13f,
                new Vector3(20f, 0, -18f));
            Debug.Log("HD_PORT ok");
        }

        // --- Mesa/tebing: lapisi formasi batu alami
        var mesaRoot = FindDeep(env.transform, "MesaCanyon");
        if (mesaRoot != null)
        {
            int idx = 0;
            var mesas = new List<Transform>();
            foreach (Transform ch in mesaRoot)
                if (ch.name.Contains("Mesa")) mesas.Add(ch);
            string[] rocks = { "cliff_mesa_rock_kenney",
                "rock_formation_kenney_polypizza",
                "mountain_group_quaternius" };
            foreach (var mesa in mesas)
            {
                var b = BoundsOf(mesa.gameObject);
                HideRenderers(mesa);
                float size = Mathf.Max(b.size.x, b.size.z) * 1.05f;
                var holder = new GameObject("ModelHD_Mesa" + idx);
                holder.transform.SetParent(mesa, false);
                holder.transform.position =
                    new Vector3(b.center.x, 0f, b.center.z);
                PlaceHD(holder.transform, new Spec(rocks[idx % 3], size,
                    (idx * 47) % 360, default, b.size.y * 1.15f),
                    size, Vector3.zero);
                idx++;
            }
            Debug.Log("HD_MESA count=" + idx);
        }

        // --- Kota netral: rumah warna-warni + gereja HD
        string[] houseModels = { "colorful_town_houses_cidade",
            "town_house_a_kenney", "town_house_f_kenney",
            "houses_quaternius" };
        int houseIdx = 0;
        foreach (var t in env.GetComponentsInChildren<Transform>(true))
        {
            if (t.name.StartsWith("RumahAdobe"))
            {
                var b = BoundsOf(t.gameObject);
                HideRenderers(t);
                var holder = new GameObject("ModelHD_Rumah" + houseIdx);
                holder.transform.SetParent(t, false);
                holder.transform.position =
                    new Vector3(b.center.x, 0f, b.center.z);
                float size = Mathf.Max(b.size.x, b.size.z) * 1.5f;
                PlaceHD(holder.transform, new Spec(
                    houseModels[houseIdx % houseModels.Length], size,
                    t.eulerAngles.y), size, Vector3.zero);
                houseIdx++;
            }
            else if (t.name == "Gereja")
            {
                var b = BoundsOf(t.gameObject);
                HideRenderers(t);
                var holder = new GameObject("ModelHD_Gereja");
                holder.transform.SetParent(t, false);
                holder.transform.position =
                    new Vector3(b.center.x, 0f, b.center.z);
                float size = Mathf.Max(b.size.x, b.size.z) * 1.4f;
                PlaceHD(holder.transform, new Spec(
                    "town_church_cidade", size, t.eulerAngles.y),
                    size, Vector3.zero);
            }
        }
        Debug.Log("HD_TOWN houses=" + houseIdx);

        // --- Scatter: semak bola -> bush HD, sebagian kaktus -> saguaro
        var scatter = FindDeep(env.transform, "Scatter");
        if (scatter != null)
        {
            int bush = 0, sag = 0, rock = 0;
            var children = new List<Transform>();
            foreach (Transform ch in scatter) children.Add(ch);
            foreach (var ch in children)
            {
                if (ch.name.StartsWith("Semak"))
                {
                    HideRenderers(ch);
                    PlaceHD(ch, new Spec(bush % 2 == 0
                        ? "bush_large_kenney" : "bush_quaternius", 2.6f,
                        (bush * 61) % 360, default, 2.2f), 2.6f,
                        Vector3.zero);
                    bush++;
                }
                else if (ch.name.Contains("cactus") && sag % 3 == 0)
                {
                    HideRenderers(ch);
                    PlaceHD(ch, new Spec("saguaro_cactus_kenney", 3.4f,
                        (sag * 83) % 360, default, 5.5f), 3.4f,
                        Vector3.zero);
                    sag++;
                }
                else if (ch.name.Contains("cactus") && sag % 3 == 1)
                {
                    HideRenderers(ch);
                    PlaceHD(ch, new Spec(
                        "prickly_pear_cactus_poly_by_google", 3f,
                        (sag * 53) % 360, default, 3.2f), 3f,
                        Vector3.zero);
                    sag++;
                }
                else if (ch.name.Contains("rock") && rock % 3 == 0)
                {
                    HideRenderers(ch);
                    PlaceHD(ch, new Spec("rock_large_kenney", 4.5f,
                        (rock * 37) % 360, default, 3f), 4.5f,
                        Vector3.zero);
                    rock++;
                }
            }
            Debug.Log($"HD_SCATTER bush={bush} saguaro={sag} rock={rock}");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("HD_SCENE_SAVED yaml=" +
            File.ReadAllText("Assets/Scenes/Main.unity")
                .StartsWith("%YAML"));
    }
}
