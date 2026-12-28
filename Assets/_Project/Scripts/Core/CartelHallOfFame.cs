using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 41: Hall of Fame &amp; Buku Sejarah Dinasti Capo
    /// (Legacy Record). Setiap Capo yang jatuh (suksesi Tahap 13:
    /// ditangkap raid federal / Heat 100 tiga kali, termasuk
    /// permadeath Hardcore Tahap 14) dicatat PERMANEN: nama,
    /// hari bertahan, total CleanCash yang dicuci selama
    /// pemerintahannya, wilayah yang dikuasai, dan sebab
    /// kejatuhannya.
    ///
    /// Catatan disimpan di file JSON TERPISAH dari save game
    /// (cartel_tycoon_legacy.json) sehingga tetap ada walau save
    /// dihapus (game baru / permadeath Hardcore) — buku sejarah
    /// dinasti tidak ikut runtuh bersama kerajaannya. SaveLoad
    /// Manager tidak diubah perilakunya; ia hanya ikut menyimpan
    /// baseline pemerintahan yang sedang berjalan (hari mulai +
    /// total cuci awal) agar hitungan per-Capo akurat sesudah
    /// load. Legacy Ledger dibaca dari Main Menu (HallOfFameUI)
    /// dan dari tombol LEGACY di HUD.
    ///
    /// CleanCash dicuci = kenaikan (Laundromat.TotalLaundered
    /// semua bangunan + CryptoOffshore.TotalCleanReceived)
    /// sejak Capo ini naik. Wilayah dikuasai = jumlah region
    /// terbuka saat ia jatuh. Hari bertahan = hari buku harian
    /// (Tahap 23) saat jatuh - hari naik + 1.
    /// </summary>
    public class CartelHallOfFame : MonoBehaviour
    {
        public static CartelHallOfFame Instance { get; private set; }

        public const string LegacyFileName =
            "cartel_tycoon_legacy.json";
        public const int MaxEntries = 50;

        public static string LegacyPath => Path.Combine(
            Application.persistentDataPath, LegacyFileName);

        /// <summary>Satu baris sejarah: pemerintahan Capo yang jatuh.</summary>
        [Serializable]
        public class LegacyEntry
        {
            public string capoName = "";
            public int daysSurvived;
            public int cleanLaundered;
            public int regionsConquered;
            public string causeOfDownfall = "";
            public string mode = "";
            public string endedAtUtc = "";
        }

        [Serializable]
        public class LegacyData
        {
            public List<LegacyEntry> entries =
                new List<LegacyEntry>();
        }

        readonly List<LegacyEntry> _entries =
            new List<LegacyEntry>();
        public IReadOnlyList<LegacyEntry> Entries => _entries;
        public int EntryCount => _entries.Count;
        public LegacyEntry LatestEntry =>
            _entries.Count > 0 ? _entries[_entries.Count - 1] : null;

        // Pemerintahan yang sedang berjalan.
        public string ReignCapoName { get; private set; } = "";
        public int ReignStartDay { get; private set; } = 1;
        public int LaunderBaseline { get; private set; }
        public bool RecordedForReign { get; private set; }
        public string LastMessage { get; private set; } = "";

        public event Action OnLegacyChanged;

        bool _initialized;
        bool _subscribed;

        void Awake() => Init();

        /// <summary>Muat buku sejarah + dengarkan suksesi Capo.</summary>
        public void Init()
        {
            Instance = this;
            if (!_initialized)
            {
                _initialized = true;
                LoadLegacy();
                if (string.IsNullOrEmpty(ReignCapoName))
                    BeginReign(CurrentCapoName(), false);
            }
            Subscribe();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            var lt = LieutenantSystem.Instance;
            if (lt == null) return;
            lt.OnSuccessionRequired += HandleSuccessionRequired;
            _subscribed = true;
        }

        void OnDestroy()
        {
            if (_subscribed && LieutenantSystem.Instance != null)
                LieutenantSystem.Instance.OnSuccessionRequired -=
                    HandleSuccessionRequired;
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>
        /// Deteksi Capo baru sesudah suksesi/promosi: pemerintahan
        /// baru dimulai dengan baseline segar. Dipanggil Update di
        /// game, manual oleh perekam preview.
        /// </summary>
        public void Tick(float deltaTime)
        {
            Subscribe();
            var lt = LieutenantSystem.Instance;
            if (lt == null || lt.IsSuccessionOpen) return;
            if (lt.CapoName != ReignCapoName)
                BeginReign(lt.CapoName, true);
        }

        // -------------------------------------------- pemerintahan
        /// <summary>Mulai pemerintahan Capo baru (baseline segar).</summary>
        public void BeginReign(string capoName, bool announce = true)
        {
            ReignCapoName = string.IsNullOrEmpty(capoName)
                ? CurrentCapoName() : capoName;
            ReignStartDay = CurrentDay();
            LaunderBaseline = TotalCleanLaundered();
            RecordedForReign = false;
            if (announce)
            {
                LastMessage = "Pemerintahan baru: " + ReignCapoName +
                              " (Hari " + ReignStartDay + ").";
                Debug.Log("TAHAP41_REIGN " + LastMessage);
            }
            OnLegacyChanged?.Invoke();
        }

        /// <summary>Game baru: pemerintahan segar, sejarah TETAP ada.</summary>
        public void BeginNewGameReign() =>
            BeginReign(CurrentCapoName(), true);

        public int CurrentReignDays =>
            Mathf.Max(1, CurrentDay() - ReignStartDay + 1);
        public int CurrentReignLaundered => Mathf.Max(0,
            TotalCleanLaundered() - LaunderBaseline);
        public int CurrentRegionsConquered => UnlockedRegionCount();

        void HandleSuccessionRequired()
        {
            var lt = LieutenantSystem.Instance;
            if (lt == null) return;
            // Career/Sandbox tanpa letnan: Capo lolos (Tahap 14),
            // pemerintahannya berlanjut — bukan kejatuhan.
            var save = SaveLoadManager.Instance;
            bool hardcore = save != null &&
                            save.Mode == GameMode.Hardcore;
            if (lt.HiredCount == 0 && !hardcore)
            {
                LastMessage = ReignCapoName +
                              " lolos dari raid federal; " +
                              "pemerintahannya berlanjut.";
                Debug.Log("TAHAP41_LOLOS " + LastMessage);
                return;
            }
            RecordDownfall(lt.SuccessionReason);
        }

        /// <summary>
        /// Catat kejatuhan Capo yang sedang memerintah ke buku
        /// sejarah permanen (sekali per pemerintahan).
        /// </summary>
        public bool RecordDownfall(string cause)
        {
            if (RecordedForReign) return false;
            var save = SaveLoadManager.Instance;
            var entry = new LegacyEntry
            {
                capoName = string.IsNullOrEmpty(ReignCapoName)
                    ? CurrentCapoName() : ReignCapoName,
                daysSurvived = CurrentReignDays,
                cleanLaundered = CurrentReignLaundered,
                regionsConquered = CurrentRegionsConquered,
                causeOfDownfall = string.IsNullOrEmpty(cause)
                    ? "Jatuh dari takhta kartel." : cause,
                mode = save != null
                    ? GameSession.ModeName(save.Mode) : "Career",
                endedAtUtc = DateTime.UtcNow
                    .ToString("yyyy-MM-dd HH:mm:ss"),
            };
            _entries.Add(entry);
            while (_entries.Count > MaxEntries)
                _entries.RemoveAt(0);
            RecordedForReign = true;
            SaveLegacy();
            LastMessage = "Sejarah mencatat: " + entry.capoName +
                          " jatuh sesudah " + entry.daysSurvived +
                          " hari, mencuci $" +
                          entry.cleanLaundered.ToString("N0") +
                          ", menguasai " + entry.regionsConquered +
                          " wilayah.";
            Debug.Log("TAHAP41_JATUH " + LastMessage +
                      " sebab=" + entry.causeOfDownfall +
                      " totalCatatan=" + _entries.Count);
            OnLegacyChanged?.Invoke();
            return true;
        }

        // ------------------------------------------------ ringkasan
        public int TotalDaysAllCapos
        {
            get { int n = 0; foreach (var e in _entries)
                      n += e.daysSurvived; return n; }
        }
        public int TotalLaunderedAllCapos
        {
            get { int n = 0; foreach (var e in _entries)
                      n += e.cleanLaundered; return n; }
        }
        public LegacyEntry LongestReign
        {
            get
            {
                LegacyEntry best = null;
                foreach (var e in _entries)
                    if (best == null ||
                        e.daysSurvived > best.daysSurvived) best = e;
                return best;
            }
        }

        // ---------------------------------------------- file legacy
        public void SaveLegacy()
        {
            try
            {
                File.WriteAllText(LegacyPath, JsonUtility.ToJson(
                    new LegacyData { entries =
                        new List<LegacyEntry>(_entries) }, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning("TAHAP41 simpan legacy: " +
                                 e.Message);
            }
        }

        public void LoadLegacy()
        {
            _entries.Clear();
            var data = PeekLegacy();
            if (data != null && data.entries != null)
                _entries.AddRange(data.entries);
        }

        /// <summary>Baca buku sejarah tanpa instance (Main Menu).</summary>
        public static LegacyData PeekLegacy()
        {
            try
            {
                if (!File.Exists(LegacyPath)) return null;
                return JsonUtility.FromJson<LegacyData>(
                    File.ReadAllText(LegacyPath));
            }
            catch { return null; }
        }

        /// <summary>
        /// Kosongkan buku sejarah. HANYA untuk perekam preview /
        /// pengujian — tidak ada tombol pemain untuk ini, sejarah
        /// dinasti bersifat permanen di game.
        /// </summary>
        public void ClearLegacyForTesting()
        {
            _entries.Clear();
            SaveLegacy();
            OnLegacyChanged?.Invoke();
        }

        // ------------------------------------------- save JSON game
        /// <summary>Pulihkan baseline pemerintahan dari save.</summary>
        public void RestoreState(string reignCapo, int reignStartDay,
                                 int launderBaseline, bool recorded)
        {
            ReignCapoName = string.IsNullOrEmpty(reignCapo)
                ? CurrentCapoName() : reignCapo;
            ReignStartDay = Mathf.Max(1, reignStartDay);
            LaunderBaseline = Mathf.Max(0, launderBaseline);
            RecordedForReign = recorded;
            LoadLegacy(); // sejarah selalu dari file permanen
            OnLegacyChanged?.Invoke();
        }

        // -------------------------------------------------- helper
        static string CurrentCapoName()
        {
            var lt = LieutenantSystem.Instance;
            return lt != null ? lt.CapoName
                              : LieutenantSystem.InitialCapoName;
        }

        static int CurrentDay()
        {
            var ledger = DailyLedgerManager.Instance;
            return ledger != null ? ledger.CurrentDay : 1;
        }

        /// <summary>Total CleanCash hasil cuci semua jalur.</summary>
        public static int TotalCleanLaundered()
        {
            int n = 0;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
                foreach (var b in eco.Buildings)
                    if (b is LaunderingBuilding laundry)
                        n += laundry.TotalLaundered;
            var crypto = CryptoOffshoreSystem.Instance;
            if (crypto != null) n += crypto.TotalCleanReceived;
            return n;
        }

        public static int UnlockedRegionCount()
        {
            var tm = TerritoryManager.Instance;
            if (tm == null || tm.regions == null) return 0;
            int n = 0;
            foreach (var r in tm.regions)
                if (r != null && r.unlocked) n++;
            return n;
        }
    }
}
