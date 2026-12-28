using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;

/// <summary>
/// Satu rekaman preview PETA 800, 1280x720 30fps, 38 detik: vista peta
/// 800x800 10 region -> Coastal Port -> Border Crossing + jembatan sungai
/// -> Valle Inicial pasang 5 bangunan + truk kurir belok tilt antar barang
/// -> zoom papan nama LAVANDERIA terbaca benar. Frame PNG dirakit ffmpeg
/// jadi peta800-preview.mp4.
/// Batchmode: -executeMethod RecordPeta800Preview.Run
/// </summary>
public static class RecordPeta800Preview
{
    const float Duration = 44f;
    static readonly Vector3 Start = new Vector3(-100f, 0f, 0f);
    static readonly Vector3[] Layout =
    {
        new Vector3(-118f, 0f, 14f),  // Farm
        new Vector3(-102f, 0f, 16f),  // Lab
        new Vector3(-84f, 0f, 15f),   // Warehouse
        new Vector3(-116f, 0f, -10f), // Laundromat
        new Vector3(-92f, 0f, -12f),  // ExportDock
    };

    public static void Run()
    {
        var rig = PreviewKit.Open("peta800");
        var placement = rig.Placement;
        var fleet = Object.FindFirstObjectByType<CourierFleet>();
        if (fleet != null) fleet.EnsureSpawned();
        var culling = Object.FindFirstObjectByType<PropCullingManager>();

        // Keyframe dengan fase tahan agar tiap landmark benar-benar terlihat.
        float[] kt = { 0f, 6f, 9f, 13f, 16f, 20f, 23f, 27f, 37f, 40f, 44f };
        Vector3[] targets =
        {
            new Vector3(0f, 0f, 0f), new Vector3(0f, 0f, 0f),       // vista 800
            new Vector3(-360f, 0f, 0f), new Vector3(-360f, 0f, 0f), // Coastal Port
            new Vector3(0f, 0f, 312f), new Vector3(0f, 0f, 312f),   // Border
            new Vector3(14f, 0f, 140f),                             // jembatan
            Start, Start,                                           // Valle + kurir
            new Vector3(-116f, 0f, -16f),                           // papan nama
            new Vector3(-116f, 0f, -16f),
        };
        float[] yaws = { 45f, 45f, 35f, 35f, 22f, 22f, 42f, 45f, 40f, 2f, 0f };
        float[] zooms = { 680f, 680f, 128f, 128f, 80f, 80f, 72f, 54f, 46f, 18f, 16f };
        rig.Iso.smoothing = 9f;
        rig.Iso.SetDesired(targets[0], yaws[0], zooms[0]);
        rig.Iso.SnapToDesired();

        int placed = 0;
        float nextPlace = 1.0f; // bangun awal, produksi jalan selama tur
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
                nextPlace = t + 0.7f;
                Debug.Log("PETA800REC bangunan=" + rig.Economy.Buildings.Count +
                          " clean=" + rig.Economy.CleanCash);
            }

            PreviewKit.TickWorld(rig, dt);
            if (fleet != null && t >= 6f) fleet.Tick(dt);

            rig.Label.text =
                t < 6f ? "Peta 800x800: 10 region lembah, pesisir & perbatasan Meksiko" :
                t < 13f ? "Costa Esmeralda: Coastal Port, crane & kapal kargo" :
                t < 20f ? "Paso Fronterizo: Border Crossing & pos pemeriksaan" :
                t < 27f ? "Sungai + jembatan highway, lalu Valle Inicial" :
                t < 37f ? "Truk kurir antar barang: belok halus, bodi tilt, roda berputar" :
                "Papan nama LAVANDERIA terbaca benar (dibalik 180 derajat)";
            rig.Stats.text =
                "Region 10  Zona 210x210 / 160x200  Bangunan:" +
                rig.Economy.Buildings.Count +
                "  Trip:" + (fleet != null ? fleet.TotalTrips : 0) +
                "  Dirty:$" + rig.Economy.DirtyCash +
                "  Clean:$" + rig.Economy.CleanCash +
                "  Prop tampil:" + (culling != null ? culling.VisibleProps : 0) +
                "/" + (culling != null ? culling.TotalProps : 0);

            if (i % (PreviewKit.Fps * 6) == 0)
                Debug.Log("PETA800REC t=" + t.ToString("F0") +
                          " target=" + rig.Iso.DesiredTarget +
                          " zoom=" + rig.Iso.DesiredZoom.ToString("F0") +
                          " trip=" + (fleet != null ? fleet.TotalTrips : 0));
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);
        Debug.Log("RECORD_PETA800_OK frames=" + frames +
                  " bangunan=" + rig.Economy.Buildings.Count +
                  " trip=" + (fleet != null ? fleet.TotalTrips : 0) +
                  " dirty=" + rig.Economy.DirtyCash +
                  " clean=" + rig.Economy.CleanCash +
                  " propTampil=" + (culling != null ? culling.VisibleProps : 0) +
                  "/" + (culling != null ? culling.TotalProps : 0));
    }
}
