using System;
using System.Globalization;
using UnityEngine;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 43: Pendapatan Offline Terbatas Saat Game Ditutup
    /// (Idle Return). SaveLoadManager tetap utuh: ia hanya
    /// meneruskan savedAtUtc (timestamp UTC sistem di file save
    /// JSON) ke sini sesudah semua bangunan pulih dari load.
    ///
    /// Aturan (ditampilkan apa adanya di laporan Welcome Back):
    /// - Lama pergi = UTC sekarang - savedAtUtc, dibatasi
    ///   (cap) 8 jam; di bawah 60 detik tidak ada laporan.
    /// - Efisiensi offline 20% dari laju aktif (operasi jalan
    ///   tanpa pengawasan Capo).
    /// - Bisnis legal (Front Business) yang beroperasi
    ///   menghasilkan CleanCash: EffectiveIncome/cycleSeconds
    ///   x detik offline x 20%, tanpa Heat (sama seperti aktif).
    /// - Laundering otomatis yang AMAN: hanya mencuci
    ///   DirtyCash yang memang sudah ada (brankas Laundromat
    ///   dulu, lalu saldo DirtyCash global) sebatas kapasitas
    ///   siklusnya selama offline x 20%, pada EffectiveRate,
    ///   TANPA tambahan Heat dan tanpa menciptakan uang kotor
    ///   baru. DirtyCash yang dicuci langsung dikonsumsi saat
    ///   laporan dihitung.
    /// - Hasilnya jadi saldo tertunda (pending) di laporan
    ///   Welcome Back; pemain menekan KLAIM untuk benar-benar
    ///   menerima CleanCash-nya (masuk buku harian: legal =
    ///   LegalRevenue, cuci = Laundered). Klaim langsung
    ///   memicu save agar timestamp terbarui dan laporan yang
    ///   sama tidak bisa diklaim dua kali dengan membuka ulang
    ///   aplikasi. Pending yang belum diklaim ikut tersimpan
    ///   di save JSON, jadi auto-save tidak menghapusnya.
    /// - Jam perangkat mundur (savedAtUtc di masa depan) =
    ///   0 detik, tidak ada pendapatan (anti manipulasi jam).
    /// </summary>
    public class OfflineEarningsManager : MonoBehaviour
    {
        public static OfflineEarningsManager Instance
        { get; private set; }

        /// <summary>Cap lama offline yang dihitung: 8 jam.</summary>
        public const double MaxOfflineSeconds = 8.0 * 3600.0;
        /// <summary>Di bawah ini tidak ada laporan Welcome Back.</summary>
        public const double MinOfflineSeconds = 60.0;
        /// <summary>Efisiensi operasi tanpa pengawasan.</summary>
        public const float OfflineEfficiency = 0.2f;

        // Laporan tertunda yang menunggu klaim pemain.
        public int PendingFrontCash { get; private set; }
        public int PendingLaunderCash { get; private set; }
        public int PendingTotal =>
            PendingFrontCash + PendingLaunderCash;
        public bool HasPending => PendingTotal > 0;
        /// <summary>Detik offline laporan tertunda (sudah cap).</summary>
        public double PendingSeconds { get; private set; }
        /// <summary>Detik pergi sebenarnya sebelum cap 8 jam.</summary>
        public double PendingRawSeconds { get; private set; }
        public bool PendingWasCapped =>
            PendingRawSeconds > MaxOfflineSeconds + 0.5;
        public int PendingFrontCount { get; private set; }
        public int PendingLaunderCount { get; private set; }
        /// <summary>DirtyCash yang dikonsumsi laundering offline.</summary>
        public int PendingDirtyConsumed { get; private set; }

        // Statistik seumur permainan (ikut save JSON).
        public int TotalOfflineEarned { get; private set; }
        public int TotalOfflineClaims { get; private set; }
        public int LastClaimEarned { get; private set; }
        public double LastClaimSeconds { get; private set; }
        public string LastClaimUtc { get; private set; } = "";

        /// <summary>Laporan Welcome Back baru siap ditampilkan.</summary>
        public event Action OnReportReady;
        /// <summary>Pending/statistik berubah (UI segarkan).</summary>
        public event Action OnOfflineChanged;

        bool _initialized;

        void Awake() => Init();

        /// <summary>Inisialisasi singleton (perekam memanggil manual).</summary>
        public void Init()
        {
            if (Instance == null) Instance = this;
            _initialized = true;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>UTC terakhir aplikasi masuk latar (diagnostik;
        /// sumber kebenaran tetap savedAtUtc di file save).</summary>
        public string LastBackgroundUtc { get; private set; } = "";

        void OnApplicationPause(bool paused)
        {
            if (paused) StampBackground("pause");
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) StampBackground("focus hilang");
        }

        /// <summary>
        /// Catat UTC + paksa save sekarang juga, agar timestamp
        /// offline = saat aplikasi ditinggalkan, bukan auto-save
        /// terakhir (maks 30 detik lebih tua). Format save
        /// JSON/Base64 tidak berubah.
        /// </summary>
        void StampBackground(string reason)
        {
            LastBackgroundUtc = DateTime.UtcNow.ToString(
                "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            if (SaveLoadManager.Instance != null)
                SaveLoadManager.Instance.LifecycleSave(
                    "offline " + reason);
        }

        /// <summary>
        /// Dipanggil SaveLoadManager.LoadGame sesudah bangunan
        /// pulih. Mengembalikan total pending laporan baru
        /// (0 = tidak ada laporan: pergi sebentar, jam mundur,
        /// tidak ada bisnis/laundering beroperasi, atau masih
        /// ada pending lama yang belum diklaim).
        /// </summary>
        public int OnGameLoaded(string savedAtUtc) =>
            CalculateOfflineEarnings(savedAtUtc, DateTime.UtcNow);

        /// <summary>
        /// Hitung pendapatan offline dari timestamp save ke
        /// waktu UTC tertentu (parameter waktu agar bisa diuji
        /// perekam preview tanpa mengubah jam sistem).
        /// </summary>
        public int CalculateOfflineEarnings(string savedAtUtc,
                                            DateTime nowUtc)
        {
            Init();
            if (HasPending) return 0; // laporan lama belum diklaim
            if (!TryParseSavedUtc(savedAtUtc, out DateTime saved))
                return 0;
            double rawSeconds = (nowUtc - saved).TotalSeconds;
            if (rawSeconds < MinOfflineSeconds) return 0;
            double seconds = Math.Min(rawSeconds, MaxOfflineSeconds);

            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return 0;

            int frontCash = 0, frontCount = 0;
            int launderCash = 0, launderCount = 0, dirtyUsed = 0;
            foreach (BuildingBase b in eco.Buildings)
            {
                if (b == null || !b.IsOperational) continue;
                if (b is FrontBusinessBuilding front)
                {
                    if (front.cycleSeconds <= 0f) continue;
                    double cycles = seconds / front.cycleSeconds;
                    int earned = Mathf.FloorToInt((float)(
                        cycles * front.EffectiveIncome *
                        OfflineEfficiency));
                    if (earned <= 0) continue;
                    frontCash += earned;
                    frontCount++;
                }
                else if (b is LaunderingBuilding launder)
                {
                    if (launder.launderInterval <= 0f) continue;
                    double cycles = seconds /
                                    launder.launderInterval;
                    int capacity = Mathf.FloorToInt((float)(
                        cycles * launder.EffectiveAmount *
                        OfflineEfficiency));
                    if (capacity <= 0) continue;
                    // Aman: hanya DirtyCash yang sudah ada,
                    // brankas Laundromat ini dulu, lalu global.
                    int fromVault = launder.Vault.TakeCash(capacity);
                    int fromGlobal = eco.TakeDirtyCash(
                        capacity - fromVault);
                    int consumed = fromVault + fromGlobal;
                    if (consumed <= 0) continue;
                    int converted = Mathf.FloorToInt(
                        consumed * launder.EffectiveRate);
                    launder.RestoreTotal(
                        launder.TotalLaundered + consumed);
                    dirtyUsed += consumed;
                    launderCash += converted;
                    launderCount++;
                }
            }

            if (frontCash + launderCash <= 0) return 0;
            PendingFrontCash = frontCash;
            PendingLaunderCash = launderCash;
            PendingSeconds = seconds;
            PendingRawSeconds = rawSeconds;
            PendingFrontCount = frontCount;
            PendingLaunderCount = launderCount;
            PendingDirtyConsumed = dirtyUsed;
            Debug.Log("TAHAP43_OFFLINE_REPORT pergiDetik=" +
                      rawSeconds.ToString("F0") +
                      " dihitungDetik=" + seconds.ToString("F0") +
                      " cap=" + PendingWasCapped +
                      " front=" + frontCount + "x$" + frontCash +
                      " launder=" + launderCount + "x$" +
                      launderCash + " dirtyDicuci=$" + dirtyUsed +
                      " total=$" + PendingTotal);
            OnReportReady?.Invoke();
            OnOfflineChanged?.Invoke();
            return PendingTotal;
        }

        /// <summary>
        /// Klaim laporan Welcome Back: CleanCash benar-benar
        /// masuk saldo + buku harian, statistik naik, lalu save
        /// langsung agar timestamp UTC terbarui (anti klaim
        /// dobel dengan membuka ulang aplikasi).
        /// Mengembalikan jumlah yang diterima (0 = tidak ada).
        /// </summary>
        public int ClaimPending()
        {
            Init();
            if (!HasPending) return 0;
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return 0;
            int front = PendingFrontCash;
            int launder = PendingLaunderCash;
            double seconds = PendingSeconds;
            ClearPending();
            if (front > 0)
                eco.AddCleanCash(front, LedgerCategory.LegalRevenue);
            if (launder > 0)
                eco.AddCleanCash(launder, LedgerCategory.Laundered);
            int total = front + launder;
            TotalOfflineEarned += total;
            TotalOfflineClaims++;
            LastClaimEarned = total;
            LastClaimSeconds = seconds;
            LastClaimUtc = DateTime.UtcNow.ToString(
                "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            Debug.Log("TAHAP43_OFFLINE_CLAIM total=$" + total +
                      " front=$" + front + " launder=$" + launder +
                      " cleanSekarang=$" + eco.CleanCash +
                      " klaimKe=" + TotalOfflineClaims);
            OnOfflineChanged?.Invoke();
            // Timestamp save diperbarui sekarang juga.
            if (SaveLoadManager.Instance != null)
                SaveLoadManager.Instance.SaveGame(
                    "klaim offline Tahap 43");
            return total;
        }

        void ClearPending()
        {
            PendingFrontCash = 0;
            PendingLaunderCash = 0;
            PendingSeconds = 0;
            PendingRawSeconds = 0;
            PendingFrontCount = 0;
            PendingLaunderCount = 0;
            PendingDirtyConsumed = 0;
        }

        /// <summary>
        /// Pulihkan pending + statistik dari save JSON
        /// (save lama tanpa field ini = semuanya nol).
        /// </summary>
        public void RestoreState(int pendingFront, int pendingLaunder,
                                 double pendingSeconds,
                                 double pendingRawSeconds,
                                 int pendingFrontCount,
                                 int pendingLaunderCount,
                                 int pendingDirtyConsumed,
                                 int totalEarned, int totalClaims,
                                 int lastEarned, double lastSeconds,
                                 string lastClaimUtc)
        {
            Init();
            PendingFrontCash = Mathf.Max(0, pendingFront);
            PendingLaunderCash = Mathf.Max(0, pendingLaunder);
            PendingSeconds = Math.Max(0, pendingSeconds);
            PendingRawSeconds = Math.Max(0, pendingRawSeconds);
            PendingFrontCount = Mathf.Max(0, pendingFrontCount);
            PendingLaunderCount =
                Mathf.Max(0, pendingLaunderCount);
            PendingDirtyConsumed =
                Mathf.Max(0, pendingDirtyConsumed);
            TotalOfflineEarned = Mathf.Max(0, totalEarned);
            TotalOfflineClaims = Mathf.Max(0, totalClaims);
            LastClaimEarned = Mathf.Max(0, lastEarned);
            LastClaimSeconds = Math.Max(0, lastSeconds);
            LastClaimUtc = lastClaimUtc ?? "";
            OnOfflineChanged?.Invoke();
        }

        /// <summary>Reset untuk game baru / perekam preview.</summary>
        public void ResetOffline()
        {
            Init();
            ClearPending();
            TotalOfflineEarned = 0;
            TotalOfflineClaims = 0;
            LastClaimEarned = 0;
            LastClaimSeconds = 0;
            LastClaimUtc = "";
            OnOfflineChanged?.Invoke();
        }

        /// <summary>Parse savedAtUtc format save ("yyyy-MM-dd HH:mm:ss" UTC).</summary>
        public static bool TryParseSavedUtc(string text,
                                            out DateTime utc)
        {
            utc = default;
            if (string.IsNullOrEmpty(text)) return false;
            if (DateTime.TryParseExact(text.Trim(),
                    "yyyy-MM-dd HH:mm:ss",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AssumeUniversal |
                    DateTimeStyles.AdjustToUniversal, out utc))
                return true;
            return DateTime.TryParse(text,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal |
                DateTimeStyles.AdjustToUniversal, out utc);
        }

        /// <summary>Format durasi ramah: "3j 25m", "45m", "2h 4j".</summary>
        public static string FormatDuration(double seconds)
        {
            if (seconds < 60) return ((int)seconds) + " dtk";
            int totalMinutes = (int)(seconds / 60);
            int days = totalMinutes / (24 * 60);
            int hours = totalMinutes % (24 * 60) / 60;
            int minutes = totalMinutes % 60;
            if (days > 0)
                return days + " hari " + hours + " jam";
            if (hours > 0)
                return hours + " jam " + minutes + " menit";
            return minutes + " menit";
        }
    }
}
