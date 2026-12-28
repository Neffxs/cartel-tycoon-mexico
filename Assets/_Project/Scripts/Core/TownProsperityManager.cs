using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameTycoon.Core
{
    /// <summary>Barang legal yang dipasok ke kota netral (Tahap 29).</summary>
    public enum LegalGood
    {
        Coffee = 0,   // Kopi
        Avocados = 1, // Alpukat
        Fuel = 2,     // Bahan Bakar
    }

    /// <summary>Data save satu kota netral (JSON SaveLoadManager).</summary>
    [Serializable]
    public class TownData
    {
        public string regionName;
        public float prosperity;
        public float opinion;
        public int demandedGood;
        public int deliveries;
        public float peaceSeconds;
    }

    /// <summary>
    /// Tahap 29: Kemakmuran Kota Netral &amp; Opini Penduduk Lokal.
    /// Kota netral yang sudah ada di peta (Frontera Oeste, Mesa
    /// Alta, Llanos del Centro, Bahia del Sur) tidak diubah
    /// bangunannya; sistem ini menambahkan overlay pasar + label di
    /// plaza kota yang sama. Setiap kota punya Kemakmuran dan
    /// Opini Penduduk 0-100%.
    ///
    /// Memasok barang legal (Kopi/Alpukat/Bahan Bakar) dengan
    /// CleanCash menaikkan keduanya; bonus x1,5 bila barang sesuai
    /// permintaan kota saat itu (permintaan bergilir tiap pasokan).
    /// Kota yang damai (tanpa baku tembak di batas kota) perlahan
    /// naik opini/kemakmurannya; baku tembak regu perang markas
    /// (DiplomacyTurfWarSystem) atau raid di dekat kota
    /// menjatuhkannya lewat <see cref="ReportGunfight"/>.
    ///
    /// Efek nyata: (1) kemakmuran kota terbuka terbaik menaikkan
    /// cap pencucian uang LaunderingBuilding per siklus
    /// (<see cref="LaunderCapMultiplier"/>: 1,0/1,15/1,35/1,6);
    /// (2) opini penduduk tinggi menekan laporan warga ke polisi
    /// (<see cref="CivilianTipChance"/>): berkala warga bisa
    /// melaporkan operasi (+heat) dengan peluang yang turun
    /// seiring opini. Keadaan kota + statistik disimpan
    /// SaveLoadManager ke save JSON.
    /// </summary>
    public class TownProsperityManager : MonoBehaviour
    {
        public static TownProsperityManager Instance { get; private set; }

        public const float StartProsperity = 30f;
        public const float StartOpinion = 40f;
        public const float DemandBonus = 1.5f;
        public const float TownRadius = 55f;
        public const float PeaceInterval = 30f;
        public const float TipInterval = 45f;
        public const float TipHeat = 6f;

        // Region berlandmark NeutralTown di peta 800x800.
        static readonly string[] TownRegions =
        {
            "Frontera Oeste", "Mesa Alta",
            "Llanos del Centro", "Bahia del Sur",
        };

        public class Town
        {
            public int regionIndex;
            public string regionName;
            public Vector3 position;
            public float prosperity = StartProsperity;
            public float opinion = StartOpinion;
            public LegalGood demandedGood;
            public int deliveries;
            public float peaceSeconds;
            public GameObject overlayRoot;
            public readonly List<GameObject> stalls =
                new List<GameObject>();
            public Renderer bannerRenderer;
            public Renderer crateRenderer;
            public TextMesh label;

            public bool RegionUnlocked =>
                TerritoryManager.Instance != null &&
                TerritoryManager.Instance.IsRegionUnlocked(regionIndex);
            public string DemandText => GoodName(demandedGood);
            public string TierText =>
                prosperity >= 80f ? "Makmur Raya" :
                prosperity >= 60f ? "Makmur" :
                prosperity >= 40f ? "Berkembang" : "Sepi";
        }

        readonly List<Town> _towns = new List<Town>();
        bool _initialized;
        bool _raidHooked;
        float _tipTimer = TipInterval;

        public IReadOnlyList<Town> Towns => _towns;
        public int TotalSupplies { get; private set; }
        public int TotalSupplySpent { get; private set; }
        public int TipsFired { get; private set; }
        public int TipsSuppressed { get; private set; }
        public int GunfightsInTowns { get; private set; }
        public string LastMessage { get; private set; } =
            "Pasok kota netral dengan barang legal.";

        public event Action OnTownChanged;

        public static string GoodName(LegalGood good) => good switch
        {
            LegalGood.Coffee => "Kopi",
            LegalGood.Avocados => "Alpukat",
            _ => "Bahan Bakar",
        };

        public static int GoodCost(LegalGood good) => good switch
        {
            LegalGood.Coffee => 500,
            LegalGood.Avocados => 750,
            _ => 1000,
        };

        static float GoodProsperity(LegalGood good) => good switch
        {
            LegalGood.Coffee => 6f,
            LegalGood.Avocados => 8f,
            _ => 10f,
        };

        static float GoodOpinion(LegalGood good) => good switch
        {
            LegalGood.Coffee => 5f,
            LegalGood.Avocados => 7f,
            _ => 6f,
        };

        /// <summary>Kemakmuran tertinggi kota di region terbuka.</summary>
        public float BestProsperityUnlocked
        {
            get
            {
                float best = 0f;
                foreach (var t in _towns)
                    if (t.RegionUnlocked)
                        best = Mathf.Max(best, t.prosperity);
                return best;
            }
        }

        /// <summary>Opini rata-rata kota di region terbuka.</summary>
        public float AverageOpinionUnlocked
        {
            get
            {
                float sum = 0f;
                int n = 0;
                foreach (var t in _towns)
                    if (t.RegionUnlocked) { sum += t.opinion; n++; }
                return n > 0 ? sum / n : StartOpinion;
            }
        }

        /// <summary>
        /// Cap pencucian uang per siklus (pengali EffectiveAmount
        /// LaunderingBuilding) dari kemakmuran kota terbaik.
        /// </summary>
        public float LaunderCapMultiplier =>
            BestProsperityUnlocked >= 80f ? 1.6f :
            BestProsperityUnlocked >= 60f ? 1.35f :
            BestProsperityUnlocked >= 40f ? 1.15f : 1f;

        /// <summary>
        /// Peluang warga melapor ke polisi tiap pemeriksaan:
        /// opini 40% -> 43%, opini 67% -> 21%, opini 90% -> 3%.
        /// </summary>
        public float CivilianTipChance => Mathf.Clamp01(
            0.75f - AverageOpinionUnlocked * 0.008f);

        void Awake() => Init();

        /// <summary>Inisialisasi (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            if (_initialized) { Instance = this; HookRaid(); return; }
            _initialized = true;
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildTowns();
            HookRaid();
        }

        void HookRaid()
        {
            if (_raidHooked) return;
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return;
            eco.OnPoliceRaid += OnRaid;
            _raidHooked = true;
        }

        void OnRaid(Building.BuildingBase target)
        {
            if (target != null)
                ReportDisturbance(target.transform.position, true);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
            var eco = EconomyAndHeatManager.Instance;
            if (_raidHooked && eco != null) eco.OnPoliceRaid -= OnRaid;
        }

        void BuildTowns()
        {
            var territory = TerritoryManager.Instance;
            if (territory == null)
                territory = FindFirstObjectByType<TerritoryManager>();
            if (territory != null) territory.Init();
            // Overlay hasil setup ikut tersimpan di scene;
            // bersihkan agar tidak dobel saat Init membangun ulang.
            for (int i = transform.childCount - 1; i >= 0; i--)
                DestroyObj(transform.GetChild(i).gameObject);
            _towns.Clear();
            if (territory == null || territory.regions == null) return;
            int order = 0;
            for (int i = 0; i < territory.regions.Length; i++)
            {
                var region = territory.regions[i];
                if (Array.IndexOf(TownRegions, region.regionName) < 0)
                    continue;
                // Posisi sama dengan BuildNeutralTown peta 800:
                // sudut zona agar lahan bangun pemain tetap luas.
                var pos = new Vector3(
                    region.center.x +
                        (region.center.x < 0 ? 1f : -1f) *
                        (region.half.x - 42f),
                    0f,
                    region.center.y +
                        (region.center.y < 0 ? 1f : -1f) *
                        (region.half.y - 40f));
                var town = new Town
                {
                    regionIndex = i,
                    regionName = region.regionName,
                    position = pos,
                    demandedGood = (LegalGood)(order % 3),
                };
                // Llanos (kota pertama yang bisa dibuka pemain)
                // mulai meminta Kopi.
                if (region.regionName == "Llanos del Centro")
                    town.demandedGood = LegalGood.Coffee;
                BuildOverlay(town);
                _towns.Add(town);
                order++;
            }
            RefreshAllVisuals();
        }

        /// <summary>Kembalikan ke keadaan awal (perekam preview).</summary>
        public void ResetTowns()
        {
            Init();
            TotalSupplies = 0;
            TotalSupplySpent = 0;
            TipsFired = 0;
            TipsSuppressed = 0;
            GunfightsInTowns = 0;
            _tipTimer = TipInterval;
            LastMessage = "Pasok kota netral dengan barang legal.";
            for (int i = 0; i < _towns.Count; i++)
            {
                var t = _towns[i];
                t.prosperity = StartProsperity;
                t.opinion = StartOpinion;
                t.deliveries = 0;
                t.peaceSeconds = 0f;
                t.demandedGood = t.regionName == "Llanos del Centro"
                    ? LegalGood.Coffee : (LegalGood)(i % 3);
            }
            RefreshAllVisuals();
            OnTownChanged?.Invoke();
        }

        public Town TownOfRegion(int regionIndex)
        {
            foreach (var t in _towns)
                if (t.regionIndex == regionIndex) return t;
            return null;
        }

        public Town TownNamed(string regionName)
        {
            foreach (var t in _towns)
                if (t.regionName == regionName) return t;
            return null;
        }

        // ------------------------------------------------------- pasokan
        /// <summary>
        /// Pasok kota dengan barang legal memakai CleanCash.
        /// Bonus x1,5 bila sesuai permintaan; permintaan bergilir.
        /// </summary>
        public bool TrySupply(Town town, LegalGood good)
        {
            Init();
            if (town == null) return false;
            if (!town.RegionUnlocked)
            {
                LastMessage = town.regionName +
                              " masih terkunci — buka wilayahnya dulu.";
                OnTownChanged?.Invoke();
                return false;
            }
            var eco = EconomyAndHeatManager.Instance;
            int cost = GoodCost(good);
            if (eco == null ||
                !eco.TrySpendCleanCash(cost, LedgerCategory.OtherExpenses))
            {
                LastMessage = "CleanCash kurang untuk pasokan " +
                              GoodName(good) + " $" +
                              cost.ToString("N0") + ".";
                OnTownChanged?.Invoke();
                return false;
            }
            bool demanded = good == town.demandedGood;
            float mult = demanded ? DemandBonus : 1f;
            town.prosperity = Mathf.Clamp(town.prosperity +
                GoodProsperity(good) * mult, 0f, 100f);
            town.opinion = Mathf.Clamp(town.opinion +
                GoodOpinion(good) * mult, 0f, 100f);
            town.deliveries++;
            TotalSupplies++;
            TotalSupplySpent += cost;
            town.demandedGood =
                (LegalGood)(((int)good + 1) % 3);
            LastMessage = "Pasokan " + GoodName(good) + " tiba di " +
                          town.regionName +
                          (demanded ? " (sesuai permintaan!)" : "") +
                          " — kemakmuran " +
                          town.prosperity.ToString("F0") +
                          "%, opini " + town.opinion.ToString("F0") +
                          "%. Berikutnya kota butuh " +
                          town.DemandText + ".";
            Debug.Log("TAHAP29_PASOK kota=" + town.regionName +
                      " barang=" + GoodName(good) +
                      " diminta=" + demanded +
                      " biaya=" + cost +
                      " kemakmuran=" + town.prosperity.ToString("F1") +
                      " opini=" + town.opinion.ToString("F1") +
                      " capCuci=x" +
                      LaunderCapMultiplier.ToString("F2") +
                      " peluangLapor=" +
                      (CivilianTipChance * 100f).ToString("F0") + "%");
            RefreshVisual(town);
            OnTownChanged?.Invoke();
            return true;
        }

        // ------------------------------------------- damai & baku tembak
        /// <summary>
        /// Baku tembak di titik ini (regu perang markas Tahap 25):
        /// kota dalam batasnya kehilangan opini &amp; kemakmuran.
        /// </summary>
        public void ReportGunfight(Vector3 pos) =>
            ReportDisturbance(pos, false);

        void ReportDisturbance(Vector3 pos, bool isRaid)
        {
            Init();
            foreach (var t in _towns)
            {
                if (Vector3.Distance(pos, t.position) > TownRadius)
                    continue;
                t.opinion = Mathf.Clamp(t.opinion -
                    (isRaid ? 8f : 15f), 0f, 100f);
                t.prosperity = Mathf.Clamp(t.prosperity -
                    (isRaid ? 4f : 8f), 0f, 100f);
                t.peaceSeconds = 0f;
                if (!isRaid) GunfightsInTowns++;
                LastMessage = (isRaid
                        ? "Raid polisi di dekat "
                        : "Baku tembak di batas kota ") +
                    t.regionName + "! Opini penduduk jatuh ke " +
                    t.opinion.ToString("F0") + "%.";
                Debug.Log("TAHAP29_GANGGUAN kota=" + t.regionName +
                          " raid=" + isRaid +
                          " opini=" + t.opinion.ToString("F1") +
                          " kemakmuran=" +
                          t.prosperity.ToString("F1"));
                RefreshVisual(t);
                OnTownChanged?.Invoke();
            }
        }

        /// <summary>
        /// Pemeriksaan laporan warga: roll01 &lt; peluang = warga
        /// melapor (+heat). Di game roll dari Random tiap
        /// TipInterval; perekam memakai roll tetap agar terukur.
        /// </summary>
        public bool TryCivilianTip(float roll01)
        {
            Init();
            _tipTimer = TipInterval;
            bool anyUnlocked = false;
            foreach (var t in _towns)
                if (t.RegionUnlocked) anyUnlocked = true;
            if (!anyUnlocked) return false;
            if (roll01 < CivilianTipChance)
            {
                TipsFired++;
                var eco = EconomyAndHeatManager.Instance;
                if (eco != null) eco.AddHeat(TipHeat);
                LastMessage = "Warga melapor ke polisi! Heat +" +
                              TipHeat.ToString("F0") +
                              " (opini rata-rata " +
                              AverageOpinionUnlocked.ToString("F0") +
                              "%).";
                Debug.Log("TAHAP29_LAPORAN_WARGA terjadi=true" +
                          " peluang=" +
                          (CivilianTipChance * 100f).ToString("F0") +
                          "% heat+" + TipHeat.ToString("F0"));
                OnTownChanged?.Invoke();
                return true;
            }
            TipsSuppressed++;
            LastMessage = "Warga memilih diam — opini " +
                          AverageOpinionUnlocked.ToString("F0") +
                          "% menekan laporan ke polisi (peluang " +
                          (CivilianTipChance * 100f).ToString("F0") +
                          "%).";
            Debug.Log("TAHAP29_LAPORAN_WARGA terjadi=false" +
                      " peluang=" +
                      (CivilianTipChance * 100f).ToString("F0") + "%");
            OnTownChanged?.Invoke();
            return false;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>
        /// Kedamaian kota + pemeriksaan laporan warga berkala.
        /// Di game dipanggil Update; perekam memanggil manual.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            Init();
            bool changed = false;
            foreach (var t in _towns)
            {
                if (!t.RegionUnlocked) continue;
                t.peaceSeconds += deltaTime;
                while (t.peaceSeconds >= PeaceInterval)
                {
                    t.peaceSeconds -= PeaceInterval;
                    t.opinion = Mathf.Clamp(t.opinion + 1.5f, 0f, 100f);
                    t.prosperity =
                        Mathf.Clamp(t.prosperity + 1f, 0f, 100f);
                    RefreshVisual(t);
                    changed = true;
                }
            }
            _tipTimer -= deltaTime;
            if (_tipTimer <= 0f)
            {
                _tipTimer = TipInterval;
                TryCivilianTip(UnityEngine.Random.value);
            }
            if (changed) OnTownChanged?.Invoke();
        }

        // ---------------------------------------------------------- save
        public List<TownData> ExportTowns()
        {
            var list = new List<TownData>();
            foreach (var t in _towns)
                list.Add(new TownData
                {
                    regionName = t.regionName,
                    prosperity = t.prosperity,
                    opinion = t.opinion,
                    demandedGood = (int)t.demandedGood,
                    deliveries = t.deliveries,
                    peaceSeconds = t.peaceSeconds,
                });
            return list;
        }

        public void RestoreState(List<TownData> data, int supplies,
                                 int spent, int tipsFired,
                                 int tipsSuppressed, int gunfights)
        {
            Init();
            TotalSupplies = Mathf.Max(0, supplies);
            TotalSupplySpent = Mathf.Max(0, spent);
            TipsFired = Mathf.Max(0, tipsFired);
            TipsSuppressed = Mathf.Max(0, tipsSuppressed);
            GunfightsInTowns = Mathf.Max(0, gunfights);
            if (data != null)
                foreach (var d in data)
                {
                    var t = TownNamed(d.regionName);
                    if (t == null) continue;
                    t.prosperity = Mathf.Clamp(d.prosperity, 0f, 100f);
                    t.opinion = Mathf.Clamp(d.opinion, 0f, 100f);
                    t.demandedGood =
                        (LegalGood)Mathf.Clamp(d.demandedGood, 0, 2);
                    t.deliveries = Mathf.Max(0, d.deliveries);
                    t.peaceSeconds = Mathf.Max(0f, d.peaceSeconds);
                }
            RefreshAllVisuals();
            OnTownChanged?.Invoke();
        }

        // ---------------------------------------------------------- visual
        void BuildOverlay(Town town)
        {
            var root = new GameObject("PasarKota_" + town.regionName);
            root.transform.SetParent(transform, false);
            root.transform.position = town.position;
            town.overlayRoot = root;
            var t = root.transform;

            var dark = Mat(new Color(0.16f, 0.18f, 0.22f));
            var wood = Mat(new Color(0.45f, 0.30f, 0.16f));
            // Spanduk pasar di mulut plaza (warna opini).
            foreach (float x in new[] { -11f, 11f })
                Prim(PrimitiveType.Cylinder, t, dark,
                     new Vector3(x, 5f, -24f),
                     new Vector3(0.4f, 10f, 0.4f));
            var banner = Prim(PrimitiveType.Cube, t, wood,
                              new Vector3(0f, 9.6f, -24f),
                              new Vector3(23f, 2.6f, 0.3f));
            banner.name = "SpandukPasarKota";
            town.bannerRenderer = banner.GetComponent<Renderer>();

            // Kios pasar: jumlah tampil naik per tier kemakmuran.
            var canopyColors = new[]
            {
                new Color(0.85f, 0.30f, 0.22f),
                new Color(0.95f, 0.65f, 0.18f),
                new Color(0.25f, 0.65f, 0.45f),
                new Color(0.30f, 0.50f, 0.90f),
            };
            for (int i = 0; i < 4; i++)
            {
                var stall = new GameObject("KiosPasar" + i);
                stall.transform.SetParent(t, false);
                stall.transform.localPosition =
                    new Vector3(-16.5f + i * 11f, 0f, -10f);
                var s = stall.transform;
                Prim(PrimitiveType.Cube, s, wood,
                     new Vector3(0f, 1.6f, 0f),
                     new Vector3(7f, 3.2f, 4.5f));
                Prim(PrimitiveType.Cube, s, Mat(canopyColors[i]),
                     new Vector3(0f, 4.6f, 0f),
                     new Vector3(8.4f, 0.5f, 6f),
                     new Vector3(10f, 0f, 0f));
                foreach (float x in new[] { -3.4f, 3.4f })
                    Prim(PrimitiveType.Cylinder, s, dark,
                         new Vector3(x, 2.2f, -2.4f),
                         new Vector3(0.28f, 4.4f, 0.28f));
                town.stalls.Add(stall);
            }
            // Peti barang legal terakhir di depan kios.
            var crate = Prim(PrimitiveType.Cube, t, wood,
                             new Vector3(0f, 1.4f, -4.5f),
                             new Vector3(5.5f, 2.8f, 3.5f));
            crate.name = "PetiBarangLegal";
            town.crateRenderer = crate.GetComponent<Renderer>();

            var labelGo = new GameObject("LabelKotaNetral");
            labelGo.transform.SetParent(t, false);
            labelGo.transform.localPosition = new Vector3(0f, 26f, -14f);
            var label = labelGo.AddComponent<TextMesh>();
            label.fontSize = 64;
            label.characterSize = 0.17f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontStyle = FontStyle.Bold;
            town.label = label;
        }

        void RefreshAllVisuals()
        {
            foreach (var t in _towns) RefreshVisual(t);
        }

        void RefreshVisual(Town town)
        {
            int stallCount = town.prosperity >= 80f ? 4 :
                             town.prosperity >= 60f ? 3 :
                             town.prosperity >= 40f ? 2 : 1;
            for (int i = 0; i < town.stalls.Count; i++)
                town.stalls[i].SetActive(i < stallCount);
            Color opinionColor = town.opinion >= 65f
                ? new Color(0.20f, 0.85f, 0.35f)
                : town.opinion >= 45f
                    ? new Color(0.98f, 0.85f, 0.20f)
                    : new Color(0.90f, 0.30f, 0.22f);
            if (town.bannerRenderer != null)
                town.bannerRenderer.sharedMaterial =
                    MatEmissive(opinionColor);
            if (town.crateRenderer != null)
                town.crateRenderer.sharedMaterial = Mat(
                    town.demandedGood == LegalGood.Coffee
                        ? new Color(0.42f, 0.26f, 0.14f)
                        : town.demandedGood == LegalGood.Avocados
                            ? new Color(0.35f, 0.65f, 0.25f)
                            : new Color(0.85f, 0.55f, 0.15f));
            if (town.label != null)
            {
                town.label.text =
                    "KOTA " + town.regionName.ToUpperInvariant() +
                    " (" + town.TierText + ")\nKemakmuran " +
                    town.prosperity.ToString("F0") + "%  Opini " +
                    town.opinion.ToString("F0") + "%  Butuh: " +
                    town.DemandText;
                town.label.color = opinionColor;
            }
        }

        static GameObject Prim(PrimitiveType type, Transform parent,
                               Material mat, Vector3 pos, Vector3 scale,
                               Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(euler);
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyObj(col);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static void DestroyObj(UnityEngine.Object obj)
        {
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        static readonly Dictionary<string, Material> _matCache =
            new Dictionary<string, Material>();

        static Material Mat(Color color) => CachedMat(color, false);
        static Material MatEmissive(Color color) => CachedMat(color, true);

        static Material CachedMat(Color color, bool emissive)
        {
            string key = color + "|" + emissive;
            if (_matCache.TryGetValue(key, out var m) && m != null)
                return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            if (emissive)
            {
                m.SetColor("_EmissionColor", color * 1.6f);
                m.EnableKeyword("_EMISSION");
            }
            _matCache[key] = m;
            return m;
        }
    }
}
