using System;
using UnityEngine;

namespace GameTycoon.Core
{
    /// <summary>Kategori transaksi Buku Harian (Tahap 23).</summary>
    public enum LedgerCategory
    {
        ExportRevenue, // DirtyCash hasil ekspor (brankas Export Dock)
        LegalRevenue,  // CleanCash bisnis legal (Front Business)
        OtherIncome,   // bonus kontrak / hadiah cerita / lain-lain
        Laundered,     // CleanCash hasil pencucian (sudah terkonversi)
        Bribes,        // suap pejabat + suap petugas pos
        Salaries,      // gaji letnan + gaji penjaga
        OtherExpenses, // bangun, riset, rekrut, jalan, dll.
    }

    /// <summary>
    /// Tahap 23: Laporan Keuangan Harian (Daily Ledger).
    /// Satu hari game = 60 detik, selaras interval gaji harian letnan
    /// Tahap 19 (LieutenantSystem.DayLengthSeconds). Setiap transaksi
    /// nyata dicatat dari sumbernya: ekspor di ExportDock, pendapatan
    /// legal di FrontBusinessBuilding, pencucian di
    /// EconomyAndHeatManager.LaunderMoney/ConvertVaultCash, suap di
    /// RivalCartelManager/PoliceCheckpointSystem, gaji di
    /// LieutenantSystem/RivalCartelManager, dan belanja CleanCash lain
    /// sebagai pengeluaran lain. Di akhir hari ringkasan hari itu
    /// disimpan sebagai LastDay, buku hari berjalan dikosongkan, dan
    /// event OnDayEnded memicu popup DailyLedgerUI.
    ///
    /// Definisi angka (ditampilkan apa adanya di popup):
    /// - Pendapatan kotor = ekspor (DirtyCash) + legal + lain-lain.
    /// - Laba bersih = hasil cuci + legal + lain-lain
    ///                 - suap - gaji - pengeluaran lain.
    ///   DirtyCash ekspor belum dihitung laba sampai benar-benar
    ///   dicuci menjadi CleanCash, jadi tidak dobel hitung.
    /// Keadaan hari berjalan + hari terakhir disimpan SaveLoadManager.
    /// </summary>
    public class DailyLedgerManager : MonoBehaviour
    {
        public static DailyLedgerManager Instance { get; private set; }

        /// <summary>Lama satu hari game (detik), sama dengan Tahap 19.</summary>
        public const float DayLengthSeconds = 60f;
        /// <summary>Fraksi hari saat game dimulai (pagi).</summary>
        public const float StartDayFraction = 0.30f;

        /// <summary>Angka satu hari buku (hari berjalan / hari terakhir).</summary>
        [Serializable]
        public class DayTotals
        {
            public int day = 1;
            public int exportRevenue;
            public int legalRevenue;
            public int otherIncome;
            public int laundered;
            public int bribes;
            public int salaries;
            public int otherExpenses;

            public int GrossRevenue =>
                exportRevenue + legalRevenue + otherIncome;
            public int NetProfit => laundered + legalRevenue +
                otherIncome - bribes - salaries - otherExpenses;

            public DayTotals Clone() => new DayTotals
            {
                day = day,
                exportRevenue = exportRevenue,
                legalRevenue = legalRevenue,
                otherIncome = otherIncome,
                laundered = laundered,
                bribes = bribes,
                salaries = salaries,
                otherExpenses = otherExpenses,
            };

            public void Clear(int newDay)
            {
                day = newDay;
                exportRevenue = legalRevenue = otherIncome = 0;
                laundered = bribes = salaries = otherExpenses = 0;
            }
        }

        public int CurrentDay { get; private set; } = 1;
        /// <summary>Kemajuan hari berjalan 0..1 (0 = tengah malam).</summary>
        public float DayFraction { get; private set; } = StartDayFraction;
        public DayTotals Current { get; private set; } =
            new DayTotals { day = 1 };
        /// <summary>Ringkasan hari terakhir yang sudah ditutup (null bila belum ada).</summary>
        public DayTotals LastDay { get; private set; }
        public int DaysClosed { get; private set; }
        public float SecondsToDayEnd =>
            Mathf.Max(0f, (1f - DayFraction) * DayLengthSeconds);

        /// <summary>Nama fase hari untuk UI/suasana dunia.</summary>
        public string PhaseName =>
            DayFraction < 0.10f ? "Malam" :
            DayFraction < 0.20f ? "Fajar" :
            DayFraction < 0.68f ? "Siang" :
            DayFraction < 0.86f ? "Senja" : "Malam";

        /// <summary>Dipicu tiap transaksi tercatat / jam hari bergerak kasar.</summary>
        public event Action OnLedgerChanged;
        /// <summary>Dipicu saat hari ditutup; argumen = ringkasan hari itu.</summary>
        public event Action<DayTotals> OnDayEnded;

        bool _initialized;
        float _uiTimer;

        void Awake() => Init();

        /// <summary>Inisialisasi singleton (juga dipanggil perekam preview).</summary>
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
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>
        /// Majukan jam hari. Di game dipanggil Update; perekam preview
        /// memanggil manual. Melewati tengah malam = tutup buku hari
        /// itu, simpan ringkasannya, buka hari berikutnya.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            DayFraction += deltaTime / DayLengthSeconds;
            while (DayFraction >= 1f)
            {
                DayFraction -= 1f;
                CloseDay();
            }
            _uiTimer += deltaTime;
            if (_uiTimer >= 0.5f)
            {
                _uiTimer = 0f;
                OnLedgerChanged?.Invoke();
            }
        }

        /// <summary>Tutup buku hari berjalan sekarang (akhir hari).</summary>
        public DayTotals CloseDay()
        {
            Current.day = CurrentDay;
            LastDay = Current.Clone();
            DaysClosed++;
            CurrentDay++;
            Current = new DayTotals { day = CurrentDay };
            Debug.Log("LEDGER_HARI_TUTUP hari=" + LastDay.day +
                      " kotor=" + LastDay.GrossRevenue +
                      " ekspor=" + LastDay.exportRevenue +
                      " legal=" + LastDay.legalRevenue +
                      " lain=" + LastDay.otherIncome +
                      " dicuci=" + LastDay.laundered +
                      " suap=" + LastDay.bribes +
                      " gaji=" + LastDay.salaries +
                      " pengeluaranLain=" + LastDay.otherExpenses +
                      " labaBersih=" + LastDay.NetProfit);
            OnDayEnded?.Invoke(LastDay);
            OnLedgerChanged?.Invoke();
            return LastDay;
        }

        /// <summary>Catat satu transaksi nyata ke buku hari berjalan.</summary>
        public void Record(LedgerCategory category, int amount)
        {
            if (amount == 0) return;
            switch (category)
            {
                case LedgerCategory.ExportRevenue:
                    Current.exportRevenue += amount; break;
                case LedgerCategory.LegalRevenue:
                    Current.legalRevenue += amount; break;
                case LedgerCategory.OtherIncome:
                    Current.otherIncome += amount; break;
                case LedgerCategory.Laundered:
                    Current.laundered += amount; break;
                case LedgerCategory.Bribes:
                    Current.bribes += amount; break;
                case LedgerCategory.Salaries:
                    Current.salaries += amount; break;
                default:
                    Current.otherExpenses += amount; break;
            }
            OnLedgerChanged?.Invoke();
        }

        /// <summary>Catat bila manajer ada (dipakai sumber transaksi).</summary>
        public static void RecordIfPresent(LedgerCategory category,
                                           int amount)
        {
            if (Instance != null) Instance.Record(category, amount);
        }

        /// <summary>Atur jam hari langsung (perekam preview/pengujian).</summary>
        public void SetDayFraction(float fraction)
        {
            DayFraction = Mathf.Clamp(fraction, 0f, 0.999f);
            OnLedgerChanged?.Invoke();
        }

        /// <summary>Game baru: buku bersih dari Hari 1 pagi.</summary>
        public void ResetLedger()
        {
            CurrentDay = 1;
            DayFraction = StartDayFraction;
            Current = new DayTotals { day = 1 };
            LastDay = null;
            DaysClosed = 0;
            OnLedgerChanged?.Invoke();
        }

        /// <summary>Pulihkan buku dari save JSON (Tahap 23).</summary>
        public void RestoreState(int currentDay, float dayFraction,
                                 DayTotals current, DayTotals lastDay,
                                 int daysClosed)
        {
            CurrentDay = Mathf.Max(1, currentDay);
            DayFraction = Mathf.Clamp(dayFraction, 0f, 0.999f);
            Current = current != null ? current.Clone()
                                      : new DayTotals();
            Current.day = CurrentDay;
            LastDay = lastDay != null && daysClosed > 0
                ? lastDay.Clone() : null;
            DaysClosed = Mathf.Max(0, daysClosed);
            OnLedgerChanged?.Invoke();
        }
    }
}
