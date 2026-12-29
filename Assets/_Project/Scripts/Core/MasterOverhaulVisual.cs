using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GameTycoon.Core
{
    /// <summary>
    /// Master Overhaul TAHAP 2 (visual-only, tanpa Collider/
    /// BuildingBase, tidak menyentuh HUD/Menu/gameplay/
    /// TerritoryManager/NavMesh/SaveLoad/ekonomi/
    /// RoadPlacementSystem):
    /// A. 10 kota cluster padat 35-60 bangunan (downtown
    ///    mid-rise + balai kota/polisi/pemadam/bank/mercado
    ///    + spesial maks 1/kota + pinggiran rumah), jalan
    ///    internal aspal/trotoar 2-3 silang + plaza, variasi
    ///    seed/rotasi/skyline per region, papan kecil rapi.
    /// C. 9 markas rival kompleks padat (rumah utama +
    ///    warehouse_rival + watchtower + container/props/
    ///    barak + kendaraan + jalan masuk + bendera faksi,
    ///    flag/label auto-hide saat region unlock).
    /// D2 Puerto Costa container PBR + kapal model HD,
    /// D3 Aerodromo hangar/menara/pesawat/truk,
    /// D4 Balai Kota town_hall ganti kotak kuning.
    /// E. Static mesh combine per material per paruh peta
    ///    (barat/timur) untuk bangunan/props kota+rival,
    ///    material cache/share, Cast Shadows off props
    ///    kecil, root kecil terdaftar PropCullingManager.
    /// Patch15 1.5: combine dipecah per CLUSTER (10 kota,
    /// 9 rival, port, aerodromo, statis grid 400 m) dengan
    /// LOD jarak: detail per material hanya aktif dekat
    /// kamera; jauh diganti proxy 1 mesh/cluster (decimate
    /// vertex-clustering + atlas tekstur GPU 2048, alpha
    /// clip, shadow cast off). Shadow detail hanya gedung
    /// besar; rumah kecil/props/dekorasi shadow off.
    /// Spawn lama konflik (TownAndRivalVisual kota/rival,
    /// SketchfabBestVisual detail kota, Prompt12 cluster
    /// villa/hacienda, NeutralTown/PasarKota/BalaiKota/
    /// compound diplomasi primitif) dimatikan agar tidak
    /// dobel bertumpuk. mexican_house_a TIDAK dipakai.
    /// </summary>
    public class MasterOverhaulVisual : MonoBehaviour
    {
        static readonly Vector2[] CityCenters =
            Prompt12VisualFinal.CityCenters;
        static readonly Vector2[] RivalCenters =
            Prompt12VisualFinal.RivalCenters;
        static readonly string[] RegionNames =
        {
            "Frontera Oeste", "Paso Fronterizo", "Mesa Alta",
            "Costa Esmeralda", "Valle Inicial",
            "Llanos del Centro", "Sierra Seca",
            "Bahia del Sur", "Rio del Sur", "Canon Rojo",
        };
        static readonly string[] BankNames =
        {
            "BANCO DEL NORTE", "BANCO DE LA FRONTERA",
            "BANCO DE LA MESA", "BANCO DEL PUERTO",
            "BANCO DEL VALLE", "BANCO DE LOS LLANOS",
            "BANCO DE LA SIERRA", "BANCO DE LA BAHIA",
            "BANCO DEL RIO", "BANCO DEL CANON",
        };
        static readonly string[] ShopNames =
        {
            "MERCADO DEL NORTE", "TIENDA LA FRONTERA",
            "MERCADO LA MESA", "MERCADO DEL PUERTO",
            "MERCADO CENTRAL", "TIENDA LOS LLANOS",
            "MERCADO LA SIERRA", "TIENDA LA BAHIA",
            "FARMACIA DEL RIO", "TIENDA EL CANON",
        };
        static readonly string[] RivalNames =
        {
            "LOS HALCONES DEL NORTE", "CARTEL DEL RIO BRAVO",
            "LA CORONA DEL DESIERTO", "CARTEL ESCORPION",
            "", "LOS HALCONES",
            "LA HERMANDAD ROJA", "LOS TIBURONES DEL SUR",
            "CARTEL DEL RIO HONDO", "LOS ESCORPIONES ROJOS",
        };
        static readonly Color[] RivalColors =
        {
            new Color(0.62f, 0.16f, 0.14f),
            new Color(0.38f, 0.20f, 0.52f),
            new Color(0.70f, 0.38f, 0.10f),
            new Color(0.50f, 0.14f, 0.55f),
            Color.white,
            new Color(0.55f, 0.18f, 0.16f),
            new Color(0.72f, 0.12f, 0.12f),
            new Color(0.32f, 0.16f, 0.48f),
            new Color(0.60f, 0.20f, 0.12f),
            new Color(0.68f, 0.32f, 0.08f),
        };
        // Spesial >25k maks 1/kota, tidak diulang banyak:
        // san_vicente 60k x3, industrial 67k x2,
        // house_oil 38k x2, italian 25k x2, venezuelan x1.
        static readonly string[] Specials =
        {
            "san_vicente", "venezuelan", "italian",
            "house_oil", "san_vicente", "industrial",
            "italian", "san_vicente", "house_oil",
            "industrial",
        };
        static readonly float[] CityYaw =
            { -8f, 5f, -5f, 9f, 0f, -6f, 4f, 7f, -5f, 4f };

        bool _applied;
        static bool s_applied;
        float _delay = 1.7f;
        float _timer;
        Transform _root;
        Transform _stage;
        Transform _cull;
        readonly Dictionary<string, Material> _mats =
            new Dictionary<string, Material>();
        readonly List<(int region, GameObject flag,
            GameObject label)> _rivalMarks =
            new List<(int, GameObject, GameObject)>();
        readonly Dictionary<string, CombineBuilder> _combine =
            new Dictionary<string, CombineBuilder>();
        readonly Dictionary<string, Material> _combineMats =
            new Dictionary<string, Material>();
        // ---- Patch15 1.5 LOD cluster ----
        class Cluster
        {
            public string Name;
            public Vector3 Center;
            public float Radius;
            public GameObject DetailRoot;
            public GameObject ProxyRoot;
            public bool DetailOn;
            public long DetailTris, ProxyTris;
            public int DetailRend, ProxyRend;
        }
        class ProxyBuilder
        {
            public readonly List<Vector3> SumP =
                new List<Vector3>();
            public readonly List<Vector3> SumN =
                new List<Vector3>();
            public readonly List<Vector2> SumUv =
                new List<Vector2>();
            public readonly List<int> Cnt = new List<int>();
            public readonly List<int> I = new List<int>();
            public readonly Dictionary<(int, int, int, int),
                int> Map =
                new Dictionary<(int, int, int, int), int>();
        }
        readonly Dictionary<string, Cluster> _clusters =
            new Dictionary<string, Cluster>();
        readonly Dictionary<string, ProxyBuilder> _proxy =
            new Dictionary<string, ProxyBuilder>();
        readonly List<GameObject> _farHideTexts =
            new List<GameObject>();
        string _cluster = "Umum";
        float _lodTimer;
        bool _textOn = true;
        Camera.MobileIsometricCamera _iso;
        RenderTexture _atlas;
        Material _proxyMat;
        Material _blitMat;
        UnityEngine.Rendering.CommandBuffer _atlasCb;
        Mesh _atlasQuad;
        readonly List<Material> _blitMats =
            new List<Material>();
        int _atlasNext;
        readonly Dictionary<int, Rect> _tiles =
            new Dictionary<int, Rect>();
        const int AtlasSize = 2048, TileSize = 96,
                  TileInset = 14, TilesPerRow = 21;
        public int ProxyMeshes { get; private set; }
        public long ProxyTris { get; private set; }
        public int AtlasTiles => _tiles.Count;

        public int CityBuildings { get; private set; }
        public int RivalBases { get; private set; }
        public int CombinedMeshes { get; private set; }
        public long CombinedTris { get; private set; }
        public int[] BuildingsPerCity { get; } = new int[10];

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
            if (FindFirstObjectByType<MasterOverhaulVisual>()
                != null) return;
            new GameObject("MasterOverhaulBootstrap")
                .AddComponent<MasterOverhaulVisual>();
        }

        void Update()
        {
            if (!_applied)
            {
                _delay -= Time.unscaledDeltaTime;
                if (_delay <= 0f) Apply();
                return;
            }
            _timer -= Time.unscaledDeltaTime;
            if (_timer <= 0f)
            {
                _timer = 1.0f;
                RefreshRivalMarks();
            }
            _lodTimer -= Time.unscaledDeltaTime;
            if (_lodTimer <= 0f)
            {
                _lodTimer = 0.3f;
                RefreshLod();
            }
        }

        // ------------------------------------------------ material
        Material Mat(string name, Color c, float smooth = 0.14f,
                     float alpha = 1f, bool emission = false)
        {
            if (_mats.TryGetValue(name, out var m)) return m;
            m = new Material(Shader.Find(
                "Universal Render Pipeline/Lit")) { name = name };
            var col = c; col.a = alpha;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Cull", 0f);
            if (alpha < 1f)
            {
                m.SetFloat("_Surface", 1f);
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

        Material TexMat(string name, string resMat, Color tint,
                        float scaleX, float scaleY)
        {
            if (_mats.TryGetValue(name, out var m)) return m;
            var src = Resources.Load<Material>(resMat);
            if (src == null) return Mat(name, tint, 0.08f);
            m = new Material(src) { name = name };
            m.SetColor("_BaseColor", tint);
            m.mainTextureScale = new Vector2(scaleX, scaleY);
            m.enableInstancing = true;
            _mats[name] = m;
            return m;
        }

        Material Hd(string name, Color fallback)
        {
            string key = "HD_" + name;
            if (_mats.TryGetValue(key, out var m)) return m;
            m = Resources.Load<Material>("HD/" + name);
            if (m == null) m = Mat(key, fallback);
            _mats[key] = m;
            return m;
        }

        // -------------------------------------------------- combine
        class CombineBuilder
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Vector4> T = new List<Vector4>();
            public readonly List<Vector2> Uv = new List<Vector2>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<int> I = new List<int>();
        }

        CombineBuilder CB(Material mat, float worldX, bool shadow)
        {
            string key = _cluster + "|" +
                         (shadow ? "S|" : "N|") +
                         mat.GetInstanceID();
            if (!_combine.TryGetValue(key, out var cb))
            {
                cb = new CombineBuilder();
                _combine[key] = cb;
                _combineMats[key] = mat;
            }
            return cb;
        }

        void AddMesh(Material mat, Mesh mesh, Matrix4x4 mtx,
                     bool shadow)
        {
            if (mat == null || mesh == null) return;
            float wx = mtx.GetColumn(3).x;
            var cb = CB(mat, wx, shadow);
            int baseIdx = cb.V.Count;
            var verts = mesh.vertices;
            var norms = mesh.normals;
            var tangs = mesh.tangents;
            var uvs = mesh.uv;
            var cols = mesh.colors;
            Matrix4x4 nrm = mtx.inverse.transpose;
            for (int i = 0; i < verts.Length; i++)
            {
                cb.V.Add(mtx.MultiplyPoint3x4(verts[i]));
                cb.N.Add(norms.Length > i
                    ? nrm.MultiplyVector(norms[i]).normalized
                    : Vector3.up);
                if (tangs.Length > i)
                {
                    Vector3 tv = mtx.MultiplyVector(
                        new Vector3(tangs[i].x, tangs[i].y,
                                    tangs[i].z));
                    cb.T.Add(new Vector4(tv.x, tv.y, tv.z,
                                         tangs[i].w));
                }
                else cb.T.Add(new Vector4(1f, 0f, 0f, 1f));
                cb.Uv.Add(uvs.Length > i ? uvs[i] : Vector2.zero);
                cb.C.Add(cols.Length > i ? cols[i] : Color.white);
            }
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var tris = mesh.GetTriangles(sub);
                for (int i = 0; i < tris.Length; i++)
                    cb.I.Add(baseIdx + tris[i]);
            }
            AddProxyMesh(mat, mesh, mtx);
        }

        // ---------------- Patch15 1.5 proxy jauh ----------------
        float ProxyCell() =>
            _cluster.StartsWith("Statis") ? 1.25f :
            _cluster == "Port" || _cluster == "Aero" ? 1.15f :
            0.95f;

        // ---- Patch15 TAHAP 2 klasifikasi proxy ----
        static bool NameHas(string n, params string[] words)
        {
            foreach (var w in words)
                if (n.Contains(w)) return true;
            return false;
        }

        static bool IsVegMat(Material mat)
        {
            if (mat == null) return false;
            string n = mat.name.ToLowerInvariant();
            return NameHas(n, "tajuk", "pinus", "pine",
                "daun", "leaf", "foliage", "canopy", "palem",
                "palm", "pohon", "tree", "saguaro", "kaktus",
                "cactus", "jacaranda");
        }

        static bool IsPineMat(Material mat)
        {
            if (mat == null) return false;
            string n = mat.name.ToLowerInvariant();
            return NameHas(n, "pinus", "pine");
        }

        static bool IsRoofMat(Material mat)
        {
            if (mat == null) return false;
            string n = mat.name.ToLowerInvariant();
            return NameHas(n, "m2roof", "roof", "atap",
                "genteng", "tile", "telha", "terra", "teja",
                "terakota", "terracotta");
        }

        // Warna solid tile atlas proxy: tajuk hijau bioma /
        // atap terakota. Tekstur asli tidak digambar agar
        // zoom-out tidak jadi abu gelap/hitam akibat
        // tekstur gelap + UV rata-rata + mip bleed.
        static bool ProxySolidColor(Material mat, out Color c)
        {
            c = Color.white;
            if (mat == null) return false;
            string n = mat.name.ToLowerInvariant();
            if (IsRoofMat(mat))
            {
                // Basis terakota 0,58/0,32/0,22 (sama
                // Mat_AtapTerakota kota tepi) + variasi
                // kecil deterministik per material.
                int h = Mathf.Abs(mat.name.GetHashCode()) % 5;
                float v = (h - 2) * 0.018f;
                c = new Color(0.58f + v, 0.32f + v * 0.6f,
                              0.22f + v * 0.4f, 1f);
                return true;
            }
            if (!IsVegMat(mat)) return false;
            if (n.Contains("tajukgelap"))
                c = new Color(0.13f, 0.34f, 0.15f, 1f);
            else if (n.Contains("tajukterang"))
                c = new Color(0.23f, 0.46f, 0.19f, 1f);
            else if (IsPineMat(mat))
                c = new Color(0.11f, 0.32f, 0.17f, 1f);
            else if (NameHas(n, "saguaro", "kaktus", "cactus"))
                c = new Color(0.22f, 0.42f, 0.25f, 1f);
            else if (NameHas(n, "palem", "palm"))
                c = new Color(0.20f, 0.47f, 0.22f, 1f);
            else
                c = new Color(0.17f, 0.42f, 0.18f, 1f);
            return true;
        }

        Rect AtlasTile(Material mat)
        {
            int id = mat.GetInstanceID();
            if (_tiles.TryGetValue(id, out var rect)) return rect;
            if (_atlas == null)
            {
                _atlas = new RenderTexture(AtlasSize, AtlasSize,
                    0, RenderTextureFormat.ARGB32)
                {
                    name = "AtlasProxyM2",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    useMipMap = true,
                    autoGenerateMips = false,
                };
                _atlas.Create();
                // Tile digambar quad via CommandBuffer dengan
                // Sprites/Default (premultiplied: rgb tekstur
                // x tint utuh walau alpha tekstur kosong;
                // alpha hanya dipakai proxy cutout daun).
                // Shader URP di CommandBuffer mentah menggambar
                // tekstur bump default (terbukti uji atlas).
                _blitMat = new Material(Shader.Find(
                    "Sprites/Default"))
                    { name = "Mat_BlitAtlasProxy" };
                _atlasQuad = new Mesh { name = "QuadAtlas" };
                _atlasQuad.vertices = new[]
                {
                    Vector3.zero, Vector3.right,
                    new Vector3(1f, 1f, 0f), Vector3.up,
                };
                _atlasQuad.uv = new[]
                {
                    Vector2.zero, Vector2.right,
                    Vector2.one, Vector2.up,
                };
                _atlasQuad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                _atlasCb =
                    new UnityEngine.Rendering.CommandBuffer
                    { name = "AtlasProxyM2" };
                _atlasCb.SetRenderTarget(_atlas);
                _atlasCb.ClearRenderTarget(true, true,
                                           Color.clear);
                _atlasCb.SetViewport(new Rect(0, 0,
                    AtlasSize, AtlasSize));
                _atlasCb.SetViewProjectionMatrices(
                    Matrix4x4.identity,
                    Matrix4x4.Ortho(0, AtlasSize, 0,
                                    AtlasSize, -1f, 1f));
            }
            int idx = _atlasNext++;
            int col = idx % TilesPerRow;
            int row = idx / TilesPerRow;
            int px = col * TileSize + TileInset;
            int pyBottom = row * TileSize + TileInset;
            int inner = TileSize - TileInset * 2;
            rect = new Rect(px / (float)AtlasSize,
                pyBottom / (float)AtlasSize,
                inner / (float)AtlasSize,
                inner / (float)AtlasSize);
            _tiles[id] = rect;
            // Gambar tekstur material ke tile (tint baseColor /
            // emission dibakar; alpha tekstur dipertahankan
            // untuk alpha-clip daun). Tanpa tekstur: tile
            // putih ditint warna material.
            Texture tex = mat.mainTexture;
            Color tint = mat.HasProperty("_BaseColor")
                ? mat.GetColor("_BaseColor")
                : mat.HasProperty("_ShallowColor")
                    ? mat.GetColor("_ShallowColor")
                : mat.HasProperty("_DeepColor")
                    ? mat.GetColor("_DeepColor")
                : mat.HasProperty("_Color")
                    ? mat.GetColor("_Color")
                : mat.HasProperty("_Tint")
                    ? mat.GetColor("_Tint") : Color.white;
            if (mat.IsKeywordEnabled("_EMISSION") &&
                mat.HasProperty("_EmissionColor"))
            {
                var em = mat.GetColor("_EmissionColor");
                tint = new Color(
                    Mathf.Max(tint.r, Mathf.Min(em.r, 1f)),
                    Mathf.Max(tint.g, Mathf.Min(em.g, 1f)),
                    Mathf.Max(tint.b, Mathf.Min(em.b, 1f)), 1f);
            }
            tint.a = 1f;
            // Patch15 TAHAP 2: atap/tajuk = tile solid
            // terakota/hijau bioma (tekstur diabaikan).
            bool solid = ProxySolidColor(mat, out Color solidC);
            if (solid) tint = solidC;
            // Material instance per tile (MPB diabaikan
            // SRP Batcher untuk _BaseMap di jalur ini).
            var bm = new Material(_blitMat);
            bm.SetColor("_Color", tint);
            bm.SetTexture("_MainTex",
                solid || tex == null
                    ? Texture2D.whiteTexture : tex);
            _blitMats.Add(bm);
            var mtx = Matrix4x4.TRS(
                new Vector3(px, pyBottom, 0f),
                Quaternion.identity,
                new Vector3(inner, inner, 1f));
            _atlasCb.DrawMesh(_atlasQuad, mtx, bm, 0, -1);
            return rect;
        }

        /// Decimate vertex-clustering per instance ke proxy
        /// cluster: vertex dalam sel yang sama (per material)
        /// dirata-rata (posisi/normal/UV atlas), segitiga
        /// degenerate/detail sangat kecil dibuang. Detail
        /// dekat kamera tidak disentuh (LOD), jadi UV/normal
        /// close-up utuh; proxy hanya tampil jauh.
        void AddProxyMesh(Material mat, Mesh mesh, Matrix4x4 mtx)
        {
            if (mat == null || mesh == null) return;
            var verts = mesh.vertices;
            if (verts.Length == 0) return;
            // Detail kecil (tiang pagar, lampu, peti mungil)
            // hilang di proxy jauh: tidak terlihat zoom-out.
            Vector3 mn = mtx.MultiplyPoint3x4(verts[0]);
            Vector3 mx = mn;
            for (int i = 1; i < verts.Length; i++)
            {
                Vector3 w = mtx.MultiplyPoint3x4(verts[i]);
                mn = Vector3.Min(mn, w);
                mx = Vector3.Max(mx, w);
            }
            Vector3 size = mx - mn;
            if (size.x < 1.5f && size.y < 1.5f &&
                size.z < 1.5f && mesh.triangles.Length < 150)
                return;
            bool cutout = mat.IsKeywordEnabled(
                    "_ALPHATEST_ON") ||
                (mat.HasProperty("_AlphaClip") &&
                 mat.GetFloat("_AlphaClip") > 0.5f);
            string pkey = _cluster + (cutout ? "|C" : "|O");
            if (!_proxy.TryGetValue(pkey, out var pb))
            {
                pb = new ProxyBuilder();
                _proxy[pkey] = pb;
            }
            Rect tile = AtlasTile(mat);
            // Patch15 TAHAP 2: vegetasi proxy bukan hasil
            // decimate (menyusut jadi titik jarang), tapi
            // blob tajuk/kerucut pinus low-poly per sel
            // 15 m dari vertex tajuk asli, mesh gabungan
            // per cluster/chunk, hijau solid atlas.
            if (IsVegMat(mat))
            {
                AddProxyCanopy(pb, mat, mesh, mtx, tile);
                return;
            }
            bool roofMat = IsRoofMat(mat);
            int tileIdx = _tiles.Count; // pembeda sel saja
            // Kunci sel memakai id material agar UV antar
            // material tidak tercampur.
            int matKey = mat.GetInstanceID();
            Vector2 uvScale = mat.mainTexture != null
                ? mat.mainTextureScale : Vector2.one;
            Vector2 uvOff = mat.mainTexture != null
                ? mat.mainTextureOffset : Vector2.zero;
            bool hasTex = mat.mainTexture != null;
            var norms = mesh.normals;
            var uvs = mesh.uv;
            Matrix4x4 nrm = mtx.inverse.transpose;
            float cell = ProxyCell();
            // Patch15 TAHAP 2: atap geometris. Banyak
            // material atap model tidak bernama roof/atap
            // dan teksturnya gelap/hitam di atlas.
            // Segitiga menghadap atas di 28% teratas mesh
            // bangunan (tinggi >3,5) diwarnai tile solid
            // terakota, kecuali permukaan tanah/jalan/air.
            string mnLow = mat.name.ToLowerInvariant();
            bool groundLike = NameHas(mnLow, "aspal",
                "asphalt", "jalan", "road", "trotoar",
                "sidewalk", "plaza", "blok", "runway",
                "apron", "air", "water", "laut", "sungai",
                "pool", "kolam", "grass", "rumput", "tanah",
                "ground", "terrain", "pad", "lantai",
                "floor", "deck", "jembatan", "bridge",
                "marka", "beton", "concrete");
            var roofTop = new bool[verts.Length];
            Rect roofTile = tile;
            if (!groundLike && !roofMat && size.y > 3.5f &&
                Mathf.Max(size.x, size.z) > 3f)
            {
                if (_roofProxyMat == null)
                    _roofProxyMat = Mat(
                        "Mat_ProxyAtapTerakota",
                        new Color(0.58f, 0.32f, 0.22f), 0.1f);
                roofTile = AtlasTile(_roofProxyMat);
                float topY = mn.y + size.y * 0.72f;
                for (int sub = 0; sub < mesh.subMeshCount;
                     sub++)
                {
                    var tt = mesh.GetTriangles(sub);
                    for (int i = 0; i + 2 < tt.Length; i += 3)
                    {
                        Vector3 a = mtx.MultiplyPoint3x4(
                            verts[tt[i]]);
                        Vector3 b = mtx.MultiplyPoint3x4(
                            verts[tt[i + 1]]);
                        Vector3 c2 = mtx.MultiplyPoint3x4(
                            verts[tt[i + 2]]);
                        Vector3 fn = Vector3.Cross(
                            b - a, c2 - a);
                        if (fn.sqrMagnitude < 0.0001f)
                            continue;
                        fn.Normalize();
                        float cy = (a.y + b.y + c2.y) / 3f;
                        if (Mathf.Abs(fn.y) > 0.62f &&
                            cy > topY)
                        {
                            roofTop[tt[i]] = true;
                            roofTop[tt[i + 1]] = true;
                            roofTop[tt[i + 2]] = true;
                        }
                    }
                }
            }
            var map = new int[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 w = mtx.MultiplyPoint3x4(verts[i]);
                var key = (Mathf.FloorToInt(w.x / cell),
                           Mathf.FloorToInt(w.y / cell),
                           Mathf.FloorToInt(w.z / cell),
                           matKey * 2 + (roofTop[i] ? 1 : 0));
                Vector2 uv;
                if (roofTop[i])
                    uv = new Vector2(
                        roofTile.x + roofTile.width * 0.5f,
                        roofTile.y + roofTile.height * 0.5f);
                else if (hasTex && uvs.Length > i)
                {
                    Vector2 t = Vector2.Scale(uvs[i], uvScale)
                                + uvOff;
                    t.x -= Mathf.Floor(t.x);
                    t.y -= Mathf.Floor(t.y);
                    uv = new Vector2(
                        tile.x + t.x * tile.width,
                        tile.y + t.y * tile.height);
                }
                else
                    uv = new Vector2(tile.x + tile.width * 0.5f,
                                     tile.y + tile.height * 0.5f);
                Vector3 n = norms.Length > i
                    ? nrm.MultiplyVector(norms[i]).normalized
                    : Vector3.up;
                // Patch15 TAHAP 2: normal atap/permukaan
                // menghadap atas dipaksa ke atas agar
                // proxy zoom-out terang terakota, bukan
                // abu gelap akibat normal rata-rata tepi.
                if (roofMat || roofTop[i] || n.y > 0.55f)
                    n = Vector3.up;
                if (!pb.Map.TryGetValue(key, out int vi))
                {
                    vi = pb.Cnt.Count;
                    pb.Map[key] = vi;
                    pb.SumP.Add(w);
                    pb.SumN.Add(n);
                    pb.SumUv.Add(uv);
                    pb.Cnt.Add(1);
                }
                else
                {
                    pb.SumP[vi] += w;
                    pb.SumN[vi] += n;
                    pb.SumUv[vi] += uv;
                    pb.Cnt[vi]++;
                }
                map[i] = vi;
            }
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var tris = mesh.GetTriangles(sub);
                for (int i = 0; i + 2 < tris.Length; i += 3)
                {
                    int a = map[tris[i]], b = map[tris[i + 1]],
                        c = map[tris[i + 2]];
                    if (a == b || b == c || a == c) continue;
                    pb.I.Add(a); pb.I.Add(b); pb.I.Add(c);
                }
            }
            _ = tileIdx;
        }

        /// Blob tajuk proxy: vertex tajuk dikelompokkan
        /// sel 15 m; tiap sel berisi cukup vertex jadi
        /// satu blob oktahedron membulat (pinus: kerucut
        /// 6 sisi). Radius besar saling tumpang tindih
        /// agar hutan zoom-out lebat hijau. Gurun
        /// (bioma 2) radius kecil agar saguaro tidak jadi
        /// semak raksasa. UV = tengah tile hijau solid.
        void AddProxyCanopy(ProxyBuilder pb, Material mat,
                            Mesh mesh, Matrix4x4 mtx, Rect tile)
        {
            var verts = mesh.vertices;
            var cells =
                new Dictionary<(int, int),
                    (Vector3 sum, int cnt, float minY,
                     float maxY, float minX, float maxX,
                     float minZ, float maxZ)>();
            for (int i = 0; i < verts.Length; i++)
            {
                Vector3 w = mtx.MultiplyPoint3x4(verts[i]);
                var key = (Mathf.FloorToInt(w.x / 15f),
                           Mathf.FloorToInt(w.z / 15f));
                if (!cells.TryGetValue(key, out var c))
                    c = (Vector3.zero, 0, w.y, w.y,
                         w.x, w.x, w.z, w.z);
                c.sum += w; c.cnt++;
                c.minY = Mathf.Min(c.minY, w.y);
                c.maxY = Mathf.Max(c.maxY, w.y);
                c.minX = Mathf.Min(c.minX, w.x);
                c.maxX = Mathf.Max(c.maxX, w.x);
                c.minZ = Mathf.Min(c.minZ, w.z);
                c.maxZ = Mathf.Max(c.maxZ, w.z);
                cells[key] = c;
            }
            bool pine = IsPineMat(mat);
            Vector2 uv = new Vector2(
                tile.x + tile.width * 0.5f,
                tile.y + tile.height * 0.5f);
            foreach (var c in cells.Values)
            {
                if (c.cnt < 2) continue;
                Vector3 avg = c.sum / c.cnt;
                float spread = Mathf.Max(c.maxX - c.minX,
                                         c.maxZ - c.minZ);
                int biome = BiomeMexico.DominantBiome(
                    avg.x, avg.z);
                float radius = Mathf.Clamp(
                    spread * 0.55f, 4.6f, 8.6f);
                if (biome == 2)
                    radius = Mathf.Min(radius, 3.6f);
                int baseIdx = pb.Cnt.Count;
                void AddV(Vector3 p, Vector3 n)
                {
                    pb.SumP.Add(p);
                    pb.SumN.Add(n);
                    pb.SumUv.Add(uv);
                    pb.Cnt.Add(1);
                }
                if (pine)
                {
                    float hgt = Mathf.Clamp(
                        (c.maxY - c.minY) * 0.95f, 8f, 17f);
                    Vector3 baseC = new Vector3(
                        avg.x, c.minY + 0.5f, avg.z);
                    Vector3 apex = new Vector3(
                        avg.x, c.minY + 0.5f + hgt, avg.z);
                    AddV(apex, Vector3.up);
                    for (int k = 0; k < 6; k++)
                    {
                        float ang = k / 6f * Mathf.PI * 2f;
                        Vector3 dir = new Vector3(
                            Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                        AddV(baseC + dir * radius,
                             (dir + Vector3.up * 0.45f)
                                 .normalized);
                    }
                    for (int k = 0; k < 6; k++)
                    {
                        int a = baseIdx + 1 + k;
                        int b = baseIdx + 1 + (k + 1) % 6;
                        pb.I.Add(baseIdx); pb.I.Add(b);
                        pb.I.Add(a);
                    }
                }
                else
                {
                    float cy = (c.minY + c.maxY) * 0.5f + 0.8f;
                    float ry = Mathf.Max(radius * 0.72f,
                        (c.maxY - c.minY) * 0.55f);
                    Vector3 center = new Vector3(
                        avg.x, cy, avg.z);
                    AddV(center + Vector3.up * ry, Vector3.up);
                    AddV(center - Vector3.up * ry,
                         Vector3.down);
                    for (int k = 0; k < 6; k++)
                    {
                        float ang = k / 6f * Mathf.PI * 2f +
                            (avg.x + avg.z) * 0.01f;
                        Vector3 dir = new Vector3(
                            Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                        AddV(center + dir * radius,
                             (dir + Vector3.up * 0.5f)
                                 .normalized);
                    }
                    for (int k = 0; k < 6; k++)
                    {
                        int a = baseIdx + 2 + k;
                        int b = baseIdx + 2 + (k + 1) % 6;
                        pb.I.Add(baseIdx); pb.I.Add(a);
                        pb.I.Add(b);
                        pb.I.Add(baseIdx + 1); pb.I.Add(b);
                        pb.I.Add(a);
                    }
                }
            }
        }

        Cluster GetCluster(string name, Vector3 center,
                           float radius)
        {
            if (!_clusters.TryGetValue(name, out var cl))
            {
                cl = new Cluster
                {
                    Name = name, Center = center,
                    Radius = radius,
                };
                var d = new GameObject("M2Detail_" + name);
                d.transform.SetParent(_root, false);
                var px = new GameObject("M2Proxy_" + name);
                px.transform.SetParent(_root, false);
                cl.DetailRoot = d;
                cl.ProxyRoot = px;
                d.SetActive(false);
                _clusters[name] = cl;
            }
            return cl;
        }

        void SetCluster(string name, Vector3 center,
                        float radius)
        {
            _cluster = name;
            GetCluster(name, center, radius);
        }

        Material _proxyMatCutout;
        Material _roofProxyMat;
        Material ProxyMat(bool cutout)
        {
            if (cutout && _proxyMatCutout != null)
                return _proxyMatCutout;
            if (!cutout && _proxyMat != null) return _proxyMat;
            var m = new Material(Shader.Find(
                "Universal Render Pipeline/Lit"))
                { name = cutout ? "Mat_ProxyAtlasCutoutM2"
                                : "Mat_ProxyAtlasM2" };
            m.SetTexture("_BaseMap", _atlas);
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.06f);
            m.SetFloat("_Cull", 0f);
            if (cutout)
            {
                m.SetFloat("_AlphaClip", 1f);
                m.SetFloat("_Cutoff", 0.42f);
                m.EnableKeyword("_ALPHATEST_ON");
                _proxyMatCutout = m;
            }
            else _proxyMat = m;
            return m;
        }

        /// Selesaikan detail+proxy satu cluster, bebaskan
        /// builder. Proxy = 1 renderer/cluster.
        void FinishCluster(string name)
        {
            var cl = GetCluster(name, Vector3.zero, 100f);
            var done = new List<string>();
            foreach (var kv in _combine)
            {
                if (!kv.Key.StartsWith(name + "|")) continue;
                done.Add(kv.Key);
                var cb = kv.Value;
                if (cb.I.Count == 0) continue;
                var mesh = new Mesh
                {
                    name = "M2Detail_" + kv.Key,
                    indexFormat = IndexFormat.UInt32,
                };
                mesh.SetVertices(cb.V);
                mesh.SetNormals(cb.N);
                mesh.SetTangents(cb.T);
                mesh.SetUVs(0, cb.Uv);
                mesh.SetColors(cb.C);
                mesh.SetTriangles(cb.I, 0);
                mesh.RecalculateBounds();
                var go = new GameObject("M2Detail_" + kv.Key);
                go.transform.SetParent(
                    cl.DetailRoot.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = _combineMats[kv.Key];
                r.shadowCastingMode = kv.Key.Contains("|S|")
                    ? ShadowCastingMode.On
                    : ShadowCastingMode.Off;
                r.receiveShadows = true;
                CombinedMeshes++;
                CombinedTris += cb.I.Count / 3;
                cl.DetailRend++;
                cl.DetailTris += cb.I.Count / 3;
            }
            foreach (var k in done)
            {
                _combine.Remove(k);
                _combineMats.Remove(k);
            }
            foreach (bool cutout in new[] { false, true })
            {
            string pkey = name + (cutout ? "|C" : "|O");
            if (_proxy.TryGetValue(pkey, out var pb) &&
                pb.I.Count > 0)
            {
                int nv = pb.Cnt.Count;
                var verts = new Vector3[nv];
                var norms = new Vector3[nv];
                var uvs = new Vector2[nv];
                for (int i = 0; i < nv; i++)
                {
                    float inv = 1f / pb.Cnt[i];
                    verts[i] = pb.SumP[i] * inv;
                    Vector3 n = pb.SumN[i] * inv;
                    norms[i] = n.sqrMagnitude > 0.001f
                        ? n.normalized : Vector3.up;
                    uvs[i] = pb.SumUv[i] * inv;
                }
                var mesh = new Mesh
                {
                    name = "M2Proxy_" + name,
                    indexFormat = IndexFormat.UInt32,
                };
                mesh.SetVertices(verts);
                mesh.SetNormals(norms);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(pb.I, 0);
                mesh.RecalculateBounds();
                var go = new GameObject("M2ProxyMesh_" + name +
                    (cutout ? "_Cutout" : ""));
                go.transform.SetParent(
                    cl.ProxyRoot.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = ProxyMat(cutout);
                // Proxy jauh: shadow cast+receive off
                // (Patch15 TAHAP 2: shadow map se-peta
                // membuat atap proxy hitam zoom-out;
                // detail dekat tetap berbayangan penuh).
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                ProxyMeshes++;
                ProxyTris += pb.I.Count / 3;
                cl.ProxyRend++;
                cl.ProxyTris += pb.I.Count / 3;
                _proxy.Remove(pkey);
            }
            }
        }

        /// LOD jarak: detail cluster hanya bila zoom dekat
        /// dan fokus kamera dekat cluster; selain itu proxy
        /// 1 mesh. Teks papan/label kecil disembunyikan saat
        /// zoom jauh (tidak terbaca, hemat draw call).
        public void RefreshLod()
        {
            if (_clusters.Count == 0) return;
            if (_iso == null)
            {
                var cam = UnityEngine.Camera.main;
                if (cam != null)
                    _iso = cam.GetComponent<
                        Camera.MobileIsometricCamera>();
            }
            float zoom = _iso != null ? _iso.DesiredZoom : 200f;
            Vector3 focus = _iso != null
                ? _iso.DesiredTarget : Vector3.zero;
            int detailClusters = 0;
            foreach (var cl in _clusters.Values)
            {
                float dist = Vector2.Distance(
                    new Vector2(focus.x, focus.z),
                    new Vector2(cl.Center.x, cl.Center.z));
                float limit = cl.Radius + zoom * 0.85f + 60f;
                // Patch15 TAHAP 2 hysteresis anti-pop:
                // masuk detail zoom<330 & dist<limit,
                // keluar baru zoom>395 / dist>limit*1,25.
                bool detail = cl.DetailOn
                    ? zoom < 395f && dist < limit * 1.25f
                    : zoom < 330f && dist < limit;
                if (detail) detailClusters++;
                if (detail == cl.DetailOn &&
                    cl.DetailRoot.activeSelf == detail) continue;
                cl.DetailOn = detail;
                cl.DetailRoot.SetActive(detail);
                cl.ProxyRoot.SetActive(!detail);
            }
            // Hysteresis teks papan: tampil <415,
            // sembunyi >445.
            bool showText = _textOn ? zoom < 445f
                                    : zoom < 415f;
            _textOn = showText;
            foreach (var go in _farHideTexts)
                if (go != null && go.activeSelf != showText)
                    go.SetActive(showText);
            _ = detailClusters;
        }

        void AddRenderer(Renderer r, bool shadow)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;
            var mesh = mf.sharedMesh;
            var mats = r.sharedMaterials;
            if (mats.Length <= 1)
            {
                AddMesh(mats.Length == 1 ? mats[0] : null, mesh,
                        r.transform.localToWorldMatrix, shadow);
                return;
            }
            // Multi-material: pisah per submesh.
            var verts = mesh.vertices;
            for (int sub = 0; sub < mesh.subMeshCount &&
                              sub < mats.Length; sub++)
            {
                var tris = mesh.GetTriangles(sub);
                if (tris.Length == 0) continue;
                var subMesh = new Mesh();
                subMesh.vertices = verts;
                subMesh.normals = mesh.normals;
                subMesh.tangents = mesh.tangents;
                subMesh.uv = mesh.uv;
                if (mesh.colors.Length > 0)
                    subMesh.colors = mesh.colors;
                subMesh.triangles = tris;
                AddMesh(mats[sub], subMesh,
                        r.transform.localToWorldMatrix, shadow);
                DestroyObj(subMesh);
            }
        }

        static void DestroyObj(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        // ---------------------------------------------------- spawn
        /// <summary>Spawn model Sketchfab ke staging, bake ke
        /// combine per material, instance dihancurkan.</summary>
        bool Spawn(string key, float x, float z, float yaw,
                   float scale, bool shadow = true,
                   float yOff = 0f)
        {
            var prefab = Resources.Load<GameObject>(
                "Sketchfab/" + key);
            if (prefab == null) return false;
            var go = Instantiate(prefab, _stage);
            go.name = "M2_" + key;
            go.transform.position = new Vector3(x,
                Prompt12VisualFinal.Height12(x, z) + yOff, z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            foreach (var c in
                     go.GetComponentsInChildren<Collider>(true))
                DestroyObj(c);
            SketchfabBestVisual.MuteRoofColors(go, key);
            if (key == "industrial")
                SketchfabBestVisual.FixIndustrial(go);
            // Slab tanah/aspal bawaan model dibuang.
            foreach (var r in
                     go.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.gameObject.name.ToLowerInvariant();
                string mn = r.sharedMaterial != null
                    ? r.sharedMaterial.name.ToLowerInvariant() : "";
                bool slab = n.StartsWith("acera") ||
                    n.StartsWith("asfalto") ||
                    n.StartsWith("limites") ||
                    n.Contains("chao") || mn.Contains("chao") ||
                    (r.bounds.size.y < 0.5f &&
                     r.bounds.size.x * r.bounds.size.z > 90f &&
                     r.bounds.min.y < go.transform.position.y + 0.4f);
                if (slab) DestroyObj(r);
            }
            // Patch15 1.5: rumah kecil/kendaraan/kaktus
            // shadow cast off; gedung besar/publik saja.
            if (key == "brick_house" ||
                key == "mexican_house_b" ||
                key == "cactus_pack" ||
                key.StartsWith("veh_"))
                shadow = false;
            foreach (var r in
                     go.GetComponentsInChildren<Renderer>(true))
                if (r.enabled) AddRenderer(r, shadow);
            DestroyObj(go);
            return true;
        }

        bool SpawnHd(string key, float x, float y, float z,
                     float yaw, float scale, bool shadow = false)
        {
            var prefab = Resources.Load<GameObject>("HD/" + key);
            if (prefab == null) return false;
            var go = Instantiate(prefab, _stage);
            go.transform.position = new Vector3(x, y, z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            foreach (var c in
                     go.GetComponentsInChildren<Collider>(true))
                DestroyObj(c);
            foreach (var r in
                     go.GetComponentsInChildren<Renderer>(true))
                if (r.enabled) AddRenderer(r, shadow);
            DestroyObj(go);
            return true;
        }

        // Merged primitive helpers (jalan/plaza/pagar/props).
        void AddBox(Material mat, Vector3 center, Vector3 size,
                    float yaw, bool shadow = false)
        {
            var mb = new MB();
            mb.Box(center, size, yaw);
            AddMesh(mat, mb.ToMesh("box"), Matrix4x4.identity,
                    shadow);
        }

        void AddCyl(Material mat, Vector3 a, Vector3 b,
                    float radius, int seg = 7, bool shadow = false)
        {
            var mb = new MB();
            mb.Cyl(a, b, radius, seg);
            AddMesh(mat, mb.ToMesh("cyl"), Matrix4x4.identity,
                    shadow);
        }

        void AddQuadGround(Material mat, Vector3 center,
                           float w, float d, float yaw)
        {
            var mb = new MB();
            mb.GroundQuad(center, w, d, yaw);
            AddMesh(mat, mb.ToMesh("quad"), Matrix4x4.identity,
                    false);
        }

        void AddRibbon(Material mat, List<Vector3> pts,
                       float width, float yLift)
        {
            var mb = new MB();
            mb.Ribbon(pts, width, yLift);
            AddMesh(mat, mb.ToMesh("ribbon"),
                    Matrix4x4.identity, false);
        }

        void AddCard(Material mat, Vector3 center, float w,
                     float h, float yaw, float tilt = 0f)
        {
            var mb = new MB();
            mb.Card(center, w, h, yaw, tilt);
            AddMesh(mat, mb.ToMesh("card"), Matrix4x4.identity,
                    false);
        }

        void AddDisc(Material mat, Vector3 center, float radius,
                     int seg = 14)
        {
            var mb = new MB();
            mb.Disc(center, radius, seg);
            AddMesh(mat, mb.ToMesh("disc"), Matrix4x4.identity,
                    false);
        }

        // ---------------------------------------------------- apply
        public void Apply()
        {
            // Static guard hanya untuk sesi scene yang sama:
            // scene reload (menu -> mode lain) root lama
            // hancur, overhaul harus dibangun lagi.
            if (_applied) return;
            if (s_applied &&
                GameObject.Find("MasterOverhaulM2") != null)
                return;
            _applied = true; s_applied = true;
            CityBuildings = 0; RivalBases = 0;
            CombinedMeshes = 0; CombinedTris = 0;
            ProxyMeshes = 0; ProxyTris = 0;
            System.Array.Clear(BuildingsPerCity, 0,
                BuildingsPerCity.Length);
            var rootGo = new GameObject("MasterOverhaulM2");
            rootGo.transform.SetParent(transform, false);
            _root = rootGo.transform;
            var stageGo = new GameObject("M2Stage");
            stageGo.transform.SetParent(_root, false);
            _stage = stageGo.transform;
            var cullGo = new GameObject("M2Cull");
            cullGo.transform.SetParent(_root, false);
            _cull = cullGo.transform;

            CleanupOld();
            // Patch15 1.5: bangun + selesaikan per cluster
            // agar builder bebas tiap cluster (puncak memori
            // rendah) dan LOD bisa tukar detail/proxy.
            for (int i = 0; i < 10; i++)
            {
                SetCluster("Kota" + i,
                    new Vector3(CityCenters[i].x, 0f,
                                CityCenters[i].y), 125f);
                BuildCity(i);
                FinishCluster("Kota" + i);
            }
            for (int i = 0; i < 10; i++)
            {
                if (i == 4) continue;
                SetCluster("Rival" + i,
                    new Vector3(RivalCenters[i].x, 0f,
                                RivalCenters[i].y), 60f);
                BuildRival(i);
                FinishCluster("Rival" + i);
            }
            SetCluster("Port", new Vector3(-520f, 0f, 0f),
                       95f);
            BuildPort();
            FinishCluster("Port");
            SetCluster("Aero", new Vector3(450f, 0f, 0f),
                       135f);
            BuildAerodromo();
            FinishCluster("Aero");
            CombineStaticScene();
            var proxyClusters = new HashSet<string>();
            foreach (var k in _proxy.Keys)
                proxyClusters.Add(k.Split('|')[0]);
            foreach (var name in proxyClusters)
                FinishCluster(name);
            foreach (var name in
                     new List<string>(_clusters.Keys))
                FinishCluster(name);
            if (_atlasCb != null)
            {
                Graphics.ExecuteCommandBuffer(_atlasCb);
                _atlasCb.Dispose();
                _atlasCb = null;
            }
            if (_atlas != null) _atlas.GenerateMips();
            DestroyObj(stageGo);
            RefreshRivalMarks();
            CollectFarHideTexts();
            RefreshLod();

            var culling = FindFirstObjectByType<PropCullingManager>();
            if (culling != null)
            {
                // E: radius culling diperketat agar zoom-out
                // tidak menggambar semua prop kecil se-peta;
                // bangunan combine per paruh tetap tampil.
                culling.zoomRadiusFactor =
                    Mathf.Min(culling.zoomRadiusFactor, 0.42f);
                // Root LOD tidak didaftarkan: PropCulling
                // akan melawan tukar detail/proxy RefreshLod.
                culling.RegisterRoot(_cull);
            }
            long kotaProxyTris = 0;
            int kotaProxyRend = 0;
            foreach (var cl in _clusters.Values)
                if (cl.Name.StartsWith("Kota"))
                {
                    kotaProxyTris += cl.ProxyTris;
                    kotaProxyRend += cl.ProxyRend;
                }
            Debug.Log("MASTER2 kotaBangunan=" + CityBuildings +
                      " perKota=" + string.Join(",", BuildingsPerCity) +
                      " markasRival=" + RivalBases +
                      " combineMesh=" + CombinedMeshes +
                      " combineTris=" + CombinedTris +
                      " proxyMesh=" + ProxyMeshes +
                      " proxyTris=" + ProxyTris +
                      " kotaProxyRend=" + kotaProxyRend +
                      " kotaProxyTris=" + kotaProxyTris +
                      " atlasTiles=" + AtlasTiles +
                      " clusters=" + _clusters.Count);
        }

        /// <summary>E: gabung renderer statis scene lama
        /// (Environment/Biome/VisualHD/Sketchfab/Prompt12/
        /// Landmarks/TownP14) per material per paruh peta.
        /// Gameplay bergerak (BuildingBase/kurir/pesawat/
        /// kapal), teks, partikel, batas region dinamis
        /// dikecualikan.</summary>
        void CombineStaticScene()
        {
            string[] roots =
            {
                "Environment_Peta1200", "BiomeMexicoProps",
                "VisualHDProps", "SketchfabBestProps",
                "Prompt12Props", "Landmarks", "TownRivalP14",
                "ContinuousMapProps",
            };
            int combined = 0;
            foreach (var r in FindObjectsByType<Renderer>(
                         FindObjectsSortMode.None))
            {
                // Renderer mati oleh PropCulling tetap
                // digabung (statis); kotak polos yang sengaja
                // dimatikan dikecualikan di bawah.
                if (r == null ||
                    !r.gameObject.activeInHierarchy) continue;
                if (r is ParticleSystemRenderer ||
                    r is SkinnedMeshRenderer) continue;
                if (r.GetComponent<TextMesh>() != null) continue;
                string n = r.gameObject.name;
                if (n.StartsWith("PitaBatas") ||
                    n.StartsWith("TintRegion") ||
                    n.StartsWith("NamaDatar") ||
                    n.StartsWith("BayanganNama") ||
                    n.StartsWith("Label") ||
                    n.StartsWith("Teks") ||
                    n == "Kontainer" || n == "Cube" ||
                    n.StartsWith("Busa") ||
                    n.StartsWith("AirDangkal") ||
                    n.StartsWith("PantaiPasir") ||
                    n.StartsWith("NpcTraffic") ||
                    n.StartsWith("PalangGerbang") ||
                    n == "Ground" || n == "LautBarat" ||
                    n == "ApronP12" || n == "ModelHD_Port" ||
                    n.StartsWith("ModelHD_tugboat") ||
                    n.StartsWith("ModelHD_gantry"))
                    continue;
                bool inRoot = false, excluded = false;
                for (var t = r.transform; t != null;
                     t = t.parent)
                {
                    foreach (var rootName in roots)
                        if (t.name == rootName) inRoot = true;
                    if (t.name.StartsWith("NpcTraffic"))
                        excluded = true;
                    if (t.GetComponent<Building.BuildingBase>()
                            != null ||
                        t.GetComponent<Logistics.CourierVehicle>()
                            != null ||
                        t.GetComponent<Logistics.Aircraft>()
                            != null ||
                        t.GetComponent<Logistics.SeaVessel>()
                            != null ||
                        t.GetComponent<Animator>() != null ||
                        t.GetComponent<TerritoryMarker>() != null)
                        excluded = true;
                }
                if (!inRoot || excluded) continue;
                // Patch15 1.5: statis lama per sel grid
                // 400 m; shadow hanya struktur besar/tinggi
                // (vegetasi/props kecil shadow off).
                Vector3 bc = r.bounds.center;
                int gx = Mathf.Clamp(
                    Mathf.FloorToInt((bc.x + 600f) / 400f),
                    0, 2);
                int gz = Mathf.Clamp(
                    Mathf.FloorToInt((bc.z + 600f) / 400f),
                    0, 2);
                SetCluster("Statis" + gx + "_" + gz,
                    new Vector3(-400f + gx * 400f, 0f,
                                -400f + gz * 400f), 290f);
                Vector3 bs = r.bounds.size;
                bool bigShadow =
                    r.shadowCastingMode !=
                        ShadowCastingMode.Off &&
                    bs.y > 7f &&
                    Mathf.Max(bs.x, bs.z) > 6f;
                AddRenderer(r, bigShadow);
                DestroyObj(r);
                combined++;
            }
            Debug.Log("MASTER2_STATIC_COMBINE renderer=" +
                      combined);
        }

        void CollectFarHideTexts()
        {
            _farHideTexts.Clear();
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                string n = t.name;
                if (n.StartsWith("PapanM2_") ||
                    n.StartsWith("RivalLabelM2_") ||
                    n == "LabelWaliKota" ||
                    n == "LabelAsetMewah" ||
                    n == "LabelKotaNetral" ||
                    n == "LabelMarkas" ||
                    n == "BayanganNama" ||
                    n == "TeksRambu")
                    _farHideTexts.Add(t.gameObject);
            }
        }

        // ---------------------------------------------- bersih lama
        static void KillRenderers(Transform root,
                                  params string[] keepNames)
        {
            foreach (var r in
                     root.GetComponentsInChildren<Renderer>(true))
            {
                bool keep = false;
                for (var t = r.transform; t != null && t != root;
                     t = t.parent)
                    foreach (var k in keepNames)
                        if (t.name == k) keep = true;
                if (!keep) DestroyObj(r);
            }
        }

        void CleanupOld()
        {
            int hidden = 0;
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (t == null) continue;
                string n = t.name;
                // D1: foam plane raksasa VisualHD di atas
                // laut dimatikan, laut satu bidang bersih.
                if (n == "BusaPantaiHD")
                {
                    t.gameObject.SetActive(false);
                    hidden++;
                }
                // Kota netral lama: rumah/gereja primitif +
                // ModelHD bertumpuk dimatikan, plaza/air
                // mancur/palem/papan nama tetap.
                if (n.StartsWith("Landmark_NeutralTown_"))
                {
                    foreach (Transform child in t)
                    {
                        string cn = child.name;
                        if (cn == "Gereja" || cn == "RumahAdobe" ||
                            cn == "Aset_house" ||
                            cn.StartsWith("ModelHD_"))
                        {
                            child.gameObject.SetActive(false);
                            hidden++;
                        }
                    }
                }
                // BalaiKota kotak kuning: renderer dihancurkan,
                // label wali kota dipertahankan (dipindah ke
                // town_hall cluster di BuildCity).
                else if (n.StartsWith("BalaiKota_"))
                {
                    KillRenderers(t, "LabelWaliKota");
                    hidden++;
                }
                // PasarKota kios primitif: renderer dihancurkan
                // (refresh kemakmuran tidak bisa menghidupkan),
                // label kota tetap.
                else if (n.StartsWith("PasarKota_"))
                {
                    KillRenderers(t, "LabelKotaNetral");
                    hidden++;
                }
                // Compound diplomasi primitif: penjaga/label/
                // asap tetap di titik HQ gameplay.
                else if (n.StartsWith("MarkasRival_") &&
                         t.parent == null)
                {
                    KillRenderers(t, "PenjagaRival",
                                  "LabelMarkas", "AsapMarkas");
                    hidden++;
                }
                // Scatter/pohon individu lama di dalam rect
                // cluster kota/rival dibersihkan.
                else if ((n.StartsWith("Scatter") ||
                          n.StartsWith("Pohon") ||
                          n.StartsWith("Palem") ||
                          n.StartsWith("Pinus") ||
                          n == "ModelHD_Palm" ||
                          n.StartsWith("Saguaro")) &&
                         t.gameObject.activeSelf)
                {
                    Vector3 p = t.position;
                    for (int i = 0; i < 10; i++)
                    {
                        bool inCity =
                            Mathf.Abs(p.x - CityCenters[i].x) < 95f &&
                            Mathf.Abs(p.z - CityCenters[i].y) < 80f;
                        bool inRival = i != 4 &&
                            Mathf.Abs(p.x - RivalCenters[i].x) < 40f &&
                            Mathf.Abs(p.z - RivalCenters[i].y) < 34f;
                        if (inCity || inRival)
                        {
                            t.gameObject.SetActive(false);
                            hidden++;
                            break;
                        }
                    }
                }
            }
            Debug.Log("MASTER2_CLEAN lamaDimatikan=" + hidden);
        }

        // ----------------------------------------------------- kota
        Vector2 LocalToWorld(Vector2 center, float yawDeg,
                             float lx, float lz)
        {
            float rad = yawDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad), sin = Mathf.Sin(rad);
            return new Vector2(center.x + lx * cos + lz * sin,
                               center.y - lx * sin + lz * cos);
        }

        void Sign(Vector2 center, float cityYaw, float lx,
                  float lz, float signYaw, string text,
                  Color accent)
        {
            var w = LocalToWorld(center, cityYaw, lx, lz);
            float gy = Prompt12VisualFinal.Height12(w.x, w.y);
            float yaw = cityYaw + signYaw;
            float rad = yaw * Mathf.Deg2Rad;
            Vector3 right = new Vector3(Mathf.Cos(rad), 0f,
                                        -Mathf.Sin(rad));
            Vector3 basePos = new Vector3(w.x, gy, w.y);
            var dark = Mat("Mat_M2_PapanGelap",
                new Color(0.09f, 0.10f, 0.12f), 0.18f);
            var post = Mat("Mat_M2_TiangPapan",
                new Color(0.16f, 0.15f, 0.14f), 0.25f);
            foreach (float s in new[] { -2.9f, 2.9f })
                AddBox(post, basePos + right * s +
                       Vector3.up * 1.35f,
                       new Vector3(0.22f, 2.7f, 0.22f), yaw);
            AddBox(dark, basePos + Vector3.up * 3.15f,
                   new Vector3(7.4f, 1.55f, 0.2f), yaw, false);
            AddBox(Mat("Mat_M2_Aksen_" +
                       ColorUtility.ToHtmlStringRGB(accent),
                       accent, 0.2f),
                   basePos + Vector3.up * 2.32f,
                   new Vector3(7.4f, 0.22f, 0.22f), yaw);
            var tgo = new GameObject("PapanM2_" + text);
            tgo.transform.SetParent(_cull, false);
            Vector3 fwd = new Vector3(Mathf.Sin(rad), 0f,
                                      Mathf.Cos(rad));
            tgo.transform.position = basePos +
                Vector3.up * 3.15f - fwd * 0.14f;
            tgo.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            var tm = tgo.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 56;
            tm.characterSize = text.Length > 16 ? 0.085f : 0.105f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = new Color(0.93f, 0.87f, 0.70f);
        }

        void Tree(Vector2 center, float cityYaw, float lx,
                  float lz, float s, System.Random rng)
        {
            var w = LocalToWorld(center, cityYaw, lx, lz);
            float gy = Prompt12VisualFinal.Height12(w.x, w.y);
            var trunkMat = Mat("Mat_M2_Batang",
                new Color(0.34f, 0.25f, 0.17f), 0.1f);
            var leafMat = Resources.Load<Material>(
                "Prompt12/Mat_P12_FoliageIsland");
            if (leafMat == null)
                leafMat = Mat("Mat_M2_Daun",
                    new Color(0.22f, 0.40f, 0.18f), 0.08f);
            AddCyl(trunkMat, new Vector3(w.x, gy - 0.3f, w.y),
                   new Vector3(w.x, gy + 5.2f * s, w.y),
                   0.36f * s, 6);
            float yaw = (float)rng.NextDouble() * 360f;
            for (int k = 0; k < 5; k++)
                AddCard(leafMat, new Vector3(w.x,
                    gy + (7.4f + (k % 2) * 0.9f) * s, w.y),
                    13.5f * s, 9.5f * s, yaw + k * 36f,
                    k % 2 == 0 ? 10f : -10f);
        }

        void Lamp(Vector2 center, float cityYaw, float lx,
                  float lz)
        {
            var w = LocalToWorld(center, cityYaw, lx, lz);
            float gy = Prompt12VisualFinal.Height12(w.x, w.y);
            AddCyl(Mat("Mat_M2_TiangLampu",
                    new Color(0.15f, 0.15f, 0.16f), 0.3f),
                   new Vector3(w.x, gy, w.y),
                   new Vector3(w.x, gy + 6.2f, w.y), 0.14f, 6);
            AddDisc(Mat("Mat_M2_LampuGlow",
                    new Color(1f, 0.82f, 0.52f), 0.2f, 1f, true),
                    new Vector3(w.x, gy + 6.35f, w.y), 0.85f, 10);
        }

        void BuildCity(int i)
        {
            var center = CityCenters[i];
            float yaw = CityYaw[i];
            var rng = new System.Random(20261229 + i * 131);
            int count = 0;

            // Alas blok kota + jalan internal + plaza.
            var padMat = TexMat("Mat_M2_BlokKota",
                "Prompt12/Mat_P12_DirtRoad",
                new Color(0.62f, 0.58f, 0.50f), 12f, 10f);
            var cw = LocalToWorld(center, yaw, -6f, 0f);
            AddQuadGround(padMat, new Vector3(cw.x,
                Prompt12VisualFinal.Height12(cw.x, cw.y) + 0.04f,
                cw.y), 182f, 142f, yaw);
            var asphalt = Resources.Load<Material>(
                "Prompt12/Mat_P12_Asphalt") ??
                Mat("Mat_M2_Aspal", new Color(0.23f, 0.23f, 0.24f),
                    0.08f);
            var sidewalk = TexMat("Mat_M2_Trotoar",
                "Prompt12/Mat_P12_DirtRoad",
                new Color(0.72f, 0.69f, 0.62f), 8f, 1f);
            var marking = Mat("Mat_M2_Marka",
                new Color(0.82f, 0.76f, 0.52f), 0.1f);
            void Road(float x0, float z0, float x1, float z1)
            {
                var a = LocalToWorld(center, yaw, x0, z0);
                var b = LocalToWorld(center, yaw, x1, z1);
                var pts = new List<Vector3>
                {
                    new Vector3(a.x, 0f, a.y),
                    new Vector3(b.x, 0f, b.y),
                };
                AddRibbon(sidewalk, pts, 15f, 0.07f);
                AddRibbon(asphalt, pts, 11.5f, 0.10f);
                // Marka putus-putus tengah.
                float len = Vector2.Distance(a, b);
                for (float d = 4f; d < len - 3f; d += 9f)
                {
                    var m0 = Vector2.Lerp(a, b, d / len);
                    var m1 = Vector2.Lerp(a, b, (d + 4f) / len);
                    AddRibbon(marking, new List<Vector3>
                    {
                        new Vector3(m0.x, 0f, m0.y),
                        new Vector3(m1.x, 0f, m1.y),
                    }, 0.45f, 0.13f);
                }
            }
            Road(-34.5f, -70f, -34.5f, 70f);
            Road(19.5f, -70f, 19.5f, 70f);
            Road(-92f, 22f, 80f, 22f);
            Road(-92f, -26f, 80f, -26f);
            if (i % 2 == 0) Road(-92f, -50f, 80f, -50f);
            else Road(-61.5f, -70f, -61.5f, 70f);

            // Plaza + air mancur + bangku.
            var plazaC = LocalToWorld(center, yaw, 19.5f, -2f);
            float plazaY = Prompt12VisualFinal.Height12(
                plazaC.x, plazaC.y);
            AddQuadGround(TexMat("Mat_M2_Plaza",
                "Prompt12/Mat_P12_DirtRoad",
                new Color(0.70f, 0.61f, 0.47f), 4f, 4f),
                new Vector3(plazaC.x, plazaY + 0.12f, plazaC.y),
                40f, 34f, yaw);
            AddCyl(Hd("Mat_Beton", new Color(0.58f, 0.56f, 0.52f)),
                   new Vector3(plazaC.x, plazaY, plazaC.y),
                   new Vector3(plazaC.x, plazaY + 1.1f, plazaC.y),
                   5.2f, 14, false);
            AddDisc(Mat("Mat_M2_AirMancur",
                    new Color(0.10f, 0.36f, 0.42f), 0.45f),
                    new Vector3(plazaC.x, plazaY + 1.15f, plazaC.y),
                    4.6f, 14);
            foreach (var o in new[]
            {
                new Vector2(-13f, -11f), new Vector2(13f, -11f),
                new Vector2(-13f, 11f), new Vector2(13f, 11f),
            })
            {
                var bw = LocalToWorld(center, yaw,
                    19.5f + o.x, -2f + o.y);
                float by = Prompt12VisualFinal.Height12(bw.x, bw.y);
                AddBox(Hd("Mat_Kayu", new Color(0.5f, 0.38f, 0.24f)),
                       new Vector3(bw.x, by + 0.55f, bw.y),
                       new Vector3(3.4f, 0.28f, 1.1f), yaw);
                Tree(center, yaw, 19.5f + o.x * 1.25f,
                     -2f + o.y * 1.3f, 1.05f, rng);
            }

            // Slot grid bangunan.
            float[] cols = { -75f, -48f, -21f, 6f, 33f, 60f };
            float[] rows = { 58f, 34f, 10f, -14f, -38f, -62f };
            var reserved = new HashSet<string>();
            string Key(float x, float z) => x + "," + z;
            bool Place(string model, float lx, float lz,
                       float modelYaw, float scale,
                       bool shadow = true)
            {
                var w = LocalToWorld(center, yaw, lx, lz);
                bool ok = Spawn(model, w.x, w.y,
                                yaw + modelYaw, scale, shadow);
                if (ok) count++;
                reserved.Add(Key(lx, lz));
                return ok;
            }
            float Jit() => (float)(rng.NextDouble() * 5 - 2.5);
            float JitYaw() => (float)(rng.NextDouble() * 14 - 7);

            // Fasilitas publik mengelilingi plaza/jalan.
            Place("town_hall", 6f, -38f, 180f, 1.25f);
            Sign(center, yaw, 6f, -50f, 0f, "BALAI KOTA",
                 new Color(0.72f, 0.55f, 0.20f));
            MoveMayorLabel(i, center, yaw, 6f, -38f);
            Place("police_station", -21f, 34f, 180f, 0.92f);
            Sign(center, yaw, -21f, 23.5f, 0f,
                 "POLICIA MUNICIPAL",
                 new Color(0.16f, 0.28f, 0.52f));
            Place("fire_station", 33f, 34f, 180f, 0.95f);
            Sign(center, yaw, 33f, 23.5f, 0f, "BOMBEROS",
                 new Color(0.62f, 0.18f, 0.14f));
            Place("bank", -21f, -14f, 0f, 1.05f);
            Sign(center, yaw, -21f, -25f, 180f, BankNames[i],
                 new Color(0.14f, 0.42f, 0.34f));
            Place("market", -48f, 10f, 90f, 0.72f);
            Sign(center, yaw, -36f, 10f, -90f, ShopNames[i],
                 new Color(0.70f, 0.44f, 0.16f));
            // Spesial 1/kota di sudut timur laut.
            string special = Specials[i];
            float spScale = special == "san_vicente" ? 0.82f :
                special == "industrial" ? 0.88f :
                special == "venezuelan" ? 1.0f : 1.05f;
            float spYaw = special == "industrial" ? 90f : 180f;
            if (i == 6)
                Place(special, 33f, 58f, spYaw, spScale);
            else
                Place(special, 60f, 34f, spYaw, spScale);
            if (special == "san_vicente")
                Sign(center, yaw, 60f, 21f, 0f, "IGLESIA",
                     new Color(0.55f, 0.48f, 0.36f));

            // Downtown mid-rise baris utara + sisi.
            string[] downtown =
            {
                "apartment_midrise", "lowpoly_midrise_b",
                "lowpoly_midrise_a", "apartment_midrise",
                "lowpoly_midrise_b", "apartment_midrise",
            };
            int dtShift = i % downtown.Length;
            for (int c = 0; c < cols.Length; c++)
            {
                if (i == 6 && cols[c] > 40f) continue;
                if (reserved.Contains(Key(cols[c], 58f)))
                    continue;
                string m = downtown[(c + dtShift) %
                                    downtown.Length];
                float sc = m == "lowpoly_midrise_a" ? 0.85f :
                    0.88f + (float)rng.NextDouble() * 0.18f;
                Place(m, cols[c] + Jit(), 58f + Jit() * 0.5f,
                      180f + JitYaw(), sc);
                reserved.Add(Key(cols[c], 58f));
            }
            Place(downtown[(dtShift + 2) % downtown.Length],
                  -75f, 34f, 90f, 0.9f);
            if (i != 6)
                Place("apartment_midrise", 60f, 10f, -90f, 0.92f);
            else
                Place("lowpoly_midrise_b", -75f, 10f, 90f, 0.88f);

            // Pinggiran rumah: pool per kota (hemat model
            // berat), urutan diacak seed region.
            var pool = new List<string>();
            for (int k = 0; k < 19; k++) pool.Add("brick_house");
            for (int k = 0; k < 3; k++) pool.Add("mexican_house_b");
            for (int k = 0; k < 2; k++) pool.Add("colonial");
            pool.Add("lowpoly_midrise_a");
            // italian/house_oil hanya sebagai spesial 1/kota
            // (tris besar), tidak diulang di pool rumah.
            for (int k = pool.Count - 1; k > 0; k--)
            {
                int j = rng.Next(k + 1);
                (pool[k], pool[j]) = (pool[j], pool[k]);
            }
            int poolIdx = 0;
            foreach (float rz in rows)
                foreach (float cx in cols)
                {
                    if (reserved.Contains(Key(cx, rz))) continue;
                    // Plaza menempati slot (6,10)/(33,10) area.
                    if ((cx == 6f || cx == 33f) && rz == 10f)
                        continue;
                    if (i == 6 && cx > 40f) continue;
                    if (poolIdx >= pool.Count) break;
                    string m = pool[poolIdx++];
                    float baseYaw = rz >= 34f ? 180f :
                        rz <= -38f ? 0f :
                        cx <= -48f ? 90f : cx >= 60f ? -90f :
                        (rng.Next(2) == 0 ? 0f : 180f);
                    float sc = m == "colonial" ? 0.82f :
                        m == "venezuelan" ? 0.9f :
                        m == "italian" || m == "house_oil"
                            ? 0.95f
                            : 0.88f +
                              (float)rng.NextDouble() * 0.2f;
                    Place(m, cx + Jit(), rz + Jit() * 0.6f,
                          baseYaw + JitYaw(), sc);
                    reserved.Add(Key(cx, rz));
                }

            // Slot tambahan timur (Sierra: barat+selatan agar
            // tidak menabrak runway) -> total >=35/kota.
            if (i != 6)
            {
                foreach (float rz in new[] { 34f, -14f, -62f })
                {
                    if (poolIdx >= pool.Count) break;
                    Place(pool[poolIdx++], 84f + Jit(),
                          rz + Jit() * 0.6f, -90f + JitYaw(), 0.92f);
                }
            }
            else
            {
                foreach (float rz in new[] { 58f, 10f, -38f, -62f })
                {
                    if (poolIdx >= pool.Count) break;
                    Place(pool[poolIdx++], -102f + Jit(),
                          rz + Jit() * 0.6f, 90f + JitYaw(), 0.92f);
                }
                foreach (float cx in new[] { -75f, -21f, 33f })
                {
                    if (poolIdx >= pool.Count) break;
                    Place(pool[poolIdx++], cx + Jit(),
                          -86f + Jit() * 0.6f, JitYaw(), 0.92f);
                }
            }

            // Kendaraan dinas + parkir warga (props, no shadow).
            var pv = LocalToWorld(center, yaw, -27f, 24f);
            Spawn(i % 2 == 0 ? "veh_police" : "veh_fire",
                  pv.x, pv.y, yaw + 90f, 1f, false);
            var wv = LocalToWorld(center, yaw, -40f, -20f);
            Spawn("veh_pickup", wv.x, wv.y, yaw + 8f, 1f, false);
            var sv = LocalToWorld(center, yaw, 46f, -32f);
            SpawnHd("suv_luxury", sv.x,
                    Prompt12VisualFinal.Height12(sv.x, sv.y),
                    sv.y, yaw + 178f, 1f, false);

            // Pohon jalan + lampu + kaktus/rock aksen bioma.
            foreach (float lz in new[] { -58f, -34f, 34f, 58f })
            {
                Tree(center, yaw, -40f, lz, 0.95f, rng);
                Tree(center, yaw, 25f, lz, 0.9f, rng);
            }
            foreach (var o in new[]
            {
                new Vector2(-34.5f, 22f), new Vector2(19.5f, 22f),
                new Vector2(-34.5f, -26f), new Vector2(19.5f, -26f),
                new Vector2(-34.5f, 58f), new Vector2(19.5f, -58f),
            }) Lamp(center, yaw, o.x + 6.5f, o.y + 6.5f);
            if (i == 0 || i == 1 || i == 2 || i == 6 || i == 9)
            {
                var kw = LocalToWorld(center, yaw, -86f, -58f);
                Spawn("cactus_pack", kw.x, kw.y, yaw + 40f,
                      0.9f, false);
            }
            // rock 18k tris hanya di oasis, bukan tiap kota.

            BuildingsPerCity[i] = count;
            CityBuildings += count;
        }

        void MoveMayorLabel(int i, Vector2 center, float yaw,
                            float lx, float lz)
        {
            var hall = GameObject.Find(
                "BalaiKota_" + RegionNames[i]);
            if (hall == null) return;
            var label = hall.transform.Find("LabelWaliKota");
            if (label == null) return;
            var w = LocalToWorld(center, yaw, lx, lz);
            // Satu label di atas town_hall, tidak menumpuk
            // papan/bangunan (D4).
            label.position = new Vector3(w.x, 21.5f, w.y);
            var tm = label.GetComponent<TextMesh>();
            if (tm != null) tm.characterSize = 0.125f;
        }

        // ---------------------------------------------------- rival
        void BuildRival(int i)
        {
            var c = RivalCenters[i];
            float yaw = (i % 3 - 1) * 9f;
            var rng = new System.Random(777000 + i * 57);
            Vector2 W(float lx, float lz) =>
                LocalToWorld(c, yaw, lx, lz);
            void Place(string model, float lx, float lz,
                       float modelYaw, float scale,
                       bool shadow = true, float yOff = 0f)
            {
                var w = W(lx, lz);
                Spawn(model, w.x, w.y, yaw + modelYaw, scale,
                      shadow, yOff);
            }

            // Alas tanah + jalan masuk selatan.
            var cw = W(0f, 0f);
            AddQuadGround(TexMat("Mat_M2_BlokRival",
                "Prompt12/Mat_P12_DirtRoad",
                new Color(0.58f, 0.52f, 0.42f), 6f, 5f),
                new Vector3(cw.x,
                    Prompt12VisualFinal.Height12(cw.x, cw.y) +
                    0.04f, cw.y), 68f, 56f, yaw);
            var driveA = W(0f, -26f);
            var driveB = W(3f, -58f);
            AddRibbon(Resources.Load<Material>(
                    "Prompt12/Mat_P12_DirtRoad") ??
                Mat("Mat_M2_Driveway",
                    new Color(0.62f, 0.52f, 0.38f), 0.06f),
                new List<Vector3>
                {
                    new Vector3(driveA.x, 0f, driveA.y),
                    new Vector3(driveB.x, 0f, driveB.y),
                }, 7f, 0.06f);

            // Kompleks padat: rumah utama + gudang + menara +
            // barak + kontainer + props + kendaraan.
            string main = i % 3 == 0 ? "colonial" :
                i % 3 == 1 ? "brick_house" : "italian";
            Place(main, -15f, 11f, 180f,
                  main == "colonial" ? 0.95f : 1.05f);
            Place("warehouse_rival", 15f, 13f, 90f, 0.95f);
            Place("watchtower", 25f, -13f, 20f, 0.78f);
            Place("brick_house", -23f, -11f, 95f, 0.68f);
            Place("container", 7f, -16f, 12f, 0.92f);
            var suvW = W(16f, -4f);
            SpawnHd("suv_luxury", suvW.x,
                    Prompt12VisualFinal.Height12(suvW.x, suvW.y),
                    suvW.y, yaw + 24f + i * 13f, 1f, false);
            Place("veh_pickup", -8f, -4f, 178f, 1f, false);
            if (i % 3 == 0)
                Place("cactus_pack", -29f, 18f, 60f, 0.85f, false);
            else
            {
                var tw = W(-29f, 18f);
                Tree(c, yaw, -29f, 18f, 1f, rng);
                _ = tw;
            }
            // Peti + drum props merged.
            var wood = Hd("Mat_Kayu", new Color(0.5f, 0.38f, 0.24f));
            var woodDark = Hd("Mat_KayuGelap",
                new Color(0.36f, 0.26f, 0.17f));
            foreach (var o in new[]
            {
                new Vector3(24f, 0.8f, 2f),
                new Vector3(25.8f, 0.65f, 3.4f),
                new Vector3(24.4f, 2.2f, 2.4f),
                new Vector3(-17f, 0.8f, -18f),
            })
            {
                var w = W(o.x, o.z);
                float gy = Prompt12VisualFinal.Height12(w.x, w.y);
                AddBox(rng.Next(2) == 0 ? wood : woodDark,
                       new Vector3(w.x, gy + o.y, w.y),
                       new Vector3(1.7f, 1.6f, 1.7f),
                       yaw + (float)rng.NextDouble() * 40f);
            }
            foreach (float dx in new[] { 20f, 21.6f, -19f })
            {
                var w = W(dx, dx > 0f ? -9f : -16f);
                float gy = Prompt12VisualFinal.Height12(w.x, w.y);
                AddCyl(Hd("Mat_MetalKarat",
                        new Color(0.45f, 0.34f, 0.26f)),
                       new Vector3(w.x, gy, w.y),
                       new Vector3(w.x, gy + 1.7f, w.y), 0.58f, 9);
            }

            // Pagar keliling + gerbang selatan.
            var fenceMat = woodDark;
            for (float fx = -31f; fx <= 31f; fx += 3.9f)
                foreach (float fz in new[] { -24f, 24f })
                {
                    if (fz < 0f && Mathf.Abs(fx) < 5f) continue;
                    var w = W(fx, fz);
                    float gy = Prompt12VisualFinal.Height12(
                        w.x, w.y);
                    AddBox(fenceMat,
                           new Vector3(w.x, gy + 0.95f, w.y),
                           new Vector3(0.3f, 1.9f, 0.3f), yaw);
                }
            for (float fz = -24f; fz <= 24f; fz += 4f)
                foreach (float fx in new[] { -31f, 31f })
                {
                    var w = W(fx, fz);
                    float gy = Prompt12VisualFinal.Height12(
                        w.x, w.y);
                    AddBox(fenceMat,
                           new Vector3(w.x, gy + 0.95f, w.y),
                           new Vector3(0.3f, 1.9f, 0.3f), yaw);
                }
            foreach (float fz in new[] { -24f, 24f })
            {
                var w = W(0f, fz);
                float gy = Prompt12VisualFinal.Height12(w.x, w.y);
                AddBox(fenceMat, new Vector3(w.x, gy + 1.6f, w.y),
                       new Vector3(62f, 0.18f, 0.18f), yaw);
            }
            foreach (float fx in new[] { -31f, 31f })
            {
                var w = W(fx, 0f);
                float gy = Prompt12VisualFinal.Height12(w.x, w.y);
                AddBox(fenceMat, new Vector3(w.x, gy + 1.6f, w.y),
                       new Vector3(0.18f, 0.18f, 48f), yaw);
            }

            // Bendera faksi + label (auto-hide saat unlock).
            var flagHolder = new GameObject("RivalBenderaM2_" + i);
            flagHolder.transform.SetParent(_cull, false);
            var fw = W(-27f, 19f);
            float fgy = Prompt12VisualFinal.Height12(fw.x, fw.y);
            flagHolder.transform.position =
                new Vector3(fw.x, fgy, fw.y);
            flagHolder.transform.rotation =
                Quaternion.Euler(0f, yaw, 0f);
            var poleMb = new MB();
            poleMb.Cyl(Vector3.zero, Vector3.up * 13f, 0.17f, 6);
            var poleGo = new GameObject("TiangBendera");
            poleGo.transform.SetParent(flagHolder.transform, false);
            poleGo.AddComponent<MeshFilter>().sharedMesh =
                poleMb.ToMesh("TiangBenderaM2");
            var poleR = poleGo.AddComponent<MeshRenderer>();
            poleR.sharedMaterial = Mat("Mat_M2_TiangBendera",
                new Color(0.30f, 0.30f, 0.32f), 0.3f);
            poleR.shadowCastingMode = ShadowCastingMode.Off;
            var flagMb = new MB();
            flagMb.Quad(new Vector3(0f, 12.8f, 0f),
                        new Vector3(6.4f, 12.1f, 0.7f),
                        new Vector3(6.4f, 9.9f, 0.7f),
                        new Vector3(0f, 10.2f, 0f));
            var flagGo = new GameObject("KainBendera");
            flagGo.transform.SetParent(flagHolder.transform, false);
            flagGo.AddComponent<MeshFilter>().sharedMesh =
                flagMb.ToMesh("KainBenderaM2");
            var flagR = flagGo.AddComponent<MeshRenderer>();
            flagR.sharedMaterial = Mat("Mat_M2_Bendera" + i,
                RivalColors[i], 0.2f);
            flagR.shadowCastingMode = ShadowCastingMode.Off;

            GameObject labelHolder = null;
            // Region diplomasi (Costa/Llanos/Sierra) sudah
            // punya label MARKAS gameplay: jangan dobel teks.
            if (i != 3 && i != 5 && i != 6)
            {
                labelHolder = new GameObject("RivalLabelM2_" + i);
                labelHolder.transform.SetParent(_cull, false);
                var lw = W(0f, -27.5f);
                float lgy = Prompt12VisualFinal.Height12(
                    lw.x, lw.y);
                labelHolder.transform.position =
                    new Vector3(lw.x, lgy, lw.y);
                labelHolder.transform.rotation =
                    Quaternion.Euler(0f, yaw, 0f);
                var boardMb = new MB();
                boardMb.Box(new Vector3(-4.6f, 1.6f, 0f),
                            new Vector3(0.3f, 3.2f, 0.3f), 0f);
                boardMb.Box(new Vector3(4.6f, 1.6f, 0f),
                            new Vector3(0.3f, 3.2f, 0.3f), 0f);
                boardMb.Box(new Vector3(0f, 3.9f, 0f),
                            new Vector3(11.5f, 2.2f, 0.26f), 0f);
                var boardGo = new GameObject("PapanRival");
                boardGo.transform.SetParent(
                    labelHolder.transform, false);
                boardGo.AddComponent<MeshFilter>().sharedMesh =
                    boardMb.ToMesh("PapanRivalM2");
                var boardR = boardGo.AddComponent<MeshRenderer>();
                boardR.sharedMaterial = Mat(
                    "Mat_M2_PapanRival" + i,
                    RivalColors[i] * 0.5f, 0.18f);
                boardR.shadowCastingMode = ShadowCastingMode.Off;
                void RivalText(string text, float y, float size,
                               Color col)
                {
                    var tgo = new GameObject("TeksRival");
                    tgo.transform.SetParent(
                        labelHolder.transform, false);
                    tgo.transform.localPosition =
                        new Vector3(0f, y, -0.18f);
                    var tm = tgo.AddComponent<TextMesh>();
                    tm.text = text;
                    tm.fontSize = 56;
                    tm.characterSize = size;
                    tm.anchor = TextAnchor.MiddleCenter;
                    tm.alignment = TextAlignment.Center;
                    tm.fontStyle = FontStyle.Bold;
                    tm.color = col;
                }
                RivalText("SEKTOR RIVAL", 4.35f, 0.125f,
                          Color.white);
                RivalText(RivalNames[i], 3.4f, 0.072f,
                          new Color(1f, 0.85f, 0.55f));
            }
            _rivalMarks.Add((i, flagHolder, labelHolder));
            RivalBases++;
        }

        void RefreshRivalMarks()
        {
            var mgr = FindFirstObjectByType<TerritoryManager>();
            if (mgr == null || mgr.regions == null) return;
            foreach (var (region, flag, label) in _rivalMarks)
            {
                bool unlocked = false;
                float best = float.MaxValue;
                foreach (var r in mgr.regions)
                {
                    if (r == null) continue;
                    float d = Vector2.Distance(r.center,
                        RivalCenters[region]);
                    if (d < best) { best = d; unlocked = r.unlocked; }
                }
                if (flag != null) flag.SetActive(!unlocked);
                if (label != null) label.SetActive(!unlocked);
            }
        }

        // ----------------------------------------------------- port
        void BuildPort()
        {
            // D2: kapal balok + kontainer polos + rangka crane
            // primitif dimatikan; kapal = ModelHD_Port (cargo
            // ship Kenney CC0 di scene), kontainer PBR jauh
            // dari palem, papan tidak tembus tiang.
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (t == null) continue;
                string n = t.name;
                bool inPort = t.position.x < -450f &&
                              t.position.x > -640f &&
                              Mathf.Abs(t.position.z) < 70f;
                if (n == "KapalKargo" || n == "Kontainer" ||
                    n == "Aset_warehouse" ||
                    n == "Papan_PUERTO COSTA" ||
                    n == "Teks_PUERTO COSTA" ||
                    n == "KakiCrane" || n == "BoomCrane" ||
                    n == "KabinCrane" || n == "KabelCrane" ||
                    n == "KontainerGantung" ||
                    n.StartsWith("ModelHD_shipping_container"))
                {
                    t.gameObject.SetActive(false);
                    continue;
                }
                if (inPort && (n.StartsWith("Palem") ||
                               n == "ModelHD_Palm" ||
                               n.StartsWith("Pohon")))
                    t.gameObject.SetActive(false);
                if (n == "TiangPapan" && inPort)
                {
                    // Tiang di luar lebar papan (22): x lokal
                    // +-12.5, papan tidak lagi tertembus.
                    var lp = t.localPosition;
                    lp.x = lp.x < 0f ? -12.5f : 12.5f;
                    t.localPosition = lp;
                }
                if (n == "ModelHD_Port")
                {
                    // Kapal duduk di air barat dermaga.
                    var rends = t.GetComponentsInChildren<Renderer>(
                        true);
                    if (rends.Length > 0)
                    {
                        var b = rends[0].bounds;
                        foreach (var r in rends)
                            b.Encapsulate(r.bounds);
                        float len = Mathf.Max(b.size.x, b.size.z);
                        if (len > 1f)
                            t.localScale *= 64f / len;
                        t.position = new Vector3(-602f, 0f, 4f);
                        b = rends[0].bounds;
                        foreach (var r in rends)
                            b.Encapsulate(r.bounds);
                        var p = t.position;
                        p.y += -1.1f - b.min.y;
                        t.position = p;
                    }
                }
                if (n == "ModelHD_tugboat_kenney")
                    t.position = new Vector3(-594f, -1.0f, -42f);
                if (n == "ModelHD_gantry_crane_kenney")
                    t.position = new Vector3(-556f, 0f, 0f);
            }
            // Kontainer PBR di yard timur dermaga (jauh palem).
            Spawn("container", -498f, 24f, 4f, 0.95f);
            Spawn("container", -498f, 24f, 4f, 0.95f, true, 4.65f);
            Spawn("container", -484f, 30f, -6f, 0.95f);
            Spawn("warehouse_rival", -486f, -30f, 90f, 0.9f);
            SpawnHd("truck", -500f, 0f, -8f, 90f, 1f, false);
            Spawn("veh_pickup", -488f, 8f, 178f, 1f, false);
            // Peti/drum dermaga merged.
            var wood = Hd("Mat_Kayu", new Color(0.5f, 0.38f, 0.24f));
            foreach (var o in new[]
            {
                new Vector2(-522f, 18f), new Vector2(-520f, 20f),
                new Vector2(-521f, -18f), new Vector2(-505f, 42f),
            })
                AddBox(wood, new Vector3(o.x, 0.85f, o.y),
                       new Vector3(1.8f, 1.7f, 1.8f), o.x);
            Sign(new Vector2(-514f, -46f), 0f, 0f, 0f, 0f,
                 "PUERTO COSTA", new Color(0.14f, 0.42f, 0.48f));
        }

        // ------------------------------------------------- aerodromo
        void BuildAerodromo()
        {
            // D3: hangar PBR + menara watchtower + pesawat
            // parkir (Aset_airplane scene) + truk/peti.
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (t == null) continue;
                if (t.name == "Hangar" &&
                    t.parent != null &&
                    t.parent.name.StartsWith("Landmark_Airstrip"))
                    t.gameObject.SetActive(false);
                if (t.name == "MenaraKontrol" ||
                    t.name == "KabinKontrol")
                    t.gameObject.SetActive(false);
                if (t.name == "Aset_airplane")
                {
                    t.position = new Vector3(452f, 0.1f, -54f);
                    t.rotation = Quaternion.Euler(0f, 168f, 0f);
                }
                if (t.name == "Aset_helicopter")
                    t.position = new Vector3(438f, 0f, -84f);
            }
            Spawn("hangar", 428f, -22f, 90f, 0.95f);
            Spawn("watchtower", 456f, 22f, 0f, 0.72f);
            Spawn("container", 418f, -52f, 90f, 0.88f);
            SpawnHd("truck", 444f, 0f, -6f, 4f, 1f, false);
            Spawn("veh_pickup", 446f, 38f, 92f, 1f, false);
            // Runway diperjelas: aspal + marka tepi/tengah
            // merged (plane lama pucat/tertutup terrain).
            var runwayMat = Resources.Load<Material>(
                "Prompt12/Mat_P12_Asphalt") ??
                Mat("Mat_M2_Runway",
                    new Color(0.24f, 0.24f, 0.25f), 0.08f);
            AddQuadGround(runwayMat,
                new Vector3(477f, 0.14f, 0f), 19f, 242f, 0f);
            var edgeMat = Mat("Mat_M2_MarkaRunway",
                new Color(0.88f, 0.86f, 0.78f), 0.1f);
            foreach (float ex in new[] { 468.6f, 485.4f })
                AddRibbon(edgeMat, new List<Vector3>
                {
                    new Vector3(ex, 0f, -118f),
                    new Vector3(ex, 0f, 118f),
                }, 0.7f, 0.18f);
            for (float dz = -112f; dz <= 112f; dz += 16f)
                AddRibbon(edgeMat, new List<Vector3>
                {
                    new Vector3(477f, 0f, dz),
                    new Vector3(477f, 0f, dz + 8f),
                }, 0.8f, 0.18f);
            var wood = Hd("Mat_Kayu", new Color(0.5f, 0.38f, 0.24f));
            foreach (var o in new[]
            {
                new Vector2(448f, -38f), new Vector2(450f, -35.5f),
                new Vector2(449f, -37f), new Vector2(428f, -44f),
            })
                AddBox(wood, new Vector3(o.x, 0.85f, o.y),
                       new Vector3(1.8f, 1.7f, 1.8f), o.y * 3f);
            foreach (float dx in new[] { 424f, 426f, 428f })
                AddCyl(Hd("Mat_MetalKarat",
                        new Color(0.45f, 0.34f, 0.26f)),
                       new Vector3(dx, 0f, 8f),
                       new Vector3(dx, 1.7f, 8f), 0.58f, 9);
            Sign(new Vector2(428f, -68f), 0f, 0f, 0f, 0f,
                 "AERODROMO SIERRA SECA",
                 new Color(0.70f, 0.44f, 0.16f));
        }

        // ---------------------------------------------- mesh builder
        class MB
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
                      Vector3 normal)
            {
                int s = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
                for (int i = 0; i < 4; i++) _n.Add(normal);
                _uv.Add(Vector2.zero); _uv.Add(Vector2.right);
                _uv.Add(Vector2.one); _uv.Add(Vector2.up);
                _t.Add(s); _t.Add(s + 1); _t.Add(s + 2);
                _t.Add(s); _t.Add(s + 2); _t.Add(s + 3);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c,
                             Vector3 d) =>
                Quad(a, b, c, d, Vector3.forward);

            public void Box(Vector3 center, Vector3 size, float yaw)
            {
                float rad = yaw * Mathf.Deg2Rad;
                Vector3 right = new Vector3(Mathf.Cos(rad), 0f,
                    -Mathf.Sin(rad));
                Vector3 fwd = new Vector3(Mathf.Sin(rad), 0f,
                    Mathf.Cos(rad));
                Vector3 hx = right * (size.x * 0.5f);
                Vector3 hy = Vector3.up * (size.y * 0.5f);
                Vector3 hz = fwd * (size.z * 0.5f);
                Quad(center - hx + hy - hz, center - hx + hy + hz,
                     center + hx + hy + hz, center + hx + hy - hz,
                     Vector3.up);
                Quad(center - hx - hy + hz, center - hx - hy - hz,
                     center + hx - hy - hz, center + hx - hy + hz,
                     Vector3.down);
                Quad(center - hx - hy + hz, center + hx - hy + hz,
                     center + hx + hy + hz, center - hx + hy + hz,
                     fwd);
                Quad(center + hx - hy - hz, center - hx - hy - hz,
                     center - hx + hy - hz, center + hx + hy - hz,
                     -fwd);
                Quad(center + hx - hy + hz, center + hx - hy - hz,
                     center + hx + hy - hz, center + hx + hy + hz,
                     right);
                Quad(center - hx - hy - hz, center - hx - hy + hz,
                     center - hx + hy + hz, center - hx + hy - hz,
                     -right);
            }

            public void Cyl(Vector3 a, Vector3 b, float radius,
                            int seg)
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
                         (n0 + n1).normalized);
                }
                // Tutup atas.
                int s = _v.Count;
                _v.Add(b);
                _n.Add(axis);
                _uv.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i <= seg; i++)
                {
                    float a0 = i / (float)seg * Mathf.PI * 2f;
                    Vector3 n0 = side * Mathf.Cos(a0) +
                                 side2 * Mathf.Sin(a0);
                    _v.Add(b + n0 * radius);
                    _n.Add(axis);
                    _uv.Add(Vector2.zero);
                    if (i > 0)
                    {
                        _t.Add(s); _t.Add(s + i); _t.Add(s + i + 1);
                    }
                }
            }

            public void Disc(Vector3 center, float radius, int seg)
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
                    int s = _v.Count;
                    _v.Add(center); _v.Add(p1); _v.Add(p0);
                    for (int k = 0; k < 3; k++) _n.Add(Vector3.up);
                    _uv.Add(new Vector2(0.5f, 0.5f));
                    _uv.Add(Vector2.right); _uv.Add(Vector2.up);
                    _t.Add(s); _t.Add(s + 1); _t.Add(s + 2);
                }
            }

            public void GroundQuad(Vector3 center, float w,
                                   float d, float yaw)
            {
                float rad = yaw * Mathf.Deg2Rad;
                Vector3 right = new Vector3(Mathf.Cos(rad), 0f,
                    -Mathf.Sin(rad));
                Vector3 fwd = new Vector3(Mathf.Sin(rad), 0f,
                    Mathf.Cos(rad));
                Vector3 hx = right * (w * 0.5f);
                Vector3 hz = fwd * (d * 0.5f);
                // UV mengikuti ukuran agar tekstur tidak melar.
                int s = _v.Count;
                _v.Add(center - hx - hz);
                _v.Add(center - hx + hz);
                _v.Add(center + hx + hz);
                _v.Add(center + hx - hz);
                for (int i = 0; i < 4; i++) _n.Add(Vector3.up);
                _uv.Add(Vector2.zero);
                _uv.Add(new Vector2(0f, d / 14f));
                _uv.Add(new Vector2(w / 14f, d / 14f));
                _uv.Add(new Vector2(w / 14f, 0f));
                _t.Add(s); _t.Add(s + 1); _t.Add(s + 2);
                _t.Add(s); _t.Add(s + 2); _t.Add(s + 3);
            }

            public void Ribbon(List<Vector3> pts, float width,
                               float yLift)
            {
                if (pts == null || pts.Count < 2) return;
                int start = _v.Count;
                float dist = 0f;
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector3 p = pts[i];
                    if (i > 0) dist += Vector3.Distance(pts[i - 1], p);
                    Vector3 prev = i > 0 ? p - pts[i - 1]
                        : pts[i + 1] - p;
                    Vector3 next = i < pts.Count - 1
                        ? pts[i + 1] - p : prev;
                    prev.y = 0f; next.y = 0f;
                    if (prev.sqrMagnitude > 0.0001f) prev.Normalize();
                    if (next.sqrMagnitude > 0.0001f) next.Normalize();
                    Vector3 dir = prev + next;
                    if (dir.sqrMagnitude < 0.0001f) dir = next;
                    dir.Normalize();
                    Vector3 perp = new Vector3(dir.z, 0f, -dir.x);
                    Vector3 l = p - perp * (width * 0.5f);
                    Vector3 r = p + perp * (width * 0.5f);
                    l.y = Prompt12VisualFinal.Height12(l.x, l.z) +
                          yLift;
                    r.y = Prompt12VisualFinal.Height12(r.x, r.z) +
                          yLift;
                    _v.Add(l); _v.Add(r);
                    _n.Add(Vector3.up); _n.Add(Vector3.up);
                    float v = dist * 0.07f;
                    _uv.Add(new Vector2(0f, v));
                    _uv.Add(new Vector2(1f, v));
                    if (i > 0)
                    {
                        int pl = start + (i - 1) * 2;
                        _t.Add(pl); _t.Add(pl + 2); _t.Add(pl + 3);
                        _t.Add(pl); _t.Add(pl + 3); _t.Add(pl + 1);
                    }
                }
            }

            public void Card(Vector3 center, float width,
                             float height, float yaw, float tilt)
            {
                float rad = yaw * Mathf.Deg2Rad;
                Vector3 right = new Vector3(Mathf.Cos(rad), 0f,
                    -Mathf.Sin(rad));
                float tr = tilt * Mathf.Deg2Rad;
                Vector3 up = new Vector3(
                    Mathf.Sin(rad) * Mathf.Sin(tr), Mathf.Cos(tr),
                    Mathf.Cos(rad) * Mathf.Sin(tr));
                Vector3 hx = right * (width * 0.5f);
                Vector3 hy = up * (height * 0.5f);
                Quad(center - hx - hy, center + hx - hy,
                     center + hx + hy, center - hx + hy,
                     Vector3.up);
                Quad(center + hx - hy, center - hx - hy,
                     center - hx + hy, center + hx + hy,
                     Vector3.up);
            }
        }
    }
}
