using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 39: generator kode peta acak (Map Seed) &amp; kustomisasi
    /// skenario. Layar Custom Scenario (menu utama / panel SKENARIO)
    /// menerima seed alfanumerik + CleanCash awal + multiplier agresi
    /// polisi + jumlah kartel rival sebelum sesi dimulai.
    /// Seed yang sama selalu menghasilkan penempatan yang sama persis:
    /// 12 node sumber daya (Ladang Coca, Kebun Agave, Tambang Emas,
    /// Sumur Minyak) dan 6 situs kota netral tersebar deterministik
    /// di peta 800x800, lengkap dengan visual 3D + label.
    /// Efek nyata: CleanCash awal diterapkan saat game baru, agresi
    /// polisi mengalikan semua kenaikan Heat (EconomyAndHeatManager),
    /// jumlah rival menskalakan peluang serangan rival
    /// (RivalCartelManager), node dekat bangunan bisa dipanen jadi
    /// DirtyCash dan situs kota dekat bangunan bisa diajak dagang
    /// legal jadi CleanCash. Konfigurasi + statistik disimpan JSON.
    /// Menu New Game lama (Career/Hardcore/Sandbox) tidak diubah.
    /// </summary>
    public class CustomScenarioSystem : MonoBehaviour
    {
        public static CustomScenarioSystem Instance { get; private set; }

        public const string DefaultSeed = "MEXICO001";
        public const int DefaultStartingCleanCash = 5000;
        public const float DefaultPoliceAggression = 1f;
        public const int DefaultRivalCount = 3;
        public const int ResourceNodeCount = 12;
        public const int TownSiteCount = 6;
        public const float HarvestRange = 75f;
        public const float HarvestCooldownSeconds = 60f;

        public string Seed { get; private set; } = DefaultSeed;
        public int StartingCleanCash { get; private set; } =
            DefaultStartingCleanCash;
        public float PoliceAggression { get; private set; } =
            DefaultPoliceAggression;
        public int RivalCount { get; private set; } = DefaultRivalCount;
        public bool IsCustom { get; private set; }
        public string LastMessage { get; private set; } = "";
        public int Harvests { get; private set; }
        public int Trades { get; private set; }
        public int TotalHarvestDirty { get; private set; }
        public int TotalTradeClean { get; private set; }

        public event Action OnScenarioChanged;

        public class SeedNode
        {
            public string kind;       // jenis resource / nama kota
            public bool isTown;
            public Vector3 position;
            public int richness;      // 1..3 (kota: ukuran dagang)
            public float cooldownLeft;
            public GameObject root;
            public Transform spinner;
        }

        readonly List<SeedNode> _nodes = new List<SeedNode>();
        public IReadOnlyList<SeedNode> Nodes => _nodes;
        public int ResourceCount =>
            _nodes.FindAll(n => !n.isTown).Count;
        public int TownCount => _nodes.FindAll(n => n.isTown).Count;

        static readonly string[] ResourceKinds =
        {
            "Ladang Coca", "Kebun Agave", "Tambang Emas",
            "Sumur Minyak",
        };
        static readonly Color[] ResourceColors =
        {
            new Color(0.25f, 0.85f, 0.35f), // coca hijau
            new Color(0.35f, 0.80f, 0.75f), // agave teal
            new Color(1.00f, 0.78f, 0.15f), // emas
            new Color(0.85f, 0.62f, 0.25f), // minyak amber emas (bukan ungu polos)
        };
        static readonly string[] TownNames =
        {
            "Pueblo Sol", "Villa Rio", "San Cactus", "Puerto Polvo",
            "Aldea Luna", "Valle Oro",
        };

        bool _initialized;
        float _animTime;

        void Awake() => Init();

        /// <summary>Inisialisasi (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            Instance = this;
            if (_initialized) return;
            _initialized = true;
            // Di editor (setup) node tidak dibake ke scene; perekam
            // & game memanggil Apply/Reset/Restore secara eksplisit.
            if (Application.isPlaying) GenerateMap(Seed);
        }

        // ------------------------------------------------------ seed
        /// <summary>
        /// Bersihkan seed: hanya huruf/angka, huruf besar, maks 16
        /// karakter; kosong = seed bawaan.
        /// </summary>
        public static string SanitizeSeed(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return DefaultSeed;
            var chars = new List<char>();
            foreach (char c in raw.ToUpperInvariant())
            {
                if ((c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))
                    chars.Add(c);
                if (chars.Count >= 16) break;
            }
            return chars.Count == 0 ? DefaultSeed
                                    : new string(chars.ToArray());
        }

        /// <summary>Seed acak alfanumerik 8 karakter (tombol ACAK).</summary>
        public static string RandomSeed()
        {
            const string pool = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            var rng = new System.Random(
                Guid.NewGuid().GetHashCode() ^
                Environment.TickCount);
            var chars = new char[8];
            for (int i = 0; i < chars.Length; i++)
                chars[i] = pool[rng.Next(pool.Length)];
            return new string(chars);
        }

        static int HashSeed(string seed)
        {
            // FNV-1a 32-bit: deterministik antar sesi/perangkat.
            uint hash = 2166136261u;
            foreach (char c in seed)
            {
                hash ^= c;
                hash *= 16777619u;
            }
            return unchecked((int)hash);
        }

        // ------------------------------------------------------ terapkan
        /// <summary>
        /// Terapkan konfigurasi skenario: regenerasi penempatan
        /// resource/kota dari seed + simpan multiplier. Bila
        /// setStartingCash, CleanCash pemain diset ke nilai awal
        /// (jalur game baru dari menu; panel dalam game tidak
        /// mereset kas yang sedang berjalan).
        /// </summary>
        public void ApplyScenario(string seed, int startingCleanCash,
                                  float policeAggression,
                                  int rivalCount,
                                  bool setStartingCash)
        {
            Init();
            Seed = SanitizeSeed(seed);
            StartingCleanCash = Mathf.Clamp(startingCleanCash,
                                            500, 100000);
            PoliceAggression = Mathf.Clamp(policeAggression,
                                           0.5f, 3f);
            RivalCount = Mathf.Clamp(rivalCount, 0, 6);
            IsCustom = Seed != DefaultSeed ||
                       StartingCleanCash != DefaultStartingCleanCash ||
                       !Mathf.Approximately(PoliceAggression,
                                            DefaultPoliceAggression) ||
                       RivalCount != DefaultRivalCount;
            GenerateMap(Seed);
            if (setStartingCash)
            {
                var eco = EconomyAndHeatManager.Instance;
                if (eco != null)
                    eco.RestoreState(StartingCleanCash, 0, 0f);
            }
            LastMessage = "Skenario seed " + Seed + ": " +
                          ResourceCount + " node resource, " +
                          TownCount + " situs kota, CleanCash awal $" +
                          StartingCleanCash.ToString("N0") +
                          ", agresi polisi x" +
                          PoliceAggression.ToString("F1") +
                          ", " + RivalCount + " kartel rival.";
            Debug.Log("TAHAP39_SKENARIO " + LastMessage);
            OnScenarioChanged?.Invoke();
        }

        /// <summary>Game baru tanpa skenario kustom: bawaan.</summary>
        public void ResetScenario()
        {
            Harvests = 0;
            Trades = 0;
            TotalHarvestDirty = 0;
            TotalTradeClean = 0;
            ApplyScenario(DefaultSeed, DefaultStartingCleanCash,
                          DefaultPoliceAggression, DefaultRivalCount,
                          false);
        }

        /// <summary>Pulihkan konfigurasi + statistik dari save JSON.</summary>
        public void RestoreState(string seed, int startingCleanCash,
                                 float policeAggression, int rivalCount,
                                 int harvests, int trades,
                                 int totalHarvestDirty,
                                 int totalTradeClean)
        {
            Harvests = Mathf.Max(0, harvests);
            Trades = Mathf.Max(0, trades);
            TotalHarvestDirty = Mathf.Max(0, totalHarvestDirty);
            TotalTradeClean = Mathf.Max(0, totalTradeClean);
            // Seed sama = penempatan node/kota sama persis.
            ApplyScenario(string.IsNullOrEmpty(seed)
                              ? DefaultSeed : seed,
                          startingCleanCash <= 0
                              ? DefaultStartingCleanCash
                              : startingCleanCash,
                          policeAggression <= 0f
                              ? DefaultPoliceAggression
                              : policeAggression,
                          rivalCount, false);
        }

        // ------------------------------------------------------ generator
        void GenerateMap(string seed)
        {
            var old = GameObject.Find("Tahap39SeedNodes");
            if (old != null)
            {
                if (Application.isPlaying) Destroy(old);
                else DestroyImmediate(old);
            }
            _nodes.Clear();

            var rng = new System.Random(HashSeed(seed));
            var placed = new List<Vector3>();
            // Node/kota ditaruh di dalam zona region (tanah datar
            // y=0, dekat area bangun) agar tidak terkubur dune/
            // mesa di luar zona dan panen/dagang terjangkau.
            var territory = TerritoryManager.Instance;
            if (territory == null)
                territory =
                    FindFirstObjectByType<TerritoryManager>();
            Vector3 NextPosition()
            {
                for (int attempt = 0; attempt < 200; attempt++)
                {
                    Vector3 p;
                    if (territory != null &&
                        territory.regions != null &&
                        territory.regions.Length > 0)
                    {
                        var region = territory.regions[
                            rng.Next(territory.regions.Length)];
                        p = new Vector3(
                            region.center.x + rng.Next(
                                -(int)(region.half.x - 18f),
                                (int)(region.half.x - 18f) + 1),
                            0f,
                            region.center.y + rng.Next(
                                -(int)(region.half.y - 18f),
                                (int)(region.half.y - 18f) + 1));
                    }
                    else
                        p = new Vector3(rng.Next(-350, 351), 0f,
                                        rng.Next(-350, 351));
                    // Jauhi titik awal Valle Inicial & node lain.
                    if (Vector3.Distance(p,
                            new Vector3(-86f, 0f, 14f)) < 70f)
                        continue;
                    // Tolak lereng/gunung agar node tidak terkubur
                    // terrain; dudukkan node di tinggi tanah nyata.
                    float ground = GroundHeight(p);
                    if (ground > 3f || ground < -2f) continue;
                    p.y = 0f; // zona region datar mutlak
                    bool ok = true;
                    foreach (var q in placed)
                        if (Vector3.Distance(p, q) < 85f)
                        { ok = false; break; }
                    if (!ok) continue;
                    placed.Add(p);
                    return p;
                }
                var fallback = new Vector3(rng.Next(-450, 451), 0f,
                                           rng.Next(-450, 451));
                placed.Add(fallback);
                return fallback;
            }

            var root = new GameObject("Tahap39SeedNodes");
            for (int i = 0; i < ResourceNodeCount; i++)
            {
                int kind = rng.Next(ResourceKinds.Length);
                var node = new SeedNode
                {
                    kind = ResourceKinds[kind],
                    isTown = false,
                    position = NextPosition(),
                    richness = 1 + rng.Next(3),
                };
                BuildResourceVisual(root.transform, node,
                                    ResourceColors[kind]);
                _nodes.Add(node);
            }
            for (int i = 0; i < TownSiteCount; i++)
            {
                var node = new SeedNode
                {
                    kind = TownNames[i % TownNames.Length],
                    isTown = true,
                    position = NextPosition(),
                    richness = 1 + rng.Next(3),
                };
                BuildTownVisual(root.transform, node);
                _nodes.Add(node);
            }
        }

        /// <summary>
        /// Tinggi permukaan tertinggi di titik peta (raycast ke
        /// bawah): gunung/lereng terbaca tinggi walau ada bidang
        /// tanah datar di bawahnya. Tanpa collider = 0.
        /// </summary>
        static float GroundHeight(Vector3 p)
        {
            var hits = Physics.RaycastAll(
                p + Vector3.up * 300f, Vector3.down, 400f);
            float best = 0f;
            bool found = false;
            foreach (var hit in hits)
            {
                if (hit.collider == null) continue;
                if (!found || hit.point.y > best)
                {
                    best = hit.point.y;
                    found = true;
                }
            }
            return found ? best : 0f;
        }

        static Material Mat(Color color, float emission = 0f)
        {
            var shader = Shader.Find(
                             "Universal Render Pipeline/Lit") ??
                         Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = color;
            if (emission > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * emission);
            }
            return mat;
        }

        /// <summary>Material URP transparan halus (cincin sinyal).</summary>
        static Material MatTransparent(Color color, float alpha)
        {
            var shader = Shader.Find(
                             "Universal Render Pipeline/Lit") ??
                         Shader.Find("Standard");
            var mat = new Material(shader);
            var c = new Color(color.r, color.g, color.b, alpha);
            mat.color = c;
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", c);
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.renderQueue =
                (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return mat;
        }

        static GameObject Prim(Transform parent, PrimitiveType type,
                               string name, Vector3 pos, Vector3 scale,
                               Material mat, Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            return go;
        }

        static void Label(Transform parent, string text, Vector3 pos,
                          Color color)
        {
            var go = new GameObject("LabelSeed");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            // Menghadap kamera isometrik bawaan (yaw 0 dari selatan).
            go.transform.localRotation = Quaternion.Euler(38f, 0f, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = 0.22f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = color;
        }

        void BuildResourceVisual(Transform parent, SeedNode node,
                                 Color color)
        {
            var root = new GameObject("Node_" + node.kind);
            root.transform.SetParent(parent, false);
            root.transform.position = node.position;
            node.root = root;

            // Cincin sinyal transparan halus di tanah (bukan
            // lingkaran polos pekat — dulu ungu solid di atas
            // SUMUR MINYAK) + kristal/ikon sumber daya.
            Prim(root.transform, PrimitiveType.Cylinder, "Cincin",
                 new Vector3(0f, 0.15f, 0f), new Vector3(16f, 0.3f, 16f),
                 MatTransparent(color, 0.16f));
            Prim(root.transform, PrimitiveType.Cylinder, "CincinInti",
                 new Vector3(0f, 0.22f, 0f), new Vector3(9f, 0.3f, 9f),
                 MatTransparent(color, 0.10f));
            Prim(root.transform, PrimitiveType.Cylinder, "TanahNode",
                 new Vector3(0f, 0.32f, 0f), new Vector3(12f, 0.3f, 12f),
                 Mat(new Color(0.36f, 0.27f, 0.16f)));
            var spinner = new GameObject("KristalPutar");
            spinner.transform.SetParent(root.transform, false);
            spinner.transform.localPosition = new Vector3(0f, 4.6f, 0f);
            node.spinner = spinner.transform;
            float s = 2.2f + node.richness * 0.9f;
            Prim(spinner.transform, PrimitiveType.Cube, "Kristal",
                 Vector3.zero, new Vector3(s, s * 1.9f, s),
                 Mat(color, 0.9f), new Vector3(0f, 45f, 45f));
            if (node.kind == "Sumur Minyak")
            {
                // Ikon menara bor kecil rapi: 4 kaki baja gelap +
                // balok atas + tetes amber, menggantikan kristal
                // ungu polos.
                var steel = Mat(new Color(0.16f, 0.17f, 0.20f));
                for (int i = 0; i < 4; i++)
                {
                    float a = (45f + i * 90f) * Mathf.Deg2Rad;
                    Prim(root.transform, PrimitiveType.Cylinder,
                         "KakiBor",
                         new Vector3(Mathf.Sin(a) * 2.2f, 3.4f,
                                     Mathf.Cos(a) * 2.2f),
                         new Vector3(0.45f, 6.8f, 0.45f), steel,
                         new Vector3(Mathf.Cos(a) * 14f, 0f,
                                     -Mathf.Sin(a) * 14f));
                }
                Prim(root.transform, PrimitiveType.Cube, "BalokBor",
                     new Vector3(0f, 7.1f, 0f),
                     new Vector3(4.6f, 0.7f, 0.9f), steel);
                Prim(root.transform, PrimitiveType.Sphere, "TetesMinyak",
                     new Vector3(0f, 5.6f, 0f),
                     new Vector3(1.5f, 2.1f, 1.5f),
                     Mat(new Color(0.85f, 0.62f, 0.25f), 0.7f));
            }
            for (int i = 0; i < 3; i++)
            {
                float a = i * 120f * Mathf.Deg2Rad;
                Prim(root.transform, PrimitiveType.Sphere, "Bongkahan",
                     new Vector3(Mathf.Sin(a) * 4.4f, 0.9f,
                                 Mathf.Cos(a) * 4.4f),
                     Vector3.one * (1.4f + node.richness * 0.35f),
                     Mat(color, 0.35f));
            }
            Label(root.transform,
                  node.kind.ToUpperInvariant() + " x" + node.richness,
                  new Vector3(0f, 10.5f, 0f),
                  new Color(0.16f, 0.10f, 0.04f));
        }

        void BuildTownVisual(Transform parent, SeedNode node)
        {
            var root = new GameObject("Kota_" + node.kind);
            root.transform.SetParent(parent, false);
            root.transform.position = node.position;
            node.root = root;

            var ring = new Color(1f, 0.62f, 0.25f);
            Prim(root.transform, PrimitiveType.Cylinder, "CincinKota",
                 new Vector3(0f, 0.15f, 0f), new Vector3(20f, 0.3f, 20f),
                 Mat(ring, 0.5f));
            Prim(root.transform, PrimitiveType.Cylinder, "PlazaKota",
                 new Vector3(0f, 0.32f, 0f), new Vector3(16f, 0.3f, 16f),
                 Mat(new Color(0.62f, 0.52f, 0.38f)));
            var wall = Mat(new Color(0.92f, 0.82f, 0.64f));
            var roof = Mat(new Color(0.72f, 0.30f, 0.16f));
            // Gugus rumah kecil + menara gereja kota netral.
            var offsets = new[]
            {
                new Vector3(-4.5f, 0f, -3f), new Vector3(4.2f, 0f, -3.6f),
                new Vector3(-4f, 0f, 3.8f), new Vector3(4.6f, 0f, 3.4f),
            };
            foreach (var o in offsets)
            {
                Prim(root.transform, PrimitiveType.Cube, "RumahKota",
                     o + new Vector3(0f, 1.5f, 0f),
                     new Vector3(3.6f, 3f, 3.2f), wall);
                Prim(root.transform, PrimitiveType.Cube, "AtapKota",
                     o + new Vector3(0f, 3.35f, 0f),
                     new Vector3(4.1f, 0.7f, 3.7f), roof);
            }
            Prim(root.transform, PrimitiveType.Cube, "MenaraKota",
                 new Vector3(0f, 4f, 0f), new Vector3(2.4f, 8f, 2.4f),
                 wall);
            Prim(root.transform, PrimitiveType.Cube, "PuncakMenara",
                 new Vector3(0f, 8.6f, 0f), new Vector3(3f, 1.4f, 3f),
                 roof, new Vector3(0f, 45f, 0f));
            Label(root.transform,
                  node.kind.ToUpperInvariant() + " x" + node.richness,
                  new Vector3(0f, 12f, 0f),
                  new Color(0.45f, 0.18f, 0.04f));
        }

        // ------------------------------------------------------ panen/dagang
        SeedNode BestReachable(bool town)
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return null;
            SeedNode best = null;
            float bestDist = float.MaxValue;
            foreach (var node in _nodes)
            {
                if (node.isTown != town || node.cooldownLeft > 0f)
                    continue;
                foreach (var b in eco.Buildings)
                {
                    if (b == null || !b.IsPlaced) continue;
                    float d = Vector3.Distance(
                        b.transform.position, node.position);
                    if (d <= HarvestRange && d < bestDist)
                    { best = node; bestDist = d; }
                }
            }
            return best;
        }

        /// <summary>Node resource siap panen dekat bangunan pemain.</summary>
        public SeedNode ReadyResourceNode() => BestReachable(false);
        /// <summary>Situs kota siap dagang dekat bangunan pemain.</summary>
        public SeedNode ReadyTownSite() => BestReachable(true);

        /// <summary>
        /// Panen node resource terdekat bangunan: DirtyCash
        /// 300 x kekayaan, Heat +1 (dikalikan agresi polisi),
        /// cooldown node 60 detik.
        /// </summary>
        public bool PressHarvest()
        {
            var node = ReadyResourceNode();
            var eco = EconomyAndHeatManager.Instance;
            if (node == null || eco == null)
            {
                LastMessage = "Tidak ada node resource siap panen " +
                              "dalam " + HarvestRange.ToString("F0") +
                              " unit dari bangunanmu.";
                OnScenarioChanged?.Invoke();
                return false;
            }
            int gain = 300 * node.richness;
            eco.AddDirtyCash(gain);
            eco.AddHeat(1f);
            node.cooldownLeft = HarvestCooldownSeconds;
            Harvests++;
            TotalHarvestDirty += gain;
            LastMessage = "Panen " + node.kind + " x" + node.richness +
                          ": +$" + gain.ToString("N0") +
                          " DirtyCash, Heat naik (agresi polisi x" +
                          PoliceAggression.ToString("F1") + ").";
            Debug.Log("TAHAP39_PANEN " + LastMessage);
            OnScenarioChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Dagang legal dengan situs kota terdekat bangunan:
        /// CleanCash 200 x ukuran kota, tanpa Heat, cooldown 60 dtk.
        /// </summary>
        public bool PressTrade()
        {
            var node = ReadyTownSite();
            var eco = EconomyAndHeatManager.Instance;
            if (node == null || eco == null)
            {
                LastMessage = "Tidak ada situs kota siap dagang " +
                              "dalam " + HarvestRange.ToString("F0") +
                              " unit dari bangunanmu.";
                OnScenarioChanged?.Invoke();
                return false;
            }
            int gain = 200 * node.richness;
            eco.AddCleanCash(gain);
            node.cooldownLeft = HarvestCooldownSeconds;
            Trades++;
            TotalTradeClean += gain;
            LastMessage = "Dagang legal " + node.kind + " x" +
                          node.richness + ": +$" +
                          gain.ToString("N0") +
                          " CleanCash, tanpa Heat.";
            Debug.Log("TAHAP39_DAGANG " + LastMessage);
            OnScenarioChanged?.Invoke();
            return true;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>
        /// Animasi kristal node + cooldown (perekam manual).
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (!_initialized) Init();
            _animTime += deltaTime;
            foreach (var node in _nodes)
            {
                if (node.cooldownLeft > 0f)
                    node.cooldownLeft =
                        Mathf.Max(0f, node.cooldownLeft - deltaTime);
                if (node.spinner != null)
                {
                    node.spinner.Rotate(0f, 55f * deltaTime, 0f,
                                        Space.Self);
                    var p = node.spinner.localPosition;
                    p.y = 4.6f + Mathf.Sin(_animTime * 2f +
                        node.position.x * 0.05f) * 0.45f;
                    node.spinner.localPosition = p;
                }
            }
        }
    }
}
