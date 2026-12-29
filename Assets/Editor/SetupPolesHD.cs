using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// Poles HD etalase: tekstur sharpened+normal+AO (PolesHD, maks 1024)
/// dipasang ke apartment_midrise/brick_house/lowpoly_midrise_b.
/// Render SEBELUM lalu SESUDAH kamera sama, supersampling 2560x1440.
public static class SetupPolesHD
{
    const string TexDir =
        "Assets/_Project/ExternalAssets/Sketchfab_CC_BY/PolesHD/";
    const string MatDir =
        "Assets/_Project/ExternalAssets/Sketchfab_CC_BY/Materials_SF";
    static readonly string[] Keys =
        { "apartment_midrise", "brick_house", "lowpoly_midrise_b" };
    const int W = 2560, H = 1440;

    public static void Run()
    {
        ImportSettings();
        string outDir = System.Environment.GetFolderPath(
            System.Environment.SpecialFolder.UserProfile) +
            "/workspace/your_files/game-tycoon-preview";
        Directory.CreateDirectory(outDir);
        // SEBELUM sudah dirender run pertama, file dipertahankan
        foreach (var key in Keys) ApplyHD(key);
        AssetDatabase.SaveAssets();
        Etalase(outDir, "SESUDAH", "poles-raw-sesudah.png", false);
        Etalase(outDir, "SESUDAH CLOSE-UP", "poles-raw-closeup.png", true);
        Debug.Log("POLES_HD_OK");
    }

    static void ImportSettings()
    {
        AssetDatabase.Refresh();
        foreach (var guid in AssetDatabase.FindAssets(
                     "t:Texture2D", new[] { TexDir.TrimEnd('/') }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var imp = AssetImporter.GetAtPath(path)
                as TextureImporter;
            if (imp == null) continue;
            bool normal = path.Contains("_normal");
            bool data = normal || path.Contains("_ms") ||
                        path.Contains("_ao");
            imp.textureType = normal
                ? TextureImporterType.NormalMap
                : TextureImporterType.Default;
            imp.sRGBTexture = !data;
            imp.mipmapEnabled = true;
            imp.filterMode = FilterMode.Trilinear;
            imp.anisoLevel = 8;
            imp.maxTextureSize = 1024;
            var android = imp.GetPlatformTextureSettings("Android");
            android.overridden = true;
            android.maxTextureSize = 1024;
            android.format = TextureImporterFormat.ASTC_6x6;
            android.textureCompression =
                TextureImporterCompression.CompressedHQ;
            imp.SetPlatformTextureSettings(android);
            imp.SaveAndReimport();
        }
        Debug.Log("POLES_IMPORT_OK");
    }

    static Texture2D LoadTex(string key, int idx, string kind)
    {
        return AssetDatabase.LoadAssetAtPath<Texture2D>(
            TexDir + "poles_" + key + "_img" + idx + "_" +
            kind + ".png");
    }

    static void ApplyHD(string key)
    {
        string prefabPath =
            "Assets/Resources/Sketchfab/" + key + ".prefab";
        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        var cache = new Dictionary<string, Material>();
        int changed = 0, pink = 0;
        foreach (var r in root.GetComponentsInChildren<Renderer>(true))
        {
            var mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                var src = mats[i];
                if (src == null) { pink++; continue; }
                Texture tex = src.HasProperty("_BaseMap")
                    ? src.GetTexture("_BaseMap") : null;
                int idx = -1;
                if (tex != null)
                {
                    var m = Regex.Match(tex.name, @"(?:image_|_img)(\d+)");
                    if (m.Success) idx = int.Parse(m.Groups[1].Value);
                }
                string ck = src.name + "|" + idx;
                if (cache.TryGetValue(ck, out var cached))
                { mats[i] = cached; continue; }
                string safe = Regex.Replace(
                    "HD_" + key + "_" + src.name + "_" + idx,
                    @"[^A-Za-z0-9_.-]", "_");
                string path = MatDir + "/" + safe + ".mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(Shader.Find(
                        "Universal Render Pipeline/Lit"))
                        { name = safe };
                    AssetDatabase.CreateAsset(mat, path);
                }
                Color col = src.HasProperty("_BaseColor")
                    ? src.GetColor("_BaseColor") : Color.white;
                // tekstur poles sudah earthy; base color netralkan
                // agar tidak dobel gelap, kecuali material tanpa tekstur
                mat.SetColor("_BaseColor",
                    idx >= 0 ? new Color(0.80f,0.76f,0.70f,1f) : col);
                mat.mainTextureScale = src.mainTextureScale;
                mat.mainTextureOffset = src.mainTextureOffset;
                if (idx >= 0)
                {
                    var b = LoadTex(key, idx, "base");
                    var n = LoadTex(key, idx, "normal");
                    var ms = LoadTex(key, idx, "ms");
                    var ao = LoadTex(key, idx, "ao");
                    if (b != null) mat.SetTexture("_BaseMap", b);
                    if (n != null)
                    {
                        mat.SetTexture("_BumpMap", n);
                        mat.SetFloat("_BumpScale", 0.85f);
                        mat.EnableKeyword("_NORMALMAP");
                    }
                    if (ms != null)
                    {
                        mat.SetTexture("_MetallicGlossMap", ms);
                        mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    }
                    if (ao != null)
                    {
                        mat.SetTexture("_OcclusionMap", ao);
                        mat.SetFloat("_OcclusionStrength", 0.75f);
                        mat.EnableKeyword("_OCCLUSIONMAP");
                    }
                    changed++;
                }
                mat.SetFloat("_Metallic", 0f);
                mat.SetFloat("_Smoothness", 0.18f);
                mat.enableInstancing = true;
                EditorUtility.SetDirty(mat);
                cache[ck] = mat;
                mats[i] = mat;
                if (mat.shader == null ||
                    mat.shader.name.Contains("Error")) pink++;
            }
            r.sharedMaterials = mats;
        }
        PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        Debug.Log("POLES_APPLY " + key + " texMats=" + changed +
                  " pink=" + pink);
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

    static void Etalase(string outDir, string label, string file,
                        bool closeup)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,
                                    NewSceneMode.Single);
        QualitySettings.antiAliasing = 4;
        QualitySettings.shadowResolution = UnityEngine.ShadowResolution.VeryHigh;
        QualitySettings.shadowDistance = 220f;
        RenderSettings.ambientMode = UnityEngine.Rendering
            .AmbientMode.Trilight;
        RenderSettings.ambientSkyColor =
            new Color(0.52f, 0.60f, 0.72f);
        RenderSettings.ambientEquatorColor =
            new Color(0.64f, 0.58f, 0.48f);
        RenderSettings.ambientGroundColor =
            new Color(0.38f, 0.34f, 0.28f);
        RenderSettings.fog = false;
        var sunGo = new GameObject("Sun");
        var sun = sunGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.30f;
        sun.color = new Color(1f, 0.88f, 0.72f); // golden
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.92f;
        sun.shadowCustomResolution = 4096;
        sunGo.transform.rotation = Quaternion.Euler(42f, -38f, 0f);

        var floorMat = new Material(Shader.Find(
            "Universal Render Pipeline/Lit"));
        floorMat.SetColor("_BaseColor",
                          new Color(0.40f, 0.39f, 0.35f));
        floorMat.SetFloat("_Smoothness", 0.04f);
        var floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
        Object.DestroyImmediate(floor.GetComponent<Collider>());
        floor.transform.localScale = new Vector3(90f, 1f, 40f);
        floor.GetComponent<Renderer>().sharedMaterial = floorMat;

        var placed = new List<(string, Bounds)>();
        float x = 0f;
        foreach (var key in Keys)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/Resources/Sketchfab/" + key + ".prefab");
            var inst = (GameObject)PrefabUtility
                .InstantiatePrefab(prefab);
            var b = BoundsOf(inst);
            float cx = x + b.size.x * 0.5f;
            inst.transform.position = new Vector3(cx, 0f, 0f);
            b = BoundsOf(inst);
            placed.Add((key, b));
            x += b.size.x + 14f;
            var lab = new GameObject("Label_" + key);
            lab.transform.position =
                new Vector3(cx, b.max.y + 2.4f, 0f);
            var tm = lab.AddComponent<TextMesh>();
            tm.text = label + " " + key;
            tm.fontSize = 64;
            tm.characterSize = 0.22f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.07f, 0.07f, 0.09f);
        }

        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<UnityEngine.Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.72f, 0.79f, 0.86f);
        cam.fieldOfView = 36f;
        cam.nearClipPlane = 0.5f;
        cam.farClipPlane = 900f;
        cam.aspect = (float)W / H;
        var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
        urp.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        urp.antialiasingQuality = AntialiasingQuality.High;
        var rt = new RenderTexture(W, H, 24,
            RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        cam.targetTexture = rt;

        float minX, maxX, maxY;
        if (closeup)
        {
            // fasad apartment + brick saja, lebih dekat
            minX = placed[0].Item2.min.x;
            maxX = placed[1].Item2.max.x;
            maxY = Mathf.Max(placed[0].Item2.max.y,
                             placed[1].Item2.max.y);
        }
        else
        {
            minX = placed[0].Item2.min.x;
            maxX = placed[2].Item2.max.x;
            maxY = 0f;
            foreach (var p in placed)
                maxY = Mathf.Max(maxY, p.Item2.max.y);
        }
        float cxAll = (minX + maxX) * 0.5f;
        float width = maxX - minX;
        float dist = width * 0.5f /
            (Mathf.Tan(18f * Mathf.Deg2Rad) * ((float)W / H)) *
            (closeup ? 1.02f : 1.16f);
        dist = Mathf.Max(dist, closeup ? 38f : 52f);
        var target = new Vector3(cxAll, maxY * 0.40f, 0f);
        var dir = new Vector3(0.20f, 0.38f, -1f).normalized;
        cam.transform.position = target + dir * dist;
        cam.transform.LookAt(target);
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
        Debug.Log("POLES_SAVED " + file + " dist=" + dist);
    }
}
