using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

namespace GameTycoon.Core
{
    /// <summary>Tujuan pasar ekspor global Tahap 51.</summary>
    public enum GlobalDestination
    {
        NorthAmerica = 0, // Amerika Utara: kuota besar, harga sedang
        Europe = 1,       // Eropa: harga tinggi, bea cukai ketat
        Asia = 2,         // Asia: harga tertinggi, kuota kecil
    }

    /// <summary>Jenis upgrade garasi armada Tahap 51.</summary>
    public enum FleetUpgradeKind
    {
        ArmorPlating = 0,        // lapis baja: sitaan berkurang
        SpeedEngine = 1,         // mesin cepat: kurir lebih laju
        HiddenCompartments = 2,  // kompartemen rahasia: muat+rating
    }

    /// <summary>
    /// TAHAP 51: Jalur Ekspor Global, Upgrade Armada &amp;
    /// Kalender Pajak Tahunan. Memperluas ExportDock dan
    /// CourierVehicle tanpa memutus rute lama:
    /// - 3 pasar global (Amerika Utara / Eropa / Asia) dengan
    ///   pengali harga dasar, kuota premium per bulan kalender,
    ///   dan permintaan (demand) yang berfluktuasi tiap siklus
    ///   pasar 45 detik. Unit dalam kuota terjual seharga
    ///   dasar x pengali pasar x demand; unit di atas kuota
    ///   tetap terjual harga dasar lokal (ekspor tidak pernah
    ///   berhenti). Pasar jauh bea cukainya lebih ketat
    ///   (rating penyamaran efektif berkurang).
    /// - Garasi armada: 3 upgrade bertingkat (maks Lv3) dibeli
    ///   CleanCash dan berefek nyata ke semua kurir/van:
    ///   lapis baja mengurangi unit disita di checkpoint,
    ///   mesin cepat menaikkan kecepatan kurir, kompartemen
    ///   rahasia menambah kapasitas + rating penyamaran.
    ///   Visual pelat/spoiler/kompartemen muncul di truk.
    /// - Kalender tahunan: 1 bulan = 3 hari ledger Tahap 23,
    ///   1 tahun = 36 hari. Sep-Okt = panen boom (Farm 1,5x
    ///   lebih cepat), Apr &amp; Des = audit pajak pemerintah
    ///   atas pendapatan Front Business sejak audit terakhir
    ///   (10% dipotong CleanCash; kekurangan jadi Heat).
    ///   Kuota pasar + demand disegarkan tiap awal bulan.
    /// Keadaan disimpan SaveLoadManager ke save JSON yang sama.
    /// </summary>
    public class GlobalTradeSystem : MonoBehaviour
    {
        public static GlobalTradeSystem Instance { get; private set; }

        public const int DestinationCount = 3;
        public const int UpgradeCount = 3;
        public const int MaxUpgradeLevel = 3;
        public const int DaysPerMonth = 3;
        public const float MarketCycleSeconds = 45f;
        public const float HarvestMultiplier = 1.5f;
        public const float TaxRate = 0.10f;

        static readonly float[] BaseMultiplier = { 1.15f, 1.45f, 1.80f };
        static readonly int[] BaseQuota = { 40, 25, 16 };
        static readonly int[] CustomsPenalty = { 0, 5, 10 };
        static readonly int[] UpgradeBaseCost = { 800, 700, 900 };
        static readonly string[] MonthNamesId =
        {
            "Januari", "Februari", "Maret", "April", "Mei", "Juni",
            "Juli", "Agustus", "September", "Oktober", "November",
            "Desember",
        };
        static readonly string[] MonthNamesEn =
        {
            "January", "February", "March", "April", "May", "June",
            "July", "August", "September", "October", "November",
            "December",
        };

        public GlobalDestination Selected { get; private set; } =
            GlobalDestination.NorthAmerica;
        public int MarketCycles { get; private set; }
        public int TotalDays { get; private set; }
        public int TotalTaxPaid { get; private set; }
        public int AuditsDone { get; private set; }
        public int HarvestBoomsSeen { get; private set; }
        public int LastAuditTax { get; private set; }
        public int FrontIncomeBaseline { get; private set; }
        public string LastMessage { get; private set; } =
            "Pasar global terbuka: Amerika Utara.";
        public float MessageTimer { get; private set; }

        public event Action OnChanged;

        readonly float[] _demand = { 1.00f, 1.10f, 0.90f };
        readonly int[] _quotaRemaining = { 40, 25, 16 };
        readonly int[] _shipped = new int[DestinationCount];
        readonly int[] _revenue = new int[DestinationCount];
        readonly int[] _levels = new int[UpgradeCount];

        float _marketTimer;
        float _visualTimer;
        int _lastLedgerDay = -1;
        bool _initialized;

        // -------------------------------------------------- kalender
        public int Year => TotalDays / (DaysPerMonth * 12) + 1;
        public int Month => (TotalDays / DaysPerMonth) % 12 + 1;
        public int DayOfMonth => TotalDays % DaysPerMonth + 1;
        public bool HarvestBoomActive => Month == 9 || Month == 10;
        public bool AuditMonth => Month == 4 || Month == 12;
        /// <summary>Pengali kecepatan Farm saat panen boom.</summary>
        public float CurrentHarvestMultiplier =>
            HarvestBoomActive ? HarvestMultiplier : 1f;
        public string MonthName(bool english) =>
            (english ? MonthNamesEn : MonthNamesId)[Month - 1];
        public string CalendarText(bool english) => english
            ? MonthName(true) + " Year " + Year + ", day " +
              DayOfMonth + "/" + DaysPerMonth
            : MonthName(false) + " Tahun " + Year + ", hari " +
              DayOfMonth + "/" + DaysPerMonth;
        /// <summary>Acara kalender berikutnya (untuk panel).</summary>
        public string NextEventText(bool english)
        {
            for (int ahead = 1; ahead <= 12; ahead++)
            {
                int m = (Month - 1 + ahead) % 12 + 1;
                if (m == 9)
                    return (english ? "Harvest boom: " : "Panen boom: ") +
                        (english ? MonthNamesEn : MonthNamesId)[8] +
                        (english ? " (in " : " (") + ahead +
                        (english ? " mo)" : " bln lagi)");
                if (m == 4 || m == 12)
                    return (english ? "Tax audit: " : "Audit pajak: ") +
                        (english ? MonthNamesEn : MonthNamesId)[m - 1] +
                        (english ? " (in " : " (") + ahead +
                        (english ? " mo)" : " bln lagi)");
            }
            return "-";
        }

        // -------------------------------------------------- pasar
        public float DemandOf(int dest) =>
            _demand[Mathf.Clamp(dest, 0, DestinationCount - 1)];
        public int QuotaRemainingOf(int dest) =>
            _quotaRemaining[Mathf.Clamp(dest, 0, DestinationCount - 1)];
        public int QuotaTotalOf(int dest) =>
            BaseQuota[Mathf.Clamp(dest, 0, DestinationCount - 1)];
        public int ShippedOf(int dest) =>
            _shipped[Mathf.Clamp(dest, 0, DestinationCount - 1)];
        public int RevenueOf(int dest) =>
            _revenue[Mathf.Clamp(dest, 0, DestinationCount - 1)];
        public float PriceMultiplierOf(int dest)
        {
            int d = Mathf.Clamp(dest, 0, DestinationCount - 1);
            return BaseMultiplier[d] * _demand[d];
        }
        public int CustomsPenaltyOf(int dest) =>
            CustomsPenalty[Mathf.Clamp(dest, 0, DestinationCount - 1)];
        public float CurrentPriceMultiplier =>
            PriceMultiplierOf((int)Selected);
        public int CurrentQuotaRemaining =>
            QuotaRemainingOf((int)Selected);
        public int CurrentCustomsPenalty =>
            CustomsPenaltyOf((int)Selected);

        public static string DestinationName(int dest, bool english) =>
            dest switch
            {
                1 => english ? "Europe" : "Eropa",
                2 => "Asia",
                _ => english ? "North America" : "Amerika Utara",
            };

        public void SelectDestination(int dest)
        {
            Selected = (GlobalDestination)Mathf.Clamp(
                dest, 0, DestinationCount - 1);
            SetMessage("Jalur ekspor: " +
                       DestinationName((int)Selected, false) +
                       " x" + CurrentPriceMultiplier.ToString("F2") +
                       ", kuota " + CurrentQuotaRemaining + " unit.");
        }

        /// <summary>
        /// Harga total kiriman terjual di pasar terpilih: unit
        /// dalam kuota premium, sisanya harga dasar lokal.
        /// baseUnitPrice sudah termasuk premium cover Tahap 17.
        /// </summary>
        public int EarnedFor(int soldUnits, float baseUnitPrice)
        {
            if (soldUnits <= 0) return 0;
            int premium = Mathf.Min(soldUnits, CurrentQuotaRemaining);
            int local = soldUnits - premium;
            return Mathf.RoundToInt(
                premium * baseUnitPrice * CurrentPriceMultiplier +
                local * baseUnitPrice);
        }

        /// <summary>Catat kiriman terjual: kuota + statistik pasar.</summary>
        public void CommitExport(int soldUnits, int earned)
        {
            if (soldUnits <= 0) return;
            int d = (int)Selected;
            _quotaRemaining[d] = Mathf.Max(
                0, _quotaRemaining[d] - soldUnits);
            _shipped[d] += soldUnits;
            _revenue[d] += Mathf.Max(0, earned);
            OnChanged?.Invoke();
        }

        /// <summary>
        /// Segarkan demand semua pasar (fluktuasi deterministik
        /// per siklus agar preview dapat diverifikasi).
        /// </summary>
        public void RefreshMarket()
        {
            MarketCycles++;
            for (int i = 0; i < DestinationCount; i++)
                _demand[i] = Mathf.Clamp(
                    1f + 0.35f * Mathf.Sin(
                        MarketCycles * 1.7f + i * 2.1f),
                    0.70f, 1.50f);
            SetMessage("Permintaan pasar berubah: " +
                       DestinationName((int)Selected, false) +
                       " demand x" +
                       DemandOf((int)Selected).ToString("F2") + ".");
        }

        // -------------------------------------------------- garasi
        public int LevelOf(int kind) =>
            _levels[Mathf.Clamp(kind, 0, UpgradeCount - 1)];
        public int ArmorLevel => _levels[0];
        public int SpeedLevel => _levels[1];
        public int CompartmentLevel => _levels[2];
        /// <summary>Sisa sitaan sesudah lapis baja (Lv3 = 55%).</summary>
        public float ArmorSeizureMultiplier =>
            1f - 0.15f * ArmorLevel;
        public float FleetSpeedMultiplier => 1f + 0.12f * SpeedLevel;
        public int CompartmentCapacityBonus => 2 * CompartmentLevel;
        public int CompartmentRatingBonus => 7 * CompartmentLevel;

        public int UpgradeCost(int kind)
        {
            int k = Mathf.Clamp(kind, 0, UpgradeCount - 1);
            if (_levels[k] >= MaxUpgradeLevel) return -1;
            float factor = _levels[k] == 0 ? 1f
                : _levels[k] == 1 ? 1.8f : 3f;
            return Mathf.RoundToInt(UpgradeBaseCost[k] * factor);
        }

        public static string UpgradeName(int kind, bool english) =>
            kind switch
            {
                1 => english ? "Speed Engine" : "Mesin Cepat",
                2 => english ? "Hidden Compartments"
                             : "Kompartemen Rahasia",
                _ => english ? "Armor Plating" : "Lapis Baja",
            };

        public string UpgradeEffectText(int kind, bool english) =>
            kind switch
            {
                1 => english
                    ? "courier speed x" +
                      FleetSpeedMultiplier.ToString("F2")
                    : "kecepatan kurir x" +
                      FleetSpeedMultiplier.ToString("F2"),
                2 => english
                    ? "+" + CompartmentCapacityBonus +
                      " cargo, +" + CompartmentRatingBonus +
                      " concealment rating"
                    : "+" + CompartmentCapacityBonus +
                      " muatan, +" + CompartmentRatingBonus +
                      " rating samaran",
                _ => english
                    ? "seizures x" +
                      ArmorSeizureMultiplier.ToString("F2")
                    : "sitaan x" +
                      ArmorSeizureMultiplier.ToString("F2"),
            };

        /// <summary>Beli upgrade garasi (CleanCash). True bila terbeli.</summary>
        public bool BuyUpgrade(int kind)
        {
            int k = Mathf.Clamp(kind, 0, UpgradeCount - 1);
            int cost = UpgradeCost(k);
            if (cost < 0)
            {
                SetMessage(UpgradeName(k, false) + " sudah Lv" +
                           MaxUpgradeLevel + " (maks).");
                return false;
            }
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null ||
                !eco.TrySpendCleanCash(cost,
                                       LedgerCategory.OtherExpenses))
            {
                SetMessage("CleanCash kurang untuk " +
                           UpgradeName(k, false) + " ($" + cost + ").");
                return false;
            }
            _levels[k]++;
            RefreshFleetVisuals();
            SetMessage("Garasi: " + UpgradeName(k, false) +
                       " Lv" + _levels[k] + " terpasang di armada (-$" +
                       cost + ").");
            return true;
        }

        /// <summary>
        /// Visual upgrade di tiap kurir/van (DontSave, dibuat
        /// ulang tiap sesi): pelat baja samping+depan, spoiler
        /// mesin cepat, kotak kompartemen bawah bak + peti ekstra.
        /// </summary>
        public void RefreshFleetVisuals()
        {
            foreach (var truck in
                     FindObjectsByType<CourierVehicle>(
                         FindObjectsSortMode.None))
            {
                if (truck == null) continue;
                var root = truck.transform.Find("Tahap51GarasiVisual");
                if (root == null)
                {
                    var go = new GameObject("Tahap51GarasiVisual");
                    go.hideFlags = HideFlags.DontSaveInEditor |
                                   HideFlags.DontSaveInBuild;
                    go.transform.SetParent(truck.transform, false);
                    root = go.transform;
                    MakePlate(root, "PelatKiri",
                        new Vector3(-1.02f, 0.85f, 0f),
                        new Vector3(0.14f, 0.75f, 2.7f),
                        new Color(0.30f, 0.34f, 0.38f));
                    MakePlate(root, "PelatKanan",
                        new Vector3(1.02f, 0.85f, 0f),
                        new Vector3(0.14f, 0.75f, 2.7f),
                        new Color(0.30f, 0.34f, 0.38f));
                    MakePlate(root, "PelatDepan",
                        new Vector3(0f, 0.85f, 1.72f),
                        new Vector3(1.9f, 0.75f, 0.14f),
                        new Color(0.24f, 0.28f, 0.32f));
                    MakePlate(root, "SpoilerCepat",
                        new Vector3(0f, 1.72f, -1.78f),
                        new Vector3(1.9f, 0.12f, 0.55f),
                        new Color(0.85f, 0.25f, 0.12f));
                    MakePlate(root, "KompartemenBawah",
                        new Vector3(0f, 0.34f, -0.2f),
                        new Vector3(1.55f, 0.36f, 2.3f),
                        new Color(0.16f, 0.13f, 0.10f));
                    MakePlate(root, "PetiEkstra",
                        new Vector3(0f, 1.55f, -0.9f),
                        new Vector3(1.3f, 0.55f, 0.9f),
                        new Color(0.55f, 0.38f, 0.18f));
                }
                SetChild(root, "PelatKiri", ArmorLevel > 0);
                SetChild(root, "PelatKanan", ArmorLevel > 0);
                SetChild(root, "PelatDepan", ArmorLevel > 0);
                SetChild(root, "SpoilerCepat", SpeedLevel > 0);
                SetChild(root, "KompartemenBawah",
                         CompartmentLevel > 0);
                SetChild(root, "PetiEkstra", CompartmentLevel > 0);
            }
        }

        static void SetChild(Transform root, string name, bool on)
        {
            var child = root.Find(name);
            if (child != null) child.gameObject.SetActive(on);
        }

        static void MakePlate(Transform parent, string name,
                              Vector3 pos, Vector3 scale, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.hideFlags = HideFlags.DontSaveInEditor |
                           HideFlags.DontSaveInBuild;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);
            var renderer = go.GetComponent<Renderer>();
            if (renderer != null)
            {
                var mat = new Material(
                    Shader.Find("Universal Render Pipeline/Lit") ??
                    Shader.Find("Standard"));
                mat.color = color;
                renderer.sharedMaterial = mat;
            }
        }

        // -------------------------------------------------- siklus
        void Awake() => Init();
        void Start() => Init();

        public void Init()
        {
            Instance = this;
            if (_initialized) return;
            _initialized = true;
            var ledger = DailyLedgerManager.Instance;
            _lastLedgerDay = ledger != null ? ledger.CurrentDay : -1;
            RefreshFleetVisuals();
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

        /// <summary>
        /// Majukan pasar + kalender (perekam memanggil manual;
        /// hari kalender mengikuti hari ledger Tahap 23).
        /// </summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            if (MessageTimer > 0f) MessageTimer -= dt;
            _marketTimer += dt;
            if (_marketTimer >= MarketCycleSeconds)
            {
                _marketTimer = 0f;
                RefreshMarket();
            }
            var ledger = DailyLedgerManager.Instance;
            if (ledger != null)
            {
                if (_lastLedgerDay < 0)
                    _lastLedgerDay = ledger.CurrentDay;
                else if (ledger.CurrentDay > _lastLedgerDay)
                {
                    int delta = ledger.CurrentDay - _lastLedgerDay;
                    _lastLedgerDay = ledger.CurrentDay;
                    AdvanceDays(delta);
                }
            }
            _visualTimer -= dt;
            if (_visualTimer <= 0f)
            {
                _visualTimer = 2f;
                if (ArmorLevel + SpeedLevel + CompartmentLevel > 0)
                    RefreshFleetVisuals();
            }
        }

        /// <summary>
        /// Majukan kalender n hari (dipakai Tick dari ledger;
        /// perekam preview mensimulasikan hari berlalu).
        /// Awal bulan: kuota+demand segar, acara musiman jalan.
        /// </summary>
        public void AdvanceDays(int days)
        {
            for (int i = 0; i < days; i++)
            {
                int monthBefore = Month;
                TotalDays++;
                if (Month != monthBefore) OnMonthEntered(Month);
            }
            OnChanged?.Invoke();
        }

        void OnMonthEntered(int month)
        {
            for (int i = 0; i < DestinationCount; i++)
                _quotaRemaining[i] = BaseQuota[i];
            RefreshMarket();
            if (month == 9)
            {
                HarvestBoomsSeen++;
                SetMessage("PANEN BOOM " + MonthName(false) +
                           " Tahun " + Year + ": Farm x" +
                           HarvestMultiplier.ToString("F1") +
                           " lebih cepat sampai Oktober!");
            }
            else if (month == 4 || month == 12) RunTaxAudit();
            else if (month == 1)
                SetMessage("Tahun baru " + Year +
                           ": kuota pasar global disegarkan.");
            else
                SetMessage(MonthName(false) + " Tahun " + Year +
                           ": kuota pasar disegarkan.");
        }

        /// <summary>
        /// Audit pajak pemerintah atas Front Business: 10%
        /// pendapatan legal sejak audit terakhir dipotong dari
        /// CleanCash; kekurangan bayar menaikkan Heat.
        /// </summary>
        public int RunTaxAudit()
        {
            var eco = EconomyAndHeatManager.Instance;
            int frontTotal = 0;
            int frontCount = 0;
            if (eco != null)
                foreach (BuildingBase b in eco.Buildings)
                    if (b is FrontBusinessBuilding front)
                    {
                        frontTotal += front.TotalEarned;
                        frontCount++;
                    }
            int legalSince = Mathf.Max(
                0, frontTotal - FrontIncomeBaseline);
            FrontIncomeBaseline = frontTotal;
            int tax = Mathf.RoundToInt(legalSince * TaxRate);
            LastAuditTax = tax;
            AuditsDone++;
            int paid = 0;
            if (tax > 0 && eco != null)
            {
                paid = Mathf.Min(eco.CleanCash, tax);
                if (paid > 0)
                    eco.TrySpendCleanCash(
                        paid, LedgerCategory.OtherExpenses);
                TotalTaxPaid += paid;
                int debt = tax - paid;
                if (debt > 0)
                    eco.AddHeat(Mathf.Min(15f, debt / 200f));
            }
            SetMessage("AUDIT PAJAK " + MonthName(false) + ": " +
                       frontCount + " bisnis legal, pendapatan $" +
                       legalSince.ToString("N0") + ", pajak 10% = $" +
                       tax.ToString("N0") + " (terbayar $" +
                       paid.ToString("N0") + ").");
            Debug.Log("TAHAP51_AUDIT bulan=" + Month +
                      " front=" + frontCount +
                      " legal=$" + legalSince + " pajak=$" + tax +
                      " terbayar=$" + paid);
            OnChanged?.Invoke();
            return tax;
        }

        void SetMessage(string text)
        {
            LastMessage = text;
            MessageTimer = 6f;
            OnChanged?.Invoke();
        }

        // -------------------------------------------------- save
        public List<float> ExportDemand() =>
            new List<float>(_demand);
        public List<int> ExportQuota() =>
            new List<int>(_quotaRemaining);
        public List<int> ExportShipped() =>
            new List<int>(_shipped);
        public List<int> ExportRevenue() =>
            new List<int>(_revenue);
        public List<int> ExportLevels() =>
            new List<int>(_levels);

        public void ResetGlobalTrade()
        {
            Selected = GlobalDestination.NorthAmerica;
            _demand[0] = 1.00f; _demand[1] = 1.10f; _demand[2] = 0.90f;
            for (int i = 0; i < DestinationCount; i++)
            {
                _quotaRemaining[i] = BaseQuota[i];
                _shipped[i] = 0;
                _revenue[i] = 0;
            }
            for (int i = 0; i < UpgradeCount; i++) _levels[i] = 0;
            MarketCycles = 0;
            TotalDays = 0;
            TotalTaxPaid = 0;
            AuditsDone = 0;
            HarvestBoomsSeen = 0;
            LastAuditTax = 0;
            FrontIncomeBaseline = 0;
            _marketTimer = 0f;
            var ledger = DailyLedgerManager.Instance;
            _lastLedgerDay = ledger != null ? ledger.CurrentDay : -1;
            RefreshFleetVisuals();
            SetMessage("Pasar global terbuka: Amerika Utara.");
        }

        public void RestoreState(
            int selected, List<float> demand, List<int> quota,
            List<int> shipped, List<int> revenue, List<int> levels,
            int marketCycles, int totalDays, int totalTaxPaid,
            int auditsDone, int harvestBooms, int lastAuditTax,
            int frontBaseline)
        {
            Init();
            Selected = (GlobalDestination)Mathf.Clamp(
                selected, 0, DestinationCount - 1);
            for (int i = 0; i < DestinationCount; i++)
            {
                if (demand != null && i < demand.Count)
                    _demand[i] = Mathf.Clamp(demand[i], 0.5f, 2f);
                _quotaRemaining[i] = quota != null && i < quota.Count
                    ? Mathf.Clamp(quota[i], 0, BaseQuota[i])
                    : BaseQuota[i];
                _shipped[i] = shipped != null && i < shipped.Count
                    ? Mathf.Max(0, shipped[i]) : 0;
                _revenue[i] = revenue != null && i < revenue.Count
                    ? Mathf.Max(0, revenue[i]) : 0;
            }
            for (int i = 0; i < UpgradeCount; i++)
                _levels[i] = levels != null && i < levels.Count
                    ? Mathf.Clamp(levels[i], 0, MaxUpgradeLevel) : 0;
            MarketCycles = Mathf.Max(0, marketCycles);
            TotalDays = Mathf.Max(0, totalDays);
            TotalTaxPaid = Mathf.Max(0, totalTaxPaid);
            AuditsDone = Mathf.Max(0, auditsDone);
            HarvestBoomsSeen = Mathf.Max(0, harvestBooms);
            LastAuditTax = Mathf.Max(0, lastAuditTax);
            FrontIncomeBaseline = Mathf.Max(0, frontBaseline);
            var ledger = DailyLedgerManager.Instance;
            _lastLedgerDay = ledger != null ? ledger.CurrentDay : -1;
            RefreshFleetVisuals();
            SetMessage("Ekspor global: " +
                       DestinationName((int)Selected, false) +
                       ", " + CalendarText(false) + ".");
        }
    }
}
