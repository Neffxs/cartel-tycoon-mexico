using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

/// <summary>
/// Satu rekaman preview TAHAP 8, 1280x720 30fps, 40 detik, tanpa teks
/// debug tengah layar: jembatan Paso Fronterizo (pilar luar guardrail +
/// ramp halus) -> papan FRONTERA OESTE -> kapal tertambat di crane
/// Costa Esmeralda -> kota adobe -> Valle Inicial (grid hanya tampil
/// saat placement, badge label, tombol TRUCK, truk debu/headlight/rem).
/// Batchmode: -executeMethod RecordTahap8Preview.Run
/// </summary>
public static class RecordTahap8Preview
{
    const float Duration = 48f;
    static readonly Vector3[] Layout =
    {
        new Vector3(-118f, 0f, 14f), new Vector3(-102f, 0f, 16f),
        new Vector3(-84f, 0f, 15f),  new Vector3(-116f, 0f, -10f),
        new Vector3(-92f, 0f, -12f),
    };

    public static void Run()
    {
        var rig = PreviewKit.Open("tahap8");
        rig.Label.text = "";
        rig.Stats.text = "";
        var placement = rig.Placement;
        var fleet = Object.FindFirstObjectByType<CourierFleet>();
        if (fleet != null) fleet.EnsureSpawned();
        var culling = Object.FindFirstObjectByType<GameTycoon.Core.PropCullingManager>();

        float[] kt = { 0f, 7f, 10f, 14f, 17f, 22f, 25f, 48f };
        Vector3[] targets =
        {
            new Vector3(16f, 0f, 132f), new Vector3(16f, 0f, 132f),   // jembatan
            new Vector3(-260f, 0f, 182f), new Vector3(-260f, 0f, 182f), // papan
            new Vector3(-402f, 0f, 0f), new Vector3(-402f, 0f, 0f),   // kapal+crane
            new Vector3(-205f, 0f, 205f),                             // kota adobe
            new Vector3(-100f, 0f, -6f),                              // Valle
        };
        // target terakhir ditahan sampai akhir lewat segmen 25->40
        float[] yaws = { 30f, 30f, 12f, 12f, 55f, 55f, 45f, 45f };
        float[] zooms = { 66f, 66f, 46f, 46f, 112f, 112f, 78f, 60f };
        rig.Iso.smoothing = 7f;
        rig.Iso.SetDesired(targets[0], yaws[0], zooms[0]);
        rig.Iso.SnapToDesired();

        bool gridNormal = placement.GridVisible;
        int placed = 0;
        float nextPlace = 25.5f;
        bool gridDuring = false, gridAfter = true, truckBought = false;
        bool brakeSeen = false, headlightSeen = false;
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
                gridDuring = placement.GridVisible;
                placement.MovePreviewTo(Layout[placed]);
                placement.ConfirmPlacement();
                placed++;
                nextPlace = t + 1.1f;
                if (placed == Layout.Length) gridAfter = placement.GridVisible;
            }
            if (!truckBought && t >= 32f && fleet != null)
                truckBought = fleet.BuyTruck();

            PreviewKit.TickWorld(rig, dt);
            if (fleet != null && t >= 25f) fleet.Tick(dt);
            if (fleet != null)
                foreach (CourierVehicle c in fleet.Couriers)
                {
                    if (c.Braking) brakeSeen = true;
                    if (c.headlights != null)
                        foreach (Light l in c.headlights)
                            if (l != null && l.enabled) headlightSeen = true;
                }
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);
        Debug.Log("RECORD_TAHAP8_OK frames=" + frames +
                  " bangunan=" + rig.Economy.Buildings.Count +
                  " gridNormal=" + gridNormal + " gridPlacement=" + gridDuring +
                  " gridSesudah=" + gridAfter +
                  " truckBought=" + truckBought +
                  " trucks=" + (fleet != null ? fleet.OwnedTrucks : 0) +
                  " trip=" + (fleet != null ? fleet.TotalTrips : 0) +
                  " brake=" + brakeSeen + " headlight=" + headlightSeen +
                  " clean=" + rig.Economy.CleanCash +
                  " dirty=" + rig.Economy.DirtyCash);
    }
}
