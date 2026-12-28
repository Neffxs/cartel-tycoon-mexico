using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Kit rakitan bangunan Tahap 6/7: material URP Lit + tekstur prosedural
/// maks 512px (di bawah batas 1K), primitif detail tanpa collider, papan
/// nama fisik, dan pemasangan aset ExternalAssets ternormalisasi yang
/// diskala dari bounds terukur (pivot bawah Y=0).
/// </summary>
public static class BuildingKit
{
    public const string MatDir = "Assets/_Project/Materials";
    static readonly Dictionary<string, Material> Cache = new Dictionary<string, Material>();

    // ------------------------------------------------------------ material
    public static Material Mat(string name, Color color, float metallic = 0f,
                               float smoothness = 0.35f, Color? emission = null,
                               Texture2D texture = null, Vector2? tiling = null)
    {
        if (Cache.TryGetValue(name, out Material cached) && cached != null) return cached;
        Directory.CreateDirectory(MatDir);
        string path = MatDir + "/Bld_" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.enableInstancing = true; // GPU Instancing (Fase A)
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Metallic", metallic);
        mat.SetFloat("_Smoothness", smoothness);
        if (texture != null)
        {
            mat.SetTexture("_BaseMap", texture);
            mat.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
        }
        if (emission.HasValue)
        {
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission.Value);
        }
        if (color.a < 0.999f)
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        EditorUtility.SetDirty(mat);
        Cache[name] = mat;
        return mat;
    }

    // Palet Meksiko utara.
    public static Material Stucco => Mat("Stucco", new Color(0.92f, 0.82f, 0.66f), 0f, 0.25f, null, TexStucco());
    public static Material Adobe => Mat("Adobe", new Color(0.78f, 0.52f, 0.36f), 0f, 0.2f, null, TexStucco());
    public static Material Terracotta => Mat("Terracotta", Color.white, 0f, 0.3f, null, TexTiles(), new Vector2(3f, 2f));
    public static Material Concrete => Mat("Concrete", new Color(0.62f, 0.62f, 0.60f), 0f, 0.3f, null, TexStucco());
    public static Material Steel => Mat("Steel", new Color(0.55f, 0.60f, 0.64f), 0.75f, 0.55f);
    public static Material Corrugated => Mat("Corrugated", Color.white, 0.55f, 0.5f, null, TexCorrugated(), new Vector2(6f, 1f));
    public static Material Wood => Mat("Wood", new Color(0.48f, 0.34f, 0.20f), 0f, 0.25f);
    public static Material DarkWood => Mat("DarkWood", new Color(0.32f, 0.22f, 0.14f), 0f, 0.25f);
    public static Material Soil => Mat("Soil", new Color(0.36f, 0.25f, 0.16f), 0f, 0.1f);
    public static Material DirtPad => Mat("DirtPad", new Color(0.66f, 0.52f, 0.36f), 0f, 0.12f, null, TexStucco());
    public static Material Asphalt => Mat("Asphalt", new Color(0.23f, 0.23f, 0.25f), 0f, 0.35f, null, TexStucco());
    public static Material CropA => Mat("CropA", new Color(0.24f, 0.52f, 0.22f), 0f, 0.3f);
    public static Material CropB => Mat("CropB", new Color(0.38f, 0.66f, 0.28f), 0f, 0.3f);
    public static Material Turquoise => Mat("Turquoise", new Color(0.10f, 0.58f, 0.60f), 0.1f, 0.5f);
    public static Material White => Mat("White", new Color(0.94f, 0.93f, 0.90f), 0f, 0.4f);
    public static Material Black => Mat("Black", new Color(0.08f, 0.08f, 0.09f), 0.2f, 0.4f);
    public static Material Yellow => Mat("Yellow", new Color(0.95f, 0.72f, 0.12f), 0.1f, 0.45f);
    public static Material Red => Mat("Red", new Color(0.72f, 0.18f, 0.14f), 0.1f, 0.45f);
    public static Material Hazard => Mat("Hazard", Color.white, 0f, 0.4f, null, TexHazard(), new Vector2(4f, 1f));
    public static Material RollDoor => Mat("RollDoor", Color.white, 0.6f, 0.5f, null, TexRollDoor(), new Vector2(1f, 3f));
    public static Material WindowWarm => Mat("WindowWarm", new Color(1f, 0.72f, 0.35f), 0f, 0.6f,
                                             new Color(1.6f, 0.95f, 0.35f));
    public static Material WindowTeal => Mat("WindowTeal", new Color(0.35f, 0.85f, 0.85f), 0f, 0.6f,
                                             new Color(0.25f, 1.1f, 1.1f));
    public static Material NeonPink => Mat("NeonPink", new Color(1f, 0.25f, 0.65f), 0f, 0.5f,
                                           new Color(2.4f, 0.35f, 1.2f));
    public static Material NeonCyan => Mat("NeonCyan", new Color(0.3f, 0.95f, 1f), 0f, 0.5f,
                                           new Color(0.4f, 1.8f, 2.2f));
    public static Material LampGlow => Mat("LampGlow", new Color(1f, 0.9f, 0.7f), 0f, 0.5f,
                                           new Color(2f, 1.6f, 0.9f));
    public static Material ShadeNet => Mat("ShadeNet", new Color(0.12f, 0.28f, 0.16f, 0.55f), 0f, 0.15f);
    public static Material Water => Mat("Water", new Color(0.15f, 0.65f, 0.72f, 0.85f), 0f, 0.85f,
                                        new Color(0.05f, 0.25f, 0.3f));

    // ------------------------------------------------------------ tekstur 512
    static Texture2D MakeTexture(string name, System.Func<int, int, Color> pixel)
    {
        Directory.CreateDirectory(MatDir);
        string path = MatDir + "/Bld_" + name + ".png";
        if (!File.Exists(path))
        {
            const int S = 512;
            var tex = new Texture2D(S, S, TextureFormat.RGB24, false);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
                for (int x = 0; x < S; x++)
                    px[y * S + x] = pixel(x, y);
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.maxTextureSize = 512;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Texture2D TexStucco() => MakeTexture("Stucco", (x, y) =>
    {
        float n = Mathf.PerlinNoise(x * 0.045f, y * 0.045f) * 0.16f + 0.90f;
        return new Color(n, n, n);
    });

    static Texture2D TexTiles() => MakeTexture("TerracottaTiles", (x, y) =>
    {
        int row = y / 64;
        int col = (x + (row % 2) * 32) / 64;
        float shade = 0.82f + ((row * 7 + col * 13) % 5) * 0.045f;
        float edge = (y % 64 < 5 || (x + (row % 2) * 32) % 64 < 4) ? 0.62f : 1f;
        return new Color(0.72f * shade * edge, 0.34f * shade * edge, 0.22f * shade * edge);
    });

    static Texture2D TexCorrugated() => MakeTexture("Corrugated", (x, y) =>
    {
        float wave = 0.72f + 0.28f * Mathf.Sin(x * Mathf.PI * 2f / 32f);
        float rust = Mathf.PerlinNoise(x * 0.02f, y * 0.02f) > 0.72f ? 0.82f : 1f;
        return new Color(0.62f * wave * rust, 0.66f * wave * rust, 0.68f * wave * rust);
    });

    static Texture2D TexHazard() => MakeTexture("Hazard", (x, y) =>
        ((x + y) / 48) % 2 == 0 ? new Color(0.95f, 0.72f, 0.10f) : new Color(0.10f, 0.10f, 0.10f));

    static Texture2D TexRollDoor() => MakeTexture("RollDoor", (x, y) =>
    {
        float slat = (y % 42 < 5) ? 0.55f : 0.92f + 0.08f * Mathf.Sin(y * 0.3f);
        return new Color(0.58f * slat, 0.62f * slat, 0.65f * slat);
    });

    // ------------------------------------------------------------ primitif
    public static GameObject Child(Transform parent, string name, Vector3 pos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        return go;
    }

    static GameObject Prim(Transform parent, string name, PrimitiveType type,
                           Vector3 pos, Vector3 scale, Material mat, Vector3 euler = default)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localRotation = Quaternion.Euler(euler);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    public static GameObject Box(Transform p, string n, Vector3 pos, Vector3 size,
                                 Material m, Vector3 euler = default) =>
        Prim(p, n, PrimitiveType.Cube, pos, size, m, euler);

    /// <summary>Silinder tegak (atau miring lewat euler), radius & tinggi nyata.</summary>
    public static GameObject Cyl(Transform p, string n, Vector3 pos, float radius,
                                 float height, Material m, Vector3 euler = default) =>
        Prim(p, n, PrimitiveType.Cylinder, pos,
             new Vector3(radius * 2f, height * 0.5f, radius * 2f), m, euler);

    public static GameObject Ball(Transform p, string n, Vector3 pos, Vector3 size,
                                  Material m) =>
        Prim(p, n, PrimitiveType.Sphere, pos, size, m);

    /// <summary>Atap pelana dua bidang miring, bubungan sepanjang Z.</summary>
    public static void GableRoof(Transform p, string n, Vector3 center, float width,
                                 float depth, float height, Material m)
    {
        float slopeLen = Mathf.Sqrt(width * width * 0.25f + height * height) + 0.35f;
        float angle = Mathf.Atan2(height, width * 0.5f) * Mathf.Rad2Deg;
        Box(p, n + "Kiri", center + new Vector3(-width * 0.25f, height * 0.5f, 0f),
            new Vector3(slopeLen, 0.16f, depth), m, new Vector3(0f, 0f, angle));
        Box(p, n + "Kanan", center + new Vector3(width * 0.25f, height * 0.5f, 0f),
            new Vector3(slopeLen, 0.16f, depth), m, new Vector3(0f, 0f, -angle));
        Box(p, n + "Bubungan", center + new Vector3(0f, height + 0.05f, 0f),
            new Vector3(0.34f, 0.18f, depth), m);
    }

    /// <summary>Papan nama fisik menghadap selatan (-Z) + teks.</summary>
    public static void Sign(Transform p, string text, Vector3 pos, float width,
                            Material boardMat, Color textColor, float height = 0.95f)
    {
        Box(p, "Papan_" + text, pos, new Vector3(width, height, 0.16f), boardMat);
        var go = Child(p, "Teks_" + text, pos + new Vector3(0f, 0f, -0.11f));
        // Muka TextMesh rotasi 0 terbaca benar dari selatan (-Z).
        // Papan menu utama dibuat dua sisi khusus di scene +
        // MainMenuUI menoggle muka yang menghadap kamera
        // (material font ZTest Always menembus papan).
        go.transform.localRotation = Quaternion.identity;
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 72;
        tm.characterSize = height * 0.62f / 7.2f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.fontStyle = FontStyle.Bold;
        tm.color = textColor;
    }

    public static void Crates(Transform p, Vector3 basePos, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float x = basePos.x + (i % 3) * 0.95f;
            float y = basePos.y + 0.45f + (i / 3) * 0.92f;
            float z = basePos.z + ((i / 3) % 2) * 0.4f;
            Box(p, "Peti", new Vector3(x, y, z), new Vector3(0.9f, 0.9f, 0.9f),
                i % 2 == 0 ? Wood : DarkWood, new Vector3(0f, (i * 23) % 20 - 10, 0f));
        }
    }

    public static void Barrels(Transform p, Vector3 basePos, int count, Material m)
    {
        for (int i = 0; i < count; i++)
            Cyl(p, "Drum", basePos + new Vector3((i % 3) * 0.78f, 0.55f, (i / 3) * 0.78f),
                0.34f, 1.1f, m);
    }

    public static void Floodlight(Transform p, Vector3 pos, float height = 4.6f)
    {
        Cyl(p, "TiangLampu", pos + new Vector3(0f, height * 0.5f, 0f), 0.09f, height, Steel);
        Box(p, "KepalaLampu", pos + new Vector3(0f, height + 0.12f, 0f),
            new Vector3(0.85f, 0.28f, 0.4f), Black);
        Box(p, "LensaLampu", pos + new Vector3(0f, height + 0.02f, -0.1f),
            new Vector3(0.72f, 0.1f, 0.3f), LampGlow);
    }

    // ------------------------------------------------------------ aset eksternal
    /// <summary>
    /// Pasang aset ternormalisasi: skala seragam agar dimensi horizontal
    /// terbesar = targetSize, tengah XZ di pos, dasar Y=pos.y.
    /// </summary>
    public static GameObject External(Transform parent, string asset, float targetSize,
                                      Vector3 pos, float yaw = 0f)
    {
        string path = "Assets/_Project/ExternalAssets/Normalized/" + asset + "_Normalized.prefab";
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogError("BUILDINGKIT aset hilang: " + path);
            return null;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = "Aset_" + asset;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one;

        Bounds b = Measure(go);
        float maxDim = Mathf.Max(b.size.x, b.size.z);
        float s = maxDim > 0.001f ? targetSize / maxDim : 1f;
        go.transform.localScale = Vector3.one * s;
        b = Measure(go);
        Vector3 center = b.center;
        go.transform.localPosition = new Vector3(
            pos.x - (center.x - parent.position.x),
            pos.y - (b.min.y - parent.position.y),
            pos.z - (center.z - parent.position.z));
        foreach (Collider c in go.GetComponentsInChildren<Collider>())
            Object.DestroyImmediate(c);
        return go;
    }

    public static Bounds Measure(GameObject go)
    {
        var rends = go.GetComponentsInChildren<Renderer>();
        if (rends.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rends[0].bounds;
        foreach (Renderer r in rends) b.Encapsulate(r.bounds);
        return b;
    }
}
