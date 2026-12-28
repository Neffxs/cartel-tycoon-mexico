using UnityEngine;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>
    /// Laundromat: tiap 3 detik mengonsumsi DirtyCash dan mengubahnya
    /// menjadi CleanCash sambil menambah heat.
    ///
    /// Tahap 18: sumber utama cucian adalah tas DirtyCash fisik yang
    /// diantar konvoi uang ke brankas Laundromat ini (CashVault) —
    /// uang hasil ekspor baru bisa dicuci setelah tasnya tiba di sini.
    /// Bila brankas kosong, saldo DirtyCash global lama (mis. hadiah
    /// cerita) tetap dicuci seperti perilaku sebelumnya.
    /// </summary>
    public class LaunderingBuilding : BuildingBase
    {
        [Header("Laundering")]
        public float launderInterval = 3f;
        public int amountPerCycle = 100;
        [Range(0f, 1f)] public float conversionRate = 0.7f;
        [Tooltip("Heat tiap siklus laundering (GameBalanceConfig " +
                 "launderHeatPerCycle menimpa nilai ini).")]
        public float heatPerCycle = 0.5f;

        public int TotalLaundered { get; private set; }

        /// <summary>
        /// Jumlah cuci efektif per siklus (riset + level + cap kota
        /// netral Tahap 29: kemakmuran kota menaikkan cap cuci).
        /// </summary>
        public int EffectiveAmount => Mathf.RoundToInt(amountPerCycle *
            LevelCapacityMultiplier *
            (ResearchTreeManager.Instance != null
                ? ResearchTreeManager.Instance.LaunderAmountMultiplier : 1f) *
            (LieutenantSystem.Instance != null
                ? LieutenantSystem.Instance.LaunderAmountMultiplier(this) : 1f) *
            (TownProsperityManager.Instance != null
                ? TownProsperityManager.Instance.LaunderCapMultiplier : 1f));
        /// <summary>Rate konversi efektif (riset shell/offshore, maks 0,95).</summary>
        public float EffectiveRate => Mathf.Min(0.95f, conversionRate *
            (ResearchTreeManager.Instance != null
                ? ResearchTreeManager.Instance.LaunderRateMultiplier : 1f) +
            (LieutenantSystem.Instance != null
                ? LieutenantSystem.Instance.LaunderRateBonus(this) : 0f));

        CashVault _vault;

        /// <summary>
        /// Brankas tas uang Laundromat (Tahap 18): tujuan konvoi uang.
        /// Dibuat otomatis bila prefab lama belum punya CashVault.
        /// </summary>
        public CashVault Vault
        {
            get
            {
                if (_vault == null) _vault = GetComponent<CashVault>();
                if (_vault == null)
                {
                    _vault = gameObject.AddComponent<CashVault>();
                    _vault.capacity = 9000;
                    // Brankas tujuan tidak dijemput konvoi.
                    _vault.collectThreshold = int.MaxValue;
                }
                return _vault;
            }
        }

        /// <summary>Tahap 14: pulihkan total dicuci dari save JSON.</summary>
        public void RestoreTotal(int total) =>
            TotalLaundered = Mathf.Max(0, total);

        /// <summary>Tahap 18: pulihkan isi brankas dari save JSON.</summary>
        public void RestoreVault(int stored) => Vault.RestoreStored(stored);

        float _timer;

        protected override string StatusText =>
            buildingName + LevelTag +
            "\nBrankas: $" + Vault.Stored.ToString("N0") + "/" +
            Vault.EffectiveCapacity.ToString("N0") +
            "\nDicuci: $" + TotalLaundered + LieutenantTag;

        protected override void OnBuildingTick(float deltaTime)
        {
            Vault.RefreshVisual();
            var economy = EconomyAndHeatManager.Instance;
            if (economy == null) { _timer = 0f; return; }
            bool hasWork = Vault.Stored > 0 || economy.DirtyCash > 0;
            if (!hasWork) { _timer = 0f; return; }

            _timer += deltaTime;
            while (_timer >= launderInterval &&
                   (Vault.Stored > 0 || economy.DirtyCash > 0))
            {
                _timer -= launderInterval;
                float heatMult = LieutenantSystem.Instance != null
                    ? LieutenantSystem.Instance.HeatMultiplier(this) : 1f;
                if (Vault.Stored > 0)
                {
                    // Cuci tas fisik yang sudah diantar konvoi.
                    int amount = Vault.TakeCash(EffectiveAmount);
                    economy.ConvertVaultCash(amount, EffectiveRate,
                                             heatPerCycle * heatMult);
                    TotalLaundered += amount;
                }
                else
                {
                    int before = economy.DirtyCash;
                    economy.LaunderMoney(EffectiveAmount, EffectiveRate,
                                         heatPerCycle * heatMult);
                    TotalLaundered += before - economy.DirtyCash;
                }
            }
        }
    }
}
