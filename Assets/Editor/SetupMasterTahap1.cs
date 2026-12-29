using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Master Overhaul Tahap 1: normalisasi 13 model Sketchfab CC-BY
/// (tekstur maks 1024, market/props 512) -> prefab
/// Resources/Sketchfab, lalu etalase foto berlabel di scene
/// sementara. Scene Main tidak disentuh/disimpan.
public static class SetupMasterTahap1
{
    const string Dir =
        "Assets/_Project/ExternalAssets/Sketchfab_CC_BY/";
    const string MatDir = Dir + "Materials_SF";
    static readonly Dictionary<string, Material> Cache =
        new Dictionary<string, Material>();

    // prefab -> (file, XZ target, tinggi maks)
    static readonly (string, string, float, float)[] Specs =
    {
        ("police_station", "police_station_vertexforge", 26f, 16f),
        ("fire_station", "fire_station_commonspence", 24f, 15f),
        ("bank", "bank_elvairlima", 22f, 15f),
        ("town_hall", "town_hall_karumaki", 24f, 17f),
        ("market", "market_wand3rer", 36f, 15f),
        ("mexican_house_a", "mexican_house_a_hollowsoul", 18f, 13f),
        ("mexican_house_b", "mexican_house_b_hollowsoul", 18f, 13f),
        ("warehouse_rival", "warehouse_99miles", 28f, 14f),
        ("watchtower", "watchtower_mehdishahsavan", 12f, 18f),
        ("container", "container_sebastianwebster", 12.2f, 5.2f),
        ("hangar", "hangar_nermin", 34f, 16f),
        ("rock", "rock_apariciosilva", 11f, 9f),
        ("props_pack", "props_pack_madebyyeshe", 20f, 13f),
    };

    static readonly string[] SlabWords =
    {
        "chao", "acera", "asfalto", "limites", "sidewalk",
        "ground", "terrain", "floor_plane", "base_plane",
        "asphalt", "pavement",
    };

    public static void Run()
    {
        Directory.CreateDirectory(MatDir);
        Directory.CreateDirectory("Assets/Resources/Sketchfab");
        AssetDatabase.Refresh();
        foreach (var (key, file, xz, hmax) in Specs)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(
                Dir + file + ".glb");
            if (asset == null)
            { Debug.LogError("M1_MISSING " + file); continue; }
            var holder = new GameObject("SF_" + key);
            var go = (GameObject)PrefabUtility
                .InstantiatePrefab(asset);
            go.transform.SetParent(holder.transform, false);
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);
            foreach (var r in
                     go.GetComponentsInChildren<Renderer>(true))
            {
                string rn = r.gameObject.name;
                string low = rn.ToLowerInvariant();
                bool slab = false;
                foreach (var w in SlabWords)
                    if (low.Contains(w)) slab = true;
                // slab datar lebar di dasar (tanah bawaan model)
                var sz = r.bounds.size;
                var hb = BoundsOf(holder);
                if (sz.y < 0.04f * Mathf.Max(sz.x, sz.z) &&
                    r.bounds.min.y < hb.min.y + 0.06f * hb.size.y &&
                    Mathf.Max(sz.x, sz.z) > 0.25f *
                    Mathf.Max(hb.size.x, hb.size.z) &&
                    key != "props_pack")
                    slab = true;
                Debug.Log("M1_REND " + key + " " + rn +
                          " size=" + sz + " center=" +
                          r.bounds.center + (slab ? " SLAB" : ""));
                if (slab)
                {
                    Object.DestroyImmediate(r);
                    continue;
                }
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = UrpClone(mats[i]);
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering
                    .ShadowCastingMode.On;
            }
            var b = BoundsOf(holder);
            float maxXZ = Mathf.Max(b.size.x, b.size.z);
            float s = maxXZ > 0.001f ? xz / maxXZ : 1f;
            if (b.size.y * s > hmax)
                s = hmax / Mathf.Max(b.size.y, 0.001f);
            go.transform.localScale *= s;
            b = BoundsOf(holder);
            go.transform.position += new Vector3(
                -b.center.x, -b.min.y, -b.center.z);
            b = BoundsOf(holder);
            long tris = 0; int rends = 0, pink = 0;
            foreach (var r in
                     holder.GetComponentsInChildren<Renderer>(true))
            {
                rends++;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                    tris += mf.sharedMesh.triangles.Length / 3 *
                            Mathf.Max(1, r.sharedMaterials.Length);
                foreach (var m in r.sharedMaterials)
                    if (m == null || m.shader == null ||
                        m.shader.name.Contains("Error")) pink++;
            }
            PrefabUtility.SaveAsPrefabAsset(holder,
                "Assets/Resources/Sketchfab/" + key + ".prefab");
            Debug.Log("M1_PREFAB " + key + " size=" + b.size +
                      " renderers=" + rends + " tris=" + tris +
                      " pink=" + pink);
            Object.DestroyImmediate(holder);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("M1_SETUP_OK");
        Etalase();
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
        if (src == null || src.shader == null ||
            src.shader.name.Contains("Error"))
            src = new Material(Shader.Find(
                "Universal Render Pipeline/Lit"));
        Color baseCol = Color.white;
        if (src.HasProperty("diffuseFactor"))
            baseCol = src.GetColor("diffuseFactor");
        else if (src.HasProperty("baseColorFactor"))
            baseCol = src.GetColor("baseColorFactor");
        else if (src.HasProperty("_BaseColor"))
            baseCol = src.GetColor("_BaseColor");
        if (baseCol.r > 0.75f && baseCol.g < 0.35f &&
            baseCol.b > 0.75f)
            baseCol = new Color(0.10f, 0.14f, 0.18f, 1f);
        Texture tex = null;
        if (src.HasProperty("diffuseTexture"))
            tex = src.GetTexture("diffuseTexture");
        if (tex == null && src.HasProperty("baseColorTexture"))
            tex = src.GetTexture("baseColorTexture");
        if (tex == null && src.HasProperty("_BaseMap"))
            tex = src.GetTexture("_BaseMap");
        string key = "SF_" + src.name + "_" +
            ColorUtility.ToHtmlStringRGBA(baseCol) + "_" +
            (tex != null ? tex.name : "notex");
        key = key.Replace('/', '_').Replace(' ', '_');
        if (Cache.TryGetValue(key, out var cached)) return cached;
        string path = MatDir + "/" + key + ".mat";
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing != null) { Cache[key] = existing; return existing; }
        var m = new Material(Shader.Find(
            "Universal Render Pipeline/Lit")) { name = key };
        m.SetColor("_BaseColor", baseCol);
        if (tex != null)
        {
            m.SetTexture("_BaseMap", tex);
            tex.anisoLevel = 4;
        }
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
        m.SetFloat("_Smoothness", 0.16f);
        m.SetFloat("_Metallic", 0f);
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
        Cache[key] = m;
        return m;
    }

    // ---------- Etalase ----------
    const int W = 1920, H = 1080;

    static void Etalase()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                                    NewSceneMode.Single);
        RenderSettings.ambientMode = UnityEngine.Rendering
            .AmbientMode.Trilight;
        RenderSettings.ambientSkyColor =
            new Color(0.55f, 0.62f, 0.72f);
        RenderSettings.ambientEquatorColor =
            new Color(0.62f, 0.58f, 0.50f);
        RenderSettings.ambientGroundColor =
            new Color(0.40f, 0.36f, 0.30f);
        RenderSettings.fog = false;
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.55f;
        sun.color = new Color(1f, 0.94f, 0.84f);
        sun.shadows = LightShadows.Soft;
        sunGo.transform.rotation =
            Quaternion.Euler(48f, -32f, 0f);

        var floorMat = new Material(Shader.Find(
            "Universal Render Pipeline/Lit"));
        floorMat.SetColor("_BaseColor",
                          new Color(0.42f, 0.41f, 0.37f));
        floorMat.SetFloat("_Smoothness", 0.05f);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        floor.name = "LantaiEtalase";
        Object.DestroyImmediate(floor.GetComponent<Collider>());
        floor.transform.localScale = new Vector3(80f, 1f, 30f);
        floor.GetComponent<Renderer>().sharedMaterial = floorMat;

        // baris model, jarak ikut lebar prefab
        var placed = new List<(string, float, Bounds)>();
        float x = 0f;
        foreach (var (key, _, _, _) in Specs)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Resources/Sketchfab/" + key + ".prefab");
            var inst = (GameObject)PrefabUtility
                .InstantiatePrefab(prefab);
            var b = BoundsOf(inst);
            float cx = x + b.size.x * 0.5f;
            float yaw = key == "police_station" ||
                        key == "bank" ||
                        key == "mexican_house_b" ? 180f :
                        key == "market" ? 90f : 0f;
            inst.transform.rotation =
                Quaternion.Euler(0f, yaw, 0f);
            inst.transform.position = new Vector3(cx, 0f, 0f);
            b = BoundsOf(inst);
            placed.Add((key, cx, b));
            x += b.size.x + 7f;
            // label nama di atas model
            var lab = new GameObject("Label_" + key);
            lab.transform.position =
                new Vector3(cx, b.max.y + 2.6f, 0f);
            var tm = lab.AddComponent<TextMesh>();
            tm.text = key == "mexican_house_a" ? key + " GAGAL QA" : key;
            tm.fontSize = 64;
            tm.characterSize = 0.24f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.08f, 0.08f, 0.10f);
        }
        float total = x;
        Debug.Log("M1_ETALASE totalLebar=" + total);

        var camGo = new GameObject("CamEtalase");
        var cam = camGo.AddComponent<UnityEngine.Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.74f, 0.80f, 0.86f);
        cam.fieldOfView = 38f;
        cam.nearClipPlane = 0.5f;
        cam.farClipPlane = 900f;
        cam.aspect = (float)W / H;
        var rt = new RenderTexture(W, H, 24,
                                   RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;

        string outDir = System.Environment.GetFolderPath(
            System.Environment.SpecialFolder.UserProfile) +
            "/workspace/your_files/game-tycoon-preview";
        Directory.CreateDirectory(outDir);

        // 3 foto: kiri (0-4), tengah (4-8), kanan (8-12)
        Shoot(cam, rt, outDir, placed, 0, 4,
              "master-foto1-etalase.png");
        Shoot(cam, rt, outDir, placed, 4, 8,
              "master-foto2-etalase.png");
        Shoot(cam, rt, outDir, placed, 8, 12,
              "master-foto3-etalase.png");
        cam.targetTexture = null;
        Debug.Log("M1_FOTO_OK");
    }

    static void Shoot(UnityEngine.Camera cam, RenderTexture rt,
                      string outDir,
                      List<(string, float, Bounds)> placed,
                      int from, int to, string file)
    {
        float minX = float.MaxValue, maxX = float.MinValue;
        float maxY = 0f;
        for (int i = from; i <= to && i < placed.Count; i++)
        {
            minX = Mathf.Min(minX, placed[i].Item3.min.x);
            maxX = Mathf.Max(maxX, placed[i].Item3.max.x);
            maxY = Mathf.Max(maxY, placed[i].Item3.max.y);
        }
        float cx = (minX + maxX) * 0.5f;
        float width = maxX - minX;
        // jarak agar lebar muat: fov vertikal 38, aspek 16:9
        float dist = width * 0.5f /
                     (Mathf.Tan(19f * Mathf.Deg2Rad) *
                      ((float)W / H)) * 1.12f;
        dist = Mathf.Max(dist, 55f);
        var target = new Vector3(cx, maxY * 0.42f, 0f);
        var dir = new Vector3(0.22f, 0.42f, -1f).normalized;
        cam.transform.position = target + dir * dist;
        cam.transform.LookAt(target);
        // label menghadap kamera
        foreach (var tm in Object.FindObjectsByType<TextMesh>(
                     FindObjectsSortMode.None))
            tm.transform.rotation = cam.transform.rotation;
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(outDir, file),
                           tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = null;
        Debug.Log("M1_SAVED " + file + " dist=" + dist);
    }
}
