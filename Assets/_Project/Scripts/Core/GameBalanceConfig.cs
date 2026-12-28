using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>Satu baris balancing bangunan di GameBalanceConfig.json.</summary>
    [Serializable]
    public class BuildingBalanceEntry
    {
        public string name;
        public int buildCost;
        public float heatPerTick;
        // 0 = tidak diubah (bangunan bukan jenis itu).
        public float productionIntervalSeconds;
        public int goodsPerCycle;
        public float launderIntervalSeconds;
        public int launderAmountPerCycle;
        public float launderConversionRate;
        // Heat tiap siklus cuci (Laundromat/Kripto); 0 = tidak diubah.
        public float launderHeatPerCycle;
        public int frontIncomePerCycle;
        public float frontCycleSeconds;
    }

    /// <summary>Harga suap di GameBalanceConfig.json (Tahap 50).</summary>
    [Serializable]
    public class BribeBalance
    {
        public int officialBaseCost = 1500;
        public int officialPerBuilding = 250;
        public int officialPerRegion = 500;
        public float officialHeatReduction = 35f;
        public float officialCooldownSeconds = 60f;
        public int checkpointBaseCost = 600;
        public int checkpointPerStar = 300;
        public float checkpointDurationSeconds = 120f;
    }

    /// <summary>
    /// TAHAP 50: konfigurasi balancing eksternal yang bisa
    /// diedit, <c>GameBalanceConfig.json</c>. Isi: biaya bangun
    /// + heat + laju produksi/pencucian/pendapatan legal tiap
    /// bangunan, dan harga suap pejabat + petugas pos.
    ///
    /// Urutan muat: (1) salinan yang bisa diedit di
    /// Application.persistentDataPath/GameBalanceConfig.json,
    /// (2) bawaan game di StreamingAssets/GameBalanceConfig.json
    /// (di Android folder itu di dalam APK dan tidak terbaca
    /// sebagai file biasa, jadi salinan persistent dibuat dari
    /// bawaan tertanam yang identik), (3) bawaan tertanam.
    /// Nilai bawaan persis nilai prefab/konstanta Tahap 1-49,
    /// jadi tanpa editan permainan tidak berubah. Tombol
    /// MUAT ULANG JSON di panel taktis membaca ulang file dan
    /// menerapkannya langsung ke bangunan terpasang + preview
    /// placement berikutnya + harga suap, tanpa restart.
    /// </summary>
    [Serializable]
    public class GameBalanceConfig
    {
        public int version = 1;
        public List<BuildingBalanceEntry> buildings =
            new List<BuildingBalanceEntry>();
        public BribeBalance bribe = new BribeBalance();

        public const string FileName = "GameBalanceConfig.json";

        static GameBalanceConfig _current;
        static bool _loaded;

        /// <summary>Konfigurasi aktif (bawaan bila belum dimuat).</summary>
        public static GameBalanceConfig Current =>
            _current ?? (_current = Defaults());

        public static string Source { get; private set; } =
            "bawaan tertanam";
        public static int ReloadCount { get; private set; }
        public static int AppliedBuildingCount { get; private set; }
        public static string LastMessage { get; private set; } = "";

        public static string EditablePath =>
            Path.Combine(Application.persistentDataPath, FileName);
        public static string StreamingPath =>
            Path.Combine(Application.streamingAssetsPath, FileName);

        /// <summary>Bawaan = nilai prefab/konstanta Tahap 1-49.</summary>
        public static GameBalanceConfig Defaults()
        {
            var c = new GameBalanceConfig();
            void Add(string name, int cost, float heat,
                     float prod = 0f, int goods = 0,
                     float launder = 0f, int amount = 0,
                     float rate = 0f, int income = 0,
                     float cycle = 0f, float launderHeat = 0f) =>
                c.buildings.Add(new BuildingBalanceEntry
                {
                    name = name, buildCost = cost,
                    heatPerTick = heat,
                    productionIntervalSeconds = prod,
                    goodsPerCycle = goods,
                    launderIntervalSeconds = launder,
                    launderAmountPerCycle = amount,
                    launderConversionRate = rate,
                    launderHeatPerCycle = launderHeat,
                    frontIncomePerCycle = income,
                    frontCycleSeconds = cycle,
                });
            Add("Farm", 500, 0.02f, prod: 2f, goods: 1);
            Add("Lab", 1000, 0.10f, prod: 3.5f, goods: 1);
            Add("Warehouse", 600, 0f);
            Add("Packaging", 900, 0.03f);
            Add("Export Dock", 700, 0.05f);
            Add("Laundromat", 800, 0f, launder: 3f, amount: 100,
                rate: 0.70f, launderHeat: 0.5f);
            Add("Avocado Orchard", 900, 0f, income: 45, cycle: 6f);
            Add("Gas Station", 1400, 0f, income: 70, cycle: 6f);
            Add("Textile Factory", 2200, 0f, income: 110,
                cycle: 6f);
            Add("Smuggling Airstrip", 8000, 0.04f);
            Add("Logistics Helipad", 5000, 0.025f);
            Add("Hidden Cove Dock", 9000, 0.03f);
            Add("Crypto & Offshore", 25000, 0.02f, launder: 5f,
                amount: 2500, rate: 0.85f, launderHeat: 0.5f);
            return c;
        }

        public BuildingBalanceEntry EntryFor(string buildingName)
        {
            if (buildings != null)
                foreach (var e in buildings)
                    if (e != null && e.name == buildingName)
                        return e;
            return null;
        }

        /// <summary>
        /// Muat dari disk (sekali, kecuali force = tombol muat
        /// ulang). File rusak/tidak lengkap: baris yang hilang
        /// diisi bawaan, nilai dijepit ke rentang aman.
        /// </summary>
        public static bool Load(bool force = false)
        {
            if (_loaded && !force) return true;
            string json = null;
            string source = "bawaan tertanam";
            try
            {
                if (File.Exists(EditablePath))
                {
                    json = File.ReadAllText(EditablePath);
                    source = "file edit di persistentDataPath";
                }
                else
                {
                    // Fix crash Android v2: StreamingAssets di
                    // Android berada di dalam APK (jar:) dan
                    // TIDAK bisa dibaca File.ReadAllText. Salinan
                    // identik dimuat via Resources.Load; jalur
                    // StreamingAssets hanya untuk non-Android.
                    var res = Resources.Load<TextAsset>(
                        "GameBalanceConfig");
                    if (res != null &&
                        !string.IsNullOrEmpty(res.text))
                    {
                        json = res.text;
                        source = "Resources/GameBalanceConfig";
                    }
                    else if (Application.platform !=
                                 RuntimePlatform.Android &&
                             File.Exists(StreamingPath))
                    {
                        json = File.ReadAllText(StreamingPath);
                        source = "StreamingAssets/" + FileName;
                    }
                }
            }
            catch (Exception ex)
            {
                LastMessage = "Gagal baca JSON: " + ex.Message;
            }

            GameBalanceConfig parsed = null;
            if (!string.IsNullOrEmpty(json))
            {
                try
                {
                    parsed = JsonUtility.FromJson<GameBalanceConfig>(
                        json);
                }
                catch (Exception ex)
                {
                    LastMessage = "JSON rusak, pakai bawaan: " +
                                  ex.Message;
                }
            }
            _current = Sanitize(parsed ?? Defaults());
            Source = parsed != null ? source : "bawaan tertanam";
            _loaded = true;
            if (force) ReloadCount++;
            EnsureEditableCopy();
            LastMessage = "Balancing dimuat dari " + Source +
                          " (" + _current.buildings.Count +
                          " bangunan, suap pejabat $" +
                          _current.bribe.officialBaseCost + ")";
            Debug.Log("TAHAP50_BALANCE " + LastMessage);
            return parsed != null;
        }

        static GameBalanceConfig Sanitize(GameBalanceConfig c)
        {
            var defaults = Defaults();
            if (c.buildings == null)
                c.buildings = new List<BuildingBalanceEntry>();
            foreach (var d in defaults.buildings)
            {
                var entry = c.EntryFor(d.name);
                if (entry == null) c.buildings.Add(d);
                // JSON lama belum punya launderHeatPerCycle (0):
                // isi bawaan agar tuning heat cuci tetap berlaku.
                else if (entry.launderHeatPerCycle <= 0f &&
                         d.launderHeatPerCycle > 0f)
                    entry.launderHeatPerCycle = d.launderHeatPerCycle;
            }
            foreach (var e in c.buildings)
            {
                if (e == null) continue;
                e.buildCost = Mathf.Clamp(e.buildCost, 0, 1000000);
                e.heatPerTick = Mathf.Clamp(e.heatPerTick, 0f, 5f);
                e.productionIntervalSeconds = Mathf.Clamp(
                    e.productionIntervalSeconds, 0f, 600f);
                e.goodsPerCycle = Mathf.Clamp(e.goodsPerCycle, 0, 99);
                e.launderIntervalSeconds = Mathf.Clamp(
                    e.launderIntervalSeconds, 0f, 600f);
                e.launderAmountPerCycle = Mathf.Clamp(
                    e.launderAmountPerCycle, 0, 1000000);
                e.launderConversionRate = Mathf.Clamp(
                    e.launderConversionRate, 0f, 0.95f);
                e.launderHeatPerCycle = Mathf.Clamp(
                    e.launderHeatPerCycle, 0f, 10f);
                e.frontIncomePerCycle = Mathf.Clamp(
                    e.frontIncomePerCycle, 0, 1000000);
                e.frontCycleSeconds = Mathf.Clamp(
                    e.frontCycleSeconds, 0f, 600f);
            }
            if (c.bribe == null) c.bribe = new BribeBalance();
            var b = c.bribe;
            b.officialBaseCost = Mathf.Clamp(b.officialBaseCost,
                                             0, 1000000);
            b.officialPerBuilding = Mathf.Clamp(
                b.officialPerBuilding, 0, 100000);
            b.officialPerRegion = Mathf.Clamp(
                b.officialPerRegion, 0, 100000);
            b.officialHeatReduction = Mathf.Clamp(
                b.officialHeatReduction, 0f, 200f);
            b.officialCooldownSeconds = Mathf.Clamp(
                b.officialCooldownSeconds, 0f, 3600f);
            b.checkpointBaseCost = Mathf.Clamp(
                b.checkpointBaseCost, 0, 1000000);
            b.checkpointPerStar = Mathf.Clamp(
                b.checkpointPerStar, 0, 100000);
            b.checkpointDurationSeconds = Mathf.Clamp(
                b.checkpointDurationSeconds, 1f, 3600f);
            return c;
        }

        /// <summary>
        /// Tulis salinan yang bisa diedit di persistentDataPath
        /// bila belum ada (tidak pernah menimpa editan pemain).
        /// </summary>
        static void EnsureEditableCopy()
        {
            try
            {
                if (File.Exists(EditablePath)) return;
                Directory.CreateDirectory(
                    Application.persistentDataPath);
                File.WriteAllText(EditablePath,
                    JsonUtility.ToJson(Current, true));
            }
            catch (Exception ex)
            {
                Debug.LogWarning("TAHAP50_BALANCE salinan edit " +
                                 "gagal: " + ex.Message);
            }
        }

        /// <summary>Terapkan baris JSON ke satu bangunan.</summary>
        public static bool ApplyTo(BuildingBase building)
        {
            if (building == null) return false;
            var e = Current.EntryFor(building.buildingName);
            if (e == null) return false;
            building.buildCost = e.buildCost;
            building.heatGeneratedPerTick = e.heatPerTick;
            if (building is ProductionBuilding prod)
            {
                if (e.productionIntervalSeconds > 0f)
                    prod.productionInterval =
                        e.productionIntervalSeconds;
                if (e.goodsPerCycle > 0)
                    prod.goodsPerCycle = e.goodsPerCycle;
            }
            if (building is LaunderingBuilding launder)
            {
                if (e.launderIntervalSeconds > 0f)
                    launder.launderInterval =
                        e.launderIntervalSeconds;
                if (e.launderAmountPerCycle > 0)
                    launder.amountPerCycle =
                        e.launderAmountPerCycle;
                if (e.launderConversionRate > 0f)
                    launder.conversionRate =
                        e.launderConversionRate;
                if (e.launderHeatPerCycle > 0f)
                    launder.heatPerCycle =
                        e.launderHeatPerCycle;
            }
            if (building is CryptoOffshoreBuilding crypto)
            {
                if (e.launderIntervalSeconds > 0f)
                    crypto.convertInterval =
                        e.launderIntervalSeconds;
                if (e.launderAmountPerCycle > 0)
                    crypto.amountPerCycle =
                        e.launderAmountPerCycle;
                if (e.launderConversionRate > 0f)
                    crypto.conversionRate =
                        e.launderConversionRate;
                if (e.launderHeatPerCycle > 0f)
                    crypto.heatPerCycle =
                        e.launderHeatPerCycle;
            }
            if (building is FrontBusinessBuilding front)
            {
                if (e.frontIncomePerCycle > 0)
                    front.incomePerCycle = e.frontIncomePerCycle;
                if (e.frontCycleSeconds > 0f)
                    front.cycleSeconds = e.frontCycleSeconds;
            }
            return true;
        }

        /// <summary>
        /// Terapkan ke semua bangunan di scene (terpasang +
        /// reveal wilayah). Di editor edit-mode hanya bila
        /// force (perekam), agar setup tidak memanggang nilai
        /// JSON ke scene tersimpan.
        /// </summary>
        public static int ApplyAll(bool force = false)
        {
            if (!Application.isPlaying && !force) return 0;
            int n = 0;
            foreach (var b in UnityEngine.Object
                         .FindObjectsByType<BuildingBase>(
                             FindObjectsInactive.Include,
                             FindObjectsSortMode.None))
                if (ApplyTo(b)) n++;
            AppliedBuildingCount = n;
            return n;
        }

        /// <summary>Muat ulang file + terapkan langsung.</summary>
        public static bool ReloadAndApply(bool forceApply = false)
        {
            bool ok = Load(force: true);
            ApplyAll(forceApply);
            return ok;
        }

        /// <summary>Statistik muat ulang ikut save JSON.</summary>
        public static void RestoreStats(int reloadCount)
        {
            ReloadCount = Mathf.Max(0, reloadCount);
        }
    }
}
