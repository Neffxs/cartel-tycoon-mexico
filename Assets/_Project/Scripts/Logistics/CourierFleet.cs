using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;

namespace GameTycoon.Logistics
{
    /// <summary>
    /// Armada kurir otomatis Tahap 7: men-spawn truk CourierVehicle dan
    /// menggerakkannya tiap frame. Di game dipanggil Update; perekam
    /// preview memanggil Tick manual dengan delta yang sama.
    /// </summary>
    public class CourierFleet : MonoBehaviour
    {
        public GameObject courierPrefab;
        public int courierCount = 2;
        public Vector3[] spawnPoints =
        {
            new Vector3(-4f, 0f, -22f),
            new Vector3(4f, 0f, -22f),
        };

        [Header("Konvoi Uang (Tahap 18)")]
        [Tooltip("Prefab varian Van Uang Lapis Baja (khusus tas uang).")]
        public GameObject armoredVanPrefab;
        public int armoredVanCount = 1;
        public Vector3[] vanSpawnPoints =
        {
            new Vector3(0f, 0f, -26f),
        };

        readonly List<CourierVehicle> _couriers = new List<CourierVehicle>();
        public IReadOnlyList<CourierVehicle> Couriers => _couriers;
        readonly List<CourierVehicle> _vans = new List<CourierVehicle>();
        /// <summary>Van Uang Lapis Baja aktif (Tahap 18).</summary>
        public IReadOnlyList<CourierVehicle> Vans => _vans;

        /// <summary>Total dolar tas uang diantar semua kendaraan.</summary>
        public int TotalCashDelivered
        {
            get
            {
                int n = 0;
                foreach (var c in _couriers) n += c.CashDelivered;
                foreach (var v in _vans) n += v.CashDelivered;
                return n;
            }
        }

        public int TotalTrips
        {
            get { int n = 0; foreach (var c in _couriers) n += c.TripsCompleted; return n; }
        }
        public int TotalRawDelivered
        {
            get { int n = 0; foreach (var c in _couriers) n += c.RawDelivered; return n; }
        }
        public int TotalProcessedDelivered
        {
            get { int n = 0; foreach (var c in _couriers) n += c.ProcessedDelivered; return n; }
        }

        public int TruckCost = 300;
        public int OwnedTrucks => _couriers.Count;

        /// <summary>Tombol TRUCK ($300): beli truk kurir baru.</summary>
        public bool BuyTruck()
        {
            var economy = EconomyAndHeatManager.Instance;
            if (economy == null || !economy.TrySpendCleanCash(TruckCost))
                return false;
            courierCount++;
            EnsureSpawned();
            Debug.Log("TRUCK_DIBELI total=" + _couriers.Count +
                      " clean=" + economy.CleanCash);
            return true;
        }
        public void BuyTruckButton() => BuyTruck();

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        public void Tick(float dt)
        {
            EnsureSpawned();
            var economy = EconomyAndHeatManager.Instance;
            IReadOnlyList<BuildingBase> buildings = economy != null
                ? economy.Buildings
                : System.Array.Empty<BuildingBase>();
            foreach (CourierVehicle courier in _couriers)
                if (courier != null) courier.Tick(dt, buildings);
            foreach (CourierVehicle van in _vans)
                if (van != null) van.Tick(dt, buildings);
        }

        /// <summary>
        /// Tahap 14: pulihkan jumlah + posisi truk dari save JSON.
        /// Muatan/jalur tidak disimpan: truk mulai Idle di posisi save.
        /// </summary>
        public void RestoreTrucks(System.Collections.Generic.List<Vector3> positions)
        {
            if (positions == null || positions.Count == 0) positions =
                new System.Collections.Generic.List<Vector3> { spawnPoints[0] };
            courierCount = positions.Count;
            EnsureSpawned();
            while (_couriers.Count > courierCount)
            {
                var extra = _couriers[_couriers.Count - 1];
                _couriers.RemoveAt(_couriers.Count - 1);
                if (extra != null)
                {
                    if (Application.isPlaying) Destroy(extra.gameObject);
                    else DestroyImmediate(extra.gameObject);
                }
            }
            for (int i = 0; i < _couriers.Count && i < positions.Count; i++)
            {
                var courier = _couriers[i];
                if (courier == null) continue;
                courier.ResetJob(); // mulai Idle, tanpa referensi lama
                var agent = courier.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (agent != null && agent.isOnNavMesh) agent.Warp(positions[i]);
                else courier.transform.position = positions[i];
            }
        }

        /// <summary>
        /// Tahap 18: pulihkan posisi Van Uang Lapis Baja dari save.
        /// Muatan tas tidak disimpan: van mulai Idle di posisi save.
        /// </summary>
        public void RestoreVans(List<Vector3> positions)
        {
            if (positions != null && positions.Count > 0)
                armoredVanCount = positions.Count;
            EnsureSpawned();
            if (positions == null) return;
            for (int i = 0; i < _vans.Count && i < positions.Count; i++)
            {
                var van = _vans[i];
                if (van == null) continue;
                van.ResetJob();
                var agent = van.GetComponent<UnityEngine.AI.NavMeshAgent>();
                if (agent != null && agent.isOnNavMesh)
                    agent.Warp(positions[i]);
                else van.transform.position = positions[i];
            }
        }

        public void EnsureSpawned()
        {
            if (courierPrefab != null)
                SpawnUpTo(courierPrefab, courierCount, spawnPoints,
                          "TrukKurir_", _couriers);
            // Tahap 18: van lapis baja otomatis ada sejak awal agar
            // tas uang brankas selalu ada yang menjemput.
            if (armoredVanPrefab != null)
                SpawnUpTo(armoredVanPrefab, armoredVanCount,
                          vanSpawnPoints, "VanUangLapisBaja_", _vans);
        }

        void SpawnUpTo(GameObject prefab, int count, Vector3[] points,
                       string namePrefix, List<CourierVehicle> list)
        {
            while (list.Count < count)
            {
                int i = list.Count;
                Vector3 pos = points != null && points.Length > 0
                    ? points[i % points.Length]
                    : new Vector3(i * 4f - 2f, 0f, -22f);
                GameObject go = Instantiate(prefab, pos,
                                            Quaternion.Euler(0f, 0f, 0f), transform);
                go.name = namePrefix + (i + 1);
                var courier = go.GetComponent<CourierVehicle>();
                if (courier != null)
                {
                    courier.EnsureAgent();
                    list.Add(courier);
                }
                else break;
            }
        }
    }
}
