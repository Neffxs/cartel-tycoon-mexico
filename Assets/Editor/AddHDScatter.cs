using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Tambah variasi saguaro/prickly pear/rock/palm HD di sekitar
/// scatter existing. Idempoten via root ModelHD_ScatterExtra.
public static class AddHDScatter
{
    public static void Run()
    {
        var scene = EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var env = GameObject.Find("Environment_Peta1200");
        Transform scatter = null;
        foreach (var t in env.GetComponentsInChildren<Transform>(true))
            if (t.name == "Scatter") scatter = t;
        var old = scatter.Find("ModelHD_ScatterExtra");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        var root = new GameObject("ModelHD_ScatterExtra");
        root.transform.SetParent(scatter, false);
        var pts = new List<Vector3>();
        foreach (Transform ch in scatter)
            if (ch != root.transform) pts.Add(ch.position);
        var rng = new System.Random(42);
        string[] models = { "saguaro_cactus_kenney",
            "prickly_pear_cactus_poly_by_google", "rock_large_kenney",
            "palm_tall_kenney", "cactus_flowers_quaternius" };
        int placed = 0;
        for (int i = 0; i < 150 && pts.Count > 0; i++)
        {
            var p = pts[rng.Next(pts.Count)] + new Vector3(
                (float)(rng.NextDouble() * 14 - 7), 0,
                (float)(rng.NextDouble() * 14 - 7));
            if (Mathf.Abs(p.x) > 580 || Mathf.Abs(p.z) > 580) continue;
            string file = models[i % models.Length];
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/ExternalAssets/HD_Models/" + file + ".glb");
            if (asset == null) continue;
            var holder = new GameObject("ModelHD_" + file);
            holder.transform.SetParent(root.transform, false);
            holder.transform.position = p;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(asset);
            go.transform.SetParent(holder.transform, false);
            go.transform.localRotation =
                Quaternion.Euler(0, rng.Next(360), 0);
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);
            var rs = go.GetComponentsInChildren<Renderer>(true);
            var b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            float targetH = file.Contains("palm") ? 7f :
                file.Contains("saguaro") ? 5.5f : 3f;
            float s = targetH / Mathf.Max(b.size.y, 0.001f);
            go.transform.localScale *= s;
            b = rs[0].bounds;
            foreach (var r in rs) b.Encapsulate(r.bounds);
            go.transform.position += new Vector3(p.x - b.center.x,
                -b.min.y, p.z - b.center.z);
            placed++;
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("HD_SCATTER_EXTRA placed=" + placed);
    }
}
