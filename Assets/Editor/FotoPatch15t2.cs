using System.Collections.Generic;
using System.IO;
using System.Reflection;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;

/// Foto + audit Patch 15 TAHAP 2 (proxy LOD polish + terrain
/// HeightAt baru). Metode ukur SAMA FotoPatch15b: setup visual
/// sama persis, zoom-out target 0,-10 zoom 1180 pitch 56,
/// renderer aktif + drawCallEst + tris. Audit tambahan:
/// terrain mesh Ground (nama/vertex/tris/bounds/collider),
/// sampel HeightAt (rim/dune/canyon/sungai/laut/zona bangun),
/// y bangunan gameplay per region, NavMesh sample+path antar
/// pusat region. Scene tidak disimpan.
/// -p15t2Mode sebelum : ukur + audit saja.
/// -p15t2Mode sesudah : ukur + audit + 5 foto 1920x1080.
public static class FotoPatch15t2
{
    const int W = 1920, PH = 1080;
    static UnityEngine.Camera _cam;
    static MobileIsometricCamera _iso;
    static RenderTexture _rt;
    static string _outDir;
    static int _red;
    static ContinuousMapMexico _kontinu;
    static Prompt12VisualFinal _p12;
    static MasterOverhaulVisual _master;

    static readonly Vector2[] Centers =
    {
        new Vector2(-390f, 393f), new Vector2(0f, 393f),
        new Vector2(390f, 393f), new Vector2(-450f, 0f),
        new Vector2(-150f, 0f), new Vector2(150f, 0f),
        new Vector2(450f, 0f), new Vector2(-390f, -393f),
        new Vector2(0f, -393f), new Vector2(390f, -393f),
    };
    static readonly Vector2[] Halves =
    {
        new Vector2(157.5f, 157.5f), new Vector2(157.5f, 157.5f),
        new Vector2(157.5f, 157.5f), new Vector2(120f, 150f),
        new Vector2(120f, 150f), new Vector2(120f, 150f),
        new Vector2(120f, 150f), new Vector2(157.5f, 157.5f),
        new Vector2(157.5f, 157.5f), new Vector2(157.5f, 157.5f),
    };
    static readonly string[] Names =
    {
        "FronteraOeste", "PasoFronterizo", "MesaAlta",
        "CostaEsmeralda", "ValleInicial", "LlanosCentro",
        "SierraSeca", "BahiaSur", "RioSur", "CanonRojo",
    };

    public static void Run()
    {
        string mode = "sesudah";
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-p15t2Mode") mode = args[i + 1];

        Application.logMessageReceived += (cond, stack, type) =>
        { if (type == LogType.Error || type == LogType.Exception)
          { _red++; Debug.Log("P15T2_RED " + cond); } };
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        _cam = Object.FindFirstObjectByType<UnityEngine.Camera>();
        _iso = _cam.GetComponent<MobileIsometricCamera>();
        var economy =
            Object.FindFirstObjectByType<EconomyAndHeatManager>();
        economy.Init();
        foreach (var canvas in Object.FindObjectsByType<Canvas>(
                     FindObjectsSortMode.None))
            canvas.enabled = false;
        _outDir = System.Environment.GetFolderPath(
                      System.Environment.SpecialFolder.UserProfile)
                  + "/workspace/your_files/game-tycoon-preview";
        Directory.CreateDirectory(_outDir);
        _rt = new RenderTexture(W, PH, 24,
            RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        _cam.targetTexture = _rt;
        _cam.aspect = (float)W / PH;

        // Urutan setup sama persis FotoPatch15b.
        var hd = new GameObject("VisualHDFoto")
            .AddComponent<VisualHD>();
        hd.Apply();
        var biome = new GameObject("BiomeFoto")
            .AddComponent<BiomeMexico>();
        biome.Apply();
        _kontinu = new GameObject("KontinuFoto")
            .AddComponent<ContinuousMapMexico>();
        _kontinu.Apply();
        _kontinu.RefreshDynamic(true);
        var faseB = new GameObject("VisualFaseBFoto")
            .AddComponent<VisualFaseB>();
        faseB.GetType().GetMethod("Scan",
            BindingFlags.NonPublic | BindingFlags.Instance)
            ?.Invoke(faseB, null);
        _kontinu.RefreshDynamic(true);
        _p12 = new GameObject("Prompt12Foto")
            .AddComponent<Prompt12VisualFinal>();
        _p12.Apply();
        _p12.Enforce();
        var sf = new GameObject("SketchfabFoto")
            .AddComponent<SketchfabBestVisual>();
        sf.Apply();
        var town = new GameObject("TownRivalFoto")
            .AddComponent<TownAndRivalVisual>();
        town.Apply();
        _master = new GameObject("Master2Foto")
            .AddComponent<MasterOverhaulVisual>();
        _master.Apply();
        _p12.Enforce();

        var camData = _cam.GetComponent<
            UnityEngine.Rendering.Universal
                .UniversalAdditionalCameraData>();
        if (camData != null)
        {
            camData.renderPostProcessing = false;
            camData.antialiasing =
                UnityEngine.Rendering.Universal
                    .AntialiasingMode.None;
        }

        _iso.SetDesired(new Vector3(0f, 0f, -10f), 0f, 1180f);
        _iso.SetCinematic(56f, 0f);
        _iso.SnapToDesired();
        _master.RefreshLod();
        var culling =
            Object.FindFirstObjectByType<PropCullingManager>();
        if (culling != null) culling.Refresh();
        _cam.Render(); _cam.Render();
        Report(mode.ToUpperInvariant());
        TerrainAudit();
        HeightAudit();
        IdenticalAudit();
        BuildingAudit();
        CityBoundsAudit();
        NavAudit();

        if (mode == "sesudah")
        {
            _kontinu.StageTrafficForPhoto(
                new Vector3(20f, 0f, 140f));
            Shoot(new Vector3(0f, 0f, -20f), 0f, 1400f, 72f,
                  _outDir + "/patch15t2-foto1-topdown.png");
            Shoot(new Vector3(-170f, 0f, 40f), 0f, 540f, 45f,
                  _outDir + "/patch15t2-foto2-45a.png");
            Shoot(new Vector3(230f, 0f, -170f), 0f, 540f, 45f,
                  _outDir + "/patch15t2-foto3-45b.png");
            Shoot(new Vector3(0f, 0f, 270f), 0f, 500f, 45f,
                  _outDir + "/patch15t2-foto4-45c.png");
            Shoot(new Vector3(28f, 0f, 118f), 0f, 85f, 46f,
                  _outDir + "/patch15t2-foto5-closeup.png");
        }
        _cam.targetTexture = null;
        Debug.Log("FOTO_PATCH15T2_OK mode=" + mode +
                  " redErrors=" + _red);
    }

    static long TrisOf(Renderer r)
    {
        var mf = r.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
            return mf.sharedMesh.triangles.Length / 3;
        var smr = r as SkinnedMeshRenderer;
        if (smr != null && smr.sharedMesh != null)
            return smr.sharedMesh.triangles.Length / 3;
        return 0;
    }

    static void Report(string label)
    {
        int renderers = 0, pink = 0, drawEst = 0;
        long tris = 0;
        int proxyRend = 0, detailRend = 0;
        long proxyTris = 0, detailTris = 0;
        foreach (var r in Object.FindObjectsByType<Renderer>(
                     FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy)
                continue;
            renderers++;
            drawEst += Mathf.Max(1, r.sharedMaterials.Length);
            long t = TrisOf(r);
            tris += t;
            foreach (var m in r.sharedMaterials)
                if (m == null || m.shader == null ||
                    m.shader.name.Contains("Error")) pink++;
            if (r.gameObject.name.StartsWith("M2ProxyMesh_"))
            { proxyRend++; proxyTris += t; }
            if (r.gameObject.name.StartsWith("M2Detail_"))
            { detailRend++; detailTris += t; }
        }
        Debug.Log("P15T2_BUKTI_" + label +
                  " renderersAktif=" + renderers +
                  " drawCallEst=" + drawEst +
                  " trisAktif=" + tris +
                  " pink=" + pink +
                  " proxyRendAktif=" + proxyRend +
                  " proxyTrisAktif=" + proxyTris +
                  " detailRendAktif=" + detailRend +
                  " detailTrisAktif=" + detailTris +
                  " proxyMeshTotal=" + _master.ProxyMeshes +
                  " proxyTrisTotal=" + _master.ProxyTris +
                  " atlasTiles=" + _master.AtlasTiles);
    }

    static void TerrainAudit()
    {
        var ground = GameObject.Find("Ground");
        if (ground == null)
        { Debug.Log("P15T2_TERRAIN Ground HILANG"); return; }
        var mf = ground.GetComponent<MeshFilter>();
        var mesh = mf != null ? mf.sharedMesh : null;
        var col = ground.GetComponent<MeshCollider>();
        var rend = ground.GetComponent<Renderer>();
        var mat = rend != null ? rend.sharedMaterial : null;
        float bump = mat != null && mat.HasProperty("_BumpScale")
            ? mat.GetFloat("_BumpScale") : -1f;
        string bumpTex = mat != null &&
            mat.HasProperty("_BumpMap") &&
            mat.GetTexture("_BumpMap") != null
            ? mat.GetTexture("_BumpMap").name : "(null)";
        Debug.Log("P15T2_TERRAIN mesh=" +
                  (mesh != null ? mesh.name : "(null)") +
                  " verts=" + (mesh != null
                      ? mesh.vertexCount : 0) +
                  " tris=" + (mesh != null
                      ? mesh.triangles.Length / 3 : 0) +
                  " boundsY=" + (mesh != null
                      ? mesh.bounds.min.y.ToString("0.0") + ".." +
                        mesh.bounds.max.y.ToString("0.0") : "?") +
                  " colliderMesh=" + (col != null &&
                      col.sharedMesh != null
                      ? col.sharedMesh.name : "(null)") +
                  " colliderSamaMesh=" + (col != null &&
                      mesh != null && col.sharedMesh == mesh) +
                  " mat=" + (mat != null ? mat.name : "(null)") +
                  " bumpScale=" + bump.ToString("0.00") +
                  " bumpTex=" + bumpTex +
                  " pos=" + ground.transform.position +
                  " scale=" + ground.transform.localScale);
    }

    static string H(float x, float z) =>
        ContinuousMapMexico.HeightAt(x, z).ToString("0.00");

    static void HeightAudit()
    {
        // Sampel: rim 4 sisi, dune luar zona, canyon x=300,
        // sungai utara, laut barat, highway, pusat region.
        Debug.Log("P15T2_HEIGHT rimUtara(200,590)=" + H(200f, 590f) +
                  " rimSelatan(-200,-590)=" + H(-200f, -590f) +
                  " rimTimur(590,200)=" + H(590f, 200f) +
                  " rimSudut(575,575)=" + H(575f, 575f) +
                  " rimBaratLaut(-590,0)=" + H(-590f, 0f) +
                  " duneCelahA(-285,100)=" + H(-285f, 100f) +
                  " duneCelahB(285,-100)=" + H(285f, -100f) +
                  " duneCelahC(-100,285)=" + H(-100f, 285f) +
                  " duneCelahD(100,-285)=" + H(100f, -285f) +
                  " canyon(300,0)=" + H(300f, 0f) +
                  " canyonBahu(324,0)=" + H(324f, 0f) +
                  " sungaiUtara(0," +
                  ContinuousMapMexico.RiverNorthZ(0f)
                      .ToString("0") + ")=" +
                  H(0f, ContinuousMapMexico.RiverNorthZ(0f)) +
                  " highwayNS(0,0)=" + H(0f, 0f) +
                  " laut(-600,300)=" + H(-600f, 300f));
        for (int i = 0; i < Centers.Length; i++)
        {
            float cx = Centers[i].x, cz = Centers[i].y;
            float hx = Halves[i].x - 2f, hz = Halves[i].y - 2f;
            float worst = 0f;
            foreach (var p in new[]
            {
                new Vector2(cx, cz),
                new Vector2(cx - hx, cz - hz),
                new Vector2(cx + hx, cz - hz),
                new Vector2(cx - hx, cz + hz),
                new Vector2(cx + hx, cz + hz),
                new Vector2(cx, cz - hz),
                new Vector2(cx, cz + hz),
            })
                worst = Mathf.Max(worst, Mathf.Abs(
                    ContinuousMapMexico.HeightAt(p.x, p.y)));
            Debug.Log("P15T2_HEIGHT_REGION " + Names[i] +
                      " pusat=" + H(cx, cz) +
                      " maxAbsZona=" + worst.ToString("0.000"));
        }
    }

    static void IdenticalAudit()
    {
        float worst = 0f;
        for (float x = -600f; x <= 600f; x += 37f)
        for (float z = -600f; z <= 600f; z += 41f)
            worst = Mathf.Max(worst, Mathf.Abs(
                ContinuousMapMexico.HeightAt(x, z) -
                SetupWorldMap1200.HeightAt(x, z)));
        Debug.Log("P15T2_HEIGHT_IDENTIK maxSelisih=" +
                  worst.ToString("0.000000"));
    }

    static void CityBoundsAudit()
    {
        // y dasar cluster kota (proxy+detail) per region:
        // bangunan kota harus berdiri di zona datar y~0.
        for (int i = 0; i < 10; i++)
        {
            float minY = 999f, maxY = -999f; int n = 0;
            foreach (var r in Object.FindObjectsByType<Renderer>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                string nm = r.gameObject.name;
                if (nm != "M2ProxyMesh_Kota" + i &&
                    nm != "M2ProxyMesh_Kota" + i + "_Cutout" &&
                    !nm.StartsWith("M2Detail_Kota" + i + "|"))
                    continue;
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                Bounds b = mf.sharedMesh.bounds;
                minY = Mathf.Min(minY, b.min.y);
                maxY = Mathf.Max(maxY, b.max.y);
                n++;
            }
            Debug.Log("P15T2_CITYBOUNDS " + Names[i] +
                      " mesh=" + n + " yMin=" +
                      minY.ToString("0.00") + " yMax=" +
                      maxY.ToString("0.00"));
        }
    }

    static void BuildingAudit()
    {
        var all = Object.FindObjectsByType<BuildingBase>(
            FindObjectsSortMode.None);
        for (int i = 0; i < Centers.Length; i++)
        {
            int n = 0; float minY = 999f, maxY = -999f;
            foreach (var b in all)
            {
                Vector3 p = b.transform.position;
                if (Mathf.Abs(p.x - Centers[i].x) <= Halves[i].x &&
                    Mathf.Abs(p.z - Centers[i].y) <= Halves[i].y)
                {
                    n++;
                    minY = Mathf.Min(minY, p.y);
                    maxY = Mathf.Max(maxY, p.y);
                }
            }
            Debug.Log("P15T2_BUILDING " + Names[i] +
                      " gameplayBangunan=" + n +
                      " yMin=" + (n > 0
                          ? minY.ToString("0.00") : "-") +
                      " yMax=" + (n > 0
                          ? maxY.ToString("0.00") : "-") +
                      " heightAtPusat=" +
                      H(Centers[i].x, Centers[i].y));
        }
    }

    static void NavAudit()
    {
        int surfaces = 0, agentType = 0;
        foreach (var s in Object.FindObjectsByType<NavMeshSurface>(
                     FindObjectsSortMode.None))
        {
            if (s.navMeshData != null)
            {
                NavMesh.AddNavMeshData(s.navMeshData);
                surfaces++;
                agentType = s.agentTypeID;
            }
        }
        var filter = new NavMeshQueryFilter
        {
            agentTypeID = agentType,
            areaMask = NavMesh.AllAreas,
        };
        var sampled = new Vector3[Centers.Length];
        for (int i = 0; i < Centers.Length; i++)
        {
            var want = new Vector3(Centers[i].x, 0f, Centers[i].y);
            bool ok = NavMesh.SamplePosition(want,
                out NavMeshHit hit, 60f, filter);
            sampled[i] = ok ? hit.position : want;
            Debug.Log("P15T2_NAV_SAMPLE " + Names[i] +
                      " ok=" + ok + " pos=" +
                      (ok ? hit.position.ToString() : "-") +
                      " jarak=" + (ok
                          ? Vector3.Distance(want, hit.position)
                              .ToString("0.0") : "-"));
        }
        // Path tiap pusat ke Valle Inicial (indeks 4) dan
        // rantai antar pusat berurutan.
        for (int i = 0; i < Centers.Length; i++)
        {
            if (i == 4) continue;
            var path = new NavMeshPath();
            bool ok = NavMesh.CalculatePath(sampled[i],
                sampled[4], filter, path);
            Debug.Log("P15T2_NAV_PATH " + Names[i] +
                      "->ValleInicial ok=" + ok +
                      " status=" + path.status +
                      " corners=" + path.corners.Length);
        }
        Debug.Log("P15T2_NAV surfaces=" + surfaces +
                  " agentType=" + agentType);
    }

    static void Shoot(Vector3 target, float yaw, float zoom,
                      float pitch, string path)
    {
        _iso.SetDesired(target, yaw, zoom);
        _iso.SetCinematic(pitch, 0f);
        _iso.SnapToDesired();
        _master.RefreshLod();
        var economy =
            Object.FindFirstObjectByType<EconomyAndHeatManager>();
        if (economy != null)
            foreach (var b in economy.Buildings) b.TickBuilding(0f);
        _kontinu.TickTraffic(0.01f);
        _p12.Enforce();
        var culling =
            Object.FindFirstObjectByType<PropCullingManager>();
        if (culling != null) culling.Refresh();
        Canvas.ForceUpdateCanvases();
        _cam.Render();
        SavePng(path);
    }

    static void SavePng(string path)
    {
        RenderTexture.active = _rt;
        var tex = new Texture2D(W, PH, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, PH), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = null;
        Debug.Log("P15T2_SAVED " + path);
    }
}
