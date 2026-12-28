using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;

namespace GameTycoon.Logistics
{
    /// <summary>
    /// Tahap 24: Bandara Rahasia, Helipad Logistik &amp; Pengiriman
    /// Udara. Pemain menetapkan rute udara dari satu pangkalan
    /// (bandara = pesawat kargo, helipad = helikopter) ke pangkalan
    /// lain; pesawat terbang lurus di atas peta sehingga melewati
    /// pos pemeriksaan jalan raya, sungai, dan pegunungan tanpa
    /// inspeksi/penyitaan. Muatan nyata:
    /// - ProcessedGoods diambil dari buffer pangkalan / Warehouse /
    ///   Packaging / Lab terdekat (radius 110) dan diantar ke
    ///   Warehouse / Packaging terdekat di tujuan (sisa ke buffer).
    /// - Tas uang diambil dari brankas Export Dock terdekat dan
    ///   diantar ke brankas Laundromat terdekat di tujuan.
    /// Setiap leg membayar BBM CleanCash (jauh di atas truk yang
    /// gratis) tercatat di Daily Ledger sebagai pengeluaran lain;
    /// BBM tidak terbayar = pesawat menunggu di darat. Leg balik
    /// mengangkut muatan sejenis bila tersedia (backhaul).
    /// Pesawat hanya bisa mendarat di bandara; helikopter bisa di
    /// helipad maupun bandara. Satu rute aktif per pangkalan asal.
    /// Logistik darat lama tidak diubah.
    /// </summary>
    public class AirLogisticsSystem : MonoBehaviour
    {
        public static AirLogisticsSystem Instance { get; private set; }

        [Header("Prefab Pesawat (diisi SetupTahap24)")]
        public GameObject cargoPlanePrefab;
        public GameObject transportHelicopterPrefab;

        public const float LoadRadius = 110f;
        public const float LoadSeconds = 2.2f;
        public const float RetrySeconds = 1f;

        public enum RoutePhase
        {
            Loading = 0, Flying = 1, Unloading = 2,
            WaitingCargo = 3, WaitingFuel = 4,
        }

        /// <summary>Satu rute udara aktif asal -> tujuan.</summary>
        public class AirRoute
        {
            public AirBaseBuilding home;
            public AirBaseBuilding dest;
            public AirCargoKind cargoKind;
            public Aircraft aircraft;
            public RoutePhase phase = RoutePhase.Loading;
            /// <summary>True bila pesawat sedang di pangkalan asal.</summary>
            public bool atHome = true;
            public float progress;
            public float legDuration = 1f;
            public float timer;
            public int cargoAmount;
            /// <summary>
            /// Muatan yang baru dibongkar di pemberhentian ini:
            /// tidak dimuat lagi pada leg balik (agar barang/uang
            /// yang baru tiba benar-benar tinggal untuk logistik
            /// darat), kecuali pesawat menunggu muatan &gt;25 detik.
            /// </summary>
            public int justDelivered;
            public float waitSeconds;
            public Vector3 legFrom, legTo;
            public float legFromYaw, legToYaw;
            public LineRenderer arcLine;

            public AirBaseBuilding CurrentBase => atHome ? home : dest;
            public AirBaseBuilding OtherBase => atHome ? dest : home;
            public float Distance => Vector3.Distance(
                home.PadPoint, dest.PadPoint);
            public int FuelPerLeg => aircraft != null
                ? aircraft.FuelCost(Distance) : 0;

            public string StatusText
            {
                get
                {
                    string cargo = cargoKind ==
                        AirCargoKind.ProcessedGoods
                        ? cargoAmount + " barang"
                        : "$" + cargoAmount.ToString("N0");
                    switch (phase)
                    {
                        case RoutePhase.Loading:
                            return "memuat " + cargo + " di " +
                                   CurrentBase.buildingName;
                        case RoutePhase.Flying:
                            return "terbang " + cargo + " -> " +
                                   OtherBase.buildingName + " (" +
                                   Mathf.RoundToInt(progress * 100f) +
                                   "%)";
                        case RoutePhase.Unloading:
                            return "bongkar " + cargo + " di " +
                                   CurrentBase.buildingName;
                        case RoutePhase.WaitingCargo:
                            return "menunggu muatan di " +
                                   CurrentBase.buildingName;
                        case RoutePhase.WaitingFuel:
                            return "BBM $" + FuelPerLeg + " belum " +
                                   "terbayar, menunggu";
                        default: return "";
                    }
                }
            }
        }

        readonly List<AirRoute> _routes = new List<AirRoute>();
        public IReadOnlyList<AirRoute> Routes => _routes;

        public int FlightsCompleted { get; private set; }
        public int GoodsFlown { get; private set; }
        public int CashFlown { get; private set; }
        public int FuelSpent { get; private set; }
        public string LastMessage { get; private set; } = "";

        public event Action OnAirChanged;

        bool _initialized;
        Material _arcMaterial;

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

        // ------------------------------------------------------ daftar
        /// <summary>Semua pangkalan udara pemain yang terpasang.</summary>
        public List<AirBaseBuilding> AllBases()
        {
            var list = new List<AirBaseBuilding>();
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return list;
            foreach (var b in eco.Buildings)
                if (b is AirBaseBuilding air && air.IsPlaced)
                    list.Add(air);
            return list;
        }

        public AirRoute RouteFrom(AirBaseBuilding home)
        {
            foreach (var r in _routes)
                if (r.home == home) return r;
            return null;
        }

        public AirRoute RouteTo(AirBaseBuilding dest)
        {
            foreach (var r in _routes)
                if (r.dest == dest) return r;
            return null;
        }

        /// <summary>Validasi pasangan rute (pesawat butuh bandara).</summary>
        public bool CanAssign(AirBaseBuilding home, AirBaseBuilding dest,
                              out string reason)
        {
            reason = "";
            if (home == null || dest == null)
            { reason = "Pilih pangkalan asal dan tujuan dulu."; return false; }
            if (home == dest)
            { reason = "Asal dan tujuan tidak boleh sama."; return false; }
            if (home.IsAirstrip && !dest.IsAirstrip)
            {
                reason = "Pesawat kargo hanya bisa mendarat di " +
                         "bandara lain. Helikopter bisa ke helipad.";
                return false;
            }
            return true;
        }

        /// <summary>
        /// Tetapkan/ubah rute dari pangkalan asal (satu rute per
        /// asal; rute lama dari asal yang sama diganti).
        /// </summary>
        public bool TryAssignRoute(AirBaseBuilding home,
                                   AirBaseBuilding dest,
                                   AirCargoKind cargoKind)
        {
            Init();
            if (!CanAssign(home, dest, out string reason))
            {
                LastMessage = reason;
                OnAirChanged?.Invoke();
                return false;
            }
            RemoveRoute(home);
            var route = new AirRoute
            {
                home = home,
                dest = dest,
                cargoKind = cargoKind,
                atHome = true,
            };
            route.aircraft = SpawnAircraft(home);
            route.aircraft.transform.position = home.PadPoint;
            route.aircraft.transform.rotation =
                Quaternion.Euler(0f, home.ParkedYawWorld, 0f);
            route.arcLine = BuildArcLine(home, dest,
                route.aircraft.IsPlane);
            _routes.Add(route);
            BeginLoading(route);
            LastMessage = "Rute udara " + home.buildingName + " -> " +
                dest.buildingName + " (" +
                (cargoKind == AirCargoKind.ProcessedGoods
                    ? "barang" : "tas uang") + ") aktif. BBM $" +
                route.FuelPerLeg + "/leg.";
            Debug.Log("TAHAP24_RUTE " + LastMessage);
            OnAirChanged?.Invoke();
            return true;
        }

        /// <summary>Hapus rute dari pangkalan asal (pesawat ditarik).</summary>
        public bool RemoveRoute(AirBaseBuilding home)
        {
            var route = RouteFrom(home);
            if (route == null) return false;
            DestroyRouteObjects(route);
            _routes.Remove(route);
            LastMessage = "Rute dari " + home.buildingName +
                          " dihapus.";
            OnAirChanged?.Invoke();
            return true;
        }

        /// <summary>Bersihkan semua rute + statistik (game baru/load).</summary>
        public void ResetAirLogistics()
        {
            foreach (var r in _routes) DestroyRouteObjects(r);
            _routes.Clear();
            FlightsCompleted = 0;
            GoodsFlown = 0;
            CashFlown = 0;
            FuelSpent = 0;
            LastMessage = "";
            OnAirChanged?.Invoke();
        }

        void DestroyRouteObjects(AirRoute route)
        {
            if (route.aircraft != null)
            {
                if (Application.isPlaying)
                    Destroy(route.aircraft.gameObject);
                else DestroyImmediate(route.aircraft.gameObject);
            }
            if (route.arcLine != null)
            {
                if (Application.isPlaying)
                    Destroy(route.arcLine.gameObject);
                else DestroyImmediate(route.arcLine.gameObject);
            }
        }

        // ------------------------------------------------------ simpan
        /// <summary>Pulihkan statistik dari save JSON.</summary>
        public void RestoreStats(int flights, int goods, int cash,
                                 int fuel)
        {
            FlightsCompleted = Mathf.Max(0, flights);
            GoodsFlown = Mathf.Max(0, goods);
            CashFlown = Mathf.Max(0, cash);
            FuelSpent = Mathf.Max(0, fuel);
        }

        /// <summary>
        /// Pulihkan satu rute dari save JSON persis fase/progres/
        /// muatannya (tanpa membayar BBM lagi).
        /// </summary>
        public bool RestoreRoute(AirBaseBuilding home,
                                 AirBaseBuilding dest,
                                 AirCargoKind cargoKind, int phase,
                                 bool atHome, float progress, int cargo)
        {
            Init();
            if (!CanAssign(home, dest, out _)) return false;
            RemoveRoute(home);
            var route = new AirRoute
            {
                home = home,
                dest = dest,
                cargoKind = cargoKind,
                atHome = atHome,
                phase = (RoutePhase)Mathf.Clamp(phase, 0, 4),
                progress = Mathf.Clamp01(progress),
                cargoAmount = Mathf.Max(0, cargo),
            };
            route.aircraft = SpawnAircraft(home);
            route.arcLine = BuildArcLine(home, dest,
                route.aircraft.IsPlane);
            _routes.Add(route);
            if (route.phase == RoutePhase.Flying)
            {
                SetupLeg(route);
                PlaceOnLeg(route);
            }
            else
            {
                route.timer = LoadSeconds;
                var baseNow = route.CurrentBase;
                route.aircraft.transform.position = baseNow.PadPoint;
                route.aircraft.transform.rotation = Quaternion.Euler(
                    0f, baseNow.ParkedYawWorld, 0f);
            }
            route.aircraft.SetCargoVisual(cargoKind, route.cargoAmount);
            OnAirChanged?.Invoke();
            return true;
        }

        // ------------------------------------------------------ tick
        /// <summary>Majukan semua rute (perekam memanggil manual).</summary>
        public void Tick(float deltaTime)
        {
            if (!_initialized) Init();
            for (int i = _routes.Count - 1; i >= 0; i--)
            {
                var route = _routes[i];
                if (route.home == null || route.dest == null ||
                    route.aircraft == null)
                {
                    // Pangkalan hancur: rute + pesawat ditarik.
                    DestroyRouteObjects(route);
                    _routes.RemoveAt(i);
                    LastMessage = "Rute udara dibatalkan: " +
                                  "pangkalan hilang.";
                    OnAirChanged?.Invoke();
                    continue;
                }
                TickRoute(route, deltaTime);
            }
        }

        void TickRoute(AirRoute route, float dt)
        {
            var aircraft = route.aircraft;
            switch (route.phase)
            {
                case RoutePhase.Loading:
                case RoutePhase.Unloading:
                    aircraft.TickVisual(dt, 0.35f);
                    if (!route.CurrentBase.IsOperational) return;
                    route.timer -= dt;
                    if (route.timer > 0f) return;
                    if (route.phase == RoutePhase.Unloading)
                    {
                        if (route.cargoAmount > 0 &&
                            !DeliverCargo(route))
                        {
                            route.timer = RetrySeconds;
                            return;
                        }
                        BeginLoading(route);
                    }
                    else TryDepart(route);
                    break;

                case RoutePhase.WaitingCargo:
                    aircraft.TickVisual(dt, 0.12f);
                    if (!route.CurrentBase.IsOperational) return;
                    route.waitSeconds += dt;
                    if (route.waitSeconds > 25f)
                        route.justDelivered = 0; // muatan lama boleh
                    route.timer -= dt;
                    if (route.timer <= 0f) BeginLoading(route);
                    break;

                case RoutePhase.WaitingFuel:
                    aircraft.TickVisual(dt, 0.12f);
                    route.timer -= dt;
                    if (route.timer <= 0f) TryDepart(route);
                    break;

                case RoutePhase.Flying:
                    aircraft.TickVisual(dt, 1f);
                    // Tahap 33: badai pasir memperlambat pesawat/
                    // helikopter yang sedang terbang -30%.
                    route.progress += dt *
                        DayNightCycleManager
                            .CurrentVehicleSpeedMultiplier /
                        Mathf.Max(0.1f, route.legDuration);
                    if (route.progress >= 1f)
                    {
                        route.progress = 1f;
                        PlaceOnLeg(route);
                        Arrive(route);
                    }
                    else PlaceOnLeg(route);
                    break;
            }
        }

        // ------------------------------------------------------ fase
        void BeginLoading(AirRoute route)
        {
            if (route.cargoAmount <= 0)
                route.cargoAmount = LoadCargo(route);
            route.aircraft.SetCargoVisual(route.cargoKind,
                                          route.cargoAmount);
            if (route.cargoAmount <= 0 && route.atHome)
            {
                // Di asal tanpa muatan: tunggu, jangan terbang kosong.
                route.phase = RoutePhase.WaitingCargo;
                route.timer = RetrySeconds;
            }
            else
            {
                route.phase = RoutePhase.Loading;
                route.timer = LoadSeconds;
            }
            OnAirChanged?.Invoke();
        }

        void TryDepart(AirRoute route)
        {
            var eco = EconomyAndHeatManager.Instance;
            int fuel = route.FuelPerLeg;
            if (eco == null || !eco.TrySpendCleanCash(fuel))
            {
                route.phase = RoutePhase.WaitingFuel;
                route.timer = RetrySeconds;
                LastMessage = "BBM $" + fuel + " tidak terbayar: " +
                    (route.aircraft.IsPlane ? "pesawat" : "helikopter") +
                    " menunggu di " + route.CurrentBase.buildingName +
                    ".";
                OnAirChanged?.Invoke();
                return;
            }
            FuelSpent += fuel;
            route.justDelivered = 0;
            route.waitSeconds = 0f;
            // Lepas landas mencolok: Heat kecil per keberangkatan.
            eco.AddHeat(route.aircraft.IsPlane ? 0.4f : 0.25f);
            SetupLeg(route);
            route.progress = 0f;
            route.phase = RoutePhase.Flying;
            PlaceOnLeg(route);
            Debug.Log("TAHAP24_TERBANG " +
                route.CurrentBase.buildingName + " -> " +
                route.OtherBase.buildingName + " muatan=" +
                route.cargoAmount + " " + route.cargoKind +
                " bbm=$" + fuel + " jarak=" +
                route.Distance.ToString("F0"));
            OnAirChanged?.Invoke();
        }

        void Arrive(AirRoute route)
        {
            route.atHome = !route.atHome;
            FlightsCompleted++;
            if (route.cargoKind == AirCargoKind.ProcessedGoods)
                GoodsFlown += route.cargoAmount;
            else CashFlown += route.cargoAmount;
            route.phase = RoutePhase.Unloading;
            route.timer = LoadSeconds;
            var baseNow = route.CurrentBase;
            route.aircraft.transform.position = baseNow.PadPoint;
            route.aircraft.transform.rotation = Quaternion.Euler(
                0f, baseNow.ParkedYawWorld, 0f);
            Debug.Log("TAHAP24_TIBA di=" + baseNow.buildingName +
                      " muatan=" + route.cargoAmount + " " +
                      route.cargoKind + " penerbangan=" +
                      FlightsCompleted);
            OnAirChanged?.Invoke();
        }

        void SetupLeg(AirRoute route)
        {
            route.legFrom = route.CurrentBase.PadPoint;
            route.legTo = route.OtherBase.PadPoint;
            route.legFromYaw = route.CurrentBase.ParkedYawWorld;
            route.legToYaw = route.OtherBase.ParkedYawWorld;
            float speed = route.aircraft.cruiseSpeed *
                route.home.LevelSpeedMultiplier;
            route.legDuration = Mathf.Max(1.5f,
                Vector3.Distance(route.legFrom, route.legTo) /
                Mathf.Max(1f, speed));
        }

        /// <summary>
        /// Posisi di kurva Bezier kubik: lepas landas searah hadap
        /// parkir, naik ke ketinggian jelajah, mendarat searah hadap
        /// parkir tujuan. Lurus di atas peta: pos pemeriksaan jalan
        /// raya, sungai, dan pegunungan dilewati dari udara.
        /// </summary>
        void PlaceOnLeg(AirRoute route)
        {
            float t = Mathf.Clamp01(route.progress);
            // Perlambat di ujung (lepas landas/mendarat), cepat di tengah.
            float e = t < 0.5f
                ? 2f * t * t
                : 1f - Mathf.Pow(-2f * t + 2f, 2f) * 0.5f;
            Vector3 p0 = route.legFrom;
            Vector3 p3 = route.legTo;
            float alt = route.aircraft.cruiseAltitude;
            float roll = route.aircraft.IsPlane ? 26f : 9f;
            Vector3 dirFrom = Quaternion.Euler(0f, route.legFromYaw, 0f)
                              * Vector3.forward;
            Vector3 dirTo = Quaternion.Euler(0f, route.legToYaw, 0f)
                            * Vector3.forward;
            Vector3 p1 = p0 + dirFrom * roll + Vector3.up * alt * 0.75f;
            Vector3 p2 = p3 - dirTo * roll + Vector3.up * alt * 0.75f;
            Vector3 pos = Cubic(p0, p1, p2, p3, e);
            // Profil ketinggian: datar di tengah, turun di ujung.
            float climb = Mathf.Sin(Mathf.Clamp01(e) * Mathf.PI);
            pos.y = Mathf.Max(p0.y, p3.y) +
                    alt * Mathf.Pow(climb, 0.65f) *
                    (e <= 0f || e >= 1f ? 0f : 1f);
            if (e <= 0f) pos = p0;
            if (e >= 1f) pos = p3;

            Vector3 ahead = Cubic(p0, p1, p2, p3,
                                  Mathf.Clamp01(e + 0.012f));
            ahead.y = pos.y + (Cubic(p0, p1, p2, p3,
                Mathf.Clamp01(e + 0.012f)).y - Cubic(p0, p1, p2, p3, e).y);
            Vector3 forward = ahead - pos;
            forward.y = Mathf.Clamp(forward.y, -2.2f, 2.2f);
            var tr = route.aircraft.transform;
            tr.position = pos;
            if (forward.sqrMagnitude > 0.0001f)
            {
                Quaternion look = Quaternion.LookRotation(
                    forward.normalized, Vector3.up);
                float bank = route.aircraft.IsPlane ? -7f : -4f;
                float bankAmt = Mathf.Sin(e * Mathf.PI * 2f) * bank;
                tr.rotation = look *
                    Quaternion.Euler(0f, 0f, bankAmt);
            }
        }

        static Vector3 Cubic(Vector3 p0, Vector3 p1, Vector3 p2,
                             Vector3 p3, float t)
        {
            float u = 1f - t;
            return u * u * u * p0 + 3f * u * u * t * p1 +
                   3f * u * t * t * p2 + t * t * t * p3;
        }

        // ------------------------------------------------------ muatan
        int CapacityOf(AirRoute route) =>
            route.cargoKind == AirCargoKind.ProcessedGoods
                ? Mathf.RoundToInt(route.aircraft.capacityGoods *
                      route.home.LevelCapacityMultiplier)
                : Mathf.RoundToInt(route.aircraft.capacityCash *
                      route.home.LevelCapacityMultiplier);

        /// <summary>
        /// Muat dari sekitar pangkalan sekarang: buffer sendiri dulu,
        /// lalu Warehouse/Packaging/Lab (barang) atau brankas Export
        /// Dock (tas uang) terdekat dalam radius LoadRadius.
        /// </summary>
        int LoadCargo(AirRoute route)
        {
            int capacity = CapacityOf(route);
            var baseNow = route.CurrentBase;
            int loaded = 0;
            // Muatan yang baru dibongkar di sini dikecualikan dari
            // pemuatan leg balik (lihat AirRoute.justDelivered).
            int exclude = route.justDelivered;
            int Available(int stored)
            {
                int skipped = Mathf.Min(stored, exclude);
                exclude -= skipped;
                return stored - skipped;
            }
            if (route.cargoKind == AirCargoKind.ProcessedGoods)
            {
                loaded += baseNow.TakeFromBuffer(Mathf.Min(
                    capacity - loaded,
                    Available(baseNow.StoredGoodsBuffer)));
                foreach (var b in NearestBuildings(baseNow))
                {
                    if (loaded >= capacity) break;
                    if (b is WarehouseBuilding w)
                        loaded += w.Take(GoodsKind.ProcessedGoods,
                            Mathf.Min(capacity - loaded,
                                Available(w.StoredProcessed)));
                    else if (b is PackagingAndConcealment pk &&
                             pk.StoredConcealed > 0)
                        loaded += pk.TakeConcealed(
                            Mathf.Min(capacity - loaded,
                                      Available(pk.StoredConcealed)),
                            out _, out _);
                    else if (b is ProductionBuilding p &&
                             p.outputKind == GoodsKind.ProcessedGoods)
                        loaded += p.TakeGoods(Mathf.Min(
                            capacity - loaded,
                            Available(p.StoredGoods)));
                }
            }
            else
            {
                loaded += baseNow.Vault.TakeCash(Mathf.Min(
                    capacity - loaded,
                    Available(baseNow.Vault.Stored)));
                foreach (var b in NearestBuildings(baseNow))
                {
                    if (loaded >= capacity) break;
                    if (b is ExportDock dock)
                        loaded += dock.Vault.TakeCash(Mathf.Min(
                            capacity - loaded,
                            Available(dock.Vault.Stored)));
                }
            }
            return loaded;
        }

        /// <summary>
        /// Bongkar ke penerima terdekat di tujuan; sisa masuk buffer
        /// pangkalan. False bila masih ada sisa di pesawat (buffer
        /// penuh) agar dicoba lagi, muatan tidak hilang.
        /// </summary>
        bool DeliverCargo(AirRoute route)
        {
            var baseNow = route.CurrentBase;
            int remaining = route.cargoAmount;
            if (route.cargoKind == AirCargoKind.ProcessedGoods)
            {
                foreach (var b in NearestBuildings(baseNow))
                {
                    if (remaining <= 0) break;
                    if (b is WarehouseBuilding w)
                        remaining -= w.TryStore(
                            GoodsKind.ProcessedGoods, remaining);
                    else if (b is PackagingAndConcealment pk)
                        remaining -= pk.AddInput(remaining);
                }
                if (remaining > 0)
                    remaining -= baseNow.AddToBuffer(remaining);
            }
            else
            {
                foreach (var b in NearestBuildings(baseNow))
                {
                    if (remaining <= 0) break;
                    if (b is LaunderingBuilding laundry)
                        remaining -= laundry.Vault.AddCash(remaining);
                }
                if (remaining > 0)
                    remaining -= baseNow.Vault.AddCash(remaining);
            }
            route.justDelivered += route.cargoAmount - remaining;
            route.cargoAmount = remaining;
            route.aircraft.SetCargoVisual(route.cargoKind, remaining);
            return remaining <= 0;
        }

        /// <summary>
        /// Bangunan operasional lain dalam radius muat, terdekat dulu.
        /// </summary>
        List<BuildingBase> NearestBuildings(AirBaseBuilding from)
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
        Aircraft SpawnAircraft(AirBaseBuilding home)
        {
            GameObject prefab = home.IsAirstrip
                ? cargoPlanePrefab : transportHelicopterPrefab;
            GameObject go = prefab != null
                ? Instantiate(prefab)
                : BuildFallbackAircraft(home.IsAirstrip);
            go.name = home.IsAirstrip
                ? "CargoPlane" : "TransportHelicopter";
            var aircraft = go.GetComponent<Aircraft>();
            if (aircraft == null) aircraft = go.AddComponent<Aircraft>();
            aircraft.kind = home.airKind;
            aircraft.SetCargoVisual(AirCargoKind.ProcessedGoods, 0);
            return aircraft;
        }

        /// <summary>
        /// Pesawat primitif cadangan bila prefab belum terpasang
        /// (mis. scene lama); prefab SetupTahap24 jauh lebih detail.
        /// </summary>
        static GameObject BuildFallbackAircraft(bool plane)
        {
            var root = new GameObject(plane ? "CargoPlane"
                                            : "TransportHelicopter");
            var mat = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            mat.SetColor("_BaseColor", plane
                ? new Color(0.85f, 0.80f, 0.68f)
                : new Color(0.30f, 0.42f, 0.30f));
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
            if (plane)
            {
                Part(PrimitiveType.Cylinder, new Vector3(0f, 1.6f, 0f),
                     new Vector3(2.2f, 3.6f, 2.2f),
                     new Vector3(90f, 0f, 0f));
                Part(PrimitiveType.Cube, new Vector3(0f, 2.3f, 0.2f),
                     new Vector3(8.6f, 0.22f, 1.9f), Vector3.zero);
                Part(PrimitiveType.Cube, new Vector3(0f, 2.9f, -3.6f),
                     new Vector3(0.22f, 1.9f, 1.3f), Vector3.zero);
            }
            else
            {
                Part(PrimitiveType.Sphere, new Vector3(0f, 1.7f, 0.4f),
                     new Vector3(2.6f, 2.2f, 4.2f), Vector3.zero);
                Part(PrimitiveType.Cylinder, new Vector3(0f, 2f, -2.8f),
                     new Vector3(0.55f, 2.2f, 0.55f),
                     new Vector3(90f, 0f, 0f));
                Part(PrimitiveType.Cube, new Vector3(0f, 3.1f, 0.2f),
                     new Vector3(9f, 0.12f, 0.5f), Vector3.zero);
            }
            var aircraft = root.AddComponent<Aircraft>();
            aircraft.kind = plane ? AirBaseKind.Airstrip
                                  : AirBaseKind.Helipad;
            if (!plane)
            {
                aircraft.capacityGoods = 6;
                aircraft.capacityCash = 3000;
                aircraft.cruiseSpeed = 36f;
                aircraft.cruiseAltitude = 19f;
                aircraft.fuelBase = 80;
                aircraft.fuelPerUnit = 0.9f;
            }
            return root;
        }

        /// <summary>Garis busur rute udara di peta (cyan pesawat,
        /// hijau helikopter).</summary>
        LineRenderer BuildArcLine(AirBaseBuilding home,
                                  AirBaseBuilding dest, bool plane)
        {
            if (_arcMaterial == null)
            {
                var shader = Shader.Find(
                    "Universal Render Pipeline/Unlit");
                _arcMaterial = new Material(shader);
                _arcMaterial.SetFloat("_Surface", 1f);
                _arcMaterial.SetFloat("_Blend", 0f);
                _arcMaterial.SetFloat("_ZWrite", 0f);
                _arcMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _arcMaterial.renderQueue =
                    (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            var go = new GameObject("GarisRuteUdara");
            var line = go.AddComponent<LineRenderer>();
            // Material per rute agar warna busur benar-benar tampil.
            var mat = new Material(_arcMaterial);
            mat.SetColor("_BaseColor", plane
                ? new Color(0.10f, 0.75f, 1f, 0.45f)
                : new Color(0.25f, 0.95f, 0.35f, 0.45f));
            line.sharedMaterial = mat;
            line.useWorldSpace = true;
            line.widthMultiplier = 0.3f;
            line.numCapVertices = 2;
            line.startColor = Color.white;
            line.endColor = Color.white;
            const int points = 33;
            line.positionCount = points;
            Vector3 p0 = home.PadPoint + Vector3.up * 1.2f;
            Vector3 p3 = dest.PadPoint + Vector3.up * 1.2f;
            float alt = plane ? 27f : 19f;
            for (int i = 0; i < points; i++)
            {
                float t = i / (float)(points - 1);
                Vector3 pos = Vector3.Lerp(p0, p3, t);
                pos.y += alt * Mathf.Pow(
                    Mathf.Sin(t * Mathf.PI), 0.65f);
                line.SetPosition(i, pos);
            }
            return line;
        }
    }
}
