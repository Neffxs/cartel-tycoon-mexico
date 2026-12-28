using System;
using UnityEngine;

namespace GameTycoon.Core
{
    /// <summary>Jenis komoditas legal penyamar kiriman (Tahap 17).</summary>
    public enum CoverKind
    {
        None = 0,          // tanpa samaran (kirim langsung, berisiko)
        AvocadoCrates = 1, // peti alpukat: murah, rating sedang
        CoffeeCans = 2,    // kaleng kopi: menengah
        AutoParts = 3,     // suku cadang mobil: mahal, rating tertinggi
    }

    /// <summary>
    /// Sistem penyelundupan &amp; penyamaran komoditas legal (Tahap 17).
    /// ProcessedGoods dikemas di bangunan PackagingAndConcealment ke
    /// dalam barang legal (peti alpukat / kaleng kopi / suku cadang)
    /// sebelum dikirim ke Export Dock (checkpoint perbatasan/pelabuhan).
    /// Tiap kiriman punya rating penyamaran 0-100%: di checkpoint
    /// digulir dadu 0-100, lolos bila guliran &lt; rating. Gagal =
    /// sebagian barang disita + lonjakan Heat. Kiriman tanpa samaran
    /// tetap boleh jalan (rantai lama tidak putus) tetapi ratingnya
    /// rendah sehingga hampir selalu kena sita + Heat besar; mengemas
    /// jadi praktis wajib untuk ekspor yang menguntungkan. Barang
    /// tersamar juga terjual premium karena nilai komoditas legalnya.
    /// Keadaan (cover terpilih + statistik inspeksi) disimpan
    /// SaveLoadManager ke save JSON yang sama.
    /// </summary>
    public class ConcealmentSystem : MonoBehaviour
    {
        public static ConcealmentSystem Instance { get; private set; }

        /// <summary>Rating kiriman tanpa samaran sama sekali.</summary>
        public const int UnpackedRating = 35;

        public struct CoverDefinition
        {
            public CoverKind kind;
            public string name;          // nama tampil (Indonesia)
            public int baseRating;       // 0-100 sebelum bonus level
            public int costPerUnit;      // CleanCash per unit dikemas
            public float priceMultiplier; // premium harga ekspor
        }

        public static readonly CoverDefinition[] Definitions =
        {
            new CoverDefinition
            {
                kind = CoverKind.AvocadoCrates, name = "Peti Alpukat",
                baseRating = 65, costPerUnit = 10, priceMultiplier = 1.10f,
            },
            new CoverDefinition
            {
                kind = CoverKind.CoffeeCans, name = "Kaleng Kopi",
                baseRating = 80, costPerUnit = 25, priceMultiplier = 1.20f,
            },
            new CoverDefinition
            {
                kind = CoverKind.AutoParts, name = "Suku Cadang",
                baseRating = 92, costPerUnit = 50, priceMultiplier = 1.35f,
            },
        };

        public static CoverDefinition DefinitionOf(CoverKind kind)
        {
            foreach (var d in Definitions)
                if (d.kind == kind) return d;
            return new CoverDefinition
            {
                kind = CoverKind.None, name = "Tanpa Samaran",
                baseRating = UnpackedRating, costPerUnit = 0,
                priceMultiplier = 1f,
            };
        }

        /// <summary>
        /// Rating penyamaran efektif: rating dasar cover + bonus level
        /// bangunan Packaging (+4 per level di atas 1), maks 98 agar
        /// checkpoint tidak pernah 100% aman.
        /// </summary>
        public static int RatingFor(CoverKind kind, int buildingLevel)
        {
            if (kind == CoverKind.None) return UnpackedRating;
            int rating = DefinitionOf(kind).baseRating +
                         Mathf.Max(0, buildingLevel - 1) * 4;
            return Mathf.Clamp(rating, 0, 98);
        }

        /// <summary>Cover yang dipakai semua bangunan Packaging.</summary>
        public CoverKind SelectedCover { get; private set; } =
            CoverKind.AvocadoCrates;

        public int ShipmentsPassed { get; private set; }
        public int ShipmentsFailed { get; private set; }
        public int GoodsSeized { get; private set; }
        public string LastEventText { get; private set; } =
            "Belum ada kiriman lewat checkpoint.";

        /// <summary>Dipicu saat cover/ statistik inspeksi berubah (UI).</summary>
        public event Action OnChanged;

        float? _nextRollOverride;
        bool _initialized;

        void Awake() => Init();

        /// <summary>Inisialisasi singleton (juga dipanggil perekam).</summary>
        public void Init()
        {
            if (_initialized) return;
            _initialized = true;
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Pilih cover aktif (tombol panel SAMARAN).</summary>
        public void SetSelectedCover(CoverKind kind)
        {
            if (kind == CoverKind.None) return;
            SelectedCover = kind;
            Debug.Log("TAHAP17_COVER cover=" + kind +
                      " rating=" + RatingFor(kind, 1) +
                      " biaya/unit=$" + DefinitionOf(kind).costPerUnit);
            OnChanged?.Invoke();
        }

        /// <summary>
        /// Paksa guliran inspeksi berikutnya (0-100). Hanya untuk
        /// perekam preview / pengujian agar lolos &amp; sita dua-duanya
        /// terlihat dalam satu video; di game normal tidak dipakai.
        /// </summary>
        public void ForceNextRoll(float roll) =>
            _nextRollOverride = Mathf.Clamp(roll, 0f, 100f);

        public struct InspectionResult
        {
            public bool passed;
            public int sold;        // unit yang lolos & terjual
            public int seized;      // unit disita petugas
            public float heatAdded;
            public float roll;      // guliran 0-100
            public int rating;      // rating kiriman 0-100
            public CoverKind cover;
        }

        /// <summary>
        /// Inspeksi checkpoint untuk satu kiriman di Export Dock.
        /// Lolos: semua terjual, Heat naik tipis. Gagal: sebagian
        /// disita (makin rendah rating makin banyak), Heat melonjak.
        /// Heat nyata ditambah ke EconomyAndHeatManager di sini.
        /// </summary>
        public InspectionResult InspectShipment(int amount, int rating,
                                                CoverKind cover)
        {
            // Tahap 32: Border Crackdown = peluang gagal 2x lipat.
            rating = DynamicWorldEventManager
                .ApplyInspectionEvent(rating);
            float roll = _nextRollOverride ??
                         UnityEngine.Random.Range(0f, 100f);
            _nextRollOverride = null;
            bool passed = amount > 0 && roll < rating;
            int seized = 0;
            if (!passed && amount > 0)
            {
                seized = Mathf.Clamp(
                    Mathf.CeilToInt(amount * (1f - rating / 100f) * 0.6f),
                    1, amount);
                // Tahap 51: lapis baja garasi armada menyelamatkan
                // sebagian muatan dari sitaan checkpoint.
                if (GlobalTradeSystem.Instance != null)
                    seized = Mathf.Clamp(Mathf.CeilToInt(seized *
                        GlobalTradeSystem.Instance
                            .ArmorSeizureMultiplier), 1, amount);
            }
            float heat = passed
                ? 0.5f
                : 5f + seized * 1.5f + (cover == CoverKind.None ? 3f : 0f);

            if (passed) ShipmentsPassed++;
            else { ShipmentsFailed++; GoodsSeized += seized; }

            var eco = EconomyAndHeatManager.Instance;
            if (eco != null && amount > 0) eco.AddHeat(heat);

            string coverName = DefinitionOf(cover).name;
            LastEventText = passed
                ? "LOLOS checkpoint: " + amount + " unit (" + coverName +
                  ", rating " + rating + "%) terjual. Heat +" +
                  heat.ToString("F1")
                : "DISITA di checkpoint: " + seized + "/" + amount +
                  " unit (" + coverName + ", rating " + rating +
                  "%) disita! Heat +" + heat.ToString("F1");
            Debug.Log("TAHAP17_INSPECTION passed=" + passed +
                      " cover=" + cover + " rating=" + rating +
                      " roll=" + roll.ToString("F1") +
                      " amount=" + amount + " seized=" + seized +
                      " heat=+" + heat.ToString("F1") +
                      " lolosTotal=" + ShipmentsPassed +
                      " gagalTotal=" + ShipmentsFailed);
            OnChanged?.Invoke();
            return new InspectionResult
            {
                passed = passed,
                sold = Mathf.Max(0, amount - seized),
                seized = seized,
                heatAdded = heat,
                roll = roll,
                rating = rating,
                cover = cover,
            };
        }

        /// <summary>Tahap 17: pulihkan cover + statistik dari save.</summary>
        public void RestoreState(CoverKind selectedCover, int passed,
                                 int failed, int seized)
        {
            if (selectedCover != CoverKind.None)
                SelectedCover = selectedCover;
            ShipmentsPassed = Mathf.Max(0, passed);
            ShipmentsFailed = Mathf.Max(0, failed);
            GoodsSeized = Mathf.Max(0, seized);
            OnChanged?.Invoke();
        }
    }
}
