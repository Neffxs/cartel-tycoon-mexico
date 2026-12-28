using UnityEngine;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>
    /// Bangunan Packaging &amp; Concealment (Tahap 17): menerima
    /// ProcessedGoods dari Lab/Warehouse lewat truk kurir, lalu
    /// mengemasnya satu per satu ke dalam komoditas legal penyamar
    /// (peti alpukat / kaleng kopi / suku cadang, dipilih di panel
    /// SAMARAN) dengan biaya CleanCash per unit. Hasilnya stok
    /// ConcealedGoods ber-rating penyamaran yang diambil kurir ke
    /// Export Dock untuk melewati inspeksi checkpoint. Rating stok
    /// adalah rata-rata tertimbang rating tiap unit yang dikemas,
    /// jadi mengganti cover di tengah jalan tidak mengarang rating
    /// stok lama. Bila CleanCash kurang, pengemasan berhenti menunggu.
    /// </summary>
    public class PackagingAndConcealment : BuildingBase
    {
        [Header("Pengemasan")]
        [Tooltip("Detik per unit ProcessedGoods dikemas (Lv1).")]
        public float packInterval = 1.4f;
        public int inputCapacity = 24;
        public int outputCapacity = 20;

        /// <summary>ProcessedGoods menunggu dikemas.</summary>
        public int StoredInput { get; private set; }
        /// <summary>Barang tersamar siap diambil kurir ke Export Dock.</summary>
        public int StoredConcealed { get; private set; }
        public int TotalPacked { get; private set; }

        /// <summary>Rating rata-rata stok tersamar saat ini (0-100).</summary>
        public int StockRating { get; private set; }
        /// <summary>Cover terakhir yang dipakai mengemas stok.</summary>
        public CoverKind StockCover { get; private set; } = CoverKind.None;

        public int EffectiveInputCapacity => Mathf.RoundToInt(
            inputCapacity * LevelCapacityMultiplier);
        public int EffectiveOutputCapacity => Mathf.RoundToInt(
            outputCapacity * LevelCapacityMultiplier);
        public int InputFreeSpace =>
            Mathf.Max(0, EffectiveInputCapacity - StoredInput);
        public bool OutputFull =>
            StoredConcealed >= EffectiveOutputCapacity;

        /// <summary>Cover aktif pilihan pemain (panel SAMARAN).</summary>
        public CoverKind CurrentCover =>
            ConcealmentSystem.Instance != null
                ? ConcealmentSystem.Instance.SelectedCover
                : CoverKind.AvocadoCrates;

        /// <summary>Rating unit berikutnya yang dikemas di sini.</summary>
        public int CurrentRating =>
            ConcealmentSystem.RatingFor(CurrentCover, Level);

        float _timer;
        bool _waitingCash;

        protected override string StatusText =>
            buildingName + LevelTag +
            "\nSamaran: " +
            ConcealmentSystem.DefinitionOf(CurrentCover).name +
            " " + CurrentRating + "%" +
            "\nProses: " + StoredInput + "/" + EffectiveInputCapacity +
            "  Siap: " + StoredConcealed + "/" +
            EffectiveOutputCapacity +
            (_waitingCash ? "\nCleanCash kurang!" : "") +
            LieutenantTag;

        protected override void OnBuildingTick(float deltaTime)
        {
            if (StoredInput <= 0 || OutputFull) { _timer = 0f; return; }
            float interval = packInterval /
                             Mathf.Max(0.1f, LevelSpeedMultiplier);
            _timer += deltaTime;
            while (_timer >= interval && StoredInput > 0 && !OutputFull)
            {
                var def = ConcealmentSystem.DefinitionOf(CurrentCover);
                var eco = EconomyAndHeatManager.Instance;
                if (def.costPerUnit > 0 && eco != null &&
                    !eco.TrySpendCleanCash(def.costPerUnit))
                {
                    _waitingCash = true;
                    _timer = 0f; // coba lagi tick berikut
                    return;
                }
                _waitingCash = false;
                _timer -= interval;
                StoredInput--;
                // Rating stok = rata-rata tertimbang unit lama + baru.
                StockRating = Mathf.RoundToInt(
                    (StockRating * StoredConcealed + CurrentRating) /
                    (float)(StoredConcealed + 1));
                StockCover = CurrentCover;
                StoredConcealed++;
                TotalPacked++;
            }
        }

        /// <summary>Terima ProcessedGoods dari kurir (jumlah nyata).</summary>
        public int AddInput(int amount)
        {
            int accepted = Mathf.Clamp(amount, 0, InputFreeSpace);
            StoredInput += accepted;
            return accepted;
        }

        /// <summary>
        /// Ambil barang tersamar untuk diantar kurir ke Export Dock,
        /// beserta rating &amp; cover stoknya untuk inspeksi checkpoint.
        /// </summary>
        public int TakeConcealed(int amount, out int rating,
                                 out CoverKind cover)
        {
            int taken = Mathf.Clamp(amount, 0, StoredConcealed);
            rating = taken > 0 ? StockRating : 0;
            cover = taken > 0 ? StockCover : CoverKind.None;
            StoredConcealed -= taken;
            if (StoredConcealed <= 0)
            {
                StockRating = 0;
                StockCover = CoverKind.None;
            }
            return taken;
        }

        /// <summary>Tahap 17: pulihkan stok dari save JSON.</summary>
        public void RestoreStock(int storedInput, int storedConcealed,
                                 int totalPacked, int stockRating,
                                 CoverKind stockCover)
        {
            StoredInput = Mathf.Max(0, storedInput);
            StoredConcealed = Mathf.Max(0, storedConcealed);
            TotalPacked = Mathf.Max(0, totalPacked);
            StockRating = StoredConcealed > 0
                ? Mathf.Clamp(stockRating, 0, 100) : 0;
            StockCover = StoredConcealed > 0 ? stockCover : CoverKind.None;
        }
    }
}
