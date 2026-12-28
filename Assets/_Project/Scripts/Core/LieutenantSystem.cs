using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>Trait pasif letnan (Tahap 12); efeknya nyata di sistem lama.</summary>
    public enum LieutenantTrait
    {
        Enforcer,    // bangunan ditugaskan kebal dipilih raid + durasi raid -50%
        Chemist,     // Lab: +1 barang/siklus, interval -25%
        Accountant,  // Laundromat: rate cuci +0,15, jumlah/siklus +25%
        Agronomist,  // Farm: interval -30%
        Logistician, // Warehouse kapasitas +50%, kurir +15%
        Smuggler,    // Export Dock: harga ekspor +30%
        Lawyer,      // heat bangunan ditugaskan -50%
        Engineer,    // bangunan apa pun: kapasitas +30%, produksi +15%
    }

    /// <summary>Jenis pengkhianatan letnan loyalitas 0% (Tahap 19).</summary>
    public enum BetrayalKind
    {
        StealDirtyCash, // mencuri DirtyCash dari brankas/saldo global
        LeakToPolice,   // membocorkan lokasi bangunan: heat melonjak
    }

    /// <summary>Cabang pohon skill letnan (Tahap 34).</summary>
    public enum LieutenantSkillBranch
    {
        None = -1,
        Smuggler = 0,   // sembunyikan muatan di pos pemeriksaan
        Enforcer = 1,   // kekuatan pertahanan +30% di tier 3
        Negotiator = 2, // suap & upkeep -35% di tier 3
    }

    /// <summary>
    /// Sistem Letnan & Suksesi Capo (Tahap 12) + Gaji Harian,
    /// Loyalitas & Pengkhianatan (Tahap 19):
    /// - 8 letnan unik: nama, pangkat, biaya rekrut (CleanCash), gaji
    ///   per menit, trait pasif yang benar-benar mengubah angka sistem
    ///   produksi/laundering/ekspor/gudang/kurir/heat/raid.
    /// - Trait aktif hanya saat letnan ditugaskan ke sebuah bangunan
    ///   (tap bangunan -> tombol LETNAN). Satu letnan per bangunan.
    /// - Tahap 19: 60 detik = 1 hari game. Gaji harian tiap letnan
    ///   dibayar dari CleanCash (yang loyalitasnya terendah dibayar
    ///   duluan). Gaji terlewat: loyalitas -25. Bertugas di zona
    ///   heat >= 70: loyalitas terkuras 0,6/detik; istirahat (lepas
    ///   tugas) memulihkan +0,5/detik; gaji terbayar +5. Loyalitas
    ///   0% = PENGKHIANATAN: letnan kabur sambil mencuri DirtyCash
    ///   (25% total, maks $3.000, dari brankas dulu) atau, bila
    ///   DirtyCash tipis, membocorkan lokasi bangunan ke polisi
    ///   (heat +30, bisa memicu raid). Letnan pengkhianat boleh
    ///   direkrut lagi kelak, tetapi loyalitas awalnya hanya 40%.
    /// - Suksesi: heat menyentuh 100 (raid) 3 kali, atau raid federal
    ///   menangkap Capo (peluang 25% per raid bila tidak ada Enforcer
    ///   bertugas), game pause dan layar suksesi wajib memilih letnan
    ///   aktif untuk naik jadi Capo baru. Trait Capo berlaku se-kerajaan.
    /// - Tahap 34: XP & pohon skill 3 cabang per letnan (Smuggler /
    ///   Enforcer / Negotiator, masing-masing 3 tier berurutan).
    ///   Lv1 dapat 1 poin awal, +1 poin tiap naik level (maks Lv10).
    ///   XP dari bertugas/istirahat, gaji terbayar, lolos pos,
    ///   suap, dan memukul mundur serangan rival. Efek cabang
    ///   terbaik yang sedang bertugas (atau Capo, se-kerajaan):
    ///   Smuggler rating pos +15/+30/+45, sitaan x0,70/x0,40 dan
    ///   tier 3 anti-penyergapan; Enforcer pertahanan penjaga &
    ///   regu +10/+20/+30%; Negotiator suap pejabat, suap petugas
    ///   pos, gaji letnan & gaji penjaga (upkeep) -12/-24/-35%.
    ///   Progres tidak hilang saat berkhianat/dipromosikan Capo
    ///   dan disimpan ke save JSON (semua 8 letnan).
    /// </summary>
    public class LieutenantSystem : MonoBehaviour
    {
        public static LieutenantSystem Instance { get; private set; }

        public class Definition
        {
            public string id;
            public string name;
            public string rank;
            public LieutenantTrait trait;
            public string traitDescription;
            public string specialty; // jenis bangunan spesialisasi (teks UI)
            public int hireCost;
            public int salaryPerMinute; // nama lama Tahap 12, tetap dipakai
            /// <summary>Tahap 19: gaji per hari game (= salaryPerMinute).</summary>
            public int dailySalary => salaryPerMinute;
            public Color portraitColor; // warna latar potret prosedural
            public Color suitColor;
            public Color skinColor;
            public int portraitStyle;   // variasi topi/kacamata/jenggot
        }

        public static readonly Definition[] Definitions =
        {
            new Definition { id = "marco", trait = LieutenantTrait.Enforcer,
                name = "Marco \"El Martillo\" Vega", rank = "Sicario Mayor",
                specialty = "Semua bangunan", hireCost = 2500, salaryPerMinute = 140,
                traitDescription = "Enforcer: bangunan kebal dipilih raid, durasi raid -50%",
                portraitColor = new Color(0.45f, 0.12f, 0.12f),
                suitColor = new Color(0.10f, 0.10f, 0.12f),
                skinColor = new Color(0.72f, 0.50f, 0.36f), portraitStyle = 0 },
            new Definition { id = "lucia", trait = LieutenantTrait.Chemist,
                name = "Dr. Lucia Ferrer", rank = "Jefa de Laboratorio",
                specialty = "Lab", hireCost = 3000, salaryPerMinute = 180,
                traitDescription = "Chemist: Lab +1 barang/siklus & interval -25%",
                portraitColor = new Color(0.10f, 0.42f, 0.38f),
                suitColor = new Color(0.90f, 0.90f, 0.88f),
                skinColor = new Color(0.85f, 0.64f, 0.48f), portraitStyle = 1 },
            new Definition { id = "ernesto", trait = LieutenantTrait.Accountant,
                name = "Ernesto Salas", rank = "Contador en Jefe",
                specialty = "Laundromat", hireCost = 2200, salaryPerMinute = 120,
                traitDescription = "Accountant: rate cuci +15 poin & jumlah/siklus +25%",
                portraitColor = new Color(0.13f, 0.25f, 0.50f),
                suitColor = new Color(0.16f, 0.20f, 0.34f),
                skinColor = new Color(0.78f, 0.56f, 0.40f), portraitStyle = 2 },
            new Definition { id = "rosa", trait = LieutenantTrait.Agronomist,
                name = "Rosa Delgado", rank = "Jefa de Cultivo",
                specialty = "Farm", hireCost = 1600, salaryPerMinute = 90,
                traitDescription = "Agronomist: interval Farm -30%",
                portraitColor = new Color(0.20f, 0.48f, 0.18f),
                suitColor = new Color(0.55f, 0.38f, 0.16f),
                skinColor = new Color(0.68f, 0.46f, 0.32f), portraitStyle = 3 },
            new Definition { id = "diego", trait = LieutenantTrait.Logistician,
                name = "Diego Fuentes", rank = "Jefe de Rutas",
                specialty = "Warehouse", hireCost = 1800, salaryPerMinute = 100,
                traitDescription = "Logistician: kapasitas Warehouse +50%, kurir +15%",
                portraitColor = new Color(0.55f, 0.36f, 0.10f),
                suitColor = new Color(0.30f, 0.24f, 0.14f),
                skinColor = new Color(0.74f, 0.52f, 0.38f), portraitStyle = 4 },
            new Definition { id = "carmen", trait = LieutenantTrait.Smuggler,
                name = "Carmen Ortiz", rank = "Piloto de Frontera",
                specialty = "Export Dock", hireCost = 2800, salaryPerMinute = 160,
                traitDescription = "Smuggler: harga ekspor +30%",
                portraitColor = new Color(0.42f, 0.16f, 0.48f),
                suitColor = new Color(0.22f, 0.10f, 0.30f),
                skinColor = new Color(0.82f, 0.60f, 0.44f), portraitStyle = 5 },
            new Definition { id = "javier", trait = LieutenantTrait.Lawyer,
                name = "Javier \"El Abogado\" Luna", rank = "Consigliere",
                specialty = "Semua bangunan", hireCost = 2600, salaryPerMinute = 150,
                traitDescription = "Lawyer: heat dari bangunan ini -50%",
                portraitColor = new Color(0.28f, 0.28f, 0.30f),
                suitColor = new Color(0.12f, 0.14f, 0.20f),
                skinColor = new Color(0.80f, 0.58f, 0.42f), portraitStyle = 6 },
            new Definition { id = "valeria", trait = LieutenantTrait.Engineer,
                name = "Valeria Rios", rank = "Ingeniera de Planta",
                specialty = "Semua bangunan", hireCost = 2000, salaryPerMinute = 110,
                traitDescription = "Engineer: kapasitas bangunan +30%, produksi +15%",
                portraitColor = new Color(0.62f, 0.30f, 0.08f),
                suitColor = new Color(0.85f, 0.55f, 0.12f),
                skinColor = new Color(0.70f, 0.48f, 0.34f), portraitStyle = 7 },
        };

        public const string InitialCapoName = "Don Alejandro \"El Patron\" Ruiz";
        public const int RaidsBeforeSuccession = 3;
        public const float CapoCaptureChancePerRaid = 0.25f;
        public const float SalaryIntervalSeconds = 60f;
        // ---- Tahap 19: gaji harian, loyalitas, pengkhianatan ----
        /// <summary>1 hari game = 60 detik; gaji dibayar tiap hari.</summary>
        public const float DayLengthSeconds = SalaryIntervalSeconds;
        public const float InitialLoyalty = 80f;
        public const float RehireAfterBetrayalLoyalty = 40f;
        public const float PaidSalaryLoyaltyGain = 5f;
        public const float MissedSalaryLoyaltyLoss = 25f;
        public const float HighHeatThreshold = 70f;
        public const float HeatLoyaltyDrainPerSecond = 0.6f;
        public const float RestLoyaltyGainPerSecond = 0.5f;
        public const float CalmDutyLoyaltyGainPerSecond = 0.08f;
        public const float LowLoyaltyWarning = 30f;
        public const float LeakHeatAdded = 30f;
        // ---- Tahap 34: XP, level & pohon skill ----
        public const int MaxLieutenantLevel = 10;
        public const int SkillTiersPerBranch = 3;
        public const int RespecCost = 500;
        public const float DutyXpPerSecond = 0.5f;
        public const float RestXpPerSecond = 0.15f;
        public const float CapoXpPerSecond = 0.3f;
        public const float SalaryPaidXp = 20f;
        /// <summary>XP untuk naik dari level ini ke berikutnya.</summary>
        public static int XpRequiredForLevel(int level) =>
            level >= MaxLieutenantLevel ? 0 : 80 + 40 * (level - 1);

        public class SkillDefinition
        {
            public LieutenantSkillBranch branch;
            public int tier; // 1..3
            public string name;
            public string description;
        }

        public static readonly SkillDefinition[] SkillDefinitions =
        {
            new SkillDefinition { branch = LieutenantSkillBranch.Smuggler,
                tier = 1, name = "Sembunyi Muatan",
                description = "Rating pos pemeriksaan +15" },
            new SkillDefinition { branch = LieutenantSkillBranch.Smuggler,
                tier = 2, name = "Rute Bayangan",
                description = "Rating pos +30, muatan disita -30%" },
            new SkillDefinition { branch = LieutenantSkillBranch.Smuggler,
                tier = 3, name = "Hantu Perbatasan",
                description = "Rating pos +45, sitaan -60%, anti-sergap" },
            new SkillDefinition { branch = LieutenantSkillBranch.Enforcer,
                tier = 1, name = "Latihan Tempur",
                description = "Kekuatan pertahanan +10%" },
            new SkillDefinition { branch = LieutenantSkillBranch.Enforcer,
                tier = 2, name = "Benteng Hidup",
                description = "Kekuatan pertahanan +20%" },
            new SkillDefinition { branch = LieutenantSkillBranch.Enforcer,
                tier = 3, name = "Mesin Perang",
                description = "Kekuatan pertahanan +30%" },
            new SkillDefinition { branch = LieutenantSkillBranch.Negotiator,
                tier = 1, name = "Lidah Perak",
                description = "Biaya suap & upkeep -12%" },
            new SkillDefinition { branch = LieutenantSkillBranch.Negotiator,
                tier = 2, name = "Jaringan Pejabat",
                description = "Biaya suap & upkeep -24%" },
            new SkillDefinition { branch = LieutenantSkillBranch.Negotiator,
                tier = 3, name = "Raja Meja Bundar",
                description = "Biaya suap & upkeep -35%" },
        };

        public static SkillDefinition SkillAt(
            LieutenantSkillBranch branch, int tier)
        {
            foreach (var def in SkillDefinitions)
                if (def.branch == branch && def.tier == tier) return def;
            return null;
        }

        public static string BranchName(LieutenantSkillBranch branch) =>
            branch == LieutenantSkillBranch.Smuggler ? "Smuggler" :
            branch == LieutenantSkillBranch.Enforcer ? "Enforcer" :
            branch == LieutenantSkillBranch.Negotiator ? "Negotiator" :
            "Belum spesialisasi";

        /// <summary>Keadaan XP/skill satu letnan (juga bentuk save).</summary>
        [Serializable]
        public class SkillSaveState
        {
            public int index;
            public int level = 1;
            public float xp;
            public int skillPoints = 1;
            public int smugglerTier;
            public int enforcerTier;
            public int negotiatorTier;
        }

        readonly HashSet<int> _hired = new HashSet<int>();
        readonly Dictionary<int, BuildingBase> _assignment =
            new Dictionary<int, BuildingBase>(); // indeks letnan -> bangunan
        // Tahap 19: loyalitas 0..100, gaji terlewat beruntun, lama
        // terpapar zona heat tinggi tanpa istirahat (detik).
        readonly Dictionary<int, float> _loyalty =
            new Dictionary<int, float>();
        readonly Dictionary<int, int> _missedSalaries =
            new Dictionary<int, int>();
        readonly Dictionary<int, float> _heatExposure =
            new Dictionary<int, float>();
        readonly HashSet<int> _betrayedOnce = new HashSet<int>();
        // Tahap 34: progres XP/skill per indeks letnan. Tidak
        // dihapus saat berkhianat / naik Capo / lepas tugas.
        readonly Dictionary<int, SkillSaveState> _skills =
            new Dictionary<int, SkillSaveState>();
        readonly HashSet<int> _lowLoyaltyWarned = new HashSet<int>();
        int _capoIndex = -1; // -1 = Capo awal (bukan dari daftar letnan)

        public string CapoName => _capoIndex >= 0
            ? Definitions[_capoIndex].name : InitialCapoName;
        public int HiredCount => _hired.Count;
        /// <summary>Tahap 14: indeks Capo (-1 = Capo awal).</summary>
        public int CapoIndex => _capoIndex;
        /// <summary>Tahap 14: indeks letnan direkrut (untuk save JSON).</summary>
        public System.Collections.Generic.List<int> HiredIndices =>
            new System.Collections.Generic.List<int>(_hired);

        /// <summary>Tahap 14: pulihkan letnan/capo dari save JSON.</summary>
        public void RestoreState(
            System.Collections.Generic.IEnumerable<int> hired,
            System.Collections.Generic.Dictionary<int, BuildingBase> assignments,
            int capoIndex, int raidStrikes, int totalSalariesPaid,
            System.Collections.Generic.Dictionary<int, float> loyalty = null,
            System.Collections.Generic.Dictionary<int, int> missedSalaries = null,
            System.Collections.Generic.Dictionary<int, float> heatExposure = null,
            int betrayalCount = 0, int totalStolenDirtyCash = 0,
            string lastBetrayalMessage = "", int totalMissedSalaries = 0,
            int daysElapsed = 0)
        {
            _hired.Clear();
            _assignment.Clear();
            if (hired != null)
                foreach (int i in hired)
                    if (i >= 0 && i < Definitions.Length) _hired.Add(i);
            if (assignments != null)
                foreach (var pair in assignments)
                    if (_hired.Contains(pair.Key) && pair.Value != null)
                        _assignment[pair.Key] = pair.Value;
            _capoIndex = capoIndex >= 0 && capoIndex < Definitions.Length
                ? capoIndex : -1;
            if (_capoIndex >= 0) { _hired.Remove(_capoIndex); _assignment.Remove(_capoIndex); }
            RaidStrikes = Mathf.Max(0, raidStrikes);
            TotalSalariesPaid = Mathf.Max(0, totalSalariesPaid);
            // Tahap 19: pulihkan loyalitas dkk. Bila data tidak
            // disertakan (panggilan lama), nilai yang masih berlaku
            // untuk letnan yang tetap direkrut dipertahankan.
            var keptLoyalty = new Dictionary<int, float>(_loyalty);
            var keptMissed = new Dictionary<int, int>(_missedSalaries);
            var keptExposure = new Dictionary<int, float>(_heatExposure);
            _loyalty.Clear(); _missedSalaries.Clear();
            _heatExposure.Clear(); _lowLoyaltyWarned.Clear();
            foreach (int i in _hired)
            {
                _loyalty[i] = loyalty != null &&
                        loyalty.TryGetValue(i, out float l)
                    ? Mathf.Clamp(l, 0f, 100f)
                    : keptLoyalty.TryGetValue(i, out float kl)
                        ? kl : InitialLoyalty;
                _missedSalaries[i] = missedSalaries != null &&
                        missedSalaries.TryGetValue(i, out int m)
                    ? Mathf.Max(0, m)
                    : keptMissed.TryGetValue(i, out int km) ? km : 0;
                _heatExposure[i] = heatExposure != null &&
                        heatExposure.TryGetValue(i, out float e)
                    ? Mathf.Max(0f, e)
                    : keptExposure.TryGetValue(i, out float ke) ? ke : 0f;
                if (_loyalty[i] <= LowLoyaltyWarning)
                    _lowLoyaltyWarned.Add(i);
            }
            BetrayalCount = Mathf.Max(0, betrayalCount);
            TotalStolenDirtyCash = Mathf.Max(0, totalStolenDirtyCash);
            LastBetrayalMessage = lastBetrayalMessage ?? "";
            TotalMissedSalaries = Mathf.Max(0, totalMissedSalaries);
            DaysElapsed = Mathf.Max(0, daysElapsed);
            IsSuccessionOpen = false;
            SuccessionReason = "";
            _salaryTimer = 0f;
            OnLieutenantsChanged?.Invoke();
        }
        public int RaidStrikes { get; private set; }
        public bool IsSuccessionOpen { get; private set; }
        public string SuccessionReason { get; private set; } = "";
        public int TotalSalariesPaid { get; private set; }
        public float SecondsToNextSalary => SalaryIntervalSeconds - _salaryTimer;
        /// <summary>Tahap 19: hari game yang sudah berlalu (siklus gaji).</summary>
        public int DaysElapsed { get; private set; }
        public int BetrayalCount { get; private set; }
        public int TotalStolenDirtyCash { get; private set; }
        public int TotalMissedSalaries { get; private set; }
        public string LastBetrayalMessage { get; private set; } = "";
        public BetrayalKind LastBetrayalKind { get; private set; }

        /// <summary>Loyalitas letnan 0..100 (belum direkrut = awal).</summary>
        public float LoyaltyOf(int index) =>
            _loyalty.TryGetValue(index, out float l)
                ? l : (_betrayedOnce.Contains(index)
                    ? RehireAfterBetrayalLoyalty : InitialLoyalty);
        /// <summary>Gaji terlewat beruntun letnan ini.</summary>
        public int MissedSalariesOf(int index) =>
            _missedSalaries.TryGetValue(index, out int m) ? m : 0;
        /// <summary>Detik terpapar zona heat tinggi tanpa istirahat.</summary>
        public float HeatExposureOf(int index) =>
            _heatExposure.TryGetValue(index, out float e) ? e : 0f;
        /// <summary>Direkrut tetapi tidak bertugas = sedang istirahat.</summary>
        public bool IsResting(int index) =>
            IsHired(index) && AssignedBuilding(index) == null;
        /// <summary>Bertugas saat heat global di zona berbahaya.</summary>
        public bool IsInHighHeat(int index)
        {
            var eco = EconomyAndHeatManager.Instance;
            return IsHired(index) && AssignedBuilding(index) != null &&
                   eco != null && eco.GlobalHeat >= HighHeatThreshold;
        }
        /// <summary>Rata-rata loyalitas letnan aktif (100 bila kosong).</summary>
        public float AverageLoyalty
        {
            get
            {
                if (_hired.Count == 0) return 100f;
                float sum = 0f;
                foreach (int i in _hired) sum += LoyaltyOf(i);
                return sum / _hired.Count;
            }
        }

        // ------------------------------------------ Tahap 34: XP & skill
        SkillSaveState EnsureSkillState(int index)
        {
            if (!_skills.TryGetValue(index, out var state))
            {
                state = new SkillSaveState { index = index };
                _skills[index] = state;
            }
            return state;
        }

        static bool ValidIndex(int index) =>
            index >= 0 && index < Definitions.Length;

        public int LevelOf(int index) =>
            ValidIndex(index) && _skills.TryGetValue(index, out var st)
                ? st.level : 1;
        public float ExperienceOf(int index) =>
            ValidIndex(index) && _skills.TryGetValue(index, out var st)
                ? st.xp : 0f;
        public int SkillPointsOf(int index) =>
            ValidIndex(index) && _skills.TryGetValue(index, out var st)
                ? st.skillPoints : 1;
        public int XpToNextLevelOf(int index) =>
            XpRequiredForLevel(LevelOf(index));
        public float XpProgress01(int index)
        {
            int need = XpToNextLevelOf(index);
            return need <= 0 ? 1f
                : Mathf.Clamp01(ExperienceOf(index) / need);
        }

        public int SkillTierOf(int index, LieutenantSkillBranch branch)
        {
            if (!ValidIndex(index) ||
                !_skills.TryGetValue(index, out var st)) return 0;
            return branch == LieutenantSkillBranch.Smuggler
                    ? st.smugglerTier :
                   branch == LieutenantSkillBranch.Enforcer
                    ? st.enforcerTier :
                   branch == LieutenantSkillBranch.Negotiator
                    ? st.negotiatorTier : 0;
        }

        public int SkillPointsSpentOf(int index) =>
            SkillTierOf(index, LieutenantSkillBranch.Smuggler) +
            SkillTierOf(index, LieutenantSkillBranch.Enforcer) +
            SkillTierOf(index, LieutenantSkillBranch.Negotiator);

        /// <summary>Cabang dengan tier tertinggi (seri = urutan cabang).</summary>
        public LieutenantSkillBranch SpecializationOf(int index)
        {
            var best = LieutenantSkillBranch.None;
            int bestTier = 0;
            foreach (var branch in new[]
                     { LieutenantSkillBranch.Smuggler,
                       LieutenantSkillBranch.Enforcer,
                       LieutenantSkillBranch.Negotiator })
            {
                int tier = SkillTierOf(index, branch);
                if (tier > bestTier) { bestTier = tier; best = branch; }
            }
            return best;
        }

        public string SpecializationNameOf(int index)
        {
            var branch = SpecializationOf(index);
            return branch == LieutenantSkillBranch.None
                ? BranchName(branch)
                : BranchName(branch) + " T" +
                  SkillTierOf(index, branch);
        }

        /// <summary>
        /// Beri XP ke letnan direkrut / Capo. Naik level memberi
        /// +1 poin skill. Return jumlah level yang naik.
        /// </summary>
        public int GrantExperience(int index, float amount, string reason)
        {
            if (!ValidIndex(index) || amount <= 0f ||
                (!IsHired(index) && !IsCapo(index))) return 0;
            var state = EnsureSkillState(index);
            if (state.level >= MaxLieutenantLevel)
            { state.xp = 0f; return 0; }
            state.xp += amount;
            int gained = 0;
            while (state.level < MaxLieutenantLevel &&
                   state.xp >= XpRequiredForLevel(state.level))
            {
                state.xp -= XpRequiredForLevel(state.level);
                state.level++;
                state.skillPoints++;
                gained++;
                Debug.Log("LETNAN_LEVEL_UP id=" + Definitions[index].id +
                          " nama=" + Definitions[index].name +
                          " level=" + state.level +
                          " poinSkill=" + state.skillPoints +
                          " sebab=" + reason);
                OnLevelUp?.Invoke(index, state.level);
            }
            if (state.level >= MaxLieutenantLevel) state.xp = 0f;
            if (amount >= 5f || gained > 0)
            {
                Debug.Log("LETNAN_XP id=" + Definitions[index].id +
                          " +" + amount.ToString("F0") +
                          " sebab=" + reason +
                          " level=" + state.level +
                          " xp=" + state.xp.ToString("F0") + "/" +
                          XpToNextLevelOf(index) +
                          " poin=" + state.skillPoints);
                OnLieutenantsChanged?.Invoke();
            }
            return gained;
        }

        public bool CanUnlockSkill(int index,
            LieutenantSkillBranch branch, int tier, out string reason)
        {
            reason = "";
            if (!ValidIndex(index)) { reason = "tidak ada"; return false; }
            if (!IsHired(index) && !IsCapo(index))
            { reason = "rekrut dulu"; return false; }
            if (tier < 1 || tier > SkillTiersPerBranch ||
                branch == LieutenantSkillBranch.None)
            { reason = "skill tidak ada"; return false; }
            int current = SkillTierOf(index, branch);
            if (current >= tier) { reason = "sudah terbuka"; return false; }
            if (current != tier - 1)
            { reason = "buka tier " + (tier - 1) + " dulu"; return false; }
            if (SkillPointsOf(index) <= 0)
            { reason = "poin habis, naik level"; return false; }
            return true;
        }

        /// <summary>Buka tier berikutnya satu cabang (1 poin skill).</summary>
        public bool TryUnlockSkill(int index,
            LieutenantSkillBranch branch, int tier)
        {
            if (!CanUnlockSkill(index, branch, tier, out string reason))
            {
                Debug.Log("LETNAN_SKILL_GAGAL id=" +
                          (ValidIndex(index) ? Definitions[index].id : "?") +
                          " cabang=" + branch + " tier=" + tier +
                          " alasan=" + reason);
                return false;
            }
            var state = EnsureSkillState(index);
            state.skillPoints--;
            if (branch == LieutenantSkillBranch.Smuggler)
                state.smugglerTier = tier;
            else if (branch == LieutenantSkillBranch.Enforcer)
                state.enforcerTier = tier;
            else state.negotiatorTier = tier;
            var def = SkillAt(branch, tier);
            Debug.Log("LETNAN_SKILL_OK id=" + Definitions[index].id +
                      " nama=" + Definitions[index].name +
                      " cabang=" + branch + " tier=" + tier +
                      " skill=" + (def != null ? def.name : "?") +
                      " poinSisa=" + state.skillPoints +
                      " spesialisasi=" + SpecializationNameOf(index));
            OnLieutenantsChanged?.Invoke();
            return true;
        }

        /// <summary>Atur ulang semua skill letnan ($500, poin kembali).</summary>
        public bool TryRespecSkills(int index)
        {
            if (!ValidIndex(index) ||
                (!IsHired(index) && !IsCapo(index)) ||
                SkillPointsSpentOf(index) <= 0) return false;
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null || !eco.TrySpendCleanCash(RespecCost))
                return false;
            var state = EnsureSkillState(index);
            state.skillPoints += SkillPointsSpentOf(index);
            state.smugglerTier = state.enforcerTier =
                state.negotiatorTier = 0;
            Debug.Log("LETNAN_SKILL_RESPEC id=" + Definitions[index].id +
                      " biaya=" + RespecCost +
                      " poinKembali=" + state.skillPoints);
            OnLieutenantsChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Indeks letnan aktif (bertugas / Capo) dengan tier cabang
        /// tertinggi; -1 bila tidak ada. Efek skill memakai yang
        /// terbaik ini, tidak menumpuk antar-letnan.
        /// </summary>
        public int BestActiveSkillLieutenant(LieutenantSkillBranch branch)
        {
            int best = -1, bestTier = 0;
            if (_capoIndex >= 0)
            {
                bestTier = SkillTierOf(_capoIndex, branch);
                if (bestTier > 0) best = _capoIndex;
            }
            foreach (int i in _hired)
            {
                if (AssignedBuilding(i) == null) continue;
                int tier = SkillTierOf(i, branch);
                if (tier > bestTier) { bestTier = tier; best = i; }
            }
            return best;
        }

        public int BestActiveSkillTier(LieutenantSkillBranch branch)
        {
            int i = BestActiveSkillLieutenant(branch);
            return i >= 0 ? SkillTierOf(i, branch) : 0;
        }

        // Efek nyata cabang (tier terbaik yang bertugas / Capo).
        public int SmugglerCheckpointRatingBonus =>
            BestActiveSkillTier(LieutenantSkillBranch.Smuggler) * 15;
        public float SmugglerSeizureMultiplier
        {
            get
            {
                int tier = BestActiveSkillTier(
                    LieutenantSkillBranch.Smuggler);
                return tier >= 3 ? 0.40f : tier == 2 ? 0.70f : 1f;
            }
        }
        public bool SmugglerPreventsAmbush =>
            BestActiveSkillTier(LieutenantSkillBranch.Smuggler) >= 3;

        /// <summary>
        /// Pengali pertahanan bangunan ini: Enforcer-skill yang
        /// bertugas di sini (atau Capo) +10% per tier, maks +30%.
        /// </summary>
        public float DefensePowerMultiplier(BuildingBase building)
        {
            int tier = _capoIndex >= 0
                ? SkillTierOf(_capoIndex, LieutenantSkillBranch.Enforcer)
                : 0;
            int at = LieutenantAt(building);
            if (at >= 0)
                tier = Mathf.Max(tier, SkillTierOf(
                    at, LieutenantSkillBranch.Enforcer));
            return 1f + 0.10f * tier;
        }

        /// <summary>Pengali pertahanan regu letnan ini (diplomasi).</summary>
        public float SquadDefenseMultiplier(int index) =>
            1f + 0.10f * SkillTierOf(
                index, LieutenantSkillBranch.Enforcer);

        /// <summary>Diskon Negotiator aktif: 0 / 12% / 24% / 35%.</summary>
        public float NegotiatorDiscount
        {
            get
            {
                int tier = BestActiveSkillTier(
                    LieutenantSkillBranch.Negotiator);
                return tier >= 3 ? 0.35f :
                       tier == 2 ? 0.24f :
                       tier == 1 ? 0.12f : 0f;
            }
        }
        public float BribeCostMultiplier => 1f - NegotiatorDiscount;
        public float UpkeepCostMultiplier => 1f - NegotiatorDiscount;
        /// <summary>Biaya suap sesudah diskon Negotiator (min $1).</summary>
        public int ApplyBribeDiscount(int baseCost) =>
            Mathf.Max(1, Mathf.RoundToInt(baseCost * BribeCostMultiplier));
        /// <summary>Biaya upkeep sesudah diskon Negotiator (min $1).</summary>
        public int ApplyUpkeepDiscount(int baseCost) =>
            baseCost <= 0 ? 0
            : Mathf.Max(1, Mathf.RoundToInt(
                baseCost * UpkeepCostMultiplier));

        /// <summary>Ekspor progres semua letnan untuk save JSON.</summary>
        public List<SkillSaveState> ExportSkillStates()
        {
            var list = new List<SkillSaveState>();
            for (int i = 0; i < Definitions.Length; i++)
            {
                if (!_skills.TryGetValue(i, out var st)) continue;
                list.Add(new SkillSaveState
                {
                    index = i, level = st.level, xp = st.xp,
                    skillPoints = st.skillPoints,
                    smugglerTier = st.smugglerTier,
                    enforcerTier = st.enforcerTier,
                    negotiatorTier = st.negotiatorTier,
                });
            }
            return list;
        }

        /// <summary>
        /// Pulihkan progres dari save JSON. Data kosong/null
        /// (save lama) tidak menghapus progres yang sedang jalan.
        /// </summary>
        public void RestoreSkillStates(
            IEnumerable<SkillSaveState> states)
        {
            if (states == null) return;
            bool any = false;
            foreach (var st in states)
            {
                if (st == null || !ValidIndex(st.index)) continue;
                any = true;
                var clean = EnsureSkillState(st.index);
                clean.level = Mathf.Clamp(
                    st.level, 1, MaxLieutenantLevel);
                clean.xp = clean.level >= MaxLieutenantLevel ? 0f
                    : Mathf.Clamp(st.xp, 0f,
                        XpRequiredForLevel(clean.level) - 1f);
                clean.smugglerTier = Mathf.Clamp(
                    st.smugglerTier, 0, SkillTiersPerBranch);
                clean.enforcerTier = Mathf.Clamp(
                    st.enforcerTier, 0, SkillTiersPerBranch);
                clean.negotiatorTier = Mathf.Clamp(
                    st.negotiatorTier, 0, SkillTiersPerBranch);
                // Poin tidak boleh melebihi hak levelnya.
                int earned = clean.level; // 1 awal + 1/level naik
                int spent = clean.smugglerTier + clean.enforcerTier +
                            clean.negotiatorTier;
                clean.skillPoints = Mathf.Clamp(
                    st.skillPoints, 0, Mathf.Max(0, earned - spent));
            }
            if (any) OnLieutenantsChanged?.Invoke();
        }

        /// <summary>Reset progres XP/skill (game baru / perekam).</summary>
        public void ResetSkills()
        {
            _skills.Clear();
            OnLieutenantsChanged?.Invoke();
        }

        /// <summary>Dipicu saat rekrut/tugas/gaji/capo berubah (UI dengar).</summary>
        public event Action OnLieutenantsChanged;
        /// <summary>Tahap 34: letnan naik level (indeks, level baru).</summary>
        public event Action<int, int> OnLevelUp;
        /// <summary>Dipicu saat suksesi wajib dibuka (UI tampilkan layar).</summary>
        public event Action OnSuccessionRequired;
        /// <summary>Tahap 19: pengkhianatan (indeks, jenis, $ dicuri / heat).</summary>
        public event Action<int, BetrayalKind, int> OnBetrayal;

        float _salaryTimer;
        bool _initialized;
        bool _subscribed;

        void Awake() => Init();

        /// <summary>Inisialisasi singleton (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            if (_initialized) { Subscribe(); return; }
            _initialized = true;
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                return;
            }
            Instance = this;
            Subscribe();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return;
            eco.OnPoliceRaid += HandlePoliceRaid;
            _subscribed = true;
        }

        void OnDestroy()
        {
            if (_subscribed && EconomyAndHeatManager.Instance != null)
                EconomyAndHeatManager.Instance.OnPoliceRaid -= HandlePoliceRaid;
            if (Instance == this) Instance = null;
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>
        /// Majukan timer gaji. Di game dipanggil Update; perekam preview
        /// memanggilnya dipercepat. Berhenti saat layar suksesi terbuka.
        /// </summary>
        float _loyaltyUiTimer;

        public void Tick(float deltaTime)
        {
            Subscribe();
            if (IsSuccessionOpen || deltaTime <= 0f) return;
            // Tahap 34: XP bertugas/istirahat/Capo berjalan terus.
            foreach (int i in new List<int>(_hired))
                GrantExperience(i,
                    (AssignedBuilding(i) != null
                        ? DutyXpPerSecond : RestXpPerSecond) * deltaTime,
                    "bertugas");
            if (_capoIndex >= 0)
                GrantExperience(_capoIndex,
                    CapoXpPerSecond * deltaTime, "capo");
            if (_hired.Count == 0) return;
            TickLoyalty(deltaTime);
            _salaryTimer += deltaTime;
            while (_salaryTimer >= SalaryIntervalSeconds)
            {
                _salaryTimer -= SalaryIntervalSeconds;
                PaySalaries();
                if (_hired.Count == 0) { _salaryTimer = 0f; break; }
            }
            // UI cukup disegarkan 4x/detik untuk bar loyalitas.
            _loyaltyUiTimer += deltaTime;
            if (_loyaltyUiTimer >= 0.25f)
            {
                _loyaltyUiTimer = 0f;
                OnLieutenantsChanged?.Invoke();
            }
        }

        /// <summary>
        /// Tahap 19: dinamika loyalitas harian. Zona heat tinggi
        /// menguras loyalitas letnan bertugas; istirahat (lepas
        /// tugas) memulihkannya paling cepat; tugas tenang pulih
        /// perlahan. Loyalitas menyentuh 0 = pengkhianatan.
        /// </summary>
        void TickLoyalty(float deltaTime)
        {
            var eco = EconomyAndHeatManager.Instance;
            float heat = eco != null ? eco.GlobalHeat : 0f;
            var betrayers = new List<int>();
            foreach (int i in new List<int>(_hired))
            {
                bool assigned = AssignedBuilding(i) != null;
                if (assigned && heat >= HighHeatThreshold)
                {
                    _heatExposure[i] = HeatExposureOf(i) + deltaTime;
                    _loyalty[i] = LoyaltyOf(i) -
                        HeatLoyaltyDrainPerSecond * deltaTime;
                }
                else if (!assigned)
                {
                    _heatExposure[i] = Mathf.Max(0f,
                        HeatExposureOf(i) - deltaTime * 2f);
                    _loyalty[i] = LoyaltyOf(i) +
                        RestLoyaltyGainPerSecond * deltaTime;
                }
                else
                {
                    _heatExposure[i] = Mathf.Max(0f,
                        HeatExposureOf(i) - deltaTime);
                    _loyalty[i] = LoyaltyOf(i) +
                        CalmDutyLoyaltyGainPerSecond * deltaTime;
                }
                _loyalty[i] = Mathf.Clamp(_loyalty[i], 0f, 100f);
                if (_loyalty[i] <= LowLoyaltyWarning &&
                    _loyalty[i] > 0f && _lowLoyaltyWarned.Add(i))
                    Debug.Log("LETNAN_LOYALITAS_RENDAH id=" +
                              Definitions[i].id + " loyalitas=" +
                              _loyalty[i].ToString("F0") +
                              "% istirahatkan/bayar gajinya!");
                if (_loyalty[i] > LowLoyaltyWarning + 10f)
                    _lowLoyaltyWarned.Remove(i);
                if (_loyalty[i] <= 0f) betrayers.Add(i);
            }
            foreach (int i in betrayers)
                if (IsHired(i)) TriggerBetrayal(i, "zona heat tinggi");
        }

        // ---------------------------------------------------------- rekrut
        public bool IsHired(int index) => _hired.Contains(index);
        public bool IsCapo(int index) => index == _capoIndex;

        /// <summary>
        /// Tahap 30: maksimum letnan aktif (dasar 4, naik lewat
        /// aset mewah BankLoanLuxurySystem sampai 8). Tanpa sistem
        /// bank terpasang tidak ada batas selain daftar letnan.
        /// </summary>
        public int MaxActiveLieutenants =>
            BankLoanLuxurySystem.Instance != null
                ? BankLoanLuxurySystem.Instance.MaxLieutenants
                : Definitions.Length;

        public bool CanHire(int index, out string reason)
        {
            reason = "";
            if (index < 0 || index >= Definitions.Length) { reason = "tidak ada"; return false; }
            if (IsCapo(index)) { reason = "sudah jadi Capo"; return false; }
            if (IsHired(index)) { reason = "sudah direkrut"; return false; }
            // Tahap 30: slot letnan penuh — beli aset mewah dulu.
            if (HiredCount >= MaxActiveLieutenants)
            {
                reason = "slot letnan penuh (" + HiredCount + "/" +
                         MaxActiveLieutenants +
                         ") — beli aset mewah di panel BANK";
                return false;
            }
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null || eco.CleanCash < Definitions[index].hireCost)
            { reason = "CleanCash kurang"; return false; }
            return true;
        }

        /// <summary>Rekrut letnan dengan CleanCash. False bila tidak bisa.</summary>
        public bool TryHire(int index)
        {
            if (!CanHire(index, out string reason))
            {
                Debug.Log("LETNAN_REKRUT_GAGAL index=" + index + " alasan=" + reason);
                return false;
            }
            var def = Definitions[index];
            if (!EconomyAndHeatManager.Instance.TrySpendCleanCash(def.hireCost))
                return false;
            _hired.Add(index);
            EnsureSkillState(index); // Tahap 34: progres lama dipertahankan
            _loyalty[index] = _betrayedOnce.Contains(index)
                ? RehireAfterBetrayalLoyalty : InitialLoyalty;
            _missedSalaries[index] = 0;
            _heatExposure[index] = 0f;
            _lowLoyaltyWarned.Remove(index);
            Debug.Log("LETNAN_REKRUT_OK id=" + def.id + " nama=" + def.name +
                      " biaya=" + def.hireCost + " gajiHarian=" +
                      def.dailySalary + " loyalitasAwal=" +
                      _loyalty[index].ToString("F0") +
                      "% level=" + LevelOf(index) +
                      " poinSkill=" + SkillPointsOf(index) +
                      " spesialisasi=" + SpecializationNameOf(index) +
                      " total=" + _hired.Count);
            OnLieutenantsChanged?.Invoke();
            return true;
        }

        // ---------------------------------------------------------- tugas
        /// <summary>Bangunan tempat letnan bertugas (null = belum ditugaskan).</summary>
        public BuildingBase AssignedBuilding(int index) =>
            _assignment.TryGetValue(index, out BuildingBase b) ? b : null;

        /// <summary>Indeks letnan yang bertugas di bangunan ini (-1 = kosong).</summary>
        public int LieutenantAt(BuildingBase building)
        {
            if (building == null) return -1;
            foreach (var pair in _assignment)
                if (pair.Value == building) return pair.Key;
            return -1;
        }

        /// <summary>
        /// Tugaskan letnan rekrutan ke bangunan. Letnan lama di bangunan
        /// itu kembali menganggur. False bila belum direkrut / bangunan null.
        /// </summary>
        public bool TryAssign(int index, BuildingBase building)
        {
            if (!IsHired(index) || building == null) return false;
            int previous = LieutenantAt(building);
            if (previous >= 0 && previous != index) _assignment.Remove(previous);
            _assignment[index] = building;
            Debug.Log("LETNAN_TUGAS_OK id=" + Definitions[index].id +
                      " bangunan=" + building.buildingName +
                      (previous >= 0 && previous != index
                          ? " menggantikan=" + Definitions[previous].id : ""));
            OnLieutenantsChanged?.Invoke();
            return true;
        }

        /// <summary>Lepas letnan dari bangunannya (tetap direkrut).</summary>
        public bool Unassign(int index)
        {
            if (!_assignment.Remove(index)) return false;
            _heatExposure[index] = 0f; // mulai istirahat: loyalitas pulih
            Debug.Log("LETNAN_LEPAS_OK id=" + Definitions[index].id +
                      " istirahat loyalitas=" +
                      LoyaltyOf(index).ToString("F0") + "%");
            OnLieutenantsChanged?.Invoke();
            return true;
        }

        // ---------------------------------------------------------- gaji
        public int TotalSalaryPerMinute
        {
            get
            {
                int total = 0;
                foreach (int i in _hired) total += Definitions[i].salaryPerMinute;
                return total;
            }
        }

        /// <summary>Gaji harian letnan ini sesudah diskon Negotiator.</summary>
        public int DailySalaryOf(int index) => ValidIndex(index)
            ? ApplyUpkeepDiscount(Definitions[index].dailySalary) : 0;

        /// <summary>Total gaji harian (upkeep) sesudah diskon Negotiator.</summary>
        public int TotalDailySalary
        {
            get
            {
                int total = 0;
                foreach (int i in _hired) total += DailySalaryOf(i);
                return total;
            }
        }

        void PaySalaries()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return;
            DaysElapsed++;
            // Yang loyalitasnya paling rendah dibayar duluan agar
            // yang paling berisiko berkhianat terselamatkan dulu;
            // sisanya yang tidak terbayar kehilangan loyalitas.
            var order = new List<int>(_hired);
            order.Sort((a, b) => LoyaltyOf(a).CompareTo(LoyaltyOf(b)));
            int paidTotal = 0, paidCount = 0;
            var betrayers = new List<int>();
            foreach (int i in order)
            {
                // Tahap 34: upkeep gaji kena diskon Negotiator.
                int salary = DailySalaryOf(i);
                if (eco.TrySpendCleanCash(salary, LedgerCategory.Salaries))
                {
                    paidTotal += salary;
                    paidCount++;
                    _missedSalaries[i] = 0;
                    _loyalty[i] = Mathf.Clamp(LoyaltyOf(i) +
                        PaidSalaryLoyaltyGain, 0f, 100f);
                    GrantExperience(i, SalaryPaidXp, "gaji terbayar");
                }
                else
                {
                    _missedSalaries[i] = MissedSalariesOf(i) + 1;
                    TotalMissedSalaries++;
                    _loyalty[i] = Mathf.Clamp(LoyaltyOf(i) -
                        MissedSalaryLoyaltyLoss, 0f, 100f);
                    Debug.Log("LETNAN_GAJI_TELAT id=" + Definitions[i].id +
                              " nama=" + Definitions[i].name +
                              " gajiHarian=" + salary +
                              " telatBeruntun=" + _missedSalaries[i] +
                              " loyalitas=" +
                              _loyalty[i].ToString("F0") + "%");
                    if (_loyalty[i] <= 0f) betrayers.Add(i);
                }
            }
            TotalSalariesPaid += paidTotal;
            Debug.Log("LETNAN_GAJI_HARIAN hari=" + DaysElapsed +
                      " terbayar=" + paidCount + "/" + order.Count +
                      " total=" + paidTotal +
                      " cleanSisa=" + eco.CleanCash +
                      " loyalitasRata=" +
                      AverageLoyalty.ToString("F0") + "%" +
                      " diskonNegotiator=" +
                      (NegotiatorDiscount * 100f).ToString("F0") + "%");
            foreach (int i in betrayers)
                if (IsHired(i)) TriggerBetrayal(i, "gaji tidak dibayar");
            OnLieutenantsChanged?.Invoke();
        }

        /// <summary>
        /// Tahap 19: loyalitas 0% — letnan berkhianat dan kabur.
        /// Bila DirtyCash total cukup besar ia mencurinya (25%,
        /// maks $3.000, diambil dari brankas tas uang dulu baru
        /// saldo global); bila tidak, ia membocorkan lokasi
        /// bangunan ke polisi (heat +30, bisa memicu raid).
        /// </summary>
        void TriggerBetrayal(int index, string cause)
        {
            var def = Definitions[index];
            var eco = EconomyAndHeatManager.Instance;
            var assigned = AssignedBuilding(index);
            _assignment.Remove(index);
            _hired.Remove(index);
            _loyalty.Remove(index);
            _missedSalaries.Remove(index);
            _heatExposure.Remove(index);
            _lowLoyaltyWarned.Remove(index);
            _betrayedOnce.Add(index);
            BetrayalCount++;

            int totalDirty = eco != null ? eco.TotalDirtyCash : 0;
            BetrayalKind kind;
            int amount;
            if (eco != null && totalDirty >= 500)
            {
                kind = BetrayalKind.StealDirtyCash;
                amount = Mathf.Clamp(
                    Mathf.RoundToInt(totalDirty * 0.25f), 500, 3000);
                amount = Mathf.Min(amount, totalDirty);
                int remaining = amount;
                foreach (BuildingBase b in eco.Buildings)
                {
                    if (remaining <= 0) break;
                    if (b == null) continue;
                    var vault = b.GetComponent<CashVault>();
                    if (vault != null)
                        remaining -= vault.TakeCash(remaining);
                }
                if (remaining > 0)
                    remaining -= eco.TakeDirtyCash(remaining);
                amount -= remaining; // yang benar-benar berhasil dicuri
                TotalStolenDirtyCash += amount;
                LastBetrayalMessage = def.name + " BERKHIANAT (" + cause +
                    ")! Kabur mencuri DirtyCash $" +
                    amount.ToString("N0") + " dari brankas.";
            }
            else
            {
                kind = BetrayalKind.LeakToPolice;
                amount = Mathf.RoundToInt(LeakHeatAdded);
                LastBetrayalMessage = def.name + " BERKHIANAT (" + cause +
                    ")! Membocorkan lokasi " +
                    (assigned != null ? assigned.buildingName
                                      : "bangunan kartel") +
                    " ke polisi — heat +" + amount + "!";
            }
            LastBetrayalKind = kind;
            Debug.Log("LETNAN_PENGKHIANATAN id=" + def.id +
                      " nama=" + def.name + " sebab=" + cause +
                      " jenis=" + kind + " jumlah=" + amount +
                      " totalPengkhianatan=" + BetrayalCount +
                      " letnanSisa=" + _hired.Count);
            OnBetrayal?.Invoke(index, kind, amount);
            OnLieutenantsChanged?.Invoke();
            // Heat bocoran diterapkan terakhir: raid/suksesi yang
            // mungkin terpicu tidak mengganggu pencatatan di atas.
            if (kind == BetrayalKind.LeakToPolice && eco != null)
                eco.AddHeat(LeakHeatAdded);
        }

        // ------------------------------------------------- raid & suksesi
        void HandlePoliceRaid(BuildingBase target)
        {
            RaidStrikes++;
            bool captured = !EnforcerOnDuty &&
                UnityEngine.Random.value < CapoCaptureChancePerRaid;
            Debug.Log("LETNAN_RAID strikes=" + RaidStrikes + "/" +
                      RaidsBeforeSuccession + " capo=" + CapoName +
                      " enforcerBertugas=" + EnforcerOnDuty +
                      " capoDitangkap=" + captured);
            OnLieutenantsChanged?.Invoke();
            if (captured)
                BeginSuccession("Raid federal menangkap " + CapoName + "!");
            else if (RaidStrikes >= RaidsBeforeSuccession)
                BeginSuccession("Heat menyentuh 100 tiga kali — " +
                                CapoName + " harus turun!");
        }

        /// <summary>
        /// Buka suksesi: game pause sampai letnan aktif dipromosikan.
        /// Juga bisa dipanggil paksa (mis. perekam / event federal).
        /// </summary>
        public void BeginSuccession(string reason)
        {
            if (IsSuccessionOpen) return;
            IsSuccessionOpen = true;
            SuccessionReason = reason;
            // Tahap 31: pause paksa tanpa menghapus pilihan
            // kecepatan pemain (pulih sesudah suksesi).
            if (TimeControlAnalyticsSystem.Instance != null)
                TimeControlAnalyticsSystem.Instance.SetForcedPause(true);
            else if (Application.isPlaying) Time.timeScale = 0f;
            Debug.Log("SUKSESI_MULAI alasan=" + reason +
                      " kandidat=" + _hired.Count + " capoLama=" + CapoName);
            OnSuccessionRequired?.Invoke();
            OnLieutenantsChanged?.Invoke();
        }

        /// <summary>
        /// Promosikan letnan aktif menjadi Capo baru: lepas dari tugas &
        /// daftar letnan, trait-nya berlaku se-kerajaan, game lanjut.
        /// </summary>
        public bool TryPromoteToCapo(int index)
        {
            if (!IsSuccessionOpen || !IsHired(index)) return false;
            string oldCapo = CapoName;
            _assignment.Remove(index);
            _hired.Remove(index);
            _loyalty.Remove(index);
            _missedSalaries.Remove(index);
            _heatExposure.Remove(index);
            _capoIndex = index;
            RaidStrikes = 0;
            IsSuccessionOpen = false;
            SuccessionReason = "";
            if (TimeControlAnalyticsSystem.Instance != null)
                TimeControlAnalyticsSystem.Instance.SetForcedPause(false);
            else if (Application.isPlaying) Time.timeScale = 1f;
            Debug.Log("SUKSESI_OK capoBaru=" + CapoName + " capoLama=" + oldCapo +
                      " trait=" + Definitions[index].trait +
                      " letnanSisa=" + _hired.Count);
            OnLieutenantsChanged?.Invoke();
            return true;
        }

        // ------------------------------------------------------ efek nyata
        bool TraitAt(BuildingBase building, LieutenantTrait trait)
        {
            int i = LieutenantAt(building);
            return i >= 0 && Definitions[i].trait == trait;
        }

        /// <summary>Trait Capo berlaku se-kerajaan (pengganti tugas).</summary>
        bool CapoHas(LieutenantTrait trait) =>
            _capoIndex >= 0 && Definitions[_capoIndex].trait == trait;

        bool TraitActive(BuildingBase building, LieutenantTrait trait) =>
            TraitAt(building, trait) || CapoHas(trait);

        /// <summary>Ada Enforcer bertugas di bangunan mana pun / jadi Capo.</summary>
        public bool EnforcerOnDuty
        {
            get
            {
                if (CapoHas(LieutenantTrait.Enforcer)) return true;
                foreach (var pair in _assignment)
                    if (pair.Value != null &&
                        Definitions[pair.Key].trait == LieutenantTrait.Enforcer)
                        return true;
                return false;
            }
        }

        /// <summary>Bangunan ini dijaga Enforcer: tidak dipilih target raid.</summary>
        public bool IsRaidProtected(BuildingBase building) =>
            TraitAt(building, LieutenantTrait.Enforcer);

        /// <summary>Pengali durasi tutup raid (Enforcer bertugas: 0,5).</summary>
        public float RaidDurationMultiplier => EnforcerOnDuty ? 0.5f : 1f;

        /// <summary>Pengali kecepatan produksi bangunan ini.</summary>
        public float ProductionSpeedMultiplier(BuildingBase building)
        {
            float mult = 1f;
            if (building is ProductionBuilding p)
            {
                if (p.inputKind == GoodsKind.None &&
                    TraitActive(building, LieutenantTrait.Agronomist))
                    mult *= 1f / 0.70f; // interval Farm -30%
                if (p.inputKind != GoodsKind.None &&
                    TraitActive(building, LieutenantTrait.Chemist))
                    mult *= 1f / 0.75f; // interval Lab -25%
            }
            if (TraitActive(building, LieutenantTrait.Engineer)) mult *= 1.15f;
            return mult;
        }

        /// <summary>Barang ekstra per siklus Lab (Chemist: +1).</summary>
        public int ProductionBonusGoods(BuildingBase building) =>
            building is ProductionBuilding p &&
            p.inputKind != GoodsKind.None &&
            TraitActive(building, LieutenantTrait.Chemist) ? 1 : 0;

        /// <summary>Pengali kapasitas bangunan (Engineer/Logistician).</summary>
        public float CapacityMultiplier(BuildingBase building)
        {
            float mult = 1f;
            if (TraitActive(building, LieutenantTrait.Engineer)) mult *= 1.3f;
            if (building is WarehouseBuilding &&
                TraitActive(building, LieutenantTrait.Logistician)) mult *= 1.5f;
            return mult;
        }

        /// <summary>Bonus rate konversi laundering (Accountant: +0,15).</summary>
        public float LaunderRateBonus(BuildingBase building) =>
            TraitActive(building, LieutenantTrait.Accountant) ? 0.15f : 0f;

        /// <summary>Pengali jumlah cuci per siklus (Accountant/Engineer).</summary>
        public float LaunderAmountMultiplier(BuildingBase building)
        {
            float mult = 1f;
            if (TraitActive(building, LieutenantTrait.Accountant)) mult *= 1.25f;
            if (TraitActive(building, LieutenantTrait.Engineer)) mult *= 1.3f;
            return mult;
        }

        /// <summary>Pengali harga ekspor (Smuggler: 1,3).</summary>
        public float ExportPriceMultiplier(BuildingBase building) =>
            TraitActive(building, LieutenantTrait.Smuggler) ? 1.3f : 1f;

        /// <summary>Pengali heat dari bangunan ini (Lawyer: 0,5).</summary>
        public float HeatMultiplier(BuildingBase building) =>
            TraitActive(building, LieutenantTrait.Lawyer) ? 0.5f : 1f;

        /// <summary>Pengali kecepatan kurir (Logistician bertugas: 1,15).</summary>
        public float CourierSpeedMultiplier
        {
            get
            {
                if (CapoHas(LieutenantTrait.Logistician)) return 1.15f;
                foreach (var pair in _assignment)
                    if (pair.Value != null &&
                        Definitions[pair.Key].trait == LieutenantTrait.Logistician)
                        return 1.15f;
                return 1f;
            }
        }
    }
}
