using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// Audit Master2: metrik prefab Sketchfab/HD + objek kunci scene Main.
public static class AuditMaster2
{
    public static void Run()
    {
        string[] keys =
        {
            "police_station","fire_station","bank","town_hall","market",
            "mexican_house_b","warehouse_rival","watchtower","container",
            "hangar","rock","props_pack","apartment_midrise","brick_house",
            "lowpoly_midrise_a","lowpoly_midrise_b","san_vicente",
            "industrial","italian","house_oil","colonial","cactus_pack",
            "veh_pickup","veh_suv","veh_police","veh_fire","veh_truck",
            "venezuelan",
        };
        foreach (var k in keys) Audit("Assets/Resources/Sketchfab/" + k + ".prefab", k);
        string[] hd = { "airplane","truck","van","casino","hotel","armored_pickup","suv_luxury","police_car" };
        foreach (var k in hd) Audit("Assets/Resources/HD/" + k + ".prefab", "HD/" + k);

        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        int rend = 0, pink = 0; long tris = 0;
        var mats = new HashSet<int>();
        foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
            rend++;
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
                tris += mf.sharedMesh.triangles.Length / 3;
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || m.shader == null || m.shader.name.Contains("Error")) pink++;
                else mats.Add(m.GetInstanceID());
            }
        }
        Debug.Log($"AUDIT_SCENE renderers={rend} tris={tris} mats={mats.Count} pink={pink}");
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            string n = t.name;
            bool key = n.StartsWith("Landmark_") || n.StartsWith("BalaiKota_") ||
                       n.StartsWith("PasarKota_") || n.StartsWith("MarkasRival_") ||
                       n == "LautBarat" || n == "Bld_OceanPeta" || n == "Ground";
            if (!key) continue;
            var rs = t.GetComponentsInChildren<Renderer>(true);
            Debug.Log($"AUDIT_OBJ {n} pos={t.position} active={t.gameObject.activeSelf} childRenderers={rs.Length} parent={(t.parent != null ? t.parent.name : "-")}");
            if (n.StartsWith("Landmark_"))
                foreach (Transform c in t)
                    Debug.Log($"AUDIT_CHILD {n}/{c.name} local={c.localPosition} world={c.position} scale={c.localScale} rend={c.GetComponentsInChildren<Renderer>(true).Length}");
        }
        Debug.Log("AUDIT_MASTER2_OK");
    }

    static void Audit(string path, string label)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null) { Debug.Log("AUDIT_MISSING " + label); return; }
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        inst.transform.position = Vector3.zero;
        inst.transform.rotation = Quaternion.identity;
        long tris = 0; int rend = 0;
        var mats = new HashSet<string>();
        Bounds b = new Bounds(Vector3.zero, Vector3.zero); bool first = true;
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            if (!r.enabled) continue;
            rend++;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null) tris += mf.sharedMesh.triangles.Length / 3;
            var smr = r as SkinnedMeshRenderer;
            if (smr != null && smr.sharedMesh != null) tris += smr.sharedMesh.triangles.Length / 3;
            foreach (var m in r.sharedMaterials) if (m != null) mats.Add(m.name);
        }
        Debug.Log($"AUDIT_MODEL {label} tris={tris} renderers={rend} mats={mats.Count} size={b.size} minY={b.min.y:F2} center={b.center} matNames={string.Join(",", mats)}");
        Object.DestroyImmediate(inst);
    }
}
