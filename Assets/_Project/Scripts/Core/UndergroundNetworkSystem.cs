using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

namespace GameTycoon.Core
{
    /// <summary>Satu terowongan bawah tanah antar dua bangunan.</summary>
    public class NarcoTunnel
    {
        public BuildingBase A;
        public BuildingBase B;
        public int Transfers;
        public int UnitsMoved;
        public GameObject VisualRoot;
        public float Length =>
            A != null && B != null
                ? Vector3.Distance(A.transform.position,
                                   B.transform.position)
                : 0f;
    }

    /// <summary>
    /// TAHAP 52: Rumah Persembunyian, Terowongan Bawah Tanah
    /// &amp; Mata-Mata (agen ganda).
    /// - Safe House (bangunan baru di toolbar): bila bangunan
    ///   dalam radius 65 kena raid polisi, polisi menyita 40%
    ///   uang brankas + 40% stok target; safe house terdekat
    ///   otomatis mengevakuasi 50% dari sitaan itu ke brankas
    ///   dan gudang tersembunyinya (tanpa safe house, seluruh
    ///   40% hilang). Peta &amp; bangunan lama tidak diubah.
    /// - Terowongan Narco: menghubungkan dua bangunan di bawah
    ///   tembok perbatasan/roadblock/checkpoint. Transfer stok
    ///   lewat terowongan tidak melewati inspeksi checkpoint
    ///   sama sekali (peti berjalan di jalur putus-putus amber).
    /// - Agen Ganda di kepolisian: rekrut Lv1-3, misi mata-mata
    ///   membocorkan timer raid (estimasi detik menuju Heat 100
    ///   + target yang paling mungkin) dan memangkas durasi
    ///   penutupan raid jadi separuh selama intel aktif.
    /// Keadaan (terowongan per indeks bangunan, agen, statistik
    /// sitaan/penyelamatan) ikut save JSON Tahap 14.
    /// </summary>
    public class UndergroundNetworkSystem : MonoBehaviour
    {
        public static UndergroundNetworkSystem Instance
        { get; private set; }

        public const float SeizureRate = 0.40f;   // sitaan raid
        public const float RescueRate = 0.50f;    // diselamatkan
        public const int MaxTunnels = 6;
        public const float MaxTunnelLength = 240f;
        public const int TunnelBaseCost = 1500;
        public const int TunnelCostPerUnit = 25;
        public const int MaxAgentLevel = 3;
        public const int MissionCost = 1200;
        public const float MissionCooldown = 45f;
        public const float IntelDuration = 60f;
        static readonly int[] AgentCosts = { 4000, 8000, 14000 };

        public event Action OnChanged;
        public string LastMessage { get; private set; } = "";
        public float MessageTimer { get; private set; }

        // Statistik raid / penyelamatan.
        public int RaidsSeen { get; private set; }
        public int TotalSeizedCash { get; private set; }
        public int TotalSeizedStock { get; private set; }
        public int TotalRescuedCash { get; private set; }
        public int TotalRescuedStock { get; private set; }
        public string LastRaidText { get; private set; } = "";

        // Terowongan.
        readonly List<NarcoTunnel> _tunnels = new List<NarcoTunnel>();
        public IReadOnlyList<NarcoTunnel> Tunnels => _tunnels;
        public BuildingBase EndpointA { get; private set; }
        public BuildingBase EndpointB { get; private set; }

        // Agen ganda.
        public int AgentLevel { get; private set; }
        public int MissionsRun { get; private set; }
        public int MissionsSucceeded { get; private set; }
        public float MissionCooldownLeft { get; private set; }
        public float IntelSecondsLeft { get; private set; }
        public bool IntelActive => IntelSecondsLeft > 0f;
        public string PredictedTargetName { get; private set; } = "";
        float? _forcedMissionRoll;

        // Estimasi laju heat untuk timer raid bocoran agen.
        float _lastHeat = -1f;
        float _heatRate; // heat per detik (EMA, hanya naik)

        // Transfer terowongan yang sedang berjalan (peti visual).
        class PendingTransfer
        {
            public NarcoTunnel Tunnel;
            public BuildingBase From;
            public BuildingBase To;
            public GoodsKind Kind;
            public int Units;
            public float Progress; // 0..1
            public GameObject Crate;
        }
        readonly List<PendingTransfer> _pending =
            new List<PendingTransfer>();
        public int PendingTransfers => _pending.Count;

        bool _initialized;
        Material _dashMaterial;
        Material _hatchMaterial;
        Material _crateMaterial;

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
            if (MessageTimer > 0f) MessageTimer -= dt;
            if (MissionCooldownLeft > 0f)
                MissionCooldownLeft = Mathf.Max(
                    0f, MissionCooldownLeft - dt);
            if (IntelSecondsLeft > 0f)
                IntelSecondsLeft = Mathf.Max(
                    0f, IntelSecondsLeft - dt);

            // Laju heat untuk estimasi timer raid.
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
            {
                if (_lastHeat >= 0f && eco.GlobalHeat > _lastHeat)
                {
                    float instant = (eco.GlobalHeat - _lastHeat) / dt;
                    _heatRate = _heatRate <= 0f
                        ? instant
                        : Mathf.Lerp(_heatRate, instant, 0.05f);
                }
                _lastHeat = eco.GlobalHeat;
            }

            // Bersihkan terowongan yang bangunannya sudah
            // dihancurkan (load save / game baru).
            for (int i = _tunnels.Count - 1; i >= 0; i--)
            {
                if (_tunnels[i].A != null && _tunnels[i].B != null)
                    continue;
                if (_tunnels[i].VisualRoot != null)
                    Kill(_tunnels[i].VisualRoot);
                _tunnels.RemoveAt(i);
            }
            if (EndpointA == null || EndpointB == null)
                EnsureEndpoints();

            // Peti transfer berjalan di bawah tanah.
            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                var p = _pending[i];
                if (p.From == null || p.To == null)
                {
                    if (p.Crate != null) Kill(p.Crate);
                    _pending.RemoveAt(i);
                    continue;
                }
                float speed = 14f / Mathf.Max(10f, p.Tunnel.Length);
                p.Progress += dt * speed;
                Vector3 a = p.From.transform.position;
                Vector3 b = p.To.transform.position;
                if (p.Crate != null)
                    p.Crate.transform.position = Vector3.Lerp(
                        a, b, Mathf.Clamp01(p.Progress)) +
                        Vector3.up * 0.55f;
                if (p.Progress >= 1f)
                {
                    int delivered = DeliverTo(p.To, p.Kind, p.Units);
                    p.Tunnel.Transfers++;
                    p.Tunnel.UnitsMoved += delivered;
                    SetMessage("Terowongan: " + delivered +
                               " unit tiba di " +
                               p.To.buildingName +
                               " tanpa inspeksi checkpoint.");
                    if (p.Crate != null) Kill(p.Crate);
                    _pending.RemoveAt(i);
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
            Debug.Log("TAHAP52 " + message);
        }

        // ------------------------------------------------ safe house
        /// <summary>Semua safe house pemain yang sudah dibangun.</summary>
        public List<SafeHouseBuilding> SafeHouses()
        {
            var list = new List<SafeHouseBuilding>();
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return list;
            foreach (var b in eco.Buildings)
                if (b is SafeHouseBuilding sh && b.IsPlaced)
                    list.Add(sh);
            return list;
        }

        /// <summary>Safe house operasional terdekat yang
        /// melindungi posisi ini (null bila di luar radius).</summary>
        public SafeHouseBuilding ProtectingSafeHouse(
            BuildingBase target)
        {
            if (target == null) return null;
            SafeHouseBuilding best = null;
            float bestDist = float.MaxValue;
            foreach (var sh in SafeHouses())
            {
                if (sh == target || !sh.IsOperational) continue;
                float d = Vector3.Distance(
                    sh.transform.position, target.transform.position);
                if (d <= sh.rescueRadius && d < bestDist)
                {
                    best = sh;
                    bestDist = d;
                }
            }
            return best;
        }

        /// <summary>
        /// Dipanggil EconomyAndHeatManager saat raid benar-benar
        /// terjadi: polisi menyita 40% uang brankas + 40% stok
        /// target; safe house dalam radius mengevakuasi 50%
        /// sitaan itu. Mengembalikan ringkasan untuk log/UI.
        /// </summary>
        public string ApplyRaidSeizure(BuildingBase target)
        {
            RaidsSeen++;
            if (target == null)
            {
                LastRaidText = "Raid tanpa target.";
                return LastRaidText;
            }

            // Uang brankas target.
            int seizedCash = 0;
            var vault = target.GetComponent<CashVault>();
            if (vault != null && vault.Stored > 0)
                seizedCash = vault.TakeCash(Mathf.FloorToInt(
                    vault.Stored * SeizureRate));

            // Stok target (produksi / gudang / packing).
            int seizedStock = 0;
            if (target is ProductionBuilding prod &&
                prod.StoredGoods > 0)
            {
                seizedStock = Mathf.FloorToInt(
                    prod.StoredGoods * SeizureRate);
                prod.TakeGoods(seizedStock);
            }
            else if (target is WarehouseBuilding ware)
            {
                int total = ware.StoredGoods;
                seizedStock = Mathf.FloorToInt(total * SeizureRate);
                int fromProcessed = ware.Take(
                    GoodsKind.ProcessedGoods, seizedStock);
                if (fromProcessed < seizedStock)
                    ware.Take(GoodsKind.RawCrops,
                              seizedStock - fromProcessed);
            }
            else if (target is PackagingAndConcealment pack &&
                     pack.StoredConcealed > 0)
            {
                seizedStock = Mathf.FloorToInt(
                    pack.StoredConcealed * SeizureRate);
                pack.RestoreStock(pack.StoredInput,
                    pack.StoredConcealed - seizedStock,
                    pack.TotalPacked, pack.StockRating,
                    pack.StockCover);
            }

            // Evakuasi safe house: 50% sitaan diselamatkan.
            int rescuedCash = 0, rescuedStock = 0;
            var safe = ProtectingSafeHouse(target);
            if (safe != null && (seizedCash > 0 || seizedStock > 0))
            {
                var got = safe.ReceiveRescue(
                    Mathf.FloorToInt(seizedCash * RescueRate),
                    Mathf.FloorToInt(seizedStock * RescueRate));
                rescuedCash = got.cash;
                rescuedStock = got.stock;
            }

            int lostCash = seizedCash - rescuedCash;
            int lostStock = seizedStock - rescuedStock;
            TotalSeizedCash += lostCash;
            TotalSeizedStock += lostStock;
            TotalRescuedCash += rescuedCash;
            TotalRescuedStock += rescuedStock;

            LastRaidText = "Raid " + target.buildingName +
                ": disita $" + lostCash.ToString("N0") + " + " +
                lostStock + " stok" +
                (safe != null
                    ? "; safe house menyelamatkan $" +
                      rescuedCash.ToString("N0") + " + " +
                      rescuedStock + " stok."
                    : " (tanpa safe house di dekatnya).");
            SetMessage(LastRaidText);
            OnChanged?.Invoke();
            return LastRaidText;
        }

        /// <summary>Pindahkan stok terselamatkan dari safe house
        /// ke gudang pertama yang muat. Return unit terpindah.</summary>
        public int WithdrawRescuedStock()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return 0;
            WarehouseBuilding ware = null;
            foreach (var b in eco.Buildings)
                if (b is WarehouseBuilding w && b.IsPlaced &&
                    w.FreeSpaceOf(GoodsKind.ProcessedGoods) > 0)
                { ware = w; break; }
            if (ware == null)
            {
                SetMessage("Belum ada gudang untuk menampung " +
                           "stok terselamatkan.");
                return 0;
            }
            int moved = 0;
            foreach (var sh in SafeHouses())
            {
                if (sh.RescuedStock <= 0) continue;
                int want = Mathf.Min(sh.RescuedStock,
                    ware.FreeSpaceOf(GoodsKind.ProcessedGoods));
                if (want <= 0) break;
                int taken = sh.TakeRescuedStock(want);
                int stored = ware.TryStore(
                    GoodsKind.ProcessedGoods, taken);
                if (stored < taken)
                    sh.ReturnRescuedStock(taken - stored);
                moved += stored;
            }
            SetMessage(moved > 0
                ? moved + " stok terselamatkan dipindah ke " +
                  ware.buildingName + "."
                : "Tidak ada stok terselamatkan untuk diambil.");
            OnChanged?.Invoke();
            return moved;
        }

        // ------------------------------------------------ terowongan
        /// <summary>Bangunan yang bisa jadi ujung terowongan.</summary>
        public List<BuildingBase> EligibleBuildings()
        {
            var list = new List<BuildingBase>();
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return list;
            foreach (var b in eco.Buildings)
                if (b != null && b.IsPlaced) list.Add(b);
            return list;
        }

        void EnsureEndpoints()
        {
            var eligible = EligibleBuildings();
            if (eligible.Count == 0)
            {
                EndpointA = EndpointB = null;
                return;
            }
            if (EndpointA == null || !eligible.Contains(EndpointA))
                EndpointA = eligible[0];
            if (EndpointB == null || !eligible.Contains(EndpointB) ||
                EndpointB == EndpointA)
                EndpointB = eligible.Count > 1
                    ? eligible[1] : eligible[0];
        }

        /// <summary>Geser pilihan ujung 0=A / 1=B ke bangunan
        /// berikutnya (tombol panel).</summary>
        public void CycleEndpoint(int which)
        {
            EnsureEndpoints();
            var eligible = EligibleBuildings();
            if (eligible.Count == 0) return;
            BuildingBase current = which == 0 ? EndpointA : EndpointB;
            int idx = eligible.IndexOf(current);
            for (int step = 1; step <= eligible.Count; step++)
            {
                var next = eligible[(idx + step) % eligible.Count];
                if (next == (which == 0 ? EndpointB : EndpointA))
                    continue;
                if (which == 0) EndpointA = next;
                else EndpointB = next;
                break;
            }
            OnChanged?.Invoke();
        }

        public int TunnelCost(BuildingBase a, BuildingBase b)
        {
            if (a == null || b == null) return -1;
            float dist = Vector3.Distance(a.transform.position,
                                          b.transform.position);
            return TunnelBaseCost +
                   Mathf.RoundToInt(dist) * TunnelCostPerUnit;
        }

        public bool TunnelExists(BuildingBase a, BuildingBase b)
        {
            foreach (var t in _tunnels)
                if ((t.A == a && t.B == b) ||
                    (t.A == b && t.B == a))
                    return true;
            return false;
        }

        /// <summary>Bangun terowongan antar ujung terpilih.</summary>
        public bool BuildSelectedTunnel()
        {
            EnsureEndpoints();
            return BuildTunnel(EndpointA, EndpointB, pay: true);
        }

        public bool BuildTunnel(BuildingBase a, BuildingBase b,
                                bool pay)
        {
            if (a == null || b == null || a == b)
            {
                SetMessage("Pilih dua bangunan berbeda untuk " +
                           "terowongan.");
                return false;
            }
            if (TunnelExists(a, b))
            {
                SetMessage("Terowongan " + a.buildingName +
                           " ↔ " + b.buildingName +
                           " sudah ada.");
                return false;
            }
            if (_tunnels.Count >= MaxTunnels)
            {
                SetMessage("Maksimal " + MaxTunnels +
                           " terowongan.");
                return false;
            }
            float dist = Vector3.Distance(a.transform.position,
                                          b.transform.position);
            if (dist > MaxTunnelLength)
            {
                SetMessage("Terlalu jauh untuk terowongan (" +
                           Mathf.RoundToInt(dist) + " > " +
                           MaxTunnelLength + " unit).");
                return false;
            }
            int cost = TunnelCost(a, b);
            var eco = EconomyAndHeatManager.Instance;
            if (pay && (eco == null ||
                        !eco.TrySpendCleanCash(cost)))
            {
                SetMessage("Uang bersih tidak cukup untuk " +
                           "terowongan ($" + cost.ToString("N0") +
                           ").");
                return false;
            }
            var tunnel = new NarcoTunnel { A = a, B = b };
            tunnel.VisualRoot = BuildTunnelVisual(tunnel);
            _tunnels.Add(tunnel);
            SetMessage("Terowongan bawah tanah " + a.buildingName +
                       " ↔ " + b.buildingName + " selesai" +
                       (pay ? " ($" + cost.ToString("N0") + ")."
                            : "."));
            OnChanged?.Invoke();
            return true;
        }

        static int StockOf(BuildingBase b, out GoodsKind kind)
        {
            kind = GoodsKind.ProcessedGoods;
            if (b is ProductionBuilding p)
            {
                kind = p.outputKind;
                return p.StoredGoods;
            }
            if (b is WarehouseBuilding w)
            {
                if (w.StoredProcessed > 0)
                {
                    kind = GoodsKind.ProcessedGoods;
                    return w.StoredProcessed;
                }
                kind = GoodsKind.RawCrops;
                return w.StoredRaw;
            }
            if (b is PackagingAndConcealment pk)
            {
                kind = GoodsKind.ConcealedGoods;
                return pk.StoredConcealed;
            }
            return 0;
        }

        static int DestinationSpace(BuildingBase b, GoodsKind kind)
        {
            if (b is WarehouseBuilding w)
                return w.FreeSpaceOf(
                    kind == GoodsKind.RawCrops
                        ? GoodsKind.RawCrops
                        : GoodsKind.ProcessedGoods);
            if (b is ProductionBuilding p)
                return kind == p.inputKind ? p.InputFreeSpace : 0;
            if (b is ExportDock dock)
                return kind == GoodsKind.RawCrops
                    ? 0 : 999; // dijepit brankas saat tiba
            if (b is SafeHouseBuilding sh)
                return sh.RescuedStockFreeSpace;
            return 0;
        }

        static int TakeFrom(BuildingBase b, GoodsKind kind, int units)
        {
            if (b is ProductionBuilding p) return p.TakeGoods(units);
            if (b is WarehouseBuilding w) return w.Take(kind, units);
            if (b is PackagingAndConcealment pk)
            {
                int taken = Mathf.Clamp(units, 0,
                                        pk.StoredConcealed);
                pk.RestoreStock(pk.StoredInput,
                    pk.StoredConcealed - taken, pk.TotalPacked,
                    pk.StockRating, pk.StockCover);
                return taken;
            }
            return 0;
        }

        static int DeliverTo(BuildingBase b, GoodsKind kind, int units)
        {
            if (b is WarehouseBuilding w)
                return w.TryStore(
                    kind == GoodsKind.RawCrops
                        ? GoodsKind.RawCrops
                        : GoodsKind.ProcessedGoods, units);
            if (b is ProductionBuilding p)
                return p.AddInput(kind, units);
            if (b is ExportDock dock)
            {
                // Lewat terowongan = tanpa inspeksi checkpoint.
                int earned = dock.DeliverGoods(units);
                return earned > 0 ? units : 0;
            }
            if (b is SafeHouseBuilding sh)
                return sh.ReceiveRescue(0, units).stock;
            return 0;
        }

        /// <summary>
        /// Kirim stok lewat terowongan pertama yang bisa
        /// (arah otomatis dari yang berstok ke yang muat).
        /// Peti berjalan visual; stok tiba saat peti sampai.
        /// Return unit yang berangkat (0 = tidak bisa).
        /// </summary>
        public int TransferViaTunnel(int units = 5)
        {
            foreach (var tunnel in _tunnels)
            {
                int sent = TryTransfer(tunnel, tunnel.A, tunnel.B,
                                       units);
                if (sent > 0) return sent;
                sent = TryTransfer(tunnel, tunnel.B, tunnel.A, units);
                if (sent > 0) return sent;
            }
            SetMessage(_tunnels.Count == 0
                ? "Belum ada terowongan. Bangun dulu dari panel."
                : "Tidak ada stok yang bisa dikirim lewat " +
                  "terowongan saat ini.");
            OnChanged?.Invoke();
            return 0;
        }

        int TryTransfer(NarcoTunnel tunnel, BuildingBase from,
                        BuildingBase to, int units)
        {
            if (from == null || to == null) return 0;
            int stock = StockOf(from, out GoodsKind kind);
            if (stock <= 0) return 0;
            int space = DestinationSpace(to, kind);
            int send = Mathf.Min(units, stock, space);
            if (send <= 0) return 0;
            int taken = TakeFrom(from, kind, send);
            if (taken <= 0) return 0;
            var crate = GameObject.CreatePrimitive(
                PrimitiveType.Cube);
            crate.name = "PetiTerowongan";
            crate.transform.localScale =
                new Vector3(1.5f, 1.1f, 1.5f);
            crate.transform.position =
                from.transform.position + Vector3.up * 0.55f;
            var col = crate.GetComponent<Collider>();
            if (col != null) Kill(col);
            crate.GetComponent<Renderer>().sharedMaterial =
                CrateMaterial();
            _pending.Add(new PendingTransfer
            {
                Tunnel = tunnel, From = from, To = to,
                Kind = kind, Units = taken, Progress = 0f,
                Crate = crate,
            });
            SetMessage("Peti " + taken + " unit berangkat lewat " +
                       "terowongan " + from.buildingName + " → " +
                       to.buildingName +
                       " (di bawah roadblock, tanpa inspeksi).");
            OnChanged?.Invoke();
            return taken;
        }

        // ------------------------------------------------ agen ganda
        public int AgentRecruitCost =>
            AgentLevel >= MaxAgentLevel
                ? -1 : AgentCosts[AgentLevel];
        public float MissionSuccessChance =>
            AgentLevel <= 0 ? 0f : 0.55f + 0.12f * AgentLevel;

        /// <summary>Durasi penutupan raid (intel = evakuasi).</summary>
        public float RaidDurationMultiplier =>
            IntelActive ? 0.5f : 1f;

        public bool RecruitAgent()
        {
            int cost = AgentRecruitCost;
            if (cost < 0)
            {
                SetMessage("Agen ganda sudah Lv" + MaxAgentLevel +
                           " (maks).");
                return false;
            }
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null || !eco.TrySpendCleanCash(cost,
                    LedgerCategory.Bribes))
            {
                SetMessage("Uang bersih tidak cukup merekrut " +
                           "agen ganda ($" + cost.ToString("N0") +
                           ").");
                return false;
            }
            AgentLevel++;
            SetMessage("Agen ganda di kepolisian kini Lv" +
                       AgentLevel + " (peluang misi " +
                       Mathf.RoundToInt(
                           MissionSuccessChance * 100f) + "%).");
            OnChanged?.Invoke();
            return true;
        }

        /// <summary>Paksa hasil guliran misi berikutnya
        /// (0..1; khusus perekam preview, diungkap).</summary>
        public void ForceNextMissionRoll(float roll01) =>
            _forcedMissionRoll = Mathf.Clamp01(roll01);

        /// <summary>
        /// Misi mata-mata: sukses = bocoran timer raid +
        /// target prediksi + intel 60 detik (durasi raid
        /// separuh); gagal = agen hampir ketahuan, Heat +6.
        /// </summary>
        public bool RunEspionageMission()
        {
            if (AgentLevel <= 0)
            {
                SetMessage("Rekrut agen ganda dulu sebelum misi.");
                return false;
            }
            if (MissionCooldownLeft > 0f)
            {
                SetMessage("Agen masih bersembunyi (" +
                           Mathf.CeilToInt(MissionCooldownLeft) +
                           " dtk lagi).");
                return false;
            }
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null || !eco.TrySpendCleanCash(MissionCost,
                    LedgerCategory.Bribes))
            {
                SetMessage("Uang bersih tidak cukup untuk misi " +
                           "mata-mata ($" +
                           MissionCost.ToString("N0") + ").");
                return false;
            }
            MissionsRun++;
            MissionCooldownLeft = MissionCooldown;
            float roll = _forcedMissionRoll ??
                         UnityEngine.Random.value;
            _forcedMissionRoll = null;
            if (roll < MissionSuccessChance)
            {
                MissionsSucceeded++;
                IntelSecondsLeft = IntelDuration;
                PredictedTargetName = PredictRaidTarget();
                SetMessage("Bocoran agen: raid diperkirakan " +
                           RaidTimerText(false) + ", target " +
                           PredictedTargetName + ".");
                OnChanged?.Invoke();
                return true;
            }
            eco.AddHeat(6f);
            SetMessage("Misi gagal: agen hampir ketahuan, " +
                       "Heat +6.");
            OnChanged?.Invoke();
            return false;
        }

        string PredictRaidTarget()
        {
            var eco = EconomyAndHeatManager.Instance;
            BuildingBase best = null;
            float bestHeat = -1f;
            if (eco != null)
                foreach (var b in eco.Buildings)
                {
                    if (b == null || !b.IsPlaced ||
                        !b.IsOperational ||
                        b is SafeHouseBuilding)
                        continue;
                    if (b.heatGeneratedPerTick > bestHeat)
                    {
                        bestHeat = b.heatGeneratedPerTick;
                        best = b;
                    }
                }
            return best != null ? best.buildingName : "-";
        }

        /// <summary>Estimasi detik menuju Heat 100 (raid) dari
        /// laju heat teramati; -1 bila heat tidak naik.</summary>
        public float EstimatedRaidSeconds
        {
            get
            {
                var eco = EconomyAndHeatManager.Instance;
                if (eco == null) return -1f;
                if (eco.GlobalHeat >= 100f) return 0f;
                float rate = _heatRate;
                if (rate < 0.02f)
                {
                    rate = 0f;
                    foreach (var b in eco.Buildings)
                        if (b != null && b.IsOperational)
                            rate += b.heatGeneratedPerTick;
                }
                if (rate < 0.02f) return -1f;
                return Mathf.Min(999f,
                    (100f - eco.GlobalHeat) / rate);
            }
        }

        public string RaidTimerText(bool english)
        {
            float seconds = EstimatedRaidSeconds;
            if (seconds < 0f)
                return english ? "no raid in sight (heat flat)"
                               : "raid belum terlihat (heat datar)";
            int s = Mathf.CeilToInt(seconds);
            return english
                ? "raid in ~" + s + "s"
                : "raid ±" + s + " detik lagi";
        }

        // ------------------------------------------------ visual
        Material DashMaterial()
        {
            if (_dashMaterial != null) return _dashMaterial;
            _dashMaterial = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            _dashMaterial.SetColor("_BaseColor",
                new Color(1f, 0.62f, 0.10f));
            _dashMaterial.SetColor("_EmissionColor",
                new Color(0.85f, 0.42f, 0.04f));
            _dashMaterial.EnableKeyword("_EMISSION");
            return _dashMaterial;
        }

        Material HatchMaterial()
        {
            if (_hatchMaterial != null) return _hatchMaterial;
            _hatchMaterial = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            _hatchMaterial.SetColor("_BaseColor",
                new Color(0.16f, 0.17f, 0.19f));
            return _hatchMaterial;
        }

        Material CrateMaterial()
        {
            if (_crateMaterial != null) return _crateMaterial;
            _crateMaterial = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            _crateMaterial.SetColor("_BaseColor",
                new Color(0.45f, 0.30f, 0.16f));
            _crateMaterial.SetColor("_EmissionColor",
                new Color(0.30f, 0.16f, 0.02f));
            _crateMaterial.EnableKeyword("_EMISSION");
            return _crateMaterial;
        }

        /// <summary>Jalur putus-putus amber di permukaan tanah
        /// (penanda rute bawah tanah) + lubang masuk di ujung.</summary>
        GameObject BuildTunnelVisual(NarcoTunnel tunnel)
        {
            var root = new GameObject("Terowongan_" +
                tunnel.A.buildingName + "_" +
                tunnel.B.buildingName);
            Vector3 a = tunnel.A.transform.position;
            Vector3 b = tunnel.B.transform.position;
            float dist = Vector3.Distance(a, b);
            float yaw = Mathf.Atan2(b.x - a.x, b.z - a.z) *
                        Mathf.Rad2Deg;
            int dashes = Mathf.Max(2,
                Mathf.FloorToInt(dist / 3.2f));
            for (int i = 0; i < dashes; i++)
            {
                float f = (i + 0.5f) / dashes;
                var dash = GameObject.CreatePrimitive(
                    PrimitiveType.Cube);
                dash.name = "JalurBawahTanah";
                dash.transform.SetParent(root.transform, false);
                dash.transform.position = Vector3.Lerp(a, b, f) +
                    Vector3.up * 0.16f;
                dash.transform.rotation =
                    Quaternion.Euler(0f, yaw, 0f);
                dash.transform.localScale =
                    new Vector3(0.85f, 0.18f, 1.9f);
                var col = dash.GetComponent<Collider>();
                if (col != null) Kill(col);
                dash.GetComponent<Renderer>().sharedMaterial =
                    DashMaterial();
            }
            foreach (Vector3 end in new[] { a, b })
            {
                var hatch = GameObject.CreatePrimitive(
                    PrimitiveType.Cylinder);
                hatch.name = "LubangTerowongan";
                hatch.transform.SetParent(root.transform, false);
                hatch.transform.position = end +
                    Vector3.up * 0.22f;
                hatch.transform.localScale =
                    new Vector3(2.6f, 0.22f, 2.6f);
                var col = hatch.GetComponent<Collider>();
                if (col != null) Kill(col);
                hatch.GetComponent<Renderer>().sharedMaterial =
                    HatchMaterial();
                var ring = GameObject.CreatePrimitive(
                    PrimitiveType.Cylinder);
                ring.name = "CincinLubang";
                ring.transform.SetParent(root.transform, false);
                ring.transform.position = end +
                    Vector3.up * 0.30f;
                ring.transform.localScale =
                    new Vector3(1.7f, 0.16f, 1.7f);
                var ringCol = ring.GetComponent<Collider>();
                if (ringCol != null) Kill(ringCol);
                ring.GetComponent<Renderer>().sharedMaterial =
                    DashMaterial();
            }
            return root;
        }

        // ------------------------------------------------ save
        /// <summary>Pasangan indeks terowongan terhadap daftar
        /// bangunan pemain (urutan save).</summary>
        public List<(int a, int b, int transfers, int units)>
            ExportTunnels(IReadOnlyList<BuildingBase> order)
        {
            var list = new List<(int, int, int, int)>();
            foreach (var t in _tunnels)
            {
                int ia = IndexOf(order, t.A);
                int ib = IndexOf(order, t.B);
                if (ia < 0 || ib < 0) continue;
                list.Add((ia, ib, t.Transfers, t.UnitsMoved));
            }
            return list;
        }

        static int IndexOf(IReadOnlyList<BuildingBase> order,
                           BuildingBase target)
        {
            if (order == null || target == null) return -1;
            for (int i = 0; i < order.Count; i++)
                if (order[i] == target) return i;
            return -1;
        }

        public void RestoreTunnels(
            List<(int a, int b, int transfers, int units)> data,
            IReadOnlyList<BuildingBase> restored)
        {
            ClearTunnels();
            if (data == null || restored == null) return;
            foreach (var d in data)
            {
                if (d.a < 0 || d.a >= restored.Count ||
                    d.b < 0 || d.b >= restored.Count)
                    continue;
                var a = restored[d.a];
                var b = restored[d.b];
                if (a == null || b == null) continue;
                if (BuildTunnel(a, b, pay: false))
                {
                    var tunnel = _tunnels[_tunnels.Count - 1];
                    tunnel.Transfers = Mathf.Max(0, d.transfers);
                    tunnel.UnitsMoved = Mathf.Max(0, d.units);
                }
            }
            EnsureEndpoints();
        }

        void ClearTunnels()
        {
            foreach (var t in _tunnels)
                if (t.VisualRoot != null) Kill(t.VisualRoot);
            _tunnels.Clear();
            foreach (var p in _pending)
                if (p.Crate != null) Kill(p.Crate);
            _pending.Clear();
        }

        public void ResetUnderground()
        {
            ClearTunnels();
            EndpointA = EndpointB = null;
            RaidsSeen = 0;
            TotalSeizedCash = 0;
            TotalSeizedStock = 0;
            TotalRescuedCash = 0;
            TotalRescuedStock = 0;
            LastRaidText = "";
            AgentLevel = 0;
            MissionsRun = 0;
            MissionsSucceeded = 0;
            MissionCooldownLeft = 0f;
            IntelSecondsLeft = 0f;
            PredictedTargetName = "";
            _forcedMissionRoll = null;
            _heatRate = 0f;
            _lastHeat = -1f;
            EnsureEndpoints();
            SetMessage("Jaringan bawah tanah kosong: bangun " +
                       "Safe House, gali terowongan, rekrut " +
                       "agen ganda.");
            OnChanged?.Invoke();
        }

        public void RestoreState(int agentLevel, int missionsRun,
            int missionsSucceeded, float intelSecondsLeft,
            string predictedTarget, int raidsSeen,
            int seizedCash, int seizedStock,
            int rescuedCash, int rescuedStock)
        {
            Init();
            AgentLevel = Mathf.Clamp(agentLevel, 0, MaxAgentLevel);
            MissionsRun = Mathf.Max(0, missionsRun);
            MissionsSucceeded = Mathf.Max(0, missionsSucceeded);
            IntelSecondsLeft = Mathf.Clamp(intelSecondsLeft, 0f,
                                           IntelDuration);
            PredictedTargetName = predictedTarget ?? "";
            RaidsSeen = Mathf.Max(0, raidsSeen);
            TotalSeizedCash = Mathf.Max(0, seizedCash);
            TotalSeizedStock = Mathf.Max(0, seizedStock);
            TotalRescuedCash = Mathf.Max(0, rescuedCash);
            TotalRescuedStock = Mathf.Max(0, rescuedStock);
            MissionCooldownLeft = 0f;
            EnsureEndpoints();
            SetMessage("Safe house " + SafeHouses().Count +
                       ", terowongan " + _tunnels.Count +
                       ", agen ganda Lv" + AgentLevel + ".");
            OnChanged?.Invoke();
        }
    }
}
