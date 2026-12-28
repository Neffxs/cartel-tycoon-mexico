using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameTycoon.Core
{
    /// <summary>
    /// Pohon riset Tahap 11: 12 upgrade, 3 cabang x 4 tingkat berurutan,
    /// dibeli dengan CleanCash. Semua efek berupa multiplier nyata yang
    /// dibaca sistem yang sudah ada (produksi, kurir, gudang, laundering,
    /// ekspor, heat) — bukan sekadar angka pajangan.
    /// </summary>
    public class ResearchTreeManager : MonoBehaviour
    {
        public static ResearchTreeManager Instance { get; private set; }

        public enum Branch { Production, Logistics, Corruption }

        public class Definition
        {
            public string id;
            public string name;
            public string description;
            public Branch branch;
            public int tier;       // 1..4 di dalam cabang
            public int cost;
            public int prerequisite = -1; // indeks definisi sebelumnya
        }

        public static readonly Definition[] Definitions =
        {
            // ---- Cabang 1: Production & Purity
            new Definition { id = "hydroponic", branch = Branch.Production, tier = 1,
                name = "Hydroponic Irrigation", cost = 1500,
                description = "Kecepatan Farm +35%" },
            new Definition { id = "catalysts", branch = Branch.Production, tier = 2,
                name = "Chemical Catalysts", cost = 3000, prerequisite = 0,
                description = "Nilai hasil Lab (ekspor) +50%" },
            new Definition { id = "greenhouses", branch = Branch.Production, tier = 3,
                name = "Industrial Greenhouses", cost = 6000, prerequisite = 1,
                description = "Kapasitas Farm & Lab +50%" },
            new Definition { id = "pure_strain", branch = Branch.Production, tier = 4,
                name = "Pure Strain Genetics", cost = 12000, prerequisite = 2,
                description = "Kecepatan Farm & Lab +25% lagi" },
            // ---- Cabang 2: Logistics & Fleet
            new Definition { id = "turbo_diesel", branch = Branch.Logistics, tier = 1,
                name = "Turbo Diesel Trucks", cost = 1500,
                description = "Kecepatan kurir +40%" },
            new Definition { id = "cargo_beds", branch = Branch.Logistics, tier = 2,
                name = "Reinforced Cargo Beds", cost = 3000, prerequisite = 4,
                description = "Muatan kurir +3 unit" },
            new Definition { id = "dispatch", branch = Branch.Logistics, tier = 3,
                name = "Regional Dispatch Network", cost = 6000, prerequisite = 5,
                description = "Kapasitas Warehouse +50%" },
            new Definition { id = "armored_convoy", branch = Branch.Logistics, tier = 4,
                name = "Armored Convoy Routes", cost = 12000, prerequisite = 6,
                description = "Kurir +25% kecepatan, +2 muatan" },
            // ---- Cabang 3: Corruption & Laundering
            new Definition { id = "shell_corps", branch = Branch.Corruption, tier = 1,
                name = "Shell Corporations", cost = 1500,
                description = "Rate laundering +20%" },
            new Definition { id = "front_business", branch = Branch.Corruption, tier = 2,
                name = "Front Business Network", cost = 3000, prerequisite = 8,
                description = "Jumlah cuci per siklus x2" },
            new Definition { id = "bribed_inspectors", branch = Branch.Corruption, tier = 3,
                name = "Bribed Inspectors", cost = 6000, prerequisite = 9,
                description = "Heat yang dihasilkan -25%" },
            new Definition { id = "offshore", branch = Branch.Corruption, tier = 4,
                name = "Offshore Accounts", cost = 12000, prerequisite = 10,
                description = "Rate laundering +15%, jumlah cuci x1,5" },
        };

        readonly HashSet<int> _unlocked = new HashSet<int>();

        /// <summary>Dipicu tiap riset dibeli (UI mendengarkan).</summary>
        public event Action OnResearchChanged;

        public int UnlockedCount => _unlocked.Count;

        /// <summary>Tahap 14: indeks riset terbuka (untuk save JSON).</summary>
        public System.Collections.Generic.List<int> UnlockedIndices =>
            new System.Collections.Generic.List<int>(_unlocked);

        /// <summary>Tahap 14: pulihkan riset dari save (tanpa biaya).</summary>
        public void RestoreUnlocked(
            System.Collections.Generic.IEnumerable<int> indices)
        {
            _unlocked.Clear();
            if (indices != null)
                foreach (int i in indices)
                    if (i >= 0 && i < Definitions.Length) _unlocked.Add(i);
            OnResearchChanged?.Invoke();
        }
        public bool IsUnlocked(int index) => _unlocked.Contains(index);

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

        /// <summary>Boleh dibeli: belum punya, prasyarat beres, CleanCash cukup.</summary>
        public bool CanBuy(int index, out string reason)
        {
            reason = "";
            if (index < 0 || index >= Definitions.Length) { reason = "tidak ada"; return false; }
            if (IsUnlocked(index)) { reason = "sudah dimiliki"; return false; }
            int pre = Definitions[index].prerequisite;
            if (pre >= 0 && !IsUnlocked(pre))
            {
                reason = "butuh " + Definitions[pre].name;
                return false;
            }
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null || eco.CleanCash < Definitions[index].cost)
            {
                reason = "CleanCash kurang";
                return false;
            }
            return true;
        }

        /// <summary>Beli riset dengan CleanCash. False bila tidak bisa.</summary>
        public bool TryBuy(int index)
        {
            if (!CanBuy(index, out string reason))
            {
                Debug.Log("RESEARCH_GAGAL index=" + index + " alasan=" + reason);
                return false;
            }
            var def = Definitions[index];
            if (!EconomyAndHeatManager.Instance.TrySpendCleanCash(def.cost))
                return false;
            _unlocked.Add(index);
            Debug.Log("RESEARCH_OK id=" + def.id + " cost=" + def.cost +
                      " unlocked=" + _unlocked.Count + "/" + Definitions.Length);
            OnResearchChanged?.Invoke();
            return true;
        }

        // ------------------------------------------------------ efek nyata
        bool Has(string id)
        {
            for (int i = 0; i < Definitions.Length; i++)
                if (Definitions[i].id == id) return _unlocked.Contains(i);
            return false;
        }

        /// <summary>Pengali kecepatan Farm (interval dibagi nilai ini).</summary>
        public float FarmSpeedMultiplier =>
            (Has("hydroponic") ? 1.35f : 1f) * (Has("pure_strain") ? 1.25f : 1f);

        /// <summary>Pengali kecepatan Lab.</summary>
        public float LabSpeedMultiplier => Has("pure_strain") ? 1.25f : 1f;

        /// <summary>Pengali kapasitas Farm & Lab.</summary>
        public float ProductionCapacityMultiplier =>
            Has("greenhouses") ? 1.5f : 1f;

        /// <summary>Pengali nilai ekspor ProcessedGoods (nilai hasil Lab).</summary>
        public float ExportValueMultiplier => Has("catalysts") ? 1.5f : 1f;

        /// <summary>Pengali kecepatan truk kurir.</summary>
        public float CourierSpeedMultiplier =>
            (Has("turbo_diesel") ? 1.4f : 1f) * (Has("armored_convoy") ? 1.25f : 1f);

        /// <summary>Tambahan muatan truk kurir (unit).</summary>
        public int CourierCapacityBonus =>
            (Has("cargo_beds") ? 3 : 0) + (Has("armored_convoy") ? 2 : 0);

        /// <summary>Pengali kapasitas Warehouse.</summary>
        public float WarehouseCapacityMultiplier => Has("dispatch") ? 1.5f : 1f;

        /// <summary>Pengali rate konversi laundering (dibatasi 0,95 di pemakai).</summary>
        public float LaunderRateMultiplier =>
            (Has("shell_corps") ? 1.2f : 1f) * (Has("offshore") ? 1.15f : 1f);

        /// <summary>Pengali jumlah DirtyCash dicuci per siklus.</summary>
        public float LaunderAmountMultiplier =>
            (Has("front_business") ? 2f : 1f) * (Has("offshore") ? 1.5f : 1f);

        /// <summary>Pengali heat yang dihasilkan semua aktivitas.</summary>
        public float HeatGainMultiplier => Has("bribed_inspectors") ? 0.75f : 1f;
        /// <summary>Tahap 21: Bribed Inspectors juga menaikkan
        /// rating penyamaran di pos pemeriksaan jalan raya.</summary>
        public int CheckpointRatingBonus =>
            Has("bribed_inspectors") ? 10 : 0;

        /// <summary>Instance atau nilai netral bila manager belum ada.</summary>
        public static ResearchTreeManager OrNull => Instance;
    }
}
