using UnityEngine;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>Jenis bisnis legal kedok Tahap 22.</summary>
    public enum FrontBusinessKind
    {
        AvocadoOrchard = 0, // Kebun Alpukat
        GasStation = 1,     // Pom Bensin
        TextileFactory = 2, // Pabrik Tekstil
    }

    /// <summary>
    /// Bisnis legal murni (front business) Tahap 22: Avocado Orchard,
    /// Gas Station, Textile Factory. Menghasilkan CleanCash stabil
    /// tiap siklus dengan Heat NOL (heatGeneratedPerTick = 0), dan
    /// meredam kecurigaan di petak sekitar: selama ada bangunan
    /// penghasil Heat yang beroperasi dalam radius, Heat global
    /// dikurangi perlahan (bisnis legal jadi kedok lingkungan).
    /// Ikut saklar Pause/prioritas inspector seperti bangunan lain;
    /// saat Pause pendapatan + redaman berhenti (pendinginan Pause
    /// dari BuildingBase tetap jalan).
    /// </summary>
    public class FrontBusinessBuilding : BuildingBase
    {
        [Header("Bisnis Legal (Tahap 22)")]
        public FrontBusinessKind frontKind = FrontBusinessKind.AvocadoOrchard;
        [Tooltip("CleanCash per siklus pada Level 1.")]
        public int incomePerCycle = 45;
        [Tooltip("Detik per siklus pendapatan.")]
        public float cycleSeconds = 6f;
        [Tooltip("Radius redam kecurigaan (unit dunia).")]
        public float suspicionRadius = 42f;
        [Tooltip("Pengurangan Heat/detik per bangunan Heat tetangga.")]
        public float suspicionReductionPerSecond = 0.10f;
        [Tooltip("Batas maksimum redaman Heat/detik bisnis ini.")]
        public float maxSuspicionReduction = 0.30f;

        /// <summary>Total CleanCash legal yang pernah dihasilkan.</summary>
        public int TotalEarned { get; private set; }
        /// <summary>Jumlah siklus pendapatan yang sudah dibayar.</summary>
        public int CyclesPaid { get; private set; }
        /// <summary>Bangunan Heat beroperasi dalam radius saat ini.</summary>
        public int NearbyHeatBuildings { get; private set; }
        /// <summary>Redaman Heat/detik yang sedang berlaku.</summary>
        public float CurrentSuspicionReduction { get; private set; }

        /// <summary>Pendapatan efektif per siklus (naik dengan level).</summary>
        public int EffectiveIncome => Mathf.RoundToInt(
            incomePerCycle * LevelCapacityMultiplier);

        float _timer;
        float _scanTimer;

        protected override string StatusText =>
            buildingName + LevelTag +
            "\nLegal +$" + EffectiveIncome + "/" +
            cycleSeconds.ToString("F0") + " dtk  Total $" +
            TotalEarned.ToString("N0") +
            "\nRedam Heat: " + NearbyHeatBuildings + " gedung (-" +
            CurrentSuspicionReduction.ToString("F2") + "/dtk)" +
            LieutenantTag;

        protected override void OnBuildingTick(float deltaTime)
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return;

            // Pindai tetangga penghasil Heat 2x/detik (murah, jumlah
            // bangunan pemain kecil) untuk redaman kecurigaan.
            _scanTimer -= deltaTime;
            if (_scanTimer <= 0f)
            {
                _scanTimer = 0.5f;
                int nearby = 0;
                foreach (BuildingBase b in eco.Buildings)
                {
                    if (b == null || b == this || !b.IsOperational) continue;
                    if (b.heatGeneratedPerTick <= 0f) continue;
                    if (Vector3.Distance(transform.position,
                                         b.transform.position) <=
                        suspicionRadius)
                        nearby++;
                }
                NearbyHeatBuildings = nearby;
                CurrentSuspicionReduction = Mathf.Min(
                    maxSuspicionReduction,
                    nearby * suspicionReductionPerSecond);
            }
            if (CurrentSuspicionReduction > 0f)
                eco.ReduceHeat(CurrentSuspicionReduction * deltaTime);

            // Pendapatan legal stabil, tanpa Heat sama sekali.
            _timer += deltaTime;
            while (_timer >= cycleSeconds)
            {
                _timer -= cycleSeconds;
                // Tahap 23: pendapatan legal masuk buku harian.
                eco.AddCleanCash(EffectiveIncome,
                                 LedgerCategory.LegalRevenue);
                TotalEarned += EffectiveIncome;
                CyclesPaid++;
            }
        }

        /// <summary>Tahap 22: pulihkan total pendapatan dari save.</summary>
        public void RestoreFrontTotals(int totalEarned)
        {
            TotalEarned = Mathf.Max(0, totalEarned);
            CyclesPaid = EffectiveIncome > 0
                ? TotalEarned / EffectiveIncome : 0;
        }
    }
}
