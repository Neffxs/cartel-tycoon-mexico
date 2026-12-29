using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>
    /// Peta kontinu Meksiko modern (runtime bootstrap, scene
    /// TIDAK disimpan ulang): 10 region jadi satu daratan tanpa
    /// sekat kotak. Batas region organik melengkung (superellipse
    /// + wobble spline) berupa decal garis putus-putus halus di
    /// permukaan tanah ala Cartel Tycoon PC: merah = rival/
    /// terkunci jauh, kuning = netral/siap beli (terkunci tapi
    /// bertetangga region pemain), hijau-biru = milik pemain.
    /// Penanda kotak lurus lama (BatasPutusBioma + pad grid)
    /// disembunyikan. 2 sungai berkelok dipertegas bantaran/
    /// busa/batu + jembatan di semua penyeberangan jalan,
    /// garis pantai alami diberi busa + karang.
    /// Jalan raya aspal utama PRE-BUILT (3 highway lama)
    /// dipertegas bahu gravel + garis tepi + guardrail + rambu,
    /// spur aspal hanya sampai gerbang region (lahan produksi
    /// pemain tetap kosong, pemain bangun jalan sendiri ke
    /// jalan utama) dan terdaftar ke RoadNetwork lewat
    /// SeedPrebuiltHighways (highway + spur luar zona).
    /// NPC lalu lintas visual (mobil sipil, patroli polisi,
    /// truk pemadam, truk kota) lalu-lalang di jalan utama:
    /// pool tetap, tanpa collider, culling jarak kamera.
    /// Cluster hutan lebat (mesh gabungan per material) +
    /// kota netral lebih padat di tepi jalan raya/sungai
    /// (mesh gabungan), material bangunan di-earthy-kan
    /// (doff, Smoothness 0,10-0,25), pohon scene lama
    /// diperbesar 1,8x. Gameplay/HUD/lokalisasi/SaveLoad/
    /// NavMesh tidak disentuh; region terkunci tetap digate
    /// TerritoryManager + palang gerbang visual.
    /// </summary>
    public class ContinuousMapMexico : MonoBehaviour
    {
        public static ContinuousMapMexico Instance { get; private set; }

        // Pusat + setengah zona 10 region (sama TerritoryManager).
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

        public static float HighwayNsX(float z) =>
            24f * Mathf.Sin(z * 0.0053f);
        public static float HighwayEwNorthZ(float x) =>
            174f + 18f * Mathf.Sin(x * 0.0053f);
        public static float HighwayEwSouthZ(float x) =>
            -174f + 18f * Mathf.Sin(x * 0.0053f + 1f);
        public static float RiverNorthZ(float x) =>
            210f + Mathf.Sin(x * 0.0067f) * 15f;
        public static float RiverSouthZ(float x) =>
            -210f + Mathf.Sin(x * 0.006f + 2f) * 15f;

        bool _applied;
        Transform _root;
        readonly Dictionary<string, Material> _mats =
            new Dictionary<string, Material>();
        readonly Dictionary<int, Material> _earthyCache =
            new Dictionary<int, Material>();
        Mesh _box, _cyl, _ball, _cone;
        readonly List<Renderer> _borderRenderers =
            new List<Renderer>();
        readonly List<Renderer> _ribbonRenderers =
            new List<Renderer>();
        readonly List<GameObject> _barriers = new List<GameObject>();
        string _stateSig = "";
        float _refreshTimer, _earthyTimer;
        int _fullScans;
        int _forestTrees, _townHouses, _borderDashes;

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
            if (FindFirstObjectByType<ContinuousMapMexico>() != null)
                return;
            new GameObject("ContinuousMapBootstrap")
                .AddComponent<ContinuousMapMexico>();
        }

        void Awake()
        {
            Instance = this;
            Apply();
        }

        void Start() => RefreshDynamic(true);

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            TickTraffic(dt);
            _refreshTimer -= Time.unscaledDeltaTime;
            if (_refreshTimer <= 0f)
            {
                _refreshTimer = 2f;
                RefreshDynamic(false);
            }
            _earthyTimer -= Time.unscaledDeltaTime;
            if (_earthyTimer <= 0f)
            {
                _earthyTimer = 6f;
                EarthyBuildingsOnly();
            }
        }

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        // -------------------------------------------- tinggi terrain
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
                best = Mathf.Min(best, Mathf.Sqrt(dx * dx + dz * dz));
            }
            return best;
        }

        static bool InsideAnyZone(float x, float z, float margin)
        {
            for (int i = 0; i < Centers.Length; i++)
                if (Mathf.Abs(x - Centers[i].x) <= Halves[i].x + margin &&
                    Mathf.Abs(z - Centers[i].y) <= Halves[i].y + margin)
                    return true;
            return false;
        }

        /// <summary>Patch15 TAHAP 2: tinggi terrain peta
        /// 1200, rumus IDENTIK SetupWorldMap1200.HeightAt
        /// (tanpa raycast). Dune Perlin 0,006x22 +
        /// 0,025x5 terpusat -0,5, rim Smooth(470,600)x35,
        /// canyon -5exp(-d2/200)+3exp(-(d-24)2/260),
        /// sungai Lerp(-4,5,h,Smooth(10,30,d)), highway
        /// h*=Smooth(9,27,dHwy), laut barat
        /// Lerp(-4,h,Smooth(-600,-558,x)), zona bangun
        /// h=0 mutlak. Rise Smooth(6,90,dOut)+basis 2,5
        /// dipertahankan agar tepi zona tidak bertebing
        /// vertikal.</summary>
        public static float HeightAt(float x, float z)
        {
            float dOut = DistOutsideZones(x, z);
            float rise = Smooth(6f, 90f, dOut);
            float dunes =
                (Mathf.PerlinNoise(x * 0.006f + 13f, z * 0.006f + 7f)
                 - 0.5f) * 22f +
                (Mathf.PerlinNoise(x * 0.025f + 3f, z * 0.025f + 9f)
                 - 0.5f) * 5f;
            float rim = Smooth(470f, 600f,
                Mathf.Max(Mathf.Abs(x), Mathf.Abs(z))) * 35f;
            float h = (dunes + rim + 2.5f) * rise;
            foreach (float cx in new[] { -300f, 300f, -195f, 195f })
            {
                float d = Mathf.Abs(x - cx -
                    Mathf.Sin(z * 0.0067f + cx) * 9f);
                if (dOut > 1f)
                {
                    h -= 5f * Mathf.Exp(-(d * d) / 200f);
                    h += 3f * Mathf.Exp(
                        -Mathf.Pow(d - 24f, 2f) / 260f);
                }
            }
            foreach (float rz in new[]
                     { RiverNorthZ(x), RiverSouthZ(x) })
            {
                float d = Mathf.Abs(z - rz);
                h = Mathf.Lerp(-4.5f, h, Smooth(10f, 30f, d));
            }
            float dHwy = Mathf.Min(Mathf.Abs(x - HighwayNsX(z)),
                Mathf.Min(Mathf.Abs(z - HighwayEwNorthZ(x)),
                          Mathf.Abs(z - HighwayEwSouthZ(x))));
            h *= Smooth(9f, 27f, dHwy);
            h = Mathf.Lerp(-4f, h, Smooth(-600f, -558f, x));
            if (dOut <= 0.01f) h = 0f;
            return h;
        }

        /// <summary>Patch15 TAHAP 2: bangun ulang mesh
        /// terrain Ground runtime (scene TIDAK disimpan):
        /// seg 240 = 241x241 vertex (>=200x200) dari
        /// HeightAt baru, RecalculateNormals, MeshCollider
        /// diperbarui ke mesh yang sama, _BumpScale 1,2
        /// bila material mendukung. Idempoten: mesh hasil
        /// tahap ini tidak dibangun ulang. Prompt12
        /// BuildTerrain memakai spesifikasi yang sama bila
        /// bootstrap-nya jalan sesudah kami.</summary>
        public static void RebuildTerrainRuntime()
        {
            var ground = GameObject.Find("Ground");
            if (ground == null) return;
            var mf = ground.GetComponent<MeshFilter>();
            if (mf == null) return;
            if (mf.sharedMesh != null &&
                mf.sharedMesh.name == "TerrainPeta1200_P15T2")
                return;
            const int seg = 240;
            const float size = 1200f;
            var verts = new Vector3[(seg + 1) * (seg + 1)];
            var uvs = new Vector2[verts.Length];
            var tris = new int[seg * seg * 6];
            for (int j = 0; j <= seg; j++)
            for (int i = 0; i <= seg; i++)
            {
                float x = -size * 0.5f + size * i / seg;
                float z = -size * 0.5f + size * j / seg;
                int idx = j * (seg + 1) + i;
                verts[idx] = new Vector3(x, HeightAt(x, z), z);
                uvs[idx] = new Vector2(i / (float)seg,
                                       j / (float)seg);
            }
            int t = 0;
            for (int j = 0; j < seg; j++)
            for (int i = 0; i < seg; i++)
            {
                int a = j * (seg + 1) + i, b = a + 1,
                    c = a + seg + 1, d = c + 1;
                tris[t++] = a; tris[t++] = c; tris[t++] = b;
                tris[t++] = b; tris[t++] = c; tris[t++] = d;
            }
            var mesh = new Mesh
            {
                name = "TerrainPeta1200_P15T2",
                indexFormat = UnityEngine.Rendering
                    .IndexFormat.UInt32,
            };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            mf.sharedMesh = mesh;
            var col = ground.GetComponent<MeshCollider>();
            if (col != null)
            {
                col.sharedMesh = null; // paksa rebuild collider
                col.sharedMesh = mesh;
            }
            var rend = ground.GetComponent<Renderer>();
            var mat = rend != null ? rend.sharedMaterial : null;
            if (mat != null && mat.HasProperty("_BumpScale"))
                mat.SetFloat("_BumpScale", 1.2f);
            Debug.Log("P15T2_TERRAIN_RUNTIME verts=" +
                      mesh.vertexCount + " tris=" +
                      mesh.triangles.Length / 3 +
                      " boundsY=" +
                      mesh.bounds.min.y.ToString("0.0") + ".." +
                      mesh.bounds.max.y.ToString("0.0") +
                      " collider=" + (col != null));
        }

        // ------------------------------------------------ material
        Material Mat(string name, Color c, float smooth = 0.16f,
                     float metallic = 0f, bool emission = false,
                     float alpha = 1f)
        {
            if (_mats.TryGetValue(name, out var m)) return m;
            m = new Material(Shader.Find(
                "Universal Render Pipeline/Lit")) { name = name };
            var col = c; col.a = alpha;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Cull", 0f); // decal/ribbon dua sisi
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
                m.SetColor("_EmissionColor", c * 0.55f);
                m.EnableKeyword("_EMISSION");
            }
            m.enableInstancing = true;
            _mats[name] = m;
            return m;
        }

        Material BorderMat(int state) => state switch
        {
            // 0 milik pemain hijau-biru, 1 siap beli kuning,
            // 2 rival/terkunci merah.
            // Dash putus-putus transparan alpha 0,30,
            // tanpa emission (permintaan Dixky).
            0 => Mat("Mat_BatasPemain",
                     new Color(0.10f, 0.55f, 0.38f),
                     0.3f, 0f, false, 0.30f),
            1 => Mat("Mat_BatasSiapBeli",
                     new Color(0.92f, 0.72f, 0.20f),
                     0.3f, 0f, false, 0.32f),
            _ => Mat("Mat_BatasRival",
                     new Color(0.80f, 0.26f, 0.20f),
                     0.3f, 0f, false, 0.28f),
        };

        // Patch15 1B: bukan tint full-region (overdraw),
        // hanya ribbon tipis di dalam border, alpha 0,08.
        Material RibbonMat(int state) => state switch
        {
            0 => Mat("Mat_RibbonBatasPemain",
                     new Color(0.16f, 0.78f, 0.55f),
                     0.1f, 0f, false, 0.08f),
            1 => Mat("Mat_RibbonBatasSiapBeli",
                     new Color(0.98f, 0.78f, 0.18f),
                     0.1f, 0f, false, 0.08f),
            _ => Mat("Mat_RibbonBatasRival",
                     new Color(0.88f, 0.24f, 0.18f),
                     0.1f, 0f, false, 0.08f),
        };

        // --------------------------------------------------- apply
        /// <summary>Bangun semua lapisan kontinu (juga foto).</summary>
        public void Apply()
        {
            if (_applied) return;
            _applied = true;
            BuildSharedMeshes();
            var rootGo = new GameObject("ContinuousMapProps");
            rootGo.transform.SetParent(transform, false);
            _root = rootGo.transform;

            // Patch15 TAHAP 2: terrain kontur baru dulu,
            // agar hutan/kota tepi/batas duduk di HeightAt
            // yang sama dengan mesh yang terlihat.
            RebuildTerrainRuntime();

            // Jalan utama + spur luar zona terdaftar kurir.
            RoadNetwork.SeedPrebuiltHighways();

            BuildOrganicBorders(_root);
            BuildRiversAndCoast(_root);
            RestyleHighways();
            BuildHighwayDetail(_root);
            BuildSpursAndGates(_root);
            BuildForest(_root);
            BuildRoadsideTowns(_root);
            BuildTraffic(_root);
            RefreshDynamic(true);

            var culling = FindFirstObjectByType<PropCullingManager>();
            if (culling != null)
            {
                var cullRoot = _root.Find("KontinuCull");
                if (cullRoot != null) culling.RegisterRoot(cullRoot);
            }
            Debug.Log("PETA_KONTINU borderDash=" + _borderDashes +
                      " hutanPohon=" + _forestTrees +
                      " rumahKotaTepi=" + _townHouses +
                      " npcKendaraan=" + _vehicles.Count +
                      " roadSeeded=" + RoadNetwork.SeededTileCount +
                      " roadTotal=" + RoadNetwork.TileCount);
        }

        Transform CullRoot()
        {
            var t = _root.Find("KontinuCull");
            if (t != null) return t;
            var go = new GameObject("KontinuCull");
            go.transform.SetParent(_root, false);
            return go.transform;
        }

        /// <summary>Sembunyikan penanda kotak lama, samakan warna
        /// batas/palang dengan status region, earthy + pohon 1,8x.
        /// Idempoten, dipanggil berkala (bootstrap lain bisa
        /// jalan sesudah kami).</summary>
        public void RefreshDynamic(bool full)
        {
            HideSquareMarkers();
            UpdateBorderStates();
            ScaleSceneTrees();
            if (full || _fullScans < 3)
            {
                _fullScans++;
                EarthyScan(null);
            }
        }

        void HideSquareMarkers()
        {
            // Patch15 1B: rangka kotak lama di borderRoot region
            // disembunyikan di sini (dulu tugas
            // BiomeMexico.RestyleBorders yang kini tidak
            // dipanggil); batas organik + ribbon menggantikannya,
            // jadi border tidak dobel. API TerritoryManager
            // hanya dibaca, tidak diubah.
            var mgr = FindFirstObjectByType<TerritoryManager>();
            if (mgr != null && mgr.regions != null)
                foreach (var region in mgr.regions)
                {
                    if (region.borderRoot == null) continue;
                    foreach (Transform ch in
                             region.borderRoot.transform)
                        if (ch.gameObject.activeSelf)
                            ch.gameObject.SetActive(false);
                }
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (t.name == "BatasPutusBioma" && t.gameObject.activeSelf)
                    t.gameObject.SetActive(false);
                else if (t.name.StartsWith("Pad_") &&
                         t.gameObject.activeSelf)
                    t.gameObject.SetActive(false);
                // Ribbon jalan tanah cabang lama ke pusat region:
                // lahan produksi kosong, spur aspal baru hanya
                // sampai gerbang. Tile jalan pemain bernama
                // Jalan_<x>_<y> (angka) tidak disentuh.
                else if (t.name.StartsWith("Jalan_") &&
                         t.name.Contains(" ") &&
                         t.gameObject.activeSelf)
                    t.gameObject.SetActive(false);
            }
        }

        // ------------------------------------------ batas organik
        /// <summary>Titik perimeter organik region: superellipse
        /// membulat + wobble spline, dijepit daratan/pantai.</summary>
        static Vector2 BorderPoint(int region, float theta)
        {
            Vector2 c = Centers[region];
            float rx = Halves[region].x + 17f;
            float rz = Halves[region].y + 17f;
            float cos = Mathf.Cos(theta), sin = Mathf.Sin(theta);
            const float p = 3.1f;
            float ex = Mathf.Sign(cos) *
                       Mathf.Pow(Mathf.Abs(cos), 2f / p);
            float ez = Mathf.Sign(sin) *
                       Mathf.Pow(Mathf.Abs(sin), 2f / p);
            float wob = 1f + 0.075f * Mathf.Sin(3f * theta +
                            region * 1.7f) +
                        0.045f * Mathf.Sin(7f * theta +
                            region * 0.9f + 2f);
            float x = c.x + ex * rx * wob;
            float z = c.y + ez * rz * wob;
            x = Mathf.Clamp(x, -585f, 585f);
            z = Mathf.Clamp(z, -585f, 585f);
            float coast = BiomeMexico.CoastX(z) + 10f;
            if (x < coast) x = coast;
            return new Vector2(x, z);
        }

        void BuildOrganicBorders(Transform root)
        {
            var holder = new GameObject("BatasOrganikKontinu");
            holder.transform.SetParent(root, false);
            for (int i = 0; i < Centers.Length; i++)
            {
                // Sampel perimeter rapat, lalu dash per busur.
                const int N = 720;
                var pts = new Vector2[N];
                for (int k = 0; k < N; k++)
                    pts[k] = BorderPoint(i, k / (float)N *
                                         Mathf.PI * 2f);
                var mb = new MeshBuilder();
                float acc = 0f, nextDash = 0f;
                for (int k = 0; k < N; k++)
                {
                    Vector2 a = pts[k], b = pts[(k + 1) % N];
                    float seg = Vector2.Distance(a, b);
                    acc += seg;
                    if (acc < nextDash) continue;
                    nextDash = acc + 26f; // dash 10 + celah 16
                    Vector2 dir = (b - a).normalized;
                    Vector2 mid = a + dir * 5f;
                    // Dash tidak menyeberang highway/sungai:
                    // decal terputus alami di koridor jalan.
                    if (NearHighway(mid.x, mid.y, 9f)) continue;
                    if (Mathf.Abs(mid.y - RiverNorthZ(mid.x)) < 13f ||
                        Mathf.Abs(mid.y - RiverSouthZ(mid.x)) < 13f)
                        continue;
                    Vector2 end = a + dir * 10f;
                    mb.AddGroundQuad(
                        new Vector3(a.x, 0f, a.y),
                        new Vector3(end.x, 0f, end.y), 1.2f, 0.42f);
                    _borderDashes++;
                }
                var go = new GameObject("BatasOrganik_" + i);
                go.transform.SetParent(holder.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh =
                    mb.ToMesh("BatasOrganik" + i);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = BorderMat(2);
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                _borderRenderers.Add(r);

                // Patch15 1B: ribbon tipis (lebar 7 m) tepat di
                // dalam border menggantikan TintOrganik
                // full-region; tidak ada bidang transparan luas.
                var tb = new MeshBuilder();
                const int M = 288;
                const float ribbonW = 4f;
                Vector2 cen = Centers[i];
                Vector3 Outer(int k)
                {
                    Vector2 q = BorderPoint(i, k / (float)M *
                                            Mathf.PI * 2f);
                    return new Vector3(q.x,
                        HeightAt(q.x, q.y) + 0.18f, q.y);
                }
                Vector3 Inner(int k)
                {
                    Vector2 q = BorderPoint(i, k / (float)M *
                                            Mathf.PI * 2f);
                    Vector2 inw = (cen - q).normalized * ribbonW;
                    Vector2 r = q + inw;
                    return new Vector3(r.x,
                        HeightAt(r.x, r.y) + 0.18f, r.y);
                }
                for (int k = 0; k < M; k++)
                {
                    if (k % 6 >= 3) continue; // ribbon ikut putus-putus
                    Vector3 oa = Outer(k), ob = Outer(k + 1);
                    Vector3 mid = (oa + ob) * 0.5f;
                    if (NearHighway(mid.x, mid.z, 9f)) continue;
                    if (Mathf.Abs(mid.z - RiverNorthZ(mid.x)) < 13f ||
                        Mathf.Abs(mid.z - RiverSouthZ(mid.x)) < 13f)
                        continue;
                    Vector3 ia = Inner(k), ib = Inner(k + 1);
                    tb.AddTri(oa, ia, ob);
                    tb.AddTri(ob, ia, ib);
                }
                var tgo = new GameObject("RibbonBatas_" + i);
                tgo.transform.SetParent(holder.transform, false);
                tgo.AddComponent<MeshFilter>().sharedMesh =
                    tb.ToMesh("RibbonBatas" + i);
                var tr = tgo.AddComponent<MeshRenderer>();
                tr.sharedMaterial = RibbonMat(2);
                tr.shadowCastingMode = ShadowCastingMode.Off;
                tr.receiveShadows = false;
                _ribbonRenderers.Add(tr);
            }
        }

        static bool NearHighway(float x, float z, float dist) =>
            Mathf.Abs(x - HighwayNsX(z)) < dist ||
            Mathf.Abs(z - HighwayEwNorthZ(x)) < dist ||
            Mathf.Abs(z - HighwayEwSouthZ(x)) < dist;

        /// <summary>0 pemain, 1 siap beli, 2 rival/terkunci.</summary>
        int RegionState(int i, TerritoryManager mgr)
        {
            if (mgr == null || mgr.regions == null ||
                i >= mgr.regions.Length)
                return Centers[i] == new Vector2(-150f, 0f) ? 0 : 2;
            if (mgr.regions[i].unlocked) return 0;
            for (int j = 0; j < mgr.regions.Length; j++)
            {
                if (!mgr.regions[j].unlocked) continue;
                if (Vector2.Distance(Centers[i], Centers[j]) < 445f)
                    return 1;
            }
            return 2;
        }

        void UpdateBorderStates()
        {
            var mgr = FindFirstObjectByType<TerritoryManager>();
            string sig = "";
            var states = new int[Centers.Length];
            for (int i = 0; i < Centers.Length; i++)
            {
                states[i] = RegionState(i, mgr);
                sig += states[i];
            }
            if (sig == _stateSig) return;
            _stateSig = sig;
            for (int i = 0; i < Centers.Length; i++)
            {
                if (i < _borderRenderers.Count &&
                    _borderRenderers[i] != null)
                    _borderRenderers[i].sharedMaterial =
                        BorderMat(states[i]);
                if (i < _ribbonRenderers.Count &&
                    _ribbonRenderers[i] != null)
                    _ribbonRenderers[i].sharedMaterial =
                        RibbonMat(states[i]);
                if (i < _barriers.Count && _barriers[i] != null)
                    _barriers[i].SetActive(states[i] != 0);
            }
            Debug.Log("PETA_KONTINU_STATE " + sig +
                      " (0=pemain 1=siapBeli 2=rival)");
        }

        // ------------------------------------- sungai + pantai
        void BuildRiversAndCoast(Transform root)
        {
            var holder = new GameObject("SungaiPantaiKontinu");
            holder.transform.SetParent(root, false);
            var water = Mat("Mat_SungaiKontinu",
                new Color(0.16f, 0.52f, 0.60f), 0.55f);
            var bank = Mat("Mat_BantaranKontinu",
                new Color(0.55f, 0.50f, 0.34f), 0.08f);
            var foam = Mat("Mat_BusaKontinu",
                new Color(0.92f, 0.96f, 0.94f), 0.2f,
                0f, false, 0.75f);
            foreach (bool north in new[] { true, false })
            {
                var pts = new List<Vector3>();
                for (float x = -585f; x <= 595f; x += 15f)
                {
                    float z = north ? RiverNorthZ(x)
                                    : RiverSouthZ(x);
                    pts.Add(new Vector3(x, -0.95f, z));
                }
                Ribbon(holder.transform,
                    north ? "SungaiKontinuUtara"
                          : "SungaiKontinuSelatan",
                    pts, 21f, water, 0f);
                // Bantaran pasir-lumpur + garis busa tepi.
                Ribbon(holder.transform, "BantaranSungai",
                    OffsetPts(pts, 13.5f), 6f, bank, 0.55f);
                Ribbon(holder.transform, "BantaranSungai",
                    OffsetPts(pts, -13.5f), 6f, bank, 0.55f);
                Ribbon(holder.transform, "BusaSungai",
                    OffsetPts(pts, 9.6f), 1.3f, foam, 1.12f);
                Ribbon(holder.transform, "BusaSungai",
                    OffsetPts(pts, -9.6f), 1.3f, foam, 1.12f);
            }
            // Busa + karang garis pantai alami.
            var coastPts = new List<Vector3>();
            for (float z = -595f; z <= 595f; z += 15f)
                coastPts.Add(new Vector3(BiomeMexico.CoastX(z) - 3f,
                                         0.18f, z));
            Ribbon(holder.transform, "BusaPantaiKontinu",
                coastPts, 3.2f, foam, 0f);
            var rockMb = new MeshBuilder();
            var rng = new System.Random(777);
            for (int i = 0; i < 90; i++)
            {
                float z = (float)(rng.NextDouble() * 2 - 1) * 580f;
                float x = BiomeMexico.CoastX(z) - 4f -
                          (float)rng.NextDouble() * 16f;
                float s = 1.2f + (float)rng.NextDouble() * 2.6f;
                rockMb.AddBall(new Vector3(x, -0.7f, z),
                    new Vector3(s, s * 0.55f, s * 0.8f),
                    rng.Next(0, 360));
            }
            // Batu bantaran sungai.
            for (int i = 0; i < 130; i++)
            {
                float x = (float)(rng.NextDouble() * 2 - 1) * 580f;
                bool north = rng.Next(0, 2) == 0;
                float rz = north ? RiverNorthZ(x) : RiverSouthZ(x);
                float side = rng.Next(0, 2) == 0 ? 1f : -1f;
                float z = rz + side * (11f +
                    (float)rng.NextDouble() * 5f);
                if (NearHighway(x, z, 12f)) continue;
                float s = 0.7f + (float)rng.NextDouble() * 1.7f;
                rockMb.AddBall(new Vector3(x,
                    HeightAt(x, z) + s * 0.18f, z),
                    new Vector3(s, s * 0.6f, s * 0.85f),
                    rng.Next(0, 360));
            }
            MeshGo(holder.transform, "KarangBantaran", rockMb,
                Mat("Mat_BatuKontinu",
                    new Color(0.52f, 0.50f, 0.46f), 0.12f));
            // Rumpun alang-alang bantaran (kerucut hijau zaitun).
            var reedMb = new MeshBuilder();
            for (int i = 0; i < 240; i++)
            {
                float x = (float)(rng.NextDouble() * 2 - 1) * 580f;
                bool north = rng.Next(0, 2) == 0;
                float rz = north ? RiverNorthZ(x) : RiverSouthZ(x);
                float side = rng.Next(0, 2) == 0 ? 1f : -1f;
                float z = rz + side * (10.5f +
                    (float)rng.NextDouble() * 4f);
                if (NearHighway(x, z, 11f)) continue;
                float h = 1.8f + (float)rng.NextDouble() * 1.6f;
                reedMb.AddCone(new Vector3(x,
                    HeightAt(x, z) + h * 0.5f, z),
                    1.5f, h, rng.Next(0, 360));
            }
            MeshGo(holder.transform, "AlangBantaran", reedMb,
                Mat("Mat_AlangKontinu",
                    new Color(0.36f, 0.50f, 0.26f), 0.1f));
        }

        static List<Vector3> OffsetPts(List<Vector3> pts, float off)
        {
            var outPts = new List<Vector3>(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 a = pts[Mathf.Max(0, i - 1)];
                Vector3 b = pts[Mathf.Min(pts.Count - 1, i + 1)];
                Vector3 dir = (b - a); dir.y = 0f;
                dir.Normalize();
                Vector3 perp = new Vector3(dir.z, 0f, -dir.x);
                outPts.Add(pts[i] + perp * off);
            }
            return outPts;
        }

        /// <summary>Ribbon highway timur-barat lama winding-nya
        /// terbalik (normal ke bawah) sehingga aspalnya hilang/
        /// tan dari atas. Paksa material aspal dua sisi gelap
        /// + marka tengah putus-putus kuning di 3 highway.</summary>
        void RestyleHighways()
        {
            var asphalt = Mat("Mat_AspalJalanRaya",
                new Color(0.20f, 0.20f, 0.22f), 0.18f);
            int done = 0;
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsSortMode.None))
            {
                if (t.name != "HighwayUtaraSelatan" &&
                    t.name != "HighwayTimurBaratUtara" &&
                    t.name != "HighwayTimurBaratSelatan")
                    continue;
                var r = t.GetComponent<Renderer>();
                if (r == null) continue;
                r.sharedMaterial = asphalt;
                done++;
            }
            // Marka tengah putus-putus.
            var dashMb = new MeshBuilder();
            foreach (var route in HighwayRoutes())
            {
                float acc = 0f;
                for (int i = 1; i < route.Count; i++)
                {
                    acc += Vector3.Distance(route[i - 1], route[i]);
                    if (acc < 24f) continue;
                    acc = 0f;
                    Vector3 dir = route[i] - route[i - 1];
                    dir.y = 0f; dir.Normalize();
                    Vector3 a = route[i] - dir * 5f;
                    Vector3 b = route[i] + dir * 5f;
                    if (Mathf.Abs(a.z - RiverNorthZ(a.x)) < 24f &&
                        Mathf.Abs(a.x) < 40f) continue;
                    if (Mathf.Abs(a.z - RiverSouthZ(a.x)) < 24f &&
                        Mathf.Abs(a.x) < 40f) continue;
                    dashMb.AddGroundQuad(
                        new Vector3(a.x, 0f, a.z),
                        new Vector3(b.x, 0f, b.z), 0.45f, 0.40f);
                }
            }
            MeshGo(_root, "MarkaTengahJalanRaya", dashMb,
                Mat("Mat_MarkaKuning",
                    new Color(0.90f, 0.72f, 0.20f), 0.25f));
            Debug.Log("PETA_KONTINU_HIGHWAY aspalDuaSisi=" + done);
        }

        // --------------------------------------- jalan raya utama
        void BuildHighwayDetail(Transform root)
        {
            var holder = new GameObject("JalanRayaKontinu");
            holder.transform.SetParent(root, false);
            var gravel = Mat("Mat_BahuJalan",
                new Color(0.62f, 0.54f, 0.42f), 0.06f);
            var edge = Mat("Mat_GarisTepi",
                new Color(0.90f, 0.88f, 0.80f), 0.25f);
            var routes = HighwayRoutes();
            foreach (var route in routes)
            {
                // Bahu gravel hanya di luar aspal (dua strip),
                // tidak menutupi permukaan jalan raya.
                Ribbon(holder.transform, "BahuJalanRaya",
                    OffsetPts(route, 7.8f), 3.4f, gravel, 0.06f,
                    true);
                Ribbon(holder.transform, "BahuJalanRaya",
                    OffsetPts(route, -7.8f), 3.4f, gravel, 0.06f,
                    true);
                Ribbon(holder.transform, "GarisTepiJalan",
                    OffsetPts(route, 5.4f), 0.4f, edge, 0.34f);
                Ribbon(holder.transform, "GarisTepiJalan",
                    OffsetPts(route, -5.4f), 0.4f, edge, 0.34f);
            }
            // Guardrail + tiang reflektor berkala di tepi jalan.
            var railMb = new MeshBuilder();
            var postMb = new MeshBuilder();
            foreach (var route in routes)
            {
                float acc = 0f;
                for (int i = 1; i < route.Count; i++)
                {
                    acc += Vector3.Distance(route[i - 1], route[i]);
                    if (acc < 55f) continue;
                    acc = 0f;
                    Vector3 p = route[i];
                    Vector3 dir = (route[i] - route[i - 1]);
                    dir.y = 0f; dir.Normalize();
                    Vector3 perp = new Vector3(dir.z, 0f, -dir.x);
                    float yaw = Mathf.Atan2(dir.x, dir.z) *
                                Mathf.Rad2Deg;
                    foreach (float side in new[] { 1f, -1f })
                    {
                        Vector3 q = p + perp * side * 7.6f;
                        if (InsideAnyZone(q.x, q.z, -6f)) continue;
                        float gy = HeightAt(q.x, q.z);
                        postMb.AddBox(new Vector3(q.x, gy + 0.55f, q.z),
                            new Vector3(0.22f, 1.1f, 0.22f), yaw);
                        railMb.AddBox(new Vector3(q.x, gy + 0.95f, q.z),
                            new Vector3(0.14f, 0.42f, 26f), yaw);
                    }
                }
            }
            MeshGo(CullRoot(), "GuardrailJalan", railMb,
                Mat("Mat_Guardrail",
                    new Color(0.62f, 0.64f, 0.66f), 0.35f, 0.55f));
            MeshGo(CullRoot(), "TiangGuardrail", postMb,
                Mat("Mat_TiangJalan",
                    new Color(0.38f, 0.36f, 0.34f), 0.2f, 0.3f));
            // Rambu hijau jalan raya Meksiko di persimpangan.
            HighwaySign(holder.transform,
                new Vector3(16f, 0f, 150f), "MEXICO 15");
            HighwaySign(holder.transform,
                new Vector3(-18f, 0f, -150f), "SINALOA");
            HighwaySign(holder.transform,
                new Vector3(60f, 0f, HighwayEwNorthZ(60f) + 11f),
                "FRONTERA");
            HighwaySign(holder.transform,
                new Vector3(-70f, 0f, HighwayEwSouthZ(-70f) - 11f),
                "COSTA");
            HighwaySign(holder.transform,
                new Vector3(14f, 0f, 470f), "ADUANA");
            HighwaySign(holder.transform,
                new Vector3(-470f, 0f, HighwayEwNorthZ(-470f) + 11f),
                "PUERTO");
        }

        void HighwaySign(Transform parent, Vector3 pos, string text)
        {
            var go = new GameObject("RambuJalan_" + text);
            go.transform.SetParent(parent, false);
            float gy = HeightAt(pos.x, pos.z);
            go.transform.position = new Vector3(pos.x, gy, pos.z);
            go.transform.rotation = Quaternion.Euler(0f, 45f, 0f);
            var steel = Mat("Mat_TiangJalan",
                new Color(0.38f, 0.36f, 0.34f), 0.2f, 0.3f);
            Part(go.transform, _cyl, "TiangRambu",
                new Vector3(-2.4f, 2.6f, 0f),
                new Vector3(0.22f, 5.2f, 0.22f), steel);
            Part(go.transform, _cyl, "TiangRambu",
                new Vector3(2.4f, 2.6f, 0f),
                new Vector3(0.22f, 5.2f, 0.22f), steel);
            Part(go.transform, _box, "PapanRambu",
                new Vector3(0f, 5.6f, 0f),
                new Vector3(7.6f, 2.5f, 0.22f),
                Mat("Mat_RambuHijau",
                    new Color(0.10f, 0.38f, 0.26f), 0.25f));
            var textGo = new GameObject("TeksRambu");
            textGo.transform.SetParent(go.transform, false);
            textGo.transform.localPosition =
                new Vector3(0f, 5.6f, -0.18f);
            // Patch15 1.5: TextMesh terbaca dari sisi -Z
            // lokal (menghadap jalan/kamera selatan);
            // rotasi 180 lama membuatnya mirrored.
            textGo.transform.localRotation =
                Quaternion.identity;
            var tm = textGo.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = 0.16f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = Color.white;
        }

        static List<List<Vector3>> HighwayRoutes()
        {
            var ns = new List<Vector3>();
            for (float z = -595f; z <= 595f; z += 17f)
                ns.Add(new Vector3(HighwayNsX(z), 0f, z));
            var ewn = new List<Vector3>();
            var ews = new List<Vector3>();
            for (float x = -595f; x <= 595f; x += 17f)
            {
                ewn.Add(new Vector3(x, 0f, HighwayEwNorthZ(x)));
                ews.Add(new Vector3(x, 0f, HighwayEwSouthZ(x)));
            }
            return new List<List<Vector3>> { ns, ewn, ews };
        }

        // --------------------------- spur gerbang + jembatan spur
        void BuildSpursAndGates(Transform root)
        {
            var holder = new GameObject("SpurGerbangKontinu");
            holder.transform.SetParent(root, false);
            var asphalt = Mat("Mat_AspalKontinu",
                new Color(0.21f, 0.21f, 0.23f), 0.18f);
            var edge = Mat("Mat_GarisTepi",
                new Color(0.90f, 0.88f, 0.80f), 0.25f);
            for (int i = 0; i < Centers.Length; i++)
            {
                Vector2 c = Centers[i];
                Vector3 from = new Vector3(c.x, 0f, c.y);
                Vector3 to = Mathf.Abs(c.y) < 10f
                    ? new Vector3(HighwayNsX(c.y), 0f, c.y)
                    : new Vector3(c.x, 0f, c.y > 0
                        ? HighwayEwNorthZ(c.x)
                        : HighwayEwSouthZ(c.x));
                // Polyline sama rumus konektor lama, tetapi
                // hanya potongan DI LUAR zona bangun yang
                // dibangun: lahan pemain kosong tanpa cabang.
                var pts = new List<Vector3>();
                for (int k = 0; k <= 40; k++)
                {
                    float f = k / 40f;
                    Vector3 p = Vector3.Lerp(from, to, f);
                    p.x += Mathf.Sin(f * 8f * 1.1f + c.x) * 3f *
                           Mathf.Sin(f * Mathf.PI);
                    pts.Add(p);
                }
                // Segmen luar zona bisa terputus (spur Costa/
                // Sierra melewati region tetangga): bangun per
                // run kontigu, jangan sambung melintasi zona.
                var outside = new List<Vector3>();
                var runs = new List<List<Vector3>>();
                var run = new List<Vector3>();
                Vector3 gate = to;
                bool gateFound = false;
                foreach (var p in pts)
                {
                    bool inside = InsideAnyZone(p.x, p.z, 5f);
                    // Spur Paso/Rio menyatu highway sebelum
                    // sungai: jangan gambar garis melayang di air.
                    if (Mathf.Abs(p.x - HighwayNsX(p.z)) < 38f &&
                        (Mathf.Abs(p.z - RiverNorthZ(p.x)) < 16f ||
                         Mathf.Abs(p.z - RiverSouthZ(p.x)) < 16f))
                        inside = true;
                    if (!inside)
                    {
                        if (!gateFound) { gate = p; gateFound = true; }
                        outside.Add(p);
                        run.Add(p);
                    }
                    else if (run.Count > 0)
                    {
                        runs.Add(run);
                        run = new List<Vector3>();
                    }
                }
                if (run.Count > 0) runs.Add(run);
                foreach (var seg in runs)
                {
                    if (seg.Count < 2) continue;
                    Ribbon(holder.transform, "SpurAspal_" + i,
                        seg, 8.5f, asphalt, 0.30f, true);
                    Ribbon(holder.transform, "GarisSpur",
                        OffsetPts(seg, 3.7f), 0.35f, edge, 0.42f);
                    Ribbon(holder.transform, "GarisSpur",
                        OffsetPts(seg, -3.7f), 0.35f, edge, 0.42f);
                    Ribbon(holder.transform, "MarkaTengahSpur",
                        seg, 0.35f,
                        Mat("Mat_MarkaKuning",
                            new Color(0.90f, 0.72f, 0.20f), 0.25f),
                        0.44f);
                }
                // Jembatan bila spur menyeberang sungai.
                for (int k = 1; k < outside.Count; k++)
                {
                    foreach (bool north in new[] { true, false })
                    {
                        float rzA = north
                            ? RiverNorthZ(outside[k - 1].x)
                            : RiverSouthZ(outside[k - 1].x);
                        float rzB = north
                            ? RiverNorthZ(outside[k].x)
                            : RiverSouthZ(outside[k].x);
                        if ((outside[k - 1].z - rzA) *
                            (outside[k].z - rzB) < 0f)
                        {
                            Vector3 mid = (outside[k - 1] +
                                           outside[k]) * 0.5f;
                            // Spur Paso/Rio berdempetan jembatan
                            // highway NS: jangan dobel.
                            if (Mathf.Abs(mid.x -
                                    HighwayNsX(mid.z)) < 38f)
                                continue;
                            mid.z = north ? RiverNorthZ(mid.x)
                                          : RiverSouthZ(mid.x);
                            BuildBridgeVisual(holder.transform,
                                mid, 0f, 10f);
                        }
                    }
                }
                // Gerbang region: tiang + palang (terkunci).
                Vector3 dir = (to - from); dir.y = 0f;
                dir.Normalize();
                Vector3 perp = new Vector3(dir.z, 0f, -dir.x);
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                var gateGo = new GameObject("GerbangRegion_" + i);
                gateGo.transform.SetParent(holder.transform, false);
                gateGo.transform.position = gate;
                gateGo.transform.rotation =
                    Quaternion.Euler(0f, yaw, 0f);
                var postMat = Mat("Mat_GerbangBaja",
                    new Color(0.30f, 0.32f, 0.34f), 0.3f, 0.5f);
                Part(gateGo.transform, _box, "TiangGerbang",
                    new Vector3(-5.2f, 2.4f, 0f),
                    new Vector3(0.55f, 4.8f, 0.55f), postMat);
                Part(gateGo.transform, _box, "TiangGerbang",
                    new Vector3(5.2f, 2.4f, 0f),
                    new Vector3(0.55f, 4.8f, 0.55f), postMat);
                Part(gateGo.transform, _box, "PosGerbang",
                    new Vector3(7.4f, 1.7f, 0f),
                    new Vector3(3.2f, 3.4f, 3.2f),
                    Mat("Mat_PosGerbang",
                        new Color(0.88f, 0.82f, 0.70f), 0.18f));
                Part(gateGo.transform, _box, "AtapPosGerbang",
                    new Vector3(7.4f, 3.6f, 0f),
                    new Vector3(3.8f, 0.35f, 3.8f),
                    Mat("Mat_AtapTerakota",
                        new Color(0.58f, 0.32f, 0.22f), 0.16f));
                var barrier = new GameObject("PalangGerbang_" + i);
                barrier.transform.SetParent(gateGo.transform, false);
                var armMat = Mat("Mat_PalangMerah",
                    new Color(0.72f, 0.22f, 0.18f), 0.25f);
                var armWhite = Mat("Mat_PalangPutih",
                    new Color(0.92f, 0.90f, 0.84f), 0.25f);
                for (int s = 0; s < 5; s++)
                    Part(barrier.transform, _box, "LenganPalang",
                        new Vector3(-4f + s * 2f, 1.55f, 0f),
                        new Vector3(2f, 0.32f, 0.32f),
                        s % 2 == 0 ? armMat : armWhite);
                _barriers.Add(barrier);
                _ = perp;
            }
            // Perkuat jembatan highway NS lama: lengkung + lampu.
            foreach (bool north in new[] { true, false })
            {
                float z = north ? RiverNorthZ(10f)
                                : RiverSouthZ(10f);
                float x = HighwayNsX(z);
                var arch = new GameObject("LengkungJembatan");
                arch.transform.SetParent(holder.transform, false);
                arch.transform.position = new Vector3(x, 0f, z);
                var steel = Mat("Mat_BajaJembatan",
                    new Color(0.45f, 0.50f, 0.52f), 0.32f, 0.6f);
                foreach (float sx in new[] { -6.8f, 6.8f })
                    for (int s = 0; s < 7; s++)
                    {
                        float f0 = s / 7f, f1 = (s + 1) / 7f;
                        Vector3 a = new Vector3(sx,
                            1.6f + Mathf.Sin(f0 * Mathf.PI) * 7.5f,
                            Mathf.Lerp(-23f, 23f, f0));
                        Vector3 b = new Vector3(sx,
                            1.6f + Mathf.Sin(f1 * Mathf.PI) * 7.5f,
                            Mathf.Lerp(-23f, 23f, f1));
                        Beam(arch.transform, a, b, 0.5f, steel);
                        Beam(arch.transform,
                            new Vector3(sx, a.y, a.z),
                            new Vector3(sx, 1.6f, a.z), 0.16f, steel);
                    }
            }
        }

        void BuildBridgeVisual(Transform parent, Vector3 center,
                               float yaw, float width)
        {
            var go = new GameObject("JembatanSpurKontinu");
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var concrete = Mat("Mat_BetonJembatan",
                new Color(0.66f, 0.63f, 0.58f), 0.2f);
            var steel = Mat("Mat_BajaJembatan",
                new Color(0.45f, 0.50f, 0.52f), 0.32f, 0.6f);
            Part(go.transform, _box, "DekJembatanSpur",
                new Vector3(0f, 1.05f, 0f),
                new Vector3(width, 0.7f, 40f), concrete);
            Part(go.transform, _box, "AspalJembatanSpur",
                new Vector3(0f, 1.45f, 0f),
                new Vector3(width - 1.2f, 0.14f, 40f),
                Mat("Mat_AspalKontinu",
                    new Color(0.20f, 0.20f, 0.22f), 0.18f));
            foreach (float sx in new[] { -1f, 1f })
            {
                Part(go.transform, _box, "PagarJembatanSpur",
                    new Vector3(sx * (width * 0.5f - 0.3f), 2.2f, 0f),
                    new Vector3(0.35f, 1.3f, 40f), steel);
                foreach (float sz in new[] { -12f, 0f, 12f })
                    Part(go.transform, _cyl, "PilarJembatanSpur",
                        new Vector3(sx * width * 0.32f, -1.4f, sz),
                        new Vector3(1.6f, 5.2f, 1.6f), concrete);
            }
            foreach (float sz in new[] { -23f, 23f })
            {
                var ramp = Part(go.transform, _box,
                    "RampJembatanSpur",
                    new Vector3(0f, 0.55f, sz),
                    new Vector3(width - 0.6f, 0.5f, 9f),
                    Mat("Mat_AspalKontinu",
                        new Color(0.20f, 0.20f, 0.22f), 0.18f));
                ramp.transform.rotation = Quaternion.Euler(
                    sz < 0 ? -8f : 8f, 0f, 0f);
            }
        }

        void Beam(Transform parent, Vector3 a, Vector3 b,
                  float thick, Material mat)
        {
            Vector3 dir = b - a;
            var go = Part(parent, _box, "BalokJembatan",
                (a + b) * 0.5f,
                new Vector3(thick, thick, dir.magnitude), mat);
            go.transform.rotation =
                Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        // --------------------------------------------------- hutan
        void BuildForest(Transform root)
        {
            var holder = new GameObject("HutanKontinu");
            holder.transform.SetParent(root, false);
            // Patch15 TAHAP 2: builder per chunk 3x3
            // (400 m, selaras cluster Statis Master2) agar
            // proxy tajuk hijau lebat per chunk dan detail
            // hutan tidak satu mesh se-peta. Indeks builder:
            // 0 batang, 1 tajuk gelap, 2 tajuk terang,
            // 3 pinus.
            var chunks = new MeshBuilder[3, 3][];
            for (int gx = 0; gx < 3; gx++)
            for (int gz = 0; gz < 3; gz++)
            {
                chunks[gx, gz] = new MeshBuilder[4];
                for (int k = 0; k < 4; k++)
                    chunks[gx, gz][k] = new MeshBuilder();
            }
            var rng = new System.Random(20261229);
            int clusters = 0;
            for (int guard = 0; guard < 6000 && clusters < 52;
                 guard++)
            {
                float cx = (float)(rng.NextDouble() * 2 - 1) * 565f;
                float cz = (float)(rng.NextDouble() * 2 - 1) * 565f;
                if (!ForestSpot(cx, cz)) continue;
                clusters++;
                int trees = 8 + rng.Next(7);
                for (int i = 0; i < trees; i++)
                {
                    float x = cx + (float)(rng.NextDouble() * 2 - 1) *
                              30f;
                    float z = cz + (float)(rng.NextDouble() * 2 - 1) *
                              30f;
                    if (!ForestSpot(x, z)) continue;
                    AddTree(chunks, x, z, rng);
                    _forestTrees++;
                }
            }
            // Sabuk hutan bantaran sungai + kaki sierra.
            for (int i = 0; i < 260; i++)
            {
                float x = (float)(rng.NextDouble() * 2 - 1) * 575f;
                bool north = rng.Next(0, 2) == 0;
                float rz = north ? RiverNorthZ(x) : RiverSouthZ(x);
                float side = rng.Next(0, 2) == 0 ? 1f : -1f;
                float z = rz + side * (20f +
                    (float)rng.NextDouble() * 26f);
                if (!ForestSpot(x, z)) continue;
                AddTree(chunks, x, z, rng);
                _forestTrees++;
            }
            string[] names =
            {
                "BatangHutan", "TajukHutanGelap",
                "TajukHutanTerang", "PinusHutan",
            };
            Material[] mats =
            {
                Mat("Mat_BatangKontinu",
                    new Color(0.34f, 0.25f, 0.16f), 0.12f),
                Mat("Mat_TajukGelap",
                    new Color(0.16f, 0.40f, 0.17f), 0.1f),
                Mat("Mat_TajukTerang",
                    new Color(0.30f, 0.56f, 0.23f), 0.1f),
                Mat("Mat_PinusKontinu",
                    new Color(0.12f, 0.36f, 0.19f), 0.1f),
            };
            int chunkMeshes = 0;
            for (int gx = 0; gx < 3; gx++)
            for (int gz = 0; gz < 3; gz++)
            for (int k = 0; k < 4; k++)
            {
                if (chunks[gx, gz][k].Verts.Count == 0) continue;
                MeshGo(holder.transform,
                    names[k] + "_" + gx + "_" + gz,
                    chunks[gx, gz][k], mats[k]);
                chunkMeshes++;
            }
            Debug.Log("P15T2_HUTAN_CHUNK mesh=" + chunkMeshes);
            Debug.Log("PETA_KONTINU_HUTAN cluster=" + clusters +
                      " pohon=" + _forestTrees);
        }

        bool ForestSpot(float x, float z)
        {
            if (Mathf.Abs(x) > 585f || Mathf.Abs(z) > 585f)
                return false;
            if (x < BiomeMexico.CoastX(z) + 18f) return false;
            if (DistOutsideZones(x, z) < 14f) return false;
            if (NearHighway(x, z, 20f)) return false;
            if (Mathf.Abs(z - RiverNorthZ(x)) < 19f) return false;
            if (Mathf.Abs(z - RiverSouthZ(x)) < 19f) return false;
            return true;
        }

        void AddTree(MeshBuilder[,][] chunks,
                     float x, float z, System.Random rng)
        {
            int gx = Mathf.Clamp(
                Mathf.FloorToInt((x + 600f) / 400f), 0, 2);
            int gz = Mathf.Clamp(
                Mathf.FloorToInt((z + 600f) / 400f), 0, 2);
            var trunk = chunks[gx, gz][0];
            var dark = chunks[gx, gz][1];
            var light = chunks[gx, gz][2];
            var pine = chunks[gx, gz][3];
            float gy = HeightAt(x, z);
            int biome = BiomeMexico.DominantBiome(x, z);
            float s = 0.95f + (float)rng.NextDouble() * 0.55f;
            float yaw = rng.Next(0, 360);
            if (biome == 1) // pinus sierra tinggi
            {
                trunk.AddCyl(new Vector3(x, gy + 2.6f * s, z),
                    0.42f * s, 5.2f * s, yaw);
                pine.AddCone(new Vector3(x, gy + 8.2f * s, z),
                    4.1f * s, 8.6f * s, yaw);
                pine.AddCone(new Vector3(x, gy + 12.6f * s, z),
                    2.9f * s, 6.4f * s, yaw + 20f);
            }
            else if (biome == 2) // saguaro gurun (bukan hutan)
            {
                float h = 7.5f * s;
                dark.AddCyl(new Vector3(x, gy + h * 0.5f, z),
                    0.62f * s, h, yaw);
                dark.AddBall(new Vector3(x, gy + h, z),
                    new Vector3(1.25f, 1f, 1.25f) * s, yaw);
                float side = rng.Next(0, 2) == 0 ? 1f : -1f;
                dark.AddCyl(new Vector3(x + side * 1.5f * s,
                    gy + h * 0.62f, z), 0.36f * s, 3.2f * s, yaw);
            }
            else if (biome == 3) // palem pesisir tinggi
            {
                float h = 11.5f * s;
                trunk.AddCyl(new Vector3(x, gy + h * 0.5f, z),
                    0.36f * s, h, yaw);
                for (int i = 0; i < 6; i++)
                {
                    float ang = (i * 60f + yaw) * Mathf.Deg2Rad;
                    Vector3 tip = new Vector3(
                        x + Mathf.Cos(ang) * 4.6f * s,
                        gy + h - 1.1f * s,
                        z + Mathf.Sin(ang) * 4.6f * s);
                    light.AddBox((tip + new Vector3(x, gy + h, z)) *
                                 0.5f,
                        new Vector3(0.8f, 0.12f, 4.8f) * s,
                        -ang * Mathf.Rad2Deg + 90f);
                }
                light.AddBall(new Vector3(x, gy + h, z),
                    Vector3.one * 1.5f * s, yaw);
            }
            else // rindang lembah: tajuk di atas rumah 1 lantai
            {
                trunk.AddCyl(new Vector3(x, gy + 3.4f * s, z),
                    0.5f * s, 6.8f * s, yaw);
                // Patch15 TAHAP 2: tajuk diperbesar agar
                // zoom-out lebat hijau, bukan titik jarang.
                dark.AddBall(new Vector3(x, gy + 9.6f * s, z),
                    new Vector3(10.4f, 7.0f, 10.4f) * s, yaw);
                light.AddBall(new Vector3(x + 2.6f * s,
                    gy + 11.8f * s, z + 1.3f * s),
                    new Vector3(7.0f, 5.0f, 7.0f) * s, yaw + 30f);
                light.AddBall(new Vector3(x - 3.0f * s,
                    gy + 10.6f * s, z - 1.6f * s),
                    new Vector3(6.0f, 4.4f, 6.0f) * s, yaw + 55f);
            }
        }

        void ScaleSceneTrees()
        {
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsSortMode.None))
            {
                string n = t.name;
                if (n.EndsWith("_Kontinu18")) continue;
                bool tree = n.StartsWith("ModelHD_palm") ||
                            n.StartsWith("ModelHD_Palm") ||
                            n == "PohonRindang" || n == "PinusBesar";
                if (!tree) continue;
                t.localScale *= 1.8f;
                t.name = n + "_Kontinu18";
            }
        }

        // -------------------------------------- kota tepi jalan
        void BuildRoadsideTowns(Transform root)
        {
            var holder = new GameObject("KotaTepiJalanKontinu");
            holder.transform.SetParent(root, false);
            var walls = new[]
            {
                new MeshBuilder(), new MeshBuilder(),
                new MeshBuilder(), new MeshBuilder(),
            };
            var roof = new MeshBuilder();
            var dark = new MeshBuilder();
            var rng = new System.Random(4242);
            // Deretan rumah di koridor antar-region sepanjang
            // jalan raya (di luar zona bangun pemain) + bantaran.
            var spots = new List<Vector3>();
            for (float x = -540f; x <= 540f; x += 26f)
            {
                if (rng.NextDouble() < 0.42)
                    spots.Add(new Vector3(x + Jit(rng, 6f), 0f,
                        HighwayEwNorthZ(x) +
                        (rng.Next(0, 2) == 0 ? 19f : -19f) +
                        Jit(rng, 4f)));
                if (rng.NextDouble() < 0.42)
                    spots.Add(new Vector3(x + Jit(rng, 6f), 0f,
                        HighwayEwSouthZ(x) +
                        (rng.Next(0, 2) == 0 ? 19f : -19f) +
                        Jit(rng, 4f)));
            }
            for (float z = -520f; z <= 520f; z += 26f)
            {
                if (rng.NextDouble() < 0.5)
                    spots.Add(new Vector3(HighwayNsX(z) +
                        (rng.Next(0, 2) == 0 ? 19f : -19f), 0f,
                        z + Jit(rng, 6f)));
            }
            // Klaster lebih rapat dekat kota netral/pelabuhan/
            // perbatasan: Frontera, Mesa, Llanos, Bahia, Paso.
            foreach (Vector2 hub in new[]
            {
                new Vector2(-390f, HighwayEwNorthZ(-390f)),
                new Vector2(390f, HighwayEwNorthZ(390f)),
                new Vector2(0f, HighwayEwNorthZ(0f)),
                new Vector2(-390f, HighwayEwSouthZ(-390f)),
                new Vector2(0f, HighwayEwSouthZ(0f)),
                new Vector2(-500f, HighwayEwNorthZ(-500f)),
                new Vector2(HighwayNsX(0f), 0f),
            })
                for (int i = 0; i < 9; i++)
                    spots.Add(new Vector3(
                        hub.x + Jit(rng, 55f), 0f,
                        hub.y + (rng.Next(0, 2) == 0 ? 20f : -20f) +
                        Jit(rng, 9f)));

            foreach (var spot in spots)
            {
                float x = spot.x, z = spot.z;
                if (Mathf.Abs(x) > 575f || Mathf.Abs(z) > 575f)
                    continue;
                if (x < BiomeMexico.CoastX(z) + 16f) continue;
                if (InsideAnyZone(x, z, 4f)) continue;
                if (NearHighway(x, z, 13.5f)) continue;
                if (Mathf.Abs(z - RiverNorthZ(x)) < 17f) continue;
                if (Mathf.Abs(z - RiverSouthZ(x)) < 17f) continue;
                AddHouse(walls, roof, dark, x, z, rng);
                _townHouses++;
            }
            string[] wallNames =
            {
                "DindingKapur", "DindingAdobeKrem",
                "DindingTerakota", "DindingBiruBajaKusam",
            };
            Color[] wallCols =
            {
                new Color(0.90f, 0.86f, 0.76f),
                new Color(0.84f, 0.72f, 0.54f),
                new Color(0.72f, 0.48f, 0.36f),
                new Color(0.52f, 0.60f, 0.64f),
            };
            for (int i = 0; i < walls.Length; i++)
                MeshGo(holder.transform, wallNames[i], walls[i],
                    Mat("Mat_" + wallNames[i], wallCols[i], 0.16f));
            MeshGo(holder.transform, "AtapKotaTepi", roof,
                Mat("Mat_AtapTerakota",
                    new Color(0.58f, 0.32f, 0.22f), 0.16f));
            MeshGo(holder.transform, "DetailKotaTepi", dark,
                Mat("Mat_DetailKota",
                    new Color(0.24f, 0.22f, 0.20f), 0.2f));
            Debug.Log("PETA_KONTINU_KOTA rumahTepi=" + _townHouses);
        }

        static float Jit(System.Random rng, float amt) =>
            (float)(rng.NextDouble() * 2 - 1) * amt;

        void AddHouse(MeshBuilder[] walls, MeshBuilder roof,
                      MeshBuilder dark, float x, float z,
                      System.Random rng)
        {
            float gy = HeightAt(x, z);
            float w = 8f + (float)rng.NextDouble() * 4.5f;
            float d = 7.5f + (float)rng.NextDouble() * 3.5f;
            float h = 4.6f + (float)rng.NextDouble() * 2.2f;
            if (rng.NextDouble() < 0.22) h += 3.4f; // 2 lantai
            // Hadap jalan terdekat (kasar: sumbu dominan).
            float yaw = Mathf.Abs(z - HighwayEwNorthZ(x)) < 40f ||
                        Mathf.Abs(z - HighwayEwSouthZ(x)) < 40f
                ? (rng.Next(0, 2) == 0 ? 0f : 180f)
                : 90f;
            yaw += Jit(rng, 7f);
            var wall = walls[rng.Next(0, walls.Length)];
            wall.AddBox(new Vector3(x, gy + h * 0.5f, z),
                new Vector3(w, h, d), yaw);
            if (rng.NextDouble() < 0.72)
                roof.AddPrism(new Vector3(x, gy + h, z),
                    w + 1.3f, d + 1.3f,
                    2.0f + (float)rng.NextDouble() * 1.1f, yaw);
            else
                roof.AddBox(new Vector3(x, gy + h + 0.28f, z),
                    new Vector3(w + 0.9f, 0.55f, d + 0.9f), yaw);
            // Pintu + jendela gelap di muka depan.
            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) *
                          Vector3.forward;
            Vector3 right = Quaternion.Euler(0f, yaw, 0f) *
                            Vector3.right;
            Vector3 face = new Vector3(x, gy, z) + fwd * (d * 0.5f);
            dark.AddBox(face + Vector3.up * 1.7f + fwd * 0.09f,
                new Vector3(1.6f, 3.4f, 0.18f), yaw);
            foreach (float sx in new[] { -0.3f, 0.3f })
                dark.AddBox(face + right * (w * sx) +
                            Vector3.up * (h * 0.58f) + fwd * 0.09f,
                    new Vector3(1.5f, 1.7f, 0.18f), yaw);
            // Tangki air atap khas Meksiko (tinaco) sebagian.
            if (rng.NextDouble() < 0.4)
                dark.AddCyl(new Vector3(x, gy + h + 1.1f, z) +
                            right * w * 0.28f, 0.85f, 1.5f, yaw);
        }

        // -------------------------------------------------- earthy
        /// <summary>Redam warna neon/plastik bangunan ke palet
        /// earthy doff; Smoothness dijepit 0,10-0,25. Klon
        /// material per sumber (aset tidak dimutasi).</summary>
        int EarthyScan(Transform onlyUnder)
        {
            int changed = 0;
            IEnumerable<Renderer> renderers = onlyUnder != null
                ? onlyUnder.GetComponentsInChildren<Renderer>(true)
                : FindObjectsByType<Renderer>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);
            foreach (var r in renderers)
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                if (r.GetComponent<TextMesh>() != null) continue;
                if (r.GetComponentInParent<Canvas>() != null) continue;
                if (IsOurs(r.transform)) continue;
                if (!IsBuildingLike(r.transform)) continue;
                var mats = r.sharedMaterials;
                bool dirty = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null || !src.HasProperty("_BaseColor"))
                        continue;
                    var clone = EarthyClone(src);
                    if (clone != src)
                    {
                        mats[i] = clone;
                        dirty = true;
                        changed++;
                    }
                }
                if (dirty) r.sharedMaterials = mats;
            }
            if (changed > 0)
                Debug.Log("PETA_KONTINU_EARTHY slotDiganti=" + changed);
            return changed;
        }

        void EarthyBuildingsOnly()
        {
            var eco = FindFirstObjectByType<EconomyAndHeatManager>();
            if (eco == null) return;
            foreach (var b in eco.Buildings)
                if (b != null) EarthyScan(b.transform);
        }

        bool IsOurs(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
                if (p.name == "ContinuousMapProps" ||
                    p.name == "ContinuousMapBootstrap")
                    return true;
            return false;
        }

        bool IsBuildingLike(Transform t)
        {
            for (var p = t; p != null; p = p.parent)
            {
                string n = p.name;
                if (p.GetComponent<BuildingBase>() != null) return true;
                if (n == "RumahAdobe" || n == "Gereja" ||
                    n.StartsWith("ModelHD_") ||
                    n.StartsWith("Landmark") ||
                    n == "KontainerBerusuk" ||
                    n.StartsWith("Bangunan") ||
                    n.Contains("NeutralTown") ||
                    n.Contains("KotaNetral"))
                    return true;
                if (n == "Environment_Peta1200" ||
                    n == "VisualHDProps" || n == "BiomeMexicoProps")
                {
                    // Di root lingkungan hanya bangunan/kontainer
                    // yang lolos lewat nama di atas; sisanya alam.
                    return t.name.Contains("Kontainer") ||
                           t.name.Contains("Drum");
                }
            }
            return false;
        }

        Material EarthyClone(Material src)
        {
            int key = src.GetInstanceID();
            if (_earthyCache.TryGetValue(key, out var cached))
                return cached;
            Color c = src.GetColor("_BaseColor");
            float smooth = src.HasProperty("_Smoothness")
                ? src.GetFloat("_Smoothness") : 0.16f;
            float metallic = src.HasProperty("_Metallic")
                ? src.GetFloat("_Metallic") : 0f;
            Color.RGBToHSV(c, out float hue, out float sat,
                           out float val);
            bool neon = sat > 0.32f && val > 0.30f;
            bool tooGlossy = smooth > 0.25f || smooth < 0.10f;
            if (!neon && !tooGlossy && metallic <= 0.65f)
            {
                _earthyCache[key] = src;
                return src;
            }
            var clone = new Material(src)
            {
                name = src.name + "_Earthy",
            };
            if (neon)
            {
                Color palette = EarthyPalette(hue);
                float lum = 0.299f * c.r + 0.587f * c.g +
                            0.114f * c.b;
                bool textured = src.HasProperty("_BaseMap") &&
                                src.GetTexture("_BaseMap") != null;
                Color target = textured
                    ? Color.Lerp(Color.white, palette, 0.88f)
                    : palette * (0.78f + lum * 0.55f);
                target.a = c.a;
                clone.SetColor("_BaseColor", target);
                if (clone.HasProperty("_EmissionColor"))
                {
                    Color e = clone.GetColor("_EmissionColor");
                    Color.RGBToHSV(e, out float eh, out float es,
                                   out float ev);
                    if (es > 0.3f && ev > 0.05f)
                        clone.SetColor("_EmissionColor",
                            Color.HSVToRGB(eh, es * 0.35f,
                                           ev * 0.6f));
                }
            }
            clone.SetFloat("_Smoothness",
                Mathf.Clamp(smooth, 0.10f, 0.25f));
            if (metallic > 0.65f)
                clone.SetFloat("_Metallic", 0.35f);
            clone.enableInstancing = true;
            _earthyCache[key] = clone;
            return clone;
        }

        static Color EarthyPalette(float hue)
        {
            // hue 0 merah, .08 oranye, .16 kuning, .33 hijau,
            // .55 biru, .75 ungu, .92 magenta.
            if (hue < 0.045f || hue > 0.94f)
                return new Color(0.62f, 0.36f, 0.28f); // terakota tua
            if (hue < 0.11f)
                return new Color(0.70f, 0.48f, 0.32f); // adobe bakar
            if (hue < 0.19f)
                return new Color(0.85f, 0.74f, 0.54f); // krem adobe
            if (hue < 0.45f)
                return new Color(0.48f, 0.54f, 0.34f); // zaitun redup
            if (hue < 0.68f)
                return new Color(0.44f, 0.54f, 0.60f); // biru baja kusam
            if (hue < 0.85f)
                return new Color(0.66f, 0.58f, 0.52f); // kapur keunguan
            return new Color(0.88f, 0.82f, 0.72f);     // putih kapur
        }

        // ------------------------------------------------- traffic
        class Vehicle
        {
            public Transform root;
            public int route;
            public float dist, speed, dir;
            public Material lightA, lightB;
            public bool emergency;
        }

        readonly List<Vehicle> _vehicles = new List<Vehicle>();
        List<List<Vector3>> _routes;
        float[] _routeLens;
        float _trafficTime, _cullTimer;

        void BuildTraffic(Transform root)
        {
            var holder = new GameObject("NpcTrafficKontinu");
            holder.transform.SetParent(root, false);
            _routes = HighwayRoutes();
            _routeLens = new float[_routes.Count];
            for (int i = 0; i < _routes.Count; i++)
            {
                float len = 0f;
                for (int k = 1; k < _routes[i].Count; k++)
                    len += Vector3.Distance(_routes[i][k - 1],
                                            _routes[i][k]);
                _routeLens[i] = len;
            }
            // Pool tetap: 10 sipil, 3 polisi, 2 pemadam, 3 truk.
            string[] kinds =
            {
                "sipil", "sipil", "polisi", "sipil", "truk",
                "sipil", "sipil", "pemadam", "sipil", "polisi",
                "sipil", "truk", "sipil", "sipil", "polisi",
                "pemadam", "sipil", "truk",
            };
            var rng = new System.Random(99);
            for (int i = 0; i < kinds.Length; i++)
            {
                var v = BuildVehicle(holder.transform, kinds[i], i);
                v.route = i % _routes.Count;
                v.dir = i % 2 == 0 ? 1f : -1f;
                v.dist = (float)rng.NextDouble() *
                         _routeLens[v.route];
                v.speed = kinds[i] == "polisi" ? 21f
                    : kinds[i] == "pemadam" ? 18f
                    : kinds[i] == "truk" ? 13.5f
                    : 15f + (float)rng.NextDouble() * 6f;
                _vehicles.Add(v);
            }
            TickTraffic(0f);
        }

        Material _vehicleDetailMat;
        Material VehicleDetailMat()
        {
            if (_vehicleDetailMat != null)
                return _vehicleDetailMat;
            var shader = Shader.Find(
                    "Universal Render Pipeline/Particles/Unlit") ??
                Shader.Find("Universal Render Pipeline/Unlit");
            _vehicleDetailMat = new Material(shader)
                { name = "Mat_DetailKendaraanVertexColor" };
            _vehicleDetailMat.SetColor("_BaseColor",
                                       Color.white);
            return _vehicleDetailMat;
        }

        Vehicle BuildVehicle(Transform parent, string kind, int idx)
        {
            var go = new GameObject("NpcTraffic_" + kind + idx);
            go.transform.SetParent(parent, false);
            var v = new Vehicle
            {
                root = go.transform,
                emergency = kind == "polisi" || kind == "pemadam",
            };
            var tire = Mat("Mat_BanNpc",
                new Color(0.10f, 0.10f, 0.11f), 0.2f);
            var glass = Mat("Mat_KacaNpc",
                new Color(0.16f, 0.28f, 0.34f), 0.25f, 0.2f);
            var chrome = Mat("Mat_KromNpc",
                new Color(0.70f, 0.72f, 0.74f), 0.25f, 0.6f);
            Color[] carCols =
            {
                new Color(0.88f, 0.86f, 0.80f),
                new Color(0.55f, 0.58f, 0.60f),
                new Color(0.48f, 0.54f, 0.60f),
                new Color(0.62f, 0.38f, 0.30f),
                new Color(0.50f, 0.54f, 0.38f),
                new Color(0.78f, 0.68f, 0.50f),
            };
            Material body = kind switch
            {
                "polisi" => Mat("Mat_BodiPolisi",
                    new Color(0.92f, 0.92f, 0.90f), 0.22f),
                "pemadam" => Mat("Mat_BodiPemadam",
                    new Color(0.66f, 0.24f, 0.20f), 0.2f),
                "truk" => Mat("Mat_BodiTrukKota",
                    new Color(0.82f, 0.80f, 0.74f), 0.18f),
                _ => Mat("Mat_BodiSipil" + (idx % carCols.Length),
                    carCols[idx % carCols.Length], 0.22f),
            };
            // Patch15 1B: bodi/kabin/bak/kap/lampu statis/roda
            // digabung jadi 1 mesh per kendaraan.
            // Patch15 1.5: hanya 2 submesh (bodi Lit + detail
            // vertex-color kaca/krom/ban/lampu) dari 5-6 slot
            // material; lampu darurat tetap 2 renderer terpisah.
            var bodyMb = new MeshBuilder();
            var detailMb = new MeshBuilder();
            void Kotak(Material m, Vector3 pos, Vector3 size)
            {
                if (m == body) { bodyMb.AddBox(pos, size, 0f); return; }
                Color col = m.HasProperty("_BaseColor")
                    ? m.GetColor("_BaseColor") : Color.white;
                if (m.IsKeywordEnabled("_EMISSION") &&
                    m.HasProperty("_EmissionColor"))
                {
                    var em = m.GetColor("_EmissionColor");
                    col = new Color(
                        Mathf.Min(Mathf.Max(col.r, em.r), 1f),
                        Mathf.Min(Mathf.Max(col.g, em.g), 1f),
                        Mathf.Min(Mathf.Max(col.b, em.b), 1f));
                }
                detailMb.CurrentColor = col;
                detailMb.AddBox(pos, size, 0f);
            }
            float len = kind == "truk" || kind == "pemadam"
                ? 8.6f : 4.9f;
            float wid = kind == "truk" || kind == "pemadam"
                ? 2.9f : 2.3f;
            if (kind == "truk" || kind == "pemadam")
            {
                // Kabin depan + bak/box belakang.
                Kotak(body, new Vector3(0f, 1.55f, len * 0.32f),
                    new Vector3(wid, 2.1f, 2.6f));
                Kotak(glass,
                    new Vector3(0f, 1.95f, len * 0.32f + 1.05f),
                    new Vector3(wid - 0.5f, 1.0f, 0.7f));
                Kotak(kind == "pemadam"
                        ? Mat("Mat_BakPemadam",
                            new Color(0.74f, 0.30f, 0.24f), 0.2f)
                        : Mat("Mat_BoksTruk",
                            new Color(0.86f, 0.84f, 0.78f), 0.16f),
                    new Vector3(0f, 1.95f, -len * 0.16f),
                    new Vector3(wid + 0.15f, 2.9f, len * 0.62f));
                if (kind == "pemadam")
                {
                    // Tangga di atap + strip putih.
                    Kotak(chrome,
                        new Vector3(0f, 3.65f, -len * 0.16f),
                        new Vector3(0.9f, 0.28f, len * 0.66f));
                    Kotak(Mat("Mat_StripPutih",
                            new Color(0.92f, 0.90f, 0.84f), 0.2f),
                        new Vector3(0f, 1.5f, -len * 0.16f),
                        new Vector3(wid + 0.22f, 0.5f, len * 0.62f));
                }
            }
            else
            {
                Kotak(body, new Vector3(0f, 0.85f, 0f),
                    new Vector3(wid, 1.05f, len));
                Kotak(glass, new Vector3(0f, 1.62f, -0.25f),
                    new Vector3(wid - 0.45f, 0.85f, len * 0.48f));
                Kotak(body, new Vector3(0f, 2.08f, -0.25f),
                    new Vector3(wid - 0.55f, 0.16f, len * 0.44f));
                if (kind == "polisi")
                {
                    Kotak(Mat("Mat_StripPolisi",
                            new Color(0.14f, 0.16f, 0.22f), 0.2f),
                        new Vector3(0f, 0.95f, 0f),
                        new Vector3(wid + 0.08f, 0.42f, len * 0.8f));
                }
            }
            // Lampu depan/belakang.
            var head = Mat("Mat_LampuDepanNpc",
                new Color(1f, 0.94f, 0.78f), 0.3f, 0f, true);
            var tail = Mat("Mat_LampuBelakangNpc",
                new Color(0.80f, 0.16f, 0.12f), 0.3f, 0f, true);
            foreach (float sx in new[] { -1f, 1f })
            {
                Kotak(head, new Vector3(sx * wid * 0.34f, 0.95f,
                                len * 0.5f + 0.04f),
                    new Vector3(0.55f, 0.32f, 0.12f));
                Kotak(tail, new Vector3(sx * wid * 0.34f, 0.95f,
                                -len * 0.5f - 0.04f),
                    new Vector3(0.55f, 0.32f, 0.12f));
            }
            // Light bar darurat berkedip.
            if (v.emergency)
            {
                v.lightA = new Material(Shader.Find(
                    "Universal Render Pipeline/Lit"))
                    { name = "Mat_LampuDaruratMerah" + idx };
                v.lightA.SetColor("_BaseColor",
                    new Color(0.85f, 0.14f, 0.10f));
                v.lightA.SetColor("_EmissionColor",
                    new Color(1.6f, 0.2f, 0.12f));
                v.lightA.EnableKeyword("_EMISSION");
                v.lightB = new Material(Shader.Find(
                    "Universal Render Pipeline/Lit"))
                    { name = "Mat_LampuDaruratBiru" + idx };
                v.lightB.SetColor("_BaseColor",
                    new Color(0.12f, 0.30f, 0.85f));
                v.lightB.SetColor("_EmissionColor",
                    new Color(0.15f, 0.35f, 1.6f));
                v.lightB.EnableKeyword("_EMISSION");
                float barY = kind == "pemadam" ? 2.85f : 2.32f;
                float barZ = kind == "pemadam" ? len * 0.32f : -0.25f;
                Part(go.transform, _box, "LightBarMerah",
                    new Vector3(-0.55f, barY, barZ),
                    new Vector3(1.05f, 0.34f, 0.6f), v.lightA);
                Part(go.transform, _box, "LightBarBiru",
                    new Vector3(0.55f, barY, barZ),
                    new Vector3(1.05f, 0.34f, 0.6f), v.lightB);
            }
            // Roda.
            float wheelR = kind == "truk" || kind == "pemadam"
                ? 0.62f : 0.46f;
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                detailMb.CurrentColor =
                    tire.GetColor("_BaseColor");
                detailMb.AddWheel(
                    new Vector3(sx * (wid * 0.5f - 0.1f), wheelR,
                                sz * len * 0.34f),
                    wheelR, 0.34f);
            }
            // Satu mesh gabungan, 2 submesh: bodi + detail
            // vertex-color.
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var cols = new List<Color>();
            verts.AddRange(bodyMb.Verts);
            uvs.AddRange(bodyMb.Uvs);
            cols.AddRange(bodyMb.Colors);
            verts.AddRange(detailMb.Verts);
            uvs.AddRange(detailMb.Uvs);
            cols.AddRange(detailMb.Colors);
            var mesh = new Mesh
                { name = "BodiGabungan_" + kind + idx };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetColors(cols);
            mesh.subMeshCount = 2;
            var trisBody = new int[bodyMb.Verts.Count];
            for (int k = 0; k < trisBody.Length; k++)
                trisBody[k] = k;
            mesh.SetTriangles(trisBody, 0);
            var trisDetail = new int[detailMb.Verts.Count];
            for (int k = 0; k < trisDetail.Length; k++)
                trisDetail[k] = bodyMb.Verts.Count + k;
            mesh.SetTriangles(trisDetail, 1);
            var mats = new[] { body, VehicleDetailMat() };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var bodyGo = new GameObject(
                "BodiGabungan_" + kind + idx);
            bodyGo.transform.SetParent(go.transform, false);
            bodyGo.AddComponent<MeshFilter>().sharedMesh = mesh;
            var br = bodyGo.AddComponent<MeshRenderer>();
            br.sharedMaterials = mats;
            br.shadowCastingMode = ShadowCastingMode.On;
            br.receiveShadows = true;
            return v;
        }

        Vector3 RoutePoint(int route, float dist, out Vector3 dir)
        {
            var pts = _routes[route];
            float len = _routeLens[route];
            float d = Mathf.Repeat(dist, len);
            float acc = 0f;
            for (int i = 1; i < pts.Count; i++)
            {
                float seg = Vector3.Distance(pts[i - 1], pts[i]);
                if (d <= acc + seg || i == pts.Count - 1)
                {
                    float f = seg > 0.001f
                        ? Mathf.Clamp01((d - acc) / seg) : 0f;
                    dir = (pts[i] - pts[i - 1]).normalized;
                    return Vector3.Lerp(pts[i - 1], pts[i], f);
                }
                acc += seg;
            }
            dir = Vector3.forward;
            return pts[pts.Count - 1];
        }

        /// <summary>Majukan lalu lintas (Update + foto manual).</summary>
        public void TickTraffic(float dt)
        {
            if (_routes == null) return;
            _trafficTime += dt;
            var cam = UnityEngine.Camera.main;
            Vector3 focus = cam != null
                ? cam.transform.position : Vector3.zero;
            _cullTimer -= dt;
            bool cullNow = _cullTimer <= 0f;
            if (cullNow) _cullTimer = 0.35f;
            foreach (var v in _vehicles)
            {
                v.dist += v.speed * v.dir * dt;
                Vector3 p = RoutePoint(v.route, v.dist,
                                       out Vector3 routeDir);
                Vector3 dir = routeDir * v.dir;
                Vector3 right = new Vector3(dir.z, 0f, -dir.x);
                p += right * 2.9f; // lajur kanan
                // Naik dek jembatan saat menyeberang sungai NS.
                float y = 0.28f;
                if (v.route == 0)
                {
                    float dRiver = Mathf.Min(
                        Mathf.Abs(p.z - RiverNorthZ(p.x)),
                        Mathf.Abs(p.z - RiverSouthZ(p.x)));
                    y += 1.3f * Mathf.Exp(
                        -(dRiver * dRiver) / (19f * 19f));
                }
                v.root.position = new Vector3(p.x, y, p.z);
                if (dir.sqrMagnitude > 0.001f)
                    v.root.rotation = Quaternion.LookRotation(
                        dir, Vector3.up);
                if (v.emergency && v.lightA != null)
                {
                    bool phase = Mathf.Sin(_trafficTime * 9f +
                        v.dist * 0.05f) > 0f;
                    v.lightA.SetColor("_EmissionColor", phase
                        ? new Color(1.8f, 0.2f, 0.12f)
                        : new Color(0.25f, 0.03f, 0.02f));
                    v.lightB.SetColor("_EmissionColor", phase
                        ? new Color(0.02f, 0.05f, 0.25f)
                        : new Color(0.15f, 0.35f, 1.8f));
                }
                if (cullNow)
                {
                    // Patch15 1B: SetActive root, bukan loop
                    // renderer.enabled per bagian kendaraan.
                    float dx = p.x - focus.x, dz = p.z - focus.z;
                    bool show = dx * dx + dz * dz < 720f * 720f;
                    if (v.root.gameObject.activeSelf != show)
                        v.root.gameObject.SetActive(show);
                }
            }
        }

        /// <summary>Untuk foto: sebarkan kendaraan di dekat
        /// titik fokus agar lalu-lalang terlihat.</summary>
        public void StageTrafficForPhoto(Vector3 focus)
        {
            if (_routes == null) return;
            float[] offsets =
                { -70f, -38f, -12f, 18f, 46f, 78f, -95f, 105f };
            for (int i = 0; i < _vehicles.Count; i++)
            {
                var v = _vehicles[i];
                // Cari dist terdekat ke fokus di rutenya.
                float best = 0f, bestScore = float.MaxValue;
                for (float d = 0f; d < _routeLens[v.route];
                     d += 10f)
                {
                    Vector3 p = RoutePoint(v.route, d, out _);
                    float score = (p - focus).sqrMagnitude;
                    if (score < bestScore)
                    {
                        bestScore = score;
                        best = d;
                    }
                }
                v.dist = best + offsets[i % offsets.Length] *
                         (i / offsets.Length + 1);
            }
            TickTraffic(0.01f);
            foreach (var v in _vehicles)
                v.root.gameObject.SetActive(true);
        }

        // ------------------------------------------- primitif mesh
        void BuildSharedMeshes()
        {
            _box = PrimitiveMesh(PrimitiveType.Cube);
            _cyl = PrimitiveMesh(PrimitiveType.Cylinder);
            _ball = PrimitiveMesh(PrimitiveType.Sphere);
            _cone = new MeshBuilder().ConeMeshOnly();
        }

        static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Kill(go);
            return mesh;
        }

        GameObject Part(Transform parent, Mesh mesh, string name,
                        Vector3 pos, Vector3 scale, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
            return go;
        }

        GameObject MeshGo(Transform parent, string name,
                          MeshBuilder mb, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh =
                mb.ToMesh(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            // Mesh gabungan bounds-nya se-peta: shadow casting
            // mengacaukan shadow map vista + boros di S10 Lite.
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }

        /// <summary>Ribbon mengikuti titik; y = titik.y + lift
        /// (atau tinggi terrain + lift bila followGround).</summary>
        GameObject Ribbon(Transform parent, string name,
                          List<Vector3> pts, float width,
                          Material mat, float lift,
                          bool followGround = false)
        {
            int n = pts.Count;
            var verts = new Vector3[n * 2];
            var uvs = new Vector2[n * 2];
            var tris = new int[(n - 1) * 6];
            float arc = 0f;
            for (int i = 0; i < n; i++)
            {
                Vector3 a = pts[Mathf.Max(0, i - 1)];
                Vector3 b = pts[Mathf.Min(n - 1, i + 1)];
                Vector3 dir = b - a; dir.y = 0f;
                if (dir.sqrMagnitude < 0.001f) dir = Vector3.forward;
                dir.Normalize();
                Vector3 perp = new Vector3(dir.z, 0f, -dir.x);
                if (i > 0) arc += Vector3.Distance(pts[i - 1], pts[i]);
                Vector3 left = pts[i] - perp * width * 0.5f;
                Vector3 right = pts[i] + perp * width * 0.5f;
                left.y = followGround
                    ? HeightAt(left.x, left.z) + lift
                    : pts[i].y + lift;
                right.y = followGround
                    ? HeightAt(right.x, right.z) + lift
                    : pts[i].y + lift;
                verts[i * 2] = left;
                verts[i * 2 + 1] = right;
                uvs[i * 2] = new Vector2(0f, arc * 0.08f);
                uvs[i * 2 + 1] = new Vector2(1f, arc * 0.08f);
                if (i < n - 1)
                {
                    int t = i * 6, v = i * 2;
                    tris[t] = v; tris[t + 1] = v + 2;
                    tris[t + 2] = v + 1;
                    tris[t + 3] = v + 1; tris[t + 4] = v + 2;
                    tris[t + 5] = v + 3;
                }
            }
            var mesh = new Mesh { name = name };
            if (verts.Length > 65000)
                mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }

        /// <summary>Pembangun mesh gabungan low-poly (flat).</summary>
        class MeshBuilder
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>();
            readonly List<Color> _c = new List<Color>();
            public List<Vector3> Verts => _v;
            public List<Vector2> Uvs => _uv;
            public List<Color> Colors => _c;
            public Color CurrentColor = Color.white;

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                if (_v.Count > 65000)
                    mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertices(_v);
                mesh.SetUVs(0, _uv);
                if (_c.Count == _v.Count) mesh.SetColors(_c);
                var tris = new int[_v.Count];
                for (int i = 0; i < tris.Length; i++) tris[i] = i;
                mesh.triangles = tris;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }

            public Mesh ConeMeshOnly()
            {
                AddCone(Vector3.zero, 0.5f, 1f, 0f);
                return ToMesh("KerucutKontinu");
            }

            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                _v.Add(a); _v.Add(b); _v.Add(c);
                _uv.Add(Vector2.zero); _uv.Add(Vector2.right);
                _uv.Add(Vector2.up);
                _c.Add(CurrentColor); _c.Add(CurrentColor);
                _c.Add(CurrentColor);
            }

            public void AddTri(Vector3 a, Vector3 b, Vector3 c) =>
                Tri(a, b, c);

            static Vector3 Rot(Vector3 p, float yawDeg)
            {
                float r = yawDeg * Mathf.Deg2Rad;
                float cos = Mathf.Cos(r), sin = Mathf.Sin(r);
                return new Vector3(p.x * cos + p.z * sin, p.y,
                                   -p.x * sin + p.z * cos);
            }

            public void AddBox(Vector3 center, Vector3 size,
                               float yaw)
            {
                Vector3 h = size * 0.5f;
                Vector3[] c = new Vector3[8];
                int idx = 0;
                foreach (float sy in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                foreach (float sx in new[] { -1f, 1f })
                    c[idx++] = center + Rot(new Vector3(
                        sx * h.x, sy * h.y, sz * h.z), yaw);
                // c: y- (z-,x-)(z-,x+)(z+,x-)(z+,x+) lalu y+
                int[][] faces =
                {
                    new[] { 4, 5, 7, 6 }, // atas
                    new[] { 1, 0, 2, 3 }, // bawah
                    new[] { 0, 1, 5, 4 }, // belakang
                    new[] { 3, 2, 6, 7 }, // depan
                    new[] { 2, 0, 4, 6 }, // kiri
                    new[] { 1, 3, 7, 5 }, // kanan
                };
                foreach (var f in faces)
                {
                    Tri(c[f[0]], c[f[1]], c[f[2]]);
                    Tri(c[f[0]], c[f[2]], c[f[3]]);
                }
            }

            public void AddPrism(Vector3 baseCenter, float w,
                                 float d, float h, float yaw)
            {
                Vector3 P(float x, float y, float z) =>
                    baseCenter + Rot(new Vector3(x, y, z), yaw);
                Vector3 a = P(-w / 2, 0, -d / 2), b = P(w / 2, 0, -d / 2);
                Vector3 c2 = P(w / 2, 0, d / 2), e = P(-w / 2, 0, d / 2);
                Vector3 r1 = P(0, h, -d / 2), r2 = P(0, h, d / 2);
                Tri(a, b, r1);            // segitiga belakang
                Tri(c2, e, r2);           // segitiga depan
                Tri(b, c2, r2); Tri(b, r2, r1); // lereng kanan
                Tri(e, a, r1); Tri(e, r1, r2);  // lereng kiri
            }

            public void AddCone(Vector3 center, float radius,
                                float height, float yaw)
            {
                const int seg = 8;
                Vector3 apex = center + Vector3.up * height * 0.5f;
                Vector3 baseC = center - Vector3.up * height * 0.5f;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = (i / (float)seg * 360f + yaw) *
                               Mathf.Deg2Rad;
                    float a1 = ((i + 1) / (float)seg * 360f + yaw) *
                               Mathf.Deg2Rad;
                    Vector3 p0 = baseC + new Vector3(
                        Mathf.Cos(a0) * radius, 0f,
                        Mathf.Sin(a0) * radius);
                    Vector3 p1 = baseC + new Vector3(
                        Mathf.Cos(a1) * radius, 0f,
                        Mathf.Sin(a1) * radius);
                    Tri(p0, apex, p1);
                    Tri(p1, baseC, p0);
                }
            }

            public void AddCyl(Vector3 center, float radius,
                               float height, float yaw)
            {
                const int seg = 8;
                Vector3 top = center + Vector3.up * height * 0.5f;
                Vector3 bot = center - Vector3.up * height * 0.5f;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = (i / (float)seg * 360f + yaw) *
                               Mathf.Deg2Rad;
                    float a1 = ((i + 1) / (float)seg * 360f + yaw) *
                               Mathf.Deg2Rad;
                    Vector3 t0 = top + new Vector3(
                        Mathf.Cos(a0) * radius, 0f,
                        Mathf.Sin(a0) * radius);
                    Vector3 t1 = top + new Vector3(
                        Mathf.Cos(a1) * radius, 0f,
                        Mathf.Sin(a1) * radius);
                    Vector3 b0 = bot + new Vector3(
                        Mathf.Cos(a0) * radius, 0f,
                        Mathf.Sin(a0) * radius);
                    Vector3 b1 = bot + new Vector3(
                        Mathf.Cos(a1) * radius, 0f,
                        Mathf.Sin(a1) * radius);
                    Tri(b0, t0, b1); Tri(b1, t0, t1);
                    Tri(t0, top, t1);
                    Tri(b1, bot, b0);
                }
            }

            public void AddBall(Vector3 center, Vector3 size,
                                float yaw)
            {
                const int seg = 8, rings = 5;
                var pts = new Vector3[rings + 1][];
                for (int rI = 0; rI <= rings; rI++)
                {
                    float phi = rI / (float)rings * Mathf.PI;
                    pts[rI] = new Vector3[seg];
                    for (int s = 0; s < seg; s++)
                    {
                        float th = s / (float)seg * Mathf.PI * 2f;
                        Vector3 local = new Vector3(
                            Mathf.Sin(phi) * Mathf.Cos(th) *
                                size.x * 0.5f,
                            Mathf.Cos(phi) * size.y * 0.5f,
                            Mathf.Sin(phi) * Mathf.Sin(th) *
                                size.z * 0.5f);
                        pts[rI][s] = center + Rot(local, yaw);
                    }
                }
                for (int rI = 0; rI < rings; rI++)
                    for (int s = 0; s < seg; s++)
                    {
                        int s2 = (s + 1) % seg;
                        Tri(pts[rI][s], pts[rI + 1][s],
                            pts[rI][s2]);
                        Tri(pts[rI][s2], pts[rI + 1][s],
                            pts[rI + 1][s2]);
                    }
            }

            /// Roda: silinder sumbu X (lebar sepanjang X).
            public void AddWheel(Vector3 center, float radius,
                                 float width)
            {
                const int seg = 10;
                Vector3 lc = center - Vector3.right * width * 0.5f;
                Vector3 rc = center + Vector3.right * width * 0.5f;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i / (float)seg * Mathf.PI * 2f;
                    float a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                    var d0 = new Vector3(0f, Mathf.Cos(a0),
                                         Mathf.Sin(a0)) * radius;
                    var d1 = new Vector3(0f, Mathf.Cos(a1),
                                         Mathf.Sin(a1)) * radius;
                    Tri(lc + d0, rc + d0, lc + d1);
                    Tri(lc + d1, rc + d0, rc + d1);
                    Tri(lc, lc + d1, lc + d0);
                    Tri(rc, rc + d0, rc + d1);
                }
            }

            /// <summary>Quad decal di permukaan tanah a->b.</summary>
            public void AddGroundQuad(Vector3 a, Vector3 b,
                                      float width, float lift)
            {
                Vector3 dir = b - a; dir.y = 0f;
                dir.Normalize();
                Vector3 perp = new Vector3(dir.z, 0f, -dir.x) *
                               width * 0.5f;
                Vector3 aL = a - perp, aR = a + perp;
                Vector3 bL = b - perp, bR = b + perp;
                aL.y = HeightAt(aL.x, aL.z) + lift;
                aR.y = HeightAt(aR.x, aR.z) + lift;
                bL.y = HeightAt(bL.x, bL.z) + lift;
                bR.y = HeightAt(bR.x, bR.z) + lift;
                Tri(aL, bL, aR);
                Tri(aR, bL, bR);
            }
        }
    }
}
