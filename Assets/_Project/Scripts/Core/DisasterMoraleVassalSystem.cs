using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>
    /// TAHAP 53: Bencana Alam, Moral Pekerja, Kereta Api
    /// &amp; Sistem Vassal. Sistem lama tidak diubah.
    /// - Kebakaran kepanasan pabrik &amp; kekeringan farm datang
    ///   berkala bergantian. Pos Pemadam dalam radius 70
    ///   memadamkan api cepat (kerusakan ~4%); tanpa pos,
    ///   bangunan terbakar lama, ditutup sementara, rusak
    ///   ~24% dan Heat naik. Menara Air dalam radius 70
    ///   mengairi farm saat kekeringan (produksi normal);
    ///   farm tanpa menara melambat ke 35%.
    /// - Moral pekerja 0..100: gaji harian (60 dtk = 1 hari)
    ///   dibayar otomatis dari CleanCash. Gaji tertunda
    ///   (saldo kurang) menjatuhkan moral tajam; moral di
    ///   bawah 35 memicu mogok (produksi berhenti, papan
    ///   mogok muncul) sampai gaji dibayar/bonus diberikan.
    ///   Moral tinggi mempercepat produksi 15%, rendah
    ///   memperlambat 15% (lewat ProductionBuilding).
    /// - Kontrak kereta barang di Stasiun Kereta: muat 10
    ///   ProcessedGoods, kereta visual berangkat, dibayar
    ///   uang kotor $4.500 saat tiba.
    /// - Geng vassal wilayah jauh: rekrut geng di region
    ///   selain wilayah awal, mereka membayar upeti mingguan
    ///   (7 hari game) uang kotor yang ditagih pemain.
    /// Keadaan ikut save JSON Tahap 14.
    /// </summary>
    public class DisasterMoraleVassalSystem : MonoBehaviour
    {
        public static DisasterMoraleVassalSystem Instance
        { get; private set; }

        public const float FireRadius = 70f;
        public const float WaterRadius = 70f;
        public const float DisasterInterval = 180f;
        public const float DroughtDuration = 40f;
        public const float WageInterval = 60f;   // 1 hari game
        public const int WorkersPerBuilding = 8;
        public const int WagePerWorker = 7;
        public const int BonusCost = 600;
        public const float StrikeMoraleThreshold = 35f;
        public const int TrainUnits = 10;
        public const int TrainPayoutPerUnit = 450;
        public const float TrainTravelSeconds = 6f;
        public const int MaxVassals = 4;
        public const float TributeInterval = 420f; // 7 hari game

        public event Action OnChanged;
        public string LastMessage { get; private set; } = "";
        public float MessageTimer { get; private set; }

        // Bencana.
        public int FiresSeen { get; private set; }
        public int FiresContained { get; private set; }
        public int DroughtsSeen { get; private set; }
        public float TotalFireDamage { get; private set; }
        public bool FireActive => _fireTarget != null;
        public string FireTargetName =>
            _fireTarget != null ? _fireTarget.buildingName : "";
        public bool FireContained { get; private set; }
        public bool DroughtActive => _droughtLeft > 0f;
        public float DroughtSecondsLeft => Mathf.Max(0f, _droughtLeft);
        BuildingBase _fireTarget;
        float _fireLeft;
        float _fireDamageTotal;
        GameObject _fireVisual;
        float _droughtLeft;
        GameObject _droughtVisual;
        float _nextDisaster = DisasterInterval;
        bool _nextIsFire = true;
        float _animTime;

        // Moral & gaji.
        public float Morale { get; private set; } = 70f;
        public int WagesDelayed { get; private set; }
        public int WageArrears { get; private set; }
        public int TotalWagesPaid { get; private set; }
        public int TotalBonusesPaid { get; private set; }
        public int StrikesSeen { get; private set; }
        public bool StrikeActive { get; private set; }
        public float WageSecondsLeft => Mathf.Max(0f, _wageTimer);
        float _wageTimer = WageInterval;
        readonly List<BuildingBase> _strikePaused =
            new List<BuildingBase>();
        GameObject _strikeVisual;

        // Kereta barang.
        public int TrainContracts { get; private set; }
        public int TrainUnitsShipped { get; private set; }
        public int TrainRevenue { get; private set; }
        public bool TrainActive => _train != null;
        public float TrainProgress { get; private set; }
        GameObject _train;
        Vector3 _trainFrom;
        float _trainTimer;

        // Vassal.
        readonly List<int> _vassalRegions = new List<int>();
        public IReadOnlyList<int> VassalRegions => _vassalRegions;
        public int VassalCount => _vassalRegions.Count;
        public int TotalTributeCollected { get; private set; }
        public int TributesCollected { get; private set; }
        public bool TributeDue { get; private set; }
        public float TributeSecondsLeft =>
            Mathf.Max(0f, _tributeTimer);
        float _tributeTimer = TributeInterval;

        bool _initialized;
        readonly Dictionary<string, Material> _mats =
            new Dictionary<string, Material>();

        // -------------------------------------------------- siklus
        void Awake() => Init();
        void Start() => Init();

        public void Init()
        {
            Instance = this;
            if (_initialized) return;
            _initialized = true;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Application.isPlaying && _initialized)
                Tick(Time.deltaTime);
        }

        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            _animTime += dt;
            if (MessageTimer > 0f) MessageTimer -= dt;

            // Jadwal bencana berkala bergantian api/kering.
            if (!FireActive && !DroughtActive)
            {
                _nextDisaster -= dt;
                if (_nextDisaster <= 0f)
                {
                    _nextDisaster = DisasterInterval;
                    if (_nextIsFire) StartRandomFire();
                    else StartDrought();
                    _nextIsFire = !_nextIsFire;
                }
            }
            TickFire(dt);
            if (_droughtLeft > 0f)
            {
                _droughtLeft -= dt;
                AnimateDrought();
                if (_droughtLeft <= 0f)
                {
                    Kill(_droughtVisual);
                    _droughtVisual = null;
                    SetMessage("Kekeringan berakhir, farm " +
                               "kembali normal.");
                    OnChanged?.Invoke();
                }
            }

            // Gaji harian otomatis; gagal bayar = tertunda.
            _wageTimer -= dt;
            if (_wageTimer <= 0f)
            {
                _wageTimer = WageInterval;
                ProcessWageDue();
            }

            // Kereta berjalan ke timur lalu membayar.
            if (_train != null)
            {
                _trainTimer += dt;
                TrainProgress = Mathf.Clamp01(
                    _trainTimer / TrainTravelSeconds);
                _train.transform.position = _trainFrom +
                    Vector3.right * (TrainProgress * 64f);
                if (TrainProgress >= 1f) ArriveTrain();
            }

            // Upeti vassal mingguan jatuh tempo.
            if (_vassalRegions.Count > 0 && !TributeDue)
            {
                _tributeTimer -= dt;
                if (_tributeTimer <= 0f)
                {
                    TributeDue = true;
                    SetMessage("Upeti vassal jatuh tempo: $" +
                               TributeAmount.ToString("N0") +
                               " siap ditagih.");
                    OnChanged?.Invoke();
                }
            }
        }

        static void Kill(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        void SetMessage(string message)
        {
            LastMessage = message;
            MessageTimer = 6f;
            Debug.Log("TAHAP53 " + message);
        }

        Material Mat(string key, Color color)
        {
            if (_mats.TryGetValue(key, out var m) && m != null)
                return m;
            m = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            _mats[key] = m;
            return m;
        }

        static GameObject Prim(Transform parent, string name,
                               PrimitiveType type, Vector3 pos,
                               Vector3 scale, Material mat,
                               Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            var col = go.GetComponent<Collider>();
            if (col != null) Kill(col);
            return go;
        }

        List<BuildingBase> PlayerBuildings()
        {
            var list = new List<BuildingBase>();
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return list;
            foreach (var b in eco.Buildings)
                if (b != null && b.IsPlaced) list.Add(b);
            return list;
        }

        // ------------------------------------------------ bencana
        public int FireStationCount =>
            PlayerBuildings().FindAll(
                b => b is FireStationBuilding).Count;
        public int WaterTowerCount =>
            PlayerBuildings().FindAll(
                b => b is WaterTowerBuilding).Count;
        public int FreightStationCount =>
            PlayerBuildings().FindAll(
                b => b is FreightStationBuilding).Count;

        public FireStationBuilding ProtectingFireStation(
            BuildingBase target)
        {
            if (target == null) return null;
            FireStationBuilding best = null;
            float bestDist = float.MaxValue;
            foreach (var b in PlayerBuildings())
            {
                if (!(b is FireStationBuilding fs) ||
                    !fs.IsOperational) continue;
                float d = Vector3.Distance(
                    fs.transform.position, target.transform.position);
                if (d <= fs.protectionRadius && d < bestDist)
                { best = fs; bestDist = d; }
            }
            return best;
        }

        public WaterTowerBuilding ProtectingWaterTower(
            BuildingBase target)
        {
            if (target == null) return null;
            WaterTowerBuilding best = null;
            float bestDist = float.MaxValue;
            foreach (var b in PlayerBuildings())
            {
                if (!(b is WaterTowerBuilding wt) ||
                    !wt.IsOperational) continue;
                float d = Vector3.Distance(
                    wt.transform.position, target.transform.position);
                if (d <= wt.protectionRadius && d < bestDist)
                { best = wt; bestDist = d; }
            }
            return best;
        }

        void StartRandomFire()
        {
            var candidates = PlayerBuildings().FindAll(b =>
                b.IsOperational &&
                (b is ProductionBuilding ||
                 b.heatGeneratedPerTick > 0f));
            if (candidates.Count == 0) return;
            StartFire(candidates[
                UnityEngine.Random.Range(0, candidates.Count)]);
        }

        /// <summary>Mulai kebakaran kepanasan di bangunan ini
        /// (jadwal berkala; perekam memanggil langsung).</summary>
        public bool StartFire(BuildingBase target)
        {
            if (target == null || FireActive) return false;
            _fireTarget = target;
            FiresSeen++;
            var station = ProtectingFireStation(target);
            FireContained = station != null;
            _fireLeft = FireContained ? 5f : 16f;
            _fireDamageTotal = FireContained ? 4f : 24f;
            if (!FireContained)
            {
                target.SetPaused(true); // ditutup selama terbakar
                var eco = EconomyAndHeatManager.Instance;
                if (eco != null) eco.AddHeat(8f);
                Morale = Mathf.Max(0f, Morale - 6f);
            }
            BuildFireVisual(station);
            SetMessage(FireContained
                ? "🔥 " + target.buildingName +
                  " kepanasan terbakar — Pos Pemadam memadamkan!"
                : "🔥 " + target.buildingName +
                  " terbakar hebat, tidak ada Pos Pemadam " +
                  "dalam radius " + FireRadius + "!");
            OnChanged?.Invoke();
            return true;
        }

        void TickFire(float dt)
        {
            if (_fireTarget == null) return;
            float damage = _fireDamageTotal * dt /
                           (FireContained ? 5f : 16f);
            _fireTarget.ApplyStructuralDamage(damage,
                "kebakaran Tahap 53");
            TotalFireDamage += damage;
            _fireLeft -= dt;
            AnimateFire();
            if (_fireLeft > 0f) return;
            var target = _fireTarget;
            bool contained = FireContained;
            _fireTarget = null;
            FireContained = false;
            Kill(_fireVisual);
            _fireVisual = null;
            if (contained)
            {
                FiresContained++;
                SetMessage("🚒 Api di " + target.buildingName +
                           " padam, kerusakan ringan saja.");
            }
            else
            {
                target.SetPaused(false);
                SetMessage("🔥 Api di " + target.buildingName +
                           " akhirnya padam, kerusakan berat.");
            }
            OnChanged?.Invoke();
        }

        void BuildFireVisual(FireStationBuilding station)
        {
            Kill(_fireVisual);
            _fireVisual = new GameObject(
                "VisualKebakaran_" + _fireTarget.buildingName);
            var root = _fireVisual.transform;
            root.position = _fireTarget.transform.position;
            var flame = Mat("Api53", new Color(1f, 0.45f, 0.08f));
            var flameCore = Mat("ApiInti53",
                new Color(1f, 0.80f, 0.20f));
            var smoke = Mat("Asap53", new Color(0.16f, 0.15f, 0.15f));
            for (int i = 0; i < 7; i++)
            {
                float a = i * 51f * Mathf.Deg2Rad;
                var pos = new Vector3(Mathf.Cos(a) * 3.4f,
                                      6.2f + (i % 3) * 1.1f,
                                      Mathf.Sin(a) * 2.8f);
                Prim(root, "Api", PrimitiveType.Sphere, pos,
                     new Vector3(2.5f, 4.4f, 2.5f),
                     i % 2 == 0 ? flame : flameCore);
            }
            for (int i = 0; i < 4; i++)
                Prim(root, "Asap", PrimitiveType.Sphere,
                     new Vector3(-1.5f + i * 1.1f, 9.2f + i * 0.8f,
                                 0.5f),
                     Vector3.one * (1.6f + i * 0.35f), smoke);
            // Semburan air dari pos pemadam ke api.
            if (station != null)
            {
                var water = Mat("AirPadam53",
                    new Color(0.30f, 0.75f, 1f));
                Vector3 from = station.transform.position +
                               Vector3.up * 4.5f;
                Vector3 to = _fireTarget.transform.position +
                             Vector3.up * 6f;
                for (int i = 0; i < 9; i++)
                {
                    float f = i / 8f;
                    Vector3 p = Vector3.Lerp(from, to, f) +
                        Vector3.up * Mathf.Sin(f * Mathf.PI) * 3f;
                    Prim(root, "SemburanAir", PrimitiveType.Sphere,
                         p - root.position, Vector3.one * 0.85f,
                         water);
                }
            }
        }

        void AnimateFire()
        {
            if (_fireVisual == null) return;
            float s = 1f + Mathf.Sin(_animTime * 11f) * 0.16f;
            _fireVisual.transform.localScale =
                new Vector3(s, 2f - s, s);
        }

        /// <summary>Mulai peristiwa kekeringan (jadwal berkala;
        /// perekam memanggil langsung).</summary>
        public bool StartDrought()
        {
            if (DroughtActive) return false;
            _droughtLeft = DroughtDuration;
            DroughtsSeen++;
            int unprotected = 0;
            foreach (var b in PlayerBuildings())
                if (b is ProductionBuilding p &&
                    p.inputKind == GoodsKind.None &&
                    ProtectingWaterTower(b) == null)
                    unprotected++;
            if (unprotected > 0)
                Morale = Mathf.Max(0f, Morale - 5f);
            BuildDroughtVisual();
            SetMessage(unprotected > 0
                ? "☀ Kekeringan! " + unprotected +
                  " farm tanpa Menara Air melambat drastis."
                : "☀ Kekeringan — semua farm diairi Menara Air.");
            OnChanged?.Invoke();
            return true;
        }

        void BuildDroughtVisual()
        {
            Kill(_droughtVisual);
            _droughtVisual = new GameObject("VisualKekeringan");
            var root = _droughtVisual.transform;
            var dry = Mat("TanahKering53",
                new Color(0.72f, 0.52f, 0.28f));
            var spray = Mat("SemprotAir53",
                new Color(0.35f, 0.80f, 1f));
            foreach (var b in PlayerBuildings())
            {
                if (!(b is ProductionBuilding p) ||
                    p.inputKind != GoodsKind.None) continue;
                // Lingkaran tanah kering retak di farm.
                Prim(root, "TanahKering", PrimitiveType.Cylinder,
                     b.transform.position + Vector3.up * 0.16f,
                     new Vector3(15f, 0.12f, 15f), dry);
                var tower = ProtectingWaterTower(b);
                if (tower == null) continue;
                // Busur semprotan irigasi menara -> farm.
                Vector3 from = tower.transform.position +
                               Vector3.up * 9f;
                Vector3 to = b.transform.position + Vector3.up * 1f;
                for (int i = 0; i < 10; i++)
                {
                    float f = i / 9f;
                    Vector3 pos = Vector3.Lerp(from, to, f) +
                        Vector3.up * Mathf.Sin(f * Mathf.PI) * 2.5f;
                    Prim(root, "Irigasi", PrimitiveType.Sphere,
                         pos, Vector3.one * 0.85f, spray);
                }
            }
        }

        void AnimateDrought()
        {
            if (_droughtVisual == null) return;
            float s = 1f + Mathf.Sin(_animTime * 3f) * 0.02f;
            _droughtVisual.transform.localScale =
                new Vector3(s, 1f, s);
        }

        /// <summary>Pengali kecepatan produksi Tahap 53:
        /// moral + kekeringan farm (dipakai ProductionBuilding).</summary>
        public float ProductionMultiplier(BuildingBase building)
        {
            float mult = Morale >= 80f ? 1.15f :
                         Morale >= 55f ? 1f :
                         Morale >= StrikeMoraleThreshold ? 0.85f
                                                         : 0.6f;
            if (DroughtActive &&
                building is ProductionBuilding p &&
                p.inputKind == GoodsKind.None &&
                ProtectingWaterTower(building) == null)
                mult *= 0.35f;
            return mult;
        }

        // ------------------------------------------------ moral/gaji
        public int WorkerCount =>
            PlayerBuildings().Count * WorkersPerBuilding;
        public int DailyWageBill => WorkerCount * WagePerWorker;

        /// <summary>Jatuh tempo gaji harian (timer; perekam
        /// memanggil langsung untuk demo tertunda).</summary>
        public void ProcessWageDue()
        {
            int bill = DailyWageBill;
            var eco = EconomyAndHeatManager.Instance;
            if (bill <= 0 || eco == null) return;
            if (eco.TrySpendCleanCash(bill,
                                      LedgerCategory.Salaries))
            {
                TotalWagesPaid += bill;
                Morale = Mathf.Min(100f, Morale + 4f);
                SetMessage("💵 Gaji " + WorkerCount +
                           " pekerja dibayar $" +
                           bill.ToString("N0") + ".");
            }
            else
            {
                WagesDelayed++;
                WageArrears += bill;
                Morale = Mathf.Max(0f, Morale - 38f);
                SetMessage("⚠ Gaji pekerja TERTUNDA $" +
                           bill.ToString("N0") +
                           " — moral anjlok ke " +
                           Mathf.RoundToInt(Morale) + "!");
                CheckStrike();
            }
            OnChanged?.Invoke();
        }

        /// <summary>Bayar gaji sekarang: tunggakan dulu, atau
        /// gaji hari ini di muka bila tidak ada tunggakan.</summary>
        public bool PayWagesNow()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return false;
            int amount = WageArrears > 0 ? WageArrears
                                         : DailyWageBill;
            if (amount <= 0) return false;
            if (!eco.TrySpendCleanCash(amount,
                                       LedgerCategory.Salaries))
            {
                SetMessage("Saldo bersih kurang untuk gaji $" +
                           amount.ToString("N0") + ".");
                OnChanged?.Invoke();
                return false;
            }
            bool hadArrears = WageArrears > 0;
            WageArrears = 0;
            TotalWagesPaid += amount;
            _wageTimer = WageInterval;
            Morale = Mathf.Min(100f,
                Morale + (hadArrears ? 30f : 8f));
            SetMessage("💵 Gaji dibayar $" +
                       amount.ToString("N0") + ", moral naik ke " +
                       Mathf.RoundToInt(Morale) + ".");
            CheckStrike();
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>Bonus pekerja $600: moral +12.</summary>
        public bool PayBonus()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null ||
                !eco.TrySpendCleanCash(BonusCost,
                                       LedgerCategory.Salaries))
            {
                SetMessage("Saldo bersih kurang untuk bonus $" +
                           BonusCost.ToString("N0") + ".");
                OnChanged?.Invoke();
                return false;
            }
            TotalBonusesPaid += BonusCost;
            Morale = Mathf.Min(100f, Morale + 12f);
            SetMessage("🎁 Bonus pekerja $" +
                       BonusCost.ToString("N0") +
                       " — moral " + Mathf.RoundToInt(Morale) + ".");
            CheckStrike();
            OnChanged?.Invoke();
            return true;
        }

        void CheckStrike()
        {
            if (!StrikeActive && Morale < StrikeMoraleThreshold)
            {
                StrikeActive = true;
                StrikesSeen++;
                _strikePaused.Clear();
                foreach (var b in PlayerBuildings())
                {
                    if (b is ProductionBuilding && !b.IsPaused)
                    {
                        b.SetPaused(true);
                        _strikePaused.Add(b);
                    }
                }
                BuildStrikeVisual();
                SetMessage("✊ MOGOK! Pekerja menghentikan " +
                           "produksi sampai gaji dibayar.");
            }
            else if (StrikeActive &&
                     Morale >= StrikeMoraleThreshold)
            {
                StrikeActive = false;
                foreach (var b in _strikePaused)
                    if (b != null) b.SetPaused(false);
                _strikePaused.Clear();
                Kill(_strikeVisual);
                _strikeVisual = null;
                SetMessage("✊ Mogok berakhir, produksi jalan lagi.");
            }
        }

        void BuildStrikeVisual()
        {
            Kill(_strikeVisual);
            _strikeVisual = new GameObject("VisualMogok");
            var root = _strikeVisual.transform;
            var board = Mat("PapanMogok53",
                new Color(0.92f, 0.88f, 0.78f));
            var red = Mat("MerahMogok53",
                new Color(0.78f, 0.16f, 0.12f));
            var skin = Mat("Pekerja53",
                new Color(0.85f, 0.62f, 0.45f));
            foreach (var b in _strikePaused)
            {
                Vector3 basePos = b.transform.position +
                    new Vector3(0f, 0f, -8.5f);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 p = basePos +
                        new Vector3(-3.6f + i * 2.4f, 0f, 0f);
                    Prim(root, "Pekerja", PrimitiveType.Capsule,
                         p + Vector3.up * 1.0f,
                         new Vector3(0.75f, 1.0f, 0.75f),
                         i % 2 == 0 ? red : skin);
                    Prim(root, "PapanMogok", PrimitiveType.Cube,
                         p + Vector3.up * 3.4f,
                         new Vector3(2.2f, 1.4f, 0.14f), board);
                    Prim(root, "TiangPapan", PrimitiveType.Cylinder,
                         p + Vector3.up * 1.9f,
                         new Vector3(0.12f, 1.0f, 0.12f), red);
                }
            }
        }

        // ------------------------------------------------ kereta
        public FreightStationBuilding FreightStation()
        {
            foreach (var b in PlayerBuildings())
                if (b is FreightStationBuilding fs &&
                    fs.IsOperational)
                    return fs;
            return null;
        }

        /// <summary>Kontrak kereta: muat 10 ProcessedGoods dari
        /// gudang/lab, kereta berangkat, bayar saat tiba.</summary>
        public bool SignTrainContract()
        {
            var station = FreightStation();
            if (station == null)
            {
                SetMessage("Bangun Stasiun Kereta dulu " +
                           "(toolbar KERETA).");
                OnChanged?.Invoke();
                return false;
            }
            if (_train != null)
            {
                SetMessage("Kereta sebelumnya masih berjalan.");
                OnChanged?.Invoke();
                return false;
            }
            int taken = 0;
            foreach (var b in PlayerBuildings())
            {
                if (taken >= TrainUnits) break;
                if (b is WarehouseBuilding w)
                    taken += w.Take(GoodsKind.ProcessedGoods,
                                    TrainUnits - taken);
            }
            if (taken < TrainUnits)
                foreach (var b in PlayerBuildings())
                {
                    if (taken >= TrainUnits) break;
                    if (b is ProductionBuilding p &&
                        p.outputKind == GoodsKind.ProcessedGoods)
                        taken += p.TakeGoods(TrainUnits - taken);
                }
            if (taken < TrainUnits)
            {
                // Kembalikan yang sempat terambil ke gudang.
                foreach (var b in PlayerBuildings())
                    if (b is WarehouseBuilding w && taken > 0)
                        taken -= w.TryStore(
                            GoodsKind.ProcessedGoods, taken);
                SetMessage("Kontrak kereta butuh " + TrainUnits +
                           " ProcessedGoods di gudang/lab.");
                OnChanged?.Invoke();
                return false;
            }
            TrainContracts++;
            TrainUnitsShipped += TrainUnits;
            _trainTimer = 0f;
            TrainProgress = 0f;
            _trainFrom = station.transform.position +
                         new Vector3(-14f, 0f, -7.5f);
            BuildTrainVisual();
            SetMessage("🚂 Kontrak kereta ditandatangani: " +
                       TrainUnits +
                       " ProcessedGoods dimuat, kereta berangkat!");
            OnChanged?.Invoke();
            return true;
        }

        void BuildTrainVisual()
        {
            Kill(_train);
            _train = new GameObject("KeretaBarang53");
            _train.transform.position = _trainFrom;
            _train.transform.localScale = Vector3.one * 1.3f;
            var root = _train.transform;
            var loco = Mat("Lokomotif53",
                new Color(0.14f, 0.30f, 0.52f));
            var accent = Mat("AksenKereta53",
                new Color(0.92f, 0.62f, 0.10f));
            var dark = Mat("GelapKereta53",
                new Color(0.10f, 0.10f, 0.12f));
            // Lokomotif menghadap +X.
            Prim(root, "Lokomotif", PrimitiveType.Cube,
                 new Vector3(7f, 1.9f, 0f),
                 new Vector3(7.5f, 2.6f, 3.0f), loco);
            Prim(root, "KabinLokomotif", PrimitiveType.Cube,
                 new Vector3(4.6f, 3.9f, 0f),
                 new Vector3(2.6f, 1.7f, 2.9f), accent);
            Prim(root, "CerobongLokomotif", PrimitiveType.Cylinder,
                 new Vector3(9.6f, 3.9f, 0f),
                 new Vector3(0.9f, 1.4f, 0.9f), dark);
            Prim(root, "LampuLokomotif", PrimitiveType.Sphere,
                 new Vector3(10.9f, 2.2f, 0f),
                 Vector3.one * 0.7f,
                 Mat("LampuKereta53", new Color(1f, 0.9f, 0.55f)));
            var wagonColors = new[]
            {
                new Color(0.72f, 0.24f, 0.16f),
                new Color(0.16f, 0.52f, 0.42f),
                new Color(0.85f, 0.58f, 0.14f),
            };
            for (int i = 0; i < 3; i++)
            {
                float x = -1.5f - i * 7.6f;
                Prim(root, "Gerbong" + i, PrimitiveType.Cube,
                     new Vector3(x, 1.9f, 0f),
                     new Vector3(6.8f, 2.7f, 3.1f),
                     Mat("Gerbong53_" + i, wagonColors[i]));
                Prim(root, "MuatanGerbong" + i, PrimitiveType.Cube,
                     new Vector3(x, 3.7f, 0f),
                     new Vector3(5.6f, 0.9f, 2.5f),
                     Mat("PetiKereta53",
                         new Color(0.55f, 0.38f, 0.22f)));
            }
            for (int i = 0; i < 8; i++)
                foreach (float z in new[] { -1.25f, 1.25f })
                    Prim(root, "RodaKereta", PrimitiveType.Cylinder,
                         new Vector3(9.5f - i * 3.4f, 0.55f, z),
                         new Vector3(1.1f, 0.35f, 1.1f), dark,
                         new Vector3(90f, 0f, 0f));
        }

        void ArriveTrain()
        {
            int payout = TrainUnits * TrainPayoutPerUnit;
            TrainRevenue += payout;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
            {
                eco.AddDirtyCash(payout);
                eco.AddHeat(4f);
            }
            Kill(_train);
            _train = null;
            TrainProgress = 0f;
            SetMessage("🚂 Kereta tiba di perbatasan: uang kotor $" +
                       payout.ToString("N0") + " diterima.");
            OnChanged?.Invoke();
        }

        // ------------------------------------------------ vassal
        public int VassalRecruitCost =>
            _vassalRegions.Count >= MaxVassals ? -1
                : 8000 + _vassalRegions.Count * 4000;

        public int TributeAmount
        {
            get
            {
                int total = 0;
                foreach (int r in _vassalRegions)
                    total += 1500 + r * 400;
                return total;
            }
        }

        public string VassalRegionName(int regionIndex)
        {
            var tm = TerritoryManager.Instance;
            if (tm != null && tm.regions != null &&
                regionIndex >= 0 &&
                regionIndex < tm.regions.Length &&
                tm.regions[regionIndex] != null)
                return tm.regions[regionIndex].regionName;
            return "Wilayah " + regionIndex;
        }

        /// <summary>Rekrut geng vassal di wilayah jauh
        /// berikutnya yang belum punya vassal.</summary>
        public bool RecruitVassal()
        {
            int cost = VassalRecruitCost;
            if (cost < 0)
            {
                SetMessage("Vassal sudah maksimum " +
                           MaxVassals + " geng.");
                OnChanged?.Invoke();
                return false;
            }
            var tm = TerritoryManager.Instance;
            int region = -1;
            if (tm != null && tm.regions != null)
                for (int i = 1; i < tm.regions.Length; i++)
                    if (!_vassalRegions.Contains(i))
                    { region = i; break; }
            if (region < 0) region = _vassalRegions.Count + 1;
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null || !eco.TrySpendCleanCash(cost))
            {
                SetMessage("Saldo bersih kurang untuk merekrut " +
                           "vassal $" + cost.ToString("N0") + ".");
                OnChanged?.Invoke();
                return false;
            }
            _vassalRegions.Add(region);
            SetMessage("👑 Geng vassal " +
                       VassalRegionName(region) +
                       " tunduk — upeti mingguan $" +
                       (1500 + region * 400).ToString("N0") + ".");
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>Perekam/demo: upeti langsung jatuh tempo.</summary>
        public void ForceTributeDue()
        {
            if (_vassalRegions.Count > 0) TributeDue = true;
        }

        /// <summary>Tagih upeti mingguan yang jatuh tempo.</summary>
        public bool CollectTribute()
        {
            if (_vassalRegions.Count == 0 || !TributeDue)
            {
                SetMessage(_vassalRegions.Count == 0
                    ? "Belum ada geng vassal."
                    : "Upeti belum jatuh tempo (" +
                      Mathf.CeilToInt(TributeSecondsLeft) +
                      " dtk lagi).");
                OnChanged?.Invoke();
                return false;
            }
            int amount = TributeAmount;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null) eco.AddDirtyCash(amount);
            TotalTributeCollected += amount;
            TributesCollected++;
            TributeDue = false;
            _tributeTimer = TributeInterval;
            SetMessage("👑 Upeti vassal ditagih: uang kotor $" +
                       amount.ToString("N0") + " dari " +
                       _vassalRegions.Count + " geng.");
            OnChanged?.Invoke();
            return true;
        }

        // ------------------------------------------------ save
        public void ResetDisasterMoraleVassal()
        {
            FiresSeen = FiresContained = DroughtsSeen = 0;
            TotalFireDamage = 0f;
            _fireTarget = null;
            FireContained = false;
            _droughtLeft = 0f;
            _nextDisaster = DisasterInterval;
            _nextIsFire = true;
            Kill(_fireVisual); _fireVisual = null;
            Kill(_droughtVisual); _droughtVisual = null;
            Morale = 70f;
            WagesDelayed = WageArrears = 0;
            TotalWagesPaid = TotalBonusesPaid = StrikesSeen = 0;
            if (StrikeActive)
                foreach (var b in _strikePaused)
                    if (b != null) b.SetPaused(false);
            StrikeActive = false;
            _strikePaused.Clear();
            Kill(_strikeVisual); _strikeVisual = null;
            _wageTimer = WageInterval;
            TrainContracts = TrainUnitsShipped = TrainRevenue = 0;
            Kill(_train); _train = null;
            TrainProgress = 0f;
            _vassalRegions.Clear();
            TotalTributeCollected = TributesCollected = 0;
            TributeDue = false;
            _tributeTimer = TributeInterval;
            LastMessage = "";
            OnChanged?.Invoke();
        }

        public void RestoreState(float morale, int wagesDelayed,
            int wageArrears, int totalWagesPaid,
            int totalBonusesPaid, int strikesSeen,
            int firesSeen, int firesContained, int droughtsSeen,
            float totalFireDamage, int trainContracts,
            int trainUnits, int trainRevenue,
            List<int> vassalRegions, int totalTribute,
            int tributesCollected)
        {
            ResetDisasterMoraleVassal();
            Morale = Mathf.Clamp(morale <= 0f ? 70f : morale,
                                 0f, 100f);
            WagesDelayed = Mathf.Max(0, wagesDelayed);
            WageArrears = Mathf.Max(0, wageArrears);
            TotalWagesPaid = Mathf.Max(0, totalWagesPaid);
            TotalBonusesPaid = Mathf.Max(0, totalBonusesPaid);
            StrikesSeen = Mathf.Max(0, strikesSeen);
            FiresSeen = Mathf.Max(0, firesSeen);
            FiresContained = Mathf.Max(0, firesContained);
            DroughtsSeen = Mathf.Max(0, droughtsSeen);
            TotalFireDamage = Mathf.Max(0f, totalFireDamage);
            TrainContracts = Mathf.Max(0, trainContracts);
            TrainUnitsShipped = Mathf.Max(0, trainUnits);
            TrainRevenue = Mathf.Max(0, trainRevenue);
            if (vassalRegions != null)
                foreach (int r in vassalRegions)
                    if (r > 0 && !_vassalRegions.Contains(r) &&
                        _vassalRegions.Count < MaxVassals)
                        _vassalRegions.Add(r);
            TotalTributeCollected = Mathf.Max(0, totalTribute);
            TributesCollected = Mathf.Max(0, tributesCollected);
            // Moral rendah hasil load langsung mogok lagi.
            if (Morale < StrikeMoraleThreshold) CheckStrike();
            OnChanged?.Invoke();
        }
    }
}
