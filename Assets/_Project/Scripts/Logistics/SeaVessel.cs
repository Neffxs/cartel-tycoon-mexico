using UnityEngine;

namespace GameTycoon.Logistics
{
    /// <summary>
    /// Tahap 36: kapal penyelundupan stylized (Smuggling Speedboat
    /// cepat / Night Cargo Vessel besar). Komponen visual saja:
    /// radar berputar, beacon + lampu navigasi berkedip, muatan peti
    /// tampil saat membawa, buih buritan (wake) membesar saat
    /// berlayar. Pergerakan + goyangan ombak diatur
    /// SeaSmugglingSystem.
    /// </summary>
    public class SeaVessel : MonoBehaviour
    {
        [Header("Kapal")]
        public SeaVesselKind kind = SeaVesselKind.Speedboat;
        public int capacityGoods = 16;
        public float cruiseSpeed = 46f;
        [Tooltip("Harga jual per unit di perairan internasional.")]
        public int pricePerGood = 430;
        [Tooltip("Biaya BBM dasar per pelayaran pulang-pergi.")]
        public int fuelBase = 120;
        [Tooltip("Biaya BBM per unit jarak pulang-pergi.")]
        public float fuelPerUnit = 0.55f;
        [Tooltip("Peluang dasar terdeteksi patroli laut siang hari.")]
        public float baseDetection = 0.20f;

        [Header("Visual")]
        public Transform radar;
        public GameObject goodsVisual;
        public Transform beacon;
        public Transform wake;
        public Transform[] navLights;

        float _time;

        public bool IsSpeedboat => kind == SeaVesselKind.Speedboat;

        public string DisplayName => IsSpeedboat
            ? "Speedboat Penyelundup" : "Kapal Kargo Malam";

        /// <summary>Biaya BBM satu pelayaran pulang-pergi.</summary>
        public int FuelCost(float roundTripDistance) =>
            Mathf.RoundToInt(fuelBase + fuelPerUnit * roundTripDistance);

        /// <summary>Tampilkan peti muatan saat membawa barang.</summary>
        public void SetCargoVisual(int amount)
        {
            if (goodsVisual != null)
                goodsVisual.SetActive(amount > 0);
        }

        /// <summary>
        /// Animasi visual: radar berputar, beacon/lampu navigasi
        /// berkedip (penting terlihat di malam hari), wake buih
        /// membesar mengikuti throttle berlayar.
        /// </summary>
        public void TickVisual(float deltaTime, float throttle)
        {
            _time += deltaTime;
            if (radar != null)
                radar.Rotate(Vector3.up,
                    (140f + 220f * throttle) * deltaTime, Space.Self);
            if (beacon != null)
            {
                float s = 0.55f + 0.45f *
                    Mathf.Abs(Mathf.Sin(_time * 3.6f));
                beacon.localScale = Vector3.one * (0.36f * s);
            }
            if (navLights != null)
                for (int i = 0; i < navLights.Length; i++)
                {
                    if (navLights[i] == null) continue;
                    float s = 0.7f + 0.5f * Mathf.Abs(Mathf.Sin(
                        _time * 2.4f + i * 1.7f));
                    navLights[i].localScale = Vector3.one * (0.30f * s);
                }
            if (wake != null)
            {
                float w = Mathf.Clamp01(throttle);
                wake.gameObject.SetActive(w > 0.05f);
                float baseScale = IsSpeedboat ? 1f : 1.4f;
                wake.localScale = new Vector3(
                    baseScale * (0.45f + 0.65f * w), 1f,
                    baseScale * (0.45f + 1.05f * w));
            }
        }
    }
}
