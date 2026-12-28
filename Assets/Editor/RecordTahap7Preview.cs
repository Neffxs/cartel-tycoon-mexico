using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

/// <summary>
/// Satu rekaman preview TAHAP 7, 1280x720 30fps, 42 detik: rantai produksi
/// bertingkat fisik — Farm RawCrops diantar truk kurir (NavMesh, roda
/// berputar, debu) ke Lab/Warehouse buffer, Lab refine jadi
/// ProcessedGoods, kurir antar ke ExportDock jadi DirtyCash besar,
/// Laundromat mencuci jadi CleanCash. Stok/saldo berubah di label.
/// Frame PNG dirakit ffmpeg jadi tahap7-preview.mp4.
/// Batchmode: -executeMethod RecordTahap7Preview.Run
/// </summary>
public static class RecordTahap7Preview
{
    const float Duration = 42f;

    static readonly Vector3[] Layout =
    {
        new Vector3(-16f, 0f, 12f),  // Farm 12x12
        new Vector3(-2f, 0f, 14f),   // Lab 10x10
        new Vector3(14f, 0f, 13f),   // Warehouse 12x10
        new Vector3(-14f, 0f, -8f),  // Laundromat 10x10
        new Vector3(8f, 0f, -10f),   // ExportDock 12x12
    };

    public static void Run()
    {
        var rig = PreviewKit.Open("tahap7");
        var placement = rig.Placement;

        // Armada kurir dari scene; buat bila setup belum memasangnya.
        var fleet = Object.FindFirstObjectByType<CourierFleet>();
        if (fleet == null)
        {
            var go = new GameObject("LogistikKurir");
            fleet = go.AddComponent<CourierFleet>();
            fleet.courierPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                "Assets/_Project/Prefabs/CourierTruck.prefab");
            fleet.courierCount = 2;
        }
        fleet.EnsureSpawned();

        float[] kt = { 0f, 7f, 30f, 36f, 42f };
        Vector3[] targets =
        {
            new Vector3(0f, 0f, 2f), new Vector3(0f, 0f, 2f),
            new Vector3(0f, 0f, 2f), Layout[4], new Vector3(0f, 0f, 2f),
        };
        float[] yaws = { 45f, 42f, 48f, 44f, 40f };
        float[] zooms = { 44f, 38f, 34f, 21f, 46f };
        rig.Iso.SetDesired(targets[0], yaws[0], zooms[0]);
        rig.Iso.SnapToDesired();

        int placed = 0;
        float nextPlace = 0.6f;
        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            // Kamera mengikuti titik tengah armada saat logistik berjalan.
            if (t >= 7f && t < 30f && fleet.Couriers.Count > 0)
            {
                Vector3 mid = Vector3.zero;
                foreach (CourierVehicle c in fleet.Couriers)
                    mid += c.transform.position;
                mid /= fleet.Couriers.Count;
                targets[1] = Vector3.Lerp(targets[1],
                    new Vector3(mid.x * 0.55f, 0f, mid.z * 0.55f + 1f), 0.02f);
                targets[2] = targets[1];
            }
            PreviewKit.CameraAt(rig, t, kt, targets, yaws, zooms, dt);

            // Pasang kelima bangunan di awal (biaya total $3600 dari $5000).
            if (placed < Layout.Length && t >= nextPlace)
            {
                placement.StartPlacement(placement.buildingOptions[placed]);
                placement.MovePreviewTo(Layout[placed]);
                placement.ConfirmPlacement();
                placed++;
                nextPlace = t + 1.1f;
                Debug.Log("TAHAP7REC bangunan terpasang=" + rig.Economy.Buildings.Count +
                          " clean=" + rig.Economy.CleanCash);
            }

            PreviewKit.TickWorld(rig, dt);
            fleet.Tick(dt);

            ProductionBuilding farm = null, lab = null;
            WarehouseBuilding warehouse = null;
            ExportDock export = null;
            foreach (BuildingBase b in rig.Economy.Buildings)
            {
                if (b is ProductionBuilding p && p.inputKind == GoodsKind.None) farm = p;
                else if (b is ProductionBuilding p2) lab = p2;
                else if (b is WarehouseBuilding w) warehouse = w;
                else if (b is ExportDock e) export = e;
            }

            rig.Label.text =
                t < 6f ? "Tahap 7: rantai Farm -> Lab -> Warehouse -> Export Dock" :
                t < 14f ? "Truk kurir ambil RawCrops dari Farm (NavMesh + debu)" :
                t < 22f ? "Lab refine RawCrops jadi ProcessedGoods, gudang buffer" :
                t < 32f ? "ProcessedGoods diantar ke Export Dock: DirtyCash besar" :
                "Laundromat mencuci DirtyCash jadi CleanCash";
            rig.Stats.text =
                "Farm Raw:" + (farm != null ? farm.StoredGoods : 0) +
                "  Lab Raw:" + (lab != null ? lab.StoredInput : 0) +
                " Proc:" + (lab != null ? lab.StoredGoods : 0) +
                "  Gudang:" + (warehouse != null ? warehouse.StoredGoods : 0) +
                "  Ekspor:" + (export != null ? export.GoodsSold : 0) +
                "  Trip:" + fleet.TotalTrips +
                "  Dirty:$" + rig.Economy.DirtyCash +
                "  Clean:$" + rig.Economy.CleanCash;

            if (i % (PreviewKit.Fps * 7) == 0)
                Debug.Log("TAHAP7REC t=" + t.ToString("F0") +
                          " trips=" + fleet.TotalTrips +
                          " rawDelivered=" + fleet.TotalRawDelivered +
                          " procDelivered=" + fleet.TotalProcessedDelivered +
                          " dirty=" + rig.Economy.DirtyCash +
                          " clean=" + rig.Economy.CleanCash);

            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);
        Debug.Log("RECORD_TAHAP7_OK frames=" + frames + " dir=" + rig.FrameDir +
                  " bangunan=" + rig.Economy.Buildings.Count +
                  " trips=" + fleet.TotalTrips +
                  " rawDelivered=" + fleet.TotalRawDelivered +
                  " procDelivered=" + fleet.TotalProcessedDelivered +
                  " dirty=" + rig.Economy.DirtyCash +
                  " clean=" + rig.Economy.CleanCash +
                  " heat=" + rig.Economy.GlobalHeat.ToString("F1"));
    }
}
