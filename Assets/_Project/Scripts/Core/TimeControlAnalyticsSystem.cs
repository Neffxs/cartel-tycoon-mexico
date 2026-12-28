using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 31: Kontrol Kecepatan Waktu (Pause, 1x, 2x, 3x) &
    /// Analitik Grafik.
    ///
    /// KECEPATAN — pilihan pemain (0 = pause, 1/2/3) diterapkan ke
    /// Time.timeScale, sehingga semua sistem yang Tick memakai
    /// Time.deltaTime (ekonomi, bangunan, kurir, buku harian,
    /// pinjaman, letnan, dll.) ikut berhenti/berlipat tanpa diubah
    /// satu per satu. Kamera memakai unscaledDeltaTime (Tahap 31)
    /// jadi saat pause pemain tetap bisa geser/zoom dan menekan
    /// tombol UI. Pause paksa dari modal suksesi letnan / hardcore
    /// game over tidak menghapus pilihan kecepatan pemain: sesudah
    /// modal selesai, kecepatan pilihan dipulihkan persis
    /// (SetForcedPause), bukan dipaksa balik ke 1x.
    ///
    /// ANALITIK — riwayat 7 hari buku terakhir yang sudah ditutup
    /// dicatat dari event DailyLedgerManager.OnDayEnded (Tahap 23),
    /// digabung hari berjalan untuk grafik UI: pendapatan kotor
    /// harian (ekspor + legal + lain-lain) dan efisiensi pencucian
    /// (CleanCash hasil cuci hari itu dibagi DirtyCash ekspor hari
    /// itu; bisa di atas 100% bila mencuci stok lama). Bangunan
    /// teratas diranking dari total uang nyata yang tercatat di
    /// tiap bangunan (ekspor, cucian, pendapatan legal).
    ///
    /// Kecepatan pilihan + riwayat analitik disimpan SaveLoadManager
    /// ke save JSON.
    /// </summary>
    public class TimeControlAnalyticsSystem : MonoBehaviour
    {
        public static TimeControlAnalyticsSystem Instance
        { get; private set; }

        /// <summary>Hari tertutup terbanyak yang disimpan untuk grafik.</summary>
        public const int MaxHistoryDays = 7;

        /// <summary>Kecepatan pilihan pemain: 0 pause, 1, 2, atau 3.</summary>
        public int SelectedSpeed { get; private set; } = 1;
        public bool IsPaused => SelectedSpeed == 0;
        /// <summary>Pause paksa modal suksesi/hardcore (di atas pilihan).</summary>
        public bool IsForcedPaused { get; private set; }
        /// <summary>Tahap 45: Menu Jeda terbuka (di atas pilihan
        /// kecepatan, terpisah dari pause paksa modal).</summary>
        public bool IsMenuPaused { get; private set; }
        /// <summary>timeScale yang sedang berlaku efektif.</summary>
        public float EffectiveTimeScale =>
            (IsForcedPaused || IsMenuPaused) ? 0f : SelectedSpeed;

        readonly List<DailyLedgerManager.DayTotals> _history =
            new List<DailyLedgerManager.DayTotals>();
        /// <summary>Riwayat hari tertutup (paling lama dulu, maks 7).</summary>
        public IReadOnlyList<DailyLedgerManager.DayTotals> History =>
            _history;

        /// <summary>Dipicu saat kecepatan / riwayat analitik berubah.</summary>
        public event Action OnTimeAnalyticsChanged;

        bool _initialized;
        DailyLedgerManager _ledger;
        bool _subscribedLedger;

        void Awake() => Init();

        /// <summary>Inisialisasi singleton (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            if (_initialized)
            {
                Instance = this;
                SubscribeLedger();
                return;
            }
            _initialized = true;
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                return;
            }
            Instance = this;
            SubscribeLedger();
            ApplyTimeScale();
        }

        void OnDestroy()
        {
            if (_subscribedLedger && _ledger != null)
                _ledger.OnDayEnded -= HandleDayEnded;
            if (Instance == this) Instance = null;
        }

        void SubscribeLedger()
        {
            if (_subscribedLedger) return;
            _ledger = DailyLedgerManager.Instance;
            if (_ledger == null)
            {
                _ledger = FindFirstObjectByType<DailyLedgerManager>();
                if (_ledger != null) _ledger.Init();
            }
            if (_ledger == null) return;
            _ledger.OnDayEnded += HandleDayEnded;
            _subscribedLedger = true;
            // Save lama / sesi yang sudah berjalan: hari terakhir
            // yang tertutup jadi titik awal grafik.
            if (_history.Count == 0 && _ledger.LastDay != null)
                AddHistory(_ledger.LastDay);
        }

        // ------------------------------------------------------ kecepatan
        /// <summary>
        /// Pilih kecepatan 0 (pause), 1, 2, atau 3. Nilai lain
        /// ditolak. Langsung diterapkan ke Time.timeScale kecuali
        /// sedang pause paksa modal.
        /// </summary>
        public bool SetSpeed(int speed)
        {
            if (speed < 0 || speed > 3) return false;
            SelectedSpeed = speed;
            ApplyTimeScale();
            Debug.Log("TAHAP31_KECEPATAN pilihan=" + SelectedSpeed +
                      "x timeScale=" + Time.timeScale.ToString("F1") +
                      " pausePaksa=" + IsForcedPaused);
            OnTimeAnalyticsChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Pause paksa (suksesi letnan / hardcore game over) tanpa
        /// menghapus pilihan kecepatan; dilepas = pilihan pulih.
        /// </summary>
        public void SetForcedPause(bool forced)
        {
            IsForcedPaused = forced;
            ApplyTimeScale();
            OnTimeAnalyticsChanged?.Invoke();
        }

        /// <summary>Tahap 45: Menu Jeda buka/tutup tanpa
        /// menghapus pilihan kecepatan pemain.</summary>
        public void SetMenuPause(bool paused)
        {
            IsMenuPaused = paused;
            ApplyTimeScale();
            OnTimeAnalyticsChanged?.Invoke();
        }

        /// <summary>Kembali ke menu: kecepatan normal, tanpa pause paksa.</summary>
        public void ResetSpeedForMenu()
        {
            IsForcedPaused = false;
            IsMenuPaused = false;
            SelectedSpeed = 1;
            ApplyTimeScale();
            OnTimeAnalyticsChanged?.Invoke();
        }

        void ApplyTimeScale()
        {
            // Di editor batchmode (perekam) timeScale juga diatur
            // agar keadaan terbaca persis; perekam mengembalikan
            // ke 1x di akhir rekaman.
            Time.timeScale = EffectiveTimeScale;
        }

        // ------------------------------------------------------ analitik
        void HandleDayEnded(DailyLedgerManager.DayTotals closedDay)
        {
            AddHistory(closedDay);
            OnTimeAnalyticsChanged?.Invoke();
        }

        void AddHistory(DailyLedgerManager.DayTotals day)
        {
            if (day == null) return;
            // Hari yang sama dicatat ulang (mis. seed + event):
            // ganti, jangan dobel.
            for (int i = _history.Count - 1; i >= 0; i--)
                if (_history[i].day == day.day)
                    _history.RemoveAt(i);
            _history.Add(day.Clone());
            _history.Sort((a, b) => a.day.CompareTo(b.day));
            while (_history.Count > MaxHistoryDays)
                _history.RemoveAt(0);
        }

        /// <summary>
        /// Data grafik: riwayat hari tertutup + hari berjalan
        /// (bila belum tercatat), maks 7 titik terakhir.
        /// </summary>
        public List<DailyLedgerManager.DayTotals> ChartDays()
        {
            SubscribeLedger();
            var days = new List<DailyLedgerManager.DayTotals>();
            foreach (var d in _history) days.Add(d.Clone());
            if (_ledger != null && _ledger.Current != null &&
                days.Find(d => d.day == _ledger.CurrentDay) == null)
                days.Add(_ledger.Current.Clone());
            days.Sort((a, b) => a.day.CompareTo(b.day));
            while (days.Count > MaxHistoryDays) days.RemoveAt(0);
            return days;
        }

        /// <summary>
        /// Efisiensi pencucian satu hari (%): CleanCash hasil cuci
        /// dibagi DirtyCash ekspor hari itu. Di atas 100% berarti
        /// mencuci stok DirtyCash lama juga.
        /// </summary>
        public static float LaunderingEfficiencyPercent(
            DailyLedgerManager.DayTotals day)
        {
            if (day == null) return 0f;
            if (day.exportRevenue > 0)
                return day.laundered * 100f / day.exportRevenue;
            return day.laundered > 0 ? 100f : 0f;
        }

        /// <summary>Rata-rata pendapatan kotor per hari di grafik.</summary>
        public int AverageGrossIncome
        {
            get
            {
                var days = ChartDays();
                if (days.Count == 0) return 0;
                long total = 0;
                foreach (var d in days) total += d.GrossRevenue;
                return (int)(total / days.Count);
            }
        }

        // ------------------------------------------- statistik pencucian
        /// <summary>Jumlah bangunan pencuci yang terpasang.</summary>
        public int LaunderingBuildingCount
        {
            get
            {
                int n = 0;
                foreach (var b in PlayerBuildings())
                    if (b is LaunderingBuilding) n++;
                return n;
            }
        }

        /// <summary>Rate konversi efektif rata-rata pencuci (0..0,95).</summary>
        public float AverageLaunderingRate
        {
            get
            {
                float sum = 0f;
                int n = 0;
                foreach (var b in PlayerBuildings())
                    if (b is LaunderingBuilding l)
                    {
                        sum += l.EffectiveRate;
                        n++;
                    }
                return n > 0 ? sum / n : 0f;
            }
        }

        /// <summary>Kapasitas cuci total per hari game (DirtyCash).</summary>
        public int LaunderingCapacityPerDay
        {
            get
            {
                float total = 0f;
                foreach (var b in PlayerBuildings())
                    if (b is LaunderingBuilding l &&
                        l.launderInterval > 0f)
                        total += l.EffectiveAmount *
                            DailyLedgerManager.DayLengthSeconds /
                            l.launderInterval;
                return Mathf.RoundToInt(total);
            }
        }

        // --------------------------------------------- bangunan teratas
        /// <summary>Satu baris ranking bangunan teratas.</summary>
        public class BuildingPerformance
        {
            public string name;
            public int level;
            /// <summary>Nilai uang tercatat ($) untuk ranking/bar.</summary>
            public int value;
            /// <summary>Keterangan metrik asal nilai itu.</summary>
            public string metric;
        }

        /// <summary>
        /// Bangunan pemain teratas menurut total uang nyata yang
        /// tercatat: Export Dock = DirtyCash ekspor, pencuci =
        /// estimasi CleanCash hasil cuci (total dicuci x rate
        /// efektif), bisnis legal = CleanCash pendapatan. Bangunan
        /// lain tampil dengan total unitnya bila slot masih ada.
        /// </summary>
        public List<BuildingPerformance> TopBuildings(int count)
        {
            var rows = new List<BuildingPerformance>();
            foreach (var b in PlayerBuildings())
            {
                var row = new BuildingPerformance
                {
                    name = b.buildingName,
                    level = b.Level,
                };
                if (b is ExportDock dock)
                {
                    row.value = dock.DirtyEarned;
                    row.metric = "ekspor $" +
                        dock.DirtyEarned.ToString("N0") +
                        " (" + dock.GoodsSold + " unit)";
                }
                else if (b is LaunderingBuilding laundry)
                {
                    row.value = Mathf.RoundToInt(
                        laundry.TotalLaundered * laundry.EffectiveRate);
                    row.metric = "cuci $" +
                        laundry.TotalLaundered.ToString("N0") +
                        " -> bersih ~$" +
                        row.value.ToString("N0");
                }
                else if (b is FrontBusinessBuilding front)
                {
                    row.value = front.TotalEarned;
                    row.metric = "legal $" +
                        front.TotalEarned.ToString("N0");
                }
                else if (b is ProductionBuilding production)
                {
                    row.value = 0;
                    row.metric = production.TotalRefined +
                        " unit diproses";
                }
                else if (b is PackagingAndConcealment packaging)
                {
                    row.value = 0;
                    row.metric = packaging.TotalPacked +
                        " unit dikemas";
                }
                else if (b is WarehouseBuilding warehouse)
                {
                    row.value = 0;
                    row.metric = warehouse.TotalStored +
                        " unit disimpan";
                }
                else
                {
                    row.value = 0;
                    row.metric = "belum ada pendapatan tercatat";
                }
                rows.Add(row);
            }
            rows.Sort((a, b) => b.value.CompareTo(a.value));
            if (rows.Count > count)
                rows.RemoveRange(count, rows.Count - count);
            return rows;
        }

        List<BuildingBase> PlayerBuildings()
        {
            var list = new List<BuildingBase>();
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return list;
            foreach (var b in eco.Buildings)
                if (b != null && b.IsPlaced && b.enabled)
                    list.Add(b);
            return list;
        }

        // ------------------------------------------------------ save/load
        /// <summary>Game baru: kecepatan 1x, riwayat analitik bersih.</summary>
        public void ResetTimeAnalytics()
        {
            _history.Clear();
            IsForcedPaused = false;
            IsMenuPaused = false;
            SelectedSpeed = 1;
            ApplyTimeScale();
            OnTimeAnalyticsChanged?.Invoke();
        }

        /// <summary>Salinan riwayat untuk save JSON.</summary>
        public List<DailyLedgerManager.DayTotals> ExportHistory()
        {
            var list = new List<DailyLedgerManager.DayTotals>();
            foreach (var d in _history) list.Add(d.Clone());
            return list;
        }

        /// <summary>Pulihkan kecepatan pilihan + riwayat dari save JSON.</summary>
        public void RestoreState(int selectedSpeed,
                                 List<DailyLedgerManager.DayTotals> history)
        {
            _history.Clear();
            if (history != null)
                foreach (var d in history) AddHistory(d);
            if (_history.Count == 0)
            {
                SubscribeLedger();
                if (_ledger != null && _ledger.LastDay != null)
                    AddHistory(_ledger.LastDay);
            }
            IsForcedPaused = false;
            SelectedSpeed = Mathf.Clamp(selectedSpeed, 0, 3);
            ApplyTimeScale();
            Debug.Log("TAHAP31_PULIH kecepatan=" + SelectedSpeed +
                      "x riwayatHari=" + _history.Count);
            OnTimeAnalyticsChanged?.Invoke();
        }
    }
}
