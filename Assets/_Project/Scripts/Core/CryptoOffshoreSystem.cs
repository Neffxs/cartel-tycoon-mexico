using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 38: sistem pencucian uang kripto &amp; rekening offshore
    /// (endgame fintech). Mengagregasi semua Crypto Exchange &amp;
    /// Offshore Shell Office yang terpasang: total DirtyCash yang
    /// dikonversi digital (tanpa tas fisik/konvoi), total CleanCash
    /// diterima, throughput gabungan, dan audit siber berkala yang
    /// melonjakkan Heat + membekukan konversi kantor terkait.
    /// LaunderingBuilding lama tidak disentuh sistem ini.
    /// Statistik sistem disimpan ke JSON (SaveLoadManager).
    /// </summary>
    public class CryptoOffshoreSystem : MonoBehaviour
    {
        public static CryptoOffshoreSystem Instance { get; private set; }

        /// <summary>Biaya setup kantor kripto (endgame, di prefab).</summary>
        public const int SetupCost = 25000;

        public int TotalDirtyConverted { get; private set; }
        public int TotalCleanReceived { get; private set; }
        public int TotalAudits { get; private set; }
        public float TotalAuditHeat { get; private set; }
        /// <summary>Pesan audit terakhir untuk banner UI.</summary>
        public string LastMessage { get; private set; } = "";
        /// <summary>Sisa tampil banner audit (detik).</summary>
        public float BannerSecondsLeft { get; private set; }

        public event Action OnCryptoChanged;

        bool _initialized;

        void Awake() => Init();

        /// <summary>Inisialisasi (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            Instance = this;
            _initialized = true;
        }

        /// <summary>Game baru: statistik kripto bersih.</summary>
        public void ResetCrypto()
        {
            TotalDirtyConverted = 0;
            TotalCleanReceived = 0;
            TotalAudits = 0;
            TotalAuditHeat = 0f;
            LastMessage = "";
            BannerSecondsLeft = 0f;
            OnCryptoChanged?.Invoke();
        }

        /// <summary>Semua kantor kripto yang terpasang &amp; terdaftar.</summary>
        public List<CryptoOffshoreBuilding> Offices()
        {
            var list = new List<CryptoOffshoreBuilding>();
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return list;
            foreach (BuildingBase b in eco.Buildings)
                if (b is CryptoOffshoreBuilding office) list.Add(office);
            return list;
        }

        public int OfficeCount => Offices().Count;

        /// <summary>Kantor pertama yang bisa konversi sekarang.</summary>
        public CryptoOffshoreBuilding FirstReadyOffice()
        {
            foreach (var office in Offices())
                if (office.IsOperational && !office.AuditActive)
                    return office;
            return null;
        }

        /// <summary>DirtyCash yang bisa disapu digital sekarang.</summary>
        public int AvailableDirty
        {
            get
            {
                var eco = EconomyAndHeatManager.Instance;
                return eco == null ? 0
                    : eco.DirtyCash + eco.TotalVaultCash;
            }
        }

        /// <summary>
        /// Throughput gabungan kantor aktif (DirtyCash/menit);
        /// kantor yang sedang audit beku tidak dihitung.
        /// </summary>
        public int ThroughputPerMinute
        {
            get
            {
                float sum = 0f;
                foreach (var office in Offices())
                {
                    if (!office.IsOperational || office.AuditActive)
                        continue;
                    if (office.convertInterval > 0f)
                        sum += office.EffectiveAmount /
                               office.convertInterval * 60f;
                }
                return Mathf.RoundToInt(sum);
            }
        }

        /// <summary>Ada kantor yang sedang dibekukan audit siber?</summary>
        public bool AnyAuditActive
        {
            get
            {
                foreach (var office in Offices())
                    if (office.AuditActive) return true;
                return false;
            }
        }

        /// <summary>Hitung mundur audit terdekat (-1 = belum ada).</summary>
        public float NextAuditIn
        {
            get
            {
                float best = -1f;
                foreach (var office in Offices())
                {
                    if (office.AuditActive) return 0f;
                    if (office.NextAuditIn >= 0f &&
                        (best < 0f || office.NextAuditIn < best))
                        best = office.NextAuditIn;
                }
                return best;
            }
        }

        /// <summary>Satu siklus sapuan digital via tombol panel.</summary>
        public bool PressConvertNow()
        {
            var office = FirstReadyOffice();
            bool ok = office != null && office.ConvertNow();
            OnCryptoChanged?.Invoke();
            return ok;
        }

        // ------------------------------------------------------ notifikasi
        internal void NotifyConversion(int dirty, int clean)
        {
            TotalDirtyConverted += dirty;
            TotalCleanReceived += clean;
            OnCryptoChanged?.Invoke();
        }

        internal void NotifyAudit(CryptoOffshoreBuilding office)
        {
            TotalAudits++;
            TotalAuditHeat += office.LastAuditHeat;
            LastMessage = "AUDIT SIBER! Regulator menandai transaksi " +
                          "offshore " + office.buildingName +
                          " — Heat +" +
                          office.LastAuditHeat.ToString("F0") +
                          ", konversi beku " +
                          office.auditFreezeSeconds.ToString("F0") +
                          " detik.";
            BannerSecondsLeft = office.auditFreezeSeconds + 3f;
            OnCryptoChanged?.Invoke();
        }

        internal void NotifyAuditEnded(CryptoOffshoreBuilding office)
        {
            LastMessage = "Audit siber " + office.buildingName +
                          " selesai — konversi digital jalan lagi. " +
                          "Audit berikutnya ±" +
                          office.auditInterval.ToString("F0") + " detik.";
            BannerSecondsLeft = Mathf.Max(BannerSecondsLeft, 4f);
            OnCryptoChanged?.Invoke();
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Majukan timer banner (perekam memanggil manual).</summary>
        public void Tick(float deltaTime)
        {
            if (!_initialized) Init();
            if (BannerSecondsLeft > 0f)
            {
                BannerSecondsLeft -= deltaTime;
                if (BannerSecondsLeft <= 0f) OnCryptoChanged?.Invoke();
            }
        }

        // ------------------------------------------------------ save/load
        /// <summary>Pulihkan statistik sistem dari save JSON.</summary>
        public void RestoreState(int totalDirty, int totalClean,
                                 int totalAudits, float totalAuditHeat)
        {
            TotalDirtyConverted = Mathf.Max(0, totalDirty);
            TotalCleanReceived = Mathf.Max(0, totalClean);
            TotalAudits = Mathf.Max(0, totalAudits);
            TotalAuditHeat = Mathf.Max(0f, totalAuditHeat);
            LastMessage = "";
            BannerSecondsLeft = 0f;
            OnCryptoChanged?.Invoke();
        }
    }
}
