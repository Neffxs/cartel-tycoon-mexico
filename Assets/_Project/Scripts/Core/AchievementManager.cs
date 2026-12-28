using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

namespace GameTycoon.Core
{
    /// <summary>Jenis skin visual Tahap 35.</summary>
    public enum SkinKind
    {
        None = 0,
        Golden = 1,   // emas mengkilap
        Tactical = 2, // hitam/olive taktis matte
    }

    /// <summary>
    /// Tahap 35: Sistem Pencapaian &amp; Hadiah Buka Skin
    /// (Achievements).
    ///
    /// 20 pencapaian jangka panjang ditrack dari statistik NYATA
    /// sistem Tahap 1-34 (TotalLaundered laundromat, GoodsSold
    /// dermaga ekspor, region terbuka, raid polisi + bintang
    /// teror, pos pemeriksaan, kontrak, letnan/skill, riset,
    /// penerbangan, serangan rival dipukul mundur, aset mewah,
    /// hari buku harian, reputasi). Contoh blueprint: Cuci
    /// $100.000, Bertahan Raid DEA Bintang 5, Kuasai Semua
    /// Region (jumlah region nyata peta, bukan angka contoh).
    /// Pemeriksaan berkala 0,5 detik + event raid; pencapaian
    /// yang tercapai membuka sekali saja, memberi hadiah
    /// CleanCash nyata, dan memicu toast popup
    /// (AchievementUI). Empat pencapaian membuka skin visual:
    /// kendaraan emas (Cuci $100.000), kendaraan taktis (Raid
    /// Bintang 5), markas emas (Kuasai Semua Region), markas
    /// taktis (Pukul Mundur 5 Serangan Rival). Skin terpasang
    /// mengganti material semua truk/van kurir dan markas
    /// (bangunan terpasang level tertinggi) dengan material
    /// emas metalik / taktis matte + bendera markas; material
    /// asli disimpan dan dipulihkan saat skin dilepas/diganti.
    /// Keadaan (terbuka, skin terpasang, hitungan raid, total
    /// hadiah) disimpan SaveLoadManager ke save JSON; save lama
    /// tanpa field ini mulai dari nol tanpa menghapus data lain.
    /// </summary>
    public class AchievementManager : MonoBehaviour
    {
        public static AchievementManager Instance { get; private set; }

        public class Definition
        {
            public string id;
            public string name;
            public string description;
            public int target;
            public int cashReward;
            /// <summary>Skin yang dibuka (None = hanya hadiah).</summary>
            public SkinKind unlockSkin;
            /// <summary>true = skin kendaraan, false = skin markas.</summary>
            public bool skinForVehicle;
            public Func<AchievementManager, int> metric;
        }

        /// <summary>20 definisi pencapaian (urutan = id simpan).</summary>
        public static readonly Definition[] Definitions =
        {
            new Definition { id = "first_building",
                name = "Pondasi Pertama",
                description = "Bangun 1 bangunan",
                target = 1, cashReward = 250,
                metric = m => m.PlacedBuildings },
            new Definition { id = "ten_buildings",
                name = "Kota Kartel",
                description = "Miliki 10 bangunan terpasang",
                target = 10, cashReward = 2000,
                metric = m => m.PlacedBuildings },
            new Definition { id = "launder_10k",
                name = "Mesin Cuci Berputar",
                description = "Cuci uang kotor total $10.000",
                target = 10000, cashReward = 1000,
                metric = m => m.TotalLaundered },
            new Definition { id = "launder_100k",
                name = "Raja Laundry",
                description = "Cuci uang kotor total $100.000",
                target = 100000, cashReward = 5000,
                unlockSkin = SkinKind.Golden, skinForVehicle = true,
                metric = m => m.TotalLaundered },
            new Definition { id = "export_100",
                name = "Jalur Ekspor Terbuka",
                description = "Jual 100 barang lewat dermaga ekspor",
                target = 100, cashReward = 1000,
                metric = m => m.TotalGoodsSold },
            new Definition { id = "export_1000",
                name = "Baron Ekspor",
                description = "Jual 1.000 barang lewat dermaga ekspor",
                target = 1000, cashReward = 5000,
                metric = m => m.TotalGoodsSold },
            new Definition { id = "clean_50k",
                name = "Kas Bersih Menggunung",
                description = "Pegang CleanCash $50.000 sekaligus",
                target = 50000, cashReward = 2500,
                metric = m => EconomyAndHeatManager.Instance != null
                    ? EconomyAndHeatManager.Instance.CleanCash : 0 },
            new Definition { id = "regions_3",
                name = "Sayap Melebar",
                description = "Buka 3 region wilayah",
                target = 3, cashReward = 2000,
                metric = m => m.UnlockedRegions },
            new Definition { id = "regions_all",
                name = "Penguasa Meksiko",
                description = "Kuasai semua region wilayah",
                target = 0, cashReward = 15000, // target = total region
                unlockSkin = SkinKind.Golden, skinForVehicle = false,
                metric = m => m.UnlockedRegions },
            new Definition { id = "raid_survived",
                name = "Raid Pertama Lewat",
                description = "Bertahan dari 1 raid polisi",
                target = 1, cashReward = 1000,
                metric = m => m.RaidsSurvived },
            new Definition { id = "raid_five_star",
                name = "Tak Tersentuh DEA",
                description = "Bertahan raid saat teror bintang 5",
                target = 1, cashReward = 7500,
                unlockSkin = SkinKind.Tactical, skinForVehicle = true,
                metric = m => m.FiveStarRaidsSurvived },
            new Definition { id = "checkpoint_25",
                name = "Hantu Jalan Raya",
                description = "Lolos 25 pemeriksaan pos polisi",
                target = 25, cashReward = 2500,
                metric = m => PoliceCheckpointSystem.Instance != null
                    ? PoliceCheckpointSystem.Instance.InspectionsPassed
                    : 0 },
            new Definition { id = "contracts_5",
                name = "Dipercaya Pembeli",
                description = "Selesaikan 5 kontrak dinamis",
                target = 5, cashReward = 2500,
                metric = m => DynamicContractManager.Instance != null
                    ? DynamicContractManager.Instance.ContractsCompleted
                    : 0 },
            new Definition { id = "lieutenants_3",
                name = "Lingkaran Dalam",
                description = "Rekrut 3 letnan",
                target = 3, cashReward = 1500,
                metric = m => LieutenantSystem.Instance != null
                    ? LieutenantSystem.Instance.HiredCount : 0 },
            new Definition { id = "skill_tier3",
                name = "Spesialis Sejati",
                description = "Capai tier skill 3 pada satu letnan",
                target = 3, cashReward = 2500,
                metric = m => m.BestSkillTier },
            new Definition { id = "research_5",
                name = "Laboratorium Berjalan",
                description = "Buka 5 teknologi riset",
                target = 5, cashReward = 2000,
                metric = m => ResearchTreeManager.Instance != null
                    ? ResearchTreeManager.Instance.UnlockedCount : 0 },
            new Definition { id = "flights_10",
                name = "Penguasa Langit",
                description = "Selesaikan 10 penerbangan logistik udara",
                target = 10, cashReward = 3000,
                metric = m => AirLogisticsSystem.Instance != null
                    ? AirLogisticsSystem.Instance.FlightsCompleted : 0 },
            new Definition { id = "repel_5",
                name = "Benteng Tak Tembus",
                description = "Pukul mundur 5 serangan kartel rival",
                target = 5, cashReward = 5000,
                unlockSkin = SkinKind.Tactical, skinForVehicle = false,
                metric = m => RivalCartelManager.Instance != null
                    ? RivalCartelManager.Instance.AttacksRepelled : 0 },
            new Definition { id = "luxury_3",
                name = "Hidup Mewah",
                description = "Miliki 3 aset mewah",
                target = 3, cashReward = 3000,
                metric = m => BankLoanLuxurySystem.Instance != null
                    ? BankLoanLuxurySystem.Instance.OwnedCount : 0 },
            new Definition { id = "days_30",
                name = "Tiga Puluh Hari Berkuasa",
                description = "Capai hari ke-30 buku harian",
                target = 30, cashReward = 5000,
                metric = m => DailyLedgerManager.Instance != null
                    ? DailyLedgerManager.Instance.CurrentDay : 0 },
        };

        readonly HashSet<int> _unlocked = new HashSet<int>();
        public int UnlockedCount => _unlocked.Count;
        public int TotalCount => Definitions.Length;
        public SkinKind VehicleSkin { get; private set; }
        public SkinKind HeadquartersSkin { get; private set; }
        public int RaidsSurvived { get; private set; }
        public int FiveStarRaidsSurvived { get; private set; }
        public int TotalRewardCash { get; private set; }
        public string LastUnlockedName { get; private set; } = "";

        /// <summary>Toast: definisi yang baru terbuka.</summary>
        public event Action<Definition> OnAchievementUnlocked;
        public event Action OnAchievementsChanged;

        bool _initialized;
        bool _raidHooked;
        float _checkTimer;
        float _skinTimer;
        Material _goldenMaterial;
        Material _tacticalMaterial;
        // Material asli per renderer agar skin bisa dilepas bersih.
        readonly Dictionary<Renderer, Material[]> _originals =
            new Dictionary<Renderer, Material[]>();
        readonly HashSet<Renderer> _skinnedVehicles =
            new HashSet<Renderer>();
        BuildingBase _skinnedHeadquarters;
        readonly HashSet<Renderer> _skinnedHqRenderers =
            new HashSet<Renderer>();
        GameObject _hqFlag;

        void Awake() => Init();

        public void Init()
        {
            Instance = this;
            if (_initialized) { HookRaid(); return; }
            _initialized = true;
            HookRaid();
        }

        void HookRaid()
        {
            if (_raidHooked) return;
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return;
            eco.OnPoliceRaid += HandlePoliceRaid;
            _raidHooked = true;
        }

        void OnDestroy()
        {
            if (_raidHooked && EconomyAndHeatManager.Instance != null)
                EconomyAndHeatManager.Instance.OnPoliceRaid -=
                    HandlePoliceRaid;
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Cek berkala (perekam preview memanggil manual).</summary>
        public void Tick(float deltaTime)
        {
            Init();
            _checkTimer += deltaTime;
            if (_checkTimer >= 0.5f)
            {
                _checkTimer = 0f;
                CheckAchievements();
            }
            _skinTimer += deltaTime;
            if (_skinTimer >= 1f)
            {
                _skinTimer = 0f;
                RefreshSkins();
            }
        }

        void HandlePoliceRaid(BuildingBase target)
        {
            RaidsSurvived++;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null && eco.TerrorStars >= 5)
                FiveStarRaidsSurvived++;
            CheckAchievements();
        }

        // ------------------------------------------------------ metrik
        public int PlacedBuildings
        {
            get
            {
                var eco = EconomyAndHeatManager.Instance;
                if (eco == null) return 0;
                int n = 0;
                foreach (var b in eco.Buildings)
                    if (b != null && b.IsPlaced && b.enabled) n++;
                return n;
            }
        }

        public int TotalLaundered
        {
            get
            {
                var eco = EconomyAndHeatManager.Instance;
                if (eco == null) return 0;
                int n = 0;
                foreach (var b in eco.Buildings)
                    if (b is LaunderingBuilding l) n += l.TotalLaundered;
                return n;
            }
        }

        public int TotalGoodsSold
        {
            get
            {
                var eco = EconomyAndHeatManager.Instance;
                if (eco == null) return 0;
                int n = 0;
                foreach (var b in eco.Buildings)
                    if (b is ExportDock d) n += d.GoodsSold;
                return n;
            }
        }

        public int TotalRegions =>
            TerritoryManager.Instance != null &&
            TerritoryManager.Instance.regions != null
                ? TerritoryManager.Instance.regions.Length : 0;

        public int UnlockedRegions
        {
            get
            {
                var tm = TerritoryManager.Instance;
                if (tm == null || tm.regions == null) return 0;
                int n = 0;
                foreach (var r in tm.regions)
                    if (r != null && r.unlocked) n++;
                return n;
            }
        }

        public int BestSkillTier
        {
            get
            {
                var lt = LieutenantSystem.Instance;
                if (lt == null) return 0;
                int best = 0;
                foreach (int i in lt.HiredIndices)
                    best = Mathf.Max(best, Mathf.Max(
                        lt.SkillTierOf(i, LieutenantSkillBranch.Smuggler),
                        Mathf.Max(
                            lt.SkillTierOf(i,
                                LieutenantSkillBranch.Enforcer),
                            lt.SkillTierOf(i,
                                LieutenantSkillBranch.Negotiator))));
                return best;
            }
        }

        /// <summary>Target efektif (semua region = total nyata).</summary>
        public int TargetOf(int index)
        {
            var def = Definitions[index];
            return def.id == "regions_all"
                ? Mathf.Max(1, TotalRegions) : def.target;
        }

        public int ProgressOf(int index) =>
            Mathf.Clamp(Definitions[index].metric(this), 0,
                        TargetOf(index));

        public bool IsUnlocked(int index) => _unlocked.Contains(index);

        public int IndexOf(string id)
        {
            for (int i = 0; i < Definitions.Length; i++)
                if (Definitions[i].id == id) return i;
            return -1;
        }

        /// <summary>Buka semua pencapaian yang targetnya tercapai.</summary>
        public int CheckAchievements()
        {
            int opened = 0;
            for (int i = 0; i < Definitions.Length; i++)
            {
                if (_unlocked.Contains(i)) continue;
                if (Definitions[i].metric(this) < TargetOf(i)) continue;
                _unlocked.Add(i);
                opened++;
                LastUnlockedName = Definitions[i].name;
                var eco = EconomyAndHeatManager.Instance;
                if (eco != null && Definitions[i].cashReward > 0)
                {
                    eco.AddCleanCash(Definitions[i].cashReward);
                    TotalRewardCash += Definitions[i].cashReward;
                }
                Debug.Log("TAHAP35_ACHIEVEMENT id=" + Definitions[i].id +
                          " nama=" + Definitions[i].name +
                          " hadiah=$" + Definitions[i].cashReward +
                          " skin=" + Definitions[i].unlockSkin +
                          " kendaraan=" + Definitions[i].skinForVehicle +
                          " total=" + _unlocked.Count + "/" +
                          Definitions.Length);
                OnAchievementUnlocked?.Invoke(Definitions[i]);
            }
            if (opened > 0) OnAchievementsChanged?.Invoke();
            return opened;
        }

        // -------------------------------------------------------- skin
        public bool IsSkinUnlocked(SkinKind kind, bool forVehicle)
        {
            if (kind == SkinKind.None) return true;
            for (int i = 0; i < Definitions.Length; i++)
                if (Definitions[i].unlockSkin == kind &&
                    Definitions[i].skinForVehicle == forVehicle)
                    return _unlocked.Contains(i);
            return false;
        }

        public string SkinName(SkinKind kind, bool forVehicle) =>
            kind == SkinKind.Golden
                ? (forVehicle ? "Kendaraan Emas" : "Markas Emas")
                : kind == SkinKind.Tactical
                    ? (forVehicle ? "Kendaraan Taktis" : "Markas Taktis")
                    : "Standar";

        /// <summary>Pasang/lepas skin kendaraan (harus terbuka).</summary>
        public bool TrySetVehicleSkin(SkinKind kind)
        {
            if (!IsSkinUnlocked(kind, true)) return false;
            VehicleSkin = kind;
            RefreshSkins();
            OnAchievementsChanged?.Invoke();
            return true;
        }

        /// <summary>Pasang/lepas skin markas (harus terbuka).</summary>
        public bool TrySetHeadquartersSkin(SkinKind kind)
        {
            if (!IsSkinUnlocked(kind, false)) return false;
            HeadquartersSkin = kind;
            RefreshSkins();
            OnAchievementsChanged?.Invoke();
            return true;
        }

        /// <summary>Markas = bangunan terpasang level tertinggi (seri: Laundromat).</summary>
        public BuildingBase Headquarters
        {
            get
            {
                var eco = EconomyAndHeatManager.Instance;
                if (eco == null) return null;
                BuildingBase best = null;
                foreach (var b in eco.Buildings)
                {
                    if (b == null || !b.IsPlaced || !b.enabled) continue;
                    if (best == null || b.Level > best.Level ||
                        (b.Level == best.Level &&
                         b.buildingName == "Laundromat" &&
                         best.buildingName != "Laundromat"))
                        best = b;
                }
                return best;
            }
        }

        Material SkinMaterial(SkinKind kind)
        {
            if (kind == SkinKind.Golden)
            {
                if (_goldenMaterial == null)
                    // Metallic sedang + emisi tipis: emas tetap
                    // terbaca tanpa reflection probe di HP.
                    _goldenMaterial = MakeMaterial(
                        new Color(1f, 0.76f, 0.18f), 0.35f, 0.65f);
                    _goldenMaterial.EnableKeyword("_EMISSION");
                    if (_goldenMaterial.HasProperty("_EmissionColor"))
                        _goldenMaterial.SetColor("_EmissionColor",
                            new Color(0.35f, 0.22f, 0.02f));
                return _goldenMaterial;
            }
            if (_tacticalMaterial == null)
                _tacticalMaterial = MakeMaterial(
                    new Color(0.13f, 0.16f, 0.11f), 0.25f, 0.15f);
            return _tacticalMaterial;
        }

        static Material MakeMaterial(Color color, float metallic,
                                     float smoothness)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Metallic"))
                mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness"))
                mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Glossiness"))
                mat.SetFloat("_Glossiness", smoothness);
            return mat;
        }

        void SkinRenderer(Renderer renderer, SkinKind kind)
        {
            if (renderer == null) return;
            if (!_originals.ContainsKey(renderer))
                _originals[renderer] = renderer.sharedMaterials;
            var mats = new Material[renderer.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++)
                mats[i] = SkinMaterial(kind);
            renderer.sharedMaterials = mats;
        }

        void RestoreRenderer(Renderer renderer)
        {
            if (renderer == null) return;
            if (_originals.TryGetValue(renderer, out var mats))
                renderer.sharedMaterials = mats;
        }

        /// <summary>
        /// Terapkan skin terpasang ke kendaraan &amp; markas
        /// sekarang (kendaraan/bangunan baru ikut, yang lama
        /// dipulihkan). Aman dipanggil berulang.
        /// </summary>
        public void RefreshSkins()
        {
            // Kendaraan: semua truk + van kurir.
            var wanted = new HashSet<Renderer>();
            if (VehicleSkin != SkinKind.None)
            {
                var fleet = FindFirstObjectByType<CourierFleet>();
                if (fleet != null)
                {
                    fleet.EnsureSpawned();
                    foreach (var c in fleet.Couriers)
                        if (c != null)
                            foreach (var r in c.GetComponentsInChildren
                                         <Renderer>(true))
                                wanted.Add(r);
                    foreach (var v in fleet.Vans)
                        if (v != null)
                            foreach (var r in v.GetComponentsInChildren
                                         <Renderer>(true))
                                wanted.Add(r);
                }
            }
            foreach (var r in new List<Renderer>(_skinnedVehicles))
                if (!wanted.Contains(r))
                {
                    RestoreRenderer(r);
                    _skinnedVehicles.Remove(r);
                }
            foreach (var r in wanted)
            {
                SkinRenderer(r, VehicleSkin);
                _skinnedVehicles.Add(r);
            }

            // Markas + bendera penanda skin.
            var hq = HeadquartersSkin != SkinKind.None
                ? Headquarters : null;
            if (_skinnedHeadquarters != hq ||
                HeadquartersSkin == SkinKind.None)
            {
                foreach (var r in _skinnedHqRenderers)
                    RestoreRenderer(r);
                _skinnedHqRenderers.Clear();
                _skinnedHeadquarters = hq;
                if (_hqFlag != null)
                {
                    if (Application.isPlaying) Destroy(_hqFlag);
                    else DestroyImmediate(_hqFlag);
                    _hqFlag = null;
                }
            }
            if (hq != null)
            {
                foreach (var r in hq.GetComponentsInChildren
                             <Renderer>(true))
                {
                    if (_hqFlag != null &&
                        r.transform.IsChildOf(_hqFlag.transform))
                        continue;
                    SkinRenderer(r, HeadquartersSkin);
                    _skinnedHqRenderers.Add(r);
                }
                EnsureHqFlag(hq);
            }
        }

        void EnsureHqFlag(BuildingBase hq)
        {
            if (_hqFlag != null &&
                _hqFlag.transform.parent == hq.transform)
            {
                foreach (var r in _hqFlag.GetComponentsInChildren
                             <Renderer>(true))
                    SkinRenderer(r, HeadquartersSkin);
                return;
            }
            _hqFlag = new GameObject("BenderaMarkasTahap35");
            _hqFlag.transform.SetParent(hq.transform, false);
            var bounds = new Bounds(hq.transform.position, Vector3.zero);
            foreach (var r in hq.GetComponentsInChildren<Renderer>(true))
                bounds.Encapsulate(r.bounds);
            float top = bounds.max.y - hq.transform.position.y;
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "TiangBendera";
            pole.transform.SetParent(_hqFlag.transform, false);
            pole.transform.localPosition = new Vector3(0f, top + 1.6f, 0f);
            pole.transform.localScale = new Vector3(0.09f, 1.8f, 0.09f);
            DestroyCollider(pole);
            var flag = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flag.name = "KainBendera";
            flag.transform.SetParent(_hqFlag.transform, false);
            flag.transform.localPosition =
                new Vector3(0.85f, top + 3.0f, 0f);
            flag.transform.localScale = new Vector3(1.7f, 0.95f, 0.06f);
            DestroyCollider(flag);
            foreach (var r in _hqFlag.GetComponentsInChildren
                         <Renderer>(true))
                SkinRenderer(r, HeadquartersSkin);
        }

        static void DestroyCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }

        /// <summary>Renderer kendaraan yang sedang ber-skin.</summary>
        public int SkinnedVehicleRendererCount =>
            _skinnedVehicles.Count;
        /// <summary>Renderer markas yang sedang ber-skin.</summary>
        public int SkinnedHeadquartersRendererCount =>
            _skinnedHqRenderers.Count;
        public bool HeadquartersFlagVisible => _hqFlag != null;

        // -------------------------------------------------- save/load
        public List<int> ExportUnlocked() => new List<int>(_unlocked);

        public void RestoreState(List<int> unlocked, int vehicleSkin,
                                 int headquartersSkin, int raids,
                                 int fiveStarRaids, int totalReward)
        {
            Init();
            _unlocked.Clear();
            if (unlocked != null)
                foreach (int i in unlocked)
                    if (i >= 0 && i < Definitions.Length)
                        _unlocked.Add(i);
            VehicleSkin = IsSkinUnlocked((SkinKind)vehicleSkin, true)
                ? (SkinKind)vehicleSkin : SkinKind.None;
            HeadquartersSkin =
                IsSkinUnlocked((SkinKind)headquartersSkin, false)
                    ? (SkinKind)headquartersSkin : SkinKind.None;
            RaidsSurvived = Mathf.Max(0, raids);
            FiveStarRaidsSurvived = Mathf.Max(0, fiveStarRaids);
            TotalRewardCash = Mathf.Max(0, totalReward);
            RefreshSkins();
            OnAchievementsChanged?.Invoke();
        }

        /// <summary>Reset penuh (game baru / perekam preview).</summary>
        public void ResetAchievements()
        {
            Init();
            _unlocked.Clear();
            VehicleSkin = SkinKind.None;
            HeadquartersSkin = SkinKind.None;
            RaidsSurvived = 0;
            FiveStarRaidsSurvived = 0;
            TotalRewardCash = 0;
            LastUnlockedName = "";
            RefreshSkins();
            OnAchievementsChanged?.Invoke();
        }
    }
}
