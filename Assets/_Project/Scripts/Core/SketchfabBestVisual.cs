using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GameTycoon.Core
{
    /// Model Sketchfab CC-BY terdetail (tekstur maks 1K):
    /// Cactus Pack YadroGames, Low poly cactus alex-toma,
    /// Venezuelan architecture DanielMoreno, Casas de Pueblo
    /// Espanol Ramon D. Carretero, Colonial House luahart.
    /// Menggantikan cluster rumah kota Prompt12 + saguaro
    /// primitif BiomeMexico. Visual-only, scene tidak
    /// disimpan ulang, gameplay/NavMesh utuh.
    /// QA foto: Casas/Colonial di sudut NE kosong (tidak
    /// menimpa plaza/gereja kota), slab bawaan model
    /// dihancurkan renderer-nya (PropCulling menghidupkan
    /// lagi renderer yang hanya di-disable), pasar primitif
    /// Tahap29 diganti prop bertekstur HD.
    public class SketchfabBestVisual : MonoBehaviour
    {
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

        static readonly Dictionary<string, Material> s_mutedMats =
            new Dictionary<string, Material>();

        bool _applied;
        static bool s_applied;
        float _delay = 0.6f;
        float _pasarRetry = 2.5f;
        Transform _cull;
        public int Placed { get; private set; }

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded += (s, m) => TryCreate(s);
            TryCreate(SceneManager.GetActiveScene());
        }

        static void TryCreate(Scene scene)
        {
            if (scene.name != "Main") return;
            if (FindFirstObjectByType<SketchfabBestVisual>() != null)
                return;
            new GameObject("SketchfabBestBootstrap")
                .AddComponent<SketchfabBestVisual>();
        }

        void Update()
        {
            if (!_applied)
            {
                _delay -= Time.unscaledDeltaTime;
                if (_delay <= 0f) Apply();
                return;
            }
            if (_pasarRetry > 0f)
            {
                _pasarRetry -= Time.unscaledDeltaTime;
                if (_pasarRetry <= 0f) CleanPasar();
            }
        }

        GameObject Spawn(Transform root, string res, string name,
                         float x, float z, float yaw, float scale)
        {
            var prefab = Resources.Load<GameObject>(
                "Sketchfab/" + res);
            if (prefab == null) return null;
            var go = Instantiate(prefab, root);
            go.name = name;
            go.transform.position = new Vector3(
                x, Prompt12VisualFinal.Height12(x, z), z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            foreach (var c in
                     go.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }
            MuteRoofColors(go, res);
            Placed++;
            return go;
        }

        /// <summary>Patch14: redam atap. Nama material/objek
        /// mengandung roof/atap/genteng/tile/telha/terra/teja
        /// -> clone cache _BaseColor (0.68,0.61,0.57,1),
        /// _Smoothness 0.12. Prefab italian/house_oil tanpa
        /// nama atap khusus -> tint lembut (0.84,0.81,0.78),
        /// _Smoothness 0.14. Sisanya: redam oranye jenuh lama.</summary>
        static void MuteRoofColors(GameObject go, string res = "")
        {
            if (go == null) return;
            bool softTint = res == "italian" || res == "house_oil";
            string[] roofWords = { "roof", "atap", "genteng",
                "tile", "telha", "terra", "teja" };
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !m.HasProperty("_BaseColor")) continue;
                    string mn = m.name.ToLowerInvariant();
                    string on = r.gameObject.name.ToLowerInvariant();
                    bool isRoof = false;
                    foreach (var w in roofWords)
                        if (mn.Contains(w) || on.Contains(w))
                            isRoof = true;
                    Color bc = m.GetColor("_BaseColor");
                    string key; Color target; float smooth;
                    if (isRoof)
                    {
                        key = "P14Roof_" + m.name;
                        target = new Color(0.68f, 0.61f, 0.57f, 1f);
                        smooth = 0.12f;
                    }
                    else if (softTint)
                    {
                        key = "P14Soft_" + m.name;
                        target = new Color(0.84f, 0.81f, 0.78f, bc.a);
                        smooth = 0.14f;
                    }
                    else
                    {
                        float mx = Mathf.Max(bc.r,
                            Mathf.Max(bc.g, bc.b));
                        float mn2 = Mathf.Min(bc.r,
                            Mathf.Min(bc.g, bc.b));
                        bool bright = mx - mn2 > 0.28f &&
                            bc.r > 0.55f && bc.g < 0.65f &&
                            bc.b < 0.45f;
                        if (!bright) continue;
                        key = "SFMuted_" + m.name;
                        float grey = (bc.r + bc.g + bc.b) / 3f;
                        target = Color.Lerp(bc, new Color(grey,
                            grey, grey, bc.a), 0.42f) * 0.84f;
                        target.a = bc.a;
                        smooth = 0.14f;
                    }
                    if (!s_mutedMats.TryGetValue(key, out var clone)
                        || clone == null)
                    {
                        clone = new Material(m) { name = key };
                        clone.SetColor("_BaseColor", target);
                        if (clone.HasProperty("_Smoothness"))
                            clone.SetFloat("_Smoothness", smooth);
                        clone.enableInstancing = true;
                        s_mutedMats[key] = clone;
                    }
                    mats[i] = clone;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        // Hancurkan renderer (bukan enabled=false: PropCulling
        // Refresh menghidupkan lagi renderer dalam radius).
        static void KillRenderer(Renderer r)
        {
            if (r == null) return;
            if (Application.isPlaying) Destroy(r);
            else DestroyImmediate(r);
        }

        static Material HdMat(string name) =>
            Resources.Load<Material>("HD/" + name);

        GameObject Prim(PrimitiveType type, string name,
                        Vector3 pos, float yaw, Vector3 scale,
                        Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(_cull, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            if (mat != null)
                go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        /// Pasar primitif Tahap29 (kotak cokelat polos, kios
        /// atap merah polos, spanduk polos) diganti prop
        /// bertekstur: kios di-retexture adobe/genteng/kayu,
        /// peti+spanduk dihapus, ditambah bangku/peti kecil/
        /// tong bertekstur di sekitar air mancur plaza.
        void CleanPasar()
        {
            var adobe = HdMat("Mat_Adobe");
            var genteng = HdMat("Mat_Genteng");
            var kayu = HdMat("Mat_Kayu");
            var kayuGelap = HdMat("Mat_KayuGelap");
            var beton = HdMat("Mat_Beton");
            int cleaned = 0;
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (t == null ||
                    !t.name.StartsWith("PasarKota_")) continue;
                cleaned++;
                foreach (Transform child in t)
                {
                    if (child.name.StartsWith("KiosPasar"))
                    {
                        foreach (var r in child
                            .GetComponentsInChildren<Renderer>(true))
                        {
                            // badan kios -> adobe, atap miring
                            // -> genteng, tiang -> kayu gelap
                            if (r.gameObject.name == "Cylinder")
                                r.sharedMaterial = kayuGelap;
                            else if (r.bounds.center.y -
                                     t.position.y > 3.8f)
                                r.sharedMaterial = genteng;
                            else
                                r.sharedMaterial = adobe;
                        }
                    }
                    else if (child.name == "PetiBarangLegal" ||
                             child.name == "SpandukPasarKota")
                    {
                        // renderer dihancurkan: RefreshVisual
                        // kota tidak bisa mewarnai ulang polos
                        KillRenderer(
                            child.GetComponent<Renderer>());
                    }
                    else if (child.name == "Cylinder")
                    {
                        // tiang spanduk tanpa spanduk
                        child.gameObject.SetActive(false);
                    }
                }
                if (_cull == null) continue;
                // Bangku + peti kecil + tong bertekstur,
                // sekali saja per plaza.
                string tag = "SFPlaza_" + t.name;
                bool exists = false;
                foreach (Transform c in _cull)
                    if (c.name == tag) { exists = true; break; }
                if (exists) continue;
                var plaza = new GameObject(tag);
                plaza.transform.SetParent(_cull, false);
                var p = t.position;
                float gy = Prompt12VisualFinal.Height12(p.x, p.z);
                for (int i = 0; i < 4; i++)
                {
                    float a = i * 90f + 45f;
                    float rad = a * Mathf.Deg2Rad;
                    float bx = p.x + Mathf.Sin(rad) * 9.5f;
                    float bz = p.z + Mathf.Cos(rad) * 9.5f;
                    float by = Prompt12VisualFinal.Height12(bx, bz);
                    var bench = Prim(PrimitiveType.Cube,
                        "BangkuPlaza", new Vector3(bx, by + 0.55f, bz),
                        a, new Vector3(3.2f, 0.28f, 1.1f), kayu);
                    bench.transform.SetParent(plaza.transform, true);
                    foreach (float s in new[] { -1.3f, 1.3f })
                    {
                        float lx = bx + Mathf.Cos(rad) * s;
                        float lz = bz - Mathf.Sin(rad) * s;
                        var leg = Prim(PrimitiveType.Cube,
                            "KakiBangku",
                            new Vector3(lx, by + 0.25f, lz), a,
                            new Vector3(0.35f, 0.5f, 0.9f), beton);
                        leg.transform.SetParent(
                            plaza.transform, true);
                    }
                }
                // Peti kecil bertumpuk + tong kayu di tepi plaza
                var crate1 = Prim(PrimitiveType.Cube, "PetiKecil",
                    new Vector3(p.x + 7f, gy + 0.8f, p.z - 7f),
                    18f, new Vector3(1.7f, 1.6f, 1.7f), kayu);
                crate1.transform.SetParent(plaza.transform, true);
                var crate2 = Prim(PrimitiveType.Cube, "PetiKecil2",
                    new Vector3(p.x + 8.9f, gy + 0.65f, p.z - 6.2f),
                    -12f, new Vector3(1.35f, 1.3f, 1.35f),
                    kayuGelap);
                crate2.transform.SetParent(plaza.transform, true);
                var crate3 = Prim(PrimitiveType.Cube, "PetiKecil3",
                    new Vector3(p.x + 7.4f, gy + 2.15f, p.z - 6.8f),
                    32f, new Vector3(1.15f, 1.1f, 1.15f), kayu);
                crate3.transform.SetParent(plaza.transform, true);
                foreach (float dx in new[] { -7.5f, -9.1f })
                {
                    var barrel = Prim(PrimitiveType.Cylinder,
                        "TongKayu",
                        new Vector3(p.x + dx, gy + 0.85f, p.z - 6.5f),
                        0f, new Vector3(1.15f, 0.85f, 1.15f),
                        kayuGelap);
                    barrel.transform.SetParent(
                        plaza.transform, true);
                }
            }
            if (cleaned > 0)
                Debug.Log("SF_PASAR cleaned=" + cleaned);
        }


        // QA rumah detail: kaca industrial opak gelap
        // kebiruan doff (tidak tembus pandang/bolong),
        // atap slab abu polos -> beton bertekstur.
        void FixIndustrial(GameObject go)
        {
            if (go == null) return;
            var beton = HdMat("Mat_Beton");
            float topY = go.transform.position.y + 13f;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                bool roof = r.bounds.size.y < 2.2f &&
                    r.bounds.size.x * r.bounds.size.z > 180f &&
                    r.bounds.center.y > topY;
                if (roof && beton != null)
                { r.sharedMaterial = beton; continue; }
                var mats = r.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null) continue;
                    string n = mat.name.ToLowerInvariant();
                    bool glass = n.Contains("glass") ||
                        n.Contains("window") || n.Contains("kaca") ||
                        mat.renderQueue >= 3000 ||
                        (mat.HasProperty("_Surface") &&
                         mat.GetFloat("_Surface") > 0.5f) ||
                        (mat.HasProperty("_BaseColor") &&
                         mat.GetColor("_BaseColor").a < 0.98f);
                    if (!glass) continue;
                    var clone = new Material(mat);
                    clone.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    clone.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    if (clone.HasProperty("_Surface"))
                        clone.SetFloat("_Surface", 0f);
                    if (clone.HasProperty("_Blend")) clone.SetFloat("_Blend", 0f);
                    if (clone.HasProperty("_ZWrite")) clone.SetFloat("_ZWrite", 1f);
                    if (clone.HasProperty("_BaseColor"))
                        clone.SetColor("_BaseColor",
                            new Color(0.10f, 0.16f, 0.22f, 1f));
                    if (clone.HasProperty("_Smoothness"))
                        clone.SetFloat("_Smoothness", 0.28f);
                    clone.renderQueue = 2000;
                    mats[m] = clone;
                }
                r.sharedMaterials = mats;
            }
        }

        // Plaza/halaman tanah menyatu di bawah cluster agar
        // bangunan tidak tersebar di rumput kosong dan alas
        // bawaan model tidak terbaca potongan terrain.
        void Plaza(float cx, float cz, float w, float d, string name)
        {
            // Patch14: matH & matV terpisah, mainTextureScale
            // sesuai ukuran jalur masing-masing (tidak melar).
            Material MakePlazaMat(string matName, float sx, float sz)
            {
                var mat = new Material(Shader.Find(
                    "Universal Render Pipeline/Lit"))
                    { name = matName };
                var dirtTex = Resources.Load<Material>(
                    "Prompt12/Mat_P12_DirtRoad");
                if (dirtTex != null && dirtTex.HasProperty("_BaseMap")
                    && dirtTex.GetTexture("_BaseMap") != null)
                {
                    mat.SetTexture("_BaseMap",
                        dirtTex.GetTexture("_BaseMap"));
                    mat.mainTextureScale = new Vector2(sx, sz);
                }
                mat.SetColor("_BaseColor",
                    new Color(0.68f, 0.62f, 0.52f, 1f));
                mat.SetFloat("_Smoothness", 0.08f);
                mat.enableInstancing = true;
                return mat;
            }
            var matH = MakePlazaMat("Mat_SFPlazaDirtH",
                w / 14f, 10.5f / 14f);
            var matV = MakePlazaMat("Mat_SFPlazaDirtV",
                10.5f / 14f, d / 14f);
            float y = Prompt12VisualFinal.Height12(cx, cz);
            Prim(PrimitiveType.Cube, name,
                new Vector3(cx, y + 0.02f, cz), 0f,
                new Vector3(w, 0.05f, 10.5f), matH);
            Prim(PrimitiveType.Cube, name + "_Silang",
                new Vector3(cx, y + 0.04f, cz), 0f,
                new Vector3(10.5f, 0.05f, d), matV);
        }

        // Singkirkan pohon individu yang overlap bangunan
        // detail (merged forest tidak disentuh).
        void ClearTrees(float cx, float cz, float radius)
        {
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (t == null || !t.gameObject.activeSelf) continue;
                string n = t.name;
                if (!(n.StartsWith("Pohon") || n.StartsWith("Palem") ||
                      n.StartsWith("Pinus") || n == "ModelHD_Palm"))
                    continue;
                var p = t.position;
                if (Mathf.Abs(p.x - cx) < radius &&
                    Mathf.Abs(p.z - cz) < radius)
                    t.gameObject.SetActive(false);
            }
        }


        /// <summary>Patch14: kaktus skip bila <22 dari jalan
        /// raya NS/EW atau sungai berkelok.</summary>
        static bool ClearCactus(float x, float z)
        {
            float dHwy = Mathf.Min(
                Mathf.Abs(x - ContinuousMapMexico.HighwayNsX(z)),
                Mathf.Min(
                    Mathf.Abs(z -
                        ContinuousMapMexico.HighwayEwNorthZ(x)),
                    Mathf.Abs(z -
                        ContinuousMapMexico.HighwayEwSouthZ(x))));
            if (dHwy < 22f) return false;
            float dRiver = Mathf.Min(
                Mathf.Abs(z - Prompt12VisualFinal.RiverZMeander(true, x)),
                Mathf.Abs(z - Prompt12VisualFinal.RiverZMeander(false, x)));
            return dRiver >= 22f;
        }

        public void Apply()
        {
            if (_applied || s_applied) return;
            _applied = true; s_applied = true;
            var root = new GameObject("SketchfabBestProps");
            root.transform.SetParent(transform, false);
            var cull = new GameObject("SFCull");
            cull.transform.SetParent(root.transform, false);
            _cull = cull.transform;
            var rng = new System.Random(777);

            // Sembunyikan rumah cluster lama + saguaro primitif.
            int hidden = 0;
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (t == null) continue;
                if ((t.name.StartsWith("RumahKotaP12_") ||
                     t.name.StartsWith("Saguaro") ||
                     t.name.StartsWith("ModelHD_Rumah")) &&
                    t.gameObject.activeSelf)
                {
                    t.gameObject.SetActive(false);
                    hidden++;
                }
            }

            // Kota region: Casas (kampung Spanyol) + Colonial
            // di sudut NE zona yang kosong, jauh dari plaza/
            // gereja/pasar kota lama di SE (dulu menimpa dan
            // terlihat clutter gelap). Skala Casas dinaikkan
            // agar rumah terbaca, bukan miniatur.
            // Old Mexican Facade ditolak QA: dinding tipis,
            // belakang bolong/tidak terlihat dari kamera.
            string[] detailRot = { "house_oil", "italian",
                "san_vicente", "industrial", "house_oil" };
            for (int i = 0; i < Centers.Length; i++)
            {
                float baseX = Centers[i].x + Halves[i].x - 58f;
                float baseZ = Centers[i].y + Halves[i].y - 58f;
                // Rumah detail 24-67k tris: 1 per region
                // bergilir (culling jarak), Valle Inicial (i=4)
                // etalase kelimanya. Casas 577 tris digeser
                // jauh ke sudut, bukan andalan close-up.
                // QA: cluster kota rapat di atas plaza tanah
                // bersama (bukan tersebar di rumput kosong),
                // Casas mini clutter dihapus dari close-up.
                if (i == 4)
                {
                    Plaza(baseX - 2f, baseZ + 16f, 116f, 84f,
                          "SF_PlazaValle");
                    Spawn(cull.transform, "house_oil",
                          "SF_DetailOil", baseX - 30f, baseZ - 2f,
                          180f, 1f);
                    Spawn(cull.transform, "italian",
                          "SF_DetailItalian", baseX + 26f,
                          baseZ - 2f, 180f, 1f);
                    var ch = Spawn(cull.transform, "san_vicente",
                          "SF_DetailGereja", baseX - 28f,
                          baseZ + 34f, 180f, 1f);
                    if (ch != null) ch.transform.position += Vector3.down * 0.72f;
                    var ind = Spawn(cull.transform, "industrial",
                          "SF_DetailIndustrial", baseX + 18f,
                          baseZ + 34f, 270f, 1f);
                    FixIndustrial(ind);
                    ClearTrees(baseX - 2f, baseZ + 16f, 68f);
                }
                else
                {
                    Plaza(baseX - 16f, baseZ, 92f, 62f,
                          "SF_Plaza_" + i);
                    var det = Spawn(cull.transform,
                          detailRot[i % detailRot.Length],
                          "SF_Detail_" + i, baseX, baseZ,
                          detailRot[i % detailRot.Length] ==
                              "industrial" ? 270f :
                              180f + (i % 3) * 20f, 1f);
                    if (detailRot[i % detailRot.Length] ==
                        "industrial") FixIndustrial(det);
                    if (detailRot[i % detailRot.Length] ==
                        "san_vicente")
                    {
                        if (det != null) det.transform.position += Vector3.down * 0.72f;
                    }
                    ClearTrees(baseX - 16f, baseZ, 54f);
                }
                var col = i == 4 ? null :
                    Spawn(cull.transform, "colonial",
                      "SF_Colonial_" + i,
                      baseX - 40f, baseZ - 6f,
                      180f + (i % 3) * 24f, 1.0f);
                if (col != null)
                    foreach (var r in col
                        .GetComponentsInChildren<Renderer>(true))
                        if (r.gameObject.name.Contains("chao") ||
                            (r.sharedMaterial != null &&
                             r.sharedMaterial.name.Contains("chao")) ||
                            (r.bounds.size.x *
                                 r.bounds.size.z > 70f &&
                             r.bounds.size.y < 0.6f))
                            KillRenderer(r);
                // Cluster kaktus terjamin dekat rumah agar
                // detail terbaca dari kamera isometrik.
                if (i == 0 || i == 1 || i == 2 || i == 6)
                {
                    if (ClearCactus(baseX - 52f, baseZ + 34f))
                        Spawn(cull.transform, "cactus_pack",
                              "SF_KaktusRumah_" + i + "_a",
                              baseX - 52f, baseZ + 34f, 40f, 1.15f);
                    if (ClearCactus(baseX + 48f, baseZ - 22f))
                        Spawn(cull.transform, "cactus_pack",
                              "SF_KaktusRumah_" + i + "_b",
                              baseX + 48f, baseZ - 22f, 160f, 1.0f);
                }
                if (i % 2 == 0)
                {
                    var ven = Spawn(cull.transform, "venezuelan",
                          "SF_Venezuelan_" + i,
                          Centers[i].x - Halves[i].x + 34f,
                          Centers[i].y - Halves[i].y + 40f,
                          0f, 0.9f);
                    // Slab tanah/aspal bawaan model dihancurkan
                    // renderer-nya (kotak hitam burik di foto QA,
                    // culling menghidupkan enabled=false).
                    if (ven != null)
                        foreach (var r in ven
                            .GetComponentsInChildren<Renderer>(true))
                            if (r.gameObject.name.StartsWith("acera") ||
                                r.gameObject.name.StartsWith("asfalto") ||
                                r.gameObject.name.StartsWith("limites"))
                                KillRenderer(r);
                }
            }

            // Kaktus detail: cluster di region gurun utara/
            // Sierra + tepi Costa, jauh dari pusat zona.
            int[] desert = { 0, 1, 2, 6, 3 };
            foreach (int i in desert)
            {
                for (int k = 0; k < 7; k++)
                {
                    float x = Centers[i].x +
                        (float)(rng.NextDouble() * 2 - 1) *
                        (Halves[i].x - 26f);
                    float z = Centers[i].y +
                        (float)(rng.NextDouble() * 2 - 1) *
                        (Halves[i].y - 26f);
                    if (Mathf.Abs(x - Centers[i].x) < 55f &&
                        Mathf.Abs(z - Centers[i].y) < 55f)
                        continue;
                    if (!ClearCactus(x, z)) continue;
                    // Low poly cactus pack alex-toma ditolak:
                    // warna neon polos tanpa tekstur (burik
                    // di foto QA), hanya Cactus Pack detail.
                    Spawn(cull.transform, "cactus_pack",
                          "SF_Kaktus_" + i + "_" + k, x, z,
                          (float)rng.NextDouble() * 360f,
                          0.8f + (float)rng.NextDouble() * 0.35f);
                }
            }

            // Kendaraan detail parkir di dekat kampung Casas
            // NE (visual-only).
            string[] vehs = { "veh_pickup", "veh_suv",
                "veh_police", "veh_fire", "veh_truck" };
            for (int i = 0; i < Centers.Length; i++)
            {
                float bx = Centers[i].x + Halves[i].x - 58f;
                float bz = Centers[i].y + Halves[i].y - 58f;
                Spawn(cull.transform, vehs[i % vehs.Length],
                      "SF_Kendaraan_" + i,
                      bx - 30f, bz - 34f, 35f + i * 27f, 1f);
                Spawn(cull.transform, vehs[(i + 2) % vehs.Length],
                      "SF_KendaraanB_" + i,
                      bx + 2f, bz - 36f, -55f + i * 31f, 1f);
            }

            CleanPasar();
            var culling = FindFirstObjectByType<PropCullingManager>();
            if (culling != null) culling.RegisterRoot(cull.transform);
            Debug.Log("SKETCHFAB_BEST placed=" + Placed +
                      " hiddenOld=" + hidden);
        }
    }
}
