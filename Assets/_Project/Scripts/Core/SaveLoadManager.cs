using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Logistics;

namespace GameTycoon.Core
{
    /// <summary>Mode permainan Tahap 14 (dipilih di Main Menu).</summary>
    public enum GameMode { Career = 0, Hardcore = 1, Sandbox = 2 }

    /// <summary>
    /// Pilihan dari Main Menu yang dibawa ke scene Main: mode + aksi
    /// (game baru / lanjutkan save). Statis agar selamat pindah scene.
    /// </summary>
    public static class GameSession
    {
        public enum Pending { None, NewGame, Continue }
        public static GameMode Mode = GameMode.Career;
        public static Pending PendingAction = Pending.None;
        // Tahap 39: konfigurasi Custom Scenario dari menu utama.
        public static bool HasCustomScenario;
        public static string ScenarioSeed =
            CustomScenarioSystem.DefaultSeed;
        public static int ScenarioStartingCleanCash =
            CustomScenarioSystem.DefaultStartingCleanCash;
        public static float ScenarioPoliceAggression =
            CustomScenarioSystem.DefaultPoliceAggression;
        public static int ScenarioRivalCount =
            CustomScenarioSystem.DefaultRivalCount;

        public static string ModeName(GameMode mode) =>
            mode == GameMode.Hardcore ? "Hardcore Survival" :
            mode == GameMode.Sandbox ? "Sandbox" : "Career / Campaign";
    }

    /// <summary>
    /// Tahap 14: Save/Load JSON di Application.persistentDataPath +
    /// auto-save 30 detik + mode permainan.
    ///
    /// Yang disimpan (keadaan nyata sistem Tahap 1-13): mode, CleanCash,
    /// DirtyCash, GlobalHeat, wilayah terbuka, riset selesai, bangunan
    /// pemain (jenis, posisi, rotasi, level, stok, penjaga, integritas),
    /// tile jalan, jumlah + posisi truk kurir, letnan direkrut + tugasnya,
    /// Capo, strike raid, posisi kamera, volume audio, lama bermain.
    /// Launderette reveal wilayah tidak diduplikasi: keadaannya mengikuti
    /// status unlock wilayah. Muatan/jalur truk dan cooldown suap tidak
    /// disimpan (truk mulai Idle di posisi save).
    ///
    /// Mode: Career normal; Hardcore = permadeath (suksesi Capo tanpa
    /// letnan tersisa = game over, save dihapus); Sandbox = CleanCash
    /// tanpa batas (diisi ulang otomatis).
    /// </summary>
    public class SaveLoadManager : MonoBehaviour
    {
        public static SaveLoadManager Instance { get; private set; }

        public const float AutoSaveIntervalSeconds = 30f;
        public const int SandboxCleanCash = 999999999;
        public const string SaveFileName = "cartel_tycoon_save.json";
        // Tahap 46: awalan kode ekspor/impor (Base64 GZip JSON).
        public const string SaveCodePrefix = "CTM1.";

        public GameMode Mode { get; private set; } = GameMode.Career;
        public bool IsHardcoreGameOver { get; private set; }
        public float SecondsToAutoSave =>
            Mathf.Max(0f, AutoSaveIntervalSeconds - _autoSaveTimer);
        public int SaveCount { get; private set; }
        public int LoadCount { get; private set; }
        public string LastSaveInfo { get; private set; } = "belum ada save";
        public float PlaySeconds { get; private set; }
        // Tahap 46: statistik ekspor/impor kode simpanan.
        public bool IsSessionStarted => _started;
        public int SaveCodeExportCount { get; private set; }
        public int SaveCodeImportCount { get; private set; }
        public int LastSaveCodeLength { get; private set; }
        public string LastSaveCodeMessage { get; private set; } = "";

        /// <summary>UI mendengarkan: pesan status save/load/mode.</summary>
        public event Action<string> OnStatusMessage;
        /// <summary>Hardcore permadeath terjadi (UI tampilkan layar akhir).</summary>
        public event Action OnHardcoreGameOver;

        public static string SavePath =>
            Path.Combine(Application.persistentDataPath, SaveFileName);
        public static bool SaveExists => File.Exists(SavePath);

        float _autoSaveTimer;
        bool _initialized;
        bool _started;
        bool _subscribedSuccession;

        void Awake() => Init();

        /// <summary>Inisialisasi singleton (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            if (_initialized) { Instance = this; return; }
            _initialized = true;
            Instance = this;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60; // kunci 60 FPS (Tahap 14)
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }

        void Start()
        {
            Init();
            BeginSession();
        }

        /// <summary>
        /// Terapkan pilihan Main Menu. Di game dipanggil Start; perekam
        /// preview memanggil manual. Tanpa pilihan menu (main langsung
        /// dari scene Main) = Career baru tanpa memuat save.
        /// </summary>
        public void BeginSession()
        {
            // Fix crash Android v2: satu manager reset gagal
            // tidak boleh menjatuhkan transisi menu -> Main.
            try { BeginSessionInternal(); }
            catch (Exception ex)
            {
                Debug.LogError("FIXV2 BeginSession gagal " +
                               "(game lanjut): " + ex);
                try { ApplyModeStart(); } catch { }
            }
        }

        void BeginSessionInternal()
        {
            if (_started) return;
            _started = true;
            SubscribeSuccession();
            var pending = GameSession.PendingAction;
            GameSession.PendingAction = GameSession.Pending.None;
            if (pending == GameSession.Pending.Continue && SaveExists)
            {
                if (LoadGame()) return;
            }
            Mode = GameSession.Mode;
            if (pending == GameSession.Pending.NewGame)
            {
                DeleteSave();
                // FIX saldo awal: game baru WAJIB mulai dari
                // startingCleanCash (5000), bukan sisa sesi
                // Sandbox/preview/save sebelumnya. Dulu tidak ada
                // reset ekonomi sama sekali di jalur ini
                // (ResetScenario memakai setStartingCash=false),
                // jadi Career bisa mulai dengan saldo raksasa.
                // Dilakukan paling awal agar kegagalan reset
                // sistem lain tidak membatalkan reset saldo.
                // Skenario kustom menimpa nilai ini di bawah;
                // Sandbox diisi ulang ApplyModeStart.
                var ecoStart = EconomyAndHeatManager.Instance;
                if (ecoStart != null) ecoStart.ResetForNewGame();
                // Jalan pemain sesi sebelumnya tidak boleh bocor
                // ke game baru (registry statis selamat pindah
                // scene); highway bawaan di-seed ulang.
                var roadsNew = FindFirstObjectByType<RoadPlacementSystem>();
                if (roadsNew != null) roadsNew.ClearAllRoads();
                PlaySeconds = 0f;
                _autoSaveTimer = 0f;
                IsHardcoreGameOver = false;
                if (StoryCampaignManager.Instance != null)
                    StoryCampaignManager.Instance.ResetStory();
                // Tahap 20: game baru = teror/reputasi/kontrak bersih.
                var ecoNew = EconomyAndHeatManager.Instance;
                if (ecoNew != null) ecoNew.RestoreTerrorState(0f, 0);
                if (DynamicContractManager.Instance != null)
                    DynamicContractManager.Instance.ResetContracts();
                // Tahap 21: game baru = statistik pos/suap bersih.
                if (PoliceCheckpointSystem.Instance != null)
                    PoliceCheckpointSystem.Instance.ResetCheckpoints();
                // Tahap 23: game baru = buku harian bersih Hari 1.
                if (DailyLedgerManager.Instance != null)
                    DailyLedgerManager.Instance.ResetLedger();
                // Tahap 24: game baru = rute udara bersih.
                if (AirLogisticsSystem.Instance != null)
                    AirLogisticsSystem.Instance.ResetAirLogistics();
                // Tahap 25: game baru = rival bermusuhan lagi.
                if (DiplomacyTurfWarSystem.Instance != null)
                    DiplomacyTurfWarSystem.Instance.ResetDiplomacy();
                // Tahap 30: game baru = tanpa pinjaman/aset mewah.
                if (BankLoanLuxurySystem.Instance != null)
                    BankLoanLuxurySystem.Instance.ResetBankLuxury();
                // Tahap 31: game baru = kecepatan 1x, analitik bersih.
                if (TimeControlAnalyticsSystem.Instance != null)
                    TimeControlAnalyticsSystem.Instance
                        .ResetTimeAnalytics();
                // Tahap 32: game baru = tanpa peristiwa dunia,
                // jadwal acak pertama 3-5 hari.
                if (DynamicWorldEventManager.Instance != null)
                    DynamicWorldEventManager.Instance
                        .ResetWorldEvents();
                // Tahap 33: game baru = cuaca cerah, jadwal badai
                // pasir acak pertama 2-4 hari.
                if (DayNightCycleManager.Instance != null)
                    DayNightCycleManager.Instance.ResetWeather();
                // Tahap 36: game baru = rute laut bersih.
                if (SeaSmugglingSystem.Instance != null)
                    SeaSmugglingSystem.Instance.ResetSeaSmuggling();
                // Tahap 37: game baru = jaringan informan kosong.
                if (InformantNetworkSystem.Instance != null)
                    InformantNetworkSystem.Instance.ResetInformants();
                // Tahap 38: game baru = statistik kripto bersih.
                if (CryptoOffshoreSystem.Instance != null)
                    CryptoOffshoreSystem.Instance.ResetCrypto();
                // Tahap 39: game baru = skenario kustom dari menu
                // (seed + CleanCash awal + agresi polisi + rival)
                // atau bawaan bila mode biasa dipilih.
                var scenarioNew = CustomScenarioSystem.Instance;
                if (scenarioNew != null)
                {
                    if (GameSession.HasCustomScenario)
                        scenarioNew.ApplyScenario(
                            GameSession.ScenarioSeed,
                            GameSession.ScenarioStartingCleanCash,
                            GameSession.ScenarioPoliceAggression,
                            GameSession.ScenarioRivalCount, true);
                    else
                        scenarioNew.ResetScenario();
                }
                // Konfigurasi skenario sekali pakai: jangan
                // terbawa ke game baru berikutnya.
                GameSession.HasCustomScenario = false;
                // Tahap 40: game baru = tutorial dari langkah 1.
                if (GuidedTutorialManager.Instance != null)
                    GuidedTutorialManager.Instance.ResetTutorial();
                // Tahap 41: game baru = pemerintahan Capo segar;
                // buku sejarah dinasti TIDAK dihapus.
                if (CartelHallOfFame.Instance != null)
                    CartelHallOfFame.Instance.BeginNewGameReign();
                // Tahap 34: game baru = XP/skill letnan dari Lv1.
                if (LieutenantSystem.Instance != null)
                    LieutenantSystem.Instance.ResetSkills();
                // Tahap 43: game baru = tanpa laporan offline.
                if (OfflineEarningsManager.Instance != null)
                    OfflineEarningsManager.Instance.ResetOffline();
                // Tahap 44: game baru = streak login hari 1.
                if (DailyQuestManager.Instance != null)
                    DailyQuestManager.Instance.ResetDailyQuests();
                // Tahap 47: game baru = radio kanal 1 menyala.
                if (MexicanRadioSystem.Instance != null)
                    MexicanRadioSystem.Instance.ResetRadio();
                // Tahap 48: game baru = statistik Codex nol.
                if (ActionCameraCodexSystem.Instance != null)
                    ActionCameraCodexSystem.Instance.ResetCodex();
                // Tahap 49: game baru = koran kosong, pool nol.
                if (EventHistorySystem.Instance != null)
                    EventHistorySystem.Instance.ResetHistory();
                if (ObjectPoolManager.Instance != null)
                    ObjectPoolManager.Instance.ResetPools();
                // Tahap 50: game baru = peta Normal.
                if (TacticalMapOverlaySystem.Instance != null)
                    TacticalMapOverlaySystem.Instance
                        .ResetTactical();
                // Tahap 51: game baru = pasar AmUtara, garasi
                // kosong, kalender Januari Tahun 1.
                if (GlobalTradeSystem.Instance != null)
                    GlobalTradeSystem.Instance.ResetGlobalTrade();
                // Tahap 52: game baru = tanpa terowongan/agen.
                if (UndergroundNetworkSystem.Instance != null)
                    UndergroundNetworkSystem.Instance
                        .ResetUnderground();
                // Tahap 53: game baru = moral 70, tanpa vassal.
                if (DisasterMoraleVassalSystem.Instance != null)
                    DisasterMoraleVassalSystem.Instance
                        .ResetDisasterMoraleVassal();
                // Tahap 54: game baru = tanpa suaka, kurs 17.
                if (EndgameSmugglingSystem.Instance != null)
                    EndgameSmugglingSystem.Instance
                        .ResetEndgame();
                ApplyModeStart();
                SaveGame("game baru " + GameSession.ModeName(Mode));
            }
            else
            {
                // Tanpa pilihan menu (main langsung dari scene
                // Main / perekam): Career segar. Mode statis sisa
                // sesi Sandbox sebelumnya tidak boleh terbawa,
                // dan saldo kembali ke awal (perekam mengatur
                // saldo demo sesudah BeginSession).
                Mode = GameMode.Career;
                GameSession.Mode = GameMode.Career;
                GameSession.HasCustomScenario = false;
                var ecoFresh = EconomyAndHeatManager.Instance;
                if (ecoFresh != null) ecoFresh.ResetForNewGame();
                var roadsFresh = FindFirstObjectByType<RoadPlacementSystem>();
                if (roadsFresh != null) roadsFresh.ClearAllRoads();
                ApplyModeStart();
            }
            Debug.Log("TAHAP14_SESSION mode=" + Mode + " pending=" + pending);
        }

        void ApplyModeStart()
        {
            if (Mode == GameMode.Sandbox) TopUpSandbox();
        }

        void TopUpSandbox()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null && eco.CleanCash < 100000000)
                eco.RestoreState(SandboxCleanCash, eco.DirtyCash,
                                 eco.GlobalHeat);
        }

        void SubscribeSuccession()
        {
            if (_subscribedSuccession) return;
            var lt = LieutenantSystem.Instance;
            if (lt == null) return;
            lt.OnSuccessionRequired += HandleSuccessionRequired;
            _subscribedSuccession = true;
        }

        void HandleSuccessionRequired()
        {
            var lt = LieutenantSystem.Instance;
            if (lt == null || lt.HiredCount > 0) return;
            if (Mode == GameMode.Hardcore)
            {
                // Permadeath: tidak ada letnan untuk suksesi.
                IsHardcoreGameOver = true;
                DeleteSave();
                // Tahap 31: pause paksa, pilihan kecepatan utuh.
                if (TimeControlAnalyticsSystem.Instance != null)
                    TimeControlAnalyticsSystem.Instance
                        .SetForcedPause(true);
                else if (Application.isPlaying) Time.timeScale = 0f;
                Debug.Log("TAHAP14_HARDCORE_GAMEOVER capo=" + lt.CapoName +
                          " saveDihapus=True");
                OnStatusMessage?.Invoke(
                    "HARDCORE: Capo jatuh tanpa letnan tersisa. " +
                    "Kerajaan runtuh (permadeath).");
                OnHardcoreGameOver?.Invoke();
            }
            else
            {
                // Career/Sandbox: Capo lolos, strike raid direset agar
                // game tidak terkunci di layar suksesi tanpa kandidat.
                lt.RestoreState(lt.HiredIndices,
                    new Dictionary<int, BuildingBase>(), lt.CapoIndex, 0,
                    lt.TotalSalariesPaid);
                // Tahap 31: lepas pause paksa, kecepatan pilihan pulih.
                if (TimeControlAnalyticsSystem.Instance != null)
                    TimeControlAnalyticsSystem.Instance
                        .SetForcedPause(false);
                else if (Application.isPlaying) Time.timeScale = 1f;
                Debug.Log("TAHAP14_CAPO_LOLOS mode=" + Mode);
                OnStatusMessage?.Invoke(
                    "Capo lolos dari raid federal! Strike raid direset.");
            }
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Timer auto-save 30 detik (perekam memanggil manual).</summary>
        public void Tick(float deltaTime)
        {
            if (!_started || IsHardcoreGameOver) return;
            PlaySeconds += deltaTime;
            _autoSaveTimer += deltaTime;
            if (Mode == GameMode.Sandbox) TopUpSandbox();
            if (_autoSaveTimer >= AutoSaveIntervalSeconds)
            {
                _autoSaveTimer = 0f;
                SaveGame("auto-save");
            }
        }

        float _lastLifecycleSaveAt = -10f;

        /// <summary>
        /// Simpan saat aplikasi masuk latar (pause/focus hilang).
        /// SaveGame menulis savedAtUtc = UTC sekarang, jadi
        /// OfflineEarningsManager menghitung dari titik ini.
        /// Pause + focus biasanya datang berpasangan: dedupe
        /// 1 detik agar file tidak ditulis dua kali.
        /// </summary>
        public void LifecycleSave(string reason)
        {
            if (!_started || IsHardcoreGameOver) return;
            float now = Time.realtimeSinceStartup;
            if (now - _lastLifecycleSaveAt < 1f) return;
            _lastLifecycleSaveAt = now;
            SaveGame(reason);
        }

        void OnApplicationPause(bool paused)
        {
            if (paused) LifecycleSave("pause");
        }

        void OnApplicationFocus(bool hasFocus)
        {
            if (!hasFocus) LifecycleSave("focus hilang");
        }

        void OnApplicationQuit()
        {
            if (_started && !IsHardcoreGameOver) SaveGame("keluar");
        }

        void OnDestroy()
        {
            if (_subscribedSuccession && LieutenantSystem.Instance != null)
                LieutenantSystem.Instance.OnSuccessionRequired -=
                    HandleSuccessionRequired;
            if (Instance == this) Instance = null;
        }

        /// <summary>Simpan lalu kembali ke Main Menu.</summary>
        public void SaveAndReturnToMenu()
        {
            if (!IsHardcoreGameOver) SaveGame("ke menu");
            GameSession.PendingAction = GameSession.Pending.None;
            // Tahap 31: menu selalu kecepatan normal.
            if (TimeControlAnalyticsSystem.Instance != null)
                TimeControlAnalyticsSystem.Instance.ResetSpeedForMenu();
            else Time.timeScale = 1f;
            if (Application.isPlaying)
                GameTycoon.UI.MainMenuUI.LoadSceneAsyncSafe(
                    this, "MainMenu");
        }

        public static void DeleteSave()
        {
            try { if (File.Exists(SavePath)) File.Delete(SavePath); }
            catch (Exception e) { Debug.LogWarning("TAHAP14 hapus save: " + e.Message); }
        }

        // ------------------------------------------------------ data save
        [Serializable]
        public class BuildingData
        {
            public string kind;          // buildingName prefab
            public float x, y, z, rotY;
            public int level = 1;
            public int storedGoods, storedInput;   // Production
            public int storedRaw, storedProcessed; // Warehouse
            public int totalRefined, totalStored, totalLaundered;
            public int goodsSold, dirtyEarned;     // ExportDock
            public int guards;                     // Tahap 13
            public float integrity = 100f;
            // Tahap 17 Packaging: storedInput=Processed menunggu,
            // storedGoods=Concealed siap kirim.
            public int totalPacked;
            public int stockRating;
            public int stockCover;
            // Tahap 18: DirtyCash fisik di brankas tas uang bangunan.
            public int vaultStored;
            // Tahap 22: inspector prioritas kurir + saklar Pause
            // (save lama = Normal, aktif) dan total pendapatan
            // bisnis legal kedok.
            public int priority = 1;
            public bool paused;
            public int frontTotalEarned;
            // Tahap 24: buffer barang pangkalan udara (brankas tas
            // uangnya memakai vaultStored Tahap 18).
            public int airBufferGoods;
            // Tahap 26: kondisi struktural (save lama = 100% utuh).
            public float structuralCondition = 100f;
            // Tahap 36: buffer barang Hidden Cove Dock (brankas
            // tas uangnya memakai vaultStored Tahap 18).
            public int seaBufferGoods;
            // Tahap 38: total konversi digital + audit kantor kripto
            // (save lama = belum ada kantor kripto).
            public int cryptoTotalDirty, cryptoTotalClean;
            public int cryptoCycles, cryptoAudits;
            // Tahap 52: stok terselamatkan + total penyelamatan
            // safe house (isi brankas memakai vaultStored).
            public int safeRescuedStock;
            public int safeTotalRescuedCash;
            public int safeTotalRescuedStock;
        }

        // Tahap 52: satu terowongan (indeks ke daftar buildings).
        [Serializable]
        public class TunnelData
        {
            public int aIndex = -1;
            public int bIndex = -1;
            public int transfers;
            public int unitsMoved;
        }

        // Tahap 24: satu rute udara (indeks ke daftar buildings).
        [Serializable]
        public class AirRouteData
        {
            public int homeIndex = -1;
            public int destIndex = -1;
            public int cargoKind;   // AirCargoKind
            public int phase;       // AirLogisticsSystem.RoutePhase
            public bool atHome = true;
            public float progress;
            public int cargoAmount;
        }

        // Tahap 36: satu rute laut (indeks dermaga ke buildings).
        [Serializable]
        public class SeaRouteData
        {
            public int dockIndex = -1;
            public int vesselKind;  // SeaVesselKind
            public bool nightOnly = true;
            public int phase;       // SeaSmugglingSystem.RoutePhase
            public float progress;
            public int cargoAmount;
            public int cargoRating;
            public int cargoCover;  // CoverKind
        }

        // Tahap 37: satu informan aktif (indeks lokasi jaringan).
        [Serializable]
        public class InformantData
        {
            public int siteIndex = -1;
            public float paidSecondsLeft;
            public int weeksPaid;
        }

        [Serializable]
        public class RoadData
        {
            public int cellX, cellY, kind;
            // Tahap 26: kondisi tile jalan (save lama = 100% utuh).
            public float condition = 100f;
        }

        [Serializable]
        public class TruckData { public float x, y, z; }

        [Serializable]
        public class LieutenantData
        {
            public int index;
            public int buildingIndex = -1; // indeks buildings, -1 = bebas
            public int regionIndex = -1;   // bila tugas di reveal wilayah
            // Tahap 19: loyalitas & gaji terlewat (save lama = 80%).
            public float loyalty = 80f;
            public int missedSalaries;
            public float heatExposure;
        }

        [Serializable]
        public class SaveData
        {
            public int version = 1;
            public string savedAtUtc;
            public int mode;
            public int cleanCash, dirtyCash;
            public float globalHeat;
            public List<bool> unlockedRegions = new List<bool>();
            public List<int> research = new List<int>();
            public List<BuildingData> buildings = new List<BuildingData>();
            public List<RoadData> roads = new List<RoadData>();
            public List<TruckData> trucks = new List<TruckData>();
            public List<LieutenantData> lieutenants = new List<LieutenantData>();
            // Tahap 34: XP/level/poin/tier skill semua letnan
            // (termasuk Capo & yang pernah berkhianat; save lama
            // tanpa field ini = progres mulai dari Lv1).
            public List<LieutenantSystem.SkillSaveState>
                lieutenantSkills =
                new List<LieutenantSystem.SkillSaveState>();
            public int capoIndex = -1;
            public int raidStrikes;
            public int totalSalariesPaid;
            public float camX, camY, camZ, camYaw, camZoom;
            public bool hasCamera;
            public float musicVolume = 0.7f, sfxVolume = 0.9f;
            public float playSeconds;
            // Tahap 16: kampanye cerita (save lama = misi 1 dari awal).
            public int storyMission;
            public int storyBaseline;
            public int storyStage;
            public List<int> storyChoices = new List<int>();
            public float storyTruceSeconds;
            // Tahap 17: penyamaran komoditas legal.
            public int concealmentCover = 1; // AvocadoCrates
            public int shipmentsPassed, shipmentsFailed, goodsSeized;
            // Tahap 18: konvoi tas uang fisik + van lapis baja.
            public List<TruckData> vans = new List<TruckData>();
            public int cashCollected, cashDelivered, cashTrips;
            // Tahap 19: statistik pengkhianatan letnan.
            public int betrayalCount, totalStolenDirtyCash;
            public int totalMissedSalaries, daysElapsed;
            public string lastBetrayalMessage = "";
            // Tahap 20: teror nasional, reputasi, kontrak dinamis.
            public float terrorScore;
            public int reputation;
            public int contractState; // 0 none, 1 offered, 2 active
            public string contractBuyer = "";
            public int contractCrates, contractDelivered;
            public float contractSecondsLeft, contractTimeLimit;
            public int contractBonus, contractRepBonus;
            public int contractsOffered, contractsCompleted;
            public int contractsFailed, contractTotalBonus;
            // Tahap 21: pos pemeriksaan jalan raya + suap petugas.
            public int checkpointInspections, checkpointPassed;
            public int checkpointFailed, checkpointAmbushes;
            public int checkpointSeizedUnits, checkpointCashSeized;
            public int checkpointBribesPaid, checkpointTotalBribePaid;
            public float checkpointBribeSecondsLeft;
            // Tahap 23: buku keuangan harian (hari berjalan +
            // ringkasan hari terakhir yang ditutup).
            public int ledgerDay = 1;
            public float ledgerDayFraction =
                DailyLedgerManager.StartDayFraction;
            public DailyLedgerManager.DayTotals ledgerCurrent =
                new DailyLedgerManager.DayTotals();
            public DailyLedgerManager.DayTotals ledgerLastDay =
                new DailyLedgerManager.DayTotals();
            public int ledgerDaysClosed;
            // Tahap 24: rute udara aktif + statistik penerbangan.
            public List<AirRouteData> airRoutes =
                new List<AirRouteData>();
            public int airFlights, airGoodsFlown, airCashFlown;
            public int airFuelSpent;
            // Tahap 25: diplomasi & turf war (keadaan 3 kartel rival
            // + statistik; misi regu berjalan tidak disimpan).
            public List<DiplomacyRivalData> diplomacyRivals =
                new List<DiplomacyRivalData>();
            public int diplomacyTruces, diplomacyPacts;
            public int diplomacyAssaults, diplomacySabotages;
            public int diplomacyCaptured, diplomacyLoot;
            public int diplomacyPactIncome, diplomacyTribute;
            public int diplomacySpent;
            // Tahap 26: statistik perawatan & perbaikan.
            public int maintenanceBuildingRepairs;
            public int maintenanceRoadTilesRepaired;
            public int maintenanceRepairSpent;
            // Tahap 27: statistik mode foto.
            public int photoPhotosTaken;
            // Tahap 28: wali kota wilayah + pemilu & dana kampanye.
            public List<MayorData> mayors = new List<MayorData>();
            public int mayorElectionsHeld, mayorElectionsWon;
            public int mayorCampaignSpent;
            // Tahap 29: kemakmuran & opini kota netral + statistik.
            public List<TownData> towns = new List<TownData>();
            public int townSupplies, townSupplySpent;
            public int townTipsFired, townTipsSuppressed;
            public int townGunfights;
            // Tahap 30: pinjaman bank darurat + aset mewah.
            public int loanOutstanding, loanOriginal;
            public int loanDays, loanMissedPayments;
            public int loanTotalBorrowed, loanTotalRepaid;
            public int loanTotalInterest;
            public List<bool> luxuryOwned = new List<bool>();
            public int luxurySpent;
            // Tahap 31: kecepatan pilihan + riwayat analitik 7 hari.
            public bool timeControlSaved;
            public int timeSpeed = 1;
            public List<DailyLedgerManager.DayTotals>
                analyticsHistory =
                    new List<DailyLedgerManager.DayTotals>();
            // Tahap 32: peristiwa dunia aktif + jadwal + statistik.
            public bool worldEventSaved;
            public int worldEventActive;
            public float worldEventSecondsLeft;
            public float worldEventNextSeconds;
            public int worldEventLast;
            public int worldEventTotal;
            public int worldEventCrackdowns;
            public int worldEventBooms;
            public int worldEventScandals;
            // Tahap 33: badai pasir aktif + jadwal + total
            // (jam hari disimpan lewat buku harian Tahap 23).
            public bool weatherSaved;
            public bool sandstormActive;
            public float sandstormSecondsLeft;
            public float sandstormNextSeconds;
            public int sandstormTotal;
            // Tahap 35: pencapaian terbuka + skin terpasang +
            // hitungan raid + total hadiah (save lama = kosong).
            public List<int> achievementsUnlocked = new List<int>();
            public int vehicleSkin;
            public int headquartersSkin;
            public int raidsSurvived;
            public int fiveStarRaidsSurvived;
            public int achievementRewardCash;
            // Tahap 36: rute laut aktif + statistik pelayaran
            // (save lama = tidak ada rute laut).
            public List<SeaRouteData> seaRoutes =
                new List<SeaRouteData>();
            public int seaVoyages, seaGoodsShipped, seaGoodsSeized;
            public int seaDetections, seaDirtyEarned, seaFuelSpent;
            // Tahap 37: informan aktif + sisa retainer + statistik
            // jaringan (save lama = belum ada informan).
            public List<InformantData> informants =
                new List<InformantData>();
            public int intelRetainersPaid, intelWeeksPaid;
            public int intelWarnings, intelArrived, intelCalledOff;
            public int intelBurned, intelLostNoPay;
            // Tahap 38: statistik sistem kripto/offshore
            // (save lama = belum ada konversi digital).
            public int cryptoSystemDirty, cryptoSystemClean;
            public int cryptoSystemAudits;
            public float cryptoSystemAuditHeat;
            // Tahap 39: konfigurasi skenario kustom + statistik
            // panen/dagang (save lama = bawaan MEXICO001).
            public string scenarioSeed = "";
            public int scenarioStartingCleanCash;
            public float scenarioPoliceAggression;
            public int scenarioRivalCount =
                CustomScenarioSystem.DefaultRivalCount;
            public int scenarioHarvests, scenarioTrades;
            public int scenarioHarvestDirty, scenarioTradeClean;
            // Tahap 40: langkah tutorial terpandu + statistik
            // (save lama = tutorial dari langkah 1).
            public int tutorialStep;
            public bool tutorialCompleted, tutorialSkipped;
            public int tutorialStepsCompleted;
            public int tutorialTimesSkipped, tutorialTimesCompleted;
            public float tutorialActiveSeconds;
            // Tahap 41: baseline pemerintahan Capo berjalan
            // (buku sejarahnya sendiri di file legacy permanen;
            // save lama = pemerintahan mulai dari hari load).
            public string hallReignCapo = "";
            public int hallReignStartDay = 1;
            public int hallLaunderBaseline;
            public bool hallRecorded;
            // Tahap 42: branding kartel (nama, emblem, warna
            // primer/sekunder; save lama = branding dari file
            // branding tersendiri / bawaan).
            public string brandCartelName = "";
            public int brandEmblemIndex;
            public int brandPrimaryIndex;
            public int brandSecondaryIndex = 2;
            // Tahap 43: pendapatan offline (pending Welcome
            // Back yang belum diklaim + statistik klaim;
            // savedAtUtc di atas adalah timestamp UTC-nya;
            // save lama = semuanya nol).
            public int offlinePendingFront, offlinePendingLaunder;
            public double offlinePendingSeconds;
            public double offlinePendingRawSeconds;
            public int offlinePendingFrontCount;
            public int offlinePendingLaunderCount;
            public int offlinePendingDirtyConsumed;
            public int offlineTotalEarned, offlineTotalClaims;
            public int offlineLastEarned;
            public double offlineLastSeconds;
            public string offlineLastClaimUtc = "";
            // Tahap 44: misi harian + login beruntun
            // (tanggal lokal perangkat; save lama = mulai
            // streak hari ini, misi hari ini).
            public string dailyQuestDate = "";
            public List<DailyQuestManager.QuestState> dailyQuests =
                new List<DailyQuestManager.QuestState>();
            public string dailyLastLoginDate = "";
            public int dailyLoginStreak, dailyBestStreak;
            public bool dailyLoginClaimed;
            public int dailyTotalQuests, dailyTotalLogins;
            public int dailyTotalRewardCash, dailyTotalRewardXp;
            // Tahap 45: pengaturan lengkap (master, sensitivitas
            // geser/zoom, preset grafis URP, bahasa ID/EN;
            // musik/SFX di field lama di atas; save lama =
            // bawaan master 1, sens 1, Sedang, Indonesia).
            public float settingsMasterVolume = 1f;
            public float settingsPanSensitivity = 1f;
            public float settingsZoomSensitivity = 1f;
            public int settingsQuality = 1;
            public int settingsLanguage;
            // Tahap 46: statistik ekspor/impor kode simpanan
            // Base64 (save lama = nol).
            public int saveCodeExports, saveCodeImports;
            // Tahap 47: radio Meksiko (kanal terakhir, daya,
            // statistik ganti kanal/tegangan/detik dengar;
            // save lama = kanal 1 menyala, statistik nol).
            public int radioChannel;
            public bool radioOn = true;
            public int radioSwitches, radioTensionCount;
            public float radioListenSeconds;
            // Tahap 48: kamera aksi + Cartel Codex (statistik
            // ketuk banner/terbang kamera/buka/cari/baca entri
            // + kategori & pencarian terakhir; save lama = nol).
            public int codexBannerTaps, codexFlights;
            public int codexArrivals, codexOpens;
            public int codexSearches, codexEntriesRead;
            public int codexLastCategory = -1;
            public string codexLastSearch = "";
            public string codexLastEntry = "";
            // Tahap 49: koran riwayat kejadian (entri
            // kronologis + statistik) & statistik object
            // pooling zero-GC (save lama = koran kosong).
            public List<EventHistorySystem.HistoryEntry>
                historyEntries =
                    new List<EventHistorySystem.HistoryEntry>();
            public int historyTotalRecorded;
            public int historyNewspaperOpens;
            public int historyLastCategory = -1;
            public int poolReused, poolSpawned, poolExpansions;
            // Tahap 50: mode heatmap taktis terakhir +
            // statistik ganti mode & muat ulang balancing
            // JSON (save lama = Normal, nol).
            public int tacticalMode;
            public int tacticalModeSwitches;
            public int balanceReloads;
            // Tahap 51: pasar global terpilih + demand/kuota/
            // terkirim/hasil per pasar, level garasi armada,
            // kalender tahunan + audit pajak (save lama = awal).
            public int globalDestination;
            public List<float> globalDemand = new List<float>();
            public List<int> globalQuota = new List<int>();
            public List<int> globalShipped = new List<int>();
            public List<int> globalRevenue = new List<int>();
            public List<int> fleetLevels = new List<int>();
            public int globalMarketCycles;
            public int calendarTotalDays;
            public int calendarTaxPaid;
            public int calendarAudits;
            public int calendarHarvestBooms;
            public int calendarLastAuditTax;
            public int calendarFrontBaseline;
            // Tahap 52: terowongan + agen ganda + statistik
            // sitaan/penyelamatan raid (save lama = kosong).
            public List<TunnelData> tunnels =
                new List<TunnelData>();
            public int agentLevel;
            public int agentMissions;
            public int agentMissionsOk;
            public float agentIntelSeconds;
            public string agentPredictedTarget;
            public int raidSeizures;
            public int raidSeizedCash, raidSeizedStock;
            public int raidRescuedCash, raidRescuedStock;
            // Tahap 53: bencana + moral/gaji/mogok + kontrak
            // kereta + geng vassal & upeti (save lama = moral
            // bawaan 70, statistik nol, tanpa vassal).
            public float workforceMorale;
            public int wagesDelayed, wageArrears;
            public int totalWagesPaid, totalBonusesPaid;
            public int strikesSeen;
            public int firesSeen, firesContained, droughtsSeen;
            public float totalFireDamage;
            public int trainContracts, trainUnits, trainRevenue;
            public List<int> vassalRegions = new List<int>();
            public int totalTributeCollected, tributesCollected;
            // Tahap 54: drone/kapal selam/media/suaka/
            // jalanan/kurs (save lama = nol, kurs 17).
            public int droneFlights, droneUnits, droneRevenue;
            public int subVoyages, subUnits, subRevenue;
            public int mediaCampaigns;
            public bool asylumSigned;
            public int asylumActivations;
            public int streetSold, streetRevenue;
            public float pesoRate;
            public int rateShifts;
        }

        /// <summary>Info ringkas save untuk tombol Lanjutkan di menu.</summary>
        public static SaveData PeekSave()
        {
            try
            {
                if (!SaveExists) return null;
                return JsonUtility.FromJson<SaveData>(
                    File.ReadAllText(SavePath));
            }
            catch { return null; }
        }

        bool IsRevealBuilding(BuildingBase b)
        {
            var tm = TerritoryManager.Instance;
            if (tm == null || tm.regions == null) return false;
            foreach (var r in tm.regions)
                if (r != null && r.revealRoot != null &&
                    b.transform.IsChildOf(r.revealRoot.transform))
                    return true;
            return false;
        }

        List<BuildingBase> PlayerBuildings()
        {
            var list = new List<BuildingBase>();
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return list;
            foreach (var b in eco.Buildings)
                if (b != null && b.IsPlaced && b.enabled &&
                    !IsRevealBuilding(b))
                    list.Add(b);
            return list;
        }

        /// <summary>Tulis save JSON keadaan nyata sekarang.</summary>
        public bool SaveGame(string reason = "manual")
        {
            Init();
            try
            {
                var eco = EconomyAndHeatManager.Instance;
                var data = new SaveData
                {
                    savedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss"),
                    mode = (int)Mode,
                    cleanCash = eco != null ? eco.CleanCash : 0,
                    dirtyCash = eco != null ? eco.DirtyCash : 0,
                    globalHeat = eco != null ? eco.GlobalHeat : 0f,
                    playSeconds = PlaySeconds,
                    musicVolume = GameAudioManager.MusicVolume,
                    sfxVolume = GameAudioManager.SfxVolume,
                };

                var tm = TerritoryManager.Instance;
                if (tm != null && tm.regions != null)
                    foreach (var r in tm.regions)
                        data.unlockedRegions.Add(r != null && r.unlocked);

                var research = ResearchTreeManager.Instance;
                if (research != null) data.research = research.UnlockedIndices;

                var rival = RivalCartelManager.Instance;
                var player = PlayerBuildings();
                foreach (var b in player)
                {
                    var bd = new BuildingData
                    {
                        kind = b.buildingName,
                        x = b.transform.position.x,
                        y = b.transform.position.y,
                        z = b.transform.position.z,
                        rotY = b.transform.eulerAngles.y,
                        level = b.Level,
                        guards = rival != null ? rival.GuardsAt(b) : 0,
                        integrity = rival != null ? rival.IntegrityOf(b) : 100f,
                        // Tahap 22: prioritas + Pause inspector.
                        priority = (int)b.Priority,
                        paused = b.IsPaused,
                        // Tahap 26: kondisi struktural bangunan.
                        structuralCondition = b.StructuralCondition,
                    };
                    if (b is ProductionBuilding p)
                    {
                        bd.storedGoods = p.StoredGoods;
                        bd.storedInput = p.StoredInput;
                        bd.totalRefined = p.TotalRefined;
                    }
                    else if (b is WarehouseBuilding w)
                    {
                        bd.storedRaw = w.StoredRaw;
                        bd.storedProcessed = w.StoredProcessed;
                        bd.totalStored = w.TotalStored;
                    }
                    else if (b is LaunderingBuilding l)
                        bd.totalLaundered = l.TotalLaundered;
                    else if (b is ExportDock d)
                    {
                        bd.goodsSold = d.GoodsSold;
                        bd.dirtyEarned = d.DirtyEarned;
                    }
                    else if (b is PackagingAndConcealment pk)
                    {
                        bd.storedInput = pk.StoredInput;
                        bd.storedGoods = pk.StoredConcealed;
                        bd.totalPacked = pk.TotalPacked;
                        bd.stockRating = pk.StockRating;
                        bd.stockCover = (int)pk.StockCover;
                    }
                    // Tahap 18: isi brankas tas uang bangunan ini.
                    var vault = b.GetComponent<CashVault>();
                    if (vault != null) bd.vaultStored = vault.Stored;
                    // Tahap 22: total pendapatan bisnis legal.
                    if (b is FrontBusinessBuilding front)
                        bd.frontTotalEarned = front.TotalEarned;
                    // Tahap 24: buffer barang pangkalan udara.
                    if (b is AirBaseBuilding airBase)
                        bd.airBufferGoods = airBase.StoredGoodsBuffer;
                    // Tahap 36: buffer barang dermaga rahasia.
                    if (b is HiddenCoveDock coveDock)
                        bd.seaBufferGoods = coveDock.StoredGoodsBuffer;
                    // Tahap 52: stok + total penyelamatan safe house.
                    if (b is SafeHouseBuilding safeHouse)
                    {
                        bd.safeRescuedStock = safeHouse.RescuedStock;
                        bd.safeTotalRescuedCash =
                            safeHouse.TotalRescuedCash;
                        bd.safeTotalRescuedStock =
                            safeHouse.TotalRescuedStock;
                    }
                    // Tahap 38: total konversi + audit kantor kripto.
                    if (b is CryptoOffshoreBuilding cryptoOffice)
                    {
                        bd.cryptoTotalDirty =
                            cryptoOffice.TotalConvertedDirty;
                        bd.cryptoTotalClean =
                            cryptoOffice.TotalCleanReceived;
                        bd.cryptoCycles = cryptoOffice.ConvertCycles;
                        bd.cryptoAudits = cryptoOffice.Audits;
                    }
                    data.buildings.Add(bd);
                }

                // Hanya tile jalan pemain: highway/konektor
                // bawaan seeded di-seed ulang runtime, tidak
                // ikut save JSON/Base64.
                foreach (var pair in RoadNetwork.AllTiles)
                {
                    if (RoadNetwork.IsSeeded(pair.Key)) continue;
                    data.roads.Add(new RoadData
                    {
                        cellX = pair.Key.x,
                        cellY = pair.Key.y,
                        kind = (int)pair.Value,
                        // Tahap 26: kondisi tile jalan.
                        condition = RoadNetwork.ConditionOf(pair.Key),
                    });
                }

                // Tahap 26: statistik perawatan & perbaikan.
                var maintenance = MaintenanceSystem.Instance;
                if (maintenance != null)
                {
                    data.maintenanceBuildingRepairs =
                        maintenance.TotalBuildingRepairs;
                    data.maintenanceRoadTilesRepaired =
                        maintenance.TotalRoadTilesRepaired;
                    data.maintenanceRepairSpent =
                        maintenance.TotalRepairSpent;
                }

                // Tahap 27: statistik mode foto.
                var photo = PhotoModeSystem.Instance;
                if (photo != null)
                    data.photoPhotosTaken = photo.PhotosTaken;

                // Tahap 28: keadaan wali kota + statistik pemilu.
                var mayors = RegionalMayorSystem.Instance;
                if (mayors != null)
                {
                    data.mayors = mayors.ExportMayors();
                    data.mayorElectionsHeld = mayors.ElectionsHeld;
                    data.mayorElectionsWon = mayors.ElectionsWon;
                    data.mayorCampaignSpent =
                        mayors.TotalCampaignSpent;
                }

                // Tahap 29: keadaan kota netral + statistik pasokan.
                var towns = TownProsperityManager.Instance;
                if (towns != null)
                {
                    data.towns = towns.ExportTowns();
                    data.townSupplies = towns.TotalSupplies;
                    data.townSupplySpent = towns.TotalSupplySpent;
                    data.townTipsFired = towns.TipsFired;
                    data.townTipsSuppressed = towns.TipsSuppressed;
                    data.townGunfights = towns.GunfightsInTowns;
                }

                // Tahap 30: pinjaman + kepemilikan aset mewah.
                var bank = BankLoanLuxurySystem.Instance;
                if (bank != null)
                {
                    data.loanOutstanding = bank.LoanOutstanding;
                    data.loanOriginal = bank.LoanOriginal;
                    data.loanDays = bank.LoanDaysElapsed;
                    data.loanMissedPayments = bank.MissedPayments;
                    data.loanTotalBorrowed = bank.TotalBorrowed;
                    data.loanTotalRepaid = bank.TotalRepaid;
                    data.loanTotalInterest = bank.TotalInterestPaid;
                    data.luxuryOwned = bank.ExportOwned();
                    data.luxurySpent = bank.TotalLuxurySpent;
                }

                // Tahap 31: kecepatan pilihan + riwayat analitik.
                var timeAnalytics =
                    TimeControlAnalyticsSystem.Instance;
                if (timeAnalytics != null)
                {
                    data.timeControlSaved = true;
                    data.timeSpeed = timeAnalytics.SelectedSpeed;
                    data.analyticsHistory =
                        timeAnalytics.ExportHistory();
                }

                // Tahap 32: peristiwa dunia + jadwal berikutnya.
                var worldEvents =
                    DynamicWorldEventManager.Instance;
                if (worldEvents != null)
                {
                    data.worldEventSaved = true;
                    data.worldEventActive =
                        (int)worldEvents.ActiveEvent;
                    data.worldEventSecondsLeft =
                        worldEvents.EventSecondsLeft;
                    data.worldEventNextSeconds =
                        worldEvents.NextEventSecondsLeft;
                    data.worldEventLast =
                        (int)worldEvents.LastEvent;
                    data.worldEventTotal =
                        worldEvents.TotalEventsTriggered;
                    data.worldEventCrackdowns =
                        worldEvents.CrackdownCount;
                    data.worldEventBooms = worldEvents.BoomCount;
                    data.worldEventScandals =
                        worldEvents.ScandalCount;
                }

                // Tahap 33: badai pasir + jadwal berikutnya.
                var weather = DayNightCycleManager.Instance;
                if (weather != null)
                {
                    data.weatherSaved = true;
                    data.sandstormActive = weather.SandstormActive;
                    data.sandstormSecondsLeft =
                        weather.SandstormSecondsLeft;
                    data.sandstormNextSeconds =
                        weather.NextSandstormSecondsLeft;
                    data.sandstormTotal = weather.TotalSandstorms;
                }

                // Tahap 35: pencapaian + skin terpasang.
                var achievements = AchievementManager.Instance;
                if (achievements != null)
                {
                    data.achievementsUnlocked =
                        achievements.ExportUnlocked();
                    data.vehicleSkin = (int)achievements.VehicleSkin;
                    data.headquartersSkin =
                        (int)achievements.HeadquartersSkin;
                    data.raidsSurvived = achievements.RaidsSurvived;
                    data.fiveStarRaidsSurvived =
                        achievements.FiveStarRaidsSurvived;
                    data.achievementRewardCash =
                        achievements.TotalRewardCash;
                }

                var fleet = FindFirstObjectByType<CourierFleet>();
                if (fleet != null)
                {
                    fleet.EnsureSpawned();
                    foreach (var c in fleet.Couriers)
                        if (c != null)
                            data.trucks.Add(new TruckData
                            {
                                x = c.transform.position.x,
                                y = c.transform.position.y,
                                z = c.transform.position.z,
                            });
                    // Tahap 18: posisi Van Uang Lapis Baja.
                    foreach (var v in fleet.Vans)
                        if (v != null)
                            data.vans.Add(new TruckData
                            {
                                x = v.transform.position.x,
                                y = v.transform.position.y,
                                z = v.transform.position.z,
                            });
                }

                var convoy = CashConvoySystem.Instance;
                if (convoy != null)
                {
                    data.cashCollected = convoy.TotalCollected;
                    data.cashDelivered = convoy.TotalDelivered;
                    data.cashTrips = convoy.TripsCompleted;
                }

                var lt = LieutenantSystem.Instance;
                if (lt != null)
                {
                    data.capoIndex = lt.CapoIndex;
                    data.raidStrikes = lt.RaidStrikes;
                    data.totalSalariesPaid = lt.TotalSalariesPaid;
                    data.betrayalCount = lt.BetrayalCount;
                    data.totalStolenDirtyCash = lt.TotalStolenDirtyCash;
                    data.totalMissedSalaries = lt.TotalMissedSalaries;
                    data.daysElapsed = lt.DaysElapsed;
                    data.lastBetrayalMessage = lt.LastBetrayalMessage;
                    foreach (int i in lt.HiredIndices)
                    {
                        var ld = new LieutenantData
                        {
                            index = i,
                            loyalty = lt.LoyaltyOf(i),
                            missedSalaries = lt.MissedSalariesOf(i),
                            heatExposure = lt.HeatExposureOf(i),
                        };
                        var assigned = lt.AssignedBuilding(i);
                        if (assigned != null)
                        {
                            ld.buildingIndex = player.IndexOf(assigned);
                            if (ld.buildingIndex < 0 && tm != null &&
                                tm.regions != null)
                                for (int r = 0; r < tm.regions.Length; r++)
                                    if (tm.regions[r].revealRoot != null &&
                                        assigned.transform.IsChildOf(
                                            tm.regions[r].revealRoot.transform))
                                        ld.regionIndex = r;
                        }
                        data.lieutenants.Add(ld);
                    }
                }

                if (lt != null)
                    data.lieutenantSkills = lt.ExportSkillStates();

                var story = StoryCampaignManager.Instance;
                if (story != null)
                {
                    data.storyMission = story.MissionIndex;
                    data.storyBaseline = story.Baseline;
                    data.storyStage = (int)story.CurrentStage;
                    data.storyChoices =
                        new List<int>(story.ChoicesEncoded);
                    data.storyTruceSeconds = story.TruceSecondsLeft;
                }

                var concealment = ConcealmentSystem.Instance;
                if (concealment != null)
                {
                    data.concealmentCover =
                        (int)concealment.SelectedCover;
                    data.shipmentsPassed = concealment.ShipmentsPassed;
                    data.shipmentsFailed = concealment.ShipmentsFailed;
                    data.goodsSeized = concealment.GoodsSeized;
                }

                // Tahap 20: teror nasional + reputasi + kontrak.
                if (eco != null)
                {
                    data.terrorScore = eco.TerrorScore;
                    data.reputation = eco.Reputation;
                }
                var contracts = DynamicContractManager.Instance;
                if (contracts != null)
                {
                    data.contractState = (int)contracts.State;
                    data.contractBuyer = contracts.BuyerName;
                    data.contractCrates = contracts.CratesRequired;
                    data.contractDelivered = contracts.CratesDelivered;
                    data.contractSecondsLeft = contracts.SecondsLeft;
                    data.contractTimeLimit = contracts.TimeLimitSeconds;
                    data.contractBonus = contracts.BonusCleanCash;
                    data.contractRepBonus = contracts.BonusReputation;
                    data.contractsOffered = contracts.ContractsOffered;
                    data.contractsCompleted =
                        contracts.ContractsCompleted;
                    data.contractsFailed = contracts.ContractsFailed;
                    data.contractTotalBonus =
                        contracts.TotalBonusEarned;
                }
                // Tahap 21: statistik pos pemeriksaan + sisa suap.
                var checkpoints = PoliceCheckpointSystem.Instance;
                if (checkpoints != null)
                {
                    data.checkpointInspections =
                        checkpoints.InspectionsTotal;
                    data.checkpointPassed =
                        checkpoints.InspectionsPassed;
                    data.checkpointFailed =
                        checkpoints.InspectionsFailed;
                    data.checkpointAmbushes =
                        checkpoints.AmbushCount;
                    data.checkpointSeizedUnits =
                        checkpoints.CargoSeizedUnits;
                    data.checkpointCashSeized =
                        checkpoints.CashSeized;
                    data.checkpointBribesPaid =
                        checkpoints.BribesPaid;
                    data.checkpointTotalBribePaid =
                        checkpoints.TotalBribePaid;
                    data.checkpointBribeSecondsLeft =
                        checkpoints.BribeSecondsLeft;
                }

                // Tahap 23: buku keuangan harian.
                var ledger = DailyLedgerManager.Instance;
                if (ledger != null)
                {
                    data.ledgerDay = ledger.CurrentDay;
                    data.ledgerDayFraction = ledger.DayFraction;
                    data.ledgerCurrent = ledger.Current.Clone();
                    data.ledgerLastDay = ledger.LastDay != null
                        ? ledger.LastDay.Clone()
                        : new DailyLedgerManager.DayTotals();
                    data.ledgerDaysClosed = ledger.DaysClosed;
                }

                // Tahap 24: rute udara + statistik penerbangan.
                var air = AirLogisticsSystem.Instance;
                if (air != null)
                {
                    data.airFlights = air.FlightsCompleted;
                    data.airGoodsFlown = air.GoodsFlown;
                    data.airCashFlown = air.CashFlown;
                    data.airFuelSpent = air.FuelSpent;
                    foreach (var route in air.Routes)
                    {
                        int homeIndex = player.IndexOf(route.home);
                        int destIndex = player.IndexOf(route.dest);
                        if (homeIndex < 0 || destIndex < 0) continue;
                        data.airRoutes.Add(new AirRouteData
                        {
                            homeIndex = homeIndex,
                            destIndex = destIndex,
                            cargoKind = (int)route.cargoKind,
                            phase = (int)route.phase,
                            atHome = route.atHome,
                            progress = route.progress,
                            cargoAmount = route.cargoAmount,
                        });
                    }
                }

                // Tahap 36: rute laut + statistik pelayaran.
                var sea = SeaSmugglingSystem.Instance;
                if (sea != null)
                {
                    data.seaVoyages = sea.VoyagesCompleted;
                    data.seaGoodsShipped = sea.GoodsShipped;
                    data.seaGoodsSeized = sea.GoodsSeized;
                    data.seaDetections = sea.Detections;
                    data.seaDirtyEarned = sea.DirtyEarned;
                    data.seaFuelSpent = sea.FuelSpent;
                    foreach (var route in sea.Routes)
                    {
                        int dockIndex = player.IndexOf(route.dock);
                        if (dockIndex < 0) continue;
                        data.seaRoutes.Add(new SeaRouteData
                        {
                            dockIndex = dockIndex,
                            vesselKind = (int)route.vesselKind,
                            nightOnly = route.nightOnly,
                            phase = (int)route.phase,
                            progress = route.progress,
                            cargoAmount = route.cargoAmount,
                            cargoRating = route.cargoRating,
                            cargoCover = (int)route.cargoCover,
                        });
                    }
                }

                // Tahap 37: jaringan informan + statistiknya.
                var intel = InformantNetworkSystem.Instance;
                if (intel != null)
                {
                    data.intelRetainersPaid = intel.TotalRetainersPaid;
                    data.intelWeeksPaid = intel.TotalWeeksPaid;
                    data.intelWarnings = intel.WarningsRevealed;
                    data.intelArrived = intel.ThreatsArrived;
                    data.intelCalledOff = intel.ThreatsCalledOff;
                    data.intelBurned = intel.InformantsBurned;
                    data.intelLostNoPay = intel.InformantsLostNoPay;
                    foreach (var entry in intel.ExportActive())
                        data.informants.Add(new InformantData
                        {
                            siteIndex = entry.siteIndex,
                            paidSecondsLeft = entry.paidSecondsLeft,
                            weeksPaid = entry.weeksPaid,
                        });
                }

                // Tahap 38: statistik sistem kripto/offshore.
                var crypto = CryptoOffshoreSystem.Instance;
                if (crypto != null)
                {
                    data.cryptoSystemDirty = crypto.TotalDirtyConverted;
                    data.cryptoSystemClean = crypto.TotalCleanReceived;
                    data.cryptoSystemAudits = crypto.TotalAudits;
                    data.cryptoSystemAuditHeat = crypto.TotalAuditHeat;
                }

                // Tahap 40: keadaan tutorial terpandu.
                var tutorial = GuidedTutorialManager.Instance;
                if (tutorial != null)
                {
                    data.tutorialStep = (int)tutorial.CurrentStep;
                    data.tutorialCompleted = tutorial.Completed;
                    data.tutorialSkipped = tutorial.Skipped;
                    data.tutorialStepsCompleted =
                        tutorial.StepsCompleted;
                    data.tutorialTimesSkipped =
                        tutorial.TimesSkipped;
                    data.tutorialTimesCompleted =
                        tutorial.TimesCompleted;
                    data.tutorialActiveSeconds =
                        tutorial.ActiveSeconds;
                }

                // Tahap 41: baseline pemerintahan Capo berjalan
                // (catatan Capo jatuh ada di file legacy terpisah).
                var hall = CartelHallOfFame.Instance;
                if (hall != null)
                {
                    data.hallReignCapo = hall.ReignCapoName;
                    data.hallReignStartDay = hall.ReignStartDay;
                    data.hallLaunderBaseline =
                        hall.LaunderBaseline;
                    data.hallRecorded = hall.RecordedForReign;
                }

                // Tahap 42: branding kartel ikut save game.
                var branding = CartelBrandingSystem.Instance;
                if (branding != null)
                {
                    data.brandCartelName = branding.CartelName;
                    data.brandEmblemIndex = branding.EmblemIndex;
                    data.brandPrimaryIndex = branding.PrimaryIndex;
                    data.brandSecondaryIndex =
                        branding.SecondaryIndex;
                }

                // Tahap 43: pending + statistik offline ikut
                // save (timestamp-nya savedAtUtc di atas).
                var offline = OfflineEarningsManager.Instance;
                if (offline != null)
                {
                    data.offlinePendingFront =
                        offline.PendingFrontCash;
                    data.offlinePendingLaunder =
                        offline.PendingLaunderCash;
                    data.offlinePendingSeconds =
                        offline.PendingSeconds;
                    data.offlinePendingRawSeconds =
                        offline.PendingRawSeconds;
                    data.offlinePendingFrontCount =
                        offline.PendingFrontCount;
                    data.offlinePendingLaunderCount =
                        offline.PendingLaunderCount;
                    data.offlinePendingDirtyConsumed =
                        offline.PendingDirtyConsumed;
                    data.offlineTotalEarned =
                        offline.TotalOfflineEarned;
                    data.offlineTotalClaims =
                        offline.TotalOfflineClaims;
                    data.offlineLastEarned =
                        offline.LastClaimEarned;
                    data.offlineLastSeconds =
                        offline.LastClaimSeconds;
                    data.offlineLastClaimUtc =
                        offline.LastClaimUtc;
                }

                // Tahap 44: misi harian + streak login ikut save.
                var daily = DailyQuestManager.Instance;
                if (daily != null)
                {
                    data.dailyQuestDate = daily.QuestDate;
                    data.dailyQuests =
                        new List<DailyQuestManager.QuestState>(
                            daily.Quests);
                    data.dailyLastLoginDate = daily.LastLoginDate;
                    data.dailyLoginStreak = daily.LoginStreak;
                    data.dailyBestStreak = daily.BestStreak;
                    data.dailyLoginClaimed =
                        daily.LoginRewardClaimed;
                    data.dailyTotalQuests =
                        daily.TotalQuestsClaimed;
                    data.dailyTotalLogins =
                        daily.TotalLoginRewardsClaimed;
                    data.dailyTotalRewardCash =
                        daily.TotalRewardCash;
                    data.dailyTotalRewardXp = daily.TotalRewardXp;
                }

                // Tahap 45: pengaturan lengkap ikut save.
                var gameSettings = GameSettingsManager.Instance;
                if (gameSettings != null)
                {
                    data.settingsMasterVolume =
                        gameSettings.MasterVolume;
                    data.settingsPanSensitivity =
                        gameSettings.PanSensitivity;
                    data.settingsZoomSensitivity =
                        gameSettings.ZoomSensitivity;
                    data.settingsQuality =
                        (int)gameSettings.Quality;
                    data.settingsLanguage =
                        (int)gameSettings.Language;
                }

                // Tahap 46: statistik kode simpanan ikut save.
                data.saveCodeExports = SaveCodeExportCount;
                data.saveCodeImports = SaveCodeImportCount;

                // Tahap 47: radio Meksiko ikut save.
                var radio = MexicanRadioSystem.Instance;
                if (radio != null)
                {
                    data.radioChannel = radio.ChannelIndex;
                    data.radioOn = radio.RadioOn;
                    data.radioSwitches = radio.ChannelSwitches;
                    data.radioTensionCount =
                        radio.TensionActivations;
                    data.radioListenSeconds = radio.ListenSeconds;
                }

                // Tahap 48: kamera aksi + Codex ikut save.
                var codex = ActionCameraCodexSystem.Instance;
                if (codex != null)
                {
                    data.codexBannerTaps = codex.BannerTaps;
                    data.codexFlights = codex.CameraFlights;
                    data.codexArrivals = codex.CameraArrivals;
                    data.codexOpens = codex.CodexOpens;
                    data.codexSearches = codex.CodexSearches;
                    data.codexEntriesRead = codex.EntriesRead;
                    data.codexLastCategory = codex.LastCategory;
                    data.codexLastSearch = codex.LastSearch;
                    data.codexLastEntry = codex.LastEntryTitle;
                }

                // Tahap 49: koran riwayat + statistik pool.
                var history = EventHistorySystem.Instance;
                if (history != null)
                {
                    data.historyEntries =
                        new List<EventHistorySystem.HistoryEntry>(
                            history.Entries);
                    data.historyTotalRecorded =
                        history.TotalRecorded;
                    data.historyNewspaperOpens =
                        history.NewspaperOpens;
                    data.historyLastCategory =
                        history.LastCategoryFilter;
                }
                var pool = ObjectPoolManager.Instance;
                if (pool != null)
                {
                    data.poolReused = pool.TotalReused;
                    data.poolSpawned = pool.TotalSpawned;
                    data.poolExpansions = pool.TotalExpansions;
                }
                // Tahap 50: mode taktis + muat ulang JSON.
                var tactical = TacticalMapOverlaySystem.Instance;
                if (tactical != null)
                {
                    data.tacticalMode = (int)tactical.Mode;
                    data.tacticalModeSwitches =
                        tactical.ModeSwitches;
                }
                data.balanceReloads =
                    GameBalanceConfig.ReloadCount;
                // Tahap 51: ekspor global + garasi + kalender.
                var global = GlobalTradeSystem.Instance;
                if (global != null)
                {
                    data.globalDestination = (int)global.Selected;
                    data.globalDemand = global.ExportDemand();
                    data.globalQuota = global.ExportQuota();
                    data.globalShipped = global.ExportShipped();
                    data.globalRevenue = global.ExportRevenue();
                    data.fleetLevels = global.ExportLevels();
                    data.globalMarketCycles = global.MarketCycles;
                    data.calendarTotalDays = global.TotalDays;
                    data.calendarTaxPaid = global.TotalTaxPaid;
                    data.calendarAudits = global.AuditsDone;
                    data.calendarHarvestBooms =
                        global.HarvestBoomsSeen;
                    data.calendarLastAuditTax = global.LastAuditTax;
                    data.calendarFrontBaseline =
                        global.FrontIncomeBaseline;
                }
                // Tahap 52: terowongan + agen ganda + statistik raid.
                var underground = UndergroundNetworkSystem.Instance;
                if (underground != null)
                {
                    foreach (var t in underground.ExportTunnels(player))
                        data.tunnels.Add(new TunnelData
                        {
                            aIndex = t.a, bIndex = t.b,
                            transfers = t.transfers,
                            unitsMoved = t.units,
                        });
                    data.agentLevel = underground.AgentLevel;
                    data.agentMissions = underground.MissionsRun;
                    data.agentMissionsOk =
                        underground.MissionsSucceeded;
                    data.agentIntelSeconds =
                        underground.IntelSecondsLeft;
                    data.agentPredictedTarget =
                        underground.PredictedTargetName;
                    data.raidSeizures = underground.RaidsSeen;
                    data.raidSeizedCash =
                        underground.TotalSeizedCash;
                    data.raidSeizedStock =
                        underground.TotalSeizedStock;
                    data.raidRescuedCash =
                        underground.TotalRescuedCash;
                    data.raidRescuedStock =
                        underground.TotalRescuedStock;
                }
                // Tahap 53: bencana/moral/kereta/vassal.
                var disaster = DisasterMoraleVassalSystem.Instance;
                if (disaster != null)
                {
                    data.workforceMorale = disaster.Morale;
                    data.wagesDelayed = disaster.WagesDelayed;
                    data.wageArrears = disaster.WageArrears;
                    data.totalWagesPaid = disaster.TotalWagesPaid;
                    data.totalBonusesPaid =
                        disaster.TotalBonusesPaid;
                    data.strikesSeen = disaster.StrikesSeen;
                    data.firesSeen = disaster.FiresSeen;
                    data.firesContained = disaster.FiresContained;
                    data.droughtsSeen = disaster.DroughtsSeen;
                    data.totalFireDamage = disaster.TotalFireDamage;
                    data.trainContracts = disaster.TrainContracts;
                    data.trainUnits = disaster.TrainUnitsShipped;
                    data.trainRevenue = disaster.TrainRevenue;
                    data.vassalRegions =
                        new List<int>(disaster.VassalRegions);
                    data.totalTributeCollected =
                        disaster.TotalTributeCollected;
                    data.tributesCollected =
                        disaster.TributesCollected;
                }
                // Tahap 54: endgame drone/selam/media/suaka.
                var endgame = EndgameSmugglingSystem.Instance;
                if (endgame != null)
                {
                    data.droneFlights = endgame.DroneFlights;
                    data.droneUnits = endgame.DroneUnitsShipped;
                    data.droneRevenue = endgame.DroneRevenue;
                    data.subVoyages = endgame.SubVoyages;
                    data.subUnits = endgame.SubUnitsShipped;
                    data.subRevenue = endgame.SubRevenue;
                    data.mediaCampaigns = endgame.MediaCampaigns;
                    data.asylumSigned = endgame.AsylumTreatySigned;
                    data.asylumActivations =
                        endgame.AsylumActivations;
                    data.streetSold = endgame.StreetUnitsSold;
                    data.streetRevenue = endgame.StreetRevenue;
                    data.pesoRate = endgame.PesoRate;
                    data.rateShifts = endgame.RateShifts;
                }

                // Tahap 39: konfigurasi skenario kustom + statistik.
                var scenario = CustomScenarioSystem.Instance;
                if (scenario != null)
                {
                    data.scenarioSeed = scenario.Seed;
                    data.scenarioStartingCleanCash =
                        scenario.StartingCleanCash;
                    data.scenarioPoliceAggression =
                        scenario.PoliceAggression;
                    data.scenarioRivalCount = scenario.RivalCount;
                    data.scenarioHarvests = scenario.Harvests;
                    data.scenarioTrades = scenario.Trades;
                    data.scenarioHarvestDirty =
                        scenario.TotalHarvestDirty;
                    data.scenarioTradeClean =
                        scenario.TotalTradeClean;
                }

                // Tahap 25: diplomasi & turf war.
                var diplomacy = DiplomacyTurfWarSystem.Instance;
                if (diplomacy != null)
                {
                    data.diplomacyRivals = diplomacy.ExportRivals();
                    data.diplomacyTruces = diplomacy.TrucesSigned;
                    data.diplomacyPacts = diplomacy.PactsSigned;
                    data.diplomacyAssaults = diplomacy.AssaultsLaunched;
                    data.diplomacySabotages = diplomacy.SabotagesDone;
                    data.diplomacyCaptured = diplomacy.CompoundsCaptured;
                    data.diplomacyLoot = diplomacy.TotalLootDirtyCash;
                    data.diplomacyPactIncome = diplomacy.TotalPactIncome;
                    data.diplomacyTribute = diplomacy.TotalTribute;
                    data.diplomacySpent = diplomacy.TotalDiplomacySpent;
                }

                var iso = FindFirstObjectByType<MobileIsometricCamera>();
                if (iso != null)
                {
                    data.hasCamera = true;
                    data.camX = iso.DesiredTarget.x;
                    data.camY = iso.DesiredTarget.y;
                    data.camZ = iso.DesiredTarget.z;
                    data.camYaw = iso.DesiredYaw;
                    data.camZoom = iso.DesiredZoom;
                }

                string json = JsonUtility.ToJson(data, true);
                Directory.CreateDirectory(
                    Path.GetDirectoryName(SavePath));
                File.WriteAllText(SavePath, json);
                SaveCount++;
                LastSaveInfo = reason + " " + data.savedAtUtc + " UTC";
                Debug.Log("TAHAP14_SAVE_OK reason=" + reason +
                          " mode=" + Mode +
                          " clean=" + data.cleanCash +
                          " dirty=" + data.dirtyCash +
                          " heat=" + data.globalHeat.ToString("F1") +
                          " regions=" + data.unlockedRegions.FindAll(x => x).Count +
                          "/" + data.unlockedRegions.Count +
                          " research=" + data.research.Count +
                          " buildings=" + data.buildings.Count +
                          " roads=" + data.roads.Count +
                          " trucks=" + data.trucks.Count +
                          " lieutenants=" + data.lieutenants.Count +
                          " capo=" + data.capoIndex +
                          " storyMisi=" + (data.storyMission + 1) +
                          " storyTahap=" + data.storyStage +
                          " path=" + SavePath);
                OnStatusMessage?.Invoke("Tersimpan (" + reason + ")");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("TAHAP14_SAVE_GAGAL " + e);
                OnStatusMessage?.Invoke("Save gagal: " + e.Message);
                return false;
            }
        }

        /// <summary>Muat save JSON dan pulihkan keadaan nyata.</summary>
        public bool LoadGame()
        {
            Init();
            _started = true;
            SubscribeSuccession();
            try
            {
                if (!SaveExists)
                {
                    OnStatusMessage?.Invoke("Belum ada save untuk dimuat.");
                    return false;
                }
                var data = JsonUtility.FromJson<SaveData>(
                    File.ReadAllText(SavePath));
                if (data == null) return false;
                Mode = (GameMode)Mathf.Clamp(data.mode, 0, 2);
                IsHardcoreGameOver = false;
                PlaySeconds = data.playSeconds;
                GameAudioManager.SetVolumes(data.musicVolume, data.sfxVolume);

                var eco = EconomyAndHeatManager.Instance;
                var placement = FindFirstObjectByType<BuildingPlacementSystem>();
                var roads = FindFirstObjectByType<RoadPlacementSystem>();
                var rival = RivalCartelManager.Instance;

                // 1) Bersihkan bangunan pemain + penjaga + jalan lama.
                // Tahap 24: rute/pesawat lama ditarik sebelum
                // pangkalan asalnya dihancurkan.
                if (AirLogisticsSystem.Instance != null)
                    AirLogisticsSystem.Instance.ResetAirLogistics();
                // Tahap 36: rute/kapal laut lama ditarik sebelum
                // dermaganya dihancurkan.
                if (SeaSmugglingSystem.Instance != null)
                    SeaSmugglingSystem.Instance.ResetSeaSmuggling();
                if (rival != null) rival.ClearGuardsAndIntegrity();
                foreach (var b in PlayerBuildings())
                {
                    if (eco != null) eco.UnregisterBuilding(b);
                    if (Application.isPlaying) Destroy(b.gameObject);
                    else DestroyImmediate(b.gameObject);
                }
                if (placement != null) placement.ClearPlacedRegistry();
                if (roads != null) roads.ClearAllRoads();

                // 2) Wilayah + riset (sebelum jalan/bangunan).
                var tm = TerritoryManager.Instance;
                if (tm != null)
                    tm.RestoreUnlocked(data.unlockedRegions.ToArray());
                var research = ResearchTreeManager.Instance;
                if (research != null) research.RestoreUnlocked(data.research);

                // 3) Jalan (force: tile dulu sah saat dibangun).
                int roadsRestored = 0;
                if (roads != null)
                    foreach (var rd in data.roads)
                        if (roads.PlaceTile(new Vector2Int(rd.cellX, rd.cellY),
                                (RoadNetwork.RoadKind)rd.kind,
                                charge: false, force: true))
                        {
                            roadsRestored++;
                            // Tahap 26: kondisi tile pulih (visual
                            // retak dibangun ulang via event band).
                            RoadNetwork.SetCondition(
                                new Vector2Int(rd.cellX, rd.cellY),
                                rd.condition);
                        }
                // Highway/konektor bawaan di-seed ulang sesudah
                // load (ClearAllRoads sudah men-seed; ini menjaga
                // tile pemain hasil restore tidak tertimpa).
                RoadNetwork.SeedPrebuiltHighways();

                // 4) Bangunan pemain dari prefab pilihan placement.
                var restored = new List<BuildingBase>();
                foreach (var bd in data.buildings)
                {
                    GameObject prefab = FindBuildingPrefab(placement, bd.kind);
                    if (prefab == null)
                    {
                        Debug.LogWarning("TAHAP14 prefab tidak ketemu: " + bd.kind);
                        restored.Add(null);
                        continue;
                    }
                    var go = Instantiate(prefab,
                        new Vector3(bd.x, bd.y, bd.z),
                        Quaternion.Euler(0f, bd.rotY, 0f));
                    go.name = bd.kind;
                    foreach (var col in go.GetComponentsInChildren<Collider>())
                        col.isTrigger = false;
                    var obstacle = go.GetComponent<UnityEngine.AI.NavMeshObstacle>();
                    if (obstacle != null) obstacle.enabled = true;
                    var b = go.GetComponent<BuildingBase>();
                    b.enabled = true;
                    b.RegisterBuilding();
                    b.RestoreLevel(bd.level);
                    // Tahap 22: prioritas kurir + Pause pulih persis.
                    b.RestoreInspectorState(bd.priority, bd.paused);
                    // Tahap 26: kondisi struktural pulih persis
                    // (visual retak/asap mengikuti band-nya).
                    b.RestoreStructuralCondition(bd.structuralCondition);
                    if (b is FrontBusinessBuilding front22)
                        front22.RestoreFrontTotals(bd.frontTotalEarned);
                    // Tahap 52: brankas + stok safe house pulih.
                    if (b is SafeHouseBuilding safe52)
                        safe52.RestoreSafeHouse(bd.vaultStored,
                            bd.safeRescuedStock,
                            bd.safeTotalRescuedCash,
                            bd.safeTotalRescuedStock);
                    // Tahap 38: total konversi/audit kantor kripto pulih.
                    if (b is CryptoOffshoreBuilding crypto38)
                        crypto38.RestoreCryptoTotals(bd.cryptoTotalDirty,
                            bd.cryptoTotalClean, bd.cryptoCycles,
                            bd.cryptoAudits);
                    if (b is ProductionBuilding p)
                        p.RestoreStock(bd.storedGoods, bd.storedInput,
                                       bd.totalRefined);
                    else if (b is WarehouseBuilding w)
                        w.RestoreStock(bd.storedRaw, bd.storedProcessed,
                                       bd.totalStored);
                    else if (b is LaunderingBuilding l)
                        l.RestoreTotal(bd.totalLaundered);
                    else if (b is ExportDock d)
                        d.RestoreTotals(bd.goodsSold, bd.dirtyEarned);
                    else if (b is PackagingAndConcealment pk)
                        pk.RestoreStock(bd.storedInput, bd.storedGoods,
                                        bd.totalPacked, bd.stockRating,
                                        (CoverKind)bd.stockCover);
                    // Tahap 18: isi brankas tas uang pulih persis.
                    if (b is ExportDock dock18)
                        dock18.RestoreVault(bd.vaultStored);
                    else if (b is LaunderingBuilding laundry18)
                        laundry18.RestoreVault(bd.vaultStored);
                    // Tahap 24: buffer barang + brankas pangkalan udara.
                    else if (b is AirBaseBuilding airBase24)
                        airBase24.RestoreBuffer(bd.airBufferGoods,
                                                bd.vaultStored);
                    // Tahap 36: buffer barang + brankas dermaga.
                    else if (b is HiddenCoveDock coveDock36)
                        coveDock36.RestoreBuffer(bd.seaBufferGoods,
                                                 bd.vaultStored);
                    if (placement != null) placement.RegisterPlaced(b);
                    if (rival != null)
                        rival.RestoreGuards(b, bd.guards, bd.integrity);
                    restored.Add(b);
                }

                // 5) Letnan + tugas + Capo.
                var lt = LieutenantSystem.Instance;
                if (lt != null)
                {
                    var hired = new List<int>();
                    var assignments = new Dictionary<int, BuildingBase>();
                    var loyalty = new Dictionary<int, float>();
                    var missed = new Dictionary<int, int>();
                    var exposure = new Dictionary<int, float>();
                    foreach (var ld in data.lieutenants)
                    {
                        hired.Add(ld.index);
                        loyalty[ld.index] = ld.loyalty;
                        missed[ld.index] = ld.missedSalaries;
                        exposure[ld.index] = ld.heatExposure;
                        BuildingBase target = null;
                        if (ld.buildingIndex >= 0 &&
                            ld.buildingIndex < restored.Count)
                            target = restored[ld.buildingIndex];
                        else if (ld.regionIndex >= 0 && tm != null &&
                                 tm.regions != null &&
                                 ld.regionIndex < tm.regions.Length &&
                                 tm.regions[ld.regionIndex].revealRoot != null)
                            target = tm.regions[ld.regionIndex].revealRoot
                                .GetComponentInChildren<BuildingBase>(true);
                        if (target != null) assignments[ld.index] = target;
                    }
                    lt.RestoreState(hired, assignments, data.capoIndex,
                                    data.raidStrikes, data.totalSalariesPaid,
                                    loyalty, missed, exposure,
                                    data.betrayalCount,
                                    data.totalStolenDirtyCash,
                                    data.lastBetrayalMessage,
                                    data.totalMissedSalaries,
                                    data.daysElapsed);
                }

                // 5b) Tahap 34: XP & pohon skill letnan/Capo.
                if (lt != null && data.lieutenantSkills != null &&
                    data.lieutenantSkills.Count > 0)
                    lt.RestoreSkillStates(data.lieutenantSkills);

                // 6) Truk kurir.
                var fleet = FindFirstObjectByType<CourierFleet>();
                if (fleet != null)
                {
                    var positions = new List<Vector3>();
                    foreach (var td in data.trucks)
                        positions.Add(new Vector3(td.x, td.y, td.z));
                    fleet.RestoreTrucks(positions);
                    // Tahap 18: Van Uang Lapis Baja (save lama tanpa
                    // data van: van bawaan tetap spawn di titik awal).
                    if (data.vans != null && data.vans.Count > 0)
                    {
                        var vanPositions = new List<Vector3>();
                        foreach (var td in data.vans)
                            vanPositions.Add(new Vector3(td.x, td.y, td.z));
                        fleet.RestoreVans(vanPositions);
                    }
                    else fleet.EnsureSpawned();
                }

                // 7) Ekonomi terakhir (heat tidak memicu raid saat load).
                if (eco != null)
                    eco.RestoreState(data.cleanCash, data.dirtyCash,
                                     data.globalHeat);
                if (Mode == GameMode.Sandbox) TopUpSandbox();

                // 7b) Kampanye cerita Tahap 16.
                var story = StoryCampaignManager.Instance;
                if (story != null)
                    story.RestoreState(data.storyMission,
                        data.storyBaseline, data.storyStage,
                        data.storyChoices, data.storyTruceSeconds);

                // 7c) Penyamaran komoditas legal Tahap 17.
                var concealment = ConcealmentSystem.Instance;
                if (concealment != null)
                    concealment.RestoreState(
                        (CoverKind)data.concealmentCover,
                        data.shipmentsPassed, data.shipmentsFailed,
                        data.goodsSeized);

                // 7d) Konvoi tas uang fisik Tahap 18.
                var convoy = CashConvoySystem.Instance;
                if (convoy != null)
                    convoy.RestoreState(data.cashCollected,
                                        data.cashDelivered,
                                        data.cashTrips);

                // 7e) Teror nasional + reputasi + kontrak Tahap 20.
                // Bintang pulih memicu unit respons yang sesuai.
                if (eco != null)
                    eco.RestoreTerrorState(data.terrorScore,
                                           data.reputation);
                var contracts = DynamicContractManager.Instance;
                if (contracts != null)
                    contracts.RestoreState(data.contractState,
                        data.contractBuyer, data.contractCrates,
                        data.contractDelivered,
                        data.contractSecondsLeft,
                        data.contractTimeLimit, data.contractBonus,
                        data.contractRepBonus, data.contractsOffered,
                        data.contractsCompleted, data.contractsFailed,
                        data.contractTotalBonus);
                var terrorResponse = TerrorResponseSystem.Instance;
                if (terrorResponse != null)
                    terrorResponse.SyncToStars();
                // 7f) Pos pemeriksaan Tahap 21: statistik + suap
                // pulih; pos berdiri lagi sesuai bintang teror.
                var checkpoints = PoliceCheckpointSystem.Instance;
                if (checkpoints != null)
                    checkpoints.RestoreState(
                        data.checkpointInspections,
                        data.checkpointPassed,
                        data.checkpointFailed,
                        data.checkpointAmbushes,
                        data.checkpointSeizedUnits,
                        data.checkpointCashSeized,
                        data.checkpointBribesPaid,
                        data.checkpointTotalBribePaid,
                        data.checkpointBribeSecondsLeft);

                // 7g) Buku keuangan harian Tahap 23 (save lama tanpa
                // field ini = Hari 1 pagi, buku kosong).
                var ledger = DailyLedgerManager.Instance;
                if (ledger != null)
                    ledger.RestoreState(data.ledgerDay,
                        data.ledgerDayFraction, data.ledgerCurrent,
                        data.ledgerLastDay, data.ledgerDaysClosed);

                // 7h) Rute udara Tahap 24 (save lama tanpa field ini
                // = tidak ada rute). Pesawat pulih di fase/progres/
                // muatan persis tanpa membayar BBM lagi.
                var air = AirLogisticsSystem.Instance;
                if (air != null)
                {
                    air.RestoreStats(data.airFlights, data.airGoodsFlown,
                                     data.airCashFlown,
                                     data.airFuelSpent);
                    if (data.airRoutes != null)
                        foreach (var rd in data.airRoutes)
                        {
                            if (rd.homeIndex < 0 ||
                                rd.homeIndex >= restored.Count ||
                                rd.destIndex < 0 ||
                                rd.destIndex >= restored.Count)
                                continue;
                            var homeBase = restored[rd.homeIndex]
                                as AirBaseBuilding;
                            var destBase = restored[rd.destIndex]
                                as AirBaseBuilding;
                            if (homeBase == null || destBase == null)
                                continue;
                            air.RestoreRoute(homeBase, destBase,
                                (AirCargoKind)Mathf.Clamp(
                                    rd.cargoKind, 0, 1),
                                rd.phase, rd.atHome, rd.progress,
                                rd.cargoAmount);
                        }
                }

                // 7i) Diplomasi & turf war Tahap 25 (save lama tanpa
                // field ini = semua rival bermusuhan, statistik nol).
                var diplomacy = DiplomacyTurfWarSystem.Instance;
                if (diplomacy != null)
                    diplomacy.RestoreState(data.diplomacyRivals,
                        data.diplomacyTruces, data.diplomacyPacts,
                        data.diplomacyAssaults, data.diplomacySabotages,
                        data.diplomacyCaptured, data.diplomacyLoot,
                        data.diplomacyPactIncome, data.diplomacyTribute,
                        data.diplomacySpent);

                // 7j) Perawatan & perbaikan Tahap 26 (statistik;
                // kondisi bangunan/jalan pulih di langkah 3-4).
                var maintenance = MaintenanceSystem.Instance;
                if (maintenance != null)
                    maintenance.RestoreState(
                        data.maintenanceBuildingRepairs,
                        data.maintenanceRoadTilesRepaired,
                        data.maintenanceRepairSpent);

                // 7k) Mode foto Tahap 27 (statistik foto diambil).
                var photo = PhotoModeSystem.Instance;
                if (photo != null)
                    photo.RestoreState(data.photoPhotosTaken);

                // 7l) Wali kota Tahap 28 (sifat, sekutu, pemilu).
                var mayors = RegionalMayorSystem.Instance;
                if (mayors != null)
                    mayors.RestoreState(data.mayors,
                        data.mayorElectionsHeld,
                        data.mayorElectionsWon,
                        data.mayorCampaignSpent);

                // 7m) Kota netral Tahap 29 (kemakmuran & opini).
                var towns = TownProsperityManager.Instance;
                if (towns != null)
                    towns.RestoreState(data.towns,
                        data.townSupplies,
                        data.townSupplySpent,
                        data.townTipsFired,
                        data.townTipsSuppressed,
                        data.townGunfights);

                // 7n) Pinjaman + aset mewah Tahap 30 (reputasi
                // pulih terpisah di langkah 7e, tidak dobel).
                var bank = BankLoanLuxurySystem.Instance;
                if (bank != null)
                    bank.RestoreState(data.loanOutstanding,
                        data.loanOriginal, data.loanDays,
                        data.loanMissedPayments,
                        data.loanTotalBorrowed, data.loanTotalRepaid,
                        data.loanTotalInterest, data.luxuryOwned,
                        data.luxurySpent);

                // 7o) Kontrol waktu + analitik Tahap 31 (save lama
                // tanpa field ini = kecepatan 1x, grafik mulai dari
                // hari terakhir buku harian).
                var timeAnalytics =
                    TimeControlAnalyticsSystem.Instance;
                if (timeAnalytics != null)
                    timeAnalytics.RestoreState(
                        data.timeControlSaved ? data.timeSpeed : 1,
                        data.analyticsHistory);

                // 7p) Peristiwa dunia Tahap 32 (save lama tanpa
                // field ini = tanpa peristiwa, jadwal acak baru).
                var worldEvents =
                    DynamicWorldEventManager.Instance;
                if (worldEvents != null)
                {
                    if (data.worldEventSaved)
                        worldEvents.RestoreState(
                            data.worldEventActive,
                            data.worldEventSecondsLeft,
                            data.worldEventNextSeconds,
                            data.worldEventLast,
                            data.worldEventTotal,
                            data.worldEventCrackdowns,
                            data.worldEventBooms,
                            data.worldEventScandals);
                    else
                        worldEvents.ResetWorldEvents();
                }

                // 7q) Cuaca Tahap 33 (save lama tanpa field ini =
                // cerah, jadwal badai acak baru).
                var weather = DayNightCycleManager.Instance;
                if (weather != null)
                {
                    if (data.weatherSaved)
                        weather.RestoreState(data.sandstormActive,
                            data.sandstormSecondsLeft,
                            data.sandstormNextSeconds,
                            data.sandstormTotal);
                    else
                        weather.ResetWeather();
                }

                // 7r) Pencapaian + skin Tahap 35 (save lama tanpa
                // field ini = belum ada yang terbuka, skin standar;
                // data lama lain tidak disentuh).
                var achievements = AchievementManager.Instance;
                if (achievements != null)
                    achievements.RestoreState(
                        data.achievementsUnlocked, data.vehicleSkin,
                        data.headquartersSkin, data.raidsSurvived,
                        data.fiveStarRaidsSurvived,
                        data.achievementRewardCash);

                // 7s) Rute laut Tahap 36 (save lama tanpa field ini
                // = tidak ada rute). Kapal pulih di fase/progres/
                // muatan persis tanpa membayar BBM lagi.
                var sea = SeaSmugglingSystem.Instance;
                if (sea != null)
                {
                    sea.RestoreStats(data.seaVoyages,
                        data.seaGoodsShipped, data.seaGoodsSeized,
                        data.seaDetections, data.seaDirtyEarned,
                        data.seaFuelSpent);
                    if (data.seaRoutes != null)
                        foreach (var rd in data.seaRoutes)
                        {
                            if (rd.dockIndex < 0 ||
                                rd.dockIndex >= restored.Count)
                                continue;
                            var dock36 = restored[rd.dockIndex]
                                as HiddenCoveDock;
                            if (dock36 == null) continue;
                            sea.RestoreRoute(dock36,
                                (SeaVesselKind)Mathf.Clamp(
                                    rd.vesselKind, 0, 1),
                                rd.nightOnly, rd.phase, rd.progress,
                                rd.cargoAmount, rd.cargoRating,
                                rd.cargoCover);
                        }
                }

                // 7t) Jaringan informan Tahap 37 (save lama tanpa
                // field ini = belum ada informan). Ancaman terencana
                // tidak disimpan; perencanaan mulai lagi dari cooldown.
                var intel = InformantNetworkSystem.Instance;
                if (intel != null)
                {
                    var active =
                        new List<(int, float, int)>();
                    if (data.informants != null)
                        foreach (var entry in data.informants)
                            active.Add((entry.siteIndex,
                                        entry.paidSecondsLeft,
                                        entry.weeksPaid));
                    intel.RestoreState(active, data.intelRetainersPaid,
                        data.intelWeeksPaid, data.intelWarnings,
                        data.intelArrived, data.intelCalledOff,
                        data.intelBurned, data.intelLostNoPay);
                }

                // 7u) Statistik kripto/offshore Tahap 38 (save lama
                // tanpa field ini = nol). Jadwal audit mulai lagi
                // dari interval penuh di kantor hasil load.
                var crypto = CryptoOffshoreSystem.Instance;
                if (crypto != null)
                    crypto.RestoreState(data.cryptoSystemDirty,
                        data.cryptoSystemClean, data.cryptoSystemAudits,
                        data.cryptoSystemAuditHeat);

                // 7v) Skenario kustom Tahap 39 (save lama = bawaan).
                // Seed sama meregenerasi node/kota di posisi sama.
                var scenario = CustomScenarioSystem.Instance;
                if (scenario != null)
                    scenario.RestoreState(data.scenarioSeed,
                        data.scenarioStartingCleanCash,
                        data.scenarioPoliceAggression,
                        data.scenarioRivalCount,
                        data.scenarioHarvests, data.scenarioTrades,
                        data.scenarioHarvestDirty,
                        data.scenarioTradeClean);

                // 7w) Tutorial terpandu Tahap 40 (save lama =
                // langkah 1). Baseline diambil ulang di
                // RestoreState agar tidak langsung selesai.
                var tutorial = GuidedTutorialManager.Instance;
                if (tutorial != null)
                    tutorial.RestoreState(data.tutorialStep,
                        data.tutorialCompleted, data.tutorialSkipped,
                        data.tutorialStepsCompleted,
                        data.tutorialTimesSkipped,
                        data.tutorialTimesCompleted,
                        data.tutorialActiveSeconds);

                // 7x) Hall of Fame Tahap 41: baseline
                // pemerintahan pulih; buku sejarah dimuat ulang
                // dari file legacy permanen.
                var hall = CartelHallOfFame.Instance;
                if (hall != null)
                    hall.RestoreState(data.hallReignCapo,
                        data.hallReignStartDay,
                        data.hallLaunderBaseline,
                        data.hallRecorded);

                // 7y) Branding kartel Tahap 42: pulih dari save
                // (save lama tanpa nama = branding file/bawaan
                // yang sedang aktif tidak ditimpa).
                var branding = CartelBrandingSystem.Instance;
                if (branding != null &&
                    !string.IsNullOrEmpty(data.brandCartelName))
                    branding.RestoreState(data.brandCartelName,
                        data.brandEmblemIndex,
                        data.brandPrimaryIndex,
                        data.brandSecondaryIndex);

                // 7z) Pendapatan offline Tahap 43: pulihkan
                // pending/statistik, lalu hitung laporan baru
                // dari savedAtUtc (cap 8 jam, efisiensi 20%)
                // sekarang bangunan sudah pulih. Pending lama
                // yang belum diklaim tidak dihitung ulang.
                var offline = OfflineEarningsManager.Instance;
                if (offline != null)
                {
                    offline.RestoreState(
                        data.offlinePendingFront,
                        data.offlinePendingLaunder,
                        data.offlinePendingSeconds,
                        data.offlinePendingRawSeconds,
                        data.offlinePendingFrontCount,
                        data.offlinePendingLaunderCount,
                        data.offlinePendingDirtyConsumed,
                        data.offlineTotalEarned,
                        data.offlineTotalClaims,
                        data.offlineLastEarned,
                        data.offlineLastSeconds,
                        data.offlineLastClaimUtc);
                    offline.OnGameLoaded(data.savedAtUtc);
                }

                // 7aa) Misi harian Tahap 44: pulihkan misi +
                // streak; save dari hari sebelumnya langsung
                // membuat 3 misi segar hari ini di manager.
                var daily = DailyQuestManager.Instance;
                if (daily != null)
                    daily.RestoreState(data.dailyQuestDate,
                        data.dailyQuests, data.dailyLastLoginDate,
                        data.dailyLoginStreak, data.dailyBestStreak,
                        data.dailyLoginClaimed,
                        data.dailyTotalQuests, data.dailyTotalLogins,
                        data.dailyTotalRewardCash,
                        data.dailyTotalRewardXp);

                // 7ab) Pengaturan Tahap 45: master/sensitivitas/
                // grafis/bahasa pulih persis dari save.
                var gameSettings = GameSettingsManager.Instance;
                if (gameSettings != null)
                    gameSettings.RestoreState(
                        data.settingsMasterVolume,
                        data.settingsPanSensitivity,
                        data.settingsZoomSensitivity,
                        data.settingsQuality,
                        data.settingsLanguage);

                // 7ac) Tahap 46: statistik kode simpanan pulih.
                SaveCodeExportCount = data.saveCodeExports;
                SaveCodeImportCount = data.saveCodeImports;

                // 7ad) Radio Meksiko Tahap 47: kanal + daya +
                // statistik pulih persis dari save.
                var radio = MexicanRadioSystem.Instance;
                if (radio != null)
                    radio.RestoreState(data.radioChannel,
                        data.radioOn, data.radioSwitches,
                        data.radioTensionCount,
                        data.radioListenSeconds);

                // 7ae) Kamera aksi + Codex Tahap 48 pulih.
                var codex = ActionCameraCodexSystem.Instance;
                if (codex != null)
                    codex.RestoreState(data.codexBannerTaps,
                        data.codexFlights, data.codexArrivals,
                        data.codexOpens, data.codexSearches,
                        data.codexEntriesRead,
                        data.codexLastCategory,
                        data.codexLastSearch, data.codexLastEntry);

                // 7af) Koran riwayat + pool Tahap 49 pulih.
                var history = EventHistorySystem.Instance;
                if (history != null)
                    history.RestoreState(data.historyEntries,
                        data.historyTotalRecorded,
                        data.historyNewspaperOpens,
                        data.historyLastCategory);
                var pool = ObjectPoolManager.Instance;
                if (pool != null)
                    pool.RestoreState(data.poolReused,
                        data.poolSpawned, data.poolExpansions);
                // 7ag) Heatmap taktis Tahap 50 pulih.
                var tactical = TacticalMapOverlaySystem.Instance;
                if (tactical != null)
                    tactical.RestoreState(data.tacticalMode,
                        data.tacticalModeSwitches);
                GameBalanceConfig.RestoreStats(
                    data.balanceReloads);
                // 7ah) Ekspor global + garasi + kalender Tahap 51.
                var global = GlobalTradeSystem.Instance;
                if (global != null)
                    global.RestoreState(data.globalDestination,
                        data.globalDemand, data.globalQuota,
                        data.globalShipped, data.globalRevenue,
                        data.fleetLevels, data.globalMarketCycles,
                        data.calendarTotalDays, data.calendarTaxPaid,
                        data.calendarAudits,
                        data.calendarHarvestBooms,
                        data.calendarLastAuditTax,
                        data.calendarFrontBaseline);
                // 7ai) Safe house/terowongan/agen Tahap 52 pulih
                // (terowongan dibangun ulang antar bangunan hasil
                // restore, visual jalur ikut muncul lagi).
                var underground = UndergroundNetworkSystem.Instance;
                if (underground != null)
                {
                    var tunnelData = new List<(int, int, int, int)>();
                    if (data.tunnels != null)
                        foreach (var t in data.tunnels)
                            tunnelData.Add((t.aIndex, t.bIndex,
                                            t.transfers,
                                            t.unitsMoved));
                    underground.RestoreTunnels(tunnelData, restored);
                    underground.RestoreState(data.agentLevel,
                        data.agentMissions, data.agentMissionsOk,
                        data.agentIntelSeconds,
                        data.agentPredictedTarget,
                        data.raidSeizures, data.raidSeizedCash,
                        data.raidSeizedStock, data.raidRescuedCash,
                        data.raidRescuedStock);
                }
                // 7aj) Bencana/moral/kereta/vassal Tahap 53.
                var disaster = DisasterMoraleVassalSystem.Instance;
                if (disaster != null)
                    disaster.RestoreState(data.workforceMorale,
                        data.wagesDelayed, data.wageArrears,
                        data.totalWagesPaid, data.totalBonusesPaid,
                        data.strikesSeen, data.firesSeen,
                        data.firesContained, data.droughtsSeen,
                        data.totalFireDamage, data.trainContracts,
                        data.trainUnits, data.trainRevenue,
                        data.vassalRegions,
                        data.totalTributeCollected,
                        data.tributesCollected);
                // 7ak) Endgame Tahap 54.
                var endgame = EndgameSmugglingSystem.Instance;
                if (endgame != null)
                    endgame.RestoreState(data.droneFlights,
                        data.droneUnits, data.droneRevenue,
                        data.subVoyages, data.subUnits,
                        data.subRevenue, data.mediaCampaigns,
                        data.asylumSigned, data.asylumActivations,
                        data.streetSold, data.streetRevenue,
                        data.pesoRate, data.rateShifts);

                // 8) Kamera.
                var iso = FindFirstObjectByType<MobileIsometricCamera>();
                if (iso != null && data.hasCamera)
                {
                    iso.SetDesired(new Vector3(data.camX, data.camY, data.camZ),
                                   data.camYaw, data.camZoom);
                    iso.SnapToDesired();
                }

                LoadCount++;
                LastSaveInfo = "dimuat dari " + data.savedAtUtc + " UTC";
                Debug.Log("TAHAP14_LOAD_OK mode=" + Mode +
                          " clean=" + (eco != null ? eco.CleanCash : -1) +
                          " dirty=" + (eco != null ? eco.DirtyCash : -1) +
                          " heat=" + (eco != null
                              ? eco.GlobalHeat.ToString("F1") : "-") +
                          " regions=" + data.unlockedRegions.FindAll(x => x).Count +
                          " research=" + data.research.Count +
                          " buildings=" + restored.FindAll(x => x != null).Count +
                          "/" + data.buildings.Count +
                          " roads=" + roadsRestored + "/" + data.roads.Count +
                          " trucks=" + data.trucks.Count +
                          " lieutenants=" + data.lieutenants.Count +
                          " capo=" + data.capoIndex +
                          " storyMisi=" + (data.storyMission + 1) +
                          " storyTahap=" + data.storyStage);
                OnStatusMessage?.Invoke("Save dimuat (" +
                    GameSession.ModeName(Mode) + ")");
                return true;
            }
            catch (Exception e)
            {
                Debug.LogError("TAHAP14_LOAD_GAGAL " + e);
                OnStatusMessage?.Invoke("Load gagal: " + e.Message);
                return false;
            }
        }


        // -------------------------------------- Tahap 46 kode simpanan
        /// <summary>True hanya di scene Main (bukan MainMenu):
        /// ekspor/impor di menu utama tidak boleh menimpa save
        /// dengan keadaan kosong / memuat dunia yang belum ada.</summary>
        public static bool InGameplayScene =>
            SceneManager.GetActiveScene().name == "Main";

        /// <summary>
        /// Tahap 46: ekspor save JSON lokal menjadi kode teks
        /// "CTM1.&lt;Base64(GZip(JSON))&gt;.&lt;checksum SHA-256 8 hex&gt;"
        /// dan salin ke clipboard (GUIUtility.systemCopyBuffer)
        /// agar bisa ditempel/dibagikan ke perangkat Android lain.
        /// Di scene Main keadaan nyata disimpan dulu; di MainMenu
        /// file save yang ada dipakai apa adanya (tidak ditimpa).
        /// Mengembalikan kode, atau null bila belum ada save.
        /// </summary>
        public string ExportSaveCode()
        {
            Init();
            if (InGameplayScene && _started && !IsHardcoreGameOver)
                SaveGame("ekspor kode");
            if (!SaveExists)
            {
                LastSaveCodeMessage = "belum ada save untuk diekspor";
                OnStatusMessage?.Invoke(LastSaveCodeMessage);
                Debug.LogWarning("TAHAP46_EKSPOR_GAGAL belum ada save");
                return null;
            }
            string json = File.ReadAllText(SavePath);
            string code = EncodeSaveJson(json);
            GUIUtility.systemCopyBuffer = code;
            SaveCodeExportCount++;
            LastSaveCodeLength = code.Length;
            LastSaveCodeMessage = "kode tersalin (" + code.Length +
                " karakter, JSON " + json.Length + " karakter)";
            Debug.Log("TAHAP46_EKSPOR_OK panjangKode=" + code.Length +
                      " panjangJson=" + json.Length +
                      " clipboardSama=" +
                      (GUIUtility.systemCopyBuffer == code) +
                      " totalEkspor=" + SaveCodeExportCount +
                      " awalan=" + code.Substring(0, 24) + "...");
            OnStatusMessage?.Invoke("Kode simpanan tersalin ke clipboard.");
            return code;
        }

        /// <summary>
        /// Tahap 46: impor kode simpanan. Kode divalidasi penuh
        /// (awalan, Base64, GZip, checksum, JSON SaveData) SEBELUM
        /// file lokal disentuh; save lama dicadangkan ke
        /// cartel_tycoon_save.json.bak. Di scene Main keadaan
        /// langsung dimuat; di MainMenu file siap untuk LANJUTKAN.
        /// </summary>
        public bool ImportSaveCode(string code, out string message)
        {
            Init();
            if (!TryDecodeSaveCode(code, out string json,
                                   out message))
            {
                LastSaveCodeMessage = message;
                Debug.LogWarning("TAHAP46_IMPOR_GAGAL " + message);
                OnStatusMessage?.Invoke(message);
                return false;
            }
            try
            {
                Directory.CreateDirectory(
                    Path.GetDirectoryName(SavePath));
                if (SaveExists)
                    File.Copy(SavePath, SavePath + ".bak", true);
                File.WriteAllText(SavePath, json);
            }
            catch (Exception e)
            {
                message = "gagal menulis save: " + e.Message;
                LastSaveCodeMessage = message;
                Debug.LogWarning("TAHAP46_IMPOR_GAGAL " + message);
                return false;
            }
            int exportsBefore = SaveCodeExportCount;
            int importsBefore = SaveCodeImportCount;
            if (InGameplayScene && _started && !LoadGame())
            {
                message = "kode valid tetapi load gagal";
                LastSaveCodeMessage = message;
                return false;
            }
            // Statistik impor milik perangkat ini, bukan kode asal.
            SaveCodeExportCount = Mathf.Max(exportsBefore,
                                            SaveCodeExportCount);
            SaveCodeImportCount = Mathf.Max(importsBefore,
                                            SaveCodeImportCount) + 1;
            LastSaveCodeLength = (code ?? "").Trim().Length;
            var peek = PeekSave();
            message = "impor berhasil: mode " +
                GameSession.ModeName((GameMode)Mathf.Clamp(
                    peek != null ? peek.mode : 0, 0, 2)) +
                ", CleanCash $" +
                (peek != null ? peek.cleanCash.ToString("N0") : "?") +
                ", " + (peek != null ? peek.buildings.Count : 0) +
                " bangunan";
            LastSaveCodeMessage = message;
            Debug.Log("TAHAP46_IMPOR_OK " + message +
                      " totalImpor=" + SaveCodeImportCount +
                      " dimuatLangsung=" + (InGameplayScene && _started));
            OnStatusMessage?.Invoke(message);
            // Persist statistik impor tanpa mengubah isi permainan.
            if (InGameplayScene && _started && !IsHardcoreGameOver)
                SaveGame("impor kode");
            return true;
        }

        /// <summary>JSON save -> kode CTM1 (GZip + Base64 + checksum).</summary>
        public static string EncodeSaveJson(string json)
        {
            byte[] raw = Encoding.UTF8.GetBytes(json ?? "");
            byte[] packed;
            using (var ms = new MemoryStream())
            {
                using (var gz = new GZipStream(ms,
                           System.IO.Compression.CompressionLevel.Optimal, true))
                    gz.Write(raw, 0, raw.Length);
                packed = ms.ToArray();
            }
            return SaveCodePrefix + Convert.ToBase64String(packed) +
                   "." + Checksum(raw);
        }

        /// <summary>
        /// Kode CTM1 -> JSON save tervalidasi. Spasi/baris baru
        /// dari tempelan dibuang; kode tanpa awalan juga diterima
        /// selama Base64+GZip+checksum (bila ada) cocok.
        /// </summary>
        public static bool TryDecodeSaveCode(string code,
            out string json, out string message)
        {
            json = null;
            if (string.IsNullOrWhiteSpace(code))
            {
                message = "kode kosong — tempel kode simpanan dulu";
                return false;
            }
            string cleaned = code.Replace(" ", "").Replace("\n", "")
                                 .Replace("\r", "").Replace("\t", "")
                                 .Trim();
            if (cleaned.StartsWith(SaveCodePrefix,
                    StringComparison.OrdinalIgnoreCase))
                cleaned = cleaned.Substring(SaveCodePrefix.Length);
            string expectedChecksum = null;
            int dot = cleaned.LastIndexOf('.');
            if (dot > 0 && cleaned.Length - dot - 1 == 8)
            {
                expectedChecksum = cleaned.Substring(dot + 1)
                                          .ToLowerInvariant();
                cleaned = cleaned.Substring(0, dot);
            }
            byte[] packed;
            try { packed = Convert.FromBase64String(cleaned); }
            catch
            {
                message = "kode tidak valid (bukan Base64)";
                return false;
            }
            byte[] raw;
            try
            {
                using (var input = new MemoryStream(packed))
                using (var gz = new GZipStream(input,
                           CompressionMode.Decompress))
                using (var output = new MemoryStream())
                {
                    gz.CopyTo(output);
                    raw = output.ToArray();
                }
            }
            catch
            {
                message = "kode rusak (gagal membuka kompresi)";
                return false;
            }
            if (expectedChecksum != null &&
                Checksum(raw) != expectedChecksum)
            {
                message = "kode rusak (checksum tidak cocok)";
                return false;
            }
            json = Encoding.UTF8.GetString(raw);
            SaveData data;
            try { data = JsonUtility.FromJson<SaveData>(json); }
            catch { data = null; }
            if (data == null || data.buildings == null ||
                data.unlockedRegions == null || data.version < 1)
            {
                json = null;
                message = "kode bukan save Cartel Tycoon yang valid";
                return false;
            }
            message = "kode valid";
            return true;
        }

        static string Checksum(byte[] raw)
        {
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(raw);
                var sb = new StringBuilder(8);
                for (int i = 0; i < 4; i++)
                    sb.Append(hash[i].ToString("x2"));
                return sb.ToString();
            }
        }

        static GameObject FindBuildingPrefab(
            BuildingPlacementSystem placement, string kind)
        {
            if (placement == null || placement.buildingOptions == null)
                return null;
            foreach (var option in placement.buildingOptions)
            {
                if (option == null) continue;
                var bb = option.GetComponent<BuildingBase>();
                if (bb != null && bb.buildingName == kind) return option;
            }
            return null;
        }
    }
}
