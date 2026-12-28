using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// Prefab Resources/Sketchfab dari 5 model CC-BY Sketchfab
/// (tekstur sudah didownscale maks 1024 sebelum impor).
/// Visual-only, pivot bawah-tengah, material URP Lit doff.
public static class SetupSketchfabBest
{
    const string Dir =
        "Assets/_Project/ExternalAssets/Sketchfab_CC_BY/";
    const string MatDir = Dir + "Materials_SF";
    static readonly Dictionary<string, Material> Cache =
        new Dictionary<string, Material>();

    // nama prefab -> (file, ukuran XZ target, tinggi maks)
    static readonly Dictionary<string, (string, float, float)> Specs =
        new Dictionary<string, (string, float, float)>
    {
        ["cactus_pack"] = ("cactus_pack_yadrogames", 16f, 9f),
        ["cactus_lowpoly"] =
            ("low_poly_cactus_pack_alex_toma", 13f, 8f),
        ["venezuelan"] =
            ("venezuelan_architecture_danielmoreno", 36f, 15f),
        ["casas"] =
            ("casas_pueblo_espanol_ramon_carretero", 46f, 16f),
        ["colonial"] = ("colonial_house_luahart", 21f, 14f),
        ["veh_pickup"] = ("vehicle_pickup_ranger_tsb3dmodels", 6.8f, 3.2f),
        ["veh_truck"] = ("vehicle_lct3000_daniel_zhabotinsky", 8.6f, 4.2f),
        ["veh_suv"] = ("vehicle_suv_urban10_daniel_zhabotinsky", 6.6f, 3.4f),
        ["veh_police"] = ("vehicle_police_illinois90_daniel_zhabotinsky", 6.8f, 3.2f),
        ["veh_fire"] = ("vehicle_firetruck_comrade1280", 9.2f, 4.6f),
        // Rumah/bangunan detail 24-67k tris (tekstur 1K,
        // Italian dikompres 512 karena 68 tekstur).
        // mex_facade ditolak QA (dinding tipis bolong).
        ["industrial"] = ("industrial_hrvoje_wachter", 32f, 17f),
        ["san_vicente"] = ("san_vicente_mokan", 34f, 22f),
        ["house_oil"] = ("house_oilpainted_landout", 24f, 15f),
        ["italian"] = ("italian_house_yarogor", 24f, 15f),
    };

    public static void Run()
    {
        Directory.CreateDirectory(MatDir);
        Directory.CreateDirectory("Assets/Resources/Sketchfab");
        AssetDatabase.Refresh();
        foreach (var kv in Specs)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(
                Dir + kv.Value.Item1 + ".glb");
            if (asset == null)
            { Debug.LogError("SF_MISSING " + kv.Value.Item1); continue; }
            var holder = new GameObject("SF_" + kv.Key);
            var go = (GameObject)PrefabUtility
                .InstantiatePrefab(asset);
            go.transform.SetParent(holder.transform, false);
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);
            foreach (var r in
                     go.GetComponentsInChildren<Renderer>(true))
            {
                // Branding/signage bawaan model dibuang.
                string rn = r.gameObject.name;
                if (rn.StartsWith("Text") ||
                    rn.Contains("N logo") ||
                    rn.Contains("logo"))
                {
                    Object.DestroyImmediate(r);
                    continue;
                }
                Debug.Log("SF_REND " + kv.Key + " " + rn +
                          " size=" + r.bounds.size +
                          " center=" + r.bounds.center);
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = UrpClone(mats[i]);
                r.sharedMaterials = mats;
                r.shadowCastingMode = UnityEngine.Rendering
                    .ShadowCastingMode.On;
            }
            var b = BoundsOf(holder);
            float maxXZ = Mathf.Max(b.size.x, b.size.z);
            float s = maxXZ > 0.001f ? kv.Value.Item2 / maxXZ : 1f;
            if (b.size.y * s > kv.Value.Item3)
                s = kv.Value.Item3 / Mathf.Max(b.size.y, 0.001f);
            go.transform.localScale *= s;
            b = BoundsOf(holder);
            go.transform.position += new Vector3(
                -b.center.x, -b.min.y, -b.center.z);
            b = BoundsOf(holder);
            long tris = 0; int rends = 0;
            foreach (var r in
                     holder.GetComponentsInChildren<Renderer>(true))
            {
                rends++;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                    tris += mf.sharedMesh.triangles.Length / 3;
            }
            PrefabUtility.SaveAsPrefabAsset(holder,
                "Assets/Resources/Sketchfab/" + kv.Key + ".prefab");
            Debug.Log("SF_PREFAB " + kv.Key + " size=" + b.size +
                      " renderers=" + rends + " tris=" + tris);
            Object.DestroyImmediate(holder);
        }
        AssetDatabase.SaveAssets();
        Debug.Log("SF_SETUP_OK");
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
        // doff earthy: smoothness rendah, metallic 0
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
}
