using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>Kategori berita di koran riwayat (Tahap 49).</summary>
    public enum EventHistoryCategory
    {
        Transaction = 0,
        Raid = 1,
        Battle = 2,
        World = 3,
    }

    /// <summary>
    /// TAHAP 49: Log Riwayat Kejadian (koran kronologis).
    /// Mencatat kejadian besar permainan secara berurutan:
    /// transaksi besar (delta Clean/DirtyCash >= $5.000 dari
    /// EconomyAndHeatManager.OnEconomyChanged), raid polisi
    /// (OnPoliceRaid), serangan rival &amp; penyergapan pos
    /// pemeriksaan (pertempuran), perubahan bintang teror,
    /// dan peristiwa dunia. Kejadian pertempuran/raid juga
    /// memunculkan efek NYATA dari ObjectPoolManager
    /// (ledakan + proyektil tracer + teks melayang + tas
    /// uang) tanpa Instantiate baru. Log dibatasi 120
    /// entri terbaru dan ikut save JSON SaveLoadManager.
    /// </summary>
    public class EventHistorySystem : MonoBehaviour
    {
        public static EventHistorySystem Instance
        { get; private set; }

        public const int MaxEntries = 120;
        public const int MajorTransactionThreshold = 5000;

        [Serializable]
        public class HistoryEntry
        {
            public int day;
            public int category; // EventHistoryCategory
            public string title = "";
            public string detail = "";
            public int amount;
        }

        readonly List<HistoryEntry> _entries =
            new List<HistoryEntry>();
        public IReadOnlyList<HistoryEntry> Entries => _entries;

        public int TotalRecorded { get; private set; }
        public int NewspaperOpens { get; private set; }
        public int LastCategoryFilter { get; private set; } = -1;

        public event Action OnHistoryChanged;

        bool _initialized;
        bool _subscribed;
        int _lastClean;
        int _lastDirty;
        bool _baselineSet;
        bool _rivalWasActive;
        float _subscribeTimer;

        void Awake() => Init();
        void Start() => Init();

        /// <summary>Siapkan sistem + langganan event (idempoten).</summary>
        public void Init()
        {
            Instance = this;
            if (_initialized) { TrySubscribe(); return; }
            _initialized = true;
            TrySubscribe();
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Polling tepi serangan rival (perekam manual).</summary>
        public void Tick(float deltaTime)
        {
            if (!_initialized) Init();
            _subscribeTimer -= deltaTime;
            if (_subscribeTimer <= 0f)
            {
                _subscribeTimer = 1f;
                TrySubscribe();
            }
            var rival = RivalCartelManager.Instance;
            bool active = rival != null && rival.AttackActive;
            if (active && !_rivalWasActive)
            {
                var target = rival.AttackTarget;
                string name = target != null
                    ? target.buildingName : "markas";
                Record(EventHistoryCategory.Battle,
                    "Serangan rival ke " + name,
                    "Kartel rival menyerang " + name +
                    ". Pertahankan bangunanmu!", 0);
                if (target != null)
                    BattleEffects(target.transform.position,
                                  "SERANGAN RIVAL!");
            }
            _rivalWasActive = active;
        }

        void TrySubscribe()
        {
            if (_subscribed) return;
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return;
            _subscribed = true;
            _lastClean = eco.CleanCash;
            _lastDirty = eco.DirtyCash;
            _baselineSet = true;
            eco.OnEconomyChanged += OnEconomyChanged;
            eco.OnPoliceRaid += OnPoliceRaid;
            eco.OnTerrorStarsChanged += OnTerrorStarsChanged;
            var checkpoints = PoliceCheckpointSystem.Instance;
            if (checkpoints != null)
                checkpoints.OnInspection += OnInspection;
            var world = DynamicWorldEventManager.Instance;
            if (world != null)
            {
                world.OnWorldEventStarted += OnWorldEventStarted;
                world.OnWorldEventEnded += OnWorldEventEnded;
            }
        }

        // -------------------------------------------------- event nyata
        void OnEconomyChanged()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return;
            if (!_baselineSet)
            {
                _lastClean = eco.CleanCash;
                _lastDirty = eco.DirtyCash;
                _baselineSet = true;
                return;
            }
            int cleanDelta = eco.CleanCash - _lastClean;
            int dirtyDelta = eco.DirtyCash - _lastDirty;
            _lastClean = eco.CleanCash;
            _lastDirty = eco.DirtyCash;
            if (Mathf.Abs(cleanDelta) >= MajorTransactionThreshold)
                Record(EventHistoryCategory.Transaction,
                    cleanDelta > 0
                        ? "Transaksi bersih masuk"
                        : "Pengeluaran besar",
                    (cleanDelta > 0 ? "+" : "") +
                    Money(cleanDelta) + " uang bersih. Saldo " +
                    Money(eco.CleanCash) + ".", cleanDelta);
            if (Mathf.Abs(dirtyDelta) >= MajorTransactionThreshold)
                Record(EventHistoryCategory.Transaction,
                    dirtyDelta > 0
                        ? "Uang kotor masuk brankas"
                        : "Uang kotor keluar",
                    (dirtyDelta > 0 ? "+" : "") +
                    Money(dirtyDelta) + " uang kotor. Saldo " +
                    Money(eco.DirtyCash) + ".", dirtyDelta);
        }

        void OnPoliceRaid(BuildingBase building)
        {
            string name = building != null
                ? building.buildingName : "operasi";
            Record(EventHistoryCategory.Raid,
                "RAID POLISI di " + name,
                "Polisi federal menggerebek " + name +
                " dan menutupnya sementara. Heat turun, " +
                "produksi berhenti.", 0);
            if (building != null)
                BattleEffects(building.transform.position,
                              "RAID POLISI!");
        }

        void OnTerrorStarsChanged(int before, int after)
        {
            Record(EventHistoryCategory.World,
                "Bintang teror " + before + " -> " + after,
                after > before
                    ? "Pemerintah menaikkan level respons teror."
                    : "Tekanan pemerintah mereda.", 0);
        }

        void OnInspection(
            PoliceCheckpointSystem.InspectionResult result)
        {
            if (result.ambushed)
            {
                Record(EventHistoryCategory.Battle,
                    "Penyergapan pos pemeriksaan",
                    "Kurir disergap! " + result.seized +
                    " unit disita, denda " + Money(result.fine) +
                    ".", -result.fine);
            }
            else if (result.bribed)
            {
                Record(EventHistoryCategory.Transaction,
                    "Suap pos pemeriksaan",
                    "Petugas dibayar, kurir lolos tanpa sitaan.",
                    -result.fine);
            }
        }

        void OnWorldEventStarted(WorldEventKind kind) =>
            Record(EventHistoryCategory.World,
                "Peristiwa dunia: " + WorldEventName(kind),
                "Kondisi pasar & penegakan hukum berubah " +
                "sementara.", 0);

        void OnWorldEventEnded(WorldEventKind kind) =>
            Record(EventHistoryCategory.World,
                "Peristiwa berakhir: " + WorldEventName(kind),
                "Situasi kembali normal.", 0);

        static string WorldEventName(WorldEventKind kind) =>
            kind switch
            {
                WorldEventKind.BorderCrackdown =>
                    "Razia Perbatasan",
                WorldEventKind.BlackMarketBoom =>
                    "Boom Pasar Gelap",
                WorldEventKind.CorruptionScandal =>
                    "Skandal Korupsi",
                _ => kind.ToString(),
            };

        /// <summary>
        /// Efek pertempuran dari pool: ledakan + rentetan
        /// proyektil + teks melayang, semua pakai ulang.
        /// </summary>
        public void BattleEffects(Vector3 position, string text)
        {
            var pool = ObjectPoolManager.Instance ??
                FindFirstObjectByType<ObjectPoolManager>();
            if (pool == null) return;
            pool.Init();
            Vector3 center = position + Vector3.up * 3.5f;
            pool.SpawnExplosion(center, 1.4f);
            for (int i = 0; i < 6; i++)
            {
                float angle = i * 60f * Mathf.Deg2Rad;
                Vector3 from = center + new Vector3(
                    Mathf.Cos(angle) * 16f, 2.5f,
                    Mathf.Sin(angle) * 16f);
                pool.SpawnProjectile(from, center, 60f);
            }
            pool.SpawnFloatingText(center + Vector3.up * 4f,
                text, new Color(1f, 0.45f, 0.30f));
        }

        // -------------------------------------------------- log
        /// <summary>Catat satu kejadian ke koran kronologis.</summary>
        public HistoryEntry Record(EventHistoryCategory category,
            string title, string detail, int amount)
        {
            if (!_initialized) Init();
            var ledger = DailyLedgerManager.Instance;
            var entry = new HistoryEntry
            {
                day = ledger != null ? ledger.CurrentDay : 1,
                category = (int)category,
                title = title ?? "",
                detail = detail ?? "",
                amount = amount,
            };
            _entries.Add(entry);
            while (_entries.Count > MaxEntries)
                _entries.RemoveAt(0);
            TotalRecorded++;
            OnHistoryChanged?.Invoke();
            return entry;
        }

        /// <summary>Entri terfilter; -1 = semua kategori.</summary>
        public List<HistoryEntry> Filter(int category)
        {
            var result = new List<HistoryEntry>();
            foreach (var e in _entries)
                if (category < 0 || e.category == category)
                    result.Add(e);
            return result;
        }

        public int CountOf(EventHistoryCategory category)
        {
            int n = 0;
            foreach (var e in _entries)
                if (e.category == (int)category) n++;
            return n;
        }

        public void NoteNewspaperOpened()
        {
            NewspaperOpens++;
            OnHistoryChanged?.Invoke();
        }

        public void NoteCategoryFilter(int category)
        {
            LastCategoryFilter = Mathf.Clamp(category, -1, 3);
        }

        /// <summary>Game baru: koran kosong, statistik nol.</summary>
        public void ResetHistory()
        {
            _entries.Clear();
            TotalRecorded = 0;
            NewspaperOpens = 0;
            LastCategoryFilter = -1;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
            {
                _lastClean = eco.CleanCash;
                _lastDirty = eco.DirtyCash;
                _baselineSet = true;
            }
            OnHistoryChanged?.Invoke();
        }

        /// <summary>Pulihkan koran + statistik dari save JSON.</summary>
        public void RestoreState(List<HistoryEntry> entries,
            int totalRecorded, int newspaperOpens,
            int lastCategoryFilter)
        {
            if (!_initialized) Init();
            _entries.Clear();
            if (entries != null)
                foreach (var e in entries)
                    if (e != null) _entries.Add(e);
            while (_entries.Count > MaxEntries)
                _entries.RemoveAt(0);
            TotalRecorded = Mathf.Max(TotalRecorded,
                Mathf.Max(0, totalRecorded));
            if (entries != null)
                TotalRecorded = Mathf.Max(0, totalRecorded);
            NewspaperOpens = Mathf.Max(0, newspaperOpens);
            LastCategoryFilter =
                Mathf.Clamp(lastCategoryFilter, -1, 3);
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
            {
                _lastClean = eco.CleanCash;
                _lastDirty = eco.DirtyCash;
                _baselineSet = true;
            }
            OnHistoryChanged?.Invoke();
        }

        public static string Money(int amount) =>
            (amount < 0 ? "-$" : "$") +
            Mathf.Abs(amount).ToString("N0",
                System.Globalization.CultureInfo.InvariantCulture);
    }
}
