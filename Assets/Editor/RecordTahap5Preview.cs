using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 5, 1280x720 30fps, 24 detik:
/// vista lebar peta 120x120 (mesa/canyon/highway/airstrip) -> turun ke zona
/// grid -> placement Farm/Lab/Warehouse masih jalan (ghost snap 2x2, tombol
/// PASANG/BATAL) -> tur highway & airstrip -> vista sore penutup.
/// Frame PNG ke workspace, dirakit ffmpeg jadi tahap5-preview.mp4.
/// Batchmode: -executeMethod RecordTahap5Preview.Run
/// </summary>
public static class RecordTahap5Preview
{
    const int Width = 1280, Height = 720, Fps = 30;
    const float Duration = 24f;
    static readonly string FrameDir =
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile)
        + "/workspace/game-tycoon/frames/tahap5";

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var cam = Object.FindFirstObjectByType<Camera>();
        var iso = cam.GetComponent<MobileIsometricCamera>();
        var placement = Object.FindFirstObjectByType<BuildingPlacementSystem>();
        placement.Init();
        var economy = Object.FindFirstObjectByType<EconomyAndHeatManager>();
        economy.Init();
        var hud = Object.FindFirstObjectByType<TycoonHUDManager>();
        hud.Bind(economy);

        var canvas = Object.FindFirstObjectByType<Canvas>();
        var labelGo = new GameObject("LabelFase", typeof(RectTransform), typeof(Text));
        labelGo.transform.SetParent(canvas.transform, false);
        var labelRect = labelGo.GetComponent<RectTransform>();
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(0f, 0f);
        labelRect.pivot = new Vector2(0f, 0f);
        labelRect.anchoredPosition = new Vector2(24f, 235f);
        labelRect.sizeDelta = new Vector2(1200f, 60f);
        var label = labelGo.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 32;
        label.fontStyle = FontStyle.Bold;
        label.color = Color.white;
        var shadow = labelGo.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(2f, -2f);

        Directory.CreateDirectory(FrameDir);
        foreach (string f in Directory.GetFiles(FrameDir)) File.Delete(f);

        var rt = new RenderTexture(Width, Height, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.aspect = (float)Width / Height;
        iso.smoothing = 3.4f;

        // Keyframe kamera: (waktu, target, yaw, zoom)
        float[] kt = { 0f, 5f, 8.5f, 16.5f, 18.6f, 20.8f, 24f };
        Vector3[] kTarget =
        {
            new Vector3(0f, 0f, 4f), new Vector3(-6f, 0f, 2f), new Vector3(0f, 0f, 0f),
            new Vector3(0f, 0f, 0f), new Vector3(-2f, 0f, -33f),
            new Vector3(33f, 0f, 4f), new Vector3(0f, 0f, 4f),
        };
        float[] kYaw = { 45f, 32f, 45f, 45f, 40f, 55f, 38f };
        float[] kZoom = { 80f, 66f, 37f, 37f, 44f, 48f, 78f };

        iso.SetDesired(kTarget[0], kYaw[0], kZoom[0]);
        iso.SnapToDesired();

        // Jadwal placement: mulai, titik seret awal->akhir, konfirmasi.
        // Farm diseret melintasi grid agar snap 2x2 terlihat.
        bool farmStarted = false, farmDone = false;
        bool labStarted = false, labDone = false;
        bool whStarted = false, whDone = false;

        int frames = Mathf.RoundToInt(Duration * Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)Fps;
            float dt = 1f / Fps;

            // Kamera mengikuti keyframe (interpolasi halus smoothstep).
            int seg = 0;
            while (seg < kt.Length - 2 && t > kt[seg + 1]) seg++;
            float f = Mathf.Clamp01((t - kt[seg]) / (kt[seg + 1] - kt[seg]));
            f = f * f * (3f - 2f * f);
            iso.SetDesired(Vector3.Lerp(kTarget[seg], kTarget[seg + 1], f),
                           Mathf.LerpAngle(kYaw[seg], kYaw[seg + 1], f),
                           Mathf.Lerp(kZoom[seg], kZoom[seg + 1], f));
            iso.StepSmoothing(dt);

            // --- placement masih jalan di atas pad grid gurun ---
            if (!farmStarted && t >= 9f)
            {
                placement.StartPlacement(placement.buildingOptions[0]); // Farm
                farmStarted = true;
            }
            if (farmStarted && !farmDone)
            {
                float drag = Mathf.Clamp01((t - 9.4f) / 2.2f);
                placement.MovePreviewTo(Vector3.Lerp(
                    new Vector3(10f, 0f, -8f), new Vector3(-8f, 0f, 4f), drag));
                if (t >= 12.2f)
                {
                    placement.ConfirmPlacement();
                    farmDone = true;
                    Debug.Log("TAHAP5REC farm terpasang valid=" + placement.PreviewIsValid +
                              " bangunan=" + economy.Buildings.Count);
                }
            }
            if (!labStarted && t >= 12.8f)
            {
                placement.StartPlacement(placement.buildingOptions[1]); // Lab
                placement.MovePreviewTo(new Vector3(-2f, 0f, 4f));
                labStarted = true;
            }
            if (labStarted && !labDone && t >= 14.2f)
            {
                placement.ConfirmPlacement();
                labDone = true;
                Debug.Log("TAHAP5REC lab terpasang bangunan=" + economy.Buildings.Count);
            }
            if (!whStarted && t >= 14.8f)
            {
                placement.StartPlacement(placement.buildingOptions[2]); // Warehouse
                placement.MovePreviewTo(new Vector3(4f, 0f, 4f));
                whStarted = true;
            }
            if (whStarted && !whDone && t >= 16.2f)
            {
                placement.ConfirmPlacement();
                whDone = true;
                Debug.Log("TAHAP5REC warehouse terpasang bangunan=" + economy.Buildings.Count +
                          " clean=" + economy.CleanCash);
            }

            foreach (BuildingBase bb in economy.Buildings) bb.TickBuilding(dt);
            economy.Tick(dt);
            placement.RefreshFloatingButtons();
            hud.Refresh();

            label.text =
                t < 5f ? "Tahap 5: gurun Sinaloa 120x120 — mesa, canyon, airstrip" :
                t < 8.5f ? "Zona bangun datar di tengah, grid 2x2 tetap selaras" :
                t < 12.2f ? "Placement Farm: seret ghost, snap grid 2x2" :
                t < 16.5f ? "Lab & Warehouse terpasang — placement tetap jalan" :
                t < 18.6f ? "Highway perbatasan, pagar & menara pengawas" :
                t < 20.8f ? "Airstrip timur — jalur ekspor udara" :
                "Sore Meksiko: cahaya hangat, fog debu, Bloom + ACES";

            Canvas.ForceUpdateCanvases();
            cam.Render();

            RenderTexture.active = rt;
            var tex = new Texture2D(Width, Height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(FrameDir, $"frame_{i:D4}.png"), tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            RenderTexture.active = null;
        }

        cam.targetTexture = null;
        Debug.Log("RECORD_TAHAP5_OK frames=" + frames + " dir=" + FrameDir +
                  " bangunan=" + economy.Buildings.Count);
    }
}
