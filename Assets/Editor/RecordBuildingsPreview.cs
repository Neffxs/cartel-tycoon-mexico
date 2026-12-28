using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview bangunan 1280x720 30fps (26 detik):
/// pasang Farm/Lab/Warehouse/Laundromat/ExportDock lewat placement ->
/// produksi goods naik tiap 4 dtk -> goods Farm diantar ke Warehouse ->
/// goods Warehouse+Lab diantar ke ExportDock, terjual jadi DirtyCash ->
/// Laundromat mencuci Dirty jadi Clean + heat naik tiap 3 dtk.
/// Antar goods disimulasikan (kurir belum ada) lewat API Take/TryStore/
/// Deliver yang sama. Batchmode: -executeMethod RecordBuildingsPreview.Run
/// </summary>
public static class RecordBuildingsPreview
{
    const int Width = 1280, Height = 720, Fps = 30;
    const float Duration = 26f;
    // Frame di workspace (tmpfs /tmp hanya 512MB, tidak muat 780 frame).
    static readonly string FrameDir =
        System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile)
        + "/workspace/game-tycoon/frames/buildings";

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
        labelRect.sizeDelta = new Vector2(1100f, 60f);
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
        iso.SetDesired(new Vector3(0f, 0f, 0f), 45f, 36f);
        iso.SnapToDesired();

        string[] names = { "Farm", "Lab", "Warehouse", "Laundromat", "ExportDock" };
        Vector3[] spots =
        {
            new Vector3(-12f, 0f, 2f), new Vector3(-6f, 0f, 2f),
            new Vector3(0f, 0f, 2f), new Vector3(6f, 0f, 2f),
            new Vector3(12f, 0f, 2f),
        };
        var placed = new BuildingBase[5];
        bool[] started = new bool[5];
        bool toWarehouse = false, toExport = false;

        int frames = Mathf.RoundToInt(Duration * Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)Fps;
            float dt = 1f / Fps;

            iso.SetDesired(new Vector3(0f, 0f, 0f), 45f, 36f);
            iso.StepSmoothing(dt);

            // Pasang kelima prefab, satu per detik.
            for (int b = 0; b < 5; b++)
            {
                if (!started[b] && t >= 0.3f + b)
                {
                    placement.StartPlacement(placement.buildingOptions[b]);
                    placement.MovePreviewTo(spots[b]);
                    started[b] = true;
                }
                if (started[b] && placed[b] == null && t >= 0.9f + b)
                {
                    placement.ConfirmPlacement();
                    foreach (BuildingBase bb in economy.Buildings)
                        if (bb.buildingName == names[b] ||
                            (names[b] == "ExportDock" && bb.buildingName == "Export Dock"))
                            placed[b] = bb;
                    Log(economy, "pasang " + names[b]);
                }
            }

            // Semua bangunan berdetak (produksi 4 dtk, laundering 3 dtk).
            foreach (BuildingBase bb in economy.Buildings)
                bb.TickBuilding(dt);
            economy.Tick(dt);

            var farm = placed[0] as ProductionBuilding;
            var lab = placed[1] as ProductionBuilding;
            var warehouse = placed[2] as WarehouseBuilding;
            var dock = placed[4] as ExportDock;

            // Antar goods Farm -> Warehouse (simulasi kurir).
            if (!toWarehouse && t >= 11f && farm != null && warehouse != null)
            {
                int moved = warehouse.TryStore(farm.TakeGoods(99));
                toWarehouse = true;
                Log(economy, "farm->warehouse goods=" + moved +
                    " gudang=" + warehouse.StoredGoods);
            }
            // Antar goods Warehouse + Lab -> ExportDock, terjual DirtyCash.
            if (!toExport && t >= 15f && warehouse != null && lab != null && dock != null)
            {
                int goods = warehouse.TakeGoods(99) + lab.TakeGoods(99);
                int earned = dock.DeliverGoods(goods);
                toExport = true;
                Log(economy, "export goods=" + goods + " dirty+=" + earned);
            }

            placement.RefreshFloatingButtons();
            hud.Refresh();

            label.text =
                t < 5f ? "Pasang Farm, Lab, Warehouse, Laundromat, Export Dock" :
                t < 11f ? "Farm & Lab produksi goods tiap 4 dtk" :
                t < 15f ? "Goods Farm diantar ke Warehouse (simulasi kurir)" :
                t < 19f ? "Goods dijual Export Dock jadi DirtyCash" :
                "Laundromat cuci Dirty jadi Clean + heat naik tiap 3 dtk";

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

        Log(economy, "akhir terdaftar=" + economy.Buildings.Count);
        cam.targetTexture = null;
        Debug.Log("RECORD_OK frames=" + frames + " dir=" + FrameDir);
    }

    static void Log(EconomyAndHeatManager e, string step) =>
        Debug.Log("BUILDINGS " + step + " clean=" + e.CleanCash +
                  " dirty=" + e.DirtyCash + " heat=" + e.GlobalHeat.ToString("F1"));
}
