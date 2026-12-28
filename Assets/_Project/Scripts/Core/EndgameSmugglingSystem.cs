using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

namespace GameTycoon.Core
{
    /// <summary>
    /// TAHAP 54 (TERAKHIR): Penyelundupan Drone/Kapal Selam,
    /// Media Propaganda, Ekstradisi & Kurs Inflasi + QA
    /// Android final. Sistem lama tidak diubah.
    /// - Drone kargo dari Drone Pad: muat 4 ProcessedGoods,
    ///   terbang visual menyeberangi peta, dibayar uang kotor
    ///   $650/barang x faktor kurs saat tiba, Heat kecil.
    /// - Kapal selam narco dari Hidden Cove Dock: muat 20
    ///   ProcessedGoods, berlayar visual setengah tenggelam,
    ///   dibayar $900/barang x faktor kurs, hampir tanpa Heat.
    /// - Stasiun Media: kampanye propaganda $2.000 bersih
    ///   menurunkan TerrorScore 25 & Heat 8 (cooldown 90 dtk),
    ///   gelombang siaran visual dari antena.
    /// - Perjanjian Suaka Politik (anti-ekstradisi) $10.000
    ///   bersih: bila Terror mencapai 5 bintang (perburuan
    ///   federal), perjanjian otomatis aktif sekali — skor
    ///   teror dipotong ke bawah ambang 5, Heat -20, dan
    ///   kekebalan 120 dtk (teror meluruh cepat).
    /// - Distribusi sudut jalan: tiap Street Corner menjual
    ///   1 ProcessedGoods dari gudang tiap 20 dtk seharga
    ///   $180 x faktor kurs (uang kotor, Heat +0,4).
    /// - Kurs Peso/USD dinamis mulai 17,0: bergeser acak
    ///   tiap 30 dtk (14..22). Faktor kurs = kurs/17
    ///   mengalikan semua pembayaran tahap ini.
    /// - QA Android final: target 60 FPS dikunci saat Init
    ///   (Application.targetFrameRate=60, vSync mati agar
    ///   target berlaku). FPS perangkat nyata belum teruji.
    /// Keadaan ikut save JSON Tahap 14.
    /// </summary>
    public class EndgameSmugglingSystem : MonoBehaviour
    {
        public static EndgameSmugglingSystem Instance
        { get; private set; }

        public const int DroneUnits = 4;
        public const int DronePayoutPerUnit = 650;
        public const float DroneTravelSeconds = 7f;
        public const int SubUnits = 20;
        public const int SubPayoutPerUnit = 900;
        public const float SubTravelSeconds = 10f;
        public const int MediaCampaignCost = 2000;
        public const float MediaTerrorReduction = 25f;
        public const float MediaHeatReduction = 8f;
        public const float MediaCooldown = 90f;
        public const int AsylumTreatyCost = 10000;
        public const float AsylumImmunitySeconds = 120f;
        public const float StreetSaleInterval = 20f;
        public const int StreetSalePrice = 180;
        public const float BasePesoRate = 17f;
        public const float RateShiftInterval = 30f;

        public event Action OnChanged;
        public string LastMessage { get; private set; } = "";
        public float MessageTimer { get; private set; }

        // Drone & kapal selam.
        public int DroneFlights { get; private set; }
        public int DroneUnitsShipped { get; private set; }
        public int DroneRevenue { get; private set; }
        public bool DroneActive => _drone != null;
        public float DroneProgress { get; private set; }
        public int SubVoyages { get; private set; }
        public int SubUnitsShipped { get; private set; }
        public int SubRevenue { get; private set; }
        public bool SubActive => _sub != null;
        public float SubProgress { get; private set; }
        GameObject _drone;
        Vector3 _droneFrom;
        float _droneTimer;
        int _dronePayout;
        GameObject _sub;
        Vector3 _subFrom;
        float _subTimer;
        int _subPayout;

        // Media propaganda.
        public int MediaCampaigns { get; private set; }
        public float MediaCooldownLeft =>
            Mathf.Max(0f, _mediaCooldown);
        float _mediaCooldown;
        GameObject _broadcastVisual;
        float _broadcastLeft;

        // Suaka politik / anti-ekstradisi.
        public bool AsylumTreatySigned { get; private set; }
        public int AsylumActivations { get; private set; }
        public float AsylumImmunityLeft =>
            Mathf.Max(0f, _asylumImmunity);
        public bool AsylumImmune => _asylumImmunity > 0f;
        float _asylumImmunity;

        // Distribusi jalanan.
        public int StreetUnitsSold { get; private set; }
        public int StreetRevenue { get; private set; }
        float _streetTimer = StreetSaleInterval;

        // Kurs inflasi Peso/USD.
        public float PesoRate { get; private set; } = BasePesoRate;
        public float PreviousPesoRate { get; private set; } =
            BasePesoRate;
        public int RateShifts { get; private set; }
        public float InflationFactor => PesoRate / BasePesoRate;
        float _rateTimer = RateShiftInterval;

        float _animTime;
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
            // QA Android final: kunci target 60 FPS.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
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
            var eco = EconomyAndHeatManager.Instance;

            // Drone terbang ke timur lalu membayar.
            if (_drone != null)
            {
                _droneTimer += dt;
                DroneProgress = Mathf.Clamp01(
                    _droneTimer / DroneTravelSeconds);
                float bob = Mathf.Sin(_animTime * 6f) * 0.35f;
                _drone.transform.position = _droneFrom +
                    Vector3.right * (DroneProgress * 72f) +
                    Vector3.up * (Mathf.Sin(
                        DroneProgress * Mathf.PI) * 5f + bob);
                SpinRotors(_drone);
                if (DroneProgress >= 1f) ArriveDrone();
            }

            // Kapal selam berlayar ke selatan menyusuri pantai.
            if (_sub != null)
            {
                _subTimer += dt;
                SubProgress = Mathf.Clamp01(
                    _subTimer / SubTravelSeconds);
                _sub.transform.position = _subFrom +
                    (Vector3.right * 18f + Vector3.back * 58f) * SubProgress +
                    Vector3.up *
                    (Mathf.Sin(_animTime * 1.6f) * 0.22f);
                if (SubProgress >= 1f) ArriveSub();
            }

            // Gelombang siaran propaganda.
            if (_mediaCooldown > 0f) _mediaCooldown -= dt;
            if (_broadcastVisual != null)
            {
                _broadcastLeft -= dt;
                float s = 1f + (3f - Mathf.Max(0f,
                    _broadcastLeft)) * 7f;
                _broadcastVisual.transform.localScale =
                    new Vector3(s, 1f, s);
                if (_broadcastLeft <= 0f)
                {
                    Kill(_broadcastVisual);
                    _broadcastVisual = null;
                }
            }

            // Suaka: aktif otomatis saat 5 bintang.
            if (_asylumImmunity > 0f)
            {
                _asylumImmunity -= dt;
                if (eco != null) eco.ReduceTerror(dt * 0.6f);
            }
            else if (AsylumTreatySigned && eco != null &&
                     eco.TerrorStars >= 5)
                ActivateAsylum();

            // Penjualan sudut jalan berkala.
            _streetTimer -= dt;
            if (_streetTimer <= 0f)
            {
                _streetTimer = StreetSaleInterval;
                ProcessStreetSales();
            }

            // Kurs Peso/USD bergeser berkala.
            _rateTimer -= dt;
            if (_rateTimer <= 0f)
            {
                _rateTimer = RateShiftInterval;
                ShiftPesoRate(UnityEngine.Random.Range(
                    -0.45f, 0.45f));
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
            Debug.Log("TAHAP54 " + message);
        }

        Material Mat(string key, Color color)
        {
            if (_mats.TryGetValue(key, out var m) && m != null)
                return m;
            m = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            m.enableInstancing = true;
            m.SetColor("_BaseColor", color);
            _mats[key] = m;
            return m;
        }

        /// <summary>
        /// Fase B: material URP transparan sungguhan (cincin
        /// sinyal, cakram rotor, riak air). Blend factor wajib
        /// disetel eksplisit: default URP Lit hasil new Material
        /// adalah _SrcBlend=One/_DstBlend=Zero (opaque) dan
        /// menyetel _Surface/_Blend dari script tidak menjalankan
        /// logika ShaderGUI yang mengubahnya, sehingga tanpa ini
        /// alpha diabaikan dan cincin jadi cakram solid.
        /// </summary>
        Material MatTransparan(string key, Color color)
        {
            // Alpha rendah: gelombang halus, bukan cakram pekat.
            if (color.a > 0.45f) color.a = 0.45f;
            var m = Mat(key, color);
            m.SetColor("_BaseColor", color); // segarkan cache lama
            m.SetFloat("_Surface", 1f); // Transparent
            m.SetFloat("_Blend", 0f);   // Alpha blend
            m.SetFloat("_SrcBlend", (float)UnityEngine
                .Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)UnityEngine
                .Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); // depth write off
            m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_EMISSION");
            // Emission moderat 0.4 (sebelumnya 1.6 pekat).
            m.SetColor("_EmissionColor", new Color(
                color.r * 0.4f, color.g * 0.4f, color.b * 0.4f,
                1f));
            m.renderQueue =
                (int)UnityEngine.Rendering.RenderQueue.Transparent;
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

        public int DronePadCount => PlayerBuildings()
            .FindAll(b => b is DronePadBuilding).Count;
        public int MediaStationCount => PlayerBuildings()
            .FindAll(b => b is MediaStationBuilding).Count;
        public int StreetCornerCount => PlayerBuildings()
            .FindAll(b => b is StreetCornerBuilding).Count;
        public int CoveCount => PlayerBuildings()
            .FindAll(b => b is HiddenCoveDock).Count;

        T First<T>() where T : BuildingBase
        {
            foreach (var b in PlayerBuildings())
                if (b is T t) return t;
            return null;
        }

        /// <summary>Ambil ProcessedGoods dari gudang/lab;
        /// kembalikan jumlah terambil (rollback bila kurang).</summary>
        int TakeProcessed(int units)
        {
            int taken = 0;
            foreach (var b in PlayerBuildings())
            {
                if (taken >= units) break;
                if (b is WarehouseBuilding w)
                    taken += w.Take(GoodsKind.ProcessedGoods,
                                    units - taken);
                else if (b is ProductionBuilding p &&
                         p.outputKind == GoodsKind.ProcessedGoods)
                    taken += p.TakeGoods(units - taken);
            }
            if (taken < units)
            {
                // Kembalikan ke gudang pertama.
                foreach (var b in PlayerBuildings())
                    if (b is WarehouseBuilding w && taken > 0)
                    {
                        w.TryStore(GoodsKind.ProcessedGoods,
                                   taken);
                        break;
                    }
            }
            return taken;
        }

        int Payout(int units, int perUnit) =>
            Mathf.RoundToInt(units * perUnit * InflationFactor);

        // -------------------------------------------------- drone
        public bool LaunchDrone()
        {
            var pad = First<DronePadBuilding>();
            if (pad == null)
            {
                SetMessage("Butuh Drone Pad untuk drone kargo.");
                return false;
            }
            if (_drone != null)
            {
                SetMessage("Drone masih dalam penerbangan.");
                return false;
            }
            if (TakeProcessed(DroneUnits) < DroneUnits)
            {
                SetMessage("Butuh " + DroneUnits +
                           " ProcessedGoods untuk drone.");
                OnChanged?.Invoke();
                return false;
            }
            _dronePayout = Payout(DroneUnits,
                                  DronePayoutPerUnit);
            _droneFrom = pad.transform.position +
                         new Vector3(0f, 2.2f, 0f);
            _drone = BuildDroneVisual(_droneFrom);
            _droneTimer = 0f;
            DroneProgress = 0f;
            DroneFlights++;
            DroneUnitsShipped += DroneUnits;
            SetMessage("Drone kargo berangkat membawa " +
                       DroneUnits + " barang!");
            OnChanged?.Invoke();
            return true;
        }

        GameObject BuildDroneVisual(Vector3 pos)
        {
            var root = new GameObject("DroneKargoTahap54");
            root.transform.position = pos;
            var body = Mat("DroneBodi",
                           new Color(0.16f, 0.18f, 0.22f));
            var accent = Mat("DroneAksen",
                             new Color(0.95f, 0.55f, 0.10f));
            Prim(root.transform, "Bodi", PrimitiveType.Cube,
                 Vector3.zero, new Vector3(2.2f, 0.7f, 2.2f),
                 body);
            Prim(root.transform, "Paket", PrimitiveType.Cube,
                 new Vector3(0f, -0.85f, 0f),
                 new Vector3(1.4f, 1.0f, 1.4f), accent);
            Prim(root.transform, "MataDrone", PrimitiveType.Sphere,
                 new Vector3(1.15f, 0.1f, 0f),
                 Vector3.one * 0.45f,
                 Mat("DroneMata", new Color(1f, 0.25f, 0.2f)));
            foreach (float dx in new[] { -1.5f, 1.5f })
                foreach (float dz in new[] { -1.5f, 1.5f })
                {
                    Prim(root.transform, "Lengan",
                         PrimitiveType.Cube,
                         new Vector3(dx * 0.7f, 0.25f, dz * 0.7f),
                         new Vector3(1.6f, 0.18f, 0.18f), body,
                         new Vector3(0f,
                             dx * dz > 0 ? -45f : 45f, 0f));
                    Prim(root.transform, "Rotor",
                         PrimitiveType.Cylinder,
                         new Vector3(dx, 0.55f, dz),
                         new Vector3(1.7f, 0.08f, 1.7f),
                         MatTransparan("CakramRotorDrone",
                             new Color(0.75f, 0.80f, 0.85f, 0.35f)));
                }
            // Fase B: tali peti + strobo navigasi drone kargo.
            Prim(root.transform, "TaliPeti", PrimitiveType.Cylinder,
                 new Vector3(0f, -0.45f, 0f),
                 new Vector3(0.12f, 0.5f, 0.12f), body);
            Prim(root.transform, "StroboDrone", PrimitiveType.Sphere,
                 new Vector3(0f, 0.65f, 0f), Vector3.one * 0.4f,
                 Mat("StroboDrone", new Color(0.25f, 1f, 0.45f)));
            return root;
        }

        void SpinRotors(GameObject drone)
        {
            foreach (Transform child in drone.transform)
                if (child.name == "Rotor")
                    child.Rotate(0f, 1440f * Time.deltaTime, 0f);
        }

        void ArriveDrone()
        {
            Kill(_drone);
            _drone = null;
            DroneProgress = 0f;
            DroneRevenue += _dronePayout;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
            {
                eco.AddDirtyCash(_dronePayout);
                eco.AddHeat(1.5f);
            }
            SetMessage("Drone tiba: +$" +
                       _dronePayout.ToString("N0") +
                       " uang kotor (kurs " +
                       PesoRate.ToString("F1") + ").");
            OnChanged?.Invoke();
        }

        // --------------------------------------------- kapal selam
        public bool LaunchSubmarine()
        {
            var cove = First<HiddenCoveDock>();
            if (cove == null)
            {
                SetMessage("Butuh Hidden Cove Dock untuk " +
                           "kapal selam narco.");
                return false;
            }
            if (_sub != null)
            {
                SetMessage("Kapal selam masih berlayar.");
                return false;
            }
            if (TakeProcessed(SubUnits) < SubUnits)
            {
                SetMessage("Butuh " + SubUnits +
                           " ProcessedGoods untuk kapal selam.");
                OnChanged?.Invoke();
                return false;
            }
            _subPayout = Payout(SubUnits, SubPayoutPerUnit);
            _subFrom = cove.transform.position +
                       new Vector3(14f, 0.4f, -10f);
            _sub = BuildSubVisual(_subFrom);
            _subTimer = 0f;
            SubProgress = 0f;
            SubVoyages++;
            SubUnitsShipped += SubUnits;
            SetMessage("Kapal selam narco menyelam membawa " +
                       SubUnits + " barang!");
            OnChanged?.Invoke();
            return true;
        }

        GameObject BuildSubVisual(Vector3 pos)
        {
            var root = new GameObject("KapalSelamTahap54");
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            var hull = Mat("SelamLambung",
                           new Color(0.13f, 0.20f, 0.24f));
            var accent = Mat("SelamAksen",
                             new Color(0.85f, 0.70f, 0.15f));
            Prim(root.transform, "Lambung",
                 PrimitiveType.Capsule, Vector3.zero,
                 new Vector3(2.6f, 7.5f, 2.6f), hull,
                 new Vector3(0f, 0f, 90f));
            Prim(root.transform, "MenaraSelam",
                 PrimitiveType.Cube, new Vector3(1.5f, 1.7f, 0f),
                 new Vector3(2.6f, 1.6f, 1.6f), hull);
            Prim(root.transform, "Periskop",
                 PrimitiveType.Cylinder,
                 new Vector3(1.9f, 3.1f, 0f),
                 new Vector3(0.22f, 0.9f, 0.22f), accent);
            Prim(root.transform, "SiripBelakang",
                 PrimitiveType.Cube, new Vector3(-7.2f, 0.9f, 0f),
                 new Vector3(0.3f, 2.6f, 0.3f), hull);
            Prim(root.transform, "SiripSamping",
                 PrimitiveType.Cube, new Vector3(-7.2f, 0f, 0f),
                 new Vector3(0.3f, 0.3f, 3.4f), hull);
            Prim(root.transform, "GarisKuning",
                 PrimitiveType.Cube, new Vector3(0f, 0.55f, 0f),
                 new Vector3(12f, 0.35f, 2.7f), accent);
            // Riak air di permukaan.
            Prim(root.transform, "Riak", PrimitiveType.Cylinder,
                 new Vector3(0f, -0.55f, 0f),
                 new Vector3(15f, 0.12f, 5f),
                 MatTransparan("RiakAir",
                     new Color(0.45f, 0.80f, 0.88f, 0.45f)));
            // Fase B: buih buritan + lampu menara kapal selam.
            for (int i = 0; i < 4; i++)
                Prim(root.transform, "BuihBuritan",
                     PrimitiveType.Sphere,
                     new Vector3(-8.5f - i * 1.6f, -0.45f,
                                 (i % 2 == 0 ? 0.7f : -0.7f)),
                     Vector3.one * (0.9f - i * 0.15f),
                     MatTransparan("BuihSelam",
                         new Color(0.90f, 0.97f, 1f, 0.55f)));
            Prim(root.transform, "LampuMenaraSelam",
                 PrimitiveType.Sphere, new Vector3(1.5f, 2.7f, 0f),
                 Vector3.one * 0.45f,
                 Mat("LampuSelam", new Color(1f, 0.80f, 0.35f)));
            return root;
        }

        void ArriveSub()
        {
            Kill(_sub);
            _sub = null;
            SubProgress = 0f;
            SubRevenue += _subPayout;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
            {
                eco.AddDirtyCash(_subPayout);
                eco.AddHeat(0.5f);
            }
            SetMessage("Kapal selam tiba: +$" +
                       _subPayout.ToString("N0") +
                       " uang kotor, nyaris tak terdeteksi!");
            OnChanged?.Invoke();
        }

        // -------------------------------------------------- media
        public bool LaunchMediaCampaign()
        {
            var station = First<MediaStationBuilding>();
            if (station == null)
            {
                SetMessage("Butuh Stasiun Media untuk " +
                           "propaganda.");
                return false;
            }
            if (_mediaCooldown > 0f)
            {
                SetMessage("Kampanye media cooldown " +
                           Mathf.CeilToInt(_mediaCooldown) +
                           " dtk lagi.");
                return false;
            }
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null ||
                !eco.TrySpendCleanCash(MediaCampaignCost))
            {
                SetMessage("Butuh $" +
                           MediaCampaignCost.ToString("N0") +
                           " uang bersih untuk kampanye media.");
                OnChanged?.Invoke();
                return false;
            }
            eco.ReduceTerror(MediaTerrorReduction);
            eco.ReduceHeat(MediaHeatReduction);
            MediaCampaigns++;
            _mediaCooldown = MediaCooldown;
            Kill(_broadcastVisual);
            _broadcastVisual = new GameObject("SiaranTahap54");
            _broadcastVisual.transform.position =
                station.transform.position +
                new Vector3(0f, 9f, 0f);
            // Fase B: BUKAN bola/silinder magenta polos — cincin
            // gelombang sinyal taktis transparan cyan+emas.
            for (int i = 0; i < 3; i++)
                Prim(_broadcastVisual.transform, "CincinSiaran" + i,
                     PrimitiveType.Cylinder,
                     new Vector3(0f, i * 1.6f, 0f),
                     new Vector3(1f - i * 0.22f, 0.10f,
                                 1f - i * 0.22f),
                     MatTransparan("CincinSiaran" + i,
                         i == 1 ? new Color(0.95f, 0.78f, 0.30f, 0.34f)
                                : new Color(0.20f, 0.85f, 0.90f, 0.38f)));
            Prim(_broadcastVisual.transform, "SinarSiaran",
                 PrimitiveType.Cylinder, new Vector3(0f, 4f, 0f),
                 new Vector3(0.30f, 8f, 0.30f),
                 MatTransparan("SinarSiaran",
                     new Color(0.20f, 0.85f, 0.90f, 0.22f)));
            _broadcastLeft = 3f;
            SetMessage("Propaganda disiarkan: Terror -" +
                       MediaTerrorReduction +
                       ", Heat -" + MediaHeatReduction + ".");
            OnChanged?.Invoke();
            return true;
        }

        // -------------------------------------------------- suaka
        public bool SignAsylumTreaty()
        {
            if (AsylumTreatySigned)
            {
                SetMessage("Perjanjian suaka sudah aktif.");
                return false;
            }
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null ||
                !eco.TrySpendCleanCash(AsylumTreatyCost))
            {
                SetMessage("Butuh $" +
                           AsylumTreatyCost.ToString("N0") +
                           " uang bersih untuk suaka politik.");
                OnChanged?.Invoke();
                return false;
            }
            AsylumTreatySigned = true;
            SetMessage("Perjanjian suaka politik ditandatangani: " +
                       "ekstradisi diblokir saat 5 bintang!");
            OnChanged?.Invoke();
            return true;
        }

        void ActivateAsylum()
        {
            var eco = EconomyAndHeatManager.Instance;
            AsylumTreatySigned = false;
            AsylumActivations++;
            _asylumImmunity = AsylumImmunitySeconds;
            if (eco != null)
            {
                // Potong skor ke bawah ambang 5 bintang (85).
                float excess = eco.TerrorScore -
                    (EconomyAndHeatManager
                        .TerrorStarThresholds[4] - 6f);
                if (excess > 0f) eco.ReduceTerror(excess);
                eco.ReduceHeat(20f);
            }
            SetMessage("SUAKA AKTIF: ekstradisi digagalkan, " +
                       "perburuan federal mereda!");
            OnChanged?.Invoke();
        }

        // --------------------------------------------- jalanan
        public void ProcessStreetSales()
        {
            int corners = StreetCornerCount;
            if (corners <= 0) return;
            int sold = 0;
            for (int i = 0; i < corners; i++)
                if (TakeProcessed(1) >= 1) sold++;
            if (sold <= 0) return;
            int revenue = Payout(sold, StreetSalePrice);
            StreetUnitsSold += sold;
            StreetRevenue += revenue;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
            {
                eco.AddDirtyCash(revenue);
                eco.AddHeat(0.4f * sold);
            }
            SetMessage("Distribusi jalanan: " + sold +
                       " barang terjual +$" +
                       revenue.ToString("N0") + ".");
            OnChanged?.Invoke();
        }

        // -------------------------------------------------- kurs
        public void ShiftPesoRate(float delta)
        {
            PreviousPesoRate = PesoRate;
            PesoRate = Mathf.Clamp(PesoRate + delta, 14f, 22f);
            RateShifts++;
            SetMessage("Kurs Peso/USD kini " +
                       PesoRate.ToString("F2") +
                       " (faktor pembayaran x" +
                       InflationFactor.ToString("F2") + ").");
            OnChanged?.Invoke();
        }

        // --------------------------------------------- reset/save
        public void ResetEndgame()
        {
            Kill(_drone); _drone = null;
            Kill(_sub); _sub = null;
            Kill(_broadcastVisual); _broadcastVisual = null;
            DroneFlights = DroneUnitsShipped = DroneRevenue = 0;
            SubVoyages = SubUnitsShipped = SubRevenue = 0;
            DroneProgress = SubProgress = 0f;
            MediaCampaigns = 0;
            _mediaCooldown = 0f;
            AsylumTreatySigned = false;
            AsylumActivations = 0;
            _asylumImmunity = 0f;
            StreetUnitsSold = StreetRevenue = 0;
            _streetTimer = StreetSaleInterval;
            PesoRate = PreviousPesoRate = BasePesoRate;
            RateShifts = 0;
            _rateTimer = RateShiftInterval;
            LastMessage = "";
            OnChanged?.Invoke();
        }

        public void RestoreState(int droneFlights, int droneUnits,
            int droneRevenue, int subVoyages, int subUnits,
            int subRevenue, int mediaCampaigns, bool asylumSigned,
            int asylumActivations, int streetSold,
            int streetRevenue, float pesoRate, int rateShifts)
        {
            ResetEndgame();
            DroneFlights = droneFlights;
            DroneUnitsShipped = droneUnits;
            DroneRevenue = droneRevenue;
            SubVoyages = subVoyages;
            SubUnitsShipped = subUnits;
            SubRevenue = subRevenue;
            MediaCampaigns = mediaCampaigns;
            AsylumTreatySigned = asylumSigned;
            AsylumActivations = asylumActivations;
            StreetUnitsSold = streetSold;
            StreetRevenue = streetRevenue;
            PesoRate = pesoRate > 0f
                ? Mathf.Clamp(pesoRate, 14f, 22f) : BasePesoRate;
            PreviousPesoRate = PesoRate;
            RateShifts = rateShifts;
            OnChanged?.Invoke();
        }
    }
}
