using System;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 40: tutorial interaktif 3 menit pertama (guided
    /// onboarding) untuk pemain baru. Lima langkah berurutan yang
    /// terdeteksi dari keadaan game NYATA (bukan tombol "lanjut"
    /// pura-pura):
    ///   1. Bangun Farm          -> Farm terpasang bertambah
    ///   2. Sambungkan jalan     -> tile jalan bertambah >= 3
    ///   3. Ekspor barang        -> ExportDock.GoodsSold bertambah
    ///   4. Cuci DirtyCash       -> Laundromat.TotalLaundered naik
    ///   5. Turunkan Heat        -> Heat turun >= 15 dari awal
    ///      langkah (suap pejabat Tahap 13) atau Heat &lt;= 5
    /// UI (GuidedTutorialUI) menyorot tombol HUD terkait dengan
    /// panah beranimasi + tooltip singkat dan tombol SKIP
    /// TUTORIAL; overlay tidak menghalangi input game
    /// (non-intrusive). Baseline diambil saat tutorial dimulai /
    /// langkah aktif, jadi bangunan lama pemain lama tidak
    /// langsung menyelesaikan langkah. Keadaan (langkah aktif,
    /// selesai/dilewati, statistik) disimpan JSON Tahap 14;
    /// game baru mengulang tutorial dari langkah 1.
    /// UI &amp; gameplay lama tidak diubah.
    /// </summary>
    public class GuidedTutorialManager : MonoBehaviour
    {
        public static GuidedTutorialManager Instance { get; private set; }

        public const int StepCount = 5;
        public const int RoadTilesNeeded = 3;
        public const float HeatDropNeeded = 15f;
        public const float HeatSafeLevel = 5f;
        /// <summary>Hadiah CleanCash sekali saat tutorial tamat.</summary>
        public const int CompletionReward = 1000;

        public enum TutorialStep
        {
            BuildFarm = 0,
            ConnectRoad = 1,
            ExportGoods = 2,
            LaunderCash = 3,
            LowerHeat = 4,
            Done = 5,
        }

        public TutorialStep CurrentStep { get; private set; } =
            TutorialStep.BuildFarm;
        public bool IsActive => CurrentStep != TutorialStep.Done;
        public bool Completed { get; private set; }
        public bool Skipped { get; private set; }
        public int StepsCompleted { get; private set; }
        public int TimesSkipped { get; private set; }
        public int TimesCompleted { get; private set; }
        public float ActiveSeconds { get; private set; }
        public string LastMessage { get; private set; } = "";

        public event Action OnTutorialChanged;

        // Baseline keadaan nyata saat langkah aktif dimulai.
        int _farmBaseline;
        int _roadBaseline;
        int _exportBaseline;
        int _launderBaseline;
        float _heatBaseline;
        int _bribeBaseline;
        float _stepSeconds;
        bool _initialized;

        public static string StepTitle(TutorialStep step) => step switch
        {
            TutorialStep.BuildFarm => "1/5 BANGUN FARM",
            TutorialStep.ConnectRoad => "2/5 SAMBUNGKAN JALAN",
            TutorialStep.ExportGoods => "3/5 EKSPOR BARANG",
            TutorialStep.LaunderCash => "4/5 CUCI DIRTYCASH",
            TutorialStep.LowerHeat => "5/5 TURUNKAN HEAT",
            _ => "TUTORIAL SELESAI",
        };

        public static string StepTooltip(TutorialStep step) => step switch
        {
            TutorialStep.BuildFarm =>
                "Tekan FARM lalu pasang di tanah kosong. " +
                "Farm menghasilkan bahan mentah untuk kerajaanmu.",
            TutorialStep.ConnectRoad =>
                "Tekan JALAN ($40) lalu seret minimal " +
                RoadTilesNeeded + " tile dari Farm. " +
                "Jalan mempercepat kurir antar-bangunan.",
            TutorialStep.ExportGoods =>
                "Bangun EXPORT Dock dan kirim barang ke sana. " +
                "Barang terjual jadi DirtyCash di brankas dermaga.",
            TutorialStep.LaunderCash =>
                "Bangun LAUNDRY (Laundromat). DirtyCash dicuci " +
                "otomatis jadi CleanCash yang aman dibelanjakan.",
            TutorialStep.LowerHeat =>
                "Heat tinggi memancing raid polisi. Tekan SUAP " +
                "PEJABAT untuk menurunkan Heat 35 poin.",
            _ => "Kamu sudah menguasai dasar-dasarnya, Capo!",
        };

        /// <summary>Nama GameObject tombol HUD yang disorot.</summary>
        public static string StepTargetName(TutorialStep step) =>
            step switch
            {
                TutorialStep.BuildFarm => "TombolPilihFARM",
                TutorialStep.ConnectRoad => "TombolJalanTanah",
                TutorialStep.ExportGoods => "TombolPilihEXPORT",
                TutorialStep.LaunderCash => "TombolPilihLAUNDRY",
                TutorialStep.LowerHeat => "TombolSuap",
                _ => "",
            };

        void Awake() => Init();

        /// <summary>Inisialisasi (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            Instance = this;
            if (_initialized) return;
            _initialized = true;
            CaptureBaselines();
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>
        /// Cek penyelesaian langkah aktif dari keadaan nyata.
        /// Dipanggil Update di game, manual oleh perekam.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (!IsActive) return;
            ActiveSeconds += deltaTime;
            _stepSeconds += deltaTime;
            if (IsCurrentStepSatisfied()) AdvanceStep();
        }

        /// <summary>Mulai ulang tutorial dari langkah 1.</summary>
        public void StartTutorial()
        {
            CurrentStep = TutorialStep.BuildFarm;
            Completed = false;
            Skipped = false;
            StepsCompleted = 0;
            ActiveSeconds = 0f;
            CaptureBaselines();
            LastMessage = "Tutorial dimulai: " +
                          StepTitle(CurrentStep);
            Debug.Log("TAHAP40_MULAI " + LastMessage);
            OnTutorialChanged?.Invoke();
        }

        /// <summary>Game baru: tutorial aktif lagi dari awal.</summary>
        public void ResetTutorial() => StartTutorial();

        /// <summary>Tombol SKIP TUTORIAL: berhenti tanpa hadiah.</summary>
        public bool SkipTutorial()
        {
            if (!IsActive) return false;
            CurrentStep = TutorialStep.Done;
            Skipped = true;
            Completed = false;
            TimesSkipped++;
            LastMessage = "Tutorial dilewati di langkah " +
                          (StepsCompleted + 1) + "/" + StepCount + ".";
            Debug.Log("TAHAP40_SKIP " + LastMessage);
            OnTutorialChanged?.Invoke();
            return true;
        }

        /// <summary>Kemajuan langkah aktif untuk tooltip (teks).</summary>
        public string ProgressText()
        {
            switch (CurrentStep)
            {
                case TutorialStep.BuildFarm:
                    return "Farm terpasang: " + FarmCount() +
                           " (perlu +" + "1)";
                case TutorialStep.ConnectRoad:
                    return "Tile jalan baru: " +
                           Mathf.Max(0, RoadNetwork.TileCount -
                                        _roadBaseline) +
                           "/" + RoadTilesNeeded;
                case TutorialStep.ExportGoods:
                    return "Barang diekspor: " +
                           Mathf.Max(0, ExportedGoods() -
                                        _exportBaseline) + " unit";
                case TutorialStep.LaunderCash:
                    return "DirtyCash dicuci: $" +
                           Mathf.Max(0, LaunderedTotal() -
                                        _launderBaseline)
                               .ToString("N0");
                case TutorialStep.LowerHeat:
                    var eco = EconomyAndHeatManager.Instance;
                    float heat = eco != null ? eco.GlobalHeat : 0f;
                    return "Heat sekarang " + heat.ToString("F0") +
                           " (target turun " +
                           HeatDropNeeded.ToString("F0") +
                           " atau <= " +
                           HeatSafeLevel.ToString("F0") + ")";
                default:
                    return Completed
                        ? "Selesai " + StepsCompleted + "/" + StepCount +
                          " langkah."
                        : "Dilewati (" + StepsCompleted + "/" +
                          StepCount + " langkah).";
            }
        }

        bool IsCurrentStepSatisfied()
        {
            switch (CurrentStep)
            {
                case TutorialStep.BuildFarm:
                    return FarmCount() > _farmBaseline;
                case TutorialStep.ConnectRoad:
                    return RoadNetwork.TileCount >=
                           _roadBaseline + RoadTilesNeeded;
                case TutorialStep.ExportGoods:
                    return ExportedGoods() > _exportBaseline;
                case TutorialStep.LaunderCash:
                    return LaunderedTotal() > _launderBaseline;
                case TutorialStep.LowerHeat:
                    var eco = EconomyAndHeatManager.Instance;
                    if (eco == null) return false;
                    var rival = RivalCartelManager.Instance;
                    bool bribed = rival != null &&
                                  rival.TotalBribes > _bribeBaseline;
                    // Suap berhasil selalu menyelesaikan langkah.
                    // Tanpa suap: Heat turun cukup dari awal
                    // langkah, atau Heat memang sudah aman dan
                    // tooltip sempat terbaca 4 detik (tidak
                    // langsung selesai sebelum panah terlihat).
                    return bribed ||
                           (_heatBaseline > HeatSafeLevel &&
                            eco.GlobalHeat <=
                                _heatBaseline - HeatDropNeeded) ||
                           (eco.GlobalHeat <= HeatSafeLevel &&
                            _stepSeconds >= 4f);
                default:
                    return false;
            }
        }

        void AdvanceStep()
        {
            StepsCompleted++;
            var finished = CurrentStep;
            if (finished == TutorialStep.LowerHeat)
            {
                CurrentStep = TutorialStep.Done;
                Completed = true;
                Skipped = false;
                TimesCompleted++;
                var eco = EconomyAndHeatManager.Instance;
                if (eco != null) eco.AddCleanCash(CompletionReward);
                LastMessage = "Tutorial selesai dalam " +
                              ActiveSeconds.ToString("F0") +
                              " detik! Hadiah $" +
                              CompletionReward.ToString("N0") +
                              " CleanCash.";
            }
            else
            {
                CurrentStep = (TutorialStep)((int)finished + 1);
                CaptureBaselines();
                LastMessage = "Langkah " + ((int)finished + 1) +
                              " beres! Lanjut: " +
                              StepTitle(CurrentStep);
            }
            Debug.Log("TAHAP40_LANGKAH " + LastMessage);
            OnTutorialChanged?.Invoke();
        }

        void CaptureBaselines()
        {
            _farmBaseline = FarmCount();
            _roadBaseline = RoadNetwork.TileCount;
            _exportBaseline = ExportedGoods();
            _launderBaseline = LaunderedTotal();
            var eco = EconomyAndHeatManager.Instance;
            _heatBaseline = eco != null ? eco.GlobalHeat : 0f;
            var rival = RivalCartelManager.Instance;
            _bribeBaseline = rival != null ? rival.TotalBribes : 0;
            _stepSeconds = 0f;
        }

        static int FarmCount()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return 0;
            int n = 0;
            foreach (var b in eco.Buildings)
                if (b != null && b.IsPlaced &&
                    b.buildingName == "Farm") n++;
            return n;
        }

        static int ExportedGoods()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return 0;
            int n = 0;
            foreach (var b in eco.Buildings)
                if (b is ExportDock dock) n += dock.GoodsSold;
            return n;
        }

        static int LaunderedTotal()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return 0;
            int n = 0;
            foreach (var b in eco.Buildings)
                if (b is LaunderingBuilding laundry)
                    n += laundry.TotalLaundered;
            return n;
        }

        /// <summary>Pulihkan dari save JSON (save lama = langkah 1).</summary>
        public void RestoreState(int step, bool completed, bool skipped,
                                 int stepsCompleted, int timesSkipped,
                                 int timesCompleted, float activeSeconds)
        {
            CurrentStep = (TutorialStep)Mathf.Clamp(
                step, 0, (int)TutorialStep.Done);
            Completed = completed;
            Skipped = skipped;
            StepsCompleted = Mathf.Clamp(stepsCompleted, 0, StepCount);
            TimesSkipped = Mathf.Max(0, timesSkipped);
            TimesCompleted = Mathf.Max(0, timesCompleted);
            ActiveSeconds = Mathf.Max(0f, activeSeconds);
            // Baseline segar agar keadaan hasil load tidak langsung
            // menyelesaikan langkah yang sedang aktif.
            CaptureBaselines();
            LastMessage = IsActive
                ? "Tutorial dilanjutkan: " + StepTitle(CurrentStep)
                : ProgressText();
            OnTutorialChanged?.Invoke();
        }
    }
}
