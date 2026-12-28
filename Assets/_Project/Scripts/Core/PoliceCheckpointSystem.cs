using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 21: Pos Pemeriksaan Jalan Raya (Police Checkpoints).
    /// Saat bintang Teror Nasional (Tahap 20) mencapai 2+, polisi
    /// mendirikan pos pemeriksaan SEMENTARA di jalan raya utama
    /// (tile aspal RoadNetwork; fallback jalan tanah / dekat wilayah
    /// pemain): barikade bergaris dengan celah lewat, kerucut,
    /// mobil patroli bersirene, petugas, dan rambu STOP.
    /// Jumlah pos: 2 bintang=1, 3=2, 4=3, 5=4. Pos berpindah
    /// lokasi tiap ±75 detik (sementara) dan ditarik bila bintang
    /// turun di bawah 2.
    ///
    /// Efek nyata: kurir BERMUATAN yang melewati pos dihentikan dan
    /// diperiksa (CourierVehicle.FollowPath memanggil
    /// TryHoldCourier). Hasil ditentukan rating penyamaran muatan
    /// (Tahap 17; panen mentah &amp; tas uang punya rating dasar
    /// sendiri, riset Bribed Inspectors +10, bintang tinggi
    /// memperketat) dan status suap: petugas yang disuap lewat
    /// panel POS JAGA (CleanCash, 120 detik) meloloskan semua
    /// kurir. Gagal = sebagian muatan DISITA + Heat naik; gagal
    /// telak = PENYERGAPAN (ambush): seluruh muatan disita, denda
    /// CleanCash, Heat melonjak, kurir ditahan lebih lama.
    /// Kurir kosong diloloskan tanpa pemeriksaan. Statistik +
    /// sisa waktu suap disimpan SaveLoadManager ke save JSON.
    /// Visual prosedural primitif (tanpa aset eksternal).
    /// </summary>
    public class PoliceCheckpointSystem : MonoBehaviour
    {
        public static PoliceCheckpointSystem Instance { get; private set; }

        public const int MinStars = 2;
        public const float InspectionRadius = 5.5f;
        public const float InspectionSeconds = 2.2f;
        public const float BribedWaveSeconds = 0.8f;
        public const float AmbushHoldSeconds = 3.5f;
        public const float RelocateSeconds = 75f;
        // Tahap 50: harga suap pos dari GameBalanceConfig.json
        // (bawaan sama persis: $600 + $300/bintang, 120 detik).
        public static float BribeDurationSeconds =>
            GameBalanceConfig.Current.bribe
                .checkpointDurationSeconds;
        public static int BribeBaseCost =>
            GameBalanceConfig.Current.bribe.checkpointBaseCost;
        public static int BribeCostPerStar =>
            GameBalanceConfig.Current.bribe.checkpointPerStar;
        public const int AmbushFine = 400;
        public const float InspectionCooldownSeconds = 15f;
        /// <summary>Margin gagal (roll-rating) pemicu penyergapan.</summary>
        public const float AmbushMargin = 30f;

        class Checkpoint
        {
            public GameObject root;
            public Vector3 position;
            public float age;
            public Renderer lightRed;
            public Renderer lightBlue;
            public TextMesh resultLabel;
            public float resultTimer;
            public Transform officerA;
            public Transform officerB;
        }

        class Inspection
        {
            public Checkpoint checkpoint;
            public float timer;
            public bool resolved;   // sudah diputus, tinggal tahan ekstra
        }

        public struct InspectionResult
        {
            public bool passed;
            public bool ambushed;
            public bool bribed;
            public int rating;
            public float roll;
            public int seized;
            public GoodsKind kind;
            public float heatAdded;
            public int fine;
        }

        readonly List<Checkpoint> _checkpoints = new List<Checkpoint>();
        readonly Dictionary<CourierVehicle, Inspection> _active =
            new Dictionary<CourierVehicle, Inspection>();
        readonly Dictionary<CourierVehicle, float> _cooldownUntil =
            new Dictionary<CourierVehicle, float>();

        bool _initialized;
        bool _subscribed;
        float _time;
        float _syncTimer;
        int _spawnSerial;
        float? _nextRollOverride;

        public int CheckpointCount => _checkpoints.Count;
        /// <summary>
        /// Radius deteksi/pemeriksaan yang berlaku. Tahap 33:
        /// badai pasir menyusutkannya -45% (5,5 -> ±3,0 unit)
        /// sehingga kurir lebih mudah menyelinap melewati pos.
        /// </summary>
        public float EffectiveInspectionRadius => InspectionRadius *
            DayNightCycleManager.CurrentPoliceDetectionMultiplier;
        public float BribeSecondsLeft { get; private set; }
        /// <summary>
        /// Petugas sedang meloloskan kurir. Tahap 32: selama
        /// Corruption Scandal efek suap dibekukan (timer tetap
        /// berjalan) sampai skandal berakhir.
        /// </summary>
        public bool OfficersBribed => BribeSecondsLeft > 0f &&
            !DynamicWorldEventManager.CurrentBribesDisabled;
        public int InspectionsTotal { get; private set; }
        public int InspectionsPassed { get; private set; }
        public int InspectionsFailed { get; private set; }
        public int AmbushCount { get; private set; }
        public int CargoSeizedUnits { get; private set; }
        public int CashSeized { get; private set; }
        public int BribesPaid { get; private set; }
        public int TotalBribePaid { get; private set; }
        public string LastEventText { get; private set; } =
            "Belum ada pemeriksaan di pos jalan raya.";
        /// <summary>Posisi semua pos aktif (UI/minimap/log).</summary>
        public List<Vector3> CheckpointPositions
        {
            get
            {
                var list = new List<Vector3>();
                foreach (var c in _checkpoints) list.Add(c.position);
                return list;
            }
        }
        public Vector3 FirstCheckpointPosition =>
            _checkpoints.Count > 0 ? _checkpoints[0].position
                                   : Vector3.zero;

        public event Action OnChanged;
        public event Action<InspectionResult> OnInspection;

        /// <summary>Biaya suap petugas dasar: naik ikut bintang teror.</summary>
        public int BaseBribeCost
        {
            get
            {
                var eco = EconomyAndHeatManager.Instance;
                int stars = eco != null ? eco.TerrorStars : 0;
                return BribeBaseCost + BribeCostPerStar *
                       Mathf.Max(0, stars - 1);
            }
        }

        /// <summary>
        /// Biaya suap petugas yang dibayar. Tahap 34: skill
        /// Negotiator letnan bertugas/Capo memotongnya sampai -35%.
        /// </summary>
        public int BribeCost =>
            LieutenantSystem.Instance != null
                ? LieutenantSystem.Instance.ApplyBribeDiscount(BaseBribeCost)
                : BaseBribeCost;

        /// <summary>Jumlah pos yang wajib ada untuk level bintang.</summary>
        public static int DesiredCount(int stars) =>
            stars < MinStars ? 0 : Mathf.Min(4, stars - 1);

        void Awake() => Init();

        /// <summary>Inisialisasi singleton (juga dipanggil perekam).</summary>
        public void Init()
        {
            if (_initialized) { Subscribe(); SyncToStars(); return; }
            _initialized = true;
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                return;
            }
            Instance = this;
            Subscribe();
            SyncToStars();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return;
            eco.OnTerrorStarsChanged += HandleStarsChanged;
            _subscribed = true;
        }

        void OnDestroy()
        {
            if (_subscribed && EconomyAndHeatManager.Instance != null)
                EconomyAndHeatManager.Instance.OnTerrorStarsChanged -=
                    HandleStarsChanged;
            if (Instance == this) Instance = null;
        }

        void HandleStarsChanged(int oldStars, int newStars)
        {
            SyncToStars();
            Debug.Log("TAHAP21_POS bintang=" + newStars +
                      " posAktif=" + CheckpointCount);
            OnChanged?.Invoke();
        }

        /// <summary>
        /// Samakan pos di dunia dengan bintang teror sekarang
        /// (dirikan pos baru / tarik pos berlebih). Idempoten.
        /// </summary>
        public void SyncToStars()
        {
            var eco = EconomyAndHeatManager.Instance;
            int stars = eco != null ? eco.TerrorStars : 0;
            int desired = DesiredCount(stars);
            // Tahap 28: wali kota sekutu menurunkan spawn pos
            // pemeriksaan (1 per sekutu, maks 2).
            var mayors = RegionalMayorSystem.Instance;
            if (mayors != null)
                desired = Mathf.Max(
                    0, desired - mayors.CheckpointReduction);
            while (_checkpoints.Count < desired) SpawnCheckpoint();
            while (_checkpoints.Count > desired)
            {
                var last = _checkpoints[_checkpoints.Count - 1];
                _checkpoints.RemoveAt(_checkpoints.Count - 1);
                DestroyObj(last.root);
            }
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>
        /// Timer suap, relokasi pos sementara, lampu sirene.
        /// Di game dipanggil Update; perekam memanggil manual.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            Subscribe();
            _time += deltaTime;
            if (BribeSecondsLeft > 0f)
            {
                BribeSecondsLeft = Mathf.Max(
                    0f, BribeSecondsLeft - deltaTime);
                if (BribeSecondsLeft <= 0f)
                {
                    LastEventText =
                        "Suap petugas habis — pos memeriksa lagi!";
                    Debug.Log("TAHAP21_SUAP_HABIS");
                    OnChanged?.Invoke();
                }
            }
            // Jalan bisa dibangun/dihapus setelah pos berdiri:
            // sesekali pastikan pos tetap di jalan raya.
            _syncTimer += deltaTime;
            if (_syncTimer >= 5f)
            {
                _syncTimer = 0f;
                SyncToStars();
                if (RoadNetwork.TileCount > 0)
                    foreach (var c in _checkpoints)
                        if (RoadNetwork.KindAt(c.position) ==
                                RoadNetwork.RoadKind.None &&
                            !IsBusy(c))
                            Relocate(c);
            }
            bool sirenPhase = Mathf.Repeat(_time * 2.2f, 1f) < 0.5f;
            foreach (var c in _checkpoints)
            {
                c.age += deltaTime;
                if (c.age >= RelocateSeconds && !IsBusy(c))
                    Relocate(c);
                if (c.lightRed != null)
                    c.lightRed.sharedMaterial = MatEmissive(sirenPhase
                        ? new Color(1f, 0.12f, 0.10f)
                        : new Color(0.35f, 0.05f, 0.05f));
                if (c.lightBlue != null)
                    c.lightBlue.sharedMaterial = MatEmissive(sirenPhase
                        ? new Color(0.05f, 0.08f, 0.35f)
                        : new Color(0.15f, 0.35f, 1f));
                // Petugas bergoyang ringan (hidup, tidak kaku).
                float bob = Mathf.Abs(Mathf.Sin(_time * 2.4f)) * 0.06f;
                if (c.officerA != null)
                    c.officerA.localPosition =
                        new Vector3(-2.3f, bob, 1.7f);
                if (c.officerB != null)
                    c.officerB.localPosition =
                        new Vector3(2.3f, 0.06f - bob, 1.7f);
                if (c.resultTimer > 0f)
                {
                    c.resultTimer -= deltaTime;
                    if (c.resultTimer <= 0f && c.resultLabel != null)
                        c.resultLabel.gameObject.SetActive(false);
                }
            }
        }

        bool IsBusy(Checkpoint c)
        {
            foreach (var pair in _active)
                if (pair.Value.checkpoint == c) return true;
            return false;
        }

        // ---------------------------------------------------------- suap
        /// <summary>
        /// Suap petugas pos: bayar CleanCash, semua pos meloloskan
        /// kurir selama BribeDurationSeconds. Bisa diperpanjang.
        /// </summary>
        public bool TryBribeOfficers()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return false;
            // Tahap 32: Corruption Scandal menonaktifkan suap.
            if (DynamicWorldEventManager.CurrentBribesDisabled)
            {
                LastEventText = "Suap petugas DITOLAK: skandal " +
                                "korupsi, petugas tidak berani " +
                                "menerima suap!";
                OnChanged?.Invoke();
                return false;
            }
            int cost = BribeCost;
            if (!eco.TrySpendCleanCash(cost, LedgerCategory.Bribes))
            {
                LastEventText = "Suap petugas gagal: CleanCash kurang" +
                                " ($" + cost.ToString("N0") + ").";
                OnChanged?.Invoke();
                return false;
            }
            BribeSecondsLeft = BribeDurationSeconds;
            BribesPaid++;
            TotalBribePaid += cost;
            // Tahap 34: Negotiator aktif dapat XP dari suap berhasil.
            var negotiator = LieutenantSystem.Instance;
            if (negotiator != null)
            {
                int who = negotiator.BestActiveSkillLieutenant(
                    LieutenantSkillBranch.Negotiator);
                if (who >= 0)
                    negotiator.GrantExperience(who, 15f, "suap petugas pos");
            }
            LastEventText = "Petugas pos disuap $" +
                            cost.ToString("N0") + " — kurir diloloskan " +
                            (int)BribeDurationSeconds + " detik!";
            Debug.Log("TAHAP21_SUAP_OK biaya=" + cost +
                      " durasi=" + BribeDurationSeconds +
                      " cleanSisa=" + eco.CleanCash);
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Paksa guliran pemeriksaan berikutnya (0-100). Hanya
        /// perekam preview/pengujian; game normal tidak memakai.
        /// </summary>
        public void ForceNextRoll(float roll) =>
            _nextRollOverride = Mathf.Clamp(roll, 0f, 100f);

        /// <summary>Rating penyamaran efektif muatan kurir (0-98).</summary>
        public int EffectiveRating(CourierVehicle courier)
        {
            int rating;
            switch (courier.CargoKind)
            {
                case GoodsKind.ConcealedGoods:
                case GoodsKind.ProcessedGoods:
                    rating = courier.CargoRating > 0
                        ? courier.CargoRating
                        : ConcealmentSystem.UnpackedRating;
                    break;
                case GoodsKind.RawCrops:
                    rating = 55; // panen mentah tampak seperti hasil tani
                    break;
                case GoodsKind.CashBags:
                    rating = courier.isArmoredCashVan ? 62 : 40;
                    break;
                default:
                    rating = 100;
                    break;
            }
            var research = ResearchTreeManager.Instance;
            if (research != null)
                rating += research.CheckpointRatingBonus;
            // Tahap 34: skill Smuggler menyembunyikan muatan
            // (rating +15 per tier, maks +45 sebelum clamp 98).
            var smuggler = LieutenantSystem.Instance;
            if (smuggler != null)
                rating += smuggler.SmugglerCheckpointRatingBonus;
            var eco = EconomyAndHeatManager.Instance;
            int stars = eco != null ? eco.TerrorStars : 0;
            rating -= Mathf.Max(0, stars - MinStars) * 4;
            rating = Mathf.Clamp(rating, 5, 98);
            // Tahap 32: Border Crackdown = peluang gagal 2x lipat.
            return DynamicWorldEventManager
                .ApplyInspectionEvent(rating);
        }

        // ---------------------------------------------------- pemeriksaan
        /// <summary>
        /// Dipanggil CourierVehicle.FollowPath tiap frame gerak.
        /// Return true = kurir wajib berhenti (sedang diperiksa /
        /// ditahan penyergapan). Pemeriksaan diputus saat timer
        /// habis: lolos, sita sebagian, atau penyergapan.
        /// </summary>
        public bool TryHoldCourier(CourierVehicle courier, float dt)
        {
            if (courier == null || _checkpoints.Count == 0)
                return false;
            if (_active.TryGetValue(courier, out var insp))
            {
                insp.timer -= dt;
                if (insp.timer > 0f) return true;
                if (!insp.resolved)
                {
                    insp.resolved = true;
                    var result = ResolveInspection(courier,
                                                   insp.checkpoint);
                    if (result.ambushed)
                    {
                        insp.timer = AmbushHoldSeconds;
                        return true;
                    }
                }
                _active.Remove(courier);
                _cooldownUntil[courier] =
                    _time + InspectionCooldownSeconds;
                return false;
            }
            // Mulai pemeriksaan: hanya kurir bermuatan yang lewat pos
            // dan belum baru saja diperiksa.
            if (courier.CargoAmount <= 0 ||
                courier.CurrentState != CourierVehicle.State.ToDropoff)
                return false;
            if (_cooldownUntil.TryGetValue(courier, out float until) &&
                _time < until)
                return false;
            Vector3 pos = courier.transform.position;
            foreach (var c in _checkpoints)
            {
                Vector3 d = c.position - pos;
                d.y = 0f;
                if (d.magnitude > EffectiveInspectionRadius) continue;
                _active[courier] = new Inspection
                {
                    checkpoint = c,
                    timer = OfficersBribed ? BribedWaveSeconds
                                           : InspectionSeconds,
                };
                courier.SetStatusText(OfficersBribed
                    ? "diloloskan petugas pos (sudah disuap)"
                    : "DIPERIKSA di pos jalan raya...");
                Debug.Log("TAHAP21_PERIKSA_MULAI muatan=" +
                          courier.CargoAmount + " " + courier.CargoKind +
                          " rating=" + EffectiveRating(courier) +
                          " disuap=" + OfficersBribed);
                OnChanged?.Invoke();
                return true;
            }
            return false;
        }

        InspectionResult ResolveInspection(CourierVehicle courier,
                                           Checkpoint checkpoint)
        {
            int amount = courier.CargoAmount;
            GoodsKind kind = courier.CargoKind;
            int rating = EffectiveRating(courier);
            bool bribed = OfficersBribed;
            float roll = _nextRollOverride ??
                         UnityEngine.Random.Range(0f, 100f);
            _nextRollOverride = null;
            bool passed = bribed || amount <= 0 || roll < rating;
            // Tahap 34: Smuggler tier 3 mencegah penyergapan total;
            // tier 2/3 juga mengurangi jumlah yang disita.
            var lt = LieutenantSystem.Instance;
            bool ambushed = !passed && roll - rating >= AmbushMargin &&
                !(lt != null && lt.SmugglerPreventsAmbush);
            int seized = 0;
            if (!passed && amount > 0)
            {
                seized = ambushed
                    ? amount
                    : Mathf.Clamp(Mathf.CeilToInt(
                          amount * (0.35f + (roll - rating) / 100f)),
                          1, amount);
                if (lt != null && lt.SmugglerSeizureMultiplier < 1f)
                    seized = Mathf.Clamp(Mathf.CeilToInt(
                        seized * lt.SmugglerSeizureMultiplier),
                        1, amount);
            }
            int actuallySeized = seized > 0
                ? courier.ConfiscateCargo(seized) : 0;

            float heat = passed ? (bribed ? 0f : 0.3f)
                         : ambushed ? 10f
                         : 4f + Mathf.Min(4f, actuallySeized * 0.5f);
            int fine = 0;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
            {
                if (heat > 0f) eco.AddHeat(heat);
                if (ambushed)
                {
                    fine = Mathf.Min(AmbushFine, eco.CleanCash);
                    if (fine > 0) eco.AddCleanCash(-fine);
                }
            }

            InspectionsTotal++;
            if (passed) InspectionsPassed++;
            else
            {
                InspectionsFailed++;
                if (ambushed) AmbushCount++;
                if (kind == GoodsKind.CashBags)
                    CashSeized += actuallySeized;
                else CargoSeizedUnits += actuallySeized;
            }
            // Tahap 34: Smuggler aktif belajar dari tiap pemeriksaan.
            if (lt != null && amount > 0)
            {
                int who = lt.BestActiveSkillLieutenant(
                    LieutenantSkillBranch.Smuggler);
                if (who >= 0)
                    lt.GrantExperience(who, passed ? 15f : 5f,
                        passed ? "lolos pos pemeriksaan"
                               : "gagal pos pemeriksaan");
            }
            string kindName = kind == GoodsKind.CashBags
                ? "tas uang $" + actuallySeized.ToString("N0")
                : actuallySeized + " unit " + kind;
            LastEventText = bribed
                ? "Petugas disuap meloloskan kurir (" + amount + " " +
                  kind + ") tanpa pemeriksaan."
                : passed
                ? "LOLOS pos pemeriksaan: " + amount + " " + kind +
                  " (rating " + rating + "%)."
                : ambushed
                ? "PENYERGAPAN di pos! Seluruh " + kindName +
                  " disita + denda $" + fine.ToString("N0") +
                  ", Heat +" + heat.ToString("F0") + "!"
                : "DISITA di pos pemeriksaan: " + kindName +
                  " (rating " + rating + "%), Heat +" +
                  heat.ToString("F0") + ".";
            courier.SetStatusText(bribed
                ? "lolos pos (petugas disuap)"
                : passed ? "lolos pos pemeriksaan"
                : ambushed ? "PENYERGAPAN! muatan disita semua"
                : "muatan disita sebagian di pos");
            ShowResult(checkpoint, bribed ? "DILOLOSKAN (SUAP)"
                       : passed ? "LOLOS"
                       : ambushed ? "PENYERGAPAN!" : "DISITA!",
                       passed ? new Color(0.45f, 1f, 0.5f)
                              : new Color(1f, 0.4f, 0.3f));
            Debug.Log("TAHAP21_PERIKSA lolos=" + passed +
                      " sergap=" + ambushed + " disuap=" + bribed +
                      " rating=" + rating +
                      " roll=" + roll.ToString("F1") +
                      " muatan=" + amount + " " + kind +
                      " disita=" + actuallySeized +
                      " denda=" + fine +
                      " heat=+" + heat.ToString("F1") +
                      " total=" + InspectionsTotal +
                      " lolosTotal=" + InspectionsPassed +
                      " gagalTotal=" + InspectionsFailed);
            var result = new InspectionResult
            {
                passed = passed,
                ambushed = ambushed,
                bribed = bribed,
                rating = rating,
                roll = roll,
                seized = actuallySeized,
                kind = kind,
                heatAdded = heat,
                fine = fine,
            };
            OnInspection?.Invoke(result);
            OnChanged?.Invoke();
            return result;
        }

        void ShowResult(Checkpoint c, string text, Color color)
        {
            if (c.resultLabel == null) return;
            c.resultLabel.text = text;
            c.resultLabel.color = color;
            c.resultLabel.gameObject.SetActive(true);
            c.resultTimer = 4f;
        }

        // ------------------------------------------------------ save/load
        /// <summary>Reset statistik + suap (game baru).</summary>
        public void ResetCheckpoints()
        {
            InspectionsTotal = InspectionsPassed = InspectionsFailed = 0;
            AmbushCount = CargoSeizedUnits = CashSeized = 0;
            BribesPaid = TotalBribePaid = 0;
            BribeSecondsLeft = 0f;
            LastEventText = "Belum ada pemeriksaan di pos jalan raya.";
            _active.Clear();
            _cooldownUntil.Clear();
            SyncToStars();
            OnChanged?.Invoke();
        }

        /// <summary>Pulihkan statistik + sisa suap dari save JSON.</summary>
        public void RestoreState(int total, int passed, int failed,
                                 int ambushes, int seizedUnits,
                                 int cashSeized, int bribesPaid,
                                 int totalBribePaid,
                                 float bribeSecondsLeft)
        {
            InspectionsTotal = Mathf.Max(0, total);
            InspectionsPassed = Mathf.Max(0, passed);
            InspectionsFailed = Mathf.Max(0, failed);
            AmbushCount = Mathf.Max(0, ambushes);
            CargoSeizedUnits = Mathf.Max(0, seizedUnits);
            CashSeized = Mathf.Max(0, cashSeized);
            BribesPaid = Mathf.Max(0, bribesPaid);
            TotalBribePaid = Mathf.Max(0, totalBribePaid);
            BribeSecondsLeft = Mathf.Clamp(bribeSecondsLeft, 0f,
                                           BribeDurationSeconds);
            SyncToStars();
            OnChanged?.Invoke();
        }

        /// <summary>
        /// Pindahkan pos pertama ke titik jalan tertentu. Hanya
        /// perekam preview agar pos terlihat jelas di kamera;
        /// relokasi normal berjalan otomatis tiap 75 detik.
        /// </summary>
        public void ForceFirstCheckpointAt(Vector3 pos)
        {
            if (_checkpoints.Count == 0) return;
            PlaceCheckpoint(_checkpoints[0], pos);
        }

        // ---------------------------------------------------------- spawn
        void SpawnCheckpoint()
        {
            _spawnSerial++;
            var root = new GameObject("PosPemeriksaan" + _spawnSerial);
            root.transform.SetParent(transform, false);
            var c = new Checkpoint { root = root };
            BuildCheckpointVisual(c);
            _checkpoints.Add(c);
            PlaceCheckpoint(c, PickHighwayPoint(c));
            Debug.Log("TAHAP21_POS_DIRIKAN pos=" + c.position +
                      " total=" + _checkpoints.Count);
        }

        void Relocate(Checkpoint c)
        {
            PlaceCheckpoint(c, PickHighwayPoint(c));
            c.age = 0f;
            Debug.Log("TAHAP21_POS_PINDAH pos=" + c.position);
            OnChanged?.Invoke();
        }

        void PlaceCheckpoint(Checkpoint c, Vector3 pos)
        {
            pos.y = 0f;
            c.position = pos;
            c.root.transform.position = pos;
            c.root.transform.rotation =
                Quaternion.Euler(0f, RoadYawAt(pos), 0f);
        }

        /// <summary>
        /// Titik jalan raya utama: utamakan tile aspal berjarak
        /// wajar dari wilayah pemain (dekat rute ekspor), tersebar
        /// antar-pos, pilihan bergeser tiap relokasi (sementara).
        /// </summary>
        Vector3 PickHighwayPoint(Checkpoint self)
        {
            Vector3 anchor = AnchorPosition();
            Vector3 best = anchor + new Vector3(18f, 0f, 0f);
            float bestScore = float.MinValue;
            foreach (var pair in RoadNetwork.AllTiles)
            {
                Vector3 p = new Vector3(pair.Key.x * 2f, 0f,
                                        pair.Key.y * 2f);
                float distAnchor = Vector3.Distance(p, anchor);
                if (distAnchor < 10f || distAnchor > 110f) continue;
                bool spaced = true;
                foreach (var other in _checkpoints)
                {
                    if (other == self) continue;
                    if (Vector3.Distance(p, other.position) < 26f)
                    { spaced = false; break; }
                }
                if (!spaced) continue;
                // Skor: aspal >> tanah, dekat wilayah pemain lebih
                // baik, hash serial membuat pos berpindah-pindah.
                int hash = Mathf.Abs((pair.Key.x * 73856093) ^
                                     (pair.Key.y * 19349663) ^
                                     (_spawnSerial * 83492791) ^
                                     (int)(_time * 0.37f));
                float score = (pair.Value ==
                        RoadNetwork.RoadKind.Asphalt ? 1000f : 0f)
                    - distAnchor * 2f + (hash % 100);
                if (score > bestScore)
                {
                    bestScore = score;
                    best = p;
                }
            }
            return best;
        }

        /// <summary>Yaw jalan di titik ini (0=utara, 90=timur).</summary>
        static float RoadYawAt(Vector3 pos)
        {
            Vector2Int cell = RoadNetwork.CellOf(pos);
            bool ew = RoadNetwork.Has(cell + Vector2Int.right) ||
                      RoadNetwork.Has(cell + Vector2Int.left);
            bool ns = RoadNetwork.Has(cell + new Vector2Int(0, 1)) ||
                      RoadNetwork.Has(cell + new Vector2Int(0, -1));
            // Lokal root: Z = arah jalan, X = melintang jalan.
            if (ew && !ns) return 90f;
            return 0f;
        }

        Vector3 AnchorPosition()
        {
            var eco = EconomyAndHeatManager.Instance;
            Vector3 sum = Vector3.zero;
            int n = 0;
            if (eco != null)
                foreach (BuildingBase b in eco.Buildings)
                    if (b != null && b.IsPlaced)
                    {
                        sum += b.transform.position;
                        n++;
                    }
            if (n == 0) return new Vector3(-102f, 0f, 4f);
            Vector3 c = sum / n;
            c.y = 0f;
            return c;
        }

        // ---------------------------------------------------------- visual
        void BuildCheckpointVisual(Checkpoint c)
        {
            Transform t = c.root.transform;
            var white = new Color(0.92f, 0.92f, 0.92f);
            var red = new Color(0.85f, 0.15f, 0.12f);
            var dark = new Color(0.16f, 0.18f, 0.24f);
            // Barikade bergaris dua sisi, celah tengah untuk kurir.
            foreach (float side in new[] { -1f, 1f })
            {
                for (int i = 0; i < 2; i++)
                    Prim(PrimitiveType.Cube, t,
                         Mat(i % 2 == 0 ? white : red),
                         new Vector3(side * (2.7f + i * 1.7f), 1.0f, 0f),
                         new Vector3(1.7f, 0.55f, 0.18f));
                Prim(PrimitiveType.Cube, t, Mat(dark),
                     new Vector3(side * 4.5f, 0.5f, 0f),
                     new Vector3(0.24f, 1.0f, 0.7f));
                Prim(PrimitiveType.Cube, t, Mat(dark),
                     new Vector3(side * 1.9f, 0.5f, 0f),
                     new Vector3(0.24f, 1.0f, 0.7f));
            }
            // Lampu peringatan berkedip di tiang celah.
            var lampR = Prim(PrimitiveType.Sphere, t,
                MatEmissive(new Color(1f, 0.12f, 0.10f)),
                new Vector3(-1.9f, 1.65f, 0f), Vector3.one * 0.42f);
            var lampB = Prim(PrimitiveType.Sphere, t,
                MatEmissive(new Color(0.15f, 0.35f, 1f)),
                new Vector3(1.9f, 1.65f, 0f), Vector3.one * 0.42f);
            c.lightRed = lampR.GetComponent<Renderer>();
            c.lightBlue = lampB.GetComponent<Renderer>();
            // Kerucut oranye mengarahkan kurir ke celah.
            foreach (float z in new[] { -3.2f, 3.2f })
            foreach (float x in new[] { -3.6f, -1.8f, 1.8f, 3.6f })
            {
                Prim(PrimitiveType.Cylinder, t,
                     Mat(new Color(0.95f, 0.45f, 0.10f)),
                     new Vector3(x, 0.42f, z),
                     new Vector3(0.55f, 0.42f, 0.55f));
                Prim(PrimitiveType.Cylinder, t, Mat(white),
                     new Vector3(x, 0.52f, z),
                     new Vector3(0.42f, 0.15f, 0.42f));
            }
            // Rambu STOP di sisi celah.
            Prim(PrimitiveType.Cylinder, t, Mat(dark),
                 new Vector3(2.6f, 1.1f, -1.6f),
                 new Vector3(0.12f, 1.1f, 0.12f));
            var sign = Prim(PrimitiveType.Cylinder, t, Mat(red),
                 new Vector3(2.6f, 2.45f, -1.6f),
                 new Vector3(1.15f, 0.08f, 1.15f));
            sign.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            MakeLabel(t, "STOP", white, new Vector3(2.6f, 2.45f, -1.72f),
                      0.55f);
            // Mobil patroli parkir miring di bahu jalan.
            BuildPatrolCar(t, new Vector3(5.6f, 0f, 3.6f), -28f);
            // Dua petugas berjaga di celah.
            c.officerA = BuildOfficer(t, new Vector3(-2.3f, 0f, 1.7f));
            c.officerB = BuildOfficer(t, new Vector3(2.3f, 0f, 1.7f));
            MakeLabel(t, "POS PEMERIKSAAN", new Color(1f, 0.75f, 0.35f),
                      new Vector3(0f, 3.6f, 0f), 0.85f);
            c.resultLabel = MakeLabel(t, "", Color.white,
                                      new Vector3(0f, 4.7f, 0f), 0.95f);
            c.resultLabel.gameObject.SetActive(false);
        }

        void BuildPatrolCar(Transform parent, Vector3 localPos,
                            float yaw)
        {
            var car = new GameObject("MobilPatroliPos");
            car.transform.SetParent(parent, false);
            car.transform.localPosition = localPos;
            car.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            Transform t = car.transform;
            Prim(PrimitiveType.Cube, t, Mat(new Color(0.92f, 0.93f, 0.95f)),
                 new Vector3(0f, 0.85f, 0f), new Vector3(2.0f, 1.1f, 4.4f));
            Prim(PrimitiveType.Cube, t, Mat(new Color(0.10f, 0.16f, 0.24f)),
                 new Vector3(0f, 1.72f, -0.1f),
                 new Vector3(1.72f, 0.65f, 2.0f));
            foreach (float sx in new[] { -1f, 1f })
                Prim(PrimitiveType.Cube, t,
                     Mat(new Color(0.10f, 0.25f, 0.75f)),
                     new Vector3(sx * 1.02f, 1.05f, 0f),
                     new Vector3(0.06f, 0.34f, 4.0f));
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                var wheel = Prim(PrimitiveType.Cylinder, t,
                    Mat(new Color(0.05f, 0.05f, 0.06f)),
                    new Vector3(sx * 1.0f, 0.42f, sz * 1.5f),
                    new Vector3(0.84f, 0.22f, 0.84f));
                wheel.transform.localRotation =
                    Quaternion.Euler(0f, 0f, 90f);
            }
            Prim(PrimitiveType.Cube, t,
                 MatEmissive(new Color(1f, 0.12f, 0.10f)),
                 new Vector3(-0.48f, 2.18f, -0.1f),
                 new Vector3(0.84f, 0.26f, 0.55f));
            Prim(PrimitiveType.Cube, t,
                 MatEmissive(new Color(0.15f, 0.35f, 1f)),
                 new Vector3(0.48f, 2.18f, -0.1f),
                 new Vector3(0.84f, 0.26f, 0.55f));
            MakeLabel(t, "POLISI", Color.white,
                      new Vector3(0f, 3.1f, 0f), 0.7f);
        }

        Transform BuildOfficer(Transform parent, Vector3 localPos)
        {
            var officer = new GameObject("PetugasPos");
            officer.transform.SetParent(parent, false);
            officer.transform.localPosition = localPos;
            Transform t = officer.transform;
            var uniform = new Color(0.10f, 0.14f, 0.32f);
            // Kaki, badan, rompi reflektif, kepala, topi.
            foreach (float sx in new[] { -1f, 1f })
                Prim(PrimitiveType.Cube, t, Mat(uniform),
                     new Vector3(sx * 0.16f, 0.4f, 0f),
                     new Vector3(0.24f, 0.8f, 0.28f));
            Prim(PrimitiveType.Capsule, t, Mat(uniform),
                 new Vector3(0f, 1.25f, 0f), new Vector3(0.62f, 0.55f, 0.45f));
            Prim(PrimitiveType.Cube, t,
                 MatEmissive(new Color(0.85f, 0.95f, 0.20f)),
                 new Vector3(0f, 1.32f, 0f), new Vector3(0.66f, 0.34f, 0.5f));
            Prim(PrimitiveType.Sphere, t,
                 Mat(new Color(0.85f, 0.62f, 0.45f)),
                 new Vector3(0f, 1.95f, 0f), Vector3.one * 0.52f);
            Prim(PrimitiveType.Cylinder, t, Mat(uniform),
                 new Vector3(0f, 2.22f, 0f), new Vector3(0.58f, 0.14f, 0.58f));
            // Lengan terangkat memberi isyarat berhenti.
            var arm = Prim(PrimitiveType.Cube, t, Mat(uniform),
                 new Vector3(0.48f, 1.62f, 0f),
                 new Vector3(0.2f, 0.85f, 0.2f));
            arm.transform.localRotation = Quaternion.Euler(0f, 0f, -38f);
            return t;
        }

        static TextMesh MakeLabel(Transform parent, string text,
                                  Color color, Vector3 localPos,
                                  float size)
        {
            var go = new GameObject("Label" + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = size * 0.16f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = color;
            go.transform.localRotation = Quaternion.Euler(38f, 45f, 0f);
            return tm;
        }

        // ---------------------------------------------------------- material
        static readonly Dictionary<string, Material> _matCache =
            new Dictionary<string, Material>();

        static Material Mat(Color color) => CachedMat(color, false);
        static Material MatEmissive(Color color) =>
            CachedMat(color, true);

        static Material CachedMat(Color color, bool emissive)
        {
            string key = color + "|" + emissive;
            if (_matCache.TryGetValue(key, out var m) && m != null)
                return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            if (emissive)
            {
                m.SetColor("_EmissionColor", color * 2.2f);
                m.EnableKeyword("_EMISSION");
            }
            _matCache[key] = m;
            return m;
        }

        static GameObject Prim(PrimitiveType type, Transform parent,
                               Material material, Vector3 localPos,
                               Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyObj(col);
            return go;
        }

        static void DestroyObj(UnityEngine.Object obj)
        {
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
