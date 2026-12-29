using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>
    /// Prompt12 final visual ala Cartel Tycoon PC (runtime,
    /// scene TIDAK disimpan ulang, gameplay/NavMesh/grid utuh):
    /// terrain kontur halus + splat PBR CC0 6 layer
    /// (grass/dirt/beach/desert/gravel/cliff, noise blend,
    /// tanpa kotak belang), sungai berkelok spline Catmull-Rom
    /// + shader air URP ringan, jalan raya spline melengkung
    /// aspal abu kusam sejajar jembatan baru (tanpa mesh
    /// tumpuk/z-fighting/jalan nyasar/crosswalk lepas),
    /// hutan daun alpha-cutout CC0 (Island/Jacaranda/Pine
    /// Poly Haven, bukan bola/kapsul) cluster padat
    /// per-chunk terdaftar PropCullingManager, primitif
    /// Aerodromo/pagar cokelat diganti kontainer berusuk +
    /// dinding adobe, material plaster/stucco/terracotta
    /// doff, pita batas region lembut semi-transparan
    /// merah/kuning/hijau + nama region putih datar di
    /// terrain, kota rapat di tiap region, bedengan+pagar
    /// Farm, lighting tropis desaturasi + fog hangat tipis.
    /// Paket Asset Store/Sketchfab tidak bisa diunduh tanpa
    /// login: alternatif CC0 dipakai, daftar manual-import
    /// dicatat di Credits.txt. Catatan jujur: spline di sini
    /// Catmull-Rom sendiri (paket com.unity.splines belum
    /// terpasang di proyek), bukan Unity Splines package.
    /// </summary>
    public class Prompt12VisualFinal : MonoBehaviour
    {
        public static Prompt12VisualFinal Instance { get; private set; }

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
        static readonly string[] RegionNames =
        {
            "FRONTERA OESTE", "PASO FRONTERIZO", "MESA ALTA",
            "COSTA ESMERALDA", "VALLE INICIAL",
            "LLANOS DEL CENTRO", "SIERRA SECA",
            "BAHIA DEL SUR", "RIO DEL SUR", "CANON ROJO",
        };

        // Master2: pusat cluster kota padat + markas rival
        // (sama dengan MasterOverhaulVisual).
        public static readonly Vector2[] CityCenters =
        {
            new Vector2(-325f, 478f), new Vector2(70f, 424f),
            new Vector2(455f, 478f), new Vector2(-375f, 72f),
            new Vector2(-112f, 92f), new Vector2(190f, 78f),
            new Vector2(405f, 84f), new Vector2(-325f, -315f),
            new Vector2(65f, -315f), new Vector2(455f, -315f),
        };
        public static readonly Vector2[] RivalCenters =
        {
            new Vector2(-493f, 496f), new Vector2(-110f, 432f),
            new Vector2(287f, 496f), new Vector2(-490f, 88f),
            Vector2.zero, new Vector2(72f, 96f),
            new Vector2(384f, -96f), new Vector2(-493f, -290f),
            new Vector2(-103f, -290f), new Vector2(287f, -290f),
        };

        bool _applied;
        Transform _root;
        float _timer;
        int _enforceCount;
        readonly Dictionary<string, Material> _mats =
            new Dictionary<string, Material>();
        readonly List<Renderer> _borderR = new List<Renderer>();
        readonly List<Renderer> _tintR = new List<Renderer>();
        string _stateSig = "";
        public int ForestTrees { get; private set; }
        public int HiddenOld { get; private set; }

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
            if (FindFirstObjectByType<Prompt12VisualFinal>() != null)
                return;
            new GameObject("Prompt12Bootstrap")
                .AddComponent<Prompt12VisualFinal>();
        }

        void Awake()
        {
            Instance = this;
            Apply();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            _timer -= Time.unscaledDeltaTime;
            if (_timer <= 0f)
            {
                _timer = 1.0f;
                Enforce();
            }
        }

        // ------------------------------------------------ material
        Material Res(string name)
        {
            if (_mats.TryGetValue(name, out var m)) return m;
            m = Resources.Load<Material>("Prompt12/" + name);
            _mats[name] = m;
            return m;
        }

        Material ColorMat(string name, Color c, float smooth = 0.14f,
                          float metallic = 0f, float alpha = 1f,
                          bool emission = false)
        {
            if (_mats.TryGetValue(name, out var m)) return m;
            m = new Material(Shader.Find(
                "Universal Render Pipeline/Lit")) { name = name };
            var col = c; col.a = alpha;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Cull", 0f);
            if (alpha < 1f)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend",
                    (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            if (emission)
            {
                m.SetColor("_EmissionColor", c * 0.35f);
                m.EnableKeyword("_EMISSION");
            }
            m.enableInstancing = true;
            _mats[name] = m;
            return m;
        }

        Material TintOf(string resName, string name, Color tint)
        {
            if (_mats.TryGetValue(name, out var m)) return m;
            var src = Res(resName);
            if (src == null) return ColorMat(name, tint);
            m = new Material(src) { name = name };
            m.SetColor("_BaseColor", tint);
            m.enableInstancing = true;
            _mats[name] = m;
            return m;
        }

        // --------------------------------------------------- apply
        public void Apply()
        {
            if (_applied) return;
            _applied = true;
            var rootGo = new GameObject("Prompt12Props");
            rootGo.transform.SetParent(transform, false);
            _root = rootGo.transform;

            BuildTerrain();
            BuildRivers(_root);
            BuildHighways(_root);
            BuildRuralRoads(_root);
            BuildBridges(_root);
            BuildForest(_root);
            BuildOasisAndFields(_root);
            BuildBorders(_root);
            BuildRegionNames(_root);
            BuildTownClusters(_root);
            CleanupPrimitives();
            TropicalLighting();
            Enforce();

            var culling = FindFirstObjectByType<PropCullingManager>();
            if (culling != null)
            {
                var cull = _root.Find("P12Cull");
                if (cull != null) culling.RegisterRoot(cull);
            }
            Debug.Log("PROMPT12_APPLY hutanPohon=" + ForestTrees +
                      " lamaDisembunyikan=" + HiddenOld +
                      " terrainSplat6 airShader splineJalanSungai");
        }

        Transform CullRoot()
        {
            var t = _root.Find("P12Cull");
            if (t != null) return t;
            var go = new GameObject("P12Cull");
            go.transform.SetParent(_root, false);
            return go.transform;
        }

        // ---------------------------------------------- tinggi tanah
        static float Smooth(float a, float b, float v)
        {
            float t = Mathf.Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        static float DistOutsideZones(float x, float z)
        {
            float best = float.MaxValue;
            for (int i = 0; i < Centers.Length; i++)
            {
                float dx = Mathf.Max(0f,
                    Mathf.Abs(x - Centers[i].x) - Halves[i].x);
                float dz = Mathf.Max(0f,
                    Mathf.Abs(z - Centers[i].y) - Halves[i].y);
                best = Mathf.Min(best,
                    Mathf.Sqrt(dx * dx + dz * dz));
            }
            return best;
        }

        static bool InsideAnyZone(float x, float z, float margin)
        {
            for (int i = 0; i < Centers.Length; i++)
                if (Mathf.Abs(x - Centers[i].x) <=
                        Halves[i].x + margin &&
                    Mathf.Abs(z - Centers[i].y) <=
                        Halves[i].y + margin)
                    return true;
            return false;
        }

        /// <summary>Patch14: inti yang dilindungi dari pohon.
        /// Hanya elips tengah region (0.56*Halves), plaza kota
        /// NE, landasan Aerodromo Sierra Seca (i=6), koridor
        /// jalan raya >=19, sungai >=20, bangunan pemain >=26.
        /// Di luar itu hutan boleh masuk pinggiran region
        /// (tidak ada lagi tembok pohon lurus di tepi zona).</summary>
        public static bool InsidePlayableCore(float x, float z,
            List<Vector3> buildings = null)
        {
            for (int i = 0; i < Centers.Length; i++)
            {
                // Master2 B: elips inti dipersempit 0.56->0.42
                // (Valle 0.50 agar ruang bangun pemain cukup),
                // lahan kosong polos tidak lagi mendominasi.
                float coreF = i == 4 ? 0.50f : 0.42f;
                float dx = (x - Centers[i].x) /
                           (Halves[i].x * coreF);
                float dz = (z - Centers[i].y) /
                           (Halves[i].y * coreF);
                if (dx * dx + dz * dz <= 1f) return true;
                // Cluster kota padat Master2 bebas pohon liar.
                if (Mathf.Abs(x - CityCenters[i].x) <= 96f &&
                    Mathf.Abs(z - CityCenters[i].y) <= 78f)
                    return true;
                // Markas rival Master2 bebas pohon liar.
                if (i != 4 &&
                    Mathf.Abs(x - RivalCenters[i].x) <= 42f &&
                    Mathf.Abs(z - RivalCenters[i].y) <= 36f)
                    return true;
            }
            // Landasan Aerodromo Sierra Seca (i=6).
            float ax = (x - 450f) / 105f, az = z / 60f;
            if (ax * ax + az * az <= 1f) return true;
            float dHwy = Mathf.Min(
                Mathf.Abs(x - ContinuousMapMexico.HighwayNsX(z)),
                Mathf.Min(
                    Mathf.Abs(z -
                        ContinuousMapMexico.HighwayEwNorthZ(x)),
                    Mathf.Abs(z -
                        ContinuousMapMexico.HighwayEwSouthZ(x))));
            if (dHwy < 19f) return true;
            float dRiver = Mathf.Min(
                Mathf.Abs(z - RiverZMeander(true, x)),
                Mathf.Abs(z - RiverZMeander(false, x)));
            if (dRiver < 20f) return true;
            if (buildings != null)
                foreach (var b in buildings)
                {
                    float dx = b.x - x, dz = b.z - z;
                    if (dx * dx + dz * dz < 26f * 26f)
                        return true;
                }
            return false;
        }

        static float RiverZ(bool north, float x) => north
            ? ContinuousMapMexico.RiverNorthZ(x)
            : ContinuousMapMexico.RiverSouthZ(x);

        public static float RiverZMeander(bool north, float x)
        {
            float baseZ = RiverZ(north, x);
            float hx = ContinuousMapMexico.HighwayNsX(baseZ) +
                       Mathf.Sin(baseZ * 0.011f + 0.6f) * 4.5f;
            // Luruskan perlahan dekat jembatan NS agar jembatan tetap tegak lurus.
            float bridgeFade = Smooth(26f, 95f, Mathf.Abs(x - hx));
            float meander =
                Mathf.Sin(x * 0.016f + (north ? 1.3f : 4.1f)) * 9.5f +
                Mathf.Sin(x * 0.041f + (north ? 0.2f : 2.1f)) * 3.0f;
            return baseZ + meander * bridgeFade;
        }

        /// <summary>Patch15 TAHAP 2: tinggi visual =
        /// ContinuousMapMexico.HeightAt persis (dune/rim/
        /// canyon/sungai/highway/laut/zona bangun 0).
        /// Lapisan ekstra lama (sierra/desert/valley/rim
        /// di atas HeightAt) dihapus agar tidak dobel
        /// hitung dengan dune 22 + rim 35 baru dan semua
        /// prop Prompt12 duduk di mesh terrain yang sama
        /// dengan hutan/kota ContinuousMapMexico.</summary>
        public static float Height12(float x, float z) =>
            ContinuousMapMexico.HeightAt(x, z);

        void BuildTerrain()
        {
            var ground = GameObject.Find("Ground");
            if (ground == null) return;
            var mf = ground.GetComponent<MeshFilter>();
            var mr = ground.GetComponent<MeshRenderer>();
            if (mf == null || mr == null) return;
            // Patch15 TAHAP 2: seg 240 = 241x241 vertex
            // (lama 192 seg = 193x193, di bawah syarat
            // min 200x200), spesifikasi sama dengan
            // ContinuousMapMexico.RebuildTerrainRuntime.
            const int N = 240;
            var verts = new Vector3[(N + 1) * (N + 1)];
            var uvs = new Vector2[verts.Length];
            for (int j = 0; j <= N; j++)
                for (int i = 0; i <= N; i++)
                {
                    float x = -600f + 1200f * i / N;
                    float z = -600f + 1200f * j / N;
                    verts[j * (N + 1) + i] =
                        new Vector3(x, Height12(x, z), z);
                    uvs[j * (N + 1) + i] =
                        new Vector2(i / (float)N, j / (float)N);
                }
            var tris = new int[N * N * 6];
            int t = 0;
            for (int j = 0; j < N; j++)
                for (int i = 0; i < N; i++)
                {
                    int a = j * (N + 1) + i, b = a + 1,
                        c = a + N + 1, d = c + 1;
                    tris[t++] = a; tris[t++] = c; tris[t++] = b;
                    tris[t++] = b; tris[t++] = c; tris[t++] = d;
                }
            var mesh = new Mesh
            {
                name = "TerrainPeta1200_P15T2",
                indexFormat = IndexFormat.UInt32,
            };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
            // Patch15 TAHAP 2: MeshCollider diperbarui ke
            // mesh kontur baru (sebelumnya collider mesh
            // lama tidak sama dengan mesh visual).
            var col = ground.GetComponent<MeshCollider>();
            if (col != null)
            {
                col.sharedMesh = null;
                col.sharedMesh = mesh;
            }
            // Material: blend 4 bioma BiomeMexico
            // (Mat_BiomaMexico, _BumpScale 1,2) dipertahankan
            // bila sudah ter-cat; sebelum itu pakai klon
            // splat P12 dengan _NormalScale 1,2 (aset tidak
            // dimutasi).
            var cur = mr.sharedMaterial;
            if (cur == null || cur.name != "Mat_BiomaMexico")
            {
                var src = Res("Mat_P12_Terrain");
                if (src != null)
                {
                    if (!_mats.TryGetValue(
                            "Mat_P12_Terrain_P15T2", out var mat))
                    {
                        mat = new Material(src)
                        { name = "Mat_P12_Terrain_P15T2" };
                        if (mat.HasProperty("_NormalScale"))
                            mat.SetFloat("_NormalScale", 1.2f);
                        _mats["Mat_P12_Terrain_P15T2"] = mat;
                    }
                    mr.sharedMaterial = mat;
                }
            }
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
            // Apron gurun jauh agar tepi peta menyatu horizon
            // (bukan latar oranye kosong saat zoom out).
            if (_root != null && _root.Find("ApronP12") == null)
            {
                var mb = new MeshBuilder();
                mb.AddDisc(new Vector3(0f, -2.6f, 0f), 2800f, 36);
                MeshGo(_root, "ApronP12", mb,
                    ColorMat("Mat_P12_Apron",
                        new Color(0.58f, 0.52f, 0.42f), 0.05f));
            }
            // Laut barat: ada 2 objek bernama LautBarat (terrain
            // + minimap); pilih yang bukan AreaMinimap.
            GameObject sea = null;
            foreach (var st in FindObjectsByType<Transform>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (st.name != "LautBarat") continue;
                string anc = "";
                for (var par = st.parent; par != null;
                     par = par.parent) anc += "|" + par.name;
                if (!anc.Contains("AreaMinimap")) sea = st.gameObject;
            }
            if (sea != null)
            {
                var sr = sea.GetComponent<Renderer>();
                if (!_mats.TryGetValue("Mat_P12_Laut", out var seaMat))
                {
                    var water = Res("Mat_P12_Water");
                    seaMat = new Material(Shader.Find(
                        "Universal Render Pipeline/Lit"))
                        { name = "Mat_P12_Laut" };
                    // Patch14: laut dalam doff, tanpa silau putih.
                    seaMat.SetColor("_BaseColor",
                        new Color(0.02f, 0.18f, 0.27f, 1f));
                    seaMat.SetFloat("_Smoothness", 0.22f);
                    seaMat.SetFloat("_Cull", 0f);
                    if (seaMat.HasProperty("_DeepColor"))
                    {
                        seaMat.SetColor("_DeepColor",
                            new Color(0.01f, 0.17f, 0.24f, 0.97f));
                        seaMat.SetColor("_ShallowColor",
                            new Color(0.02f, 0.24f, 0.32f, 0.97f));
                        seaMat.SetColor("_FoamColor",
                            new Color(0.02f, 0.24f, 0.32f, 0.97f));
                        seaMat.SetFloat("_Smoothness", 0.55f);
                    }
                    _mats["Mat_P12_Laut"] = seaMat;
                }
                if (sr != null) sr.sharedMaterial = seaMat;
                // Master2 D1: SATU bidang laut barat. Duplikat
                // Bld_OceanPeta dimatikan total (seam lurus +
                // tekstur ombak karpet hilang), LautBarat
                // satu-satunya permukaan air.
                var ocean = GameObject.Find("Bld_OceanPeta");
                if (ocean != null) ocean.SetActive(false);
                // Tepi timur -505 menyambung pantai landai
                // (terrain turun ke -4.2 di barat CoastX),
                // permukaan -1.55 tanpa bidang kedua selevel.
                sea.transform.position =
                    new Vector3(-1405f, -1.55f, 0f);
                sea.transform.localScale =
                    new Vector3(180f, 1f, 340f);
            }
        }

        // ------------------------------------------------ spline
        /// <summary>Catmull-Rom spline sampling (pengganti
        /// Unity Splines package yang belum terpasang).</summary>
        static List<Vector3> Spline(List<Vector3> ctrl, int perSeg)
        {
            var pts = new List<Vector3>();
            if (ctrl.Count < 2) return pts;
            for (int i = 0; i < ctrl.Count - 1; i++)
            {
                Vector3 p0 = ctrl[Mathf.Max(0, i - 1)];
                Vector3 p1 = ctrl[i];
                Vector3 p2 = ctrl[i + 1];
                Vector3 p3 = ctrl[Mathf.Min(ctrl.Count - 1, i + 2)];
                for (int k = 0; k < perSeg; k++)
                {
                    float u = k / (float)perSeg;
                    float u2 = u * u, u3 = u2 * u;
                    pts.Add(0.5f * ((2f * p1) +
                        (-p0 + p2) * u +
                        (2f * p0 - 5f * p1 + 4f * p2 - p3) * u2 +
                        (-p0 + 3f * p1 - 3f * p2 + p3) * u3));
                }
            }
            pts.Add(ctrl[ctrl.Count - 1]);
            return pts;
        }

        static List<Vector3> OffsetPts(List<Vector3> pts, float off)
        {
            var outPts = new List<Vector3>(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 a = pts[Mathf.Max(0, i - 1)];
                Vector3 b = pts[Mathf.Min(pts.Count - 1, i + 1)];
                Vector3 dir = b - a; dir.y = 0f;
                if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
                dir.Normalize();
                Vector3 perp = new Vector3(dir.z, 0f, -dir.x);
                outPts.Add(pts[i] + perp * off);
            }
            return outPts;
        }

        GameObject MeshGo(Transform parent, string name,
                          MeshBuilder mb, Material mat,
                          bool castShadow = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh =
                mb.ToMesh(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadow
                ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }

        void Ribbon(Transform parent, string name,
                    List<Vector3> pts, float width, Material mat,
                    float yLift, bool followTerrain = false,
                    float uvAlong = 0.08f)
        {
            var mb = new MeshBuilder();
            mb.AddRibbon(pts, width, yLift, followTerrain, uvAlong);
            MeshGo(parent, name, mb, mat);
        }

        // ------------------------------------------------ sungai
        void BuildRivers(Transform root)
        {
            var holder = new GameObject("SungaiSplineP12");
            holder.transform.SetParent(root, false);
            var water = Res("Mat_P12_Water");
            if (water != null)
            {
                water = new Material(water) { name = "Mat_P12_Water_Runtime" };
                if (water.HasProperty("_DeepColor"))
                    water.SetColor("_DeepColor", new Color(0.03f, 0.22f, 0.30f, 0.96f));
                if (water.HasProperty("_ShallowColor"))
                    water.SetColor("_ShallowColor", new Color(0.07f, 0.34f, 0.40f, 0.90f));
                if (water.HasProperty("_FoamColor"))
                    water.SetColor("_FoamColor", new Color(0.28f, 0.50f, 0.54f, 0.35f));
                if (water.HasProperty("_BaseColor"))
                    water.SetColor("_BaseColor", new Color(0.06f, 0.30f, 0.38f, 0.92f));
                if (water.HasProperty("_Smoothness"))
                    water.SetFloat("_Smoothness", 0.52f);
            }
            var bank = TintOf("Mat_P12_BeachSand", "Mat_P12_Bantaran",
                new Color(0.88f, 0.78f, 0.60f));
            var mud = Res("Mat_P12_Dirt");
            foreach (bool north in new[] { true, false })
            {
                var ctrl = new List<Vector3>();
                for (float x = -620f; x <= 620f; x += 46f)
                {
                    float z = RiverZMeander(north, x);
                    ctrl.Add(new Vector3(x, -0.85f, z));
                }
                var pts = Spline(ctrl, 6);
                // Tepian pasir + lumpur mengikuti terrain.
                Ribbon(holder.transform, "BantaranPasirP12",
                    OffsetPts(pts, 14.5f), 5.5f, bank, 0.18f, true);
                Ribbon(holder.transform, "BantaranPasirP12",
                    OffsetPts(pts, -14.5f), 5.5f, bank, 0.18f, true);
                Ribbon(holder.transform, "BantaranLumpurP12",
                    OffsetPts(pts, 11.2f), 3.2f, mud, 0.08f, true);
                Ribbon(holder.transform, "BantaranLumpurP12",
                    OffsetPts(pts, -11.2f), 3.2f, mud, 0.08f, true);
                // Air: lebar bervariasi organik.
                var mb = new MeshBuilder();
                mb.AddRibbonVar(pts,
                    i => 17.5f + Mathf.Sin(i * 0.28f +
                        (north ? 0f : 2f)) * 2.8f, 0f, false, 0.03f);
                MeshGo(holder.transform,
                    north ? "SungaiP12Utara" : "SungaiP12Selatan",
                    mb, water);
            }
            // Anak sungai dari Sierra + lembah menuju sungai
            // utama (celah antar-region, tidak membelah kota).
            Tributary(holder.transform, new[]
            {
                new Vector3(560f, -0.6f, 150f),
                new Vector3(470f, -0.8f, 178f),
                new Vector3(390f, -1.0f, RiverZMeander(true, 390f)),
            }, water, bank);
            Tributary(holder.transform, new[]
            {
                new Vector3(560f, -0.6f, -150f),
                new Vector3(465f, -0.8f, -180f),
                new Vector3(385f, -1.0f, RiverZMeander(false, 385f)),
            }, water, bank);
            Tributary(holder.transform, new[]
            {
                new Vector3(-300f, -0.6f, 150f),
                new Vector3(-292f, -0.8f, 182f),
                new Vector3(-288f, -1.0f, RiverZMeander(true, -288f)),
            }, water, bank);
            // Busa pantai mengikuti garis pantai berkelok.
            var coast = new List<Vector3>();
            for (float z = -600f; z <= 600f; z += 40f)
                coast.Add(new Vector3(
                    BiomeMexico.CoastX(z) - 2f, 0.12f, z));
            Ribbon(holder.transform, "BusaPantaiP12",
                Spline(coast, 4), 4.2f,
                ColorMat("Mat_P12_Busa",
                    new Color(0.93f, 0.97f, 0.95f), 0.2f, 0f, 0.65f),
                0f, true);
        }

        void Tributary(Transform parent, Vector3[] ctrl,
                       Material water, Material bank)
        {
            var pts = Spline(new List<Vector3>(ctrl), 10);
            Ribbon(parent, "BantaranAnakSungai",
                OffsetPts(pts, 5.6f), 3.6f, bank, 0.18f, true);
            Ribbon(parent, "BantaranAnakSungai",
                OffsetPts(pts, -5.6f), 3.6f, bank, 0.18f, true);
            var mb = new MeshBuilder();
            mb.AddRibbonVar(pts, i => 7.5f, 0f);
            MeshGo(parent, "AnakSungaiP12", mb, water);
        }

        // --------------------------------------------- jalan raya
        List<List<Vector3>> HighwaySplines()
        {
            var routes = new List<List<Vector3>>();
            var ns = new List<Vector3>();
            for (float z = -600f; z <= 600f; z += 60f)
            {
                float x = ContinuousMapMexico.HighwayNsX(z) +
                    Mathf.Sin(z * 0.011f + 0.6f) * 4.5f;
                ns.Add(new Vector3(x, 0f, z));
            }
            routes.Add(Spline(ns, 6));
            foreach (bool north in new[] { true, false })
            {
                var ew = new List<Vector3>();
                for (float x = -600f; x <= 600f; x += 60f)
                {
                    float z = (north
                        ? ContinuousMapMexico.HighwayEwNorthZ(x)
                        : ContinuousMapMexico.HighwayEwSouthZ(x)) +
                        Mathf.Sin(x * 0.011f +
                            (north ? 2.2f : 5f)) * 4.5f;
                    ew.Add(new Vector3(x, 0f, z));
                }
                routes.Add(Spline(ew, 6));
            }
            return routes;
        }

        void BuildHighways(Transform root)
        {
            var holder = new GameObject("JalanRayaSplineP12");
            holder.transform.SetParent(root, false);
            var asphalt = Res("Mat_P12_Asphalt");
            var shoulder = TintOf("Mat_P12_DirtRoad",
                "Mat_P12_BahuKrem",
                new Color(0.80f, 0.70f, 0.54f));
            var edge = ColorMat("Mat_P12_GarisTepi",
                new Color(0.90f, 0.88f, 0.80f), 0.22f);
            var dash = ColorMat("Mat_P12_MarkaKuning",
                new Color(0.86f, 0.68f, 0.22f), 0.22f);
            var routes = HighwaySplines();
            for (int r = 0; r < routes.Count; r++)
            {
                var route = routes[r];
                float y = r == 0 ? 0.30f : 0.26f;
                // Bahu kerikil krem di luar aspal.
                Ribbon(holder.transform, "BahuJalanP12",
                    OffsetPts(route, 7.7f), 3.6f, shoulder,
                    y - 0.10f, false, 0.10f);
                Ribbon(holder.transform, "BahuJalanP12",
                    OffsetPts(route, -7.7f), 3.6f, shoulder,
                    y - 0.10f, false, 0.10f);
                // Aspal abu kusam berdebu (satu lapis, tanpa
                // tumpuk mesh lama yang disembunyikan).
                var mb = new MeshBuilder();
                mb.AddRibbon(route, 12f, y, false, 0.085f);
                MeshGo(holder.transform, "AspalSplineP12_" + r,
                    mb, asphalt);
                Ribbon(holder.transform, "GarisTepiP12",
                    OffsetPts(route, 5.35f), 0.42f, edge, y + 0.05f);
                Ribbon(holder.transform, "GarisTepiP12",
                    OffsetPts(route, -5.35f), 0.42f, edge, y + 0.05f);
                // Marka tengah putus-putus (bukan crosswalk).
                var dashMb = new MeshBuilder();
                float acc = 0f;
                for (int i = 1; i < route.Count; i++)
                {
                    acc += Vector3.Distance(route[i - 1], route[i]);
                    if (acc < 26f) continue;
                    acc = 0f;
                    Vector3 dir = route[i] - route[i - 1];
                    dir.y = 0f; dir.Normalize();
                    Vector3 a = route[i] - dir * 4.5f;
                    Vector3 b = route[i] + dir * 4.5f;
                    if (Mathf.Abs(a.z - RiverZ(true, a.x)) < 26f &&
                        Mathf.Abs(a.x) < 45f) continue;
                    if (Mathf.Abs(a.z - RiverZ(false, a.x)) < 26f &&
                        Mathf.Abs(a.x) < 45f) continue;
                    bool nearCross = false;
                    foreach (bool cn in new[] { true, false })
                    {
                        float cz = cn ? ContinuousMapMexico.HighwayEwNorthZ(0f)
                                      : ContinuousMapMexico.HighwayEwSouthZ(0f);
                        float cx = ContinuousMapMexico.HighwayNsX(cz) +
                                   Mathf.Sin(cz * 0.011f + 0.6f) * 4.5f;
                        if (Vector2.Distance(new Vector2(a.x, a.z), new Vector2(cx, cz)) < 18f)
                            nearCross = true;
                    }
                    if (nearCross) continue;
                    dashMb.AddGroundQuad(a, b, 0.45f, y + 0.06f);
                }
                MeshGo(holder.transform, "MarkaTengahP12",
                    dashMb, dash);
            }
            // Pad perempatan NS x EW: satu permukaan aspal
            // menyatu, tidak ada tumpukan z-fighting.
            foreach (bool north in new[] { true, false })
            {
                float z = north
                    ? ContinuousMapMexico.HighwayEwNorthZ(0f)
                    : ContinuousMapMexico.HighwayEwSouthZ(0f);
                float x = ContinuousMapMexico.HighwayNsX(z) +
                          Mathf.Sin(z * 0.011f + 0.6f) * 4.5f;
                var mb = new MeshBuilder();
                mb.AddDisc(new Vector3(x, 0.34f, z), 11.5f, 20);
                MeshGo(holder.transform, "PerempatanP12", mb,
                    asphalt);
            }
        }

        // ---------------------------------------------- jembatan
        /// <summary>Master2 B: jalan tanah/rural berkelok
        /// antar-kota + driveway ke markas rival, pelabuhan,
        /// bandara, ladang, oasis (spline Catmull-Rom,
        /// 1 mesh gabungan material tanah).</summary>
        void BuildRuralRoads(Transform root)
        {
            var holder = new GameObject("JalanRuralM2");
            holder.transform.SetParent(CullRoot(), false);
            var mb = new MeshBuilder();
            void Route(params Vector2[] ctrl)
            {
                var pts3 = new List<Vector3>();
                foreach (var c in ctrl)
                    pts3.Add(new Vector3(c.x, 0f, c.y));
                mb.AddRibbon(Spline(pts3, 7), 6.5f, 0.05f,
                    true, 0.06f);
            }
            // Antar-kota berkelok.
            Route(new Vector2(-340, 110), new Vector2(-260, 132),
                  new Vector2(-190, 115));
            Route(new Vector2(-80, 125), new Vector2(20, 152),
                  new Vector2(140, 112));
            Route(new Vector2(-290, -258), new Vector2(-120, -238),
                  new Vector2(30, -258));
            Route(new Vector2(120, -262), new Vector2(280, -240),
                  new Vector2(420, -262));
            Route(new Vector2(-325, 420), new Vector2(-180, 395),
                  new Vector2(-20, 415));
            Route(new Vector2(150, 420), new Vector2(300, 400),
                  new Vector2(430, 425));
            // Driveway rival/pelabuhan/bandara/ladang/oasis.
            Route(new Vector2(-375, 40), new Vector2(-435, 8),
                  new Vector2(-498, -18));            // Puerto
            Route(new Vector2(-410, 58), new Vector2(-455, 70),
                  new Vector2(-482, 82));             // rival Costa
            Route(new Vector2(150, 48), new Vector2(112, 72),
                  new Vector2(88, 90));               // rival Llanos
            Route(new Vector2(382, 52), new Vector2(418, 34),
                  new Vector2(446, 42));              // Aerodromo
            Route(new Vector2(392, -72), new Vector2(420, -52),
                  new Vector2(446, -38));             // rival Sierra
            Route(new Vector2(-360, 452), new Vector2(-425, 472),
                  new Vector2(-472, 490));            // rival Frontera
            Route(new Vector2(-345, 425), new Vector2(-410, 382),
                  new Vector2(-462, 328));            // oasis barat
            Route(new Vector2(38, 408), new Vector2(-30, 418),
                  new Vector2(-88, 428));             // rival Paso
            Route(new Vector2(42, 402), new Vector2(24, 440),
                  new Vector2(4, 468));               // gerbang border
            Route(new Vector2(418, 452), new Vector2(360, 475),
                  new Vector2(312, 490));             // rival Mesa
            Route(new Vector2(405, 430), new Vector2(320, 442),
                  new Vector2(245, 452));             // oasis tengah
            Route(new Vector2(-358, -342), new Vector2(-428, -318),
                  new Vector2(-472, -298));           // rival Bahia
            Route(new Vector2(34, -342), new Vector2(-30, -318),
                  new Vector2(-82, -300));            // rival Rio
            Route(new Vector2(30, -340), new Vector2(-8, -308),
                  new Vector2(-40, -278));            // dermaga sungai
            Route(new Vector2(420, -342), new Vector2(362, -318),
                  new Vector2(312, -300));            // rival Canon
            Route(new Vector2(-150, 42), new Vector2(-205, -8),
                  new Vector2(-234, -52));            // ladang Valle
            Route(new Vector2(212, 22), new Vector2(226, -32),
                  new Vector2(230, -62));             // ladang Llanos
            Route(new Vector2(-330, -362), new Vector2(-318, -412),
                  new Vector2(-306, -448));           // ladang Bahia
            Route(new Vector2(72, -362), new Vector2(84, -415),
                  new Vector2(90, -456));             // ladang Rio
            Route(new Vector2(-405, -28), new Vector2(-458, -62),
                  new Vector2(-490, -82));            // ladang Costa
            Route(new Vector2(-185, 98), new Vector2(-228, 96),
                  new Vector2(-248, 94));             // ladang Valle W
            var dirt = Res("Mat_P12_DirtRoad");
            MeshGo(holder.transform, "JalanTanahRuralM2", mb,
                dirt != null ? dirt : ColorMat("Mat_M2_Rural",
                    new Color(0.62f, 0.52f, 0.38f), 0.06f));
        }

        void BuildBridges(Transform root)
        {
            var holder = new GameObject("JembatanP12");
            holder.transform.SetParent(root, false);
            var concrete = ColorMat("Mat_P12_BetonJembatan",
                new Color(0.62f, 0.60f, 0.56f), 0.18f);
            var steel = ColorMat("Mat_P12_BajaJembatan",
                new Color(0.34f, 0.42f, 0.48f), 0.32f, 0.55f);
            var asphalt = Res("Mat_P12_Asphalt");
            foreach (bool north in new[] { true, false })
            {
                float approxZ = RiverZ(north, 0f);
                float approxX = ContinuousMapMexico.HighwayNsX(approxZ) +
                                Mathf.Sin(approxZ * 0.011f + 0.6f) * 4.5f;
                float rz = RiverZMeander(north, approxX);
                float hx = ContinuousMapMexico.HighwayNsX(rz) +
                    Mathf.Sin(rz * 0.011f + 0.6f) * 4.5f;
                // Arah jembatan sejajar tangen jalan NS di titik
                // penyeberangan (perbaiki jembatan miring lama).
                float dz = 14f;
                float x1 = ContinuousMapMexico.HighwayNsX(rz - dz) +
                    Mathf.Sin((rz - dz) * 0.011f + 0.6f) * 4.5f;
                float x2 = ContinuousMapMexico.HighwayNsX(rz + dz) +
                    Mathf.Sin((rz + dz) * 0.011f + 0.6f) * 4.5f;
                Vector3 dir = new Vector3(x2 - x1, 0f, 2f * dz)
                    .normalized;
                float yaw = Mathf.Atan2(dir.x, dir.z) *
                            Mathf.Rad2Deg;
                var go = new GameObject(
                    north ? "JembatanP12Utara" : "JembatanP12Selatan");
                go.transform.SetParent(holder.transform, false);
                go.transform.position = new Vector3(hx, 0f, rz);
                go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);

                var deck = new MeshBuilder();
                deck.AddBox(new Vector3(0f, 1.55f, 0f),
                    new Vector3(13.4f, 0.7f, 46f), 0f);
                MeshGo(go.transform, "DekJembatanP12", deck,
                    concrete, true);
                var road = new MeshBuilder();
                road.AddBox(new Vector3(0f, 1.98f, 0f),
                    new Vector3(12f, 0.18f, 46f), 0f);
                MeshGo(go.transform, "AspalJembatanP12", road,
                    asphalt);
                var rails = new MeshBuilder();
                foreach (float side in new[] { -6.4f, 6.4f })
                {
                    rails.AddBox(new Vector3(side, 2.75f, 0f),
                        new Vector3(0.28f, 0.32f, 46f), 0f);
                    rails.AddBox(new Vector3(side, 2.25f, 0f),
                        new Vector3(0.2f, 0.2f, 46f), 0f);
                    for (float zz = -21f; zz <= 21f; zz += 6f)
                        rails.AddBox(new Vector3(side, 2.45f, zz),
                            new Vector3(0.24f, 1.1f, 0.24f), 0f);
                }
                // Lengkung baja + kabel gantung.
                foreach (float side in new[] { -6.4f, 6.4f })
                    for (int i = 0; i < 12; i++)
                    {
                        float zz = -22f + i * 4f;
                        float yy = 3.1f + Mathf.Sin(
                            (i + 0.5f) / 12f * Mathf.PI) * 6.5f;
                        rails.AddBox(new Vector3(side, yy, zz),
                            new Vector3(0.34f, 0.34f, 4.6f), 0f);
                        if (i % 2 == 0)
                            rails.AddBox(
                                new Vector3(side,
                                    (yy + 2.6f) * 0.5f, zz),
                                new Vector3(0.1f,
                                    Mathf.Max(0.4f, yy - 2.6f),
                                    0.1f), 0f);
                    }
                MeshGo(go.transform, "RailingJembatanP12", rails,
                    steel, true);
                var piers = new MeshBuilder();
                foreach (float zz in new[] { -15f, 15f })
                    foreach (float side in new[] { -4.6f, 4.6f })
                        piers.AddCylinder(
                            new Vector3(side, -2.6f, zz),
                            new Vector3(side, 1.3f, zz), 1.15f, 8);
                MeshGo(go.transform, "PilarJembatanP12", piers,
                    concrete, true);
                // Ramp aspal menyatu ke jalan raya kedua ujung.
                foreach (float sgn in new[] { -1f, 1f })
                {
                    var ramp = new MeshBuilder();
                    ramp.AddRamp(
                        new Vector3(0f, 0.32f, sgn * 38f),
                        new Vector3(0f, 1.98f, sgn * 22.5f), 12f);
                    MeshGo(go.transform, "RampJembatanP12", ramp,
                        asphalt);
                }
            }
        }

        // ------------------------------------------------- hutan
        bool ClearForTree(float x, float z, List<Vector3> buildings)
        {
            if (Mathf.Abs(x) > 585f || Mathf.Abs(z) > 585f)
                return false;
            if (x < BiomeMexico.CoastX(z) + 14f) return false;
            // Master2 D2/D3: yard Puerto Costa + kompleks
            // Aerodromo bebas pohon liar menembus kontainer.
            if (x < -448f && Mathf.Abs(z) < 78f) return false;
            if (x > 405f && x < 500f && z > -95f && z < 45f)
                return false;
            // Patch14: hanya inti playable yang dilindungi.
            if (InsidePlayableCore(x, z, buildings)) return false;
            return true;
        }

        void BuildForest(Transform root)
        {
            var holder = new GameObject("HutanAlphaP12");
            holder.transform.SetParent(CullRoot(), false);
            var buildings = new List<Vector3>();
            foreach (var b in FindObjectsByType<BuildingBase>(
                         FindObjectsSortMode.None))
                buildings.Add(b.transform.position);

            // Builder per chunk 300x300 x spesies: culling
            // jarak PropCullingManager efektif, draw call
            // tetap rendah (mesh gabungan, instancing material).
            var builders = new Dictionary<string, MeshBuilder>();
            MeshBuilder B(string species, float x, float z)
            {
                int cx = Mathf.Clamp(
                    Mathf.FloorToInt((x + 600f) / 300f), 0, 3);
                int cz = Mathf.Clamp(
                    Mathf.FloorToInt((z + 600f) / 300f), 0, 3);
                string key = species + "_" + cx + "_" + cz;
                if (!builders.TryGetValue(key, out var mb))
                {
                    mb = new MeshBuilder();
                    builders[key] = mb;
                }
                return mb;
            }

            var rng = new System.Random(12012);
            int trees = 0;
            int lantaiHutan = 0;
            // Cluster padat: lereng Sierra, bantaran sungai,
            // pinggiran lembah/pesisir, semak gurun.
            for (int attempt = 0; attempt < 30000; attempt++)
            {
                float x, z;
                int mode = rng.Next(0, 100);
                if (mode < 26)
                {   // Sierra timur + Canon
                    x = 270f + (float)rng.NextDouble() * 320f;
                    z = (float)(rng.NextDouble() * 2 - 1) * 580f;
                }
                else if (mode < 46)
                {   // Bantaran sungai (di luar air)
                    x = (float)(rng.NextDouble() * 2 - 1) * 575f;
                    bool north = rng.Next(0, 2) == 0;
                    float side = rng.Next(0, 2) == 0 ? 1f : -1f;
                    z = RiverZ(north, x) + side *
                        (20f + (float)rng.NextDouble() * 46f);
                }
                else if (mode < 72)
                {   // Lembah hijau + pesisir: titik di dalam
                    // region hijau (Valle/Llanos/Costa) di luar
                    // inti elips, bukan hanya pinggirannya.
                    int r = new[] { 4, 5, 3, 4, 5 }[rng.Next(0, 5)];
                    x = Centers[r].x + (float)(rng.NextDouble() * 2 - 1) *
                        Halves[r].x * 0.98f;
                    z = Centers[r].y + (float)(rng.NextDouble() * 2 - 1) *
                        Halves[r].y * 0.98f;
                }
                else if (mode < 84)
                {   // Seluruh peta organik (lereng Sierra ikut).
                    x = (float)(rng.NextDouble() * 2 - 1) * 580f;
                    z = (float)(rng.NextDouble() * 2 - 1) * 580f;
                }
                else
                {   // Pinggiran region acak
                    int r = rng.Next(0, Centers.Length);
                    float ang = (float)rng.NextDouble() *
                                Mathf.PI * 2f;
                    float rad = 0.62f +
                        (float)rng.NextDouble() * 0.62f;
                    x = Centers[r].x + Mathf.Cos(ang) *
                        Halves[r].x * rad;
                    z = Centers[r].y + Mathf.Sin(ang) *
                        Halves[r].y * rad;
                }
                if (!ClearForTree(x, z, buildings)) continue;
                // Kerapatan mengikuti bioma + noise cluster.
                var bio = BiomeMexico.BiomeWeights(x, z);
                float density = bio.x * 0.95f + bio.y * 0.9f +
                                bio.w * 0.8f + bio.z * 0.22f;
                float cluster = Mathf.PerlinNoise(
                    x * 0.012f + 9f, z * 0.012f + 3f);
                if (rng.NextDouble() >
                    density * (0.22f + cluster * 1.45f)) continue;

                float gy = Height12(x, z);
                // Bercak lantai hutan gelap di bawah cluster besar.
                if (cluster > 0.70f && lantaiHutan < 280 &&
                    rng.NextDouble() < 0.30)
                {
                    B("LantaiHutan", x, z).AddDiscTerrain(
                        x, z, 13f + cluster * 10f, 0.08f, 10);
                    lantaiHutan++;
                }
                float s = 0.95f + (float)rng.NextDouble() * 0.75f;
                float yaw = (float)rng.NextDouble() * 360f;
                int kind;
                if (bio.y > 0.42f) kind = 2;              // pinus
                else if (bio.w > 0.45f &&
                         x < -330f) kind = 3;             // palem
                else if (bio.z > 0.55f) kind = 4;         // semak gurun
                else kind = rng.Next(0, 2);               // island/jacaranda

                var trunk = B("Batang", x, z);
                if (kind <= 1)
                {
                    // Pohon rindang: batang bercabang + 3 kartu
                    // daun alpha menyilang + kartu atas.
                    trunk.AddCylinder(
                        new Vector3(x, gy - 0.3f, z),
                        new Vector3(x, gy + 5.6f * s, z),
                        0.42f * s, 6);
                    for (int br = 0; br < 3; br++)
                    {
                        float ba = yaw + br * 120f;
                        Vector3 tip = new Vector3(
                            x + Mathf.Sin(ba * Mathf.Deg2Rad) * 2.6f * s,
                            gy + 7.4f * s,
                            z + Mathf.Cos(ba * Mathf.Deg2Rad) * 2.6f * s);
                        trunk.AddCylinder(
                            new Vector3(x, gy + 4.6f * s, z),
                            tip, 0.2f * s, 5);
                    }
                    var leaf = B(kind == 0 ? "DaunIsland" : "DaunJacaranda",
                                 x, z);
                    Vector3 c = new Vector3(x, gy + 7.8f * s, z);
                    for (int k = 0; k < 5; k++)
                        leaf.AddCard(c + Vector3.up * ((k % 2) * 0.8f * s),
                                     13.5f * s, 9.5f * s,
                                     yaw + k * 36f, (k % 2 == 0 ? 12f : -12f));
                    leaf.AddCardTop(c + Vector3.up * 2.1f * s,
                                    11.5f * s, yaw + 18f);
                    leaf.AddCardTop(c + Vector3.up * 0.6f * s,
                                    10.2f * s, yaw + 55f);
                }
                else if (kind == 2)
                {
                    // Pinus Sierra: batang + kartu twig bertingkat.
                    trunk.AddCylinder(
                        new Vector3(x, gy - 0.3f, z),
                        new Vector3(x, gy + 6.5f * s, z),
                        0.36f * s, 6);
                    var leaf = B("DaunPinus", x, z);
                    for (int tier = 0; tier < 3; tier++)
                    {
                        float ty = gy + (6.2f + tier * 3.1f) * s;
                        float tw = (10.5f - tier * 2.6f) * s;
                        for (int k = 0; k < 2; k++)
                            leaf.AddCard(
                                new Vector3(x, ty, z), tw,
                                5.2f * s, yaw + k * 90f + tier * 22f,
                                0f);
                    }
                }
                else if (kind == 3)
                {
                    // Palem pesisir: batang melengkung + pelepah
                    // kartu daun menjuntai.
                    Vector3 p0 = new Vector3(x, gy - 0.3f, z);
                    Vector3 p1 = new Vector3(
                        x + Mathf.Sin(yaw * Mathf.Deg2Rad) * 1.4f * s,
                        gy + 6f * s,
                        z + Mathf.Cos(yaw * Mathf.Deg2Rad) * 1.4f * s);
                    Vector3 p2 = new Vector3(
                        x + Mathf.Sin(yaw * Mathf.Deg2Rad) * 3.2f * s,
                        gy + 11f * s,
                        z + Mathf.Cos(yaw * Mathf.Deg2Rad) * 3.2f * s);
                    trunk.AddCylinder(p0, p1, 0.34f * s, 6);
                    trunk.AddCylinder(p1, p2, 0.26f * s, 6);
                    var leaf = B("DaunIsland", x, z);
                    for (int k = 0; k < 7; k++)
                    {
                        float fa = yaw + k * 51.4f;
                        Vector3 fc = p2 + new Vector3(
                            Mathf.Sin(fa * Mathf.Deg2Rad) * 3.4f * s,
                            0.7f * s,
                            Mathf.Cos(fa * Mathf.Deg2Rad) * 3.4f * s);
                        leaf.AddCard(fc, 7.6f * s, 3.4f * s,
                                     fa + 90f, -32f);
                    }
                }
                else
                {
                    // Semak gurun rendah (bukan bola).
                    var leaf = B("DaunJacaranda", x, z);
                    Vector3 c = new Vector3(x, gy + 1.5f * s, z);
                    for (int k = 0; k < 2; k++)
                        leaf.AddCard(c, 4.6f * s, 3.2f * s,
                                     yaw + k * 90f, 0f);
                }
                trees++;
                if (trees >= 3600) break;
            }
            ForestTrees = trees;

            var speciesMats = new Dictionary<string, Material>
            {
                { "Batang", ColorMat("Mat_P12_Batang",
                      new Color(0.36f, 0.27f, 0.19f), 0.10f) },
                { "DaunIsland", Res("Mat_P12_FoliageIsland") },
                { "DaunJacaranda", Res("Mat_P12_FoliageJacaranda") },
                { "DaunPinus", Res("Mat_P12_FoliagePine") },
                { "LantaiHutan", ColorMat("Mat_P14_LantaiHutan",
                      new Color(0.14f, 0.28f, 0.13f),
                      0.05f, 0f, 0.28f) },
            };
            foreach (var kv in builders)
            {
                string species = kv.Key.Substring(
                    0, kv.Key.LastIndexOf('_',
                        kv.Key.LastIndexOf('_') - 1));
                var mat = speciesMats.TryGetValue(species, out var mm)
                    ? mm : speciesMats["Batang"];
                MeshGo(holder.transform, kv.Key.StartsWith("LantaiHutan") ? "LantaiHutanP14_" + kv.Key : "HutanP12_" + kv.Key,
                    kv.Value, mat, species == "Batang");
            }
        }

        // -------------------------- oasis + ladang NPC P14
        /// <summary>Visual-only: 3 oasis gurun utara + petak
        /// ladang NPC di luar inti lembah. Merged mesh per
        /// material, tanpa collider/BuildingBase.</summary>
        void BuildOasisAndFields(Transform root)
        {
            var holder = new GameObject("OasisLadangM2");
            holder.transform.SetParent(CullRoot(), false);
            var sand = new MeshBuilder();
            var waterMb = new MeshBuilder();
            var trunk = new MeshBuilder();
            var leaf = new MeshBuilder();
            var shrub = new MeshBuilder();
            // Master2 B: 3 oasis utara, kolam BERTINGKAT
            // (3 disc air beda tinggi/offset, bukan disc biru
            // datar), batu model rock PBR (bukan AddBox),
            // palem rapat 9/oasis.
            var oasisSpots = new[]
            {
                new Vector2(-470f, 300f), new Vector2(215f, 455f),
                new Vector2(520f, 300f),
            };
            foreach (var o in oasisSpots)
            {
                sand.AddDiscTerrain(o.x, o.y, 26f, 0.06f, 16);
                waterMb.AddDiscTerrain(o.x, o.y, 16f, 0.12f, 16);
                waterMb.AddDiscTerrain(o.x + 3f, o.y + 2f, 10.5f,
                    0.26f, 14);
                waterMb.AddDiscTerrain(o.x + 5f, o.y + 3.5f, 6f,
                    0.42f, 12);
                SpawnModel(holder.transform, "rock",
                    o.x - 17f, o.y + 9f, 35f, 0.85f);
                SpawnModel(holder.transform, "cactus_pack",
                    o.x + 20f, o.y - 12f, 160f, 0.7f);
                SpawnModel(holder.transform, "cactus_pack",
                    o.x - 23f, o.y - 14f, 70f, 0.8f);
                for (int k = 0; k < 9; k++)
                {
                    float a = k / 9f * Mathf.PI * 2f + o.x * 0.01f;
                    float rr = 19f + (k % 3) * 3.5f;
                    float px = o.x + Mathf.Cos(a) * rr;
                    float pz = o.y + Mathf.Sin(a) * rr;
                    float gy = Height12(px, pz);
                    float lean = 1.2f + (k % 3) * 0.7f;
                    trunk.AddCylinder(new Vector3(px, gy - 0.3f, pz),
                        new Vector3(px + lean, gy + 9.5f, pz + 0.8f),
                        0.34f, 6);
                    for (int f = 0; f < 7; f++)
                        leaf.AddCard(new Vector3(px + lean +
                            Mathf.Sin(f * 51.4f * Mathf.Deg2Rad) * 3.2f,
                            gy + 10.1f, pz + 0.8f +
                            Mathf.Cos(f * 51.4f * Mathf.Deg2Rad) * 3.2f),
                            7.4f, 3.1f, f * 51.4f + 90f, -30f);
                    shrub.AddCard(new Vector3(px, gy + 1.2f, pz),
                        4.2f, 2.6f, k * 40f, 0f);
                    shrub.AddCard(new Vector3(px, gy + 1.2f, pz),
                        4.2f, 2.6f, k * 40f + 90f, 0f);
                }
            }
            MeshGo(holder.transform, "OasisPasirM2", sand,
                TintOf("Mat_P12_BeachSand", "Mat_P14_OasisPasir",
                    new Color(0.86f, 0.76f, 0.56f)));
            MeshGo(holder.transform, "OasisKolamM2", waterMb,
                ColorMat("Mat_P14_OasisAir",
                    new Color(0.05f, 0.32f, 0.38f), 0.38f, 0f, 0.94f));
            MeshGo(holder.transform, "OasisBatangM2", trunk,
                ColorMat("Mat_P12_Batang",
                    new Color(0.36f, 0.27f, 0.19f), 0.10f));
            MeshGo(holder.transform, "OasisPalemM2", leaf,
                Res("Mat_P12_FoliageIsland"));
            MeshGo(holder.transform, "OasisSemakM2", shrub,
                Res("Mat_P12_FoliageJacaranda"));

            // Master2 B: 6 ladang NPC = petak tanah bertekstur
            // + baris tanaman kartu + pagar kayu keliling +
            // gubuk/gudang tani model asli (brick/warehouse).
            var fields = new[]
            {
                new Vector3(-242f, -72f, 12f),
                new Vector3(232f, -84f, -8f),
                new Vector3(-498f, -96f, 20f),
                new Vector3(-302f, -472f, -14f),
                new Vector3(92f, -482f, 10f),
                new Vector3(-262f, 96f, -18f),
            };
            var soil = new MeshBuilder();
            var cropRows = new MeshBuilder();
            var fence = new MeshBuilder();
            var stripMbs = new[] { new MeshBuilder(),
                new MeshBuilder(), new MeshBuilder() };
            foreach (var f in fields)
            {
                float rad = f.z * Mathf.Deg2Rad;
                Vector3 right = new Vector3(Mathf.Cos(rad), 0f,
                    -Mathf.Sin(rad));
                Vector3 fwd = new Vector3(Mathf.Sin(rad), 0f,
                    Mathf.Cos(rad));
                Vector3 c = new Vector3(f.x, 0f, f.y);
                // Petak dasar + 3 strip warna tanaman.
                soil.AddBox(new Vector3(f.x,
                    Height12(f.x, f.y) + 0.08f, f.y),
                    new Vector3(36f, 0.18f, 48f), f.z);
                for (int strip = 0; strip < 3; strip++)
                {
                    Vector3 sc = c + right * ((strip - 1) * 11.5f);
                    stripMbs[strip].AddBox(new Vector3(sc.x,
                        Height12(sc.x, sc.z) + 0.20f, sc.z),
                        new Vector3(10.5f, 0.16f, 46f), f.z);
                    // Baris tanaman: kartu daun sepanjang strip.
                    for (float zz = -20f; zz <= 20f; zz += 4.6f)
                        for (float xx = -3.4f; xx <= 3.4f; xx += 3.4f)
                        {
                            Vector3 pp = sc + right * xx + fwd * zz;
                            cropRows.AddCard(new Vector3(pp.x,
                                Height12(pp.x, pp.z) + 1.35f, pp.z),
                                3.1f, 2.5f, f.z + zz * 7f, 0f);
                        }
                }
                // Pagar kayu keliling + gerbang selatan.
                for (float t = -18f; t <= 18f; t += 4.5f)
                {
                    foreach (float zz in new[] { -24f, 24f })
                    {
                        if (zz < 0f && Mathf.Abs(t) < 4f) continue;
                        Vector3 pp = c + right * t + fwd * zz;
                        fence.AddBox(new Vector3(pp.x,
                            Height12(pp.x, pp.z) + 0.8f, pp.z),
                            new Vector3(0.26f, 1.6f, 0.26f), f.z);
                    }
                }
                for (float t = -24f; t <= 24f; t += 4.8f)
                    foreach (float xx in new[] { -18f, 18f })
                    {
                        Vector3 pp = c + right * xx + fwd * t;
                        fence.AddBox(new Vector3(pp.x,
                            Height12(pp.x, pp.z) + 0.8f, pp.z),
                            new Vector3(0.26f, 1.6f, 0.26f), f.z);
                    }
                foreach (float zz in new[] { -24f, 24f })
                {
                    Vector3 pp = c + fwd * zz;
                    fence.AddBox(new Vector3(pp.x,
                        Height12(pp.x, pp.z) + 1.25f, pp.z),
                        new Vector3(36f, 0.16f, 0.16f), f.z);
                }
                foreach (float xx in new[] { -18f, 18f })
                {
                    Vector3 pp = c + right * xx;
                    fence.AddBox(new Vector3(pp.x,
                        Height12(pp.x, pp.z) + 1.25f, pp.z),
                        new Vector3(0.16f, 0.16f, 48f), f.z);
                }
                // Gubuk tani di sudut petak (model asli).
                Vector3 barn = c + right * 24f + fwd * 16f;
                SpawnModel(holder.transform,
                    (int)f.x % 2 == 0 ? "brick_house" :
                        "warehouse_rival",
                    barn.x, barn.z, f.z + 180f, 0.52f);
                SpawnModel(holder.transform, "veh_pickup",
                    (c + right * 23f + fwd * -14f).x,
                    (c + right * 23f + fwd * -14f).z,
                    f.z + 24f, 1f);
            }
            MeshGo(holder.transform, "LadangTanahM2", soil,
                Res("Mat_P12_Dirt"));
            string[] cropNames = { "LadangHijauP14",
                "LadangCokelatP14", "LadangEmasP14" };
            Color[] cropCols = { new Color(0.30f, 0.48f, 0.20f),
                new Color(0.45f, 0.33f, 0.20f),
                new Color(0.62f, 0.52f, 0.24f) };
            for (int i = 0; i < 3; i++)
                MeshGo(holder.transform, cropNames[i], stripMbs[i],
                    ColorMat("Mat_P14_" + cropNames[i],
                        cropCols[i], 0.06f));
            MeshGo(holder.transform, "LadangBarisTanamanM2",
                cropRows, Res("Mat_P12_FoliageJacaranda"));
            MeshGo(holder.transform, "LadangPagarKayuM2", fence,
                ColorMat("Mat_P12_KayuPagar",
                    new Color(0.45f, 0.34f, 0.22f), 0.12f), true);
        }

        /// <summary>Model Sketchfab visual-only (tanpa
        /// collider) untuk oasis/ladang.</summary>
        GameObject SpawnModel(Transform parent, string key,
            float x, float z, float yaw, float scale)
        {
            var prefab = Resources.Load<GameObject>(
                "Sketchfab/" + key);
            if (prefab == null) return null;
            var go = Instantiate(prefab, parent);
            go.name = "M2_" + key;
            go.transform.position =
                new Vector3(x, Height12(x, z), z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            foreach (var col in
                     go.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            foreach (var r in
                     go.GetComponentsInChildren<Renderer>(true))
                r.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        // ------------------------------------- batas + nama region
        static Vector2 BorderPoint(int region, float theta)
        {
            Vector2 c = Centers[region];
            float rx = Halves[region].x + 15f;
            float rz = Halves[region].y + 15f;
            float cos = Mathf.Cos(theta), sin = Mathf.Sin(theta);
            const float p = 3.1f;
            float ex = Mathf.Sign(cos) *
                       Mathf.Pow(Mathf.Abs(cos), 2f / p);
            float ez = Mathf.Sign(sin) *
                       Mathf.Pow(Mathf.Abs(sin), 2f / p);
            float wob = 1f + 0.07f * Mathf.Sin(3f * theta +
                            region * 1.7f) +
                        0.04f * Mathf.Sin(7f * theta +
                            region * 0.9f + 2f);
            float x = Mathf.Clamp(c.x + ex * rx * wob, -585f, 585f);
            float z = Mathf.Clamp(c.y + ez * rz * wob, -585f, 585f);
            float coast = BiomeMexico.CoastX(z) + 12f;
            if (x < coast) x = coast;
            return new Vector2(x, z);
        }

        Material BorderMat(int state) => state switch
        {
            // Putus-putus + transparan (permintaan Dixky):
            // alpha 0,28-0,32, tanpa emission agar tidak
            // menyala mencolok di atas terrain.
            0 => ColorMat("Mat_P12_BatasPemain",
                     new Color(0.18f, 0.78f, 0.44f),
                     0.2f, 0f, 0.34f),
            1 => ColorMat("Mat_P12_BatasSiapBeli",
                     new Color(0.96f, 0.78f, 0.22f),
                     0.2f, 0f, 0.35f),
            _ => ColorMat("Mat_P12_BatasTerkunci",
                     new Color(0.86f, 0.26f, 0.22f),
                     0.2f, 0f, 0.32f),
        };

        Material TintMat(int state) => state switch
        {
            0 => ColorMat("Mat_P12_TintPemain",
                     new Color(0.20f, 0.70f, 0.45f),
                     0.1f, 0f, 0f),
            1 => ColorMat("Mat_P12_TintSiapBeli",
                     new Color(0.96f, 0.78f, 0.22f),
                     0.1f, 0f, 0.055f),
            // Terkunci/rival: ungu-kelabu redup, bioma tetap
            // terlihat di bawahnya.
            _ => ColorMat("Mat_P12_TintTerkunci",
                     new Color(0.28f, 0.30f, 0.38f),
                     0.1f, 0f, 0.18f),
        };

        void BuildBorders(Transform root)
        {
            var holder = new GameObject("BatasLembutP12");
            holder.transform.SetParent(root, false);
            for (int i = 0; i < Centers.Length; i++)
            {
                // Garis batas PUTUS-PUTUS mengikuti terrain:
                // pola 4 segmen nyala / 4 segmen celah
                // (segmen ~4 m, dash ~12 m, gap ~12 m),
                // lebar dipipihkan 5,2 -> 1,8 m, alpha
                // 0,32-0,35 di BorderMat. Terputus juga di
                // koridor jalan/sungai.
                var mb = new MeshBuilder();
                const int N = 360;
                for (int k = 0; k < N; k++)
                {
                    if (k % 8 >= 4) continue; // celah dash
                    Vector2 a = BorderPoint(i,
                        k / (float)N * Mathf.PI * 2f);
                    Vector2 b = BorderPoint(i,
                        (k + 1) / (float)N * Mathf.PI * 2f);
                    Vector2 mid = (a + b) * 0.5f;
                    float dHwy = Mathf.Min(
                        Mathf.Abs(mid.x -
                            ContinuousMapMexico.HighwayNsX(mid.y)),
                        Mathf.Min(
                            Mathf.Abs(mid.y -
                                ContinuousMapMexico.HighwayEwNorthZ(mid.x)),
                            Mathf.Abs(mid.y -
                                ContinuousMapMexico.HighwayEwSouthZ(mid.x))));
                    if (dHwy < 10f) continue;
                    if (Mathf.Abs(mid.y - RiverZMeander(true, mid.x)) < 15f ||
                        Mathf.Abs(mid.y - RiverZMeander(false, mid.x)) < 15f)
                        continue;
                    mb.AddGroundQuad(
                        new Vector3(a.x, 0f, a.y),
                        new Vector3(b.x, 0f, b.y), 1.8f, 0.30f, true);
                }
                var go = MeshGo(holder.transform,
                    "PitaBatasP12_" + i, mb, BorderMat(2));
                _borderR.Add(go.GetComponent<Renderer>());

                var tb = new MeshBuilder();
                Vector3 center = new Vector3(Centers[i].x,
                    Height12(Centers[i].x, Centers[i].y) + 0.22f,
                    Centers[i].y);
                const int M = 72;
                for (int k = 0; k < M; k++)
                {
                    Vector2 a = BorderPoint(i,
                        k / (float)M * Mathf.PI * 2f);
                    Vector2 b = BorderPoint(i,
                        (k + 1) / (float)M * Mathf.PI * 2f);
                    tb.AddTri(center,
                        new Vector3(a.x, Height12(a.x, a.y) + 0.22f, a.y),
                        new Vector3(b.x, Height12(b.x, b.y) + 0.22f, b.y));
                }
                var tgo = MeshGo(holder.transform,
                    "TintRegionP12_" + i, tb, TintMat(2));
                _tintR.Add(tgo.GetComponent<Renderer>());
            }
            UpdateBorderStates();
        }

        void UpdateBorderStates()
        {
            var mgr = FindFirstObjectByType<TerritoryManager>();
            string sig = "";
            var states = new int[Centers.Length];
            for (int i = 0; i < Centers.Length; i++)
            {
                bool unlocked = mgr != null && mgr.regions != null &&
                    i < mgr.regions.Length && mgr.regions[i].unlocked;
                if (unlocked) states[i] = 0;
                else
                {
                    states[i] = 2;
                    if (mgr != null && mgr.regions != null)
                        for (int j = 0; j < mgr.regions.Length &&
                                        j < Centers.Length; j++)
                            if (mgr.regions[j].unlocked &&
                                Vector2.Distance(Centers[i],
                                    Centers[j]) < 445f)
                                states[i] = 1;
                }
                sig += states[i];
            }
            if (sig == _stateSig) return;
            _stateSig = sig;
            for (int i = 0; i < Centers.Length; i++)
            {
                if (i < _borderR.Count && _borderR[i] != null)
                    _borderR[i].sharedMaterial = BorderMat(states[i]);
                if (i < _tintR.Count && _tintR[i] != null)
                    _tintR[i].sharedMaterial = TintMat(states[i]);
            }
        }

        void BuildRegionNames(Transform root)
        {
            var holder = new GameObject("NamaRegionP12");
            holder.transform.SetParent(root, false);
            for (int i = 0; i < Centers.Length; i++)
            {
                // Teks putih bersih datar di terrain, di tepi
                // selatan zona (tidak menumpuk papan/pin unlock
                // yang melayang di pusat).
                float x = Centers[i].x;
                float z = Centers[i].y - Halves[i].y + 26f;
                float y = Height12(x, z) + 0.55f;
                foreach (var (dy, col, name) in new[]
                {
                    (0f, new Color(0f, 0f, 0f, 0.62f), "BayanganNama"),
                    (0.12f, Color.white, "NamaDatar"),
                })
                {
                    var go = new GameObject(name + "_" + i);
                    go.transform.SetParent(holder.transform, false);
                    go.transform.position =
                        new Vector3(x + (dy == 0f ? 0.8f : 0f),
                                    y + dy, z - (dy == 0f ? 0.8f : 0f));
                    go.transform.rotation =
                        Quaternion.Euler(90f, 0f, 0f);
                    var tm = go.AddComponent<TextMesh>();
                    tm.text = RegionNames[i];
                    tm.fontSize = 72;
                    tm.characterSize = 0.78f;
                    tm.anchor = TextAnchor.MiddleCenter;
                    tm.alignment = TextAlignment.Center;
                    tm.fontStyle = FontStyle.Bold;
                    tm.color = col;
                }
            }
        }

        // -------------------------------------------------- kota
        void BuildTownClusters(Transform root)
        {
            // Master2 A: cluster kota lama HD/villa/hacienda/
            // hotel + pohon kota DIMATIKAN total. Kota padat
            // 35-60 bangunan = MasterOverhaulVisual.
            _ = root;
        }

        // --------------------------------------- bersih primitif
        void CleanupPrimitives()
        {
            // Kontainer berusuk + peti di dekat AERODROMO
            // menggantikan kotak polos/kubus putih; pagar
            // cokelat lahan mewah diganti dinding adobe rendah
            // + papan terbaca. Detail posisi di Enforce agar
            // objek spawn belakangan ikut dibersihkan.
            EnforceCleanup();
        }

        int EnforceCleanup()
        {
            int hidden = 0;
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (t == null) continue;
                string n = t.name;
                bool hide =
                    n == "BatasOrganikKontinu" ||
                    n == "SungaiPantaiKontinu" ||
                    n == "HutanKontinu" ||
                    n == "HighwayUtaraSelatan" ||
                    n == "HighwayTimurBaratUtara" ||
                    n == "HighwayTimurBaratSelatan" ||
                    n == "SungaiUtara" || n == "SungaiSelatan" ||
                    n == "JembatanSungai" ||
                    n == "LengkungJembatan" ||
                    n == "BahuJalanRaya" ||
                    n == "GarisTepiJalan" ||
                    n == "MarkaTengahJalanRaya" ||
                    n == "BatasPutusBioma" ||
                    n.StartsWith("Pad_") ||
                    n.StartsWith("Papan_") && n != "PapanUnlock" ||
                    n == "PohonTajuk" || n == "PohonTajuk2" ||
                    n == "PohonBatang" || n == "PinusBatang" ||
                    n == "PinusDaun" || n == "PinusDaunAtas" ||
                    n == "PalemBatang" || n == "PalemPelepah" ||
                    n == "PalemBuah" ||
                    n == "PohonRindang" || n == "PinusBesar" ||
                    n == "Semak" || n == "ScatterSemakHD";
                if (hide && t.gameObject.activeSelf)
                {
                    t.gameObject.SetActive(false);
                    hidden++;
                }
                // Batu bulat besar di ujung kanan sungai.
                // Patch14: SEMUA batu faceted/mesa lama hilang
                // (termasuk batu putih selatan).
                if ((n == "BukitBatuFaceted" || n == "Mesa") &&
                    t.gameObject.activeSelf)
                {
                    t.gameObject.SetActive(false);
                    hidden++;
                }
                if (n == "JembatanSpurKontinu" &&
                    Mathf.Abs(t.position.x) < 70f &&
                    t.gameObject.activeSelf)
                {
                    t.gameObject.SetActive(false);
                    hidden++;
                }
                // Akar bug v9 (audit scene): sub-root landmark
                // diposisikan .position (world) padahal maksudnya
                // lokal, sehingga Runway/Hangar AERODROMO, kapal
                // kargo, pos perbatasan, perahu dll nyasar
                // menumpuk di origin tengah peta. Kembalikan ke
                // localPosition maksud awalnya (nilai world saat
                // ini = nilai lokal yang dimaksud).
                if (t.parent != null &&
                    t.parent.name.StartsWith("Landmark_") &&
                    (n == "Runway" || n == "Hangar" ||
                     n == "Windsock" || n == "KapalKargo" ||
                     n == "ModelHD_Port" ||
                     n == "PosPemeriksaan" ||
                     n == "MenaraPengawas" || n == "Perahu") &&
                    Vector3.Distance(t.position,
                        t.parent.position) > 150f)
                {
                    t.localPosition = t.position;
                    hidden++;
                }
                // Primitif duplikat landmark yang renderer-nya
                // dimatikan di scene tapi dihidupkan lagi
                // PropCulling: matikan GameObject-nya.
                if ((n == "Gereja" || n == "RumahAdobe" ||
                     n == "Anjungan" || n == "KontainerKapal") &&
                    t.gameObject.activeSelf)
                {
                    string anc2 = "";
                    for (var par = t.parent; par != null;
                         par = par.parent) anc2 += "|" + par.name;
                    if (anc2.Contains("Landmark_"))
                    {
                        t.gameObject.SetActive(false);
                        hidden++;
                    }
                }
                if ((n == "TiangPagar" || n == "KawatPagar") &&
                    t.gameObject.activeSelf)
                {
                    string anc3 = "";
                    for (var par = t.parent; par != null;
                         par = par.parent) anc3 += "|" + par.name;
                    if (anc3.Contains("BorderCrossing"))
                    {
                        t.gameObject.SetActive(false);
                        hidden++;
                    }
                }
                if (n == "Mesa" && t.gameObject.activeSelf)
                {
                    string anc4 = "";
                    for (var par = t.parent; par != null;
                         par = par.parent) anc4 += "|" + par.name;
                    if (anc4.Contains("Canyon"))
                    {
                        t.gameObject.SetActive(false);
                        hidden++;
                    }
                }
                // Rumah HD kota netral: 5 model bertumpuk di
                // satu titik lokal -> sebar ring plaza r=27.
                if (n.StartsWith("ModelHD_Rumah") &&
                    t.parent != null &&
                    t.parent.name.Contains("NeutralTown"))
                {
                    string digits = "";
                    foreach (char ch in n)
                        if (char.IsDigit(ch)) digits += ch;
                    int slot = digits.Length > 0
                        ? int.Parse(digits) % 5 : 0;
                    float ang = (slot / 5f) * Mathf.PI * 2f +
                                0.32f;
                    t.localPosition = new Vector3(
                        Mathf.Sin(ang) * 27f, 0f,
                        Mathf.Cos(ang) * 27f);
                    t.localRotation = Quaternion.Euler(0f,
                        ang * Mathf.Rad2Deg + 180f, 0f);
                }
                // Spur aspal lama: samakan aspal abu kusam P12
                // (bukan hitam pekat / tumpuk).
                if ((n.StartsWith("SpurAspal_") ||
                     n == "AspalJembatanSpur" ||
                     n == "RampJembatanSpur") &&
                    t.gameObject.activeSelf)
                {
                    var sr2 = t.GetComponent<Renderer>();
                    var asp = Res("Mat_P12_Asphalt");
                    if (sr2 != null && asp != null &&
                        sr2.sharedMaterial != asp)
                        sr2.sharedMaterial = asp;
                }
            }
            HiddenOld += hidden;
            return hidden;
        }

        void TropicalLighting()
        {
            // Bayangan sejuk kebiruan + fog hangat tipis jauh.
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.32f, 0.44f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.50f, 0.47f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.28f, 0.25f, 0.21f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.76f, 0.72f, 0.64f);
            RenderSettings.fogStartDistance = 720f;
            RenderSettings.fogEndDistance = 2700f;
            foreach (var l in FindObjectsByType<Light>(
                         FindObjectsSortMode.None))
                if (l.type == LightType.Directional)
                {
                    l.color = new Color(0.96f, 0.88f, 0.76f);
                    l.shadowStrength = 0.82f;
                }
        }

        // ------------------------------------------------ enforce
        /// <summary>Dipanggil berkala + foto: sembunyikan
        /// lapisan lama yang bootstrap lain hidupkan lagi,
        /// jaga material terrain, batas, material bangunan
        /// doff/plaster, bedengan Farm, papan unlock rapi.</summary>
        public void Enforce()
        {
            if (!_applied) return;
            _enforceCount++;
            EnforceCleanup();
            UpdateBorderStates();

            var ground = GameObject.Find("Ground");
            if (ground != null)
            {
                var mr = ground.GetComponent<MeshRenderer>();
                // Patch15 TAHAP 2: jangan timpa blend
                // 4 bioma BiomeMexico / klon bump P15T2.
                // Dulu Enforce memaksa Mat_P12_Terrain tiap
                // detik sehingga cat bioma tidak pernah
                // bertahan di PlayMode.
                if (mr != null &&
                    (mr.sharedMaterial == null ||
                     (mr.sharedMaterial.name !=
                          "Mat_BiomaMexico" &&
                      mr.sharedMaterial.name !=
                          "Mat_P12_Terrain_P15T2")))
                {
                    var src = Res("Mat_P12_Terrain");
                    if (src != null)
                    {
                        if (!_mats.TryGetValue(
                                "Mat_P12_Terrain_P15T2",
                                out var mat))
                        {
                            mat = new Material(src)
                            { name = "Mat_P12_Terrain_P15T2" };
                            if (mat.HasProperty("_NormalScale"))
                                mat.SetFloat("_NormalScale", 1.2f);
                            _mats["Mat_P12_Terrain_P15T2"] = mat;
                        }
                        mr.sharedMaterial = mat;
                    }
                }
            }
            RestyleTownAndBuildings();
            FarmDetail();
            TidyUnlockMarkers();
            AerodromoDetail();
            LuxuryPlotDetail();
        }

        void RestyleTownAndBuildings()
        {
            var plaster = Res("Mat_P12_PlasterWorn");
            var clay = Res("Mat_P12_ClayPlaster");
            var stucco = Res("Mat_P12_Stucco");
            var terra = Res("Mat_P12_Terracotta");
            foreach (var r in FindObjectsByType<Renderer>(
                         FindObjectsSortMode.None))
            {
                if (r == null || r is ParticleSystemRenderer)
                    continue;
                if (r.GetComponent<TextMesh>() != null) continue;
                string n = r.gameObject.name;
                if (n.StartsWith("Dinding") && plaster != null)
                {
                    if (r.sharedMaterial != plaster &&
                        r.sharedMaterial != clay &&
                        r.sharedMaterial != stucco)
                        r.sharedMaterial =
                            (n.Length % 3 == 0) ? clay :
                            (n.Length % 3 == 1) ? stucco : plaster;
                    continue;
                }
                if ((n == "AtapKotaTepi" || n.StartsWith("Atap")) &&
                    terra != null &&
                    r.sharedMaterial != null &&
                    r.sharedMaterial.name.Contains("Genteng"))
                {
                    r.sharedMaterial = terra;
                    continue;
                }
                // Balai kota + villa kota: atap oranye jenuh
                // diganti terracotta kusam / desaturasi.
                string anc = n;
                for (var par = r.transform.parent; par != null;
                     par = par.parent) anc += "|" + par.name;
                if ((anc.Contains("BalaiKota") ||
                     anc.Contains("RumahKotaP12")) &&
                    r.sharedMaterial != null &&
                    r.sharedMaterial.HasProperty("_BaseColor"))
                {
                    Color bc = r.sharedMaterial.GetColor("_BaseColor");
                    float sat = Mathf.Max(bc.r,
                        Mathf.Max(bc.g, bc.b)) -
                        Mathf.Min(bc.r, Mathf.Min(bc.g, bc.b));
                    if (sat > 0.30f && bc.r > 0.55f && bc.g < 0.55f &&
                        terra != null)
                    {
                        r.sharedMaterial = terra;
                        continue;
                    }
                }
                // Smoothness doff untuk material bangunan/kota:
                // clone per material sumber agar tidak mengubah
                // aset bersama (kaca/air/logam dikecualikan).
                var m = r.sharedMaterial;
                if (m == null || !m.HasProperty("_Smoothness"))
                    continue;
                string mn = m.name;
                if (mn.Contains("P12") || mn.Contains("Kaca") ||
                    mn.Contains("Air") || mn.Contains("Metal") ||
                    mn.Contains("Baja") || mn.Contains("Guardrail"))
                    continue;
                if (m.GetFloat("_Smoothness") > 0.28f &&
                    (n.StartsWith("Dinding") ||
                     n.StartsWith("Atap") ||
                     n.StartsWith("Rumah") ||
                     n.Contains("Villa") ||
                     n.Contains("WaliKota")))
                {
                    string key = "Doff_" + mn;
                    if (!_mats.TryGetValue(key, out var clone))
                    {
                        clone = new Material(m) { name = key };
                        clone.SetFloat("_Smoothness", 0.18f);
                        // Turunkan saturasi warna mencolok
                        // (atap oranye villa, kantor wali kota).
                        if (clone.HasProperty("_BaseColor"))
                        {
                            Color c = clone.GetColor("_BaseColor");
                            float grey = (c.r + c.g + c.b) / 3f;
                            c = Color.Lerp(c,
                                new Color(grey, grey, grey, c.a),
                                0.38f);
                            clone.SetColor("_BaseColor", c);
                        }
                        clone.enableInstancing = true;
                        _mats[key] = clone;
                    }
                    r.sharedMaterial = clone;
                }
            }
        }

        void FarmDetail()
        {
            foreach (var b in FindObjectsByType<BuildingBase>(
                         FindObjectsSortMode.None))
            {
                if (b == null) continue;
                string n = b.gameObject.name;
                if (!n.Contains("Farm")) continue;
                if (b.transform.Find("BedenganP12") != null)
                    continue;
                var holder = new GameObject("BedenganP12");
                holder.transform.SetParent(b.transform, false);
                // Bedengan tanah + tanaman hijau + pagar kayu
                // di sekeliling petak Farm (visual-only).
                var soil = new MeshBuilder();
                var crop = new MeshBuilder();
                var fence = new MeshBuilder();
                for (int row = 0; row < 5; row++)
                {
                    float zz = -7.2f + row * 3.6f;
                    soil.AddBox(new Vector3(0f, 0.32f, zz),
                        new Vector3(15f, 0.55f, 2.2f), 0f);
                    for (float xx = -6.5f; xx <= 6.5f; xx += 1.85f)
                        crop.AddCard(
                            new Vector3(xx, 1.85f, zz),
                            2.5f, 2.6f, row * 23f, 0f);
                }
                for (float xx = -9f; xx <= 9f; xx += 3f)
                {
                    fence.AddBox(new Vector3(xx, 0.85f, -9.4f),
                        new Vector3(0.24f, 1.7f, 0.24f), 0f);
                    fence.AddBox(new Vector3(xx, 0.85f, 9.4f),
                        new Vector3(0.24f, 1.7f, 0.24f), 0f);
                }
                for (float zz = -9f; zz <= 9f; zz += 3f)
                {
                    fence.AddBox(new Vector3(-9.4f, 0.85f, zz),
                        new Vector3(0.24f, 1.7f, 0.24f), 0f);
                    fence.AddBox(new Vector3(9.4f, 0.85f, zz),
                        new Vector3(0.24f, 1.7f, 0.24f), 0f);
                }
                fence.AddBox(new Vector3(0f, 1.35f, -9.4f),
                    new Vector3(19f, 0.18f, 0.18f), 0f);
                fence.AddBox(new Vector3(0f, 1.35f, 9.4f),
                    new Vector3(19f, 0.18f, 0.18f), 0f);
                MeshGo(holder.transform, "BedenganTanah", soil,
                    Res("Mat_P12_Dirt"));
                MeshGo(holder.transform, "TanamanBedengan", crop,
                    Res("Mat_P12_FoliageJacaranda"));
                MeshGo(holder.transform, "PagarFarm", fence,
                    ColorMat("Mat_P12_KayuPagar",
                        new Color(0.45f, 0.34f, 0.22f), 0.12f));
            }
        }

        void TidyUnlockMarkers()
        {
            var mgr = FindFirstObjectByType<TerritoryManager>();
            if (mgr == null || mgr.regions == null) return;
            for (int i = 0; i < mgr.regions.Length; i++)
            {
                var marker = mgr.regions[i].markerRoot;
                if (marker == null) continue;
                // Kecilkan + geser dari pusat agar tidak
                // menumpuk nama datar/pin bangunan.
                marker.transform.localScale =
                    Vector3.one * 0.55f;
                Vector3 p = marker.transform.position;
                p.x = Centers[i].x + Halves[i].x * 0.45f;
                p.z = Centers[i].y + Halves[i].y * 0.35f;
                marker.transform.position = p;
            }
        }

        void AerodromoDetail()
        {
            // Master2 D3: hangar/menara/pesawat/truk/peti =
            // MasterOverhaulVisual (model PBR). Di sini hanya
            // sembunyikan kotak polos lama kawasan aerodromo.
            if (_root.Find("AerodromoM2Clean") != null) return;
            var marker = new GameObject("AerodromoM2Clean");
            marker.transform.SetParent(_root, false);
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsSortMode.None))
            {
                if (t == null) continue;
                Vector3 p = t.position;
                if (p.x < 360f || p.x > 585f ||
                    p.z < -170f || p.z > 170f) continue;
                if (t.name != "Kontainer" && t.name != "Cube")
                    continue;
                var r = t.GetComponent<Renderer>();
                if (r == null || !r.enabled) continue;
                var b = r.bounds;
                if (b.size.x < 3.5f && b.size.z < 3.5f) continue;
                var m = r.sharedMaterial;
                bool plain = m == null ||
                    !m.HasProperty("_BaseMap") ||
                    m.GetTexture("_BaseMap") == null;
                if (plain) r.enabled = false;
            }
        }

        void LuxuryPlotDetail()
        {
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsSortMode.None))
            {
                if (t == null || t.name != "LahanDijual") continue;
                if (t.Find("DindingAdobeP12") != null) continue;
                // Sembunyikan pagar cokelat lama di dalam plot.
                foreach (var child in
                         t.GetComponentsInChildren<Transform>(true))
                {
                    if (child == t) continue;
                    if (child.name.Contains("Pagar") ||
                        child.name.Contains("TiangPagar"))
                        child.gameObject.SetActive(false);
                    var tm = child.GetComponent<TextMesh>();
                    if (tm != null)
                    {
                        tm.color = Color.white;
                        tm.fontStyle = FontStyle.Bold;
                    }
                }
                var holder = new GameObject("DindingAdobeP12");
                holder.transform.SetParent(t, false);
                var wall = new MeshBuilder();
                wall.AddBox(new Vector3(0f, 0.8f, -8f),
                    new Vector3(20f, 1.6f, 0.7f), 0f);
                wall.AddBox(new Vector3(0f, 0.8f, 8f),
                    new Vector3(20f, 1.6f, 0.7f), 0f);
                wall.AddBox(new Vector3(-10f, 0.8f, 0f),
                    new Vector3(0.7f, 1.6f, 16f), 0f);
                wall.AddBox(new Vector3(10f, 0.8f, 0f),
                    new Vector3(0.7f, 1.6f, 16f), 0f);
                MeshGo(holder.transform, "DindingAdobe", wall,
                    Res("Mat_P12_ClayPlaster"), true);
            }
        }

        // ------------------------------------------- mesh builder
        class MeshBuilder
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Vector3> _n = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>();
            readonly List<int> _t = new List<int>();

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh
                {
                    name = name,
                    indexFormat = IndexFormat.UInt32,
                };
                mesh.SetVertices(_v);
                mesh.SetNormals(_n);
                mesh.SetUVs(0, _uv);
                mesh.SetTriangles(_t, 0);
                mesh.RecalculateBounds();
                return mesh;
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                      Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud,
                      Vector3 normal)
            {
                int s = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
                for (int i = 0; i < 4; i++) _n.Add(normal);
                _uv.Add(ua); _uv.Add(ub); _uv.Add(uc); _uv.Add(ud);
                _t.Add(s); _t.Add(s + 1); _t.Add(s + 2);
                _t.Add(s); _t.Add(s + 2); _t.Add(s + 3);
            }

            public void AddTri(Vector3 a, Vector3 b, Vector3 c)
            {
                int s = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c);
                for (int i = 0; i < 3; i++) _n.Add(Vector3.up);
                _uv.Add(Vector2.zero); _uv.Add(Vector2.right);
                _uv.Add(Vector2.up);
                _t.Add(s); _t.Add(s + 1); _t.Add(s + 2);
            }

            public void AddGroundQuad(Vector3 a, Vector3 b,
                                      float width, float yLift,
                                      bool followTerrain = false)
            {
                Vector3 dir = b - a; dir.y = 0f;
                if (dir.sqrMagnitude < 0.001f) return;
                dir.Normalize();
                Vector3 perp = new Vector3(dir.z, 0f, -dir.x) *
                               (width * 0.5f);
                Vector3 p1 = a - perp, p2 = a + perp,
                        p3 = b + perp, p4 = b - perp;
                if (followTerrain)
                {
                    p1.y = Height12(p1.x, p1.z) + yLift;
                    p2.y = Height12(p2.x, p2.z) + yLift;
                    p3.y = Height12(p3.x, p3.z) + yLift;
                    p4.y = Height12(p4.x, p4.z) + yLift;
                }
                else
                {
                    p1.y = p2.y = p3.y = p4.y = yLift;
                }
                Quad(p1, p4, p3, p2, Vector2.zero, Vector2.up,
                     Vector2.one, Vector2.right, Vector3.up);
            }

            public void AddRibbon(List<Vector3> pts, float width,
                                  float yLift, bool followTerrain,
                                  float uvAlong)
            {
                AddRibbonVar(pts, i => width, yLift,
                             followTerrain, uvAlong);
            }

            public void AddRibbonVar(
                List<Vector3> pts, System.Func<int, float> widthAt,
                float yLift, bool followTerrain = false,
                float uvAlong = 0.08f)
            {
                if (pts == null || pts.Count < 2) return;
                int startIdx = _v.Count;
                float dist = 0f;
                int added = 0;
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector3 p = pts[i];
                    if (i > 0) dist += Vector3.Distance(pts[i - 1], p);

                    Vector3 prevDir = i > 0 ? (p - pts[i - 1]) : (pts[i + 1] - p);
                    Vector3 nextDir = i < pts.Count - 1 ? (pts[i + 1] - p) : prevDir;
                    prevDir.y = 0f; nextDir.y = 0f;
                    if (prevDir.sqrMagnitude > 0.0001f) prevDir.Normalize();
                    if (nextDir.sqrMagnitude > 0.0001f) nextDir.Normalize();
                    Vector3 dir = prevDir + nextDir;
                    if (dir.sqrMagnitude < 0.0001f) dir = nextDir.sqrMagnitude > 0.0001f ? nextDir : Vector3.forward;
                    dir.Normalize();

                    Vector3 perp = new Vector3(dir.z, 0f, -dir.x);
                    float hw = widthAt(i) * 0.5f;
                    Vector3 L = p - perp * hw;
                    Vector3 R = p + perp * hw;
                    if (followTerrain)
                    {
                        L.y = Height12(L.x, L.z) + yLift;
                        R.y = Height12(R.x, R.z) + yLift;
                    }
                    else
                    {
                        L.y = p.y + yLift;
                        R.y = p.y + yLift;
                    }

                    float v = dist * uvAlong;
                    _v.Add(L); _v.Add(R);
                    _n.Add(Vector3.up); _n.Add(Vector3.up);
                    _uv.Add(new Vector2(0f, v));
                    _uv.Add(new Vector2(1f, v));

                    if (added > 0)
                    {
                        int pL = startIdx + (added - 1) * 2;
                        int pR = pL + 1;
                        int cL = pL + 2;
                        int cR = pL + 3;
                        _t.Add(pL); _t.Add(cL); _t.Add(cR);
                        _t.Add(pL); _t.Add(cR); _t.Add(pR);
                    }
                    added++;
                }
            }

            public void AddDisc(Vector3 center, float radius, int seg)
            {
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i / (float)seg * Mathf.PI * 2f;
                    float a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                    Vector3 p0 = center + new Vector3(
                        Mathf.Cos(a0) * radius, 0f,
                        Mathf.Sin(a0) * radius);
                    Vector3 p1 = center + new Vector3(
                        Mathf.Cos(a1) * radius, 0f,
                        Mathf.Sin(a1) * radius);
                    AddTri(center, p1, p0);
                }
            }

            /// <summary>Disc mengikuti tinggi terrain per titik
            /// tepi (lantai hutan/oasis, yLift di atas tanah).</summary>
            public void AddDiscTerrain(float cx, float cz,
                float radius, float yLift, int seg)
            {
                var center = new Vector3(cx,
                    Height12(cx, cz) + yLift, cz);
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i / (float)seg * Mathf.PI * 2f;
                    float a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                    float x0 = cx + Mathf.Cos(a0) * radius;
                    float z0 = cz + Mathf.Sin(a0) * radius;
                    float x1 = cx + Mathf.Cos(a1) * radius;
                    float z1 = cz + Mathf.Sin(a1) * radius;
                    AddTri(center,
                        new Vector3(x1, Height12(x1, z1) + yLift, z1),
                        new Vector3(x0, Height12(x0, z0) + yLift, z0));
                }
            }

            public void AddRamp(Vector3 low, Vector3 high, float width)
            {
                Vector3 dir = high - low; dir.y = 0f;
                dir.Normalize();
                Vector3 perp = new Vector3(dir.z, 0f, -dir.x) *
                               (width * 0.5f);
                Quad(low - perp, high - perp, high + perp,
                     low + perp, Vector2.zero, Vector2.up,
                     Vector2.one, Vector2.right, Vector3.up);
            }

            public void AddBox(Vector3 center, Vector3 size, float yaw)
            {
                float rad = yaw * Mathf.Deg2Rad;
                Vector3 right = new Vector3(
                    Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
                Vector3 fwd = new Vector3(
                    Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                Vector3 up = Vector3.up;
                Vector3 hx = right * (size.x * 0.5f);
                Vector3 hy = up * (size.y * 0.5f);
                Vector3 hz = fwd * (size.z * 0.5f);
                // atas, bawah, depan, belakang, kanan, kiri
                Quad(center - hx + hy - hz, center - hx + hy + hz,
                     center + hx + hy + hz, center + hx + hy - hz,
                     Vector2.zero, Vector2.right, Vector2.one,
                     Vector2.up, up);
                Quad(center - hx - hy + hz, center - hx - hy - hz,
                     center + hx - hy - hz, center + hx - hy + hz,
                     Vector2.zero, Vector2.right, Vector2.one,
                     Vector2.up, -up);
                Quad(center - hx - hy + hz, center + hx - hy + hz,
                     center + hx + hy + hz, center - hx + hy + hz,
                     Vector2.zero, Vector2.up, Vector2.one,
                     Vector2.right, fwd);
                Quad(center + hx - hy - hz, center - hx - hy - hz,
                     center - hx + hy - hz, center + hx + hy - hz,
                     Vector2.zero, Vector2.up, Vector2.one,
                     Vector2.right, -fwd);
                Quad(center + hx - hy + hz, center + hx - hy - hz,
                     center + hx + hy - hz, center + hx + hy + hz,
                     Vector2.zero, Vector2.up, Vector2.one,
                     Vector2.right, right);
                Quad(center - hx - hy - hz, center - hx - hy + hz,
                     center - hx + hy + hz, center - hx + hy - hz,
                     Vector2.zero, Vector2.up, Vector2.one,
                     Vector2.right, -right);
            }

            public void AddCylinder(Vector3 a, Vector3 b,
                                    float radius, int seg)
            {
                Vector3 axis = (b - a).normalized;
                Vector3 side = Vector3.Cross(axis, Vector3.up);
                if (side.sqrMagnitude < 0.01f)
                    side = Vector3.Cross(axis, Vector3.right);
                side.Normalize();
                Vector3 side2 = Vector3.Cross(axis, side);
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i / (float)seg * Mathf.PI * 2f;
                    float a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                    Vector3 n0 = side * Mathf.Cos(a0) +
                                 side2 * Mathf.Sin(a0);
                    Vector3 n1 = side * Mathf.Cos(a1) +
                                 side2 * Mathf.Sin(a1);
                    Quad(a + n0 * radius, a + n1 * radius,
                         b + n1 * radius, b + n0 * radius,
                         new Vector2(i / (float)seg, 0f),
                         new Vector2((i + 1) / (float)seg, 0f),
                         new Vector2((i + 1) / (float)seg, 1f),
                         new Vector2(i / (float)seg, 1f),
                         (n0 + n1).normalized);
                }
            }

            /// <summary>Kartu daun alpha vertikal, normal ke
            /// atas agar pencahayaan lembut seperti kanopi.</summary>
            public void AddCard(Vector3 center, float width,
                                float height, float yaw, float tilt)
            {
                float rad = yaw * Mathf.Deg2Rad;
                Vector3 right = new Vector3(
                    Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
                float tr = tilt * Mathf.Deg2Rad;
                Vector3 up = new Vector3(
                    Mathf.Sin(rad) * Mathf.Sin(tr),
                    Mathf.Cos(tr),
                    Mathf.Cos(rad) * Mathf.Sin(tr));
                Vector3 hx = right * (width * 0.5f);
                Vector3 hy = up * (height * 0.5f);
                Quad(center - hx - hy, center + hx - hy,
                     center + hx + hy, center - hx + hy,
                     Vector2.zero, Vector2.right, Vector2.one,
                     Vector2.up, Vector3.up);
                // Sisi belakang (material dua sisi juga).
                Quad(center + hx - hy, center - hx - hy,
                     center - hx + hy, center + hx + hy,
                     Vector2.right, Vector2.zero, Vector2.up,
                     Vector2.one, Vector3.up);
            }

            public void AddCardTop(Vector3 center, float size,
                                   float yaw)
            {
                float rad = yaw * Mathf.Deg2Rad;
                Vector3 right = new Vector3(
                    Mathf.Cos(rad), 0f, -Mathf.Sin(rad));
                Vector3 fwd = new Vector3(
                    Mathf.Sin(rad), 0f, Mathf.Cos(rad));
                Vector3 hx = right * (size * 0.5f);
                Vector3 hz = fwd * (size * 0.5f);
                Quad(center - hx - hz, center - hx + hz,
                     center + hx + hz, center + hx - hz,
                     Vector2.zero, Vector2.up, Vector2.one,
                     Vector2.right, Vector3.up);
            }
        }
    }
}
