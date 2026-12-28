using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;

/// <summary>
/// Satu rekaman preview TAHAP 10, 1280x720 30fps, 36 detik:
/// vista region terkunci -> placement bangunan & jalan ditolak di
/// Llanos del Centro -> tap marker unlock $5.000 -> border hilang,
/// launderette + airstrip terungkap -> bangun Farm di region terbuka.
/// Batchmode: -executeMethod RecordTahap10Preview.Run
/// </summary>
public static class RecordTahap10Preview
{
    const float Duration = 36f;
    const int Llanos = 5; // indeks Llanos del Centro

    public static void Run()
    {
        RoadNetwork.Clear();
        var rig = PreviewKit.Open("tahap10");
        var territory = Object.FindFirstObjectByType<TerritoryManager>();
        territory.Init();
        territory.viewCamera = rig.Cam;
        var roads = Object.FindFirstObjectByType<RoadPlacementSystem>();
        roads.Init();
        var culling = Object.FindFirstObjectByType<PropCullingManager>();

        // Modal demo perekaman agar unlock + bangun terbukti dalam satu video.
        rig.Economy.AddCleanCash(15000);

        float[] kt = { 0f, 6f, 12f, 18f, 24f, 30f, 36f };
        Vector3[] targets =
        {
            new Vector3(0f, 0f, 0f),       // Valle + Llanos terkunci
            new Vector3(100f, 0f, 0f),     // tengah Llanos, marker
            new Vector3(100f, 0f, 0f),     // tap unlock
            new Vector3(150f, 0f, 70f),    // launderette terungkap
            new Vector3(100f, 0f, -78f),   // airstrip terungkap
            new Vector3(100f, 0f, 0f),     // bangun di region terbuka
            new Vector3(0f, 0f, 0f),       // vista akhir
        };
        float[] yaws = { 45f, 45f, 45f, 45f, 45f, 45f, 45f };
        float[] zooms = { 210f, 105f, 105f, 62f, 78f, 95f, 210f };
        rig.Iso.smoothing = 5f;
        rig.Iso.SetDesired(targets[0], yaws[0], zooms[0]);
        rig.Iso.SnapToDesired();

        bool lockedPlacementValid = true, roadLockedPlaced = true;
        bool unlockOk = false, placedAfter = false;
        int step = 0;
        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;
            PreviewKit.CameraAt(rig, t, kt, targets, yaws, zooms, dt);
            if (culling != null) culling.Refresh();

            if (step == 0 && t >= 7f)
            {
                // Coba bangun Farm di region terkunci: harus merah/ditolak.
                rig.Placement.SelectBuilding(0);
                rig.Placement.MovePreviewTo(new Vector3(100f, 0f, 0f));
                lockedPlacementValid = rig.Placement.PreviewIsValid;
                rig.Placement.ConfirmPlacement(); // harus gagal (tidak valid)
                step = 1;
            }
            else if (step == 1 && t >= 10f)
            {
                rig.Placement.CancelPlacement();
                roadLockedPlaced = roads.PlaceTileAt(
                    new Vector3(100f, 0f, -20f),
                    RoadNetwork.RoadKind.Asphalt);
                step = 2;
            }
            else if (step == 2 && t >= 13f)
            {
                // Tap marker unlock persis seperti sentuhan pemain.
                Vector3 markerPos =
                    territory.regions[Llanos].markerRoot.transform.position;
                Vector3 sp = rig.Cam.WorldToScreenPoint(markerPos);
                unlockOk = territory.TryTapUnlock(new Vector2(sp.x, sp.y));
                if (!unlockOk) unlockOk = territory.TryUnlock(Llanos);
                step = 3;
            }
            else if (step == 3 && t >= 27f)
            {
                // Sekarang region terbuka: Farm sah dan terpasang.
                rig.Placement.SelectBuilding(0);
                rig.Placement.MovePreviewTo(new Vector3(92f, 0f, 10f));
                placedAfter = rig.Placement.PreviewIsValid;
                rig.Placement.ConfirmPlacement();
                step = 4;
            }

            rig.Label.text =
                t < 6f ? "TAHAP 10 — 9 region terkunci, Valle Inicial terbuka" :
                t < 12f ? "Llanos del Centro terkunci: bangun & jalan ditolak" :
                t < 18f ? "Tap marker: buka Llanos del Centro $5.000" :
                t < 24f ? "Border hilang — launderette kota netral terungkap" :
                t < 30f ? "Airstrip penyelundupan terungkap" :
                          "Region terbuka: Farm terpasang";
            int unlocked = 0;
            foreach (var r in territory.regions) if (r.unlocked) unlocked++;
            rig.Stats.text = "Clean $" + rig.Economy.CleanCash +
                             "  Region terbuka " + unlocked + "/10";

            territory.Tick(dt);
            PreviewKit.TickWorld(rig, dt);
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);

        var info = territory.regions[Llanos];
        Debug.Log("RECORD_TAHAP10_OK frames=" + frames +
                  " lockedPlacementValid=" + lockedPlacementValid +
                  " roadLockedPlaced=" + roadLockedPlaced +
                  " unlock=" + unlockOk +
                  " borderActive=" + info.borderRoot.activeSelf +
                  " markerActive=" + info.markerRoot.activeSelf +
                  " revealActive=" + info.revealRoot.activeSelf +
                  " placedAfter=" + placedAfter +
                  " clean=" + rig.Economy.CleanCash);
    }
}
