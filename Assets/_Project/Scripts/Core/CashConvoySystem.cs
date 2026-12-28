using UnityEngine;

namespace GameTycoon.Core
{
    /// <summary>
    /// Sistem konvoi uang fisik (Tahap 18): mencatat aliran tas
    /// DirtyCash dari brankas bangunan penghasil uang (Export Dock)
    /// yang dijemput CourierVehicle / Van Uang Lapis Baja dan diantar
    /// ke brankas Laundromat sebelum bisa dicuci. Statistik + isi
    /// brankas per bangunan disimpan SaveLoadManager ke save JSON.
    /// </summary>
    public class CashConvoySystem : MonoBehaviour
    {
        public static CashConvoySystem Instance { get; private set; }

        /// <summary>Total dolar tas uang dijemput dari brankas sumber.</summary>
        public int TotalCollected { get; private set; }
        /// <summary>Total dolar tas uang tiba di brankas Laundromat.</summary>
        public int TotalDelivered { get; private set; }
        /// <summary>Trip konvoi uang yang selesai (tiba di Laundromat).</summary>
        public int TripsCompleted { get; private set; }
        /// <summary>Dolar tas uang yang sedang di jalan di atas kendaraan.</summary>
        public int InTransitCash { get; private set; }

        bool _initialized;

        void Awake() => Init();

        /// <summary>Inisialisasi singleton (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            if (_initialized) return;
            _initialized = true;
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Kurir/van mengangkat tas uang dari brankas sumber.</summary>
        public void NotifyPickup(int amount)
        {
            if (amount <= 0) return;
            TotalCollected += amount;
            InTransitCash += amount;
        }

        /// <summary>Tas uang tiba di brankas Laundromat.</summary>
        public void NotifyDelivered(int amount, bool tripComplete)
        {
            if (amount <= 0) return;
            TotalDelivered += amount;
            InTransitCash = Mathf.Max(0, InTransitCash - amount);
            if (tripComplete) TripsCompleted++;
        }

        /// <summary>Tahap 18: pulihkan statistik konvoi dari save JSON.</summary>
        public void RestoreState(int collected, int delivered, int trips)
        {
            TotalCollected = Mathf.Max(0, collected);
            TotalDelivered = Mathf.Max(0, delivered);
            TripsCompleted = Mathf.Max(0, trips);
            // Muatan kendaraan tidak disimpan (sama seperti barang):
            // tas di jalan saat save tidak kembali setelah load.
            InTransitCash = 0;
        }
    }
}
