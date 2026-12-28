using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;
using GameTycoon.Logistics;

/// <summary>
/// Verifikasi Tahap 6+7 tanpa render: prefab besar + footprint, placement
/// tabrakan ditolak, NavMesh 120x120 radius agen, dan simulasi rantai
/// produksi 90 detik dengan truk kurir fisik.
/// Batchmode: -executeMethod VerifyTahap67.Run
/// </summary>
public static class VerifyTahap67
{
    public static void Run()
    {
        int failures = 0;
        void Check(bool ok, string name)
        {
            Debug.Log("VERIFY67 " + (ok ? "PASS " : "FAIL ") + name);
            if (!ok) failures++;
        }

        // --- prefab Tahap 6 ---
        string[] names = { "Farm", "Lab", "Warehouse", "Laundromat", "ExportDock" };
        foreach (string n in names)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/" + n + ".prefab");
            Check(prefab != null, n + " prefab ada");
            if (prefab == null) continue;
            var bb = prefab.GetComponent<BuildingBase>();
            var go = Object.Instantiate(prefab);
            Bounds b = BuildingKit.Measure(go);
            bool fpOk = bb.footprint.x >= 8f && bb.footprint.x <= 12f &&
                        bb.footprint.y >= 8f && bb.footprint.y <= 12f;
            bool boundsOk = b.size.x <= bb.footprint.x + 0.6f &&
                            b.size.z <= bb.footprint.y + 0.6f && b.size.y > 3f;
            Check(fpOk && boundsOk && bb.buildCost > 0 &&
                  go.GetComponent<NavMeshObstacle>() != null &&
                  go.GetComponent<BoxCollider>() != null,
                  n + " fp=" + bb.footprint + " bounds=" + b.size.ToString("F1") +
                  " cost=" + bb.buildCost + " script=" + bb.GetType().Name);
            Object.DestroyImmediate(go);
        }

        // --- prefab kurir Tahap 7 ---
        var truckPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/Prefabs/CourierTruck.prefab");
        Check(truckPrefab != null, "CourierTruck prefab ada");
        if (truckPrefab != null)
        {
            var agent = truckPrefab.GetComponent<NavMeshAgent>();
            var courier = truckPrefab.GetComponent<CourierVehicle>();
            Check(agent != null && agent.radius >= 0.85f &&
                  agent.agentTypeID == CourierVehicle.CourierAgentTypeId &&
                  courier != null && courier.wheels != null && courier.wheels.Length >= 4 &&
                  courier.dust != null,
                  "kurir agentRadius=" + (agent != null ? agent.radius : -1) +
                  " wheels=" + (courier != null && courier.wheels != null
                      ? courier.wheels.Length : 0) +
                  " dust=" + (courier != null && courier.dust != null));
        }

        // --- scene: zoom, placement tabrakan, NavMesh ---
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var iso = Object.FindFirstObjectByType<MobileIsometricCamera>();
        Check(iso != null && iso.minZoom == 6f, "minZoom=" + (iso != null ? iso.minZoom : -1));

        var ground = GameObject.Find("Ground");
        var surface = ground.GetComponent<NavMeshSurface>();
        Check(surface != null && surface.size.x >= 120f && surface.size.z >= 120f &&
              surface.agentTypeID == CourierVehicle.CourierAgentTypeId &&
              surface.navMeshData != null,
              "navmesh size=" + (surface != null ? surface.size.ToString() : "null"));
        if (surface != null && surface.navMeshData != null)
            NavMesh.AddNavMeshData(surface.navMeshData);
        var settings = NavMesh.GetSettingsByID(CourierVehicle.CourierAgentTypeId);
        Check(settings.agentRadius >= 0.85f, "agentType radius=" + settings.agentRadius);
        var path = new NavMeshPath();
        bool pathOk = NavMesh.CalculatePath(new Vector3(-20f, 0f, -20f),
                                            new Vector3(20f, 0f, 20f),
                                            NavMesh.AllAreas, path);
        Check(pathOk && path.status == NavMeshPathStatus.PathComplete,
              "navmesh path status=" + path.status + " corners=" + path.corners.Length);

        var economy = Object.FindFirstObjectByType<EconomyAndHeatManager>();
        economy.Init();
        var placement = Object.FindFirstObjectByType<BuildingPlacementSystem>();
        placement.Init();
        Vector3[] layout =
        {
            new Vector3(-16f, 0f, 12f), new Vector3(-2f, 0f, 14f),
            new Vector3(14f, 0f, 13f), new Vector3(-14f, 0f, -8f),
            new Vector3(8f, 0f, -10f),
        };
        placement.StartPlacement(placement.buildingOptions[0]);
        placement.MovePreviewTo(layout[0]);
        Check(placement.PreviewIsValid, "placement Farm sah fp=" + placement.PreviewFootprint);
        placement.ConfirmPlacement();
        placement.StartPlacement(placement.buildingOptions[1]);
        placement.MovePreviewTo(layout[0]); // tabrakan
        bool overlapValid = placement.PreviewIsValid;
        bool confirmEnabled = placement.confirmButton != null &&
                              placement.confirmButton.interactable;
        placement.ConfirmPlacement();
        Check(!overlapValid && !confirmEnabled && economy.Buildings.Count == 1 &&
              placement.IsPlacing,
              "tabrakan ditolak valid=" + overlapValid + " pasangAktif=" + confirmEnabled);
        placement.MovePreviewTo(layout[1]);
        placement.ConfirmPlacement();
        for (int i = 2; i < layout.Length; i++)
        {
            placement.StartPlacement(placement.buildingOptions[i]);
            placement.MovePreviewTo(layout[i]);
            placement.ConfirmPlacement();
        }
        Check(economy.Buildings.Count == 5 && economy.CleanCash == 1400,
              "5 bangunan clean=" + economy.CleanCash + " (5000-3600)");

        // --- simulasi rantai 90 detik ---
        var fleet = Object.FindFirstObjectByType<CourierFleet>();
        if (fleet == null)
        {
            var go = new GameObject("LogistikKurir");
            fleet = go.AddComponent<CourierFleet>();
            fleet.courierPrefab = truckPrefab;
            fleet.courierCount = 2;
        }
        fleet.EnsureSpawned();
        const float dt = 1f / 30f;
        float minTruckBuildingDist = float.MaxValue;
        for (int step = 0; step < 90 * 30; step++)
        {
            foreach (BuildingBase bb in economy.Buildings) bb.TickBuilding(dt);
            economy.Tick(dt);
            fleet.Tick(dt);
            // Truk tidak boleh masuk footprint bangunan mana pun.
            foreach (CourierVehicle c in fleet.Couriers)
            foreach (BuildingBase bb in economy.Buildings)
            {
                Vector3 p = c.transform.position;
                Vector3 ctr = bb.transform.position;
                float dx = Mathf.Max(0f, Mathf.Abs(p.x - ctr.x) - bb.footprint.x * 0.5f);
                float dz = Mathf.Max(0f, Mathf.Abs(p.z - ctr.z) - bb.footprint.y * 0.5f);
                minTruckBuildingDist = Mathf.Min(minTruckBuildingDist,
                                                 Mathf.Sqrt(dx * dx + dz * dz));
            }
        }

        ProductionBuilding farm = null, lab = null;
        WarehouseBuilding warehouse = null;
        ExportDock export = null;
        LaunderingBuilding laundromat = null;
        foreach (BuildingBase b in economy.Buildings)
        {
            if (b is ProductionBuilding p && p.inputKind == GoodsKind.None) farm = p;
            else if (b is ProductionBuilding p2) lab = p2;
            else if (b is WarehouseBuilding w) warehouse = w;
            else if (b is ExportDock e) export = e;
            else if (b is LaunderingBuilding l) laundromat = l;
        }
        Debug.Log("VERIFY67_CHAIN trips=" + fleet.TotalTrips +
                  " rawDelivered=" + fleet.TotalRawDelivered +
                  " procDelivered=" + fleet.TotalProcessedDelivered +
                  " farmStock=" + farm.StoredGoods +
                  " labInput=" + lab.StoredInput + " labProc=" + lab.StoredGoods +
                  " labRefined=" + lab.TotalRefined +
                  " warehouseTotalStored=" + warehouse.TotalStored +
                  " warehouseStock=" + warehouse.StoredGoods +
                  " exportSold=" + export.GoodsSold +
                  " dirtyEarned=" + export.DirtyEarned +
                  " laundered=" + laundromat.TotalLaundered +
                  " dirty=" + economy.DirtyCash + " clean=" + economy.CleanCash +
                  " heat=" + economy.GlobalHeat.ToString("F1") +
                  " minTruckBuildingDist=" + minTruckBuildingDist.ToString("F2"));
        Check(fleet.TotalTrips >= 4, "trip kurir >=4");
        Check(fleet.TotalRawDelivered >= 8, "RawCrops terkirim >=8");
        Check(lab.TotalRefined >= 2, "Lab refine >=2 ProcessedGoods");
        Check(export.GoodsSold >= 2 && export.DirtyEarned >= 600,
              "ekspor ProcessedGoods jadi DirtyCash besar");
        Check(warehouse.TotalStored >= 1, "Warehouse buffer terpakai");
        Check(minTruckBuildingDist > 0.3f, "truk tidak menembus bangunan");

        Debug.Log(failures == 0 ? "VERIFY67_OK semua PASS"
                                : "VERIFY67_GAGAL failures=" + failures);
    }
}
