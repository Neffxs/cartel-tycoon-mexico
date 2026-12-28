using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;

namespace GameTycoon.Logistics
{
    /// <summary>
    /// Tahap 36: Penyelundupan Laut, Dermaga Rahasia &amp; Speedboat
    /// Malam. Pemain menetapkan rute laut dari Hidden Cove Dock di
    /// pesisir barat: kapal (Speedboat cepat kapasitas 16, atau
    /// Night Cargo Vessel besar kapasitas 40) memuat ProcessedGoods
    /// dari buffer dermaga / Packaging tersamar / Warehouse / Lab
    /// terdekat (radius 140), berlayar ke rendezvous perairan
    /// internasional (x=-520), menjual muatan dengan harga premium
    /// di atas Export Dock, lalu pulang. Hasil penjualan masuk
    /// brankas tas uang dermaga (DirtyCash fisik, dijemput konvoi
    /// Tahap 18 ke Laundromat).
    ///
    /// Risiko patroli laut nyata: peluang deteksi per pelayaran =
    /// dasar kapal x faktor waktu (malam 0,30 / senja 0,55 / pagi
    /// 0,85 / siang 1,0) x badai pasir Tahap 33 x bintang teror
    /// x penyamaran muatan Tahap 17. Terdeteksi = sebagian muatan
    /// disita (speedboat lolos membawa lebih banyak) + Heat melonjak.
    /// Opsi "berangkat malam saja" menahan kapal di dermaga sampai
    /// malam. BBM CleanCash dibayar per pelayaran. Satu rute aktif
    /// per dermaga. Terrain pesisir &amp; pelabuhan lama tidak diubah.
    /// </summary>
    public class SeaSmugglingSystem : MonoBehaviour
    {
        public static SeaSmugglingSystem Instance { get; private set; }

        [Header("Prefab Kapal (diisi SetupTahap36)")]
        public GameObject speedboatPrefab;
        public GameObject nightCargoVesselPrefab;

        public const float LoadRadius = 140f;
        public const float LoadSeconds = 1.4f;
        public const float ExchangeSeconds = 1.2f;
        public const float RetrySeconds = 1f;
        /// <summary>Permukaan laut barat (plane LautBarat y=-1,6).</summary>
        public const float WaterY = -1.25f;
        /// <summary>X rendezvous perairan internasional.</summary>
        public const float OffshoreX = -520f;
        /// <summary>Batas garis pantai sah untuk Hidden Cove Dock.</summary>
        public const float CoastMaxX = -350f;

        public enum RoutePhase
        {
            Loading = 0, SailingOut = 1, Exchanging = 2,
            SailingBack = 3, WaitingCargo = 4, WaitingFuel = 5,
            WaitingNight = 6,
        }

        /// <summary>Satu rute laut aktif dari satu dermaga.</summary>
        public class SeaRoute
        {
            public HiddenCoveDock dock;
            public SeaVesselKind vesselKind;
            public SeaVessel vessel;
            public RoutePhase phase = RoutePhase.Loading;
            public bool nightOnly;
            public float progress;
            public float legDuration = 1f;
            public float timer;
            public int cargoAmount;
            public int cargoRating = ConcealmentSystem.UnpackedRating;
            public CoverKind cargoCover = CoverKind.None;
            public float waitSeconds;
            public LineRenderer routeLine;

            public float OneWayDistance => Vector3.Distance(
                dock.BerthPoint, dock.OffshorePoint);
            public int FuelPerVoyage => vessel != null
                ? vessel.FuelCost(OneWayDistance * 2f) : 0;
            public int Capacity => vessel != null
                ? Mathf.RoundToInt(vessel.capacityGoods *
                      dock.LevelCapacityMultiplier) : 0;

            public string StatusText
            {
                get
                {
                    string ship = vessel != null
                        ? vessel.DisplayName : "Kapal";
                    switch (phase)
                    {
                        case RoutePhase.Loading:
                            return ship + " memuat " + cargoAmount +
                                   " barang di dermaga";
                        case RoutePhase.SailingOut:
                            return ship + " berlayar " + cargoAmount +
                                   " barang -> perairan internasional (" +
                                   Mathf.RoundToInt(progress * 100f) +
                                   "%)";
                        case RoutePhase.Exchanging:
                            return ship + " tukar muatan di " +
                                   "perairan internasional";
                        case RoutePhase.SailingBack:
                            return ship + " pulang ke dermaga (" +
                                   Mathf.RoundToInt(progress * 100f) +
                                   "%)";
                        case RoutePhase.WaitingCargo:
                            return ship + " menunggu muatan di dermaga";
                        case RoutePhase.WaitingFuel:
                            return "BBM $" + FuelPerVoyage +
                                   " belum terbayar, kapal menunggu";
                        case RoutePhase.WaitingNight:
                            return ship + " menunggu malam untuk " +
                                   "berangkat (risiko rendah)";
                        default: return "";
                    }
                }
            }
        }

        readonly List<SeaRoute> _routes = new List<SeaRoute>();
        public IReadOnlyList<SeaRoute> Routes => _routes;

        public int VoyagesCompleted { get; private set; }
        public int GoodsShipped { get; private set; }
        public int GoodsSeized { get; private set; }
        public int Detections { get; private set; }
        public int DirtyEarned { get; private set; }
        public int FuelSpent { get; private set; }
        public string LastMessage { get; private set; } = "";

        public event Action OnSeaChanged;

        bool _initialized;
        float _time;
        float? _nextRollOverride;
        Material _lineMaterial;

        void Awake() => Init();

        /// <summary>Inisialisasi (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            Instance = this;
            _initialized = true;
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
        /// Paksa guliran deteksi berikutnya (0-100, di bawah peluang
        /// deteksi = tertangkap). Hanya perekam preview/pengujian
        /// agar lolos &amp; sita dua-duanya terlihat; game normal
        /// tidak memakai ini.
        /// </summary>
        public void ForceNextRoll(float roll) =>
            _nextRollOverride = Mathf.Clamp(roll, 0f, 100f);

        // ------------------------------------------------------ risiko
        /// <summary>
        /// Faktor risiko menurut fase hari Tahap 33: malam jauh
        /// lebih aman daripada siang.
        /// </summary>
        public static float TimeRiskFactor
        {
            get
            {
                var weather = DayNightCycleManager.Instance;
                if (weather == null) return 1f;
                switch (weather.Phase)
                {
                    case DayPhase.Night: return 0.30f;
                    case DayPhase.Dusk: return 0.55f;
                    case DayPhase.Morning: return 0.85f;
                    default: return 1f; // HotAfternoon
                }
            }
        }

        public static bool IsNight
        {
            get
            {
                var weather = DayNightCycleManager.Instance;
                return weather != null &&
                       weather.Phase == DayPhase.Night;
            }
        }

        /// <summary>
        /// Peluang terdeteksi patroli laut (0-1) untuk satu
        /// pelayaran sekarang: dasar kapal x waktu x badai pasir x
        /// bintang teror x penyamaran muatan (rating 100 = 0,35x,
        /// rating 35 tanpa kemasan = 1,0x) x crackdown Tahap 32.
        /// </summary>
        public float DetectionChance(SeaVesselKind kind, int rating)
        {
            float baseChance = kind == SeaVesselKind.Speedboat
                ? 0.20f : 0.30f;
            float conceal = Mathf.Lerp(1.15f, 0.35f,
                Mathf.Clamp01(rating / 100f));
            var eco = EconomyAndHeatManager.Instance;
            float terror = 1f + (eco != null
                ? eco.TerrorStars * 0.10f : 0f);
            // Border Crackdown Tahap 32 menekan rating efektif.
            int effective = DynamicWorldEventManager
                .ApplyInspectionEvent(rating);
            if (effective < rating) conceal *= 1.6f;
            return Mathf.Clamp01(baseChance * TimeRiskFactor *
                DayNightCycleManager
                    .CurrentPoliceDetectionMultiplier *
                terror * conceal);
        }

        // ------------------------------------------------------ daftar
        /// <summary>Semua Hidden Cove Dock pemain yang terpasang.</summary>
        public List<HiddenCoveDock> AllDocks()
        {
            var list = new List<HiddenCoveDock>();
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return list;
            foreach (var b in eco.Buildings)
                if (b is HiddenCoveDock dock && dock.IsPlaced)
                    list.Add(dock);
            return list;
        }

        public SeaRoute RouteFrom(HiddenCoveDock dock)
        {
            foreach (var r in _routes)
                if (r.dock == dock) return r;
            return null;
        }

        /// <summary>
        /// Tetapkan/ubah rute laut dari dermaga (satu rute per
        /// dermaga; rute lama dari dermaga yang sama diganti).
        /// </summary>
        public bool TryAssignRoute(HiddenCoveDock dock,
                                   SeaVesselKind kind, bool nightOnly)
        {
            Init();
            if (dock == null)
            {
                LastMessage = "Bangun Hidden Cove Dock di garis " +
                    "pantai barat dulu (tombol COVE).";
                OnSeaChanged?.Invoke();
                return false;
            }
            RemoveRoute(dock);
            var route = new SeaRoute
            {
                dock = dock,
                vesselKind = kind,
                nightOnly = nightOnly,
            };
            route.vessel = SpawnVessel(kind);
            PlaceAtBerth(route);
            route.routeLine = BuildRouteLine(route);
            _routes.Add(route);
            BeginLoading(route);
            LastMessage = "Rute laut " + route.vessel.DisplayName +
                " aktif dari " + dock.buildingName +
                " ke perairan internasional. BBM $" +
                route.FuelPerVoyage + "/pelayaran, risiko deteksi " +
                "sekarang " + Mathf.RoundToInt(DetectionChance(kind,
                    ConcealmentSystem.UnpackedRating) * 100f) + "%" +
                (nightOnly ? " (berangkat malam saja)." : ".");
            Debug.Log("TAHAP36_RUTE " + LastMessage);
            OnSeaChanged?.Invoke();
            return true;
        }

        /// <summary>Hapus rute dermaga (kapal ditarik).</summary>
        public bool RemoveRoute(HiddenCoveDock dock)
        {
            var route = RouteFrom(dock);
            if (route == null) return false;
            // Muatan yang belum terjual kembali ke buffer dermaga,
            // tidak hilang saat rute diganti/dihapus.
            if (route.cargoAmount > 0)
                dock.AddToBuffer(route.cargoAmount);
            DestroyRouteObjects(route);
            _routes.Remove(route);
            LastMessage = "Rute laut dari " + dock.buildingName +
                          " dihapus.";
            OnSeaChanged?.Invoke();
            return true;
        }

        /// <summary>Bersihkan semua rute + statistik (game baru/load).</summary>
        public void ResetSeaSmuggling()
        {
            foreach (var r in _routes) DestroyRouteObjects(r);
            _routes.Clear();
            VoyagesCompleted = 0;
            GoodsShipped = 0;
            GoodsSeized = 0;
            Detections = 0;
            DirtyEarned = 0;
            FuelSpent = 0;
            LastMessage = "";
            _nextRollOverride = null;
            OnSeaChanged?.Invoke();
        }

        void DestroyRouteObjects(SeaRoute route)
        {
            if (route.vessel != null)
            {
                if (Application.isPlaying)
                    Destroy(route.vessel.gameObject);
                else DestroyImmediate(route.vessel.gameObject);
            }
            if (route.routeLine != null)
            {
                if (Application.isPlaying)
                    Destroy(route.routeLine.gameObject);
                else DestroyImmediate(route.routeLine.gameObject);
            }
        }

        // ------------------------------------------------------ simpan
        /// <summary>Pulihkan statistik dari save JSON.</summary>
        public void RestoreStats(int voyages, int shipped, int seized,
                                 int detections, int earned, int fuel)
        {
            VoyagesCompleted = Mathf.Max(0, voyages);
            GoodsShipped = Mathf.Max(0, shipped);
            GoodsSeized = Mathf.Max(0, seized);
            Detections = Mathf.Max(0, detections);
            DirtyEarned = Mathf.Max(0, earned);
            FuelSpent = Mathf.Max(0, fuel);
        }

        /// <summary>
        /// Pulihkan satu rute dari save JSON persis fase/progres/
        /// muatannya (tanpa membayar BBM lagi).
        /// </summary>
        public bool RestoreRoute(HiddenCoveDock dock,
                                 SeaVesselKind kind, bool nightOnly,
                                 int phase, float progress, int cargo,
                                 int rating, int cover)
        {
            Init();
            if (dock == null) return false;
            RemoveRoute(dock);
            var route = new SeaRoute
            {
                dock = dock,
                vesselKind = kind,
                nightOnly = nightOnly,
                phase = (RoutePhase)Mathf.Clamp(phase, 0, 6),
                progress = Mathf.Clamp01(progress),
                cargoAmount = Mathf.Max(0, cargo),
                cargoRating = Mathf.Clamp(rating, 0, 100),
                cargoCover = (CoverKind)Mathf.Clamp(cover, 0, 3),
            };
            route.vessel = SpawnVessel(kind);
            route.routeLine = BuildRouteLine(route);
            _routes.Add(route);
            SetupLeg(route);
            if (route.phase == RoutePhase.SailingOut ||
                route.phase == RoutePhase.SailingBack)
                PlaceOnLeg(route);
            else if (route.phase == RoutePhase.Exchanging)
            {
                route.timer = ExchangeSeconds;
                PlaceAtOffshore(route);
            }
            else
            {
                route.timer = LoadSeconds;
                PlaceAtBerth(route);
            }
            route.vessel.SetCargoVisual(route.cargoAmount);
            OnSeaChanged?.Invoke();
            return true;
        }

        // ------------------------------------------------------ tick
        /// <summary>Majukan semua rute (perekam memanggil manual).</summary>
        public void Tick(float deltaTime)
        {
            if (!_initialized) Init();
            _time += deltaTime;
            for (int i = _routes.Count - 1; i >= 0; i--)
            {
                var route = _routes[i];
                if (route.dock == null || route.vessel == null)
                {
                    DestroyRouteObjects(route);
                    _routes.RemoveAt(i);
                    LastMessage = "Rute laut dibatalkan: dermaga hilang.";
                    OnSeaChanged?.Invoke();
                    continue;
                }
                TickRoute(route, deltaTime);
            }
        }

        void TickRoute(SeaRoute route, float dt)
        {
            var vessel = route.vessel;
            switch (route.phase)
            {
                case RoutePhase.Loading:
                    vessel.TickVisual(dt, 0.08f);
                    BobAt(route, route.dock.BerthPoint, -90f);
                    if (!route.dock.IsOperational) return;
                    route.timer -= dt;
                    if (route.timer > 0f) return;
                    TryDepart(route);
                    break;

                case RoutePhase.WaitingCargo:
                case RoutePhase.WaitingFuel:
                case RoutePhase.WaitingNight:
                    vessel.TickVisual(dt, 0.05f);
                    BobAt(route, route.dock.BerthPoint, -90f);
                    if (!route.dock.IsOperational) return;
                    route.waitSeconds += dt;
                    route.timer -= dt;
                    if (route.timer > 0f) return;
                    if (route.phase == RoutePhase.WaitingCargo)
                        BeginLoading(route);
                    else TryDepart(route);
                    break;

                case RoutePhase.SailingOut:
                case RoutePhase.SailingBack:
                    vessel.TickVisual(dt, 1f);
                    // Badai pasir Tahap 33 memperlambat kapal -30%.
                    route.progress += dt *
                        DayNightCycleManager
                            .CurrentVehicleSpeedMultiplier /
                        Mathf.Max(0.1f, route.legDuration);
                    if (route.progress >= 1f)
                    {
                        route.progress = 1f;
                        PlaceOnLeg(route);
                        if (route.phase == RoutePhase.SailingOut)
                        {
                            route.phase = RoutePhase.Exchanging;
                            route.timer = ExchangeSeconds;
                            PlaceAtOffshore(route);
                        }
                        else ArriveHome(route);
                    }
                    else PlaceOnLeg(route);
                    break;

                case RoutePhase.Exchanging:
                    vessel.TickVisual(dt, 0.15f);
                    BobAt(route, route.dock.OffshorePoint, -90f);
                    route.timer -= dt;
                    if (route.timer > 0f) return;
                    ExchangeCargo(route);
                    route.phase = RoutePhase.SailingBack;
                    route.progress = 0f;
                    SetupLeg(route);
                    PlaceOnLeg(route);
                    OnSeaChanged?.Invoke();
                    break;
            }
        }

        // ------------------------------------------------------ fase
        void BeginLoading(SeaRoute route)
        {
            if (route.cargoAmount <= 0) LoadCargo(route);
            route.vessel.SetCargoVisual(route.cargoAmount);
            if (route.cargoAmount <= 0)
            {
                route.phase = RoutePhase.WaitingCargo;
                route.timer = RetrySeconds;
            }
            else
            {
                route.phase = RoutePhase.Loading;
                route.timer = LoadSeconds;
            }
            OnSeaChanged?.Invoke();
        }

        void TryDepart(SeaRoute route)
        {
            if (route.cargoAmount <= 0)
            {
                BeginLoading(route);
                return;
            }
            if (route.nightOnly && !IsNight)
            {
                route.phase = RoutePhase.WaitingNight;
                route.timer = RetrySeconds;
                LastMessage = route.vessel.DisplayName +
                    " menunggu malam di " + route.dock.buildingName +
                    " (risiko deteksi malam jauh lebih rendah).";
                OnSeaChanged?.Invoke();
                return;
            }
            var eco = EconomyAndHeatManager.Instance;
            int fuel = route.FuelPerVoyage;
            if (eco == null || !eco.TrySpendCleanCash(fuel))
            {
                route.phase = RoutePhase.WaitingFuel;
                route.timer = RetrySeconds;
                LastMessage = "BBM $" + fuel + " tidak terbayar: " +
                    route.vessel.DisplayName + " menunggu di dermaga.";
                OnSeaChanged?.Invoke();
                return;
            }
            FuelSpent += fuel;
            route.waitSeconds = 0f;
            // Keberangkatan mencolok: Heat kecil, malam lebih kecil.
            eco.AddHeat(IsNight ? 0.15f : 0.45f);
            SetupLeg(route);
            route.progress = 0f;
            route.phase = RoutePhase.SailingOut;
            PlaceOnLeg(route);
            Debug.Log("TAHAP36_BERLAYAR " +
                route.vessel.DisplayName + " muatan=" +
                route.cargoAmount + " rating=" + route.cargoRating +
                " risiko=" + DetectionChance(route.vesselKind,
                    route.cargoRating).ToString("P0") +
                " malam=" + IsNight + " bbm=$" + fuel);
            OnSeaChanged?.Invoke();
        }

        /// <summary>
        /// Tukar muatan di perairan internasional: guliran deteksi
        /// patroli laut menentukan sita; sisanya terjual premium dan
        /// hasilnya masuk brankas dermaga (dijepit ruang brankas,
        /// unit yang hasilnya tidak muat tidak dijual dan pulang).
        /// </summary>
        void ExchangeCargo(SeaRoute route)
        {
            int amount = route.cargoAmount;
            if (amount <= 0) return;
            float chance = DetectionChance(route.vesselKind,
                                           route.cargoRating);
            float roll = _nextRollOverride ??
                         UnityEngine.Random.Range(0f, 100f);
            _nextRollOverride = null;
            bool detected = roll < chance * 100f;

            int seized = 0;
            if (detected)
            {
                // Speedboat kabur membawa sebagian besar; kapal
                // kargo besar kehilangan separuh muatan.
                float lostFraction = route.vessel.IsSpeedboat
                    ? 0.30f : 0.50f;
                seized = Mathf.Clamp(
                    Mathf.CeilToInt(amount * lostFraction), 1, amount);
                Detections++;
                GoodsSeized += seized;
                var eco = EconomyAndHeatManager.Instance;
                float heat = route.vessel.IsSpeedboat ? 6f : 10f;
                if (eco != null) eco.AddHeat(heat);
                LastMessage = "TERDETEKSI patroli laut! " + seized +
                    "/" + amount + " unit disita dari " +
                    route.vessel.DisplayName + ". Heat +" +
                    heat.ToString("F0") + ".";
            }

            int sellable = amount - seized;
            float premium = ConcealmentSystem
                .DefinitionOf(route.cargoCover).priceMultiplier;
            int unitPrice = Mathf.RoundToInt(route.vessel.pricePerGood *
                (route.dock.Level == 1 ? 1f :
                 route.dock.Level == 2 ? 1.25f : 1.5f) *
                (ResearchTreeManager.Instance != null
                    ? ResearchTreeManager.Instance
                        .ExportValueMultiplier : 1f) *
                (LieutenantSystem.Instance != null
                    ? LieutenantSystem.Instance
                        .ExportPriceMultiplier(route.dock) : 1f) *
                DynamicWorldEventManager.CurrentExportMultiplier *
                premium);
            int fits = unitPrice > 0
                ? route.dock.Vault.FreeSpace / unitPrice : sellable;
            int sold = Mathf.Min(sellable, Mathf.Max(0, fits));
            int earned = sold * unitPrice;
            if (earned > 0)
            {
                route.dock.Vault.AddCash(earned);
                DirtyEarned += earned;
                DailyLedgerManager.RecordIfPresent(
                    LedgerCategory.ExportRevenue, earned);
            }
            GoodsShipped += sold;
            if (sold > 0 && DynamicContractManager.Instance != null)
                DynamicContractManager.Instance.NotifyExported(sold);
            // Sisa yang tidak terjual (brankas penuh) pulang ke
            // buffer dermaga; yang disita hilang.
            route.cargoAmount = sellable - sold;
            route.vessel.SetCargoVisual(route.cargoAmount);
            if (!detected)
                LastMessage = route.vessel.DisplayName + " menjual " +
                    sold + " unit di perairan internasional: $" +
                    earned.ToString("N0") +
                    " DirtyCash masuk brankas dermaga" +
                    (route.cargoAmount > 0
                        ? " (" + route.cargoAmount +
                          " unit pulang, brankas penuh)." : ".");
            Debug.Log("TAHAP36_TUKAR terdeteksi=" + detected +
                      " roll=" + roll.ToString("F1") +
                      " risiko=" + (chance * 100f).ToString("F1") +
                      "% disita=" + seized + " terjual=" + sold +
                      " hasil=$" + earned +
                      " sisaPulang=" + route.cargoAmount);
        }

        void ArriveHome(SeaRoute route)
        {
            VoyagesCompleted++;
            PlaceAtBerth(route);
            if (route.cargoAmount > 0)
            {
                int back = route.dock.AddToBuffer(route.cargoAmount);
                route.cargoAmount -= back;
                route.vessel.SetCargoVisual(route.cargoAmount);
            }
            Debug.Log("TAHAP36_PULANG pelayaran=" + VoyagesCompleted +
                      " brankas=$" + route.dock.Vault.Stored);
            BeginLoading(route);
        }

        void SetupLeg(SeaRoute route)
        {
            float speed = route.vessel.cruiseSpeed *
                route.dock.LevelSpeedMultiplier;
            route.legDuration = Mathf.Max(1.5f,
                route.OneWayDistance / Mathf.Max(1f, speed));
        }

        /// <summary>
        /// Posisi berlayar: lurus dermaga &lt;-&gt; perairan
        /// internasional dengan lengkung menyamping halus, goyangan
        /// ombak (bob + roll + pitch), haluan mengikuti arah jalan.
        /// </summary>
        void PlaceOnLeg(SeaRoute route)
        {
            float t = Mathf.Clamp01(route.progress);
            bool outbound = route.phase == RoutePhase.SailingOut;
            Vector3 from = outbound ? route.dock.BerthPoint
                                    : route.dock.OffshorePoint;
            Vector3 to = outbound ? route.dock.OffshorePoint
                                  : route.dock.BerthPoint;
            Vector3 pos = Vector3.Lerp(from, to, t);
            pos.z += Mathf.Sin(t * Mathf.PI) * 6f; // lengkung rute
            float bob = Mathf.Sin(_time * 2.1f +
                                  route.dock.transform.position.z) *
                        0.16f;
            pos.y = WaterY + bob;
            Vector3 dir = (to - from).normalized;
            float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            var tr = route.vessel.transform;
            tr.position = pos;
            tr.rotation = Quaternion.Euler(
                Mathf.Sin(_time * 1.7f) * 2.2f, yaw,
                Mathf.Sin(_time * 2.3f) * 3.2f);
        }

        void PlaceAtBerth(SeaRoute route) =>
            BobAt(route, route.dock.BerthPoint, -90f);

        void PlaceAtOffshore(SeaRoute route) =>
            BobAt(route, route.dock.OffshorePoint, -90f);

        /// <summary>Kapal berlabuh: mengapung + bergoyang pelan.</summary>
        void BobAt(SeaRoute route, Vector3 point, float yaw)
        {
            var tr = route.vessel.transform;
            tr.position = new Vector3(point.x,
                WaterY + Mathf.Sin(_time * 1.9f +
                    route.dock.transform.position.z) * 0.13f,
                point.z);
            tr.rotation = Quaternion.Euler(
                Mathf.Sin(_time * 1.5f) * 1.6f, yaw,
                Mathf.Sin(_time * 2.0f) * 2.4f);
        }

        // ------------------------------------------------------ muatan
        /// <summary>
        /// Muat dari sekitar dermaga: buffer sendiri dulu, lalu
        /// Packaging tersamar (rating penyamaran ikut), Warehouse,
        /// Lab ProcessedGoods terdekat dalam radius LoadRadius.
        /// Rating muatan = rata-rata tertimbang unit.
        /// </summary>
        void LoadCargo(SeaRoute route)
        {
            int capacity = route.Capacity;
            int loaded = 0;
            long ratingSum = 0;
            CoverKind cover = CoverKind.None;

            void Take(int amount, int rating, CoverKind c)
            {
                if (amount <= 0) return;
                loaded += amount;
                ratingSum += (long)amount * rating;
                if (c != CoverKind.None) cover = c;
            }

            Take(route.dock.TakeFromBuffer(Mathf.Min(
                     capacity - loaded, route.dock.StoredGoodsBuffer)),
                 ConcealmentSystem.UnpackedRating, CoverKind.None);
            foreach (var b in NearestBuildings(route.dock))
            {
                if (loaded >= capacity) break;
                if (b is PackagingAndConcealment pk &&
                    pk.StoredConcealed > 0)
                {
                    int taken = pk.TakeConcealed(
                        Mathf.Min(capacity - loaded, pk.StoredConcealed),
                        out int rating, out CoverKind c);
                    Take(taken, rating, c);
                }
                else if (b is WarehouseBuilding w)
                    Take(w.Take(GoodsKind.ProcessedGoods,
                             Mathf.Min(capacity - loaded,
                                       w.StoredProcessed)),
                         ConcealmentSystem.UnpackedRating,
                         CoverKind.None);
                else if (b is ProductionBuilding p &&
                         p.outputKind == GoodsKind.ProcessedGoods)
                    Take(p.TakeGoods(Mathf.Min(capacity - loaded,
                                               p.StoredGoods)),
                         ConcealmentSystem.UnpackedRating,
                         CoverKind.None);
            }
            route.cargoAmount = loaded;
            route.cargoRating = loaded > 0
                ? Mathf.RoundToInt((float)ratingSum / loaded)
                : ConcealmentSystem.UnpackedRating;
            route.cargoCover = cover;
        }

        List<BuildingBase> NearestBuildings(HiddenCoveDock from)
        {
            var list = new List<BuildingBase>();
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return list;
            foreach (var b in eco.Buildings)
            {
                if (b == null || b == from || !b.IsOperational)
                    continue;
                if (Vector3.Distance(b.transform.position,
                                     from.transform.position) <=
                    LoadRadius)
                    list.Add(b);
            }
            list.Sort((a, b) => Vector3.Distance(
                a.transform.position, from.transform.position)
                .CompareTo(Vector3.Distance(
                    b.transform.position, from.transform.position)));
            return list;
        }

        // ------------------------------------------------------ visual
        SeaVessel SpawnVessel(SeaVesselKind kind)
        {
            GameObject prefab = kind == SeaVesselKind.Speedboat
                ? speedboatPrefab : nightCargoVesselPrefab;
            GameObject go = prefab != null
                ? Instantiate(prefab)
                : BuildFallbackVessel(kind);
            go.name = kind == SeaVesselKind.Speedboat
                ? "SmugglingSpeedboat" : "NightCargoVessel";
            var vessel = go.GetComponent<SeaVessel>();
            if (vessel == null) vessel = go.AddComponent<SeaVessel>();
            vessel.kind = kind;
            vessel.SetCargoVisual(0);
            return vessel;
        }

        /// <summary>
        /// Kapal primitif cadangan bila prefab belum terpasang
        /// (mis. scene lama); prefab SetupTahap36 jauh lebih detail.
        /// </summary>
        static GameObject BuildFallbackVessel(SeaVesselKind kind)
        {
            bool boat = kind == SeaVesselKind.Speedboat;
            var root = new GameObject(boat ? "SmugglingSpeedboat"
                                           : "NightCargoVessel");
            var mat = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", boat
                ? new Color(0.10f, 0.35f, 0.45f)
                : new Color(0.22f, 0.24f, 0.28f));
            GameObject Part(PrimitiveType type, Vector3 pos,
                            Vector3 scale, Vector3 euler)
            {
                var go = GameObject.CreatePrimitive(type);
                go.transform.SetParent(root.transform, false);
                go.transform.localPosition = pos;
                go.transform.localScale = scale;
                go.transform.localRotation = Quaternion.Euler(euler);
                go.GetComponent<Renderer>().sharedMaterial = mat;
                var col = go.GetComponent<Collider>();
                if (col != null)
                {
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }
                return go;
            }
            float s = boat ? 1f : 1.9f;
            Part(PrimitiveType.Cube, new Vector3(0f, 0.7f * s, 0f),
                 new Vector3(2.2f * s, 1.1f * s, 6.4f * s),
                 Vector3.zero);
            Part(PrimitiveType.Cube, new Vector3(0f, 1.5f * s, -0.4f * s),
                 new Vector3(1.7f * s, 1.1f * s, 2.2f * s),
                 Vector3.zero);
            var vessel = root.AddComponent<SeaVessel>();
            vessel.kind = kind;
            if (!boat)
            {
                vessel.capacityGoods = 40;
                vessel.cruiseSpeed = 27f;
                vessel.pricePerGood = 390;
                vessel.fuelBase = 260;
                vessel.fuelPerUnit = 1.1f;
                vessel.baseDetection = 0.30f;
            }
            return root;
        }

        /// <summary>Garis rute laut di atas air (cyan).</summary>
        LineRenderer BuildRouteLine(SeaRoute route)
        {
            if (_lineMaterial == null)
            {
                var shader = Shader.Find(
                    "Universal Render Pipeline/Unlit");
                _lineMaterial = new Material(shader);
                _lineMaterial.SetFloat("_Surface", 1f);
                _lineMaterial.SetFloat("_Blend", 0f);
                _lineMaterial.SetFloat("_ZWrite", 0f);
                _lineMaterial.EnableKeyword(
                    "_SURFACE_TYPE_TRANSPARENT");
                _lineMaterial.renderQueue =
                    (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            var go = new GameObject("GarisRuteLaut");
            var line = go.AddComponent<LineRenderer>();
            var mat = new Material(_lineMaterial);
            mat.SetColor("_BaseColor",
                new Color(0.15f, 0.85f, 0.95f, 0.50f));
            line.sharedMaterial = mat;
            line.useWorldSpace = true;
            line.widthMultiplier = 0.35f;
            line.numCapVertices = 2;
            line.startColor = Color.white;
            line.endColor = Color.white;
            const int points = 25;
            line.positionCount = points;
            Vector3 p0 = route.dock.BerthPoint + Vector3.up * 0.6f;
            Vector3 p1 = route.dock.OffshorePoint + Vector3.up * 0.6f;
            for (int i = 0; i < points; i++)
            {
                float t = i / (float)(points - 1);
                Vector3 pos = Vector3.Lerp(p0, p1, t);
                pos.z += Mathf.Sin(t * Mathf.PI) * 6f;
                line.SetPosition(i, pos);
            }
            return line;
        }
    }
}
