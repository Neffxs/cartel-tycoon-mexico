using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameTycoon.Core
{
    /// <summary>Sifat wali kota wilayah (Tahap 28).</summary>
    public enum MayorTrait
    {
        Corrupt,    // Korup: kandidat boneka mudah didanai
        Pragmatic,  // Pragmatis: seimbang
        Reformist,  // Reformis: sulit dibeli, dukungan naik lambat
    }

    /// <summary>Data save satu wali kota (JSON SaveLoadManager).</summary>
    [Serializable]
    public class MayorData
    {
        public string regionName;
        public string mayorName;
        public int trait;
        public bool allied;
        public float secondsUntilElection;
        public bool electionActive;
        public float electionSecondsLeft;
        public float support;
        public string candidateName;
        public int candidateTrait;
        public int fundedThisElection;
    }

    /// <summary>
    /// Tahap 28: Wali Kota Wilayah, Pemilu &amp; Dana Kampanye Politik.
    /// Logika suap lama (RivalCartelManager + pos pemeriksaan) tidak
    /// diubah. Setiap region TerritoryManager (10 region di peta
    /// 800x800; blueprint menyebut 8) punya Wali Kota dengan sifat
    /// unik Korup/Pragmatis/Reformis dan balai kota prosedural
    /// berbendera warna sifat (hijau bila sekutu) + label nama.
    ///
    /// Pemilu berkala: masa jabatan <see cref="TermSeconds"/> detik,
    /// lalu jendela pemilu <see cref="ElectionSeconds"/> detik.
    /// Selama pemilu di region yang sudah terbuka, pemain mendanai
    /// kandidat boneka dengan CleanCash (paket
    /// <see cref="FundPackageCost"/> / mega
    /// <see cref="FundMegaCost"/>); dukungan naik tergantung sifat
    /// petahana (Korup paling mudah, Reformis paling sulit).
    /// Dukungan &gt;= 50% saat pemilu ditutup = kandidat boneka
    /// menang dan menjadi Wali Kota SEKUTU; kalah = petahana baru
    /// non-sekutu dan sekutu lama (bila ada) lepas.
    ///
    /// Efek nyata sekutu: (1) raid polisi menghindari bangunan di
    /// region sekutu selama masih ada target lain
    /// (EconomyAndHeatManager, pola perlindungan Enforcer) sehingga
    /// frekuensi raid regional turun; (2) jumlah pos pemeriksaan
    /// jalan raya berkurang 1 per sekutu, maks
    /// <see cref="MaxCheckpointReduction"/>
    /// (PoliceCheckpointSystem.SyncToStars). Keadaan semua wali
    /// kota + statistik disimpan SaveLoadManager ke save JSON.
    /// </summary>
    public class RegionalMayorSystem : MonoBehaviour
    {
        public static RegionalMayorSystem Instance { get; private set; }

        public const float TermSeconds = 300f;
        public const float ElectionSeconds = 75f;
        public const int FundPackageCost = 1500;
        public const int FundMegaCost = 4000;
        public const float WinSupport = 50f;
        public const int MaxCheckpointReduction = 2;

        public class Mayor
        {
            public int regionIndex;
            public string regionName;
            public string mayorName;
            public MayorTrait trait;
            public bool allied;
            public float secondsUntilElection;
            public bool electionActive;
            public float electionSecondsLeft;
            public float support;
            public string candidateName = "";
            public MayorTrait candidateTrait;
            public int fundedThisElection;
            public GameObject hallRoot;
            public Renderer flagRenderer;
            public Renderer bannerRenderer;
            public TextMesh label;

            public string TraitText => TraitName(trait);
            public bool RegionUnlocked =>
                TerritoryManager.Instance != null &&
                TerritoryManager.Instance.IsRegionUnlocked(regionIndex);
            public string StatusText =>
                electionActive
                    ? "PEMILU! dukungan boneka " +
                      support.ToString("F0") + "% (" +
                      Mathf.CeilToInt(electionSecondsLeft) + " dtk)"
                    : allied
                        ? "SEKUTU — pemilu lagi " +
                          Mathf.CeilToInt(secondsUntilElection) + " dtk"
                        : "pemilu " +
                          Mathf.CeilToInt(secondsUntilElection) + " dtk";
        }

        // Nama fiktif wali kota/kandidat per urutan region.
        static readonly string[] MayorNames =
        {
            "Hector Villalobos", "Marisol Quintana", "Raul Cordero",
            "Elena Barragan", "Tomas Aguirre", "Lucia Ferrer",
            "Andres Solano", "Carmen Ibarra", "Jorge Mendieta",
            "Valeria Ocampo", "Ruben Castellanos", "Ines Zamudio",
            "Pablo Herrero", "Nuria Beltran", "Felix Aranda",
            "Silvia Montoro",
        };
        static readonly MayorTrait[] InitialTraits =
        {
            MayorTrait.Corrupt, MayorTrait.Reformist,
            MayorTrait.Pragmatic, MayorTrait.Pragmatic,
            MayorTrait.Corrupt, MayorTrait.Pragmatic,
            MayorTrait.Reformist, MayorTrait.Corrupt,
            MayorTrait.Pragmatic, MayorTrait.Reformist,
        };

        readonly List<Mayor> _mayors = new List<Mayor>();
        bool _initialized;
        int _nameCursor = 10;

        public IReadOnlyList<Mayor> Mayors => _mayors;
        public int ElectionsHeld { get; private set; }
        public int ElectionsWon { get; private set; }
        public int TotalCampaignSpent { get; private set; }
        public string LastMessage { get; private set; } =
            "Belum ada pemilu wilayah.";

        public int AlliedCount
        {
            get
            {
                int n = 0;
                foreach (var m in _mayors) if (m.allied) n++;
                return n;
            }
        }

        /// <summary>Pengurangan jumlah pos pemeriksaan dari sekutu.</summary>
        public int CheckpointReduction =>
            Mathf.Min(MaxCheckpointReduction, AlliedCount);

        public bool AnyElectionActive
        {
            get
            {
                foreach (var m in _mayors)
                    if (m.electionActive && m.RegionUnlocked) return true;
                return false;
            }
        }

        public event Action OnMayorChanged;

        public static string TraitName(MayorTrait trait) => trait switch
        {
            MayorTrait.Corrupt => "Korup",
            MayorTrait.Reformist => "Reformis",
            _ => "Pragmatis",
        };

        /// <summary>Dukungan awal kandidat boneka menurut sifat petahana.</summary>
        public static float BaseSupport(MayorTrait incumbent) =>
            incumbent switch
            {
                MayorTrait.Corrupt => 20f,
                MayorTrait.Reformist => 5f,
                _ => 12f,
            };

        /// <summary>Kenaikan dukungan per paket dana menurut sifat petahana.</summary>
        public static float SupportPerPackage(MayorTrait incumbent) =>
            incumbent switch
            {
                MayorTrait.Corrupt => 22f,
                MayorTrait.Reformist => 11f,
                _ => 17f,
            };

        void Awake() => Init();

        /// <summary>Inisialisasi (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            if (_initialized) { Instance = this; return; }
            _initialized = true;
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildMayors();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void BuildMayors()
        {
            var territory = TerritoryManager.Instance;
            if (territory == null)
                territory = FindFirstObjectByType<TerritoryManager>();
            if (territory != null) territory.Init();
            // Balai kota hasil setup ikut tersimpan di scene;
            // bersihkan agar tidak dobel saat Init membangun ulang.
            for (int i = transform.childCount - 1; i >= 0; i--)
                DestroyObj(transform.GetChild(i).gameObject);
            _mayors.Clear();
            if (territory == null || territory.regions == null) return;
            for (int i = 0; i < territory.regions.Length; i++)
            {
                var region = territory.regions[i];
                var mayor = new Mayor
                {
                    regionIndex = i,
                    regionName = region.regionName,
                    mayorName = MayorNames[i % MayorNames.Length],
                    trait = InitialTraits[i % InitialTraits.Length],
                    allied = false,
                    // Pemilu pertama bergiliran antar-region.
                    secondsUntilElection = 120f + i * 60f,
                };
                BuildHall(mayor, region);
                _mayors.Add(mayor);
            }
            RefreshAllVisuals();
        }

        /// <summary>Kembalikan ke keadaan awal (perekam preview).</summary>
        public void ResetMayors()
        {
            Init();
            ElectionsHeld = 0;
            ElectionsWon = 0;
            TotalCampaignSpent = 0;
            _nameCursor = 10;
            LastMessage = "Belum ada pemilu wilayah.";
            for (int i = 0; i < _mayors.Count; i++)
            {
                var m = _mayors[i];
                m.mayorName = MayorNames[i % MayorNames.Length];
                m.trait = InitialTraits[i % InitialTraits.Length];
                m.allied = false;
                m.electionActive = false;
                m.electionSecondsLeft = 0f;
                m.support = 0f;
                m.candidateName = "";
                m.fundedThisElection = 0;
                m.secondsUntilElection = 120f + i * 60f;
            }
            RefreshAllVisuals();
            SyncCheckpoints();
            OnMayorChanged?.Invoke();
        }

        public Mayor MayorOfRegion(int regionIndex) =>
            regionIndex >= 0 && regionIndex < _mayors.Count
                ? _mayors[regionIndex] : null;

        /// <summary>True bila titik berada di region berwali kota sekutu.</summary>
        public bool IsAlliedAt(Vector3 pos)
        {
            var territory = TerritoryManager.Instance;
            if (territory == null) return false;
            int idx = territory.RegionIndexAt(pos);
            var mayor = MayorOfRegion(idx);
            return mayor != null && mayor.allied;
        }

        // ---------------------------------------------------------- pemilu
        /// <summary>Mulai pemilu region sekarang (jadwal / perekam).</summary>
        public bool StartElection(int regionIndex)
        {
            Init();
            var m = MayorOfRegion(regionIndex);
            if (m == null || m.electionActive) return false;
            m.electionActive = true;
            m.electionSecondsLeft = ElectionSeconds;
            m.support = BaseSupport(m.trait);
            m.fundedThisElection = 0;
            m.candidateName = NextName();
            m.candidateTrait = (MayorTrait)(_nameCursor % 3);
            LastMessage = "PEMILU " + m.regionName + ": danai kandidat " +
                          m.candidateName + " (dukungan awal " +
                          m.support.ToString("F0") + "%, petahana " +
                          m.mayorName + " " + m.TraitText + ")!";
            Debug.Log("TAHAP28_PEMILU_MULAI region=" + m.regionName +
                      " petahana=" + m.mayorName + "/" + m.TraitText +
                      " kandidat=" + m.candidateName +
                      " dukunganAwal=" + m.support.ToString("F0"));
            RefreshVisual(m);
            OnMayorChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Danai kandidat boneka dengan CleanCash selama pemilu di
        /// region terbuka. amount = FundPackageCost/FundMegaCost.
        /// </summary>
        public bool TryFundCandidate(Mayor m, int amount)
        {
            Init();
            if (m == null) return false;
            if (!m.electionActive)
            {
                LastMessage = "Tidak ada pemilu berjalan di " +
                              m.regionName + ".";
                OnMayorChanged?.Invoke();
                return false;
            }
            if (!m.RegionUnlocked)
            {
                LastMessage = m.regionName +
                              " masih terkunci — buka wilayahnya dulu.";
                OnMayorChanged?.Invoke();
                return false;
            }
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null || amount <= 0) return false;
            if (!eco.TrySpendCleanCash(amount,
                                       LedgerCategory.OtherExpenses))
            {
                LastMessage = "CleanCash kurang untuk dana kampanye $" +
                              amount.ToString("N0") + ".";
                OnMayorChanged?.Invoke();
                return false;
            }
            float gain = SupportPerPackage(m.trait) *
                         (amount / (float)FundPackageCost);
            m.support = Mathf.Min(100f, m.support + gain);
            m.fundedThisElection += amount;
            TotalCampaignSpent += amount;
            LastMessage = "Dana kampanye $" + amount.ToString("N0") +
                          " untuk " + m.candidateName + " di " +
                          m.regionName + " — dukungan " +
                          m.support.ToString("F0") + "% (perlu " +
                          WinSupport.ToString("F0") + "%).";
            Debug.Log("TAHAP28_DANA region=" + m.regionName +
                      " jumlah=" + amount +
                      " dukungan=" + m.support.ToString("F1") +
                      " clean=" + eco.CleanCash);
            RefreshVisual(m);
            OnMayorChanged?.Invoke();
            return true;
        }

        void ResolveElection(Mayor m)
        {
            m.electionActive = false;
            m.electionSecondsLeft = 0f;
            m.secondsUntilElection = TermSeconds;
            ElectionsHeld++;
            bool won = m.support >= WinSupport;
            if (won)
            {
                ElectionsWon++;
                m.mayorName = m.candidateName;
                m.trait = m.candidateTrait;
                m.allied = true;
                LastMessage = "MENANG! " + m.mayorName +
                              " jadi Wali Kota SEKUTU " + m.regionName +
                              " — raid & pos pemeriksaan berkurang!";
            }
            else
            {
                bool wasAllied = m.allied;
                m.mayorName = NextName();
                m.trait = (MayorTrait)(_nameCursor % 3);
                m.allied = false;
                LastMessage = "Kalah di " + m.regionName + " (dukungan " +
                              m.support.ToString("F0") + "%). Wali kota " +
                              "baru " + m.mayorName + " (" + m.TraitText +
                              ")" + (wasAllied ? " — sekutu lepas!" : ".");
            }
            Debug.Log("TAHAP28_PEMILU_SELESAI region=" + m.regionName +
                      " menang=" + won +
                      " dukungan=" + m.support.ToString("F1") +
                      " dana=" + m.fundedThisElection +
                      " waliKota=" + m.mayorName + "/" + m.TraitText +
                      " sekutu=" + m.allied +
                      " totalSekutu=" + AlliedCount +
                      " penguranganPos=" + CheckpointReduction);
            m.support = 0f;
            m.fundedThisElection = 0;
            m.candidateName = "";
            RefreshVisual(m);
            SyncCheckpoints();
            OnMayorChanged?.Invoke();
        }

        string NextName()
        {
            string name = MayorNames[_nameCursor % MayorNames.Length];
            _nameCursor++;
            return name;
        }

        static void SyncCheckpoints()
        {
            var checkpoints = PoliceCheckpointSystem.Instance;
            if (checkpoints != null) checkpoints.SyncToStars();
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>
        /// Timer masa jabatan + jendela pemilu semua region.
        /// Di game dipanggil Update; perekam memanggil manual
        /// (boleh dipercepat untuk menutup pemilu di video).
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            Init();
            bool changed = false;
            foreach (var m in _mayors)
            {
                if (m.electionActive)
                {
                    m.electionSecondsLeft -= deltaTime;
                    if (m.electionSecondsLeft <= 0f)
                        ResolveElection(m);
                    changed = true;
                }
                else
                {
                    m.secondsUntilElection -= deltaTime;
                    if (m.secondsUntilElection <= 0f)
                        StartElection(m.regionIndex);
                }
            }
            if (changed) OnMayorChanged?.Invoke();
        }

        // ---------------------------------------------------------- save
        public List<MayorData> ExportMayors()
        {
            var list = new List<MayorData>();
            foreach (var m in _mayors)
                list.Add(new MayorData
                {
                    regionName = m.regionName,
                    mayorName = m.mayorName,
                    trait = (int)m.trait,
                    allied = m.allied,
                    secondsUntilElection = m.secondsUntilElection,
                    electionActive = m.electionActive,
                    electionSecondsLeft = m.electionSecondsLeft,
                    support = m.support,
                    candidateName = m.candidateName,
                    candidateTrait = (int)m.candidateTrait,
                    fundedThisElection = m.fundedThisElection,
                });
            return list;
        }

        public void RestoreState(List<MayorData> data, int electionsHeld,
                                 int electionsWon, int totalSpent)
        {
            Init();
            ElectionsHeld = Mathf.Max(0, electionsHeld);
            ElectionsWon = Mathf.Max(0, electionsWon);
            TotalCampaignSpent = Mathf.Max(0, totalSpent);
            if (data != null)
                foreach (var d in data)
                {
                    Mayor m = null;
                    foreach (var candidate in _mayors)
                        if (candidate.regionName == d.regionName)
                            m = candidate;
                    if (m == null) continue;
                    m.mayorName = d.mayorName;
                    m.trait = (MayorTrait)Mathf.Clamp(d.trait, 0, 2);
                    m.allied = d.allied;
                    m.secondsUntilElection =
                        Mathf.Max(1f, d.secondsUntilElection);
                    m.electionActive = d.electionActive;
                    m.electionSecondsLeft =
                        Mathf.Max(0f, d.electionSecondsLeft);
                    m.support = Mathf.Clamp(d.support, 0f, 100f);
                    m.candidateName = d.candidateName ?? "";
                    m.candidateTrait =
                        (MayorTrait)Mathf.Clamp(d.candidateTrait, 0, 2);
                    m.fundedThisElection =
                        Mathf.Max(0, d.fundedThisElection);
                }
            RefreshAllVisuals();
            SyncCheckpoints();
            OnMayorChanged?.Invoke();
        }

        // ---------------------------------------------------------- visual
        void BuildHall(Mayor m, TerritoryManager.RegionInfo region)
        {
            var root = new GameObject("BalaiKota_" + region.regionName);
            root.transform.SetParent(transform, false);
            root.transform.position = new Vector3(
                region.center.x + 28f, 0f, region.center.y + 34f);
            m.hallRoot = root;
            var t = root.transform;

            var cream = Mat(new Color(0.92f, 0.85f, 0.70f));
            var terra = Mat(new Color(0.72f, 0.32f, 0.18f));
            var dark = Mat(new Color(0.16f, 0.18f, 0.22f));
            var gold = MatEmissive(new Color(0.95f, 0.75f, 0.25f));

            // Alun-alun + badan balai kota + atap + menara jam.
            Prim(PrimitiveType.Cube, t, Mat(new Color(0.55f, 0.50f, 0.44f)),
                 new Vector3(0f, 0.25f, 0f), new Vector3(24f, 0.5f, 20f));
            Prim(PrimitiveType.Cube, t, cream,
                 new Vector3(0f, 3.5f, 0f), new Vector3(16f, 7f, 11f));
            Prim(PrimitiveType.Cube, t, terra,
                 new Vector3(0f, 7.6f, 0f), new Vector3(17.5f, 1.4f, 12.5f));
            Prim(PrimitiveType.Cube, t, cream,
                 new Vector3(0f, 11f, 0f), new Vector3(4.5f, 6f, 4.5f));
            Prim(PrimitiveType.Cube, t, terra,
                 new Vector3(0f, 14.6f, 0f), new Vector3(5.6f, 1.4f, 5.6f));
            // Jam menara + pintu + jendela.
            Prim(PrimitiveType.Cylinder, t, gold,
                 new Vector3(0f, 12f, -2.4f), new Vector3(2.6f, 0.3f, 2.6f),
                 new Vector3(90f, 0f, 0f));
            Prim(PrimitiveType.Cube, t, dark,
                 new Vector3(0f, 2.2f, -5.6f), new Vector3(3.2f, 4.4f, 0.3f));
            foreach (float x in new[] { -5.5f, 5.5f })
                Prim(PrimitiveType.Cube, t,
                     MatEmissive(new Color(0.55f, 0.80f, 0.95f)),
                     new Vector3(x, 4f, -5.6f), new Vector3(2.6f, 2.6f, 0.3f));
            // Tiang bendera + bendera warna sifat/sekutu.
            Prim(PrimitiveType.Cylinder, t, dark,
                 new Vector3(9f, 6f, -6f), new Vector3(0.35f, 12f, 0.35f));
            var flag = Prim(PrimitiveType.Cube, t, cream,
                            new Vector3(11.2f, 11f, -6f),
                            new Vector3(4.4f, 2.4f, 0.18f));
            flag.name = "BenderaWaliKota";
            m.flagRenderer = flag.GetComponent<Renderer>();
            // Spanduk depan (kuning saat pemilu, hijau sekutu).
            var banner = Prim(PrimitiveType.Cube, t, cream,
                              new Vector3(0f, 6.2f, -5.65f),
                              new Vector3(13f, 1.7f, 0.25f));
            banner.name = "SpandukWaliKota";
            m.bannerRenderer = banner.GetComponent<Renderer>();
            // Poster kampanye di alun-alun.
            foreach (float x in new[] { -9f, 9f })
            {
                Prim(PrimitiveType.Cube, t, dark,
                     new Vector3(x, 2f, -8.5f), new Vector3(0.3f, 4f, 0.3f));
                Prim(PrimitiveType.Cube, t,
                     Mat(new Color(0.95f, 0.92f, 0.85f)),
                     new Vector3(x, 4.6f, -8.5f), new Vector3(3.4f, 2.6f, 0.2f));
            }

            var labelGo = new GameObject("LabelWaliKota");
            labelGo.transform.SetParent(t, false);
            labelGo.transform.localPosition = new Vector3(0f, 18.5f, 0f);
            var label = labelGo.AddComponent<TextMesh>();
            label.fontSize = 64;
            label.characterSize = 0.17f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontStyle = FontStyle.Bold;
            m.label = label;
        }

        void RefreshAllVisuals()
        {
            foreach (var m in _mayors) RefreshVisual(m);
        }

        void RefreshVisual(Mayor m)
        {
            Color traitColor = m.trait switch
            {
                MayorTrait.Corrupt => new Color(0.85f, 0.55f, 0.15f),
                MayorTrait.Reformist => new Color(0.25f, 0.45f, 0.90f),
                _ => new Color(0.55f, 0.35f, 0.75f),
            };
            if (m.flagRenderer != null)
                m.flagRenderer.sharedMaterial = MatEmissive(
                    m.allied ? new Color(0.20f, 0.85f, 0.35f) : traitColor);
            if (m.bannerRenderer != null)
                m.bannerRenderer.sharedMaterial = MatEmissive(
                    m.electionActive ? new Color(0.98f, 0.85f, 0.20f)
                    : m.allied ? new Color(0.20f, 0.70f, 0.30f)
                    : traitColor * 0.8f);
            if (m.label != null)
            {
                m.label.text = "WALI KOTA " + m.regionName.ToUpperInvariant() +
                               "\n" + m.mayorName + " (" + m.TraitText + ")" +
                               (m.allied ? " ★ SEKUTU" : "") +
                               (m.electionActive
                                   ? "\nPEMILU! dukungan " +
                                     m.support.ToString("F0") + "%"
                                   : "");
                m.label.color = m.electionActive
                    ? new Color(1f, 0.90f, 0.35f)
                    : m.allied ? new Color(0.55f, 1f, 0.65f)
                    : Color.white;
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
