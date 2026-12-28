using UnityEngine;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>Jenis barang rantai produksi Tahap 7.</summary>
    public enum GoodsKind
    {
        None = 0,
        RawCrops = 1,       // panen mentah dari Farm
        ProcessedGoods = 2, // hasil olahan Lab, nilai ekspor tinggi
        ConcealedGoods = 3, // ProcessedGoods tersamar komoditas legal (Tahap 17)
        CashBags = 4,       // tas DirtyCash fisik brankas -> Laundromat (Tahap 18)
    }

    /// <summary>
    /// Bangunan produksi bertingkat (Tahap 7):
    /// - Farm: tanpa input, menghasilkan RawCrops tiap productionInterval.
    /// - Lab: mengonsumsi inputPerCycle RawCrops dari stok input menjadi
    ///   ProcessedGoods bernilai tinggi.
    /// Barang hanya berpindah lewat truk kurir fisik (CourierVehicle),
    /// tidak ada lagi transfer simulasi instan.
    /// </summary>
    public class ProductionBuilding : BuildingBase
    {
        [Header("Produksi")]
        public GoodsKind outputKind = GoodsKind.RawCrops;
        [Tooltip("None = produksi dari nol (Farm). RawCrops = refine (Lab).")]
        public GoodsKind inputKind = GoodsKind.None;
        [Tooltip("Input yang dikonsumsi per siklus refine.")]
        public int inputPerCycle = 0;
        public float productionInterval = 4f;
        public int goodsPerCycle = 1;
        public int maxCapacity = 20;
        public int inputCapacity = 24;

        /// <summary>Stok output siap diambil kurir.</summary>
        public int StoredGoods { get; private set; }
        /// <summary>Stok bahan input menunggu diolah (Lab).</summary>
        public int StoredInput { get; private set; }
        /// <summary>Kapasitas output efektif (riset + level bangunan).</summary>
        public int EffectiveMaxCapacity => Mathf.RoundToInt(maxCapacity *
            LevelCapacityMultiplier *
            (ResearchTreeManager.Instance != null
                ? ResearchTreeManager.Instance.ProductionCapacityMultiplier : 1f) *
            (LieutenantSystem.Instance != null
                ? LieutenantSystem.Instance.CapacityMultiplier(this) : 1f));
        /// <summary>Kapasitas input efektif (riset + level).</summary>
        public int EffectiveInputCapacity => Mathf.RoundToInt(inputCapacity *
            LevelCapacityMultiplier *
            (ResearchTreeManager.Instance != null
                ? ResearchTreeManager.Instance.ProductionCapacityMultiplier : 1f));
        /// <summary>Interval produksi efektif (riset kecepatan + level).</summary>
        public float EffectiveInterval
        {
            get
            {
                float mult = LevelSpeedMultiplier;
                var r = ResearchTreeManager.Instance;
                if (r != null)
                    mult *= inputKind == GoodsKind.None
                        ? r.FarmSpeedMultiplier : r.LabSpeedMultiplier;
                if (LieutenantSystem.Instance != null)
                    mult *= LieutenantSystem.Instance
                        .ProductionSpeedMultiplier(this);
                // Tahap 51: panen boom kalender (Sep-Okt) Farm x1,5.
                if (inputKind == GoodsKind.None &&
                    GlobalTradeSystem.Instance != null)
                    mult *= GlobalTradeSystem.Instance
                        .CurrentHarvestMultiplier;
                // Tahap 53: moral pekerja + kekeringan farm
                // (menara air melindungi farm dari kekeringan).
                if (DisasterMoraleVassalSystem.Instance != null)
                    mult *= DisasterMoraleVassalSystem.Instance
                        .ProductionMultiplier(this);
                return productionInterval / Mathf.Max(0.1f, mult);
            }
        }
        /// <summary>Barang per siklus efektif (Chemist di Lab: +1).</summary>
        public int EffectiveGoodsPerCycle => goodsPerCycle +
            (LieutenantSystem.Instance != null
                ? LieutenantSystem.Instance.ProductionBonusGoods(this) : 0);
        public bool IsFull => StoredGoods >= EffectiveMaxCapacity;
        public int InputFreeSpace => Mathf.Max(0, EffectiveInputCapacity - StoredInput);
        public int TotalRefined { get; private set; }

        float _timer;

        protected override string StatusText =>
            inputKind == GoodsKind.None
                ? buildingName + LevelTag + "\nRawCrops: " + StoredGoods + "/" + EffectiveMaxCapacity + LieutenantTag
                : buildingName + LevelTag + "\nRawCrops: " + StoredInput + "/" + EffectiveInputCapacity +
                  "\nProcessedGoods: " + StoredGoods + "/" + EffectiveMaxCapacity + LieutenantTag;

        protected override void OnBuildingTick(float deltaTime)
        {
            if (IsFull) { _timer = 0f; return; }
            if (inputKind != GoodsKind.None && StoredInput < inputPerCycle)
            {
                _timer = 0f; // menunggu kiriman kurir
                return;
            }
            _timer += deltaTime;
            while (_timer >= EffectiveInterval && !IsFull &&
                   (inputKind == GoodsKind.None || StoredInput >= inputPerCycle))
            {
                _timer -= EffectiveInterval;
                if (inputKind != GoodsKind.None)
                {
                    StoredInput -= inputPerCycle;
                    TotalRefined += EffectiveGoodsPerCycle;
                }
                StoredGoods = Mathf.Min(EffectiveMaxCapacity,
                                        StoredGoods + EffectiveGoodsPerCycle);
            }
        }

        /// <summary>Tahap 14: pulihkan stok dari save JSON.</summary>
        public void RestoreStock(int storedGoods, int storedInput, int totalRefined)
        {
            StoredGoods = Mathf.Max(0, storedGoods);
            StoredInput = Mathf.Max(0, storedInput);
            TotalRefined = Mathf.Max(0, totalRefined);
        }

        /// <summary>Terima kiriman bahan input dari kurir.</summary>
        public int AddInput(GoodsKind kind, int amount)
        {
            if (kind != inputKind || amount <= 0) return 0;
            int accepted = Mathf.Clamp(amount, 0, InputFreeSpace);
            StoredInput += accepted;
            return accepted;
        }

        /// <summary>Ambil output untuk diantar kurir (jumlah nyata).</summary>
        public int TakeGoods(int amount)
        {
            int taken = Mathf.Clamp(amount, 0, StoredGoods);
            StoredGoods -= taken;
            return taken;
        }
    }
}
