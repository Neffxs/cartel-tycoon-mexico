using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using GameTycoon.Building;
using GameTycoon.Core;

namespace GameTycoon.Logistics
{
    /// <summary>
    /// Truk kurir fisik Tahap 7 (pengganti transfer simulasi instan).
    /// NavMeshAgent tipe "CourierTruck" (radius 0,9) terpasang di prefab;
    /// NavMesh di-rebake 120x120 dengan radius agen itu. Kemudi mengikuti
    /// jalur yang direncanakan di atas NavMesh dan divalidasi terhadap
    /// footprint bangunan (diperluas radius agen + margin) sehingga truk
    /// tidak pernah menembus bangunan/batu, termasuk saat perekaman
    /// preview edit-mode yang deterministik (Tick manual).
    ///
    /// PATCH BUG 1 (Tahap 9.x): Minimum following distance antar truk
    /// searah — truk melambat/berhenti bila truk di depan < 1,8 unit
    /// dalam satu lajur (lateral &lt; 2,2) agar tidak clipping.
    ///
    /// PATCH BUG 2 (Tahap 9.x): Pathfinding wajib 100% lewat tile jalan.
    /// AStar roadOnly=true menolak sel pasir; PlanTo menyusun rute
    /// start -> jalan terdekat -> A* jalan -> jalan terdekat tujuan ->
    /// dock. Bila tidak ada jalan tersambung, PlanTo return false dan
    /// job dibatalkan (truk tetap idle, tidak spawn rute liar).
    ///
    /// Rantai otomatis:
    /// Farm RawCrops -> Lab (refine) / Warehouse (buffer saat Lab antre),
    /// Warehouse RawCrops -> Lab,
    /// Lab ProcessedGoods -> Warehouse (buffer) -> ExportDock
    /// (DirtyCash besar; langsung ke ExportDock hanya bila tidak ada
    /// Warehouse / buffer ProcessedGoods penuh).
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class CourierVehicle : MonoBehaviour
    {
        /// <summary>ID tipe agen CourierTruck di ProjectSettings/NavMeshAreas.</summary>
        public const int CourierAgentTypeId = 987654321;
        public const float AgentRadius = 1.3f; // radius avoidance lebih lebar (peta 800)

        [Header("Kurir")]
        public int cargoCapacity = 5;
        public float speed = 9.1f; // 7 x 1,3 (Fase A peta 1200)
        public float turnSpeed = 130f; // derajat/detik (angularSpeed agen)
        [Tooltip("Ambil RawCrops bila stok sumber minimal segini.")]
        public int rawPickupThreshold = 4;
        public Transform[] wheels;
        public float wheelRadius = 0.42f;
        public ParticleSystem dust;
        public Transform cargoRoot;
        [Header("Konvoi Uang (Tahap 18)")]
        [Tooltip("Varian Van Uang Lapis Baja: khusus jemput tas uang " +
                 "brankas -> Laundromat, kapasitas uang besar.")]
        public bool isArmoredCashVan = false;
        [Tooltip("Kapasitas tas DirtyCash fisik (dolar) sekali jalan.")]
        public int cashCapacity = 1500;
        [Tooltip("Visual tumpukan tas uang di bak (muatan CashBags).")]
        public Transform cashCargoRoot;
        [Tooltip("Visual bodi untuk tilt saat belok (ModelVisual).")]
        public Transform bodyVisual;
        public float acceleration = 7f;
        public float maxBodyTilt = 7f;
        [Header("Lampu & roda (Tahap 8)")]
        public Light[] headlights;
        public Renderer[] brakeLightRenderers;
        public Material brakeLightOn;
        public Material brakeLightOff;
        /// <summary>Muatan efektif (riset cargo beds + convoy).</summary>
        public int EffectiveCargoCapacity => cargoCapacity +
            (ResearchTreeManager.Instance != null
                ? ResearchTreeManager.Instance.CourierCapacityBonus : 0) +
            // Tahap 51: kompartemen rahasia garasi armada.
            (GlobalTradeSystem.Instance != null
                ? GlobalTradeSystem.Instance
                      .CompartmentCapacityBonus : 0);
        /// <summary>Pengali kecepatan riset Turbo Diesel/Convoy +
        /// letnan Logistician bertugas (Tahap 12).</summary>
        public float ResearchSpeedMultiplier =>
            (ResearchTreeManager.Instance != null
                ? ResearchTreeManager.Instance.CourierSpeedMultiplier : 1f) *
            (LieutenantSystem.Instance != null
                ? LieutenantSystem.Instance.CourierSpeedMultiplier : 1f) *
            // Tahap 51: mesin cepat garasi armada.
            (GlobalTradeSystem.Instance != null
                ? GlobalTradeSystem.Instance.FleetSpeedMultiplier : 1f);
        public float CurrentSpeed => _currentSpeed;
        public bool Braking { get; private set; }
        public float RoadSpeedMultiplier { get; private set; } = 1f;

        public enum State { Idle, ToPickup, Loading, ToDropoff, Unloading }
        public State CurrentState { get; private set; } = State.Idle;
        public GoodsKind CargoKind { get; private set; } = GoodsKind.None;
        public int CargoAmount { get; private set; }
        /// <summary>Rating penyamaran muatan 0-100 (Tahap 17).</summary>
        public int CargoRating { get; private set; }
        /// <summary>Cover komoditas legal muatan (Tahap 17).</summary>
        public CoverKind CargoCover { get; private set; } = CoverKind.None;
        public int TripsCompleted { get; private set; }
        public int RawDelivered { get; private set; }
        public int ProcessedDelivered { get; private set; }
        /// <summary>Tas DirtyCash dijemput / diantar (Tahap 18, dolar).</summary>
        public int CashCollected { get; private set; }
        public int CashDelivered { get; private set; }
        public int CashTrips { get; private set; }
        public float DistanceTravelled { get; private set; }
        public string StatusText { get; private set; } = "menunggu tugas";
        /// <summary>Sumber/tujuan tugas berjalan (inspector Tahap 22).</summary>
        public BuildingBase JobSource => _source;
        public BuildingBase JobDest => _dest;

        NavMeshAgent _agent;
        BuildingBase _source, _dest;
        GoodsKind _jobKind = GoodsKind.None;
        int _plannedAmount;
        bool _destReserved;
        readonly List<Vector3> _path = new List<Vector3>();
        int _pathIndex;
        float _waitTimer;
        float _idleTimer;
        bool _moving;
        float _currentSpeed;
        float _prevYaw;
        float _bodyRoll;

        // Reservasi antar-kurir agar dua truk tidak berebut stok/tujuan sama.
        static readonly Dictionary<int, int> ReservedPickup = new Dictionary<int, int>();
        static readonly Dictionary<int, int> ReservedLabInput = new Dictionary<int, int>();
        static int _activeRawToLab;

        // ============================================================ BUG 1
        // Daftar statis semua truk aktif (untuk following distance).
        static readonly List<CourierVehicle> ActiveTrucks =
            new List<CourierVehicle>();
        // Jarak minimum (unit dunia) sebelum truk berhenti total.
        const float MinStopDistance = 1.8f;
        // Jarak mulai melambat.
        const float SlowDownDistance = 4.5f;
        // Lebar lajur (lateral) yang dianggap "satu lajur".
        const float SameLaneLateral = 2.2f;

        void Awake()
        {
            EnsureAgent();
            if (!ActiveTrucks.Contains(this)) ActiveTrucks.Add(this);
        }

        void OnDestroy() => ActiveTrucks.Remove(this);

        /// <summary>
        /// BUG 1 FIX: jarak ke truk terdekat di depan yang searah & satu
        /// lajur. Return float.MaxValue bila tidak ada truk menghalangi.
        /// </summary>
        float CheckAheadDistance()
        {
            Vector3 pos = transform.position;
            Vector3 fwd = transform.forward;
            float minDist = float.MaxValue;
            for (int i = 0; i < ActiveTrucks.Count; i++)
            {
                CourierVehicle other = ActiveTrucks[i];
                if (other == null || other == this) continue;
                if (!other._moving) continue;                       // abaikan truk parkir
                if (Vector3.Dot(fwd, other.transform.forward) < 0.3f)
                    continue;                                       // hanya searah
                Vector3 toOther = other.transform.position - pos;
                toOther.y = 0f;
                float along = Vector3.Dot(toOther, fwd);
                if (along <= 0.5f || along > SlowDownDistance + 2.5f) continue;
                float lateral = (toOther - fwd * along).magnitude;
                if (lateral < SameLaneLateral)
                    minDist = Mathf.Min(minDist, along);
            }
            return minDist;
        }

        public void EnsureAgent()
        {
            if (_agent == null) _agent = GetComponent<NavMeshAgent>();
            if (_agent != null)
            {
                _agent.agentTypeID = CourierAgentTypeId;
                _agent.radius = AgentRadius;
                _agent.height = 2.4f;
                _agent.speed = speed;
                _agent.angularSpeed = 130f;
                _agent.acceleration = acceleration; // 7
                _agent.avoidancePriority = 50;
                _agent.stoppingDistance = 0.4f;
                _agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
                // Kemudi manual mengikuti jalur terencana; agen menjaga
                // registrasi radius/avoidance di NavMesh saat play mode.
                _agent.updatePosition = false;
                _agent.updateRotation = false;
            }
            if (bodyVisual == null) bodyVisual = transform.Find("ModelVisual");
            UpdateCargoVisual();
        }

        // ============================================================ tick utama
        /// <summary>Majukan kurir. Dipanggil CourierFleet (play & preview).</summary>
        public void Tick(float dt, IReadOnlyList<BuildingBase> buildings)
        {
            EnsureAgent();
            // Bangunan sumber/tujuan bisa hilang (mis. LoadGame):
            // batalkan tugas, muatan dipertahankan untuk tujuan baru.
            if (CurrentState != State.Idle &&
                (_source == null || _dest == null))
                ResetJob(keepCargo: true);
            // Tahap 22: sumber/tujuan di-Pause di tengah jalan —
            // jemput dibatalkan; muatan yang sudah di bak menunggu
            // tujuan aktif lain (tidak dibongkar ke gedung Pause).
            if ((CurrentState == State.ToPickup ||
                 CurrentState == State.Loading) &&
                _source != null && _source.IsPaused)
                ResetJob(keepCargo: false);
            else if ((CurrentState == State.ToDropoff ||
                      CurrentState == State.Unloading) &&
                     _dest != null && _dest.IsPaused)
                ResetJob(keepCargo: true);
            _moving = false;
            switch (CurrentState)
            {
                case State.Idle:
                    _idleTimer += dt;
                    if (CargoAmount > 0) TryStartDropoffOnly(buildings);
                    else if (_idleTimer > 0.25f) TryFindJob(buildings);
                    break;
                case State.ToPickup:
                    if (FollowPath(dt)) { CurrentState = State.Loading; _waitTimer = 0.7f; }
                    break;
                case State.Loading:
                    _waitTimer -= dt;
                    if (_waitTimer <= 0f) DoPickup(buildings);
                    break;
                case State.ToDropoff:
                    if (FollowPath(dt)) { CurrentState = State.Unloading; _waitTimer = 0.7f; }
                    break;
                case State.Unloading:
                    _waitTimer -= dt;
                    if (_waitTimer <= 0f) DoDropoff();
                    break;
            }
            if (!_moving)
            {
                _currentSpeed = Mathf.MoveTowards(_currentSpeed, 0f, acceleration * dt);
                _bodyRoll = Mathf.Lerp(_bodyRoll, 0f, 1f - Mathf.Exp(-6f * dt));
                if (bodyVisual != null)
                    bodyVisual.localRotation = Quaternion.Euler(0f, 0f, _bodyRoll);
                _prevYaw = transform.eulerAngles.y;
            }
            GroundWheels();
            UpdateLights(dt);
            AnimateWheelsAndDust(dt);
            if (_agent != null && Application.isPlaying && _agent.isOnNavMesh)
                _agent.nextPosition = transform.position;
        }

        // ============================================================ cari tugas
        void TryFindJob(IReadOnlyList<BuildingBase> buildings)
        {
            var farms = new List<ProductionBuilding>();
            var labs = new List<ProductionBuilding>();
            var warehouses = new List<WarehouseBuilding>();
            var packers = new List<PackagingAndConcealment>();
            var laundries = new List<LaunderingBuilding>();
            ExportDock export = null;
            foreach (BuildingBase b in buildings)
            {
                if (b == null || !b.IsOperational) continue;
                if (b is ProductionBuilding p)
                {
                    if (p.inputKind == GoodsKind.None) farms.Add(p); else labs.Add(p);
                }
                else if (b is WarehouseBuilding w) warehouses.Add(w);
                else if (b is PackagingAndConcealment pk) packers.Add(pk);
                else if (b is LaunderingBuilding l) laundries.Add(l);
                else if (b is ExportDock e &&
                         (export == null || BetterPriority(e, export)))
                    export = e;
            }
            // Tahap 22: prioritas inspector mengatur urutan rute —
            // TINGGI dilayani dulu, RENDAH terakhir; seri = terdekat.
            // Bangunan Pause sudah tersaring IsOperational di atas.
            SortByPriority(farms);
            SortByPriority(labs);
            SortByPriority(warehouses);
            SortByPriority(packers);
            SortByPriority(laundries);

            // Tahap 18: Van Uang Lapis Baja khusus konvoi tas uang
            // brankas -> Laundromat, tidak mengambil tugas barang.
            if (isArmoredCashVan)
            {
                TryCashJob(buildings, laundries);
                return;
            }

            // 1) ProcessedGoods (nilai tertinggi, prioritas).
            //    Tahap 17: bila ada bangunan Packaging, barang WAJIB
            //    dikemas dulu jadi ConcealedGoods sebelum ke Export
            //    Dock (checkpoint); Lab/Warehouse -> Packaging, lalu
            //    Packaging -> ExportDock. Tanpa Packaging, rantai lama
            //    tetap jalan tetapi kiriman tanpa samaran berating
            //    rendah di checkpoint (risiko sita + Heat besar).
            PackagingAndConcealment packer = null;
            foreach (PackagingAndConcealment pk in packers)
                if (pk.InputFreeSpace >= 1 &&
                    (packer == null ||
                     (int)pk.Priority > (int)packer.Priority ||
                     (pk.Priority == packer.Priority &&
                      pk.InputFreeSpace > packer.InputFreeSpace)))
                    packer = pk;

            // Tahap 18: brankas Export Dock penuh = ekspor berhenti,
            // kiriman tersamar menunggu di Packaging sampai konvoi
            // uang mengosongkan brankas.
            bool exportOpen = export != null && !export.Vault.IsFull;
            if (exportOpen)
                foreach (PackagingAndConcealment pk in packers)
                    if (Available(pk, pk.StoredConcealed) >= 1)
                    { StartJob(pk, export, GoodsKind.ConcealedGoods, buildings); return; }

            // Tahap 18: jemput tas uang brankas yang mencapai ambang
            // dan antar ke Laundromat (kurir biasa ikut membantu van).
            if (TryCashJob(buildings, laundries)) return;

            if (packers.Count > 0)
            {
                if (packer != null)
                {
                    foreach (WarehouseBuilding w in warehouses)
                        if (Available(w, w.StoredProcessed) >= 1)
                        { StartJob(w, packer, GoodsKind.ProcessedGoods, buildings); return; }
                    foreach (ProductionBuilding lab in labs)
                        if (Available(lab, lab.StoredGoods) >= 1)
                        { StartJob(lab, packer, GoodsKind.ProcessedGoods, buildings); return; }
                }
                else
                {
                    // Input Packaging penuh: Lab -> Warehouse buffer dulu.
                    foreach (ProductionBuilding lab in labs)
                    {
                        if (Available(lab, lab.StoredGoods) < 1) continue;
                        foreach (WarehouseBuilding w in warehouses)
                            if (w.FreeSpaceOf(GoodsKind.ProcessedGoods) >= 1)
                            { StartJob(lab, w, GoodsKind.ProcessedGoods, buildings); return; }
                    }
                }
            }
            else if (export != null)
            {
                if (exportOpen)
                    foreach (WarehouseBuilding w in warehouses)
                        if (Available(w, w.StoredProcessed) >= 1)
                        { StartJob(w, export, GoodsKind.ProcessedGoods, buildings); return; }
                foreach (ProductionBuilding lab in labs)
                {
                    if (Available(lab, lab.StoredGoods) < 1) continue;
                    WarehouseBuilding buffer = null;
                    foreach (WarehouseBuilding w in warehouses)
                        if (w.FreeSpaceOf(GoodsKind.ProcessedGoods) >= 1)
                        { buffer = w; break; }
                    // Brankas penuh tanpa buffer: barang menunggu di Lab.
                    if (buffer == null && !exportOpen) continue;
                    StartJob(lab, buffer != null ? (BuildingBase)buffer : export,
                             GoodsKind.ProcessedGoods, buildings);
                    return;
                }
            }

            // 2) RawCrops Farm -> Lab (refine), atau -> Warehouse (buffer)
            //    bila input Lab penuh/tereservasi atau kurir lain sudah
            //    dalam perjalanan Raw->Lab dan stok Farm melimpah.
            foreach (ProductionBuilding farm in farms)
            {
                int avail = Available(farm, farm.StoredGoods);
                if (avail < rawPickupThreshold) continue;
                ProductionBuilding lab = BestLab(labs);
                bool labReady = lab != null &&
                    lab.InputFreeSpace - Reserved(ReservedLabInput, lab) >= rawPickupThreshold;
                // Lab sedang punya antrean bahan: alihkan ke buffer gudang
                // agar Farm tidak menumpuk dan gudang jadi hub regional.
                bool labBusy = lab != null && lab.StoredInput >= rawPickupThreshold;
                if (labReady && _activeRawToLab == 0 && !labBusy)
                { StartJob(farm, lab, GoodsKind.RawCrops, buildings); return; }
                if (warehouses.Count > 0 && (!labReady || labBusy || _activeRawToLab > 0))
                {
                    WarehouseBuilding w = warehouses[0];
                    if (w.FreeSpaceOf(GoodsKind.RawCrops) >= rawPickupThreshold)
                    { StartJob(farm, w, GoodsKind.RawCrops, buildings); return; }
                }
                if (labReady)
                { StartJob(farm, lab, GoodsKind.RawCrops, buildings); return; }
            }

            // 3) RawCrops Warehouse -> Lab.
            ProductionBuilding lab2 = BestLab(labs);
            if (lab2 != null &&
                lab2.InputFreeSpace - Reserved(ReservedLabInput, lab2) >= rawPickupThreshold)
            {
                foreach (WarehouseBuilding w in warehouses)
                    if (Available(w, w.StoredRaw) >= rawPickupThreshold)
                    { StartJob(w, lab2, GoodsKind.RawCrops, buildings); return; }
            }

            // 4) ProcessedGoods Lab -> Warehouse bila belum ada
            //    ExportDock dan belum ada Packaging (Tahap 17).
            if (export == null && packers.Count == 0 && warehouses.Count > 0)
                foreach (ProductionBuilding lab in labs)
                    if (Available(lab, lab.StoredGoods) >= 1 &&
                        warehouses[0].FreeSpaceOf(GoodsKind.ProcessedGoods) >= 1)
                    { StartJob(lab, warehouses[0], GoodsKind.ProcessedGoods, buildings); return; }
        }

        /// <summary>
        /// Tahap 18: cari brankas sumber (bukan Laundromat) yang isinya
        /// mencapai ambang jemput dan Laundromat tujuan yang brankasnya
        /// masih muat, lalu mulai trip konvoi tas uang. True bila job
        /// dimulai. Reservasi pickup mencegah dua kendaraan berebut
        /// tas yang sama.
        /// </summary>
        bool TryCashJob(IReadOnlyList<BuildingBase> buildings,
                        List<LaunderingBuilding> laundries)
        {
            if (laundries.Count == 0) return false;
            LaunderingBuilding dest = null;
            foreach (LaunderingBuilding l in laundries)
                if (l.Vault.FreeSpace > 0 &&
                    (dest == null ||
                     (int)l.Priority > (int)dest.Priority ||
                     (l.Priority == dest.Priority &&
                      l.Vault.FreeSpace > dest.Vault.FreeSpace)))
                    dest = l;
            if (dest == null) return false;

            BuildingBase source = null;
            int bestAvailable = 0;
            foreach (BuildingBase b in buildings)
            {
                if (b == null || !b.IsOperational ||
                    b is LaunderingBuilding) continue;
                var vault = b.GetComponent<CashVault>();
                if (vault == null || !vault.NeedsCollection) continue;
                int available = vault.Stored - Reserved(ReservedPickup, b);
                // Minimal satu tas ($500) bebas reservasi agar trip
                // konvoi tidak berangkat hampir kosong. Tahap 22:
                // brankas prioritas TINGGI dijemput lebih dulu.
                if (available >= 500 &&
                    (source == null ||
                     (int)b.Priority > (int)source.Priority ||
                     (b.Priority == source.Priority &&
                      available > bestAvailable)))
                {
                    source = b;
                    bestAvailable = available;
                }
            }
            if (source == null) return false;
            StartJob(source, dest, GoodsKind.CashBags, buildings);
            return CurrentState == State.ToPickup;
        }

        void TryStartDropoffOnly(IReadOnlyList<BuildingBase> buildings)
        {
            // Sisa muatan (tujuan tadi penuh): cari tujuan baru untuk cargo.
            // Lintasan 0 khusus ProcessedGoods: Packaging dulu
            // (Tahap 17, wajib dikemas), baru tujuan lain.
            // Tahap 22: tujuan prioritas TINGGI dicoba lebih dulu.
            var ordered = new List<BuildingBase>(buildings);
            SortByPriority(ordered);
            for (int pass = 0; pass < 2; pass++)
            foreach (BuildingBase b in ordered)
            {
                if (b == null || !b.IsOperational) continue;
                bool ok = false;
                if (CargoKind == GoodsKind.CashBags)
                    // Sisa tas uang: Laundromat yang brankasnya muat.
                    ok = pass == 1 && b is LaunderingBuilding lb &&
                         lb.Vault.FreeSpace > 0;
                else if (CargoKind == GoodsKind.ConcealedGoods)
                    ok = pass == 1 && b is ExportDock ed && !ed.Vault.IsFull;
                else if (CargoKind == GoodsKind.ProcessedGoods)
                    ok = pass == 0
                        ? b is PackagingAndConcealment pk && pk.InputFreeSpace > 0
                        : (b is ExportDock ed2 && !ed2.Vault.IsFull) ||
                          (b is WarehouseBuilding w &&
                           w.FreeSpaceOf(GoodsKind.ProcessedGoods) > 0);
                else if (CargoKind == GoodsKind.RawCrops)
                    ok = pass == 1 &&
                         ((b is ProductionBuilding p && p.inputKind == GoodsKind.RawCrops &&
                           p.InputFreeSpace > 0) ||
                          (b is WarehouseBuilding w2 &&
                           w2.FreeSpaceOf(GoodsKind.RawCrops) > 0));
                if (!ok) continue;

                // === BUG 2 FIX: tujuan sisa hanya dipilih bila terjangkau jalan ===
                if (!PlanTo(b.DockPoint(transform.position, buildings), buildings))
                    continue;
                // === END BUG 2 FIX ===

                _dest = b;
                _jobKind = CargoKind;
                CurrentState = State.ToDropoff;
                StatusText = "antar sisa " + CargoKind + " ke " + b.buildingName;
                return;
            }
        }

        void StartJob(BuildingBase source, BuildingBase dest, GoodsKind kind,
                      IReadOnlyList<BuildingBase> buildings)
        {
            // === BUG 2 FIX: wajib ada jalan tersambung source <-> dest ===
            var blocked = BuildBlockedList(buildings);
            Vector3 sourceDock = source.DockPoint(transform.position, buildings);
            Vector3 destDock   = dest.DockPoint(sourceDock, buildings);

            // 1) Harus bisa sampai ke sumber (rute jalan atau kaki pendek).
            if (!PlanTo(sourceDock, buildings))
            {
                Debug.Log("[Courier] Sumber tidak terjangkau jalan: " +
                          source.buildingName);
                return;
            }
            // 2) Sumber dan tujuan harus terkoneksi oleh tile jalan yang
            //    sama (A* roadOnly). Bila tidak, batalkan job sekarang.
            if (!IsRoadConnected(sourceDock, destDock, blocked))
            {
                Debug.Log("[Courier] Tujuan tidak terhubung jalan: " +
                          dest.buildingName);
                return;
            }
            // === END BUG 2 FIX ===

            _source = source;
            _dest = dest;
            _jobKind = kind;
            // Tahap 18: muatan tas uang dihitung dolar, bukan unit.
            _plannedAmount = kind == GoodsKind.CashBags
                ? cashCapacity : EffectiveCargoCapacity;
            AddReserved(ReservedPickup, source, _plannedAmount);
            if (dest is ProductionBuilding lab && kind == GoodsKind.RawCrops)
            {
                AddReserved(ReservedLabInput, lab, _plannedAmount);
                _activeRawToLab++;
                _destReserved = true;
            }
            CurrentState = State.ToPickup;
            _idleTimer = 0f;
            StatusText = "ambil " + kind + " di " + source.buildingName +
                         " -> " + dest.buildingName;
        }

        void DoPickup(IReadOnlyList<BuildingBase> buildings)
        {
            AddReserved(ReservedPickup, _source, -_plannedAmount);
            int taken = 0;
            CargoRating = 0;
            CargoCover = CoverKind.None;
            if (_jobKind == GoodsKind.CashBags)
            {
                // Tahap 18: angkat tas uang fisik dari brankas sumber.
                var vault = _source.GetComponent<CashVault>();
                taken = vault != null ? vault.TakeCash(cashCapacity) : 0;
                if (taken > 0)
                {
                    CashCollected += taken;
                    if (CashConvoySystem.Instance != null)
                        CashConvoySystem.Instance.NotifyPickup(taken);
                }
            }
            else if (_source is PackagingAndConcealment pk)
            {
                taken = pk.TakeConcealed(EffectiveCargoCapacity,
                                         out int rating, out CoverKind cover);
                if (taken > 0) AssignCargoConcealment(taken, rating, cover);
            }
            else if (_source is ProductionBuilding p) taken = p.TakeGoods(EffectiveCargoCapacity);
            else if (_source is WarehouseBuilding w) taken = w.Take(_jobKind, EffectiveCargoCapacity);
            if (taken > 0 && _jobKind == GoodsKind.ProcessedGoods &&
                !(_source is PackagingAndConcealment))
                CargoRating = Mathf.Min(98,
                    ConcealmentSystem.UnpackedRating +
                    (GlobalTradeSystem.Instance != null
                        ? GlobalTradeSystem.Instance
                              .CompartmentRatingBonus : 0));

            if (taken <= 0)
            {
                ReleaseDestReservation();
                CurrentState = State.Idle;
                StatusText = "stok kosong, menunggu tugas";
                return;
            }
            CargoKind = _jobKind;
            CargoAmount = taken;
            UpdateCargoVisual();

            // === BUG 2 FIX: jangan pindah state bila jalur ke tujuan hilang ===
            if (!PlanTo(_dest.DockPoint(transform.position, buildings), buildings))
            {
                CurrentState = State.Idle;
                StatusText = "tujuan tidak terhubung, menunggu";
                return;
            }
            // === END BUG 2 FIX ===

            CurrentState = State.ToDropoff;
            StatusText = "antar " + taken + " " + CargoKind + " ke " + _dest.buildingName;
        }

        /// <summary>Tahap 21: ubah teks status (pos pemeriksaan).</summary>
        public void SetStatusText(string text) => StatusText = text;

        /// <summary>
        /// Tahap 21: sita sebagian/seluruh muatan di pos
        /// pemeriksaan. Return jumlah yang benar-benar disita.
        /// Sisa muatan tetap diantar ke tujuan seperti biasa.
        /// </summary>
        public int ConfiscateCargo(int amount)
        {
            int seized = Mathf.Clamp(amount, 0, CargoAmount);
            if (seized <= 0) return 0;
            CargoAmount -= seized;
            if (CargoAmount <= 0)
            {
                CargoAmount = 0;
                CargoKind = GoodsKind.None;
                CargoRating = 0;
                CargoCover = CoverKind.None;
            }
            UpdateCargoVisual();
            return seized;
        }

        /// <summary>
        /// Khusus perekam preview Tahap 21: beri muatan + rute
        /// antar ke bangunan tujuan agar kurir benar-benar
        /// melewati pos pemeriksaan di jalan. Game normal memakai
        /// rantai tugas otomatis TryFindJob/DoPickup.
        /// </summary>
        public bool ForceCargoRouteForPreview(
            BuildingBase dest, IReadOnlyList<BuildingBase> buildings,
            GoodsKind kind, int amount, int rating, CoverKind cover)
        {
            if (dest == null) return false;
            ResetJob(keepCargo: false);
            _source = dest;
            _dest = dest;
            _jobKind = kind;
            CargoKind = kind;
            CargoAmount = amount;
            CargoRating = rating;
            CargoCover = cover;
            UpdateCargoVisual();
            if (!PlanTo(dest.DockPoint(transform.position, buildings),
                        buildings))
            {
                ResetJob(keepCargo: false);
                return false;
            }
            CurrentState = State.ToDropoff;
            StatusText = "antar " + amount + " " + kind + " ke " +
                         dest.buildingName;
            return true;
        }

        int AssignCargoConcealment(int taken, int rating, CoverKind cover)
        {
            // Tahap 51: kompartemen rahasia menaikkan rating.
            CargoRating = Mathf.Min(98, rating +
                (GlobalTradeSystem.Instance != null
                    ? GlobalTradeSystem.Instance
                          .CompartmentRatingBonus : 0));
            CargoCover = cover;
            return taken;
        }

        void DoDropoff()
        {
            int accepted = 0;
            int lostToSeizure = 0;
            bool cargoCleared = false; // kiriman ekspor: sita = hilang
            if (_dest is LaunderingBuilding laundry &&
                     CargoKind == GoodsKind.CashBags)
            {
                // Tahap 18: tas uang masuk brankas Laundromat; sisa
                // yang tidak muat tetap di kendaraan.
                accepted = laundry.Vault.AddCash(CargoAmount);
                if (accepted > 0)
                {
                    CashDelivered += accepted;
                    bool complete = accepted >= CargoAmount;
                    if (complete) CashTrips++;
                    if (CashConvoySystem.Instance != null)
                        CashConvoySystem.Instance.NotifyDelivered(
                            accepted, complete);
                    StatusText = "tas uang $" + accepted +
                                 " tiba di brankas " +
                                 laundry.buildingName;
                }
            }
            else if (_dest is ProductionBuilding lab)
                accepted = lab.AddInput(CargoKind, CargoAmount);
            else if (_dest is PackagingAndConcealment pk &&
                     CargoKind == GoodsKind.ProcessedGoods)
                accepted = pk.AddInput(CargoAmount);
            else if (_dest is WarehouseBuilding w)
                accepted = w.TryStore(CargoKind, CargoAmount);
            else if (_dest is ExportDock e &&
                     (CargoKind == GoodsKind.ProcessedGoods ||
                      CargoKind == GoodsKind.ConcealedGoods))
            {
                // Checkpoint Tahap 17: rating muatan menentukan
                // lolos/sita; yang disita tidak kembali ke truk.
                accepted = e.DeliverShipment(CargoAmount, CargoRating,
                                             CargoCover,
                                             out int seized, out int earned);
                // Tahap 18: unit yang hasilnya tidak muat di brankas
                // tetap di truk (bukan hilang); yang disita hilang.
                lostToSeizure = seized;
                cargoCleared = accepted + seized >= CargoAmount;
                StatusText = seized > 0
                    ? "DISITA " + seized + " unit di checkpoint! Terjual " +
                      accepted + " ($" + earned + " ke brankas)"
                    : accepted > 0
                        ? "LOLOS checkpoint: terjual " + accepted +
                          " ($" + earned + " tas uang di brankas)"
                        : "BRANKAS PENUH: ekspor berhenti, menunggu konvoi";
            }
            ReleaseDestReservation();

            if (CargoKind == GoodsKind.RawCrops) RawDelivered += accepted;
            else if (CargoKind == GoodsKind.ProcessedGoods ||
                     CargoKind == GoodsKind.ConcealedGoods)
                ProcessedDelivered += accepted;
            CargoAmount = cargoCleared
                ? 0 : CargoAmount - accepted - lostToSeizure;
            if (CargoAmount <= 0)
            {
                CargoAmount = 0;
                CargoKind = GoodsKind.None;
                CargoRating = 0;
                CargoCover = CoverKind.None;
                TripsCompleted++;
                // Tahap 44: pengiriman benar-benar diterima
                // tujuan = progres misi harian pengiriman.
                if (accepted > 0 &&
                    DailyQuestManager.Instance != null)
                    DailyQuestManager.Instance
                        .NotifyDeliveryCompleted();
                if (!cargoCleared) StatusText = "menunggu tugas";
            }
            else StatusText = "tujuan penuh, sisa " + CargoAmount + " " + CargoKind;
            UpdateCargoVisual();
            CurrentState = State.Idle;
            _idleTimer = 0f;
        }

        void ReleaseDestReservation()
        {
            if (!_destReserved) return;
            _destReserved = false;
            if (_dest is ProductionBuilding lab)
                AddReserved(ReservedLabInput, lab, -_plannedAmount);
            _activeRawToLab = Mathf.Max(0, _activeRawToLab - 1);
        }

        /// <summary>
        /// Batalkan tugas berjalan dan kembali Idle (dipakai saat
        /// LoadGame memulihkan truk: bangunan lama dihancurkan, jadi
        /// referensi sumber/tujuan lama tidak boleh dipakai lagi).
        /// </summary>
        public void ResetJob(bool keepCargo = false)
        {
            if (CurrentState == State.ToPickup ||
                CurrentState == State.Loading)
                AddReserved(ReservedPickup, _source, -_plannedAmount);
            ReleaseDestReservation();
            _source = null;
            _dest = null;
            _path.Clear();
            _pathIndex = 0;
            if (!keepCargo)
            {
                CargoAmount = 0;
                CargoKind = GoodsKind.None;
                CargoRating = 0;
                CargoCover = CoverKind.None;
                UpdateCargoVisual();
            }
            CurrentState = State.Idle;
            _idleTimer = 0f;
            StatusText = "menunggu tugas";
        }

        ProductionBuilding BestLab(List<ProductionBuilding> labs)
        {
            ProductionBuilding best = null;
            foreach (ProductionBuilding lab in labs)
                if (best == null ||
                    (int)lab.Priority > (int)best.Priority ||
                    (lab.Priority == best.Priority &&
                     lab.InputFreeSpace > best.InputFreeSpace))
                    best = lab;
            return best;
        }

        /// <summary>
        /// Tahap 22: urutkan kandidat rute kurir — prioritas TINGGI
        /// dulu, RENDAH terakhir; prioritas sama = terdekat dari truk.
        /// </summary>
        void SortByPriority<T>(List<T> list) where T : BuildingBase
        {
            Vector3 from = transform.position;
            list.Sort((a, b) =>
            {
                int byPriority = ((int)b.Priority).CompareTo((int)a.Priority);
                if (byPriority != 0) return byPriority;
                return Vector3.Distance(from, a.transform.position)
                    .CompareTo(Vector3.Distance(from, b.transform.position));
            });
        }

        /// <summary>True bila a mengalahkan b (prioritas, lalu jarak).</summary>
        bool BetterPriority(BuildingBase a, BuildingBase b)
        {
            if ((int)a.Priority != (int)b.Priority)
                return (int)a.Priority > (int)b.Priority;
            return Vector3.Distance(transform.position, a.transform.position) <
                   Vector3.Distance(transform.position, b.transform.position);
        }

        static int Reserved(Dictionary<int, int> map, BuildingBase b) =>
            b != null && map.TryGetValue(b.GetInstanceID(), out int v) ? v : 0;

        static int Available(BuildingBase b, int stored) =>
            stored - Reserved(ReservedPickup, b);

        static void AddReserved(Dictionary<int, int> map, BuildingBase b, int delta)
        {
            if (b == null) return;
            int id = b.GetInstanceID();
            map[id] = Mathf.Max(0, Reserved(map, b) + delta);
        }

        // ============================================================ gerak & jalur
        bool FollowPath(float dt)
        {
            if (_pathIndex >= _path.Count) return true;
            Vector3 target = _path[_pathIndex];
            Vector3 pos = transform.position;
            Vector3 to = target - pos;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.35f) { _pathIndex++; return _pathIndex >= _path.Count; }

            Vector3 dir = to / dist;
            Quaternion want = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(
                transform.rotation, want, 130f * dt);
            // Pelan saat berbelok tajam agar tidak menyapu bangunan.
            float align = Vector3.Dot(transform.forward, dir);
            RoadSpeedMultiplier = RoadNetwork.SpeedMultiplierAt(pos);
            float desiredSpeed = speed * RoadSpeedMultiplier *
                                 ResearchSpeedMultiplier *
                                 Mathf.Clamp(align, 0.25f, 1f);
            // Tahap 33: badai pasir gurun memperlambat kendaraan
            // -30% (x0,70 saat badai penuh, ramp halus).
            desiredSpeed *=
                DayNightCycleManager.CurrentVehicleSpeedMultiplier;
            // Tahap 20: respons teror nasional memperlambat kurir —
            // blokade helikopter DEA 20%, dekat SWAT 55%, patroli 80%.
            if (TerrorResponseSystem.Instance != null)
                desiredSpeed *= TerrorResponseSystem.Instance
                    .BlockadeSpeedFactorAt(pos);
            // Tahap 21: pos pemeriksaan jalan raya menghentikan
            // kurir bermuatan untuk diperiksa (rating penyamaran
            // + status suap menentukan lolos/sita/penyergapan).
            if (PoliceCheckpointSystem.Instance != null &&
                PoliceCheckpointSystem.Instance.TryHoldCourier(this, dt))
                desiredSpeed = 0f;

            // === BUG 1 FIX: following distance ===
            float aheadDist = CheckAheadDistance();
            if (aheadDist < SlowDownDistance)
            {
                // Melambat proporsional saat mendekat.
                float factor = Mathf.Clamp01(
                    (aheadDist - MinStopDistance) /
                    (SlowDownDistance - MinStopDistance));
                desiredSpeed *= factor;
                if (aheadDist < MinStopDistance) desiredSpeed = 0f;
            }
            // === END BUG 1 FIX ===

            // Akselerasi halus 7 unit/dtk^2 (sesuai NavMeshAgent).
            _currentSpeed = Mathf.MoveTowards(_currentSpeed, desiredSpeed,
                                              acceleration * dt);
            float step = Mathf.Min(dist, _currentSpeed * dt);
            transform.position = pos + dir * step;
            // Tahap 26: lalu lintas berat mengauskan tile jalan yang
            // dilintasi (0,2% per unit; rute sibuk turun ke bawah
            // 50% sesudah ratusan lintasan lalu kurir melambat).
            if (step > 0f) RoadNetwork.WearAt(pos, step * 0.2f);
            // Body tilt: bodi miring melawan arah belok sebanding laju yaw.
            float yaw = transform.eulerAngles.y;
            float yawRate = dt > 0f ? Mathf.DeltaAngle(_prevYaw, yaw) / dt : 0f;
            _prevYaw = yaw;
            float targetRoll = Mathf.Clamp(-yawRate * 0.055f,
                                           -maxBodyTilt, maxBodyTilt);
            _bodyRoll = Mathf.Lerp(_bodyRoll, targetRoll,
                                   1f - Mathf.Exp(-6f * dt));
            if (bodyVisual != null)
                bodyVisual.localRotation = Quaternion.Euler(0f, 0f, _bodyRoll);
            DistanceTravelled += step;
            _moving = step > 0.001f;
            return false;
        }

        /// <summary>
        /// Rencanakan jalur.
        /// BUG 2 FIX: wajib lewat tile jalan — susun start -> jalan
        /// terdekat -> A* khusus jalan -> jalan terdekat tujuan -> goal
        /// (dock). Bila tidak ada jalan tersambung, return false dan
        /// pemanggil wajib membatalkan state (idle / no-job).
        /// </summary>
        bool PlanTo(Vector3 goal, IReadOnlyList<BuildingBase> buildings)
        {
            _path.Clear();
            _pathIndex = 0;
            // Highway/konektor bawaan wajib ikut jaringan rute
            // (idempoten; normalnya sudah di-seed saat scene mulai).
            RoadNetwork.SeedPrebuiltHighways();
            Vector3 start = transform.position; start.y = 0f;
            goal.y = 0f;

            var blocked = BuildBlockedList(buildings);

            // 1) Sel jalan terdekat dari start & goal (radius 24 cell = 48 unit;
            //    fallback FIX3: spawn truk 36 unit dari jalan, radius lama 16 gagal).
            Vector2Int startRoad = FindNearestRoadCell(RoadNetwork.CellOf(start), 24, start);
            Vector2Int goalRoad  = FindNearestRoadCell(RoadNetwork.CellOf(goal),  24, goal);
            if (RoadNetwork.KindOf(startRoad) == RoadNetwork.RoadKind.None ||
                RoadNetwork.KindOf(goalRoad)  == RoadNetwork.RoadKind.None)
            {
                Debug.Log("[Courier] Tidak ada jalan di dekat start/goal — rute dibatalkan");
                return false;
            }

            Vector3 startRoadPos = new Vector3(startRoad.x * 2f, 0f, startRoad.y * 2f);
            Vector3 goalRoadPos  = new Vector3(goalRoad.x  * 2f, 0f, goalRoad.y  * 2f);

            // 2) A* khusus jalan (roadOnly=true).
            var roadPath = AStar(startRoadPos, goalRoadPos, blocked, roadOnly: true);
            if (roadPath == null || roadPath.Count == 0)
            {
                Debug.Log("[Courier] Jalan tidak tersambung — rute dibatalkan");
                return false;
            }
            roadPath = SimplifyRoadPath(roadPath, blocked);

            // 3) Rakit: start -> (kaki) -> roadPath -> (kaki) -> goal
            if (Vector3.Distance(start, startRoadPos) > 0.3f)
            {
                if (SegmentFree(start, startRoadPos, blocked))
                    _path.Add(startRoadPos);
                else
                {
                    var leg = AStar(start, startRoadPos, blocked, roadOnly: false);
                    if (leg != null && leg.Count > 0) _path.AddRange(leg);
                    else _path.Add(startRoadPos);
                }
            }
            for (int i = 0; i < roadPath.Count; i++)
            {
                Vector3 p = roadPath[i];
                if (_path.Count == 0 ||
                    Vector3.Distance(_path[_path.Count - 1], p) > 0.2f)
                    _path.Add(p);
            }
            if (Vector3.Distance(goalRoadPos, goal) > 0.3f)
            {
                if (SegmentFree(goalRoadPos, goal, blocked))
                    _path.Add(goal);
                else
                {
                    var leg = AStar(goalRoadPos, goal, blocked, roadOnly: false);
                    if (leg != null && leg.Count > 0)
                        for (int i = 1; i < leg.Count; i++) _path.Add(leg[i]);
                    else _path.Add(goal);
                }
            }

            // 4) Sample akhir ke NavMesh (bila perlu).
            for (int i = 0; i < _path.Count; i++)
                if (NavMesh.SamplePosition(_path[i], out NavMeshHit hit,
                                           1.6f, NavMesh.AllAreas) &&
                    !InsideBlocked(hit.position, blocked))
                    _path[i] = new Vector3(hit.position.x, 0f, hit.position.z);

            if (_path.Count == 0) return false;
            // Bukti permanen FIX3 untuk user: rute berhasil direncanakan.
            Debug.Log($"[TRUCK] start={startRoad} goal={goalRoad} pathLen={_path.Count} spawn={gameObject.activeSelf}");
            return true;
        }

        List<(Vector2 min, Vector2 max)> BuildBlockedList(
            IReadOnlyList<BuildingBase> buildings)
        {
            var blocked = new List<(Vector2 min, Vector2 max)>();
            foreach (BuildingBase b in buildings)
            {
                if (b == null || !b.IsPlaced) continue;
                float ex = b.footprint.x * 0.5f + AgentRadius + 0.35f;
                float ez = b.footprint.y * 0.5f + AgentRadius + 0.35f;
                Vector3 c = b.transform.position;
                blocked.Add((new Vector2(c.x - ex, c.z - ez),
                             new Vector2(c.x + ex, c.z + ez)));
            }
            return blocked;
        }

        static List<Vector3> SimplifyRoadPath(List<Vector3> path,
                                              List<(Vector2 min, Vector2 max)> blocked)
        {
            if (path.Count <= 2) return path;
            var result = new List<Vector3> { path[0] };
            int a = 0;
            while (a < path.Count - 1)
            {
                int best = a + 1;
                // Jendela pandang 40 node tile (~80 unit): rute
                // antar-region kini ratusan node 2 unit, pencarian
                // tak terbatas O(n^2) terlalu berat; segmen lurus
                // yang tetap di atas jalan selebar 1 tile memang
                // tidak pernah jauh lebih panjang dari ini.
                int limit = Mathf.Min(path.Count - 1, a + 40);
                for (int b = limit; b > a + 1; b--)
                    if (SegmentFree(path[a], path[b], blocked) &&
                        AllOnRoad(path[a], path[b]))
                    { best = b; break; }
                result.Add(path[best]);
                a = best;
            }
            return result;
        }

        static bool AllOnRoad(Vector3 a, Vector3 b)
        {
            float dist = Vector3.Distance(a, b);
            int samples = Mathf.Max(2, Mathf.CeilToInt(dist / 1.5f));
            for (int i = 0; i <= samples; i++)
            {
                Vector3 p = Vector3.Lerp(a, b, i / (float)samples);
                if (RoadNetwork.KindAt(p) == RoadNetwork.RoadKind.None)
                    return false;
            }
            return true;
        }

        bool IsRoadConnected(Vector3 from, Vector3 to,
                             List<(Vector2 min, Vector2 max)> blocked)
        {
            RoadNetwork.SeedPrebuiltHighways();
            var fromRoad = FindNearestRoadCell(RoadNetwork.CellOf(from), 24, from);
            var toRoad   = FindNearestRoadCell(RoadNetwork.CellOf(to),   24, to);
            if (RoadNetwork.KindOf(fromRoad) == RoadNetwork.RoadKind.None) return false;
            if (RoadNetwork.KindOf(toRoad)   == RoadNetwork.RoadKind.None) return false;
            var path = AStar(new Vector3(fromRoad.x * 2f, 0f, fromRoad.y * 2f),
                             new Vector3(toRoad.x   * 2f, 0f, toRoad.y   * 2f),
                             blocked, roadOnly: true);
            return path != null && path.Count > 0;
        }

        static Vector2Int FindNearestRoadCell(Vector2Int from, int radius,
                                              Vector3 anchor)
        {
            // Bangunan di region terbuka tidak boleh menempel ke
            // jalan di region tetangga yang terkunci; bangunan
            // yang sendirinya di region terkunci tetap menemukan
            // jalannya, lalu A* yang menolak masuk (gate region).
            var territory = TerritoryManager.Instance;
            bool anchorLocked = territory != null &&
                                territory.IsLockedAt(anchor);
            Vector2Int best = from;
            float bestD = float.MaxValue;
            for (int i = -radius; i <= radius; i++)
            for (int j = -radius; j <= radius; j++)
            {
                var cell = new Vector2Int(from.x + i, from.y + j);
                if (RoadNetwork.KindOf(cell) == RoadNetwork.RoadKind.None)
                    continue;
                if (!anchorLocked && territory != null &&
                    territory.IsLockedAt(new Vector3(cell.x * 2f, 0f,
                                                     cell.y * 2f)))
                    continue;
                float d = i * i + j * j;
                if (d < bestD) { bestD = d; best = cell; }
            }
            return best;
        }

        static bool InsideBlocked(Vector3 p, List<(Vector2 min, Vector2 max)> blocked)
        {
            foreach (var r in blocked)
                if (p.x > r.min.x && p.x < r.max.x &&
                    p.z > r.min.y && p.z < r.max.y) return true;
            return false;
        }

        static bool SegmentFree(Vector3 a, Vector3 b,
                                List<(Vector2 min, Vector2 max)> blocked)
        {
            foreach (var r in blocked)
                if (SegmentIntersectsRect(a, b, r.min, r.max)) return false;
            return true;
        }

        static bool SegmentIntersectsRect(Vector3 a, Vector3 b,
                                          Vector2 min, Vector2 max)
        {
            // Slab test 2D (XZ).
            float tmin = 0f, tmax = 1f;
            Vector2 p = new Vector2(a.x, a.z);
            Vector2 d = new Vector2(b.x - a.x, b.z - a.z);
            for (int axis = 0; axis < 2; axis++)
            {
                float lo = axis == 0 ? min.x : min.y;
                float hi = axis == 0 ? max.x : max.y;
                float origin = axis == 0 ? p.x : p.y;
                float dir = axis == 0 ? d.x : d.y;
                if (Mathf.Abs(dir) < 0.0001f)
                {
                    if (origin < lo || origin > hi) return false;
                }
                else
                {
                    float t1 = (lo - origin) / dir;
                    float t2 = (hi - origin) / dir;
                    if (t1 > t2) { float tmp = t1; t1 = t2; t2 = tmp; }
                    tmin = Mathf.Max(tmin, t1);
                    tmax = Mathf.Min(tmax, t2);
                    if (tmin > tmax) return false;
                }
            }
            return true;
        }

        /// <summary>
        /// A* rute kurir. roadOnly=true: pencarian graf tile jalan
        /// (node = tile RoadNetwork, termasuk highway seeded),
        /// sehingga rute panjang antar-region tidak pernah
        /// melewatkan tile selebar 2 unit dan boleh berbelok
        /// mengikuti highway di luar kotak start-goal.
        /// roadOnly=false: A* grid lokal untuk kaki pendek
        /// start->jalan / jalan->dock, langkah dibatasi maks
        /// 2 unit. Keduanya: sel di region terkunci ditolak
        /// (kecuali sel start & goal persis), footprint bangunan
        /// ditolak, open list binary heap.
        /// </summary>
        static List<Vector3> AStar(Vector3 start, Vector3 goal,
                                   List<(Vector2 min, Vector2 max)> blocked,
                                   bool roadOnly = false) =>
            roadOnly ? AStarRoadTiles(start, goal, blocked)
                     : AStarGrid(start, goal, blocked);

        static bool IsLockedCell(Vector3 p) =>
            TerritoryManager.Instance != null &&
            TerritoryManager.Instance.IsLockedAt(p);

        static void HeapPush<T>(List<(float f, T item)> heap,
                                float f, T item)
        {
            heap.Add((f, item));
            int i = heap.Count - 1;
            while (i > 0)
            {
                int parent = (i - 1) / 2;
                if (heap[parent].f <= heap[i].f) break;
                (heap[parent], heap[i]) = (heap[i], heap[parent]);
                i = parent;
            }
        }

        static T HeapPop<T>(List<(float f, T item)> heap)
        {
            T top = heap[0].item;
            int last = heap.Count - 1;
            heap[0] = heap[last];
            heap.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int left = i * 2 + 1, right = left + 1, smallest = i;
                if (left < heap.Count && heap[left].f < heap[smallest].f)
                    smallest = left;
                if (right < heap.Count && heap[right].f < heap[smallest].f)
                    smallest = right;
                if (smallest == i) break;
                (heap[smallest], heap[i]) = (heap[i], heap[smallest]);
                i = smallest;
            }
            return top;
        }

        /// <summary>A* graf tile: 100% di atas tile jalan.</summary>
        static List<Vector3> AStarRoadTiles(
            Vector3 start, Vector3 goal,
            List<(Vector2 min, Vector2 max)> blocked)
        {
            Vector2Int startCell = RoadNetwork.CellOf(start);
            Vector2Int goalCell = RoadNetwork.CellOf(goal);
            if (RoadNetwork.KindOf(startCell) == RoadNetwork.RoadKind.None ||
                RoadNetwork.KindOf(goalCell) == RoadNetwork.RoadKind.None)
                return null;

            Vector3 CellPos(Vector2Int c) =>
                new Vector3(c.x * 2f, 0f, c.y * 2f);
            bool BlockedCell(Vector2Int c)
            {
                if (c == startCell || c == goalCell) return false;
                Vector3 p = CellPos(c);
                return InsideBlocked(p, blocked) || IsLockedCell(p);
            }
            // Biaya termurah per unit = aspal 0,18: heuristik admisibel.
            float Heur(Vector2Int c) =>
                Vector2.Distance(c, goalCell) * 2f * 0.18f;

            var open = new List<(float f, Vector2Int cell)>();
            var came = new Dictionary<Vector2Int, Vector2Int>();
            var gScore = new Dictionary<Vector2Int, float>
                { { startCell, 0f } };
            var closed = new HashSet<Vector2Int>();
            HeapPush(open, Heur(startCell), startCell);

            while (open.Count > 0)
            {
                Vector2Int cur = HeapPop(open);
                if (!closed.Add(cur)) continue;
                if (cur == goalCell)
                {
                    var path = new List<Vector3>();
                    Vector2Int node = cur;
                    while (true)
                    {
                        path.Add(CellPos(node));
                        if (!came.TryGetValue(node, out Vector2Int prev))
                            break;
                        node = prev;
                    }
                    path.Reverse();
                    path[0] = start;
                    path[path.Count - 1] = goal;
                    return path;
                }
                for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    var next = new Vector2Int(cur.x + dx, cur.y + dz);
                    if (RoadNetwork.KindOf(next) ==
                            RoadNetwork.RoadKind.None)
                        continue;
                    if (closed.Contains(next) || BlockedCell(next))
                        continue;
                    bool isDiag = dx != 0 && dz != 0;
                    // Diagonal tidak boleh memotong sudut bangunan
                    // atau region terkunci.
                    if (isDiag &&
                        (BlockedCell(new Vector2Int(cur.x + dx, cur.y)) ||
                         BlockedCell(new Vector2Int(cur.x, cur.y + dz))))
                        continue;
                    Vector3 nextPos = CellPos(next);
                    float stepCost = (isDiag ? 2.828f : 2f) *
                        RoadNetwork.CostMultiplierAt(nextPos);
                    if (isDiag) stepCost *= 1.5f; // denda diagonal
                    float ng = gScore[cur] + stepCost;
                    if (!gScore.TryGetValue(next, out float old) ||
                        ng < old)
                    {
                        gScore[next] = ng;
                        came[next] = cur;
                        HeapPush(open, ng + Heur(next), next);
                    }
                }
            }
            return null;
        }

        /// <summary>
        /// A* grid lokal (kaki pendek di luar tile jalan).
        /// Langkah maks 2 unit agar tile jalan 2 unit tidak
        /// terlewat sampel pada bentang panjang.
        /// </summary>
        static List<Vector3> AStarGrid(
            Vector3 start, Vector3 goal,
            List<(Vector2 min, Vector2 max)> blocked)
        {
            float minX = Mathf.Min(start.x, goal.x) - 24f;
            float minZ = Mathf.Min(start.z, goal.z) - 24f;
            float maxX = Mathf.Max(start.x, goal.x) + 24f;
            float maxZ = Mathf.Max(start.z, goal.z) + 24f;
            float step = Mathf.Clamp(Mathf.Ceil(
                Mathf.Max(maxX - minX, maxZ - minZ) / 140f), 1f, 2f);
            int nx = Mathf.Max(2, Mathf.CeilToInt((maxX - minX) / step) + 1);
            int nz = Mathf.Max(2, Mathf.CeilToInt((maxZ - minZ) / step) + 1);
            int sx = Mathf.Clamp(Mathf.RoundToInt((start.x - minX) / step), 0, nx - 1);
            int sz = Mathf.Clamp(Mathf.RoundToInt((start.z - minZ) / step), 0, nz - 1);
            int gx = Mathf.Clamp(Mathf.RoundToInt((goal.x - minX) / step), 0, nx - 1);
            int gz = Mathf.Clamp(Mathf.RoundToInt((goal.z - minZ) / step), 0, nz - 1);

            bool BlockedCell(int x, int z)
            {
                if ((x == sx && z == sz) || (x == gx && z == gz)) return false;
                var p = new Vector3(minX + x * step, 0f, minZ + z * step);
                return InsideBlocked(p, blocked) || IsLockedCell(p);
            }

            var open = new List<(float f, int id)>();
            var came = new Dictionary<int, int>();
            var gScore = new Dictionary<int, float> { { sz * nx + sx, 0f } };
            var closed = new HashSet<int>();
            float Heur(int x, int z) =>
                0.18f * Mathf.Sqrt((x - gx) * (x - gx) + (z - gz) * (z - gz));

            int goalId = gz * nx + gx;
            HeapPush(open, Heur(sx, sz), sz * nx + sx);
            while (open.Count > 0)
            {
                int cur = HeapPop(open);
                if (!closed.Add(cur)) continue;
                if (cur == goalId)
                {
                    var path = new List<Vector3>();
                    int node = cur;
                    while (true)
                    {
                        path.Add(new Vector3(minX + (node % nx) * step, 0f,
                                             minZ + (node / nx) * step));
                        if (!came.TryGetValue(node, out int prev)) break;
                        node = prev;
                    }
                    path.Reverse();
                    path[path.Count - 1] = goal;
                    return path;
                }
                int cx = cur % nx, cz = cur / nx;
                for (int dx = -1; dx <= 1; dx++)
                for (int dz = -1; dz <= 1; dz++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int nx2 = cx + dx, nz2 = cz + dz;
                    if (nx2 < 0 || nz2 < 0 || nx2 >= nx || nz2 >= nz) continue;
                    int nid = nz2 * nx + nx2;
                    if (closed.Contains(nid) || BlockedCell(nx2, nz2))
                        continue;
                    if (dx != 0 && dz != 0 &&
                        (BlockedCell(cx + dx, cz) || BlockedCell(cx, cz + dz)))
                        continue;
                    var cellPos = new Vector3(minX + nx2 * step, 0f,
                                              minZ + nz2 * step);
                    bool isDiag = dx != 0 && dz != 0;
                    float stepCost = RoadNetwork.CostMultiplierAt(cellPos);
                    if (isDiag) stepCost *= 1.5f; // denda diagonal
                    if (RoadNetwork.KindAt(cellPos) ==
                            RoadNetwork.RoadKind.None)
                        stepCost *= 1.25f;        // denda off-road
                    float ng = gScore[cur] + stepCost;
                    if (!gScore.TryGetValue(nid, out float old) || ng < old)
                    {
                        gScore[nid] = ng;
                        came[nid] = cur;
                        HeapPush(open, ng + Heur(nx2, nz2), nid);
                    }
                }
            }
            return null;
        }

        // ============================================================ visual
        void AnimateWheelsAndDust(float dt)
        {
            // 4 roda spin sumbu X lokal pivot sebanding kecepatan nyata.
            if (wheels != null && _currentSpeed > 0.01f)
            {
                float deg = _currentSpeed * dt /
                            Mathf.Max(0.05f, wheelRadius) * Mathf.Rad2Deg;
                foreach (Transform wheel in wheels)
                    if (wheel != null) wheel.Rotate(Vector3.right, deg, Space.Self);
            }
            if (dust != null)
            {
                var emission = dust.emission;
                emission.rateOverTime = _moving
                    ? Mathf.Clamp(_currentSpeed * 7f, 8f, 90f) : 0f;
                if (!Application.isPlaying && _moving)
                    dust.Simulate(dt, true, false); // preview edit-mode
            }
        }

        /// <summary>Roda menempel tanah: root mengikuti tinggi permukaan.</summary>
        void GroundWheels()
        {
            Vector3 pos = transform.position;
            Vector3 origin = pos + Vector3.up * 6f;
            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 14f,
                                ~0, QueryTriggerInteraction.Ignore) &&
                hit.collider.gameObject.name == "Ground")
            {
                pos.y = hit.point.y + 0.02f;
                transform.position = pos;
            }
            else if (pos.y != 0f && Mathf.Abs(pos.y) < 3f)
            {
                pos.y = 0f;
                transform.position = pos;
            }
        }

        void UpdateLights(float dt)
        {
            // Tahap 23: lampu kendaraan menyala saat senja/malam
            // mengikuti jam hari; tanpa sistem suasana, perilaku lama
            // (selalu menyala) dipertahankan.
            bool headlightsOn = WorldAmbienceSystem.Instance == null ||
                                WorldAmbienceSystem.Instance.HeadlightsOn;
            if (headlights != null)
                foreach (Light l in headlights)
                    if (l != null)
                    {
                        l.enabled = headlightsOn;
                        l.intensity = headlightsOn ? 14f : 0f;
                        l.range = 11f;
                    }
            // Lampu rem merah menyala saat melambat / berhenti muat-bongkar.
            Braking = CurrentState == State.Loading ||
                      CurrentState == State.Unloading ||
                      (!_moving && _currentSpeed > 0.05f) ||
                      (_moving && _currentSpeed < speed * 0.45f &&
                       _pathIndex >= _path.Count - 1);
            if (brakeLightRenderers != null && brakeLightOn != null &&
                brakeLightOff != null)
                foreach (Renderer r in brakeLightRenderers)
                    if (r != null)
                        r.sharedMaterial = Braking ? brakeLightOn : brakeLightOff;
        }

        void UpdateCargoVisual()
        {
            bool carryingCash = CargoAmount > 0 &&
                                CargoKind == GoodsKind.CashBags;
            if (cashCargoRoot != null)
            {
                cashCargoRoot.gameObject.SetActive(carryingCash);
                if (carryingCash)
                {
                    // Tinggi tumpukan tas sebanding dolar muatan.
                    float bags = Mathf.Clamp(
                        Mathf.CeilToInt(CargoAmount / 500f), 1, 9);
                    cashCargoRoot.localScale =
                        new Vector3(1f, 0.45f + 0.09f * bags, 1f);
                }
            }
            if (cargoRoot == null) return;
            // Peti barang hanya untuk muatan barang; tas uang memakai
            // visual tas sendiri (fallback peti bila belum dipasang).
            bool showCrates = CargoAmount > 0 &&
                (!carryingCash || cashCargoRoot == null);
            cargoRoot.gameObject.SetActive(showCrates);
            if (showCrates)
            {
                float s = carryingCash
                    ? 0.8f : 0.55f + 0.11f * CargoAmount;
                cargoRoot.localScale = new Vector3(1f, s, 1f);
            }
        }
    }
}