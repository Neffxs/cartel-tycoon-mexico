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
/// Satu rekaman preview ekonomi & heat 1280x720 30fps (15 detik):
/// pasang 2 bangunan -> belanja Clean -> Dirty masuk -> launder ->
/// heat naik -> 100 raid polisi (bangunan abu, banner hitung mundur,
/// 15 detik dipercepat) -> bangunan aktif lagi, heat 35.
/// Batchmode: -executeMethod RecordEconomyPreview.Run
/// </summary>
public static class RecordEconomyPreview
{
    const int Width = 1280, Height = 720, Fps = 30;
    const float Duration = 15f;
    const string FrameDir = "/tmp/tycoon-economy-frames";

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
        labelRect.anchoredPosition = new Vector2(24f, 110f);
        labelRect.sizeDelta = new Vector2(900f, 60f);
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

        var rt = new RenderTexture(Width, Height, 24);
        cam.targetTexture = rt;
        cam.aspect = (float)Width / Height;
        iso.smoothing = 8f;
        iso.SetDesired(new Vector3(-1f, 0f, -2f), 45f, 27f);
        iso.SnapToDesired();

        int frames = Mathf.RoundToInt(Duration * Fps);
        bool b1 = false, b1done = false, b2 = false, b2done = false;
        bool spent = false, dirty = false, laundered = false;
        bool heat1 = false, raid = false;

        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)Fps;

            // Kamera perlahan menjauh di akhir.
            float zoom = t < 12f ? 27f : Mathf.Lerp(27f, 34f, (t - 12f) / 3f);
            iso.SetDesired(new Vector3(-1f, 0f, -2f), 45f, zoom);
            iso.StepSmoothing(1f / Fps);

            // Pasang dua bangunan lewat sistem placement yang sama.
            if (!b1 && t >= 0.3f) { placement.StartPlacement(); placement.MovePreviewTo(new Vector3(-6f, 0f, -2f)); b1 = true; }
            if (b1 && !b1done && t >= 0.9f) { placement.ConfirmPlacement(); b1done = true; }
            if (!b2 && t >= 1.2f) { placement.StartPlacement(); placement.MovePreviewTo(new Vector3(4f, 0f, -2f)); b2 = true; }
            if (b2 && !b2done && t >= 1.8f) { placement.ConfirmPlacement(); b2done = true; Log(economy, "awal"); }

            if (!spent && t >= 2.6f)
            {
                bool ok = economy.TrySpendCleanCash(1200);
                spent = true; Log(economy, "spend1200 ok=" + ok);
            }
            if (!dirty && t >= 4.2f) { economy.AddDirtyCash(3000); dirty = true; Log(economy, "dirty+3000"); }
            if (!laundered && t >= 5.8f)
            {
                int got = economy.LaunderMoney(2000, 0.7f, 25f);
                laundered = true; Log(economy, "launder2000 got=" + got);
            }
            if (!heat1 && t >= 7.4f) { economy.AddHeat(40f); heat1 = true; Log(economy, "heat+40"); }
            if (!raid && t >= 9f) { economy.AddHeat(40f); raid = true; Log(economy, "heat+40 raid"); }

            // Timer raid 15 detik dipercepat: habis dalam +-3,5 detik video.
            if (raid && economy.RaidSecondsRemaining > 0f)
                economy.Tick((1f / Fps) * (15f / 3.5f));

            placement.RefreshFloatingButtons();
            hud.Refresh();

            label.text =
                t < 0.9f ? "Pasang bangunan 1" :
                t < 1.8f ? "Pasang bangunan 2" :
                t < 2.6f ? "Saldo awal: Clean $5.000" :
                t < 4.2f ? "TrySpendCleanCash(1200)" :
                t < 5.8f ? "AddDirtyCash(3000)" :
                t < 7.4f ? "LaunderMoney(2000, 0.7, heat+25)" :
                t < 9f ? "AddHeat(40) - aktivitas ilegal" :
                t < 12.6f ? "Heat 100: RAID! Tutup 15 dtk (dipercepat)" :
                "Bangunan aktif lagi, heat reset 35";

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

        Log(economy, "akhir");
        cam.targetTexture = null;
        Debug.Log("RECORD_OK frames=" + frames + " dir=" + FrameDir);
    }

    static void Log(EconomyAndHeatManager e, string step) =>
        Debug.Log("ECONOMY " + step + " clean=" + e.CleanCash +
                  " dirty=" + e.DirtyCash + " heat=" + e.GlobalHeat +
                  " raidRemaining=" + e.RaidSecondsRemaining.ToString("F1"));
}
