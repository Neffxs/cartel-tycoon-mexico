using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using GameTycoon.Camera;
using GameTycoon.Core;

/// Foto + ukur Patch 15 TAHAP 1.5 (bedah bangunan kota).
/// Metode ukur SAMA FotoPatch15: setup visual sama persis,
/// zoom-out penuh target 0,-10 zoom 1180 pitch 56, hitung
/// renderer aktif + drawCallEst (sharedMaterials) + tris.
/// Tambahan audit: breakdown per root, M2Combine per
/// material, shadow caster, submesh slot, prefab Sketchfab
/// per model, border, rambu. Scene tidak disimpan.
/// -p15bMode sebelum : ukur + audit + closeup rambu /tmp.
/// -p15bMode sesudah : ukur + audit + 2 foto 1920x1080 +
///   QA /tmp (kota dekat, rambu, border).
public static class FotoPatch15b
{
    const int W = 1920, H = 1080;
    static UnityEngine.Camera _cam;
    static MobileIsometricCamera _iso;
    static RenderTexture _rt;
    static string _outDir;
    static int _red;
    static ContinuousMapMexico _kontinu;
    static Prompt12VisualFinal _p12;
    static MasterOverhaulVisual _master;

    public static void Run()
    {
        string mode = "sesudah";
        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == "-p15bMode") mode = args[i + 1];

        Application.logMessageReceived += (cond, stack, type) =>
        { if (type == LogType.Error || type == LogType.Exception)
          { _red++; Debug.Log("P15B_RED " + cond); } };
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
        _rt = new RenderTexture(W, H, 24,
            RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        _cam.targetTexture = _rt;
        _cam.aspect = (float)W / H;

        // Urutan setup sama persis FotoPatch15/FotoMaster2.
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
        PrefabAudit();
        BorderSignAudit();

        if (mode == "sesudah")
        {
            _kontinu.StageTrafficForPhoto(
                new Vector3(20f, 0f, 140f));
            Shoot(new Vector3(0f, 0f, -20f), 0f, 1400f, 72f,
                  _outDir + "/patch15b-foto1-topdown.png");
            Shoot(new Vector3(28f, 0f, 118f), 0f, 85f, 46f,
                  _outDir + "/patch15b-foto2-gameplay.png");
            // QA ekstra internal (tidak dikirim).
            Shoot(new Vector3(0f, 0f, 0f), 0f, 210f, 50f,
                  "/tmp/patch15b-qa-kota.png");
            ShootSign("/tmp/patch15b-qa-rambu.png");
        }
        else
        {
            ShootSign("/tmp/patch15b-qa-rambu-sebelum.png");
            Shoot(new Vector3(0f, 0f, 0f), 0f, 210f, 50f,
                  "/tmp/patch15b-qa-kota-sebelum.png");
        }
        _cam.targetTexture = null;
        Debug.Log("FOTO_PATCH15B_OK mode=" + mode +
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
        var mats = new HashSet<int>();
        var byRoot = new Dictionary<string, int>();
        var byRootTris = new Dictionary<string, long>();
        var m2Mat = new Dictionary<string, long>();
        var m2MatRend = new Dictionary<string, int>();
        int m2Rend = 0; long m2Tris = 0;
        int shadowOn = 0; long shadowTris = 0;
        int slots = 0, multiSlot = 0, maxSlot = 0;
        int textRend = 0;
        var byPrefix = new Dictionary<string, int>();
        var byPrefixDraw = new Dictionary<string, int>();
        foreach (var r in Object.FindObjectsByType<Renderer>(
                     FindObjectsSortMode.None))
        {
            if (!r.enabled || !r.gameObject.activeInHierarchy)
                continue;
            renderers++;
            int sm = Mathf.Max(1, r.sharedMaterials.Length);
            drawEst += sm;
            slots += r.sharedMaterials.Length;
            if (r.sharedMaterials.Length > 1) multiSlot++;
            maxSlot = Mathf.Max(maxSlot,
                r.sharedMaterials.Length);
            long t = TrisOf(r);
            tris += t;
            if (r.shadowCastingMode != ShadowCastingMode.Off)
            { shadowOn++; shadowTris += t; }
            if (r.GetComponent<TextMesh>() != null) textRend++;
            foreach (var m in r.sharedMaterials)
            {
                if (m == null || m.shader == null ||
                    m.shader.name.Contains("Error")) pink++;
                else mats.Add(m.GetInstanceID());
            }
            Transform top = r.transform;
            bool inM2 = false;
            for (Transform x = r.transform; x != null;
                 x = x.parent)
            {
                if (x.name == "MasterOverhaulM2") inM2 = true;
                top = x;
            }
            byRoot.TryGetValue(top.name, out int c);
            byRoot[top.name] = c + 1;
            byRootTris.TryGetValue(top.name, out long tc);
            byRootTris[top.name] = tc + t;
            if (!inM2)
            {
                string nm = r.gameObject.name;
                int cut = nm.Length;
                for (int k = 0; k < nm.Length; k++)
                    if (char.IsDigit(nm[k]) || nm[k] == '(')
                    { cut = k; break; }
                string pre = nm.Substring(0, cut)
                    .TrimEnd('_', ' ', '-');
                if (pre.Length == 0) pre = nm;
                byPrefix.TryGetValue(pre, out int pc);
                byPrefix[pre] = pc + 1;
                byPrefixDraw.TryGetValue(pre, out int pd);
                byPrefixDraw[pre] = pd + sm;
            }
            if (inM2)
            {
                m2Rend++; m2Tris += t;
                string mn = r.sharedMaterial != null
                    ? r.sharedMaterial.name : "(null)";
                m2Mat.TryGetValue(mn, out long mt);
                m2Mat[mn] = mt + t;
                m2MatRend.TryGetValue(mn, out int mc);
                m2MatRend[mn] = mc + 1;
            }
        }
        int goTotal = 0, goAktif = 0;
        foreach (var t in Object.FindObjectsByType<Transform>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            goTotal++;
            if (t.gameObject.activeInHierarchy) goAktif++;
        }
        var sorted = new List<KeyValuePair<string, int>>(byRoot);
        sorted.Sort((a, b) => b.Value.CompareTo(a.Value));
        for (int i = 0; i < Mathf.Min(22, sorted.Count); i++)
            Debug.Log("P15B_ROOT " + sorted[i].Key +
                      " rend=" + sorted[i].Value +
                      " tris=" + byRootTris[sorted[i].Key]);
        var sortedT =
            new List<KeyValuePair<string, long>>(byRootTris);
        sortedT.Sort((a, b) => b.Value.CompareTo(a.Value));
        for (int i = 0; i < Mathf.Min(14, sortedT.Count); i++)
            Debug.Log("P15B_ROOT_TRIS " + sortedT[i].Key +
                      " tris=" + sortedT[i].Value +
                      " rend=" + byRoot[sortedT[i].Key]);
        var sortedM =
            new List<KeyValuePair<string, long>>(m2Mat);
        sortedM.Sort((a, b) => b.Value.CompareTo(a.Value));
        for (int i = 0; i < Mathf.Min(30, sortedM.Count); i++)
            Debug.Log("P15B_M2MAT " + sortedM[i].Key +
                      " tris=" + sortedM[i].Value +
                      " rend=" + m2MatRend[sortedM[i].Key]);
        var sortedP =
            new List<KeyValuePair<string, int>>(byPrefix);
        sortedP.Sort((a, b) => b.Value.CompareTo(a.Value));
        for (int i = 0; i < Mathf.Min(28, sortedP.Count); i++)
            Debug.Log("P15B_PREFIX " + sortedP[i].Key +
                      " rend=" + sortedP[i].Value +
                      " draw=" + byPrefixDraw[sortedP[i].Key]);
        Debug.Log("P15B_BUKTI_" + label +
                  " gameObjects=" + goTotal +
                  " gameObjectsAktif=" + goAktif +
                  " renderersAktif=" + renderers +
                  " drawCallEst=" + drawEst +
                  " trisAktif=" + tris +
                  " materialUnik=" + mats.Count +
                  " pink=" + pink +
                  " m2Renderers=" + m2Rend +
                  " m2Tris=" + m2Tris +
                  " m2MaterialUnik=" + m2Mat.Count +
                  " shadowOn=" + shadowOn +
                  " shadowTris=" + shadowTris +
                  " materialSlots=" + slots +
                  " multiSlotRenderers=" + multiSlot +
                  " maxSlots=" + maxSlot +
                  " textRenderers=" + textRend);
    }

    /// Audit tiap prefab Sketchfab: renderer, slot material,
    /// material unik, tris (tanpa slab removal Spawn).
    static void PrefabAudit()
    {
        string[] keys =
        {
            "police_station", "fire_station", "bank",
            "town_hall", "market", "warehouse_rival",
            "watchtower", "container", "hangar", "rock",
            "props_pack", "apartment_midrise", "brick_house",
            "lowpoly_midrise_a", "lowpoly_midrise_b",
            "san_vicente", "industrial", "house_oil",
            "italian", "colonial", "mexican_house_b",
            "venezuelan", "cactus_pack", "veh_police",
            "veh_fire", "veh_pickup",
        };
        var stage = new GameObject("P15BPrefabAudit");
        stage.transform.position = new Vector3(0f, -800f, 0f);
        foreach (var key in keys)
        {
            var prefab = Resources.Load<GameObject>(
                "Sketchfab/" + key);
            if (prefab == null)
            {
                Debug.Log("P15B_PREFAB " + key + " HILANG");
                continue;
            }
            var go = Object.Instantiate(prefab, stage.transform);
            int rend = 0, slot = 0, maxSlot = 0;
            long tris = 0;
            var mats = new HashSet<int>();
            var tex = new HashSet<int>();
            int maxTex = 0, readable = 0, withTex = 0;
            foreach (var r in
                     go.GetComponentsInChildren<Renderer>(true))
            {
                rend++;
                slot += r.sharedMaterials.Length;
                maxSlot = Mathf.Max(maxSlot,
                    r.sharedMaterials.Length);
                tris += TrisOf(r);
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    mats.Add(m.GetInstanceID());
                    if (m.mainTexture != null)
                    {
                        withTex++;
                        if (m.mainTexture.isReadable) readable++;
                        tex.Add(m.mainTexture.GetInstanceID());
                        maxTex = Mathf.Max(maxTex,
                            Mathf.Max(m.mainTexture.width,
                                      m.mainTexture.height));
                    }
                }
            }
            Debug.Log("P15B_PREFAB " + key +
                      " rend=" + rend + " slots=" + slot +
                      " maxSlot=" + maxSlot +
                      " matUnik=" + mats.Count +
                      " texUnik=" + tex.Count +
                      " maxTex=" + maxTex +
                      " texReadable=" + readable + "/" + withTex +
                      " tris=" + tris);
            Object.DestroyImmediate(go);
        }
        Object.DestroyImmediate(stage);
    }

    static void BorderSignAudit()
    {
        int pita = 0, organik = 0, ribbon = 0;
        string pitaInfo = "", organikInfo = "";
        foreach (var r in Object.FindObjectsByType<Renderer>(
                     FindObjectsSortMode.None))
        {
            if (!r.gameObject.activeInHierarchy) continue;
            var m = r.sharedMaterial;
            string info = m == null ? "null"
                : m.name + " alpha=" +
                  (m.HasProperty("_BaseColor")
                      ? m.GetColor("_BaseColor").a.ToString("0.00")
                      : "?") +
                  " emission=" +
                  (m.IsKeywordEnabled("_EMISSION") ? "ON" : "off") +
                  " enabled=" + r.enabled;
            if (r.name.StartsWith("PitaBatasP12"))
            { pita++; pitaInfo = info; }
            else if (r.name.StartsWith("BatasOrganik_"))
            { organik++; organikInfo = info; }
            else if (r.name.StartsWith("RibbonBatas"))
                ribbon++;
        }
        Debug.Log("P15B_BORDER pitaP12=" + pita + " [" +
                  pitaInfo + "] organik=" + organik + " [" +
                  organikInfo + "] ribbon=" + ribbon);
        foreach (var t in Object.FindObjectsByType<Transform>(
                     FindObjectsSortMode.None))
        {
            if (!t.name.StartsWith("RambuJalan_")) continue;
            var tm = t.GetComponentInChildren<TextMesh>();
            Debug.Log("P15B_RAMBU " + t.name +
                      " pos=" + t.position +
                      " yaw=" + t.eulerAngles.y.ToString("0") +
                      (tm != null
                          ? " teksLocalPos=" +
                            tm.transform.localPosition +
                            " teksLocalYaw=" +
                            tm.transform.localEulerAngles.y
                                .ToString("0") +
                            " teksWorldFwd=" +
                            tm.transform.forward
                          : " teksHilang"));
        }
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

    /// Closeup rambu MEXICO 15 (16,150) dari sisi jalan
    /// (barat-daya, arah pandang gameplay selatan).
    static void ShootSign(string path)
    {
        var sign = GameObject.Find("RambuJalan_MEXICO 15");
        if (sign == null)
        {
            Debug.Log("P15B_RAMBU_FOTO tidak ditemukan");
            return;
        }
        Vector3 p = sign.transform.position;
        // Kamera manual: lepas iso, posisikan SW rambu
        // menatap papan, lalu kembalikan lewat Shoot berikut.
        _cam.transform.position =
            p + new Vector3(-13f, 7.5f, -13f);
        _cam.transform.LookAt(p + new Vector3(0f, 5.4f, 0f));
        _cam.orthographic = false;
        _cam.fieldOfView = 40f;
        _cam.Render();
        SavePng(path);
        Debug.Log("P15B_RAMBU_FOTO " + path + " pos=" + p);
    }

    static void SavePng(string path)
    {
        RenderTexture.active = _rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = null;
        Debug.Log("P15B_SAVED " + path);
    }
}
