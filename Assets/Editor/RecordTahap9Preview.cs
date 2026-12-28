using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

/// <summary>
/// Satu rekaman preview TAHAP 9, 1280x720 30fps, 42 detik, tanpa teks
/// debug: pasang 5 bangunan -> drag-build jalan aspal (lurus, sudut, T,
/// 4-arah) + cabang jalan tanah -> truk kurir prioritaskan jalan dan
/// melaju 2x di aspal antar barang.
/// Batchmode: -executeMethod RecordTahap9Preview.Run
/// </summary>
public static class RecordTahap9Preview
{
    const float Duration = 44f;
    static readonly Vector3[] Layout =
    {
        new Vector3(-118f, 0f, 14f), new Vector3(-102f, 0f, 16f),
        new Vector3(-84f, 0f, 15f),  new Vector3(-116f, 0f, -10f),
        new Vector3(-92f, 0f, -12f),
    };

    public static void Run()
    {
        RoadNetwork.Clear();
        var rig = PreviewKit.Open("tahap9");
        rig.Label.text = "";
        rig.Stats.text = "";
        var placement = rig.Placement;
        var roads = Object.FindFirstObjectByType<RoadPlacementSystem>();
        roads.Init();
        var fleet = Object.FindFirstObjectByType<CourierFleet>();
        if (fleet != null) fleet.EnsureSpawned();
        var culling = Object.FindFirstObjectByType<GameTycoon.Core.PropCullingManager>();

        float[] kt = { 0f, 8f, 20f, 44f };
        Vector3[] targets =
        {
            new Vector3(-100f, 0f, 2f), new Vector3(-100f, 0f, 2f),
            new Vector3(-100f, 0f, 0f), new Vector3(-100f, 0f, 0f),
        };
        float[] yaws = { 45f, 45f, 42f, 45f };
        float[] zooms = { 52f, 52f, 46f, 40f };
        rig.Iso.smoothing = 7f;
        rig.Iso.SetDesired(targets[0], yaws[0], zooms[0]);
        rig.Iso.SnapToDesired();

        int placed = 0;
        float nextPlace = 0.8f;
        int roadStep = 0;
        float nextRoad = 8.5f;
        int cleanBeforeRoads = 0;
        float maxMultiplier = 1f;
        float maxRoadSpeed = 0f;
        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;
            PreviewKit.CameraAt(rig, t, kt, targets, yaws, zooms, dt);
            if (culling != null && i % 15 == 0) culling.Refresh();

            if (placed < Layout.Length && t >= nextPlace)
            {
                placement.StartPlacement(placement.buildingOptions[placed]);
                placement.MovePreviewTo(Layout[placed]);
                placement.ConfirmPlacement();
                placed++;
                nextPlace = t + 1.0f;
                if (placed == Layout.Length)
                    cleanBeforeRoads = rig.Economy.CleanCash;
            }

            // Drag-build bertahap dalam anggaran CleanCash awal:
            // segmen aspal utama dulu, lalu perpanjangan jalan tanah.
            if (placed == Layout.Length && t >= nextRoad && roadStep < 6)
            {
                switch (roadStep)
                {
                    case 0: // aspal horizontal utama (lurus)
                        roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                        roads.DragTo(new Vector3(-108f, 0f, 0f));
                        roads.DragTo(new Vector3(-94f, 0f, 0f));
                        break;
                    case 1: // tanah perpanjangan horizontal
                        roads.SetRoadMode(RoadNetwork.RoadKind.Dirt, true);
                        roads.DragTo(new Vector3(-114f, 0f, 0f));
                        roads.DragTo(new Vector3(-110f, 0f, 0f));
                        roads.BeginStroke();
                        roads.DragTo(new Vector3(-92f, 0f, 0f));
                        roads.DragTo(new Vector3(-88f, 0f, 0f));
                        break;
                    case 2: // tanah vertikal memotong aspal (4-arah)
                        roads.BeginStroke();
                        roads.DragTo(new Vector3(-100f, 0f, -6f));
                        roads.DragTo(new Vector3(-100f, 0f, 6f));
                        break;
                    case 3: // cabang tanah belok (sudut + T)
                        roads.BeginStroke();
                        roads.DragTo(new Vector3(-92f, 0f, 0f));
                        roads.DragTo(new Vector3(-92f, 0f, -4f));
                        break;
                    case 4: // cabang tanah utara
                        roads.BeginStroke();
                        roads.DragTo(new Vector3(-108f, 0f, 0f));
                        roads.DragTo(new Vector3(-108f, 0f, 4f));
                        break;
                    case 5:
                        roads.SetRoadMode(RoadNetwork.RoadKind.Dirt, false);
                        break;
                }
                roadStep++;
                nextRoad = t + 1.6f;
                Debug.Log("TAHAP9REC step=" + roadStep +
                          " tiles=" + RoadNetwork.TileCount +
                          " clean=" + rig.Economy.CleanCash);
            }

            PreviewKit.TickWorld(rig, dt);
            if (fleet != null && t >= 6f) fleet.Tick(dt);
            if (fleet != null)
                foreach (CourierVehicle c in fleet.Couriers)
                {
                    maxMultiplier = Mathf.Max(maxMultiplier,
                                              c.RoadSpeedMultiplier);
                    if (c.RoadSpeedMultiplier > 1.5f)
                        maxRoadSpeed = Mathf.Max(maxRoadSpeed, c.CurrentSpeed);
                }
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);
        Debug.Log("RECORD_TAHAP9_OK frames=" + frames +
                  " bangunan=" + rig.Economy.Buildings.Count +
                  " tiles=" + RoadNetwork.TileCount +
                  " cleanBeforeRoads=" + cleanBeforeRoads +
                  " clean=" + rig.Economy.CleanCash +
                  " dirty=" + rig.Economy.DirtyCash +
                  " trip=" + (fleet != null ? fleet.TotalTrips : 0) +
                  " maxMultiplier=" + maxMultiplier.ToString("F1") +
                  " maxRoadSpeed=" + maxRoadSpeed.ToString("F1") +
                  " areaCostAspal=" +
                  UnityEngine.AI.NavMesh.GetAreaCost(RoadNetwork.AsphaltArea));
    }
}
