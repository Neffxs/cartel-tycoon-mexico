using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Tahap 4: scan .fbx/.glb/.obj di Assets/_Project/ExternalAssets,
/// normalisasi pivot bottom-center Y=0, auto-scale muat footprint
/// 1.8x1.8, BoxCollider grid 2x2, material URP Lit, simpan prefab
/// ke ExternalAssets/Normalized. Menu: GameTycoon/Normalize External Assets.
/// Batchmode: -executeMethod AssetNormalizerEditor.Run
/// </summary>
public static class AssetNormalizerEditor
{
    const string SrcDir = "Assets/_Project/ExternalAssets";
    const string OutDir = "Assets/_Project/ExternalAssets/Normalized";
    const float Footprint = 1.8f;

    [MenuItem("GameTycoon/Normalize External Assets")]
    public static void Run()
    {
        AssetDatabase.Refresh();
        if (!AssetDatabase.IsValidFolder(OutDir))
            AssetDatabase.CreateFolder(SrcDir, "Normalized");

        var paths = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("", new[] { SrcDir }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            string ext = Path.GetExtension(p).ToLowerInvariant();
            if ((ext == ".fbx" || ext == ".glb" || ext == ".gltf" || ext == ".obj")
                && !p.Contains("/Normalized/"))
                paths.Add(p);
        }
        paths.Sort();
        Debug.Log($"NORMALIZER scan={paths.Count}");

        foreach (string p in paths)
        {
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(p);
            if (asset == null)
            {
                Debug.LogWarning($"NORMALIZER_SKIP tidak bisa load {p}");
                continue;
            }
            string name = Path.GetFileNameWithoutExtension(p);
            var root = new GameObject(name + "_Normalized");
            var visual = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            visual.name = "ModelVisualChild";
            visual.transform.SetParent(root.transform, false);

            // Material -> URP Lit (pertahankan warna/tekstur dasar).
            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    mats[i] = ToUrpLit(mats[i], name + "_" + i);
                r.sharedMaterials = mats;
            }

            // Ukur bounds, scale muat 1.8x1.8, pivot bottom-center Y=0.
            var b = BoundsOf(visual);
            float maxXZ = Mathf.Max(b.size.x, b.size.z);
            float s = maxXZ > 0.0001f ? Footprint / maxXZ : 1f;
            visual.transform.localScale *= s;
            b = BoundsOf(visual);
            visual.transform.position -= new Vector3(b.center.x, b.min.y, b.center.z);
            b = BoundsOf(visual);

            var col = root.AddComponent<BoxCollider>();
            col.size = new Vector3(2f, Mathf.Max(b.size.y, 0.1f), 2f);
            col.center = new Vector3(0f, col.size.y * 0.5f, 0f);

            string outPath = $"{OutDir}/{name}_Normalized.prefab";
            PrefabUtility.SaveAsPrefabAsset(root, outPath);
            Debug.Log($"NORMALIZER_OK {name} size=({b.size.x:F2},{b.size.y:F2},{b.size.z:F2}) minY={b.min.y:F3} -> {outPath}");
            Object.DestroyImmediate(root);
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("NORMALIZER_DONE");
    }

    static Bounds BoundsOf(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        var b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static Material ToUrpLit(Material src, string fallbackName)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null || src == null) return src;
        if (src.shader == shader) return src;
        var m = new Material(shader) { name = fallbackName + "_URPLit" };
        // glTFast memakai nama properti sendiri; salin warna/tekstur apa pun
        // yang ditemukan (baseColorFactor, _BaseColor, _Color, baseColorTexture).
        Color col = Color.white; bool foundCol = false;
        Texture tex = null;
        int count = ShaderUtil.GetPropertyCount(src.shader);
        for (int i = 0; i < count; i++)
        {
            string prop = ShaderUtil.GetPropertyName(src.shader, i);
            var type = ShaderUtil.GetPropertyType(src.shader, i);
            string low = prop.ToLowerInvariant();
            if (type == ShaderUtil.ShaderPropertyType.Color &&
                (low.Contains("basecolor") || low == "_color") && !foundCol)
            { col = src.GetColor(prop); foundCol = true; }
            if (type == ShaderUtil.ShaderPropertyType.TexEnv &&
                (low.Contains("basecolor") || low.Contains("basemap") || low == "_maintex") && tex == null)
                tex = src.GetTexture(prop);
        }
        Debug.Log($"NORMALIZER_MAT {fallbackName} shader={src.shader.name} color={col} tex={(tex != null ? tex.name + " " + tex.width + "x" + tex.height : "none")}");
        m.SetColor("_BaseColor", col);
        if (tex != null) m.SetTexture("_BaseMap", tex);
        string dir = OutDir + "/Materials";
        if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder(OutDir, "Materials");
        string path = AssetDatabase.GenerateUniqueAssetPath($"{dir}/{m.name}.mat");
        AssetDatabase.CreateAsset(m, path);
        return m;
    }
}
