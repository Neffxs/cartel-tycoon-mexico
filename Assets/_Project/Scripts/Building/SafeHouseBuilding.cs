using UnityEngine;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>
    /// TAHAP 52: Rumah Persembunyian (Safe House) yang bisa
    /// dibangun pemain. Tampak seperti rumah tinggal biasa,
    /// tetapi di dalamnya ada brankas tas uang (CashVault) dan
    /// gudang stok tersembunyi. Bila bangunan tetangga dalam
    /// radius perlindungan kena raid polisi, UndergroundNetwork-
    /// System otomatis mengevakuasi 50% dari uang/stok yang
    /// hendak disita ke rumah ini (sisanya benar-benar disita).
    /// Rumah ini sendiri tidak dipilih sebagai target raid
    /// selama masih ada bangunan lain (lokasinya rahasia).
    /// </summary>
    public class SafeHouseBuilding : BuildingBase
    {
        [Header("Safe House")]
        [Tooltip("Radius perlindungan dari raid (unit dunia).")]
        public float rescueRadius = 65f;
        [Tooltip("Kapasitas stok terselamatkan yang ditampung.")]
        public int rescuedStockCapacity = 60;

        /// <summary>Total uang kotor yang pernah diselamatkan.</summary>
        public int TotalRescuedCash { get; private set; }
        /// <summary>Stok terselamatkan yang masih ditampung.</summary>
        public int RescuedStock { get; private set; }
        /// <summary>Total stok yang pernah diselamatkan.</summary>
        public int TotalRescuedStock { get; private set; }

        CashVault _vault;

        /// <summary>Brankas tas uang di dalam rumah (dibuat bila
        /// prefab lama belum punya).</summary>
        public CashVault Vault
        {
            get
            {
                if (_vault == null)
                    _vault = GetComponent<CashVault>();
                if (_vault == null)
                {
                    _vault = gameObject.AddComponent<CashVault>();
                    _vault.capacity = 8000;
                    _vault.collectThreshold = 2000;
                }
                return _vault;
            }
        }

        public int StoredCash => Vault.Stored;
        public int RescuedStockFreeSpace =>
            Mathf.Max(0, rescuedStockCapacity - RescuedStock);

        protected override string StatusText =>
            buildingName + LevelTag +
            "\n🏠 Brankas: $" + StoredCash.ToString("N0") +
            "\nStok selamat: " + RescuedStock + "/" +
            rescuedStockCapacity + LieutenantTag;

        /// <summary>
        /// Terima evakuasi dari raid tetangga: uang masuk
        /// brankas, stok masuk gudang tersembunyi (dijepit
        /// kapasitas; kelebihan tidak tertampung). Mengembalikan
        /// (uang tertampung, stok tertampung).
        /// </summary>
        public (int cash, int stock) ReceiveRescue(int cash, int stock)
        {
            int cashIn = Vault.AddCash(Mathf.Max(0, cash));
            int stockIn = Mathf.Clamp(stock, 0, RescuedStockFreeSpace);
            RescuedStock += stockIn;
            TotalRescuedCash += cashIn;
            TotalRescuedStock += stockIn;
            return (cashIn, stockIn);
        }

        /// <summary>Ambil stok terselamatkan (dipindah ke gudang).</summary>
        public int TakeRescuedStock(int amount)
        {
            int taken = Mathf.Clamp(amount, 0, RescuedStock);
            RescuedStock -= taken;
            return taken;
        }

        /// <summary>Kembalikan stok bila gudang tujuan penuh.</summary>
        public void ReturnRescuedStock(int amount)
        {
            RescuedStock = Mathf.Clamp(RescuedStock + amount, 0,
                                        rescuedStockCapacity);
        }

        /// <summary>Tahap 52: pulihkan keadaan dari save JSON
        /// (isi brankas memakai vaultStored Tahap 18).</summary>
        public void RestoreSafeHouse(int vaultStored,
                                     int rescuedStock,
                                     int totalRescuedCash,
                                     int totalRescuedStock)
        {
            Vault.RestoreStored(vaultStored);
            RescuedStock = Mathf.Clamp(rescuedStock, 0,
                                       rescuedStockCapacity);
            TotalRescuedCash = Mathf.Max(0, totalRescuedCash);
            TotalRescuedStock = Mathf.Max(0, totalRescuedStock);
        }
    }
}
