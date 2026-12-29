using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>
    /// Diversifikasi bioma seluruh Meksiko (runtime, scene tidak
    /// disimpan ulang): 4 bioma pada 10 region peta 1200x1200
    /// dengan transisi PBR blended halus, region terkunci tanpa
    /// cat kotak oranye penuh (cukup garis putus-putus + patok +
    /// papan beli + tint sangat halus), mesa silinder diganti
    /// bukit batu faceted low-poly, garis pantai berkelok alami,
    /// vegetasi khas tiap bioma, crane pelabuhan rangka truss.
    /// Semua prop visual-only (tanpa collider) terdaftar ke
    /// PropCullingManager; NavMesh/grid/gameplay tidak disentuh.
    /// </summary>
    public class BiomeMexico : MonoBehaviour
    {
        public static BiomeMexico Instance { get; private set; }

        // Bioma: 0 Lembah Subur Bajio, 1 Sierra Madre,
        //        2 Gurun Perbatasan Utara, 3 Pesisir Tropis.
        static readonly Vector2[] Centers =
        {
            new Vector2(-390f, 393f),  // Frontera Oeste  -> gurun
            new Vector2(0f, 393f),     // Paso Fronterizo -> gurun
            new Vector2(390f, 393f),   // Mesa Alta       -> gurun
            new Vector2(-450f, 0f),    // Costa Esmeralda -> pesisir
            new Vector2(-150f, 0f),    // Valle Inicial   -> subur
            new Vector2(150f, 0f),     // Llanos Centro   -> subur
            new Vector2(450f, 0f),     // Sierra Seca     -> sierra
            new Vector2(-390f, -393f), // Bahia del Sur   -> pesisir
            new Vector2(0f, -393f),    // Rio del Sur     -> pesisir
            new Vector2(390f, -393f),  // Canon Rojo      -> sierra
        };
        static readonly int[] CenterBiome = { 2, 2, 2, 3, 0, 0, 1, 3, 3, 1 };
        static readonly Vector2[] Halves =
        {
            new Vector2(157.5f, 157.5f), new Vector2(157.5f, 157.5f),
            new Vector2(157.5f, 157.5f), new Vector2(120f, 150f),
            new Vector2(120f, 150f), new Vector2(120f, 150f),
            new Vector2(120f, 150f), new Vector2(157.5f, 157.5f),
            new Vector2(157.5f, 157.5f), new Vector2(157.5f, 157.5f),
        };

        bool _applied;
        bool _started, _paintPending, _painted;
        readonly Dictionary<string, Material> _mats =
            new Dictionary<string, Material>();
        Mesh _ball, _cone, _cyl, _box;

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded += (s, m) => TryCreate(s);
            TryCreate(SceneManager.GetActiveScene());
        }

        static void TryCreate(Scene scene)
        {
            if (scene.name != "Main" && scene.name != "MainMenu")
                return;
            if (FindFirstObjectByType<BiomeMexico>() != null) return;
            new GameObject("BiomeMexicoBootstrap")
                .AddComponent<BiomeMexico>();
        }

        void Awake()
        {
            Instance = this;
            Apply();
        }

        void Start()
        {
            _started = true;
            // Patch15 1A: cat terrain dari Start via coroutine
            // (yield antar baris) agar Awake tidak freeze.
            if (_paintPending) StartCoroutine(PaintTerrainCo());
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        /// <summary>Garis pantai berkelok alami (x pantai per z).</summary>
        public static float CoastX(float z) =>
            -552f + 26f * Mathf.Sin(z * 0.0075f) +
            16f * Mathf.Sin(z * 0.019f + 1.7f);

        static float RiverNorthZ(float x) =>
            210f + Mathf.Sin(x * 0.0067f) * 15f;
        static float RiverSouthZ(float x) =>
            -210f + Mathf.Sin(x * 0.006f + 2f) * 15f;

        /// <summary>Bobot 4 bioma di titik dunia (blended halus).</summary>
        public static Vector4 BiomeWeights(float x, float z)
        {
            Vector4 w = Vector4.zero;
            for (int i = 0; i < Centers.Length; i++)
            {
                float dx = x - Centers[i].x, dz = z - Centers[i].y;
                float d2 = dx * dx + dz * dz;
                float v = 1f / Mathf.Pow(1f + d2 / (235f * 235f), 2f);
                w[CenterBiome[i]] += v;
            }
            float sum = w.x + w.y + w.z + w.w;
            return sum > 0.0001f ? w / sum : new Vector4(0f, 0f, 1f, 0f);
        }

        public static int DominantBiome(float x, float z)
        {
            Vector4 w = BiomeWeights(x, z);
            int best = 0;
            for (int i = 1; i < 4; i++)
                if (w[i] > w[best]) best = i;
            return best;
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

        Material Mat(string name)
        {
            if (_mats.TryGetValue(name, out var m)) return m;
            m = Resources.Load<Material>("HD/" + name);
            _mats[name] = m;
            return m;
        }

        Material ColorMat(string name, Color c, float smooth = 0.12f,
                         float metallic = 0f)
        {
            if (_mats.TryGetValue(name, out var m)) return m;
            var shader = Shader.Find(
                "Universal Render Pipeline/Lit");
            m = new Material(shader) { name = name };
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            m.enableInstancing = true;
            _mats[name] = m;
            return m;
        }

        Material TintClone(string src, string name, Color tint)
        {
            if (_mats.TryGetValue(name, out var m)) return m;
            var s = Mat(src);
            m = s != null ? new Material(s) : ColorMat(name, tint);
            m.name = name;
            m.SetColor("_BaseColor", tint);
            m.enableInstancing = true;
            _mats[name] = m;
            return m;
        }

        /// <summary>Jalankan diversifikasi (juga dipanggil foto).</summary>
        public void Apply()
        {
            if (_applied) return;
            _applied = true;
            BuildSharedMeshes();
            var root = new GameObject("BiomeMexicoProps");
            root.transform.SetParent(transform, false);
            bool main = SceneManager.GetActiveScene().name == "Main";
            int mesas = ReplaceMesas(root.transform);
            int dermaga = 0;
            if (main)
            {
                SchedulePaintTerrain();
                BuildCoast(root.transform);
                // Patch15 1A dedup: Vegetation() + RestyleBorders()
                // TIDAK dipanggil lagi. Pohon ditangani
                // ContinuousMapMexico.BuildForest()/AddTree()
                // (mesh gabungan 4 bioma), batas region ditangani
                // BuildOrganicBorders() + HideSquareMarkers().
                // Method lama dibiarkan tidak terpanggil.
                dermaga = PortDetail(root.transform);
                TidyExportBlocks();
            }
            var culling = FindFirstObjectByType<PropCullingManager>();
            if (culling != null && main)
                culling.RegisterRoot(root.transform);
            Debug.Log("BIOMA_MEXICO scene=" +
                      SceneManager.GetActiveScene().name +
                      " mesaFaceted=" + mesas +
                      " vegetasi=0(dedup)" +
                      " borderPutus=0(dedup)" +
                      " dermagaRenderer=" + dermaga);
        }

        // ------------------------------------------------ terrain bioma
        void SchedulePaintTerrain()
        {
            if (_painted || _paintPending) return;
            if (!Application.isPlaying)
            {
                // Foto QA edit-mode: coroutine tidak jalan,
                // selesaikan sinkron agar frame final ter-cat.
                var it = PaintTerrainCo();
                while (it.MoveNext()) { }
            }
            else if (_started) StartCoroutine(PaintTerrainCo());
            else _paintPending = true; // dijalankan Start()
        }

        IEnumerator PaintTerrainCo()
        {
            _paintPending = false;
            var ground = GameObject.Find("Ground");
            if (ground == null) yield break;
            var renderer = ground.GetComponent<Renderer>();
            if (renderer == null) yield break;
            // Patch15 1A: 1024 -> 512 (normal/bump dipertahankan).
            const int S = 512;
            var tex = new Texture2D(S, S, TextureFormat.RGB24, true)
            {
                name = "BiomaMexicoTerrain",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 8,
            };
            var px = new Color[S * S];
            for (int j = 0; j < S; j++)
            {
                float z = -600f + 1200f * j / (S - 1);
                for (int i = 0; i < S; i++)
                {
                    float x = -600f + 1200f * i / (S - 1);
                    px[j * S + i] = TerrainColor(x, z);
                }
                yield return null; // anti-freeze antar baris
            }
            tex.SetPixels(px);
            tex.Apply(true);
            var src = Mat("Mat_TerrainGround") ?? Mat("Mat_Terrain");
            var mat = src != null ? new Material(src)
                : ColorMat("Mat_BiomaMexico", Color.white);
            mat.name = "Mat_BiomaMexico";
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", Vector2.one);
            mat.SetTextureOffset("_BaseMap", Vector2.zero);
            // Detail PBR halus dari normal map HD yang sudah ada.
            // Patch15 TAHAP 2: _BumpScale 1,2 agar kontur/
            // noise terrain terbaca; blend warna 4 bioma
            // TerrainColor di atas tidak diubah.
            mat.SetTextureScale("_BumpMap", new Vector2(150f, 150f));
            if (mat.HasProperty("_BumpScale"))
                mat.SetFloat("_BumpScale", 1.2f);
            if (mat.HasProperty("_BumpMap") &&
                mat.GetTexture("_BumpMap") != null)
                mat.EnableKeyword("_NORMALMAP");
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.04f);
            // Patch15 TAHAP 2: klon Mat_TerrainGround
            // Metallic=1 + gloss map membuat terrain putih
            // mengkilap di close-up; tanah harus doff.
            if (mat.HasProperty("_Metallic"))
                mat.SetFloat("_Metallic", 0f);
            if (mat.HasProperty("_MetallicGlossMap"))
                mat.SetTexture("_MetallicGlossMap", null);
            mat.DisableKeyword("_METALLICSPECGLOSSMAP");
            mat.enableInstancing = true;
            renderer.sharedMaterial = mat;
            _painted = true;
        }

        static float Hash(float a, float b)
        {
            float s = Mathf.Sin(a * 127.1f + b * 311.7f) * 43758.5453f;
            return s - Mathf.Floor(s);
        }

        static Color TerrainColor(float x, float z)
        {
            Vector4 w = BiomeWeights(x, z);
            float n1 = Mathf.PerlinNoise(x * 0.012f + 31f, z * 0.012f + 7f);
            float n2 = Mathf.PerlinNoise(x * 0.045f + 3f, z * 0.045f + 19f);
            float n3 = Mathf.PerlinNoise(x * 0.16f, z * 0.16f);

            // 0 Lembah subur Bajio: rumput hijau/zaitun + petak tani.
            Color fertile = Color.Lerp(
                new Color(0.30f, 0.44f, 0.20f),
                new Color(0.45f, 0.58f, 0.27f), n1);
            float cellX = Mathf.Floor((x + 600f) / 68f);
            float cellZ = Mathf.Floor((z + 600f) / 48f);
            float cellHash = Hash(cellX, cellZ);
            if (cellHash < 0.52f)
            {
                float rows = 0.5f + 0.5f * Mathf.Sin(x * 1.15f + cellHash * 9f);
                Color crop = cellHash < 0.26f
                    ? Color.Lerp(new Color(0.36f, 0.26f, 0.16f),
                                 new Color(0.46f, 0.34f, 0.20f), rows)
                    : Color.Lerp(new Color(0.24f, 0.42f, 0.18f),
                                 new Color(0.38f, 0.55f, 0.24f), rows);
                fertile = Color.Lerp(fertile, crop, 0.72f);
            }
            fertile *= 0.92f + n2 * 0.16f;

            // 1 Sierra Madre: lereng hijau-coklat berbatu.
            float strata = 0.5f + 0.5f *
                Mathf.Sin(z * 0.055f + x * 0.021f + n1 * 4f);
            Color sierra = Color.Lerp(
                new Color(0.36f, 0.40f, 0.24f),
                new Color(0.50f, 0.44f, 0.32f), strata);
            sierra = Color.Lerp(sierra,
                new Color(0.45f, 0.46f, 0.44f),
                Mathf.Clamp01((n2 - 0.55f) * 1.6f));
            sierra *= 0.88f + n3 * 0.24f;

            // 2 Gurun Sonora/Chihuahua: pasir oker kemerahan.
            Color desert = Color.Lerp(
                new Color(0.80f, 0.60f, 0.38f),
                new Color(0.72f, 0.47f, 0.30f), n1);
            desert = Color.Lerp(desert,
                new Color(0.86f, 0.70f, 0.47f),
                Mathf.Clamp01((n2 - 0.5f) * 1.4f));
            desert *= 0.93f + n3 * 0.14f;

            // 3 Pesisir tropis: rumput tropis + pasir pantai cerah.
            Color coast = Color.Lerp(
                new Color(0.32f, 0.54f, 0.27f),
                new Color(0.48f, 0.64f, 0.32f), n1);
            float dCoast = x - CoastX(z);
            float sand = 1f - Mathf.Clamp01((dCoast - 2f) / 58f);
            sand = sand * sand * (3f - 2f * sand);
            coast = Color.Lerp(coast,
                new Color(0.90f, 0.78f, 0.55f), sand * 0.95f);
            if (dCoast < -4f) // dasar laut dangkal
                coast = Color.Lerp(coast,
                    new Color(0.35f, 0.55f, 0.48f),
                    Mathf.Clamp01((-dCoast - 4f) / 40f));
            coast *= 0.93f + n2 * 0.14f;

            Color c = fertile * w.x + sierra * w.y +
                      desert * w.z + coast * w.w;

            // Bantaran sungai lebih hijau subur di semua bioma.
            float dRiver = Mathf.Min(
                Mathf.Abs(z - RiverNorthZ(x)),
                Mathf.Abs(z - RiverSouthZ(x)));
            float bank = 1f - Mathf.Clamp01((dRiver - 12f) / 34f);
            c = Color.Lerp(c, new Color(0.34f, 0.52f, 0.26f),
                           bank * 0.55f);
            return c;
        }

        // ------------------------------------------------ pantai berkelok
        // Patch15 1A: tanpa raycast per titik; rumus tinggi
        // terrain yang sama dipakai ContinuousMapMexico.
        float GroundY(float x, float z) =>
            ContinuousMapMexico.HeightAt(x, z);

        void BuildCoast(Transform root)
        {
            var sand = TintClone("Mat_Terrain", "Mat_PasirPantai",
                new Color(1.15f, 1.02f, 0.78f));
            var foam = Mat("Mat_Busa");
            var shallow = TintClone("Mat_Air", "Mat_AirDangkal",
                new Color(0.55f, 0.95f, 0.92f, 0.85f));
            Ribbon(root, "PantaiPasirBioma", -8f, 36f, 0.14f, sand);
            if (shallow != null)
                Ribbon(root, "AirDangkalBioma", -78f, -6f, 0.20f, shallow);
            if (foam != null)
                Ribbon(root, "BusaPantaiBioma", -12f, 3f, 0.30f, foam);
        }

        void Ribbon(Transform root, string name, float offA, float offB,
                    float lift, Material mat)
        {
            const int steps = 80;
            var verts = new Vector3[(steps + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var tris = new int[steps * 6];
            for (int i = 0; i <= steps; i++)
            {
                float z = -600f + 1200f * i / steps;
                float cx = CoastX(z);
                float xa = cx + offA, xb = cx + offB;
                verts[i * 2] = new Vector3(xa,
                    Mathf.Max(GroundY(xa, z), -1.35f) + lift, z);
                verts[i * 2 + 1] = new Vector3(xb,
                    Mathf.Max(GroundY(xb, z), -1.35f) + lift, z);
                uvs[i * 2] = new Vector2(0f, i * 2.2f);
                uvs[i * 2 + 1] = new Vector2(1.6f, i * 2.2f);
                if (i < steps)
                {
                    int a = i * 2, t = i * 6;
                    tris[t] = a; tris[t + 1] = a + 2; tris[t + 2] = a + 1;
                    tris[t + 3] = a + 1; tris[t + 4] = a + 2;
                    tris[t + 5] = a + 3;
                }
            }
            var mesh = new Mesh { name = name };
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
        }

        // ------------------------------------------------ border terkunci
        int RestyleBorders()
        {
            var mgr = FindFirstObjectByType<TerritoryManager>();
            if (mgr == null || mgr.regions == null) return 0;
            var dashMat = ColorMat("Mat_BatasPutus",
                new Color(0.92f, 0.55f, 0.16f), 0.35f);
            dashMat.SetColor("_EmissionColor",
                new Color(0.55f, 0.24f, 0.04f));
            dashMat.EnableKeyword("_EMISSION");
            var postMat = ColorMat("Mat_PatokBatas",
                new Color(0.85f, 0.62f, 0.20f), 0.3f, 0.25f);
            var tintMat = new Material(Shader.Find(
                "Universal Render Pipeline/Lit"))
            { name = "Mat_TintHalus" };
            tintMat.SetColor("_BaseColor",
                new Color(0.95f, 0.45f, 0.18f, 0.055f));
            tintMat.SetFloat("_Surface", 1f);
            tintMat.SetFloat("_Blend", 0f);
            tintMat.SetFloat("_SrcBlend",
                (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            tintMat.SetFloat("_DstBlend",
                (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            tintMat.SetFloat("_ZWrite", 0f);
            tintMat.renderQueue = 3000;
            tintMat.enableInstancing = true;

            int done = 0;
            foreach (var region in mgr.regions)
            {
                if (region.borderRoot == null) continue;
                // Hapus cat kotak oranye penuh + rangka solid lama.
                foreach (Transform ch in region.borderRoot.transform)
                    if (ch.name != "BatasPutusBioma")
                        ch.gameObject.SetActive(false);
                if (region.borderRoot.transform
                        .Find("BatasPutusBioma") != null)
                    continue;
                var holder = new GameObject("BatasPutusBioma");
                holder.transform.SetParent(
                    region.borderRoot.transform, false);
                float hx = region.half.x, hz = region.half.y;
                // Tint sangat halus setinggi tanah (tekstur tetap
                // terlihat), bukan bidang oranye solid melayang.
                var tint = Part(holder.transform, _box, "TintHalus",
                    new Vector3(0f, 0.09f, 0f),
                    new Vector3(hx * 2f, 0.05f, hz * 2f), tintMat);
                tint.GetComponent<Renderer>().shadowCastingMode =
                    ShadowCastingMode.Off;
                // Garis putus-putus di pinggir zona.
                DashLine(holder.transform, new Vector2(-hx, hz),
                    new Vector2(hx, hz), dashMat);
                DashLine(holder.transform, new Vector2(-hx, -hz),
                    new Vector2(hx, -hz), dashMat);
                DashLine(holder.transform, new Vector2(-hx, -hz),
                    new Vector2(-hx, hz), dashMat);
                DashLine(holder.transform, new Vector2(hx, -hz),
                    new Vector2(hx, hz), dashMat);
                // Patok batas di sudut + tengah sisi.
                foreach (Vector2 c in new[]
                {
                    new Vector2(-hx, -hz), new Vector2(hx, -hz),
                    new Vector2(-hx, hz), new Vector2(hx, hz),
                    new Vector2(0f, -hz), new Vector2(0f, hz),
                    new Vector2(-hx, 0f), new Vector2(hx, 0f),
                })
                {
                    Part(holder.transform, _cyl, "PatokBatas",
                        new Vector3(c.x, 1.6f, c.y),
                        new Vector3(0.55f, 3.2f, 0.55f), postMat);
                    Part(holder.transform, _ball, "KepalaPatok",
                        new Vector3(c.x, 3.45f, c.y),
                        Vector3.one * 0.85f, dashMat);
                }
                done++;
            }
            return done;
        }

        void DashLine(Transform parent, Vector2 a, Vector2 b,
                      Material mat)
        {
            float len = Vector2.Distance(a, b);
            Vector2 dir = (b - a) / len;
            float yaw = Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;
            for (float d = 7f; d < len - 4f; d += 26f)
            {
                Vector2 p = a + dir * d;
                Part(parent, _box, "GarisPutus",
                    new Vector3(p.x, 0.32f, p.y),
                    new Vector3(0.85f, 0.55f, 14f), mat, yaw);
            }
        }

        // ------------------------------------------------ mesa faceted
        int ReplaceMesas(Transform root)
        {
            int count = 0;
            var mesas = new List<Transform>();
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
                if (t.name == "Mesa" || t.name.StartsWith("MesaK") ||
                    t.name.StartsWith("MesaT"))
                    mesas.Add(t);
            foreach (var mesa in mesas)
            {
                var rends = mesa.GetComponentsInChildren<Renderer>(true);
                if (rends.Length == 0) continue;
                Bounds b = rends[0].bounds;
                foreach (var r in rends) b.Encapsulate(r.bounds);
                // Sembunyikan silinder bertumpuk + model lama yang
                // tampak seperti silinder; ganti satu rock faceted.
                // SetActive, bukan renderer.enabled: PropCulling
                // Refresh akan menghidupkan renderer lagi.
                foreach (Transform ch in mesa)
                    ch.gameObject.SetActive(false);
                Vector3 c = b.center;
                int biome = SceneManager.GetActiveScene().name == "Main"
                    ? DominantBiome(c.x, c.z) : 2;
                Material mat = biome == 2
                    ? TintClone("Mat_Batu", "Mat_BatuMerahUtara",
                        new Color(0.84f, 0.60f, 0.48f))
                    : biome == 1
                    ? TintClone("Mat_Batu", "Mat_BatuAbuLumut",
                        new Color(0.58f, 0.62f, 0.52f))
                    : TintClone("Mat_Batu", "Mat_BatuCoklat",
                        new Color(0.72f, 0.62f, 0.52f));
                mat.SetTexture("_BaseMap", null);
                float radius = Mathf.Max(b.size.x, b.size.z) * 0.45f;
                float height = Mathf.Max(b.size.y * 0.92f, 8f);
                var go = new GameObject("BukitBatuFaceted");
                go.transform.SetParent(root, false);
                Vector3 place = new Vector3(c.x, b.min.y - 0.5f, c.z);
                // Bug lama: mesa gerbang Canon Rojo terpasang di
                // tengah peta (0,0) menimpa highway; pindahkan ke
                // landmark Canon yang benar (450,-453).
                Transform anc = mesa.parent;
                while (anc != null && !anc.name.Contains("Canyon"))
                    anc = anc.parent;
                if (anc != null && Mathf.Abs(c.x) < 80f &&
                    Mathf.Abs(c.z) < 80f)
                    place = new Vector3(450f + mesa.position.x, -0.5f,
                                        -453f + mesa.position.z);
                go.transform.position = place;
                go.transform.rotation = Quaternion.Euler(0f,
                    Hash(c.x, c.z) * 360f, 0f);
                go.AddComponent<MeshFilter>().sharedMesh =
                    FacetedRock(radius, height,
                        (int)(Mathf.Abs(c.x * 3f + c.z) % 9973));
                var r2 = go.AddComponent<MeshRenderer>();
                r2.sharedMaterial = mat;
                r2.shadowCastingMode = ShadowCastingMode.On;
                r2.receiveShadows = true;
                count++;
            }
            return count;
        }

        static Mesh FacetedRock(float radius, float height, int seed)
        {
            var rng = new System.Random(seed + 12345);
            const int seg = 8, rings = 5;
            float[] profile = { 1.08f, 0.88f, 0.72f, 0.52f, 0.34f };
            var ringPts = new Vector3[rings][];
            for (int rI = 0; rI < rings; rI++)
            {
                ringPts[rI] = new Vector3[seg];
                float driftX = (float)(rng.NextDouble() - 0.5) * radius * 0.16f;
                float driftZ = (float)(rng.NextDouble() - 0.5) * radius * 0.16f;
                for (int s = 0; s < seg; s++)
                {
                    float ang = s / (float)seg * Mathf.PI * 2f;
                    float jitter = 0.64f +
                        (float)rng.NextDouble() * 0.62f;
                    float rad = radius * profile[rI] * jitter;
                    ringPts[rI][s] = new Vector3(
                        Mathf.Cos(ang) * rad * 1.12f + driftX,
                        height * rI / (rings - 1f) +
                        (rI > 0 && rI < rings - 1
                            ? (float)(rng.NextDouble() - 0.5) * height * 0.10f : 0f),
                        Mathf.Sin(ang) * rad * 0.88f + driftZ);
                }
            }
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            void Tri(Vector3 a, Vector3 b, Vector3 c2)
            {
                verts.Add(a); verts.Add(b); verts.Add(c2);
                uvs.Add(new Vector2(a.x / radius * 0.5f + 0.5f,
                                    a.y / height));
                uvs.Add(new Vector2(b.x / radius * 0.5f + 0.5f,
                                    b.y / height));
                uvs.Add(new Vector2(c2.x / radius * 0.5f + 0.5f,
                                    c2.y / height));
            }
            for (int rI = 0; rI < rings - 1; rI++)
                for (int s = 0; s < seg; s++)
                {
                    int s2 = (s + 1) % seg;
                    Tri(ringPts[rI][s], ringPts[rI + 1][s],
                        ringPts[rI][s2]);
                    Tri(ringPts[rI][s2], ringPts[rI + 1][s],
                        ringPts[rI + 1][s2]);
                }
            Vector3 top = new Vector3(radius * 0.14f, height * 1.10f, -radius * 0.10f);
            for (int s = 0; s < seg; s++)
                Tri(ringPts[rings - 1][s], top,
                    ringPts[rings - 1][(s + 1) % seg]);
            var mesh = new Mesh { name = "BukitBatuFaceted" };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            var tris = new int[verts.Count];
            for (int i = 0; i < tris.Length; i++) tris[i] = i;
            mesh.triangles = tris;
            mesh.RecalculateNormals(); // flat shading (non-indexed)
            mesh.RecalculateBounds();
            return mesh;
        }

        // ------------------------------------------------ vegetasi bioma
        int Vegetation(Transform root)
        {
            var rng = new System.Random(20261228);
            int placed = 0;
            // target per bioma: subur, sierra, gurun, pesisir
            int[] target = { 80, 105, 42, 72 };
            int[] got = new int[4];
            for (int guard = 0; guard < 9000; guard++)
            {
                bool done = true;
                for (int i = 0; i < 4; i++)
                    if (got[i] < target[i]) done = false;
                if (done) break;
                float x = (float)(rng.NextDouble() * 2 - 1) * 585f;
                float z = (float)(rng.NextDouble() * 2 - 1) * 585f;
                int biome = DominantBiome(x, z);
                if (got[biome] >= target[biome]) continue;
                if (!Plantable(x, z, biome)) continue;
                float y = GroundY(x, z);
                if (y < -0.4f) continue;
                var pos = new Vector3(x, y - 0.15f, z);
                // Peta kontinu: pohon ~1,8x agar lebih tinggi
                // dari rumah 1 lantai.
                float s = (0.8f + (float)rng.NextDouble() * 0.55f) *
                          1.8f;
                switch (biome)
                {
                    case 0: Broadleaf(root, pos, s, rng); break;
                    case 1: Pine(root, pos, s, rng); break;
                    case 2: Saguaro(root, pos, s, rng); break;
                    default: Palm(root, pos, s, rng); break;
                }
                got[biome]++;
                placed++;
            }
            Debug.Log("BIOMA_VEGETASI subur=" + got[0] +
                      " sierra=" + got[1] + " gurun=" + got[2] +
                      " pesisir=" + got[3]);
            return placed;
        }

        bool Plantable(float x, float z, int biome)
        {
            if (x < CoastX(z) + 14f) return false;
            if (Mathf.Abs(z - RiverNorthZ(x)) < 20f) return false;
            if (Mathf.Abs(z - RiverSouthZ(x)) < 20f) return false;
            float dHwy = Mathf.Min(
                Mathf.Abs(x - 24f * Mathf.Sin(z * 0.0053f)),
                Mathf.Min(
                    Mathf.Abs(z - (174f + 18f * Mathf.Sin(x * 0.0053f))),
                    Mathf.Abs(z - (-174f +
                        18f * Mathf.Sin(x * 0.0053f + 1f)))));
            if (dHwy < 17f) return false;
            float dOut = DistOutsideZones(x, z);
            // Di dalam zona bangun hanya pinggiran subur/pesisir,
            // agar tidak menutupi lahan bangunan pemain.
            if (dOut <= 0.01f)
            {
                if (biome != 0 && biome != 3) return false;
                float edge = float.MaxValue;
                for (int i = 0; i < Centers.Length; i++)
                    edge = Mathf.Min(edge, Mathf.Min(
                        Halves[i].x - Mathf.Abs(x - Centers[i].x),
                        Halves[i].y - Mathf.Abs(z - Centers[i].y)));
                if (edge > 26f) return false;
            }
            return true;
        }

        void Pine(Transform root, Vector3 p, float s, System.Random rng)
        {
            var trunk = ColorMat("Mat_BatangPinus",
                new Color(0.32f, 0.22f, 0.14f));
            var leaf = ColorMat("Mat_DaunPinus",
                new Color(0.16f, 0.34f, 0.20f));
            var leaf2 = ColorMat("Mat_DaunPinus2",
                new Color(0.22f, 0.42f, 0.24f));
            Part(root, _cyl, "PinusBatang", p + Vector3.up * 1.6f * s,
                new Vector3(0.5f, 3.2f, 0.5f) * s, trunk);
            Part(root, _cone, "PinusDaun", p + Vector3.up * 4.6f * s,
                new Vector3(4.6f, 5.6f, 4.6f) * s, leaf,
                rng.Next(0, 360));
            Part(root, _cone, "PinusDaunAtas",
                p + Vector3.up * 7.4f * s,
                new Vector3(3.1f, 4.4f, 3.1f) * s, leaf2,
                rng.Next(0, 360));
        }

        void Broadleaf(Transform root, Vector3 p, float s,
                       System.Random rng)
        {
            var trunk = ColorMat("Mat_BatangPohon",
                new Color(0.36f, 0.26f, 0.16f));
            var leaf = ColorMat("Mat_DaunRindang",
                new Color(0.20f, 0.42f, 0.20f));
            var leaf2 = ColorMat("Mat_DaunRindang2",
                new Color(0.34f, 0.56f, 0.26f));
            Part(root, _cyl, "PohonBatang", p + Vector3.up * 1.9f * s,
                new Vector3(0.65f, 3.8f, 0.65f) * s, trunk);
            Part(root, _ball, "PohonTajuk", p + Vector3.up * 5.2f * s,
                new Vector3(6.2f, 4.4f, 6.2f) * s, leaf,
                rng.Next(0, 360));
            Part(root, _ball, "PohonTajuk2",
                p + new Vector3(1.7f, 6.4f, 0.8f) * s,
                new Vector3(4.2f, 3.2f, 4.2f) * s, leaf2,
                rng.Next(0, 360));
        }

        void Palm(Transform root, Vector3 p, float s, System.Random rng)
        {
            var trunk = ColorMat("Mat_BatangPalem",
                new Color(0.45f, 0.36f, 0.24f));
            var leaf = ColorMat("Mat_DaunPalem",
                new Color(0.22f, 0.52f, 0.28f));
            float lean = (float)(rng.NextDouble() * 14 - 7);
            var top = p + new Vector3(lean * 0.09f * s, 7.6f * s, 0f);
            var stem = Part(root, _cyl, "PalemBatang",
                p + Vector3.up * 3.8f * s,
                new Vector3(0.55f, 7.6f, 0.55f) * s, trunk);
            stem.transform.rotation =
                Quaternion.Euler(0f, rng.Next(0, 360), lean);
            for (int i = 0; i < 6; i++)
            {
                float ang = i * 60f + rng.Next(0, 30);
                var frond = Part(root, _box, "PalemPelepah", top,
                    new Vector3(0.95f, 0.10f, 4.6f) * s, leaf);
                frond.transform.rotation =
                    Quaternion.Euler(24f, ang, 0f);
                frond.transform.position = top +
                    frond.transform.forward * 1.9f * s +
                    Vector3.up * 0.25f * s;
            }
            Part(root, _ball, "PalemBuah", top - Vector3.up * 0.4f * s,
                Vector3.one * 0.9f * s,
                ColorMat("Mat_BuahPalem", new Color(0.55f, 0.42f, 0.18f)));
        }

        void Saguaro(Transform root, Vector3 p, float s,
                     System.Random rng)
        {
            var skin = ColorMat("Mat_Saguaro",
                new Color(0.30f, 0.52f, 0.34f), 0.25f);
            Part(root, _cyl, "SaguaroBatang", p + Vector3.up * 2.6f * s,
                new Vector3(0.95f, 5.2f, 0.95f) * s, skin);
            Part(root, _ball, "SaguaroPuncak", p + Vector3.up * 5.2f * s,
                new Vector3(0.95f, 0.8f, 0.95f) * s, skin);
            float side = rng.Next(0, 2) == 0 ? 1f : -1f;
            Part(root, _cyl, "SaguaroLengan",
                p + new Vector3(side * 1.05f, 3.1f, 0f) * s,
                new Vector3(0.55f, 2.2f, 0.55f) * s, skin);
            Part(root, _cyl, "SaguaroSiku",
                p + new Vector3(side * 0.62f, 2.15f, 0f) * s,
                new Vector3(0.5f, 1.1f, 0.5f) * s, skin, 0f, 90f);
        }

        // ------------------------------------------------ pelabuhan & blok
        int PortDetail(Transform root)
        {
            // Sembunyikan crane kuning primitif lama.
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsSortMode.None))
                if (t.name == "KakiCrane" || t.name == "BoomCrane" ||
                    t.name == "KabinCrane" || t.name == "KabelCrane" ||
                    t.name == "KontainerGantung")
                {
                    t.gameObject.SetActive(false);
                }
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsSortMode.None))
                if (t.name.StartsWith("ModelHD_gantry") ||
                    t.name.StartsWith("ModelHD_shipping_container"))
                    t.gameObject.SetActive(false);
            // Busa sungai VisualHD membuat sungai pucat selebar
            // pita; matikan busa darat, sungai ditint tosca gelap.
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsSortMode.None))
            {
                if (t.name == "BusaPantaiHD" &&
                    Mathf.Abs(t.position.x) < 500f)
                    t.gameObject.SetActive(false);
                if (t.name == "SungaiUtara" || t.name == "SungaiSelatan")
                {
                    var r = t.GetComponent<Renderer>();
                    if (r != null)
                        r.sharedMaterial = TintClone("Mat_Air",
                            "Mat_SungaiBioma",
                            new Color(0.22f, 0.58f, 0.64f));
                }
            }
            // Kapal HD diperkecil proporsional + geser ke laut.
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsSortMode.None))
                if (t.name == "ModelHD_Port")
                {
                    t.localScale *= 0.82f;
                    t.position += new Vector3(-10f, 0f, 0f);
                }
            // Patch15 1A: TrussCrane()/Container() per rusuk
            // (~250 GameObject) diganti mesh gabungan per
            // material: baja, baja gelap, kaca, rusuk, dan
            // 4 warna kontainer = maks 8 renderer dermaga+crane.
            // Geometri/posisi sama persis versi lama.
            return BuildPortCombined(root);
        }

        int BuildPortCombined(Transform root)
        {
            var steel = TintClone("Mat_Metal", "Mat_BajaCrane",
                new Color(0.74f, 0.56f, 0.36f));
            steel.SetFloat("_Metallic", 0.65f);
            steel.SetFloat("_Smoothness", 0.45f);
            var dark = ColorMat("Mat_BajaGelap",
                new Color(0.22f, 0.24f, 0.27f), 0.45f, 0.7f);
            var glass = Mat("Mat_Kaca") ??
                ColorMat("Mat_KacaCrane", new Color(0.2f, 0.45f, 0.55f),
                    0.85f, 0.2f);
            var rib = ColorMat("Mat_RusukKontainer",
                new Color(0.25f, 0.27f, 0.30f), 0.4f, 0.5f);
            var cols = new[]
            {
                Mat("Mat_KontainerMerah"), Mat("Mat_KontainerBiru"),
                Mat("Mat_KontainerHijau"), Mat("Mat_KontainerKuning"),
            };
            var builders = new Dictionary<Material, PortMesh>();
            PortMesh B(Material m)
            {
                if (m == null) m = dark;
                if (!builders.TryGetValue(m, out var b))
                    builders[m] = b = new PortMesh();
                return b;
            }
            Vector3 o = new Vector3(-540f, 0f, 2f); // basis crane
            // 4 kaki rangka + palang silang diagonal.
            foreach (Vector2 c in new[]
            {
                new Vector2(-6f, -7f), new Vector2(6f, -7f),
                new Vector2(-6f, 7f), new Vector2(6f, 7f),
            })
                B(steel).Box(o + new Vector3(c.x, 11f, c.y),
                    new Vector3(0.85f, 22f, 0.85f));
            for (int lvl = 0; lvl < 3; lvl++)
            {
                float y = 4f + lvl * 7f;
                B(dark).Beam(o + new Vector3(-6f, y, -7f),
                    o + new Vector3(6f, y + 6.4f, -7f), 0.34f);
                B(dark).Beam(o + new Vector3(6f, y, -7f),
                    o + new Vector3(-6f, y + 6.4f, -7f), 0.34f);
                B(dark).Beam(o + new Vector3(-6f, y, 7f),
                    o + new Vector3(6f, y + 6.4f, 7f), 0.34f);
                B(dark).Beam(o + new Vector3(6f, y, 7f),
                    o + new Vector3(-6f, y + 6.4f, 7f), 0.34f);
                B(dark).Beam(o + new Vector3(-6f, y, -7f),
                    o + new Vector3(-6f, y + 6.4f, 7f), 0.34f);
                B(dark).Beam(o + new Vector3(6f, y, 7f),
                    o + new Vector3(6f, y + 6.4f, -7f), 0.34f);
            }
            // Boom truss ke laut (barat) + penyeimbang.
            B(steel).Beam(o + new Vector3(10f, 23.2f, -2.2f),
                o + new Vector3(-34f, 23.2f, -2.2f), 0.55f);
            B(steel).Beam(o + new Vector3(10f, 23.2f, 2.2f),
                o + new Vector3(-34f, 23.2f, 2.2f), 0.55f);
            B(steel).Beam(o + new Vector3(10f, 26.2f, 0f),
                o + new Vector3(-34f, 24.6f, 0f), 0.45f);
            for (float x = -30f; x <= 8f; x += 6.3f)
            {
                B(dark).Beam(o + new Vector3(x, 23.2f, -2.2f),
                    o + new Vector3(x + 3.1f, 25.4f, 0f), 0.26f);
                B(dark).Beam(o + new Vector3(x, 23.2f, 2.2f),
                    o + new Vector3(x + 3.1f, 25.4f, 0f), 0.26f);
            }
            B(steel).Box(o + new Vector3(2f, 25.6f, 0f),
                new Vector3(3.2f, 5.2f, 3.2f));
            B(dark).Beam(o + new Vector3(2f, 28.2f, 0f),
                o + new Vector3(-33f, 24.8f, 0f), 0.16f);
            B(dark).Beam(o + new Vector3(2f, 28.2f, 0f),
                o + new Vector3(11f, 23.4f, 0f), 0.16f);
            // Kabin kaca + troli + kabel + kait + penyeimbang.
            B(glass).Box(o + new Vector3(-8f, 21.2f, 3.4f),
                new Vector3(3.6f, 3.0f, 3.2f));
            B(dark).Box(o + new Vector3(-8f, 22.9f, 3.4f),
                new Vector3(4.0f, 0.35f, 3.6f));
            B(dark).Box(o + new Vector3(-26f, 22.6f, 0f),
                new Vector3(3.4f, 1.1f, 4.6f));
            foreach (float dz in new[] { -1.6f, 1.6f })
                B(dark).CylY(o + new Vector3(-26f, 16.5f, dz),
                    0.07f, 11f);
            B(dark).Box(o + new Vector3(-26f, 11.2f, 0f),
                new Vector3(8.5f, 0.7f, 3.6f));
            B(dark).Box(o + new Vector3(11.5f, 20.5f, 0f),
                new Vector3(3.4f, 6.5f, 5.5f));
            // Kontainer gantung + tumpukan dermaga berusuk.
            void Kontainer(Vector3 pos, Material mat)
            {
                B(mat).Box(pos, new Vector3(11f, 3.1f, 5.2f));
                for (int i = -4; i <= 4; i++)
                {
                    B(rib).Box(pos + new Vector3(i * 1.22f, 1.58f, 0f),
                        new Vector3(0.24f, 0.10f, 5.25f));
                    B(rib).Box(pos + new Vector3(i * 1.22f, 0f, 2.64f),
                        new Vector3(0.22f, 3.15f, 0.10f));
                    B(rib).Box(pos + new Vector3(i * 1.22f, 0f, -2.64f),
                        new Vector3(0.22f, 3.15f, 0.10f));
                }
            }
            Kontainer(o + new Vector3(-26f, 9.2f, 0f), cols[0]);
            for (int i = 0; i < 6; i++)
                Kontainer(new Vector3(-518f + (i % 3) * 12.5f,
                    1.7f + (i / 3) * 3.3f, 20f), cols[i % 4]);

            int made = 0;
            foreach (var pair in builders)
            {
                var go = new GameObject(
                    "DermagaGabungan_" + pair.Key.name);
                go.transform.SetParent(root, false);
                go.AddComponent<MeshFilter>().sharedMesh =
                    pair.Value.ToMesh(go.name);
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = pair.Key;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
                made++;
            }
            return made;
        }

        /// Mesh gabungan flat-shaded untuk dermaga/crane.
        class PortMesh
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>();

            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                _v.Add(a); _v.Add(b); _v.Add(c);
                _uv.Add(Vector2.zero); _uv.Add(Vector2.right);
                _uv.Add(Vector2.up);
            }

            public void Box(Vector3 center, Vector3 size) =>
                Box(center, size, Quaternion.identity);

            public void Beam(Vector3 a, Vector3 b, float thick)
            {
                Vector3 dir = b - a;
                Box((a + b) * 0.5f,
                    new Vector3(thick, thick, dir.magnitude),
                    Quaternion.LookRotation(dir.normalized,
                        Vector3.up));
            }

            void Box(Vector3 center, Vector3 size, Quaternion rot)
            {
                Vector3 h = size * 0.5f;
                var c = new Vector3[8];
                int idx = 0;
                foreach (float sy in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                foreach (float sx in new[] { -1f, 1f })
                    c[idx++] = center + rot * new Vector3(
                        sx * h.x, sy * h.y, sz * h.z);
                int[][] faces =
                {
                    new[] { 4, 5, 7, 6 }, new[] { 1, 0, 2, 3 },
                    new[] { 0, 1, 5, 4 }, new[] { 3, 2, 6, 7 },
                    new[] { 2, 0, 4, 6 }, new[] { 1, 3, 7, 5 },
                };
                foreach (var f in faces)
                {
                    Tri(c[f[0]], c[f[1]], c[f[2]]);
                    Tri(c[f[0]], c[f[2]], c[f[3]]);
                }
            }

            public void CylY(Vector3 center, float radius,
                             float height)
            {
                const int seg = 8;
                Vector3 top = center + Vector3.up * height * 0.5f;
                Vector3 bot = center - Vector3.up * height * 0.5f;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i / (float)seg * Mathf.PI * 2f;
                    float a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                    var t0 = top + new Vector3(Mathf.Cos(a0) * radius,
                        0f, Mathf.Sin(a0) * radius);
                    var t1 = top + new Vector3(Mathf.Cos(a1) * radius,
                        0f, Mathf.Sin(a1) * radius);
                    var b0 = bot + new Vector3(Mathf.Cos(a0) * radius,
                        0f, Mathf.Sin(a0) * radius);
                    var b1 = bot + new Vector3(Mathf.Cos(a1) * radius,
                        0f, Mathf.Sin(a1) * radius);
                    Tri(b0, t0, b1); Tri(b1, t0, t1);
                    Tri(t0, top, t1); Tri(b1, bot, b0);
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(_v);
                mesh.SetUVs(0, _uv);
                var tris = new int[_v.Count];
                for (int i = 0; i < tris.Length; i++) tris[i] = i;
                mesh.triangles = tris;
                mesh.RecalculateNormals();
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        void Container(Transform root, Vector3 pos, Material mat,
                       float yaw)
        {
            var holder = new GameObject("KontainerBerusuk");
            holder.transform.SetParent(root, false);
            holder.transform.position = pos;
            holder.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Part(holder.transform, _box, "BadanKontainer",
                Vector3.zero, new Vector3(11f, 3.1f, 5.2f), mat);
            var rib = ColorMat("Mat_RusukKontainer",
                new Color(0.25f, 0.27f, 0.30f), 0.4f, 0.5f);
            for (int i = -4; i <= 4; i++)
                Part(holder.transform, _box, "RusukAtas",
                    new Vector3(i * 1.22f, 1.58f, 0f),
                    new Vector3(0.24f, 0.10f, 5.25f), rib);
            for (int i = -4; i <= 4; i++)
            {
                Part(holder.transform, _box, "Rusuk",
                    new Vector3(i * 1.22f, 0f, 2.64f),
                    new Vector3(0.22f, 3.15f, 0.10f), rib);
                Part(holder.transform, _box, "Rusuk",
                    new Vector3(i * 1.22f, 0f, -2.64f),
                    new Vector3(0.22f, 3.15f, 0.10f), rib);
            }
        }

        void TrussCrane(Transform root, Vector3 basePos)
        {
            var steel = TintClone("Mat_Metal", "Mat_BajaCrane",
                new Color(0.74f, 0.56f, 0.36f));
            steel.SetFloat("_Metallic", 0.65f);
            steel.SetFloat("_Smoothness", 0.45f);
            var dark = ColorMat("Mat_BajaGelap",
                new Color(0.22f, 0.24f, 0.27f), 0.45f, 0.7f);
            var glass = Mat("Mat_Kaca") ??
                ColorMat("Mat_KacaCrane", new Color(0.2f, 0.45f, 0.55f),
                    0.85f, 0.2f);
            var crane = new GameObject("CraneTrussBioma");
            crane.transform.SetParent(root, false);
            crane.transform.position = basePos;
            Transform t = crane.transform;
            // 4 kaki rangka + palang silang diagonal.
            foreach (Vector2 c in new[]
            {
                new Vector2(-6f, -7f), new Vector2(6f, -7f),
                new Vector2(-6f, 7f), new Vector2(6f, 7f),
            })
                Part(t, _box, "KakiTruss",
                    new Vector3(c.x, 11f, c.y),
                    new Vector3(0.85f, 22f, 0.85f), steel);
            for (int lvl = 0; lvl < 3; lvl++)
            {
                float y = 4f + lvl * 7f;
                Beam(t, new Vector3(-6f, y, -7f),
                    new Vector3(6f, y + 6.4f, -7f), 0.34f, dark);
                Beam(t, new Vector3(6f, y, -7f),
                    new Vector3(-6f, y + 6.4f, -7f), 0.34f, dark);
                Beam(t, new Vector3(-6f, y, 7f),
                    new Vector3(6f, y + 6.4f, 7f), 0.34f, dark);
                Beam(t, new Vector3(6f, y, 7f),
                    new Vector3(-6f, y + 6.4f, 7f), 0.34f, dark);
                Beam(t, new Vector3(-6f, y, -7f),
                    new Vector3(-6f, y + 6.4f, 7f), 0.34f, dark);
                Beam(t, new Vector3(6f, y, 7f),
                    new Vector3(6f, y + 6.4f, -7f), 0.34f, dark);
            }
            // Boom truss menjorok ke laut (barat) + penyeimbang.
            Beam(t, new Vector3(10f, 23.2f, -2.2f),
                new Vector3(-34f, 23.2f, -2.2f), 0.55f, steel);
            Beam(t, new Vector3(10f, 23.2f, 2.2f),
                new Vector3(-34f, 23.2f, 2.2f), 0.55f, steel);
            Beam(t, new Vector3(10f, 26.2f, 0f),
                new Vector3(-34f, 24.6f, 0f), 0.45f, steel);
            for (float x = -30f; x <= 8f; x += 6.3f)
            {
                Beam(t, new Vector3(x, 23.2f, -2.2f),
                    new Vector3(x + 3.1f, 25.4f, 0f), 0.26f, dark);
                Beam(t, new Vector3(x, 23.2f, 2.2f),
                    new Vector3(x + 3.1f, 25.4f, 0f), 0.26f, dark);
            }
            Part(t, _box, "MenaraCrane", new Vector3(2f, 25.6f, 0f),
                new Vector3(3.2f, 5.2f, 3.2f), steel);
            Beam(t, new Vector3(2f, 28.2f, 0f),
                new Vector3(-33f, 24.8f, 0f), 0.16f, dark);
            Beam(t, new Vector3(2f, 28.2f, 0f),
                new Vector3(11f, 23.4f, 0f), 0.16f, dark);
            // Kabin operator kaca + troli + kabel + kait + kontainer.
            Part(t, _box, "KabinCraneTruss",
                new Vector3(-8f, 21.2f, 3.4f),
                new Vector3(3.6f, 3.0f, 3.2f), glass);
            Part(t, _box, "AtapKabin", new Vector3(-8f, 22.9f, 3.4f),
                new Vector3(4.0f, 0.35f, 3.6f), dark);
            Part(t, _box, "TroliCrane", new Vector3(-26f, 22.6f, 0f),
                new Vector3(3.4f, 1.1f, 4.6f), dark);
            foreach (float dz in new[] { -1.6f, 1.6f })
                Part(t, _cyl, "KabelCraneTruss",
                    new Vector3(-26f, 16.5f, dz),
                    new Vector3(0.14f, 11f, 0.14f), dark);
            Part(t, _box, "PenyebarKait", new Vector3(-26f, 11.2f, 0f),
                new Vector3(8.5f, 0.7f, 3.6f), dark);
            Container(t, new Vector3(-26f, 9.2f, 0f),
                Mat("Mat_KontainerMerah"), 0f);
            Part(t, _box, "Penyeimbang", new Vector3(11.5f, 20.5f, 0f),
                new Vector3(3.4f, 6.5f, 5.5f), dark);
        }

        void Beam(Transform parent, Vector3 a, Vector3 b, float thick,
                  Material mat)
        {
            Vector3 mid = (a + b) * 0.5f;
            Vector3 dir = b - a;
            var go = Part(parent, _box, "BalokTruss", mid,
                new Vector3(thick, thick, dir.magnitude), mat);
            go.transform.rotation =
                Quaternion.LookRotation(dir.normalized, Vector3.up);
        }

        void TidyExportBlocks()
        {
            foreach (var b in FindObjectsByType<BuildingBase>(
                         FindObjectsSortMode.None))
            {
                string n = (b.buildingName ?? "").ToLowerInvariant();
                if (!n.Contains("export")) continue;
                // Perkecil model kapal/kontainer balok besar agar
                // proporsional dengan footprint bangunan.
                foreach (Transform ch in b.transform)
                    if (ch.name.StartsWith("ModelHD_"))
                        ch.localScale *= 0.50f;
            }
        }

        // ------------------------------------------------ primitif bersama
        void BuildSharedMeshes()
        {
            _box = PrimitiveMesh(PrimitiveType.Cube);
            _cyl = PrimitiveMesh(PrimitiveType.Cylinder);
            _ball = LowPolyBall();
            _cone = ConeMesh();
        }

        static Mesh PrimitiveMesh(PrimitiveType type)
        {
            var go = GameObject.CreatePrimitive(type);
            var mesh = go.GetComponent<MeshFilter>().sharedMesh;
            Kill(go);
            return mesh;
        }

        static Mesh LowPolyBall()
        {
            const int seg = 9, rings = 6;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int rI = 0; rI <= rings; rI++)
            {
                float phi = rI / (float)rings * Mathf.PI;
                for (int s = 0; s <= seg; s++)
                {
                    float th = s / (float)seg * Mathf.PI * 2f;
                    verts.Add(new Vector3(
                        Mathf.Sin(phi) * Mathf.Cos(th) * 0.5f,
                        Mathf.Cos(phi) * 0.5f,
                        Mathf.Sin(phi) * Mathf.Sin(th) * 0.5f));
                }
            }
            for (int rI = 0; rI < rings; rI++)
                for (int s = 0; s < seg; s++)
                {
                    int a = rI * (seg + 1) + s, b = a + seg + 1;
                    tris.Add(a); tris.Add(b); tris.Add(a + 1);
                    tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
                }
            var mesh = new Mesh { name = "BolaLowPolyBioma" };
            mesh.SetVertices(verts);
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh ConeMesh()
        {
            const int seg = 9;
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int s = 0; s < seg; s++)
            {
                float a0 = s / (float)seg * Mathf.PI * 2f;
                float a1 = (s + 1) / (float)seg * Mathf.PI * 2f;
                int baseIdx = verts.Count;
                verts.Add(new Vector3(Mathf.Cos(a0) * 0.5f, -0.5f,
                                      Mathf.Sin(a0) * 0.5f));
                verts.Add(new Vector3(Mathf.Cos(a1) * 0.5f, -0.5f,
                                      Mathf.Sin(a1) * 0.5f));
                verts.Add(new Vector3(0f, 0.5f, 0f));
                tris.Add(baseIdx); tris.Add(baseIdx + 2);
                tris.Add(baseIdx + 1);
                int cap = verts.Count;
                verts.Add(new Vector3(Mathf.Cos(a0) * 0.5f, -0.5f,
                                      Mathf.Sin(a0) * 0.5f));
                verts.Add(new Vector3(Mathf.Cos(a1) * 0.5f, -0.5f,
                                      Mathf.Sin(a1) * 0.5f));
                verts.Add(new Vector3(0f, -0.5f, 0f));
                tris.Add(cap); tris.Add(cap + 1); tris.Add(cap + 2);
            }
            var mesh = new Mesh { name = "KerucutBioma" };
            mesh.SetVertices(verts);
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        GameObject Part(Transform parent, Mesh mesh, string name,
                        Vector3 pos, Vector3 scale, Material mat,
                        float yaw = 0f, float roll = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(0f, yaw, roll);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
            return go;
        }
    }
}
