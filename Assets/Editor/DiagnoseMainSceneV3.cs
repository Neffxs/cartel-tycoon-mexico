using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class DiagnoseMainSceneV3
{
    public static void Run()
    {
        foreach (var path in new[]{"Assets/Scenes/MainMenu.unity","Assets/Scenes/Main.unity"})
        {
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            var roots = scene.GetRootGameObjects();
            var all = Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var renderers = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var meshes = new HashSet<Mesh>();
            long trisActive=0, trisAll=0, vertsActive=0;
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (mf.sharedMesh==null) continue;
                meshes.Add(mf.sharedMesh);
                long t=0; for(int i=0;i<mf.sharedMesh.subMeshCount;i++) t+=(long)mf.sharedMesh.GetIndexCount(i)/3;
                trisAll+=t;
                var r=mf.GetComponent<Renderer>();
                if (mf.gameObject.activeInHierarchy && r!=null && r.enabled) { trisActive+=t; vertsActive+=mf.sharedMesh.vertexCount; }
            }
            var mats=new HashSet<Material>(); var texs=new HashSet<Texture>();
            foreach(var r in renderers) foreach(var m in r.sharedMaterials){ if(m==null)continue; mats.Add(m);
                foreach(var prop in m.GetTexturePropertyNames()){var tx=m.GetTexture(prop); if(tx!=null)texs.Add(tx);} }
            long texBytes=0; foreach(var t in texs){ long b=(long)t.width*t.height*4; texBytes+=b; }
            var comps = Object.FindObjectsByType<Component>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var byType = comps.GroupBy(c=>c.GetType().FullName).OrderByDescending(g=>g.Count()).Take(30);
            Debug.Log($"DIAGV3 scene={path} roots={roots.Length} transforms={all.Length} components={comps.Length} renderers={renderers.Length} renderersActiveEnabled={renderers.Count(r=>r.gameObject.activeInHierarchy&&r.enabled)} meshFilters={Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None).Length} uniqueMeshes={meshes.Count} trisAll={trisAll} trisActive={trisActive} vertsActive={vertsActive} materials={mats.Count} textures={texs.Count} texRGBA_MB={texBytes/1048576f:F1}");
            foreach(var g in byType) Debug.Log($"DIAGV3_COMP {path} {g.Key}={g.Count()}");
            foreach(var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                Debug.Log($"DIAGV3_LIGHT {path} {l.name} type={l.type} active={l.gameObject.activeInHierarchy} enabled={l.enabled} shadows={l.shadows} intensity={l.intensity}");
            foreach(var t in Object.FindObjectsByType<Terrain>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                var d=t.terrainData;
                Debug.Log($"DIAGV3_TERRAIN {path} {t.name} active={t.gameObject.activeInHierarchy} size={d.size} heightmapRes={d.heightmapResolution} alphamap={d.alphamapWidth}x{d.alphamapHeight} layers={d.terrainLayers.Length} detailRes={d.detailResolution} trees={d.treeInstanceCount}");
            }
            foreach(var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include,FindObjectsSortMode.None))
            {
                var data=c.GetUniversalAdditionalCameraData();
                Debug.Log($"DIAGV3_CAM {path} {c.name} active={c.gameObject.activeInHierarchy} far={c.farClipPlane} hdr={c.allowHDR} msaa={c.allowMSAA} post={data.renderPostProcessing} antialias={data.antialiasing}");
            }
            // NavMesh surfaces via reflection-free component name scan
            foreach(var c in comps) if(c.GetType().Name.Contains("NavMesh"))
                Debug.Log($"DIAGV3_NAV {path} {c.gameObject.name} {c.GetType().FullName} active={c.gameObject.activeInHierarchy}");
            var custom = comps.Where(c=>c.GetType().Namespace!=null && c.GetType().Namespace.StartsWith("GameTycoon")).ToList();
            Debug.Log($"DIAGV3_CUSTOM {path} total={custom.Count} activeEnabled={custom.Count(c=>c.gameObject.activeInHierarchy && (!(c is Behaviour b)||b.enabled))} types={custom.Select(c=>c.GetType()).Distinct().Count()}");
            foreach(var r in roots) Debug.Log($"DIAGV3_ROOT {path} {r.name} active={r.activeSelf} children={r.GetComponentsInChildren<Transform>(true).Length}");
            foreach(var v in Object.FindObjectsByType<Volume>(FindObjectsInactive.Include,FindObjectsSortMode.None))
                Debug.Log($"DIAGV3_VOLUME {path} {v.name} active={v.gameObject.activeInHierarchy} enabled={v.enabled} profile={(v.profile?v.profile.name:"null")} comps={(v.profile?string.Join(",",v.profile.components.Select(x=>x.GetType().Name+":"+(x.active?"on":"off"))):"")}");
        }
        Debug.Log("DIAGV3_DONE");
    }
}
