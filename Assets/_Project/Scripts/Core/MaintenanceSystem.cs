using UnityEngine;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 26: perawatan, kerusakan fisik &amp; perbaikan.
    /// Kondisi struktural tiap bangunan hidup di BuildingBase
    /// (StructuralCondition 0..100%) dan tiap tile jalan di
    /// RoadNetwork; sistem ini mencatat statistik perbaikan
    /// (jumlah repair bangunan, tile jalan diperbaiki, total
    /// CleanCash terpakai) untuk popup inspector, save JSON, dan
    /// ringkasan keadaan armada bangunan. Ausnya sendiri nyata:
    /// operasi terus-menerus mengauskan bangunan (BuildingBase),
    /// lalu lintas kurir mengauskan tile jalan (CourierVehicle),
    /// baku tembak rival &amp; raid polisi merusak bangunan + jalan
    /// sekitarnya. Di bawah 50% efisiensi bangunan dan kecepatan
    /// kurir di jalan itu turun; tombol REPAIR di popup bangunan
    /// memulihkan 100% memakai CleanCash.
    /// </summary>
    public class MaintenanceSystem : MonoBehaviour
    {
        public static MaintenanceSystem Instance { get; private set; }

        /// <summary>Berapa kali bangunan diperbaiki ke 100%.</summary>
        public int TotalBuildingRepairs { get; private set; }
        /// <summary>Berapa tile jalan yang pernah diperbaiki.</summary>
        public int TotalRoadTilesRepaired { get; private set; }
        /// <summary>Total CleanCash yang habis untuk perbaikan.</summary>
        public int TotalRepairSpent { get; private set; }

        bool _initialized;

        void Awake() => Init();

        public void Init()
        {
            if (_initialized) { Instance = this; return; }
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }
            Instance = this;
            _initialized = true;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Catat satu perbaikan bangunan (dari BuildingBase).</summary>
        public void RegisterBuildingRepair(int cost)
        {
            TotalBuildingRepairs++;
            TotalRepairSpent += Mathf.Max(0, cost);
        }

        /// <summary>Catat perbaikan tile jalan (dari RoadPlacementSystem).</summary>
        public void RegisterRoadRepair(int tiles, int cost)
        {
            TotalRoadTilesRepaired += Mathf.Max(0, tiles);
            TotalRepairSpent += Mathf.Max(0, cost);
        }

        /// <summary>Rata-rata kondisi bangunan pemain terpasang.</summary>
        public float AverageBuildingCondition
        {
            get
            {
                var eco = EconomyAndHeatManager.Instance;
                if (eco == null) return 100f;
                float sum = 0f;
                int n = 0;
                foreach (BuildingBase b in eco.Buildings)
                {
                    if (b == null || !b.IsPlaced || !b.enabled) continue;
                    sum += b.StructuralCondition;
                    n++;
                }
                return n == 0 ? 100f : sum / n;
            }
        }

        /// <summary>Bangunan dengan kondisi di bawah 50% (efisiensi turun).</summary>
        public int DamagedBuildingCount
        {
            get
            {
                var eco = EconomyAndHeatManager.Instance;
                if (eco == null) return 0;
                int n = 0;
                foreach (BuildingBase b in eco.Buildings)
                    if (b != null && b.IsPlaced && b.enabled &&
                        b.StructuralCondition < 50f)
                        n++;
                return n;
            }
        }

        /// <summary>Tile jalan pemain dengan kondisi di bawah 50%.</summary>
        public int DamagedRoadTileCount
        {
            get
            {
                int n = 0;
                foreach (var pair in RoadNetwork.AllTiles)
                    if (RoadNetwork.ConditionOf(pair.Key) < 50f) n++;
                return n;
            }
        }

        /// <summary>Nolkan statistik (game baru / perekam preview).</summary>
        public void ResetMaintenance()
        {
            TotalBuildingRepairs = 0;
            TotalRoadTilesRepaired = 0;
            TotalRepairSpent = 0;
        }

        /// <summary>Tahap 26: pulihkan statistik dari save JSON.</summary>
        public void RestoreState(int buildingRepairs, int roadTiles,
                                 int spent)
        {
            TotalBuildingRepairs = Mathf.Max(0, buildingRepairs);
            TotalRoadTilesRepaired = Mathf.Max(0, roadTiles);
            TotalRepairSpent = Mathf.Max(0, spent);
        }
    }
}
