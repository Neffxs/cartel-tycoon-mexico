using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Camera;

/// <summary>
/// Rekam preview deterministik 1280x720 30fps (12 detik):
/// kamera geser -> zoom -> rotasi -> preview bangunan muncul di tengah
/// pandangan -> diseret menempel grid 2x2 -> tombol PASANG ditekan ->
/// kamera menjauh. Frame PNG ke /tmp/tycoon-frames, dirakit ffmpeg.
/// Batchmode: -executeMethod RecordTycoonPreview.Run
/// </summary>
public static class RecordTycoonPreview
{
    const int Width = 1280, Height = 720, Fps = 30;
    const float Duration = 13f;
    const string FrameDir = "/tmp/tycoon-frames";

    struct Key
    {
        public float t; public Vector3 target; public float yaw; public float zoom;
        public Key(float t, Vector3 target, float yaw, float zoom)
        { this.t = t; this.target = target; this.yaw = yaw; this.zoom = zoom; }
    }

    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var cam = Object.FindFirstObjectByType<Camera>();
        var iso = cam.GetComponent<MobileIsometricCamera>();
        var placement = Object.FindFirstObjectByType<BuildingPlacementSystem>();
        placement.Init();

        // Label fase di pojok kiri atas (hanya untuk video, scene tidak disimpan).
        var canvas = Object.FindFirstObjectByType<Canvas>();
        var labelGo = new GameObject("LabelFase", typeof(RectTransform), typeof(Text));
        labelGo.transform.SetParent(canvas.transform, false);
        var labelRect = labelGo.GetComponent<RectTransform>();
        labelRect.anchorMin = labelRect.anchorMax = new Vector2(0f, 1f);
        labelRect.pivot = new Vector2(0f, 1f);
        labelRect.anchoredPosition = new Vector2(24f, -18f);
        labelRect.sizeDelta = new Vector2(700f, 60f);
        var label = labelGo.GetComponent<Text>();
        label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        label.fontSize = 34;
        label.fontStyle = FontStyle.Bold;
        label.color = Color.white;
        var shadow = labelGo.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
        shadow.effectDistance = new Vector2(2f, -2f);

        var keys = new[]
        {
            new Key(0f,    new Vector3(-6f, 0f, -6f), 45f,  28f),
            new Key(3f,    new Vector3(8f, 0f, 6f),   45f,  28f),  // geser
            new Key(5f,    new Vector3(8f, 0f, 6f),   45f,  14f),  // zoom in
            new Key(7f,    new Vector3(8f, 0f, 6f),   120f, 20f),  // rotasi
            new Key(10f,   new Vector3(2f, 0f, 2f),   120f, 24f),  // seret preview
            new Key(11f,   new Vector3(2f, 0f, 2f),   120f, 24f),  // preview ke-2 + batal
            new Key(13f,   new Vector3(-2f, 0f, 0f),  60f,  34f),  // menjauh
        };

        Directory.CreateDirectory(FrameDir);
        foreach (string f in Directory.GetFiles(FrameDir)) File.Delete(f);

        var rt = new RenderTexture(Width, Height, 24);
        cam.targetTexture = rt;
        cam.aspect = (float)Width / Height;
        iso.smoothing = 8f;

        int frames = Mathf.RoundToInt(Duration * Fps);
        bool spawned = false, confirmed = false, spawned2 = false, cancelled = false;
        Vector3 dragFrom = Vector3.zero, dragTo = new Vector3(-6f, 0f, -4f);

        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)Fps;

            // Interpolasi keyframe kamera (smoothstep antar kunci).
            Key a = keys[0], b = keys[keys.Length - 1];
            for (int k = 0; k < keys.Length - 1; k++)
                if (t >= keys[k].t && t <= keys[k + 1].t) { a = keys[k]; b = keys[k + 1]; break; }
            float span = Mathf.Max(0.0001f, b.t - a.t);
            float u = Mathf.Clamp01((t - a.t) / span);
            u = u * u * (3f - 2f * u);
            iso.SetDesired(Vector3.Lerp(a.target, b.target, u),
                           Mathf.Lerp(a.yaw, b.yaw, u),
                           Mathf.Lerp(a.zoom, b.zoom, u));
            if (i == 0) iso.SnapToDesired(); else iso.StepSmoothing(1f / Fps);

            // Fase penempatan bangunan.
            if (!spawned && t >= 7f)
            {
                placement.StartPlacement(); // muncul di tengah pandangan (8,6)
                dragFrom = placement.PreviewPosition;
                spawned = true;
                Debug.Log("PREVIEW_SPAWN pos=" + dragFrom);
            }
            if (spawned && !confirmed && t >= 7.5f && t < 10f)
            {
                float du = Mathf.Clamp01((t - 7.5f) / 2.5f);
                du = du * du * (3f - 2f * du);
                placement.MovePreviewTo(Vector3.Lerp(dragFrom, dragTo, du)); // snap 2x2
            }
            if (spawned && !confirmed && t >= 10.2f)
            {
                Debug.Log("PREVIEW_CONFIRM pos=" + placement.PreviewPosition +
                          " valid=" + placement.PreviewIsValid);
                placement.ConfirmPlacement();
                confirmed = true;
            }
            // Preview kedua lalu BATAL (semua dalam satu rekaman).
            if (confirmed && !spawned2 && t >= 10.6f)
            {
                placement.StartPlacement();
                dragFrom = placement.PreviewPosition;
                spawned2 = true;
                Debug.Log("PREVIEW2_SPAWN pos=" + dragFrom);
            }
            if (spawned2 && !cancelled && t >= 10.8f && t < 11.4f)
            {
                float du = Mathf.Clamp01((t - 10.8f) / 0.6f);
                placement.MovePreviewTo(Vector3.Lerp(dragFrom,
                    new Vector3(-6f, 0f, -4f), du)); // menabrak bangunan -> merah
            }
            if (spawned2 && !cancelled && t >= 11.6f)
            {
                Debug.Log("PREVIEW2_CANCEL pos=" + placement.PreviewPosition +
                          " valid=" + placement.PreviewIsValid);
                placement.CancelPlacement();
                cancelled = true;
            }
            placement.RefreshFloatingButtons();

            label.text =
                t < 3f ? "Kamera: geser (pan)" :
                t < 5f ? "Kamera: zoom" :
                t < 7f ? "Kamera: rotasi" :
                t < 7.5f ? "Preview bangunan di tengah pandangan" :
                t < 10.2f ? "Seret preview, snap grid 2x2" :
                t < 10.6f ? "PASANG ditekan" :
                t < 11.6f ? "Preview ke-2: posisi tidak sah (merah)" :
                t < 12f ? "BATAL ditekan" : "Bangunan terpasang, preview batal";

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
        Debug.Log("RECORD_OK frames=" + frames + " dir=" + FrameDir);
    }
}
