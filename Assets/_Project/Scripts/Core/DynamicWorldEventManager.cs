using System;
using UnityEngine;

namespace GameTycoon.Core
{
    /// <summary>Jenis peristiwa dunia acak (Tahap 32).</summary>
    public enum WorldEventKind
    {
        None = 0,
        BorderCrackdown = 1,   // razia perbatasan: inspeksi 2x
        BlackMarketBoom = 2,   // harga pasar gelap naik: ekspor +50%
        CorruptionScandal = 3, // skandal korupsi: suap nonaktif
    }

    /// <summary>
    /// Tahap 32: Peristiwa Dunia Acak &amp; Krisis Dinamis
    /// (Dynamic World Events).
    ///
    /// Peristiwa global tak terjadwal muncul tiap 3-5 hari game
    /// (acak, jenis yang sama tidak muncul dua kali berturut-turut)
    /// dan berlangsung 2 hari game (1 hari = 60 detik buku harian
    /// Tahap 23). Timer memakai deltaTime dunia, jadi ikut
    /// Pause/2x/3x Tahap 31. Sistem kampanye cerita (Tahap 16) dan
    /// kontrak dinamis (Tahap 20) tidak diubah; peristiwa hanya
    /// memodifikasi tiga tuas nyata yang sudah ada:
    ///
    /// - BORDER CRACKDOWN: peluang GAGAL inspeksi berlipat 2x di
    ///   checkpoint Export Dock (ConcealmentSystem Tahap 17) dan pos
    ///   pemeriksaan jalan raya (PoliceCheckpointSystem Tahap 21).
    ///   Rating lolos efektif = 100 - 2 x (100 - rating), dijepit
    ///   2..98 (mis. rating 80% -> 60%, gagal 20% -> 40%).
    /// - BLACK MARKET BOOM: nilai ekspor +50% (x1,5) lewat
    ///   ExportDock.EffectivePrice, menumpuk di atas bonus riset
    ///   catalysts / letnan / level yang sudah ada.
    /// - CORRUPTION SCANDAL: semua suap nonaktif sementara — suap
    ///   pejabat (RivalCartelManager Tahap 13) dan suap petugas pos
    ///   (PoliceCheckpointSystem Tahap 21) ditolak, dan suap petugas
    ///   yang sedang berjalan ikut dibekukan efeknya selama skandal
    ///   (timernya tetap berjalan).
    ///
    /// Banner peringatan + chip status + panel detail ditampilkan
    /// DynamicWorldEventUI. Keadaan peristiwa (jenis aktif, sisa
    /// waktu, jadwal berikutnya, statistik) disimpan SaveLoadManager
    /// ke save JSON.
    /// </summary>
    public class DynamicWorldEventManager : MonoBehaviour
    {
        public static DynamicWorldEventManager Instance
        { get; private set; }

        /// <summary>Jeda acak antarperistiwa (hari game).</summary>
        public const int MinDaysBetweenEvents = 3;
        public const int MaxDaysBetweenEvents = 5;
        /// <summary>Lama satu peristiwa (hari game).</summary>
        public const float EventDurationDays = 2f;
        /// <summary>Pengali peluang gagal inspeksi saat crackdown.</summary>
        public const float CrackdownInspectionMultiplier = 2f;
        /// <summary>Pengali nilai ekspor saat boom (+50%).</summary>
        public const float BoomExportMultiplier = 1.5f;

        public WorldEventKind ActiveEvent { get; private set; } =
            WorldEventKind.None;
        public bool IsEventActive =>
            ActiveEvent != WorldEventKind.None;
        /// <summary>Sisa waktu peristiwa aktif (detik game).</summary>
        public float EventSecondsLeft { get; private set; }
        /// <summary>Detik game sampai peristiwa berikutnya muncul.</summary>
        public float NextEventSecondsLeft { get; private set; }
        public WorldEventKind LastEvent { get; private set; } =
            WorldEventKind.None;
        public int TotalEventsTriggered { get; private set; }
        public int CrackdownCount { get; private set; }
        public int BoomCount { get; private set; }
        public int ScandalCount { get; private set; }
        public string LastEventText { get; private set; } =
            "Belum ada peristiwa dunia.";

        public float EventDaysLeft =>
            EventSecondsLeft / DailyLedgerManager.DayLengthSeconds;
        public float NextEventDaysLeft =>
            NextEventSecondsLeft / DailyLedgerManager.DayLengthSeconds;

        // ------------------------------------------------ tuas efek nyata
        /// <summary>Pengali peluang gagal inspeksi yang berlaku.</summary>
        public float InspectionFailureMultiplier =>
            ActiveEvent == WorldEventKind.BorderCrackdown
                ? CrackdownInspectionMultiplier : 1f;
        /// <summary>Pengali nilai ekspor yang berlaku.</summary>
        public float ExportValueMultiplier =>
            ActiveEvent == WorldEventKind.BlackMarketBoom
                ? BoomExportMultiplier : 1f;
        /// <summary>True bila suap sedang dinonaktifkan skandal.</summary>
        public bool BribesDisabled =>
            ActiveEvent == WorldEventKind.CorruptionScandal;

        /// <summary>
        /// Rating lolos inspeksi efektif sesudah peristiwa dunia:
        /// saat crackdown peluang gagal (100-rating) berlipat 2x.
        /// Tanpa peristiwa / tanpa manajer, rating tidak berubah.
        /// </summary>
        public int EffectiveInspectionRating(int rating)
        {
            rating = Mathf.Clamp(rating, 0, 100);
            float fail = (100f - rating) *
                         InspectionFailureMultiplier;
            return Mathf.Clamp(Mathf.RoundToInt(100f - fail), 2, 98);
        }

        /// <summary>Versi statis aman-null untuk sistem inspeksi lama.</summary>
        public static int ApplyInspectionEvent(int rating) =>
            Instance != null
                ? Instance.EffectiveInspectionRating(rating)
                : Mathf.Clamp(rating, 0, 100);

        /// <summary>Pengali ekspor aman-null untuk ExportDock.</summary>
        public static float CurrentExportMultiplier =>
            Instance != null ? Instance.ExportValueMultiplier : 1f;

        /// <summary>Status suap aman-null untuk sistem suap lama.</summary>
        public static bool CurrentBribesDisabled =>
            Instance != null && Instance.BribesDisabled;

        /// <summary>Dipicu saat peristiwa mulai/berakhir/jadwal berubah.</summary>
        public event Action OnWorldEventChanged;
        /// <summary>Dipicu khusus saat peristiwa baru mulai (banner).</summary>
        public event Action<WorldEventKind> OnWorldEventStarted;
        /// <summary>Dipicu khusus saat peristiwa berakhir.</summary>
        public event Action<WorldEventKind> OnWorldEventEnded;

        bool _initialized;

        void Awake() => Init();

        /// <summary>Inisialisasi singleton (juga dipanggil perekam).</summary>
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
            if (!IsEventActive && NextEventSecondsLeft <= 0f)
                ScheduleNextEvent();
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
        /// Majukan timer peristiwa. Di game dipanggil Update
        /// (deltaTime dunia: ikut Pause/2x/3x Tahap 31); perekam
        /// preview memanggil manual. Peristiwa aktif berakhir =
        /// jadwal berikutnya diacak 3-5 hari; jadwal habis =
        /// peristiwa acak baru mulai.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            if (IsEventActive)
            {
                EventSecondsLeft -= deltaTime;
                if (EventSecondsLeft <= 0f) EndActiveEvent();
                return;
            }
            NextEventSecondsLeft -= deltaTime;
            if (NextEventSecondsLeft <= 0f)
                StartEvent(PickRandomEvent(), EventDurationDays);
        }

        WorldEventKind PickRandomEvent()
        {
            // Acak dari 3 jenis, tidak mengulang jenis terakhir.
            var kinds = new[]
            {
                WorldEventKind.BorderCrackdown,
                WorldEventKind.BlackMarketBoom,
                WorldEventKind.CorruptionScandal,
            };
            WorldEventKind pick;
            do
            {
                pick = kinds[UnityEngine.Random.Range(0, kinds.Length)];
            } while (pick == LastEvent);
            return pick;
        }

        void ScheduleNextEvent()
        {
            float days = UnityEngine.Random.Range(
                MinDaysBetweenEvents, MaxDaysBetweenEvents + 1);
            NextEventSecondsLeft =
                days * DailyLedgerManager.DayLengthSeconds;
        }

        /// <summary>Mulai satu peristiwa sekarang (jadwal acak).</summary>
        public bool StartEvent(WorldEventKind kind,
                               float durationDays)
        {
            if (kind == WorldEventKind.None || durationDays <= 0f)
                return false;
            ActiveEvent = kind;
            LastEvent = kind;
            EventSecondsLeft = durationDays *
                DailyLedgerManager.DayLengthSeconds;
            NextEventSecondsLeft = 0f;
            TotalEventsTriggered++;
            if (kind == WorldEventKind.BorderCrackdown)
                CrackdownCount++;
            else if (kind == WorldEventKind.BlackMarketBoom)
                BoomCount++;
            else if (kind == WorldEventKind.CorruptionScandal)
                ScandalCount++;
            LastEventText = TitleOf(kind) + " — " + EffectOf(kind) +
                            " (" + durationDays.ToString("F0") +
                            " hari)";
            Debug.Log("TAHAP32_PERISTIWA_MULAI jenis=" + kind +
                      " durasiHari=" + durationDays.ToString("F1") +
                      " total=" + TotalEventsTriggered);
            OnWorldEventStarted?.Invoke(kind);
            OnWorldEventChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Paksa peristiwa tertentu mulai sekarang. Hanya perekam
        /// preview/pengujian agar ketiga krisis terlihat dalam satu
        /// video; game normal memakai jadwal acak Tick.
        /// </summary>
        public bool ForceEvent(WorldEventKind kind,
                               float durationDays = EventDurationDays) =>
            StartEvent(kind, durationDays);

        /// <summary>
        /// Atur jadwal peristiwa berikutnya (hari dari sekarang).
        /// Hanya perekam preview/pengujian; game normal mengacak
        /// 3-5 hari sendiri.
        /// </summary>
        public void SetNextEventInDays(float days)
        {
            if (IsEventActive) return;
            NextEventSecondsLeft = Mathf.Max(0.01f, days) *
                DailyLedgerManager.DayLengthSeconds;
            OnWorldEventChanged?.Invoke();
        }

        /// <summary>Akhiri peristiwa aktif, jadwalkan yang berikutnya.</summary>
        public void EndActiveEvent()
        {
            if (!IsEventActive) return;
            var ended = ActiveEvent;
            ActiveEvent = WorldEventKind.None;
            EventSecondsLeft = 0f;
            ScheduleNextEvent();
            LastEventText = TitleOf(ended) +
                            " berakhir. Peristiwa berikutnya tak " +
                            "terjadwal (" + MinDaysBetweenEvents +
                            "-" + MaxDaysBetweenEvents + " hari).";
            Debug.Log("TAHAP32_PERISTIWA_SELESAI jenis=" + ended +
                      " berikutnyaHari=" +
                      NextEventDaysLeft.ToString("F1"));
            OnWorldEventEnded?.Invoke(ended);
            OnWorldEventChanged?.Invoke();
        }

        // ------------------------------------------------------ teks UI
        public static string TitleOf(WorldEventKind kind) =>
            kind == WorldEventKind.BorderCrackdown
                ? "BORDER CRACKDOWN" :
            kind == WorldEventKind.BlackMarketBoom
                ? "BLACK MARKET BOOM" :
            kind == WorldEventKind.CorruptionScandal
                ? "CORRUPTION SCANDAL" : "TIDAK ADA PERISTIWA";

        public static string SubtitleOf(WorldEventKind kind) =>
            kind == WorldEventKind.BorderCrackdown
                ? "Razia Perbatasan" :
            kind == WorldEventKind.BlackMarketBoom
                ? "Harga Pasar Gelap Naik" :
            kind == WorldEventKind.CorruptionScandal
                ? "Skandal Korupsi" : "-";

        public static string EffectOf(WorldEventKind kind) =>
            kind == WorldEventKind.BorderCrackdown
                ? "Peluang gagal inspeksi checkpoint & pos jalan " +
                  "raya 2x lipat" :
            kind == WorldEventKind.BlackMarketBoom
                ? "Nilai ekspor +50% (x1,5) di Export Dock" :
            kind == WorldEventKind.CorruptionScandal
                ? "Semua suap nonaktif: pejabat & petugas pos " +
                  "tidak bisa disuap" : "Dunia tenang.";

        // ------------------------------------------------------ save/load
        /// <summary>Game baru: tanpa peristiwa, jadwal acak 3-5 hari.</summary>
        public void ResetWorldEvents()
        {
            ActiveEvent = WorldEventKind.None;
            LastEvent = WorldEventKind.None;
            EventSecondsLeft = 0f;
            TotalEventsTriggered = 0;
            CrackdownCount = BoomCount = ScandalCount = 0;
            LastEventText = "Belum ada peristiwa dunia.";
            ScheduleNextEvent();
            OnWorldEventChanged?.Invoke();
        }

        /// <summary>Pulihkan keadaan peristiwa dari save JSON.</summary>
        public void RestoreState(int activeKind, float eventSecondsLeft,
                                 float nextEventSecondsLeft,
                                 int lastKind, int totalTriggered,
                                 int crackdowns, int booms, int scandals)
        {
            ActiveEvent = Enum.IsDefined(typeof(WorldEventKind),
                                         activeKind)
                ? (WorldEventKind)activeKind : WorldEventKind.None;
            LastEvent = Enum.IsDefined(typeof(WorldEventKind), lastKind)
                ? (WorldEventKind)lastKind : WorldEventKind.None;
            EventSecondsLeft = IsEventActive
                ? Mathf.Max(1f, eventSecondsLeft) : 0f;
            NextEventSecondsLeft = IsEventActive ? 0f
                : Mathf.Max(1f, nextEventSecondsLeft);
            TotalEventsTriggered = Mathf.Max(0, totalTriggered);
            CrackdownCount = Mathf.Max(0, crackdowns);
            BoomCount = Mathf.Max(0, booms);
            ScandalCount = Mathf.Max(0, scandals);
            LastEventText = IsEventActive
                ? TitleOf(ActiveEvent) + " — " +
                  EffectOf(ActiveEvent)
                : "Belum ada peristiwa dunia aktif.";
            Debug.Log("TAHAP32_PULIH aktif=" + ActiveEvent +
                      " sisaDetik=" +
                      EventSecondsLeft.ToString("F0") +
                      " jadwalDetik=" +
                      NextEventSecondsLeft.ToString("F0") +
                      " total=" + TotalEventsTriggered);
            OnWorldEventChanged?.Invoke();
        }
    }
}
