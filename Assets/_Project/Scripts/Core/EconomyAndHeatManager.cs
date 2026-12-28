using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>
    /// Singleton ekonomi & heat:
    /// - CleanCash mulai 5000, DirtyCash mulai 0, GlobalHeat 0..100.
    /// - Heat mencapai 100 -> raid polisi: satu bangunan aktif acak
    ///   dinonaktifkan 15 detik, heat reset ke 35.
    /// - Tahap 20: di samping heat lokal ada level Teror Nasional
    ///   0-5 bintang (TerrorScore 0..100). Heat yang dihasilkan
    ///   operasi ilegal menaikkan skor teror perlahan, raid
    ///   menaikkannya tajam, dan skor meluruh saat heat rendah.
    ///   Bintang menentukan respons negara (TerrorResponseSystem):
    ///   1-2 patroli polisi lokal, 3 van SWAT taktis, 4-5 helikopter
    ///   DEA federal yang memblokade jalan. Reputasi kartel (dari
    ///   kontrak ekspor dinamis) juga disimpan di sini.
    /// </summary>
    public class EconomyAndHeatManager : MonoBehaviour
    {
        public static EconomyAndHeatManager Instance { get; private set; }

        [Header("Awal")]
        [SerializeField] int startingCleanCash = 5000;

        [Header("Raid Polisi")]
        [Tooltip("Lama bangunan dinonaktifkan saat raid (detik).")]
        public float raidDisableDuration = 15f;
        [Tooltip("Heat setelah raid terjadi.")]
        public float heatAfterRaid = 35f;

        /// <summary>CleanCash awal Career/Hardcore (field scene).</summary>
        public int StartingCleanCash => startingCleanCash;

        public int CleanCash { get; private set; }
        public int DirtyCash { get; private set; }
        public float GlobalHeat { get; private set; }

        // ------------------------------------------ Tahap 20: teror nasional
        /// <summary>Ambang TerrorScore untuk bintang 1..5.</summary>
        public static readonly float[] TerrorStarThresholds =
            { 10f, 25f, 45f, 65f, 85f };
        /// <summary>Skor teror naik sekian per 1 poin heat dihasilkan.</summary>
        public const float TerrorPerHeat = 0.15f;
        /// <summary>Lonjakan skor teror tiap raid polisi terjadi.</summary>
        public const float TerrorPerRaid = 10f;
        /// <summary>Peluruhan skor teror/detik saat heat di bawah 40.</summary>
        public const float TerrorDecayCalm = 0.25f;
        /// <summary>Peluruhan skor teror/detik saat heat 40..69.</summary>
        public const float TerrorDecayWarm = 0.08f;

        /// <summary>Skor teror nasional 0..100 (di samping heat lokal).</summary>
        public float TerrorScore { get; private set; }
        /// <summary>Reputasi kartel (kontrak ekspor dinamis Tahap 20).</summary>
        public int Reputation { get; private set; }

        /// <summary>Level bintang teror nasional 0..5 dari TerrorScore.</summary>
        public int TerrorStars
        {
            get
            {
                int stars = 0;
                foreach (float t in TerrorStarThresholds)
                    if (TerrorScore >= t) stars++;
                return stars;
            }
        }

        /// <summary>Nama respons negara untuk level bintang sekarang.</summary>
        public string TerrorResponseName => TerrorStars switch
        {
            0 => "Aman",
            1 => "Patroli Polisi Lokal",
            2 => "Patroli Polisi Diperkuat",
            3 => "SWAT Taktis Dikerahkan",
            4 => "Helikopter DEA + Blokade Jalan",
            _ => "PERBURUAN FEDERAL DEA",
        };

        /// <summary>Dipicu saat bintang teror berubah (lama, baru).</summary>
        public event Action<int, int> OnTerrorStarsChanged;

        /// <summary>
        /// Tahap 18: DirtyCash fisik yang menumpuk di brankas semua
        /// bangunan terdaftar (Export Dock + Laundromat).
        /// </summary>
        public int TotalVaultCash
        {
            get
            {
                int sum = 0;
                foreach (BuildingBase b in _buildings)
                {
                    if (b == null) continue;
                    var vault = b.GetComponent<CashVault>();
                    if (vault != null) sum += vault.Stored;
                }
                return sum;
            }
        }

        /// <summary>
        /// Total DirtyCash pemain: saldo global + tas di brankas +
        /// tas yang sedang diantar konvoi (HUD menampilkan ini).
        /// </summary>
        public int TotalDirtyCash => DirtyCash + TotalVaultCash +
            (CashConvoySystem.Instance != null
                ? CashConvoySystem.Instance.InTransitCash : 0);

        /// <summary>Dipicu saat saldo/heat berubah (HUD mendengarkan ini).</summary>
        public event Action OnEconomyChanged;
        /// <summary>Dipicu saat raid polisi; argumen = bangunan yang ditutup (bisa null).</summary>
        public event Action<BuildingBase> OnPoliceRaid;

        readonly List<(BuildingBase building, float remaining)> _raidTimers =
            new List<(BuildingBase, float)>();

        readonly List<BuildingBase> _buildings = new List<BuildingBase>();

        /// <summary>Semua bangunan terpasang yang terdaftar.</summary>
        public IReadOnlyList<BuildingBase> Buildings => _buildings;

        /// <summary>Daftarkan bangunan saat placement (idempoten).</summary>
        public void RegisterBuilding(BuildingBase building)
        {
            if (building != null && !_buildings.Contains(building))
                _buildings.Add(building);
        }

        public void UnregisterBuilding(BuildingBase building) =>
            _buildings.Remove(building);

        /// <summary>Sisa waktu tutup bangunan yang sedang kena raid (detik).</summary>
        public float RaidSecondsRemaining
        {
            get
            {
                float max = 0f;
                foreach (var t in _raidTimers) max = Mathf.Max(max, t.remaining);
                return max;
            }
        }

        bool _initialized;

        void Awake() => Init();

        /// <summary>Inisialisasi singleton (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            Application.targetFrameRate = 60;
            if (_initialized) return;
            _initialized = true;

            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            CleanCash = startingCleanCash;
            DirtyCash = 0;
            GlobalHeat = 0f;
            TerrorScore = 0f;
            Reputation = 0;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update() => Tick(Time.deltaTime);

        float _terrorUiTimer;

        /// <summary>
        /// Majukan timer raid + peluruhan skor teror nasional.
        /// Di game dipanggil Update; perekam preview memanggilnya
        /// dipercepat agar 15 detik muat di video pendek.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            bool changed = false;
            for (int i = _raidTimers.Count - 1; i >= 0; i--)
            {
                var t = _raidTimers[i];
                t.remaining -= deltaTime;
                if (t.remaining <= 0f)
                {
                    if (t.building != null) t.building.SetRaidDisabled(false);
                    _raidTimers.RemoveAt(i);
                }
                else _raidTimers[i] = t;
                changed = true;
            }
            // Tahap 20: skor teror meluruh bila operasi sedang tenang;
            // heat tinggi (>=70) menahan peluruhan sepenuhnya.
            if (TerrorScore > 0f && GlobalHeat < 70f)
            {
                float decay = (GlobalHeat < 40f
                    ? TerrorDecayCalm : TerrorDecayWarm) * deltaTime;
                int starsBefore = TerrorStars;
                TerrorScore = Mathf.Max(0f, TerrorScore - decay);
                if (TerrorStars != starsBefore)
                {
                    Debug.Log("TEROR_BINTANG " + starsBefore + "->" +
                              TerrorStars + " skor=" +
                              TerrorScore.ToString("F1") +
                              " respons=" + TerrorResponseName);
                    OnTerrorStarsChanged?.Invoke(starsBefore, TerrorStars);
                    changed = true;
                }
                // Segarkan HUD berkala agar bar skor teror bergerak.
                _terrorUiTimer += deltaTime;
                if (_terrorUiTimer >= 0.5f)
                {
                    _terrorUiTimer = 0f;
                    changed = true;
                }
            }
            if (changed) OnEconomyChanged?.Invoke();
        }

        // -------------------------------------------------------------- uang
        /// <summary>Belanja uang bersih. False bila saldo tidak cukup.</summary>
        public bool TrySpendCleanCash(int amount) =>
            TrySpendCleanCash(amount, LedgerCategory.OtherExpenses);

        /// <summary>
        /// Tahap 23: belanja uang bersih dengan kategori buku harian
        /// (suap/gaji dicatat terpisah di Daily Ledger).
        /// </summary>
        public bool TrySpendCleanCash(int amount,
                                      LedgerCategory category)
        {
            if (amount < 0 || CleanCash < amount) return false;
            CleanCash -= amount;
            DailyLedgerManager.RecordIfPresent(category, amount);
            OnEconomyChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Game baru Career/Hardcore: saldo/heat/teror/reputasi
        /// kembali ke awal persis, apa pun sisa sesi sebelumnya
        /// (Sandbox/preview/save lama tidak boleh bocor).
        /// Sandbox mengisi ulang sesudah ini (TopUpSandbox).
        /// </summary>
        public void ResetForNewGame()
        {
            Init();
            CleanCash = startingCleanCash;
            DirtyCash = 0;
            GlobalHeat = 0f;
            TerrorScore = 0f;
            Reputation = 0;
            _raidTimers.Clear();
            OnEconomyChanged?.Invoke();
        }

        /// <summary>Tahap 14: pulihkan saldo/heat dari save JSON.</summary>
        public void RestoreState(int clean, int dirty, float heat)
        {
            CleanCash = Mathf.Max(0, clean);
            DirtyCash = Mathf.Max(0, dirty);
            GlobalHeat = Mathf.Clamp(heat, 0f, 99.9f);
            OnEconomyChanged?.Invoke();
        }

        public void AddCleanCash(int amount) =>
            AddCleanCash(amount, LedgerCategory.OtherIncome);

        /// <summary>
        /// Tahap 23: tambah CleanCash dengan kategori buku harian
        /// (pendapatan legal dicatat terpisah dari lain-lain).
        /// </summary>
        public void AddCleanCash(int amount, LedgerCategory category)
        {
            int before = CleanCash;
            CleanCash = Mathf.Max(0, CleanCash + amount);
            if (CleanCash > before)
                DailyLedgerManager.RecordIfPresent(
                    category, CleanCash - before);
            OnEconomyChanged?.Invoke();
        }

        /// <summary>
        /// Tahap 19: ambil DirtyCash global (dicuri letnan
        /// pengkhianat). Mengembalikan jumlah yang benar-benar diambil.
        /// </summary>
        public int TakeDirtyCash(int amount)
        {
            int taken = Mathf.Clamp(amount, 0, DirtyCash);
            DirtyCash -= taken;
            if (taken > 0) OnEconomyChanged?.Invoke();
            return taken;
        }

        public void AddDirtyCash(int amount)
        {
            DirtyCash = Mathf.Max(0, DirtyCash + amount);
            OnEconomyChanged?.Invoke();
        }

        /// <summary>
        /// Cuci uang kotor: DirtyCash berkurang amount, CleanCash bertambah
        /// amount * conversionRate, heat naik heatAdded.
        /// Mengembalikan jumlah uang bersih yang diterima.
        /// </summary>
        public int LaunderMoney(int amount, float conversionRate, float heatAdded)
        {
            int actual = Mathf.Clamp(amount, 0, DirtyCash);
            int converted = Mathf.FloorToInt(actual * Mathf.Clamp01(conversionRate));
            DirtyCash -= actual;
            CleanCash += converted;
            // Tahap 44: progres misi harian laundering.
            if (actual > 0 && DailyQuestManager.Instance != null)
                DailyQuestManager.Instance.NotifyLaundered(actual);
            // Tahap 23: hasil cuci masuk buku harian.
            DailyLedgerManager.RecordIfPresent(
                LedgerCategory.Laundered, converted);
            OnEconomyChanged?.Invoke();
            AddHeat(heatAdded);
            return converted;
        }

        /// <summary>
        /// Tahap 18: cuci tas DirtyCash fisik yang sudah tiba di
        /// brankas Laundromat (amount sudah diambil dari CashVault
        /// oleh LaunderingBuilding). Saldo DirtyCash global tidak
        /// disentuh; CleanCash bertambah amount * rate, heat naik.
        /// </summary>
        public int ConvertVaultCash(int amount, float conversionRate,
                                    float heatAdded)
        {
            int actual = Mathf.Max(0, amount);
            int converted = Mathf.FloorToInt(actual *
                Mathf.Clamp01(conversionRate));
            CleanCash += converted;
            // Tahap 44: progres misi harian laundering.
            if (actual > 0 && DailyQuestManager.Instance != null)
                DailyQuestManager.Instance.NotifyLaundered(actual);
            // Tahap 23: hasil cuci tas fisik masuk buku harian.
            DailyLedgerManager.RecordIfPresent(
                LedgerCategory.Laundered, converted);
            OnEconomyChanged?.Invoke();
            AddHeat(heatAdded);
            return converted;
        }

        // -------------------------------------------------------------- heat
        public void AddHeat(float amount)
        {
            // Riset Bribed Inspectors mengurangi heat yang dihasilkan.
            if (amount > 0f && ResearchTreeManager.Instance != null)
                amount *= ResearchTreeManager.Instance.HeatGainMultiplier;
            // Tahap 39: multiplier agresi polisi skenario kustom
            // (bawaan x1,0 = perilaku lama tidak berubah).
            if (amount > 0f && CustomScenarioSystem.Instance != null)
                amount *= CustomScenarioSystem.Instance
                              .PoliceAggression;
            GlobalHeat = Mathf.Clamp(GlobalHeat + amount, 0f, 100f);
            // Tahap 20: aktivitas ilegal yang menghasilkan heat juga
            // menaikkan skor teror nasional (lebih lambat dari heat).
            if (amount > 0f) AddTerror(amount * TerrorPerHeat);
            OnEconomyChanged?.Invoke();
            if (GlobalHeat >= 100f) TriggerPoliceRaid();
        }

        /// <summary>
        /// Tahap 20: naikkan skor teror nasional; bintang baru
        /// memicu event agar unit respons dikerahkan/ditarik.
        /// </summary>
        public void AddTerror(float amount)
        {
            if (amount == 0f) return;
            int starsBefore = TerrorStars;
            TerrorScore = Mathf.Clamp(TerrorScore + amount, 0f, 100f);
            if (TerrorStars != starsBefore)
            {
                Debug.Log("TEROR_BINTANG " + starsBefore + "->" +
                          TerrorStars + " skor=" +
                          TerrorScore.ToString("F1") +
                          " respons=" + TerrorResponseName);
                OnTerrorStarsChanged?.Invoke(starsBefore, TerrorStars);
            }
            OnEconomyChanged?.Invoke();
        }

        /// <summary>
        /// Tahap 20: turunkan skor teror langsung (mis. suap pejabat
        /// besar / propaganda kelak). Tidak pernah negatif.
        /// </summary>
        public void ReduceTerror(float amount)
        {
            if (amount > 0f) AddTerror(-amount);
        }

        /// <summary>Tahap 20: ubah reputasi kartel (kontrak ekspor).</summary>
        public void AddReputation(int amount)
        {
            if (amount == 0) return;
            Reputation = Mathf.Max(0, Reputation + amount);
            OnEconomyChanged?.Invoke();
        }

        /// <summary>Tahap 20: pulihkan teror + reputasi dari save JSON.</summary>
        public void RestoreTerrorState(float terrorScore, int reputation)
        {
            int starsBefore = TerrorStars;
            TerrorScore = Mathf.Clamp(terrorScore, 0f, 100f);
            Reputation = Mathf.Max(0, reputation);
            if (TerrorStars != starsBefore)
                OnTerrorStarsChanged?.Invoke(starsBefore, TerrorStars);
            OnEconomyChanged?.Invoke();
        }

        /// <summary>
        /// Turunkan heat langsung (suap pejabat Tahap 13). Tidak pernah
        /// memicu raid; heat dijepit 0..100.
        /// </summary>
        public void ReduceHeat(float amount)
        {
            if (amount <= 0f) return;
            GlobalHeat = Mathf.Clamp(GlobalHeat - amount, 0f, 100f);
            // Suap menenangkan aparat lokal dan sedikit meredam
            // perhatian nasional, tetapi tidak menghapus teror.
            ReduceTerror(amount * 0.10f);
            OnEconomyChanged?.Invoke();
        }

        void TriggerPoliceRaid()
        {
            GlobalHeat = heatAfterRaid;

            var candidates = new List<BuildingBase>();
            foreach (BuildingBase b in _buildings)
                if (b != null && b.IsOperational) candidates.Add(b);
            if (candidates.Count == 0)
                foreach (BuildingBase b in
                         FindObjectsByType<BuildingBase>(FindObjectsSortMode.None))
                    if (b.IsOperational) candidates.Add(b);

            // Tahap 12: bangunan dijaga Enforcer tidak dipilih raid
            // selama masih ada bangunan lain yang bisa ditutup.
            var lieutenants = LieutenantSystem.Instance;
            if (lieutenants != null && candidates.Count > 1)
            {
                var unprotected = candidates.FindAll(
                    b => !lieutenants.IsRaidProtected(b));
                if (unprotected.Count > 0) candidates = unprotected;
            }

            // Tahap 52: safe house lokasinya rahasia — tidak
            // dipilih raid selama masih ada bangunan lain.
            if (candidates.Count > 1)
            {
                var visible = candidates.FindAll(
                    b => !(b is SafeHouseBuilding));
                if (visible.Count > 0) candidates = visible;
            }

            // Tahap 28: wali kota sekutu menekan aparat regional —
            // raid menghindari bangunan di region sekutu selama
            // masih ada target lain (frekuensi raid regional turun).
            var mayors = RegionalMayorSystem.Instance;
            if (mayors != null && candidates.Count > 1)
            {
                var unshielded = candidates.FindAll(
                    b => !mayors.IsAlliedAt(b.transform.position));
                if (unshielded.Count > 0) candidates = unshielded;
            }

            BuildingBase target = candidates.Count > 0
                ? candidates[UnityEngine.Random.Range(0, candidates.Count)]
                : null;

            if (target != null)
            {
                target.SetRaidDisabled(true);
                // Tahap 26: penggerebekan raid merusak fisik bangunan
                // (pintu didobrak, peralatan disita) + jalan sekitar.
                target.ApplyStructuralDamage(6f, "raid polisi");
                RoadNetwork.DamageNear(target.transform.position,
                                       12f, 1f);
                float duration = raidDisableDuration *
                    (lieutenants != null
                        ? lieutenants.RaidDurationMultiplier : 1f);
                // Tahap 52: bocoran agen ganda = evakuasi dini,
                // penutupan raid separuh; polisi menyita 40%
                // uang/stok, safe house dekat menyelamatkan
                // 50% sitaan itu.
                var underground =
                    UndergroundNetworkSystem.Instance;
                if (underground != null)
                {
                    duration *=
                        underground.RaidDurationMultiplier;
                    underground.ApplyRaidSeizure(target);
                }
                _raidTimers.Add((target, duration));
            }

            Debug.Log("POLICE_RAID building=" +
                      (target != null ? target.name : "none") +
                      " heat=" + GlobalHeat);
            // Tahap 20: raid yang benar-benar terjadi membuat negara
            // menaikkan level teror (logika raid lama tidak berubah).
            AddTerror(TerrorPerRaid);
            OnPoliceRaid?.Invoke(target);
            OnEconomyChanged?.Invoke();
        }
    }
}
