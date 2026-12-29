using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Prototipe 1 cluster kota Valle (etalase terpisah, scene Main tidak disentuh).
public static class SetupProtoCluster
{
    const int W = 2560, H = 1440;
    static int buildings, tris, renderers, pink;
    static readonly HashSet<Material> mats = new HashSet<Material>();

    public static void Run()
    {
        string outDir = System.Environment.GetFolderPath(
            System.Environment.SpecialFolder.UserProfile) +
            "/workspace/your_files/game-tycoon-preview";
        Directory.CreateDirectory(outDir);
        Build();
        Shot(outDir, "proto-foto1-cluster.png",
             new Vector3(0, 6, 8), new Vector3(0.42f, 0.52f, -1f), 265f);
        Shot(outDir, "proto-foto2-downtown.png",
             new Vector3(-38, 8, -18), new Vector3(0.35f, 0.34f, -1f), 118f);
        Shot(outDir, "proto-foto3-plaza.png",
             new Vector3(34, 5, 30), new Vector3(-0.25f, 0.32f, -1f), 105f);
        Debug.Log($"PROTO_OK buildings={buildings} tris={tris} " +
                  $"renderers={renderers} materials={mats.Count} pink={pink}");
    }

    static Material Mat(Color c, float smooth = 0.05f)
    {
        var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.enableInstancing = true;
        return m;
    }

    static Bounds BoundsOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        var b = new Bounds(go.transform.position, Vector3.zero);
        bool first = true;
        foreach (var r in rs)
        {
            if (!r.enabled) continue;
            if (first) { b = r.bounds; first = false; }
            else b.Encapsulate(r.bounds);
        }
        return b;
    }

    // pasang prefab: skala ke footprint target, pivot tengah bawah di (x,z)
    static void Place(string key, float x, float z, float rotY,
                      float footprint, bool countBuilding = true)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/Resources/Sketchfab/" + key + ".prefab");
        if (prefab == null) { Debug.LogWarning("PROTO_MISSING " + key); return; }
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.name = "Proto_" + key;
        inst.transform.rotation = Quaternion.Euler(0, rotY, 0);
        var b = BoundsOf(inst);
        float cur = Mathf.Max(b.size.x, b.size.z);
        if (cur > 0.01f)
            inst.transform.localScale *= footprint / cur;
        b = BoundsOf(inst);
        Vector3 c = b.center;
        inst.transform.position += new Vector3(x - c.x, -b.min.y, z - c.z);
        foreach (var col in inst.GetComponentsInChildren<Collider>(true))
            Object.DestroyImmediate(col);
        if (countBuilding)
        {
            buildings++;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (!r.enabled) continue;
                renderers++;
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null || m.shader == null ||
                        m.shader.name.Contains("Error")) pink++;
                    else mats.Add(m);
                }
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                    tris += mf.sharedMesh.triangles.Length / 3;
                var smr = r as SkinnedMeshRenderer;
                if (smr != null && smr.sharedMesh != null)
                    tris += smr.sharedMesh.triangles.Length / 3;
            }
        }
    }

    static void Quad(float x, float z, float w, float d, float y,
                     Material m, float rotY = 0)
    {
        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Object.DestroyImmediate(q.GetComponent<Collider>());
        q.transform.position = new Vector3(x, y, z);
        q.transform.rotation = Quaternion.Euler(90, rotY, 0);
        q.transform.localScale = new Vector3(w, d, 1);
        var r = q.GetComponent<Renderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = true;
    }

    static void Sign(string text, float x, float z, float rotY)
    {
        var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(post.GetComponent<Collider>());
        post.transform.position = new Vector3(x, 1.6f, z);
        post.transform.localScale = new Vector3(0.14f, 1.6f, 0.14f);
        post.GetComponent<Renderer>().sharedMaterial =
            Mat(new Color(0.16f, 0.15f, 0.14f));
        var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(board.GetComponent<Collider>());
        board.transform.position = new Vector3(x, 3.4f, z);
        board.transform.rotation = Quaternion.Euler(0, rotY, 0);
        board.transform.localScale = new Vector3(6.4f, 1.5f, 0.18f);
        board.GetComponent<Renderer>().sharedMaterial =
            Mat(new Color(0.10f, 0.11f, 0.13f));
        var lab = new GameObject("Sign_" + text);
        lab.transform.position = new Vector3(x, 3.4f, z) +
            Quaternion.Euler(0, rotY, 0) * new Vector3(0, 0, -0.16f);
        lab.transform.rotation = Quaternion.Euler(0, rotY, 0);
        var tm = lab.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 72;
        tm.characterSize = 0.11f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(0.92f, 0.85f, 0.68f);
    }

    static void Tree(float x, float z, float s)
    {
        var trunk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(trunk.GetComponent<Collider>());
        trunk.transform.position = new Vector3(x, 1.8f * s, z);
        trunk.transform.localScale = new Vector3(0.35f * s, 1.8f * s, 0.35f * s);
        trunk.GetComponent<Renderer>().sharedMaterial =
            Mat(new Color(0.32f, 0.22f, 0.14f));
        var greens = new[] { new Color(0.20f,0.38f,0.16f),
                             new Color(0.26f,0.44f,0.18f),
                             new Color(0.16f,0.32f,0.14f) };
        for (int i = 0; i < 3; i++)
        {
            var c = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(c.GetComponent<Collider>());
            float a = i * 2.1f + x;
            c.transform.position = new Vector3(
                x + Mathf.Cos(a) * 1.1f * s, (4.4f + i * 0.7f) * s,
                z + Mathf.Sin(a) * 1.1f * s);
            c.transform.localScale = Vector3.one * (2.6f - i * 0.4f) * s;
            var r = c.GetComponent<Renderer>();
            r.sharedMaterial = Mat(greens[i % 3]);
            r.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    static void Lamp(float x, float z)
    {
        var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(pole.GetComponent<Collider>());
        pole.transform.position = new Vector3(x, 3f, z);
        pole.transform.localScale = new Vector3(0.12f, 3f, 0.12f);
        pole.GetComponent<Renderer>().sharedMaterial =
            Mat(new Color(0.14f, 0.14f, 0.15f));
        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Object.DestroyImmediate(head.GetComponent<Collider>());
        head.transform.position = new Vector3(x, 6.2f, z);
        head.transform.localScale = Vector3.one * 0.55f;
        var m = Mat(new Color(1f, 0.85f, 0.55f), 0.3f);
        m.EnableKeyword("_EMISSION");
        m.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.35f) * 0.7f);
        head.GetComponent<Renderer>().sharedMaterial = m;
    }

    static void Build()
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                                    NewSceneMode.Single);
        buildings = tris = renderers = pink = 0;
        mats.Clear();
        QualitySettings.antiAliasing = 4;
        QualitySettings.shadowResolution =
            UnityEngine.ShadowResolution.VeryHigh;
        QualitySettings.shadowDistance = 400f;
        RenderSettings.ambientMode =
            UnityEngine.Rendering.AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.50f, 0.58f, 0.70f);
        RenderSettings.ambientEquatorColor = new Color(0.62f, 0.56f, 0.46f);
        RenderSettings.ambientGroundColor = new Color(0.36f, 0.32f, 0.26f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.76f, 0.72f, 0.64f);
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 320f;
        RenderSettings.fogEndDistance = 900f;
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.35f;
        sun.color = new Color(1f, 0.88f, 0.72f);
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.9f;
        sun.shadowCustomResolution = 4096;
        sunGo.transform.rotation = Quaternion.Euler(44f, -40f, 0f);

        // tanah dasar hijau-lembah + blok kota
        Quad(0, 0, 420, 340, -0.05f, Mat(new Color(0.42f, 0.50f, 0.30f)));
        Quad(0, 0, 250, 205, 0.0f, Mat(new Color(0.55f, 0.52f, 0.42f)));

        var asphalt = Mat(new Color(0.23f, 0.23f, 0.24f));
        var sidewalk = Mat(new Color(0.62f, 0.60f, 0.55f));
        var marking = Mat(new Color(0.85f, 0.78f, 0.55f));
        // jalan silang: 2 vertikal, 2 horizontal
        foreach (float rx in new[] { -62f, 18f })
        {
            Quad(rx, 0, 17, 205, 0.03f, sidewalk);
            Quad(rx, 0, 13, 205, 0.06f, asphalt);
            for (float z = -96; z <= 96; z += 9)
                Quad(rx, z, 0.5f, 4f, 0.09f, marking);
        }
        foreach (float rz in new[] { -38f, 42f })
        {
            Quad(0, rz, 250, 17, 0.03f, sidewalk);
            Quad(0, rz, 250, 13, 0.06f, asphalt);
            for (float x = -120; x <= 120; x += 9)
                Quad(x, rz, 4f, 0.5f, 0.09f, marking);
        }
        // plaza di kuadran tenggara persimpangan utama
        Quad(52, 8, 52, 44, 0.04f, Mat(new Color(0.66f, 0.58f, 0.44f)));
        Quad(52, 8, 44, 36, 0.07f, Mat(new Color(0.60f, 0.50f, 0.38f)));
        var fountain = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(fountain.GetComponent<Collider>());
        fountain.transform.position = new Vector3(52, 0.7f, 8);
        fountain.transform.localScale = new Vector3(11f, 0.7f, 11f);
        fountain.GetComponent<Renderer>().sharedMaterial =
            Mat(new Color(0.55f, 0.52f, 0.48f));
        var water = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(water.GetComponent<Collider>());
        water.transform.position = new Vector3(52, 1.25f, 8);
        water.transform.localScale = new Vector3(9.6f, 0.25f, 9.6f);
        water.GetComponent<Renderer>().sharedMaterial =
            Mat(new Color(0.12f, 0.38f, 0.44f), 0.55f);

        // DOWNTOWN (barat laut + tengah)
        Place("apartment_midrise", -92, -68, 8, 34);
        Place("apartment_midrise", -34, -70, -6, 30);
        Place("lowpoly_midrise_b", -94, -12, 90, 24);
        Place("lowpoly_midrise_b", -36, -14, 178, 22);
        Place("apartment_midrise", -90, 66, 172, 32);
        Place("market", -34, 68, 4, 26);
        Place("lowpoly_midrise_a", 52, -66, 12, 20);
        Place("market", 96, -64, -10, 24);
        // FASILITAS + spesial gereja
        Place("town_hall", 52, -20, 0, 30);
        Place("san_vicente", 98, 6, -14, 34);
        Place("police_station", -92, 18, 90, 28);
        Place("fire_station", 96, 68, 180, 30);
        Place("bank", -8, 68, 0, 20);
        // PINGGIRAN rumah variasi
        Place("brick_house", 52, 70, 6, 20);
        Place("italian", 98, -20, 90, 22);
        Place("house_oil", -8, -70, 0, 22);
        Place("brick_house", -118, -68, 24, 18);
        Place("italian", -118, 66, -18, 20);
        Place("house_oil", 118, 40, -90, 20);
        Place("brick_house", 118, -66, 14, 18);
        Place("mexican_house_b", -118, -14, 90, 18);
        Place("colonial", 118, 78, 196, 22);
        Place("brick_house", -36, 92, 178, 18);
        Place("italian", 20, 92, 186, 20);
        Place("house_oil", 76, 92, 174, 20);
        Place("brick_house", -92, -94, 10, 18);
        Place("italian", -8, -94, -8, 20);
        Place("house_oil", 52, -94, 6, 20);
        Place("brick_house", 104, -94, -12, 18);
        Place("colonial", -118, 40, 90, 20);
        Place("brick_house", 20, -20, 0, 16);
        // pengisi blok agar padat (baris kedua tiap blok)
        Place("apartment_midrise", -36, -88, 4, 28);
        Place("lowpoly_midrise_b", 84, -84, 182, 20);
        Place("brick_house", -94, -88, -8, 18);
        Place("italian", -94, 88, 176, 20);
        Place("house_oil", -64, 88, 184, 20);
        Place("brick_house", 84, 88, 178, 18);
        Place("apartment_midrise", 118, 8, 90, 28);
        Place("lowpoly_midrise_b", -118, -38, 88, 20);
        Place("market", 20, 18, 90, 20);
        Place("brick_house", -8, 18, 92, 16);
        Place("italian", 84, 22, 268, 20);
        Place("house_oil", -64, -20, 88, 18);

        // papan fasilitas kecil rapi
        Sign("BALAI KOTA", 40, -30, 0);
        Sign("POLICIA MUNICIPAL", -74, 18, 90);
        Sign("BOMBEROS", 96, 50, 0);
        Sign("BANCO DEL VALLE", -8, 54, 0);
        Sign("MERCADO CENTRAL", -34, 54, 0);
        Sign("PLAZA VALLE", 66, -16, 0);

        // pohon plaza + tepi jalan (jauh dari bangunan)
        foreach (var p in new[] { (34f,-6f),(70f,-6f),(34f,22f),(70f,22f),
                                  (40f,8f),(64f,8f) })
            Tree(p.Item1, p.Item2, 1.15f);
        foreach (float z in new[] { -80f, -56f, 58f, 82f })
        { Tree(-52, z, 1f); Tree(28, z, 0.9f); }
        foreach (float x in new[] { -104f, -80f, 84f, 108f })
        { Tree(x, -28, 1f); Tree(x, 52, 0.9f); }
        foreach (var p in new[] { (-52f,-28f),(28f,-28f),(-52f,52f),
                                  (28f,52f),(34f,-12f),(70f,28f) })
            Lamp(p.Item1, p.Item2);
        // props + kendaraan parkir
        Place("props_pack", 66, 34, 20, 16, false);
        Place("props_pack", -46, 56, 110, 14, false);
        Place("veh_pickup", -56, -58, 0, 11, false);
        Place("veh_suv", 24, 62, 180, 11, false);
        Place("veh_police", -70, 6, 90, 11, false);
        Place("veh_fire", 84, 52, 90, 13, false);
        Place("cactus_pack", -124, -94, 0, 14, false);
        Place("rock", 124, -40, 30, 12, false);
    }

    static void Shot(string outDir, string file, Vector3 target,
                     Vector3 dir, float dist)
    {
        var camGo = new GameObject("Cam_" + file);
        var cam = camGo.AddComponent<UnityEngine.Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.70f, 0.78f, 0.86f);
        cam.fieldOfView = 38f;
        cam.nearClipPlane = 0.5f;
        cam.farClipPlane = 1200f;
        cam.aspect = (float)W / H;
        var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
        urp.antialiasing =
            AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        urp.antialiasingQuality = AntialiasingQuality.High;
        var rt = new RenderTexture(W, H, 24,
            RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        cam.targetTexture = rt;
        cam.transform.position = target + dir.normalized * dist;
        cam.transform.LookAt(target);
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(outDir, file),
                           tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = null;
        Object.DestroyImmediate(camGo);
        Debug.Log("PROTO_SAVED " + file);
    }
}
