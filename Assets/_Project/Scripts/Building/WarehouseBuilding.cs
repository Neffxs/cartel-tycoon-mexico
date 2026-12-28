using UnityEngine;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>
    /// Gudang buffer regional (Tahap 7): menampung RawCrops dari Farm
    /// sebelum ke Lab dan ProcessedGoods dari Lab sebelum ke ExportDock.
    /// Kapasitas terpisah per jenis barang.
    /// </summary>
    public class WarehouseBuilding : BuildingBase
    {
        [Header("Gudang")]
        public int maxCapacity = 40; // per jenis barang

        public int StoredRaw { get; private set; }
        public int StoredProcessed { get; private set; }
        public int StoredGoods => StoredRaw + StoredProcessed;
        /// <summary>Kapasitas per jenis efektif (riset dispatch + level).</summary>
        public int EffectiveMaxCapacity => Mathf.RoundToInt(maxCapacity *
            LevelCapacityMultiplier *
            (ResearchTreeManager.Instance != null
                ? ResearchTreeManager.Instance.WarehouseCapacityMultiplier : 1f) *
            (LieutenantSystem.Instance != null
                ? LieutenantSystem.Instance.CapacityMultiplier(this) : 1f));
        public int TotalStored { get; private set; }

        protected override string StatusText =>
            buildingName + LevelTag + "\nRawCrops: " + StoredRaw + "/" + EffectiveMaxCapacity +
            "\nProcessedGoods: " + StoredProcessed + "/" + EffectiveMaxCapacity + LieutenantTag;

        /// <summary>Tahap 14: pulihkan stok dari save JSON.</summary>
        public void RestoreStock(int raw, int processed, int totalStored)
        {
            StoredRaw = Mathf.Max(0, raw);
            StoredProcessed = Mathf.Max(0, processed);
            TotalStored = Mathf.Max(0, totalStored);
        }

        public int StoredOf(GoodsKind kind) =>
            kind == GoodsKind.RawCrops ? StoredRaw :
            kind == GoodsKind.ProcessedGoods ? StoredProcessed : 0;

        public int FreeSpaceOf(GoodsKind kind) =>
            Mathf.Max(0, EffectiveMaxCapacity - StoredOf(kind));

        /// <summary>Simpan barang; mengembalikan jumlah yang benar-benar masuk.</summary>
        public int TryStore(GoodsKind kind, int amount)
        {
            int accepted = Mathf.Clamp(amount, 0, FreeSpaceOf(kind));
            if (kind == GoodsKind.RawCrops) StoredRaw += accepted;
            else if (kind == GoodsKind.ProcessedGoods) StoredProcessed += accepted;
            else accepted = 0;
            TotalStored += accepted;
            return accepted;
        }

        /// <summary>Ambil barang untuk diantar kurir (jumlah nyata).</summary>
        public int Take(GoodsKind kind, int amount)
        {
            int taken = Mathf.Clamp(amount, 0, StoredOf(kind));
            if (kind == GoodsKind.RawCrops) StoredRaw -= taken;
            else if (kind == GoodsKind.ProcessedGoods) StoredProcessed -= taken;
            else taken = 0;
            return taken;
        }

        // Kompatibilitas API lama (dianggap RawCrops).
        public int FreeSpace => FreeSpaceOf(GoodsKind.RawCrops);
        public int TryStore(int amount) => TryStore(GoodsKind.RawCrops, amount);
        public int TakeGoods(int amount) => Take(GoodsKind.RawCrops, amount);
    }
}
