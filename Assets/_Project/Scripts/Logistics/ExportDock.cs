using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;

namespace GameTycoon.Logistics
{
    /// <summary>
    /// Export Dock (Tahap 7): ProcessedGoods yang diantar truk kurir
    /// diekspor menjadi DirtyCash besar (pricePerGood per unit, jauh di
    /// atas nilai RawCrops). RawCrops mentah tidak diterima di sini.
    ///
    /// Tahap 18: hasil ekspor TIDAK lagi masuk saldo DirtyCash global
    /// secara instan. Uang menumpuk fisik sebagai tas uang terlihat di
    /// brankas dock (CashVault) sampai batas brankas; brankas penuh =
    /// ekspor berhenti (kiriman menunggu di truk/Packaging) sampai
    /// konvoi uang menjemput tas dan mengantarnya ke Laundromat.
    /// </summary>
    public class ExportDock : BuildingBase
    {
        [Header("Ekspor")]
        [Tooltip("DirtyCash per ProcessedGoods yang diekspor.")]
        public int pricePerGood = 300;

        /// <summary>
        /// Harga ekspor efektif (level + riset catalysts + letnan +
        /// Tahap 32: Black Market Boom x1,5 selama peristiwa aktif).
        /// </summary>
        public int EffectivePrice => Mathf.RoundToInt(pricePerGood *
            (Level == 1 ? 1f : Level == 2 ? 1.25f : 1.5f) *
            (ResearchTreeManager.Instance != null
                ? ResearchTreeManager.Instance.ExportValueMultiplier : 1f) *
            (LieutenantSystem.Instance != null
                ? LieutenantSystem.Instance.ExportPriceMultiplier(this) : 1f) *
            DynamicWorldEventManager.CurrentExportMultiplier);

        public int GoodsSold { get; private set; }
        public int DirtyEarned { get; private set; }
        /// <summary>Kiriman yang lolos / disita di checkpoint (Tahap 17).</summary>
        public int ShipmentsPassed { get; private set; }
        public int ShipmentsFailed { get; private set; }
        public int GoodsSeized { get; private set; }

        CashVault _vault;

        /// <summary>
        /// Brankas tas uang dock (Tahap 18). Dibuat otomatis bila
        /// prefab lama belum punya komponen CashVault.
        /// </summary>
        public CashVault Vault
        {
            get
            {
                if (_vault == null) _vault = GetComponent<CashVault>();
                if (_vault == null)
                {
                    _vault = gameObject.AddComponent<CashVault>();
                    _vault.capacity = 6000;
                    _vault.collectThreshold = 1500;
                }
                return _vault;
            }
        }

        protected override string StatusText =>
            buildingName + LevelTag +
            (GlobalTradeSystem.Instance != null
                ? "\nPasar: " + GlobalTradeSystem.DestinationName(
                      (int)GlobalTradeSystem.Instance.Selected, false) +
                  " x" + GlobalTradeSystem.Instance
                      .CurrentPriceMultiplier.ToString("F2") +
                  " kuota " + GlobalTradeSystem.Instance
                      .CurrentQuotaRemaining
                : "") +
            "\nTerjual: " + GoodsSold +
            "  Disita: " + GoodsSeized +
            "\nBrankas: $" + Vault.Stored.ToString("N0") + "/" +
            Vault.EffectiveCapacity.ToString("N0") +
            (Vault.IsFull ? " PENUH!" : "") +
            "\nDirtyCash: $" + DirtyEarned + LieutenantTag;

        protected override void OnBuildingTick(float deltaTime) =>
            Vault.RefreshVisual();

        /// <summary>Tahap 14: pulihkan statistik ekspor dari save JSON.</summary>
        public void RestoreTotals(int goodsSold, int dirtyEarned)
        {
            GoodsSold = Mathf.Max(0, goodsSold);
            DirtyEarned = Mathf.Max(0, dirtyEarned);
        }

        /// <summary>Tahap 18: pulihkan isi brankas dari save JSON.</summary>
        public void RestoreVault(int stored) => Vault.RestoreStored(stored);

        /// <summary>
        /// Terima kiriman ProcessedGoods dari kurir dan ekspor.
        /// Tahap 18: hasil masuk brankas tas uang (dijepit ruang
        /// brankas); mengembalikan DirtyCash yang masuk brankas.
        /// </summary>
        public int DeliverGoods(int amount)
        {
            if (amount <= 0 || !IsOperational) return 0;
            // Tahap 51: unit dalam kuota pasar global terjual
            // premium, sisanya harga dasar (rute lama utuh).
            var global = GlobalTradeSystem.Instance;
            int gross = global != null
                ? global.EarnedFor(amount, EffectivePrice)
                : amount * EffectivePrice;
            int earned = Mathf.Min(gross, Vault.FreeSpace);
            if (earned <= 0) return 0;
            GoodsSold += amount;
            DirtyEarned += earned;
            Vault.AddCash(earned);
            if (global != null) global.CommitExport(amount, earned);
            // Tahap 23: pendapatan kotor ekspor masuk buku harian.
            DailyLedgerManager.RecordIfPresent(
                LedgerCategory.ExportRevenue, earned);
            // Tahap 20: unit terjual menghitung progres kontrak aktif.
            if (DynamicContractManager.Instance != null)
                DynamicContractManager.Instance.NotifyExported(amount);
            return earned;
        }

        /// <summary>
        /// Tahap 17: terima kiriman di checkpoint perbatasan/pelabuhan.
        /// Rating penyamaran kiriman (0-100) menentukan peluang lolos
        /// inspeksi ConcealmentSystem: gagal = sebagian disita + Heat
        /// melonjak; lolos = semua terjual dengan premium harga cover.
        /// Mengembalikan unit yang benar-benar terjual; unit disita
        /// hilang (tidak kembali ke truk). Tanpa ConcealmentSystem di
        /// scene, kiriman lolos penuh seperti perilaku lama.
        ///
        /// Tahap 18: hanya unit yang hasilnya muat di brankas yang
        /// diproses di checkpoint; sisanya tetap di truk menunggu
        /// brankas dijemput konvoi. Brankas penuh = return 0, tidak
        /// ada yang disita, muatan utuh di truk.
        /// </summary>
        public int DeliverShipment(int amount, int rating, CoverKind cover,
                                   out int seized, out int earned)
        {
            seized = 0;
            earned = 0;
            if (amount <= 0 || !IsOperational) return 0;
            float premium =
                ConcealmentSystem.DefinitionOf(cover).priceMultiplier;
            float unitPrice = EffectivePrice * premium;
            // Tahap 51: pasar jauh bea cukainya lebih ketat;
            // harga premium kuota dihitung sesudah inspeksi.
            var global = GlobalTradeSystem.Instance;
            if (global != null)
                rating = Mathf.Clamp(
                    rating - global.CurrentCustomsPenalty, 1, 100);
            float maxUnitPrice = global != null
                ? unitPrice * Mathf.Max(1f,
                      global.CurrentPriceMultiplier)
                : unitPrice;
            int fitsInVault = maxUnitPrice > 0f
                ? Mathf.FloorToInt(Vault.FreeSpace / maxUnitPrice)
                : amount;
            int inspected = Mathf.Min(amount, fitsInVault);
            if (inspected <= 0) return 0; // brankas penuh: ekspor berhenti

            int sold = inspected;
            var concealment = ConcealmentSystem.Instance;
            if (concealment != null)
            {
                var result = concealment.InspectShipment(inspected, rating,
                                                         cover);
                sold = result.sold;
                seized = result.seized;
                if (result.passed) ShipmentsPassed++;
                else ShipmentsFailed++;
                GoodsSeized += seized;
            }
            earned = global != null
                ? global.EarnedFor(sold, unitPrice)
                : Mathf.RoundToInt(sold * unitPrice);
            GoodsSold += sold;
            DirtyEarned += earned;
            if (global != null && sold > 0)
                global.CommitExport(sold, earned);
            if (earned > 0)
            {
                Vault.AddCash(earned);
                // Tahap 23: pendapatan kotor ekspor masuk buku harian.
                DailyLedgerManager.RecordIfPresent(
                    LedgerCategory.ExportRevenue, earned);
            }
            // Tahap 20: hanya unit yang lolos checkpoint dan terjual
            // yang menghitung progres kontrak ekspor dinamis.
            if (sold > 0 && DynamicContractManager.Instance != null)
                DynamicContractManager.Instance.NotifyExported(sold);
            return sold;
        }
    }
}
