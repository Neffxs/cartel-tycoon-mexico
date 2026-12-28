using UnityEditor;
using UnityEngine;
using GameTycoon.Building;

/// <summary>
/// Satu rekaman preview TAHAP 6, 1280x720 30fps, 32 detik: kelima bangunan
/// besar Meksiko dipasang lewat placement (snap grid 2x2, footprint baru),
/// satu percobaan tabrakan ditolak (ghost merah, PASANG nonaktif), lalu tur
/// zoom dekat detail tiap bangunan termasuk zoom minimum 6.
/// Frame PNG dirakit ffmpeg jadi tahap6-preview.mp4.
/// Batchmode: -executeMethod RecordTahap6Preview.Run
/// </summary>
public static class RecordTahap6Preview
{
    const float Duration = 32f;

    // Layout akhir (footprint besar, tanpa overlap di pad 50x50).
    static readonly Vector3 FarmPos = new Vector3(-16f, 0f, 12f);   // 12x12
    static readonly Vector3 LabPos = new Vector3(-2f, 0f, 14f);     // 10x10
    static readonly Vector3 WhPos = new Vector3(14f, 0f, 13f);      // 12x10
    static readonly Vector3 LaundryPos = new Vector3(-14f, 0f, -8f);// 10x10
    static readonly Vector3 ExportPos = new Vector3(8f, 0f, -10f);  // 12x12

    public static void Run()
    {
        var rig = PreviewKit.Open("tahap6");
        var placement = rig.Placement;

        float[] kt = { 0f, 3f, 9f, 16.5f, 19.5f, 22f, 24.5f, 27f, 29.5f, 32f };
        Vector3[] targets =
        {
            new Vector3(0f, 0f, 2f), new Vector3(-8f, 0f, 8f),
            new Vector3(2f, 0f, 6f), FarmPos, LabPos, WhPos,
            new Vector3(-14f, 0f, -9f), ExportPos, new Vector3(0f, 0f, 2f),
            new Vector3(0f, 0f, 2f),
        };
        float[] yaws = { 45f, 42f, 45f, 38f, 48f, 40f, 44f, 50f, 42f, 38f };
        float[] zooms = { 46f, 40f, 42f, 17f, 16f, 17f, 6f, 17f, 46f, 46f };
        rig.Iso.SetDesired(targets[0], yaws[0], zooms[0]);
        rig.Iso.SnapToDesired();

        int stage = 0;
        bool collisionChecked = false;
        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;
            PreviewKit.CameraAt(rig, t, kt, targets, yaws, zooms, dt);

            // --- urutan placement kelima bangunan besar ---
            if (stage == 0 && t >= 2f)
            {
                placement.StartPlacement(placement.buildingOptions[0]); // Farm
                stage = 1;
            }
            if (stage == 1)
            {
                float drag = Mathf.Clamp01((t - 2.4f) / 2.2f);
                placement.MovePreviewTo(Vector3.Lerp(
                    new Vector3(-22f, 0f, 18f), FarmPos, drag));
                if (t >= 5.2f)
                {
                    placement.ConfirmPlacement();
                    stage = 2;
                    Debug.Log("TAHAP6REC farm terpasang fp=" + placement.PreviewFootprint +
                              " bangunan=" + rig.Economy.Buildings.Count +
                              " clean=" + rig.Economy.CleanCash);
                }
            }
            if (stage == 2 && t >= 5.8f)
            {
                placement.StartPlacement(placement.buildingOptions[1]); // Lab
                placement.MovePreviewTo(FarmPos); // sengaja tabrakan dengan Farm
                stage = 3;
            }
            if (stage == 3)
            {
                if (!collisionChecked && t >= 7f)
                {
                    bool validBefore = placement.PreviewIsValid;
                    bool confirmEnabled = placement.confirmButton != null &&
                                          placement.confirmButton.interactable;
                    placement.ConfirmPlacement(); // harus ditolak
                    collisionChecked = true;
                    Debug.Log("TAHAP6REC tabrakan valid=" + validBefore +
                              " pasangAktif=" + confirmEnabled +
                              " bangunanSetelahTolak=" + rig.Economy.Buildings.Count +
                              " masihPlacement=" + placement.IsPlacing);
                }
                if (t >= 7.6f)
                {
                    float drag = Mathf.Clamp01((t - 7.6f) / 1.2f);
                    placement.MovePreviewTo(Vector3.Lerp(FarmPos, LabPos, drag));
                }
                if (t >= 9.2f)
                {
                    placement.ConfirmPlacement();
                    stage = 4;
                    Debug.Log("TAHAP6REC lab terpasang bangunan=" +
                              rig.Economy.Buildings.Count + " clean=" + rig.Economy.CleanCash);
                }
            }
            if (stage == 4 && t >= 9.8f)
            {
                placement.StartPlacement(placement.buildingOptions[2]); // Warehouse
                stage = 5;
            }
            if (stage == 5)
            {
                float drag = Mathf.Clamp01((t - 10.2f) / 1.4f);
                placement.MovePreviewTo(Vector3.Lerp(
                    new Vector3(6f, 0f, 2f), WhPos, drag));
                if (t >= 12f)
                {
                    placement.ConfirmPlacement();
                    stage = 6;
                }
            }
            if (stage == 6 && t >= 12.6f)
            {
                placement.StartPlacement(placement.buildingOptions[3]); // Laundromat
                placement.MovePreviewTo(LaundryPos);
                stage = 7;
            }
            if (stage == 7 && t >= 14.2f)
            {
                placement.ConfirmPlacement();
                stage = 8;
            }
            if (stage == 8 && t >= 14.8f)
            {
                placement.StartPlacement(placement.buildingOptions[4]); // ExportDock
                float drag = 0f;
                placement.MovePreviewTo(Vector3.Lerp(
                    new Vector3(0f, 0f, -18f), ExportPos, drag));
                stage = 9;
            }
            if (stage == 9)
            {
                float drag = Mathf.Clamp01((t - 15.2f) / 1.2f);
                placement.MovePreviewTo(Vector3.Lerp(
                    new Vector3(0f, 0f, -18f), ExportPos, drag));
                if (t >= 16.8f)
                {
                    placement.ConfirmPlacement();
                    stage = 10;
                    Debug.Log("TAHAP6REC kelima bangunan terpasang=" +
                              rig.Economy.Buildings.Count +
                              " clean=" + rig.Economy.CleanCash);
                }
            }

            PreviewKit.TickWorld(rig, dt);

            rig.Label.text =
                t < 5.2f ? "Tahap 6: Farm compound besar 12x12 — greenhouse + shade net" :
                t < 7.6f ? "Tabrakan ditolak: ghost merah, tombol PASANG nonaktif" :
                t < 9.2f ? "Lab industri 10x10 — silo kimia + vent" :
                t < 12f ? "Warehouse adobe 12x10 — atap seng + truck bay" :
                t < 14.2f ? "Laundromat hacienda 10x10 — genteng + neon sign" :
                t < 16.8f ? "Export Dock 12x12 — hangar airstrip + checkpoint" :
                t < 19.5f ? "Detail Farm: baris tanaman + dinding compound" :
                t < 22f ? "Detail Lab: silo, pipa, kamera keamanan" :
                t < 24.5f ? "Detail Warehouse: pintu roll + forklift" :
                t < 27f ? "Zoom minimum 6: neon LAVANDERIA dari dekat" :
                t < 29.5f ? "Detail Export Dock: pesawat + menara pengawas" :
                "Lima bangunan besar Meksiko terpasang tanpa overlap";
            rig.Stats.text = "Bangunan: " + rig.Economy.Buildings.Count + "/5" +
                             "   CleanCash: $" + rig.Economy.CleanCash +
                             "   Heat: " + rig.Economy.GlobalHeat.ToString("F1");

            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);
        Debug.Log("RECORD_TAHAP6_OK frames=" + frames + " dir=" + rig.FrameDir +
                  " bangunan=" + rig.Economy.Buildings.Count +
                  " clean=" + rig.Economy.CleanCash +
                  " collisionChecked=" + collisionChecked);
    }
}
