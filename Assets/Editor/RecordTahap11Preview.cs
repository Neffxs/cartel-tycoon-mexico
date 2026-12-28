using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 11, 1280x720 30fps, 42 detik:
/// pasang 5 bangunan -> buka modal riset dari HUD -> scroll 3 cabang ->
/// beli Hydroponic/Chemical/Turbo/Shell (efek nyata) -> tutup ->
/// tap Farm, upgrade Lv1->2->3 (visual + kapasitas naik).
/// Batchmode: -executeMethod RecordTahap11Preview.Run
/// </summary>
public static class RecordTahap11Preview
{
    const float Duration = 42f;
    static readonly Vector3[] Layout =
    {
        new Vector3(-118f, 0f, 14f), new Vector3(-102f, 0f, 16f),
        new Vector3(-84f, 0f, 15f),  new Vector3(-116f, 0f, -10f),
        new Vector3(-92f, 0f, -12f),
    };

    public static void Run()
    {
        RoadNetwork.Clear();
        var rig = PreviewKit.Open("tahap11");
        var research = Object.FindFirstObjectByType<ResearchTreeManager>();
        research.Init();
        var canvas = Object.FindFirstObjectByType<Canvas>();
        var researchUi = Object.FindFirstObjectByType<ResearchTreeUI>();
        researchUi.Init(canvas);
        var upgradeUi = Object.FindFirstObjectByType<BuildingUpgradeUI>();
        upgradeUi.Init(canvas);
        var roads = Object.FindFirstObjectByType<RoadPlacementSystem>();
        roads.Init();
        var fleet = Object.FindFirstObjectByType<CourierFleet>();
        if (fleet != null) fleet.EnsureSpawned();
        var culling = Object.FindFirstObjectByType<PropCullingManager>();

        // Modal demo perekaman agar riset + upgrade terbukti satu video.
        rig.Economy.AddCleanCash(20000);
        rig.Economy.AddDirtyCash(3000);

        float[] kt = { 0f, 8f, 20f, 28f, 36f, 42f };
        Vector3[] targets =
        {
            new Vector3(-100f, 0f, 2f), new Vector3(-100f, 0f, 2f),
            new Vector3(-100f, 0f, 2f), new Vector3(-112f, 0f, 10f),
            new Vector3(-112f, 0f, 10f), new Vector3(-100f, 0f, 0f),
        };
        float[] yaws = { 45f, 45f, 45f, 45f, 45f, 45f };
        float[] zooms = { 54f, 54f, 54f, 34f, 34f, 58f };
        rig.Iso.smoothing = 5f;
        rig.Iso.SetDesired(targets[0], yaws[0], zooms[0]);
        rig.Iso.SnapToDesired();

        int placed = 0;
        float nextPlace = 0.8f;
        int step = 0;
        ProductionBuilding farm = null;
        ExportDock export = null;
        float farmIntervalBefore = 0f;
        int exportPriceBefore = 0, farmCapBefore = 0;
        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;
            PreviewKit.CameraAt(rig, t, kt, targets, yaws, zooms, dt);
            if (culling != null && i % 15 == 0) culling.Refresh();

            if (placed < Layout.Length && t >= nextPlace)
            {
                rig.Placement.StartPlacement(rig.Placement.buildingOptions[placed]);
                rig.Placement.MovePreviewTo(Layout[placed]);
                rig.Placement.ConfirmPlacement();
                placed++;
                nextPlace = t + 1.0f;
                if (placed == Layout.Length)
                {
                    foreach (var b in rig.Economy.Buildings)
                    {
                        if (b is ProductionBuilding p &&
                            p.inputKind == GoodsKind.None) farm = p;
                        if (b is ExportDock e) export = e;
                    }
                    farmIntervalBefore = farm.EffectiveInterval;
                    farmCapBefore = farm.EffectiveMaxCapacity;
                    exportPriceBefore = export.EffectivePrice;
                    // Jalan aspal penghubung agar kurir bisa jalan.
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.DragTo(new Vector3(-114f, 0f, 0f));
                    roads.DragTo(new Vector3(-88f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                }
            }

            if (step == 0 && t >= 8f)
            {
                ClickButton("TombolRiset"); // buka modal dari HUD atas
                step = 1;
            }
            else if (step == 1 && t >= 11f)
            {
                researchUi.SetScroll(0.55f); // scroll cabang tengah/bawah
                step = 2;
            }
            else if (step == 2 && t >= 13.5f)
            {
                researchUi.SetScroll(0f);
                ClickButton("Riset_hydroponic"); // Farm +35%
                step = 3;
            }
            else if (step == 3 && t >= 15.5f)
            {
                ClickButton("Riset_catalysts"); // nilai Lab +50%
                step = 4;
            }
            else if (step == 4 && t >= 17.5f)
            {
                researchUi.SetScroll(0.45f);
                ClickButton("Riset_turbo_diesel"); // kurir +40%
                step = 5;
            }
            else if (step == 5 && t >= 19.5f)
            {
                researchUi.SetScroll(0.85f);
                ClickButton("Riset_shell_corps"); // laundering +20%
                step = 6;
            }
            else if (step == 6 && t >= 22f)
            {
                ClickButton("TombolTutupRiset");
                step = 7;
            }
            else if (step == 7 && t >= 28f && farm != null)
            {
                upgradeUi.SelectBuilding(farm); // tap Farm
                step = 8;
            }
            else if (step == 8 && t >= 31f)
            {
                ClickButton("TombolUpgrade"); // Lv1 -> Lv2
                step = 9;
            }
            else if (step == 9 && t >= 34.5f)
            {
                ClickButton("TombolUpgrade"); // Lv2 -> Lv3
                step = 10;
            }

            rig.Label.text =
                t < 8f ? "TAHAP 11 — pohon riset & upgrade bangunan" :
                t < 13.5f ? "Modal riset: 12 upgrade, 3 cabang (scroll)" :
                t < 22f ? "Beli riset: Farm +35%, Lab +50%, kurir +40%, cuci +20%" :
                t < 28f ? "Efek nyata: interval Farm & harga ekspor berubah" :
                t < 34.5f ? "Tap Farm -> upgrade Level 2 (cincin emas + bendera)" :
                            "Level 3: menara aksen + kapasitas x2";
            rig.Stats.text =
                "Clean $" + rig.Economy.CleanCash.ToString("N0") +
                "  Riset " + research.UnlockedCount + "/12" +
                (farm != null
                    ? "  Farm Lv" + farm.Level + " interval " +
                      farm.EffectiveInterval.ToString("F2") + "dtk kap " +
                      farm.EffectiveMaxCapacity
                    : "") +
                (export != null ? "  Ekspor $" + export.EffectivePrice : "");

            PreviewKit.TickWorld(rig, dt);
            if (fleet != null && t >= 6f) fleet.Tick(dt);
            if (upgradeUi.IsOpen) upgradeUi.Refresh();
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);
        Debug.Log("RECORD_TAHAP11_OK frames=" + frames +
                  " unlocked=" + research.UnlockedCount +
                  " farmInterval=" + farmIntervalBefore.ToString("F2") + "->" +
                  (farm != null ? farm.EffectiveInterval.ToString("F2") : "?") +
                  " farmCap=" + farmCapBefore + "->" +
                  (farm != null ? farm.EffectiveMaxCapacity : 0) +
                  " farmLevel=" + (farm != null ? farm.Level : 0) +
                  " exportPrice=" + exportPriceBefore + "->" +
                  (export != null ? export.EffectivePrice : 0) +
                  " courierSpeedx=" + research.CourierSpeedMultiplier.ToString("F2") +
                  " launderRatex=" + research.LaunderRateMultiplier.ToString("F2") +
                  " clean=" + rig.Economy.CleanCash +
                  " dirty=" + rig.Economy.DirtyCash +
                  " trip=" + (fleet != null ? fleet.TotalTrips : 0));
    }

    static void ClickButton(string name)
    {
        var go = GameObject.Find(name);
        if (go != null) go.GetComponent<Button>().onClick.Invoke();
        else Debug.LogWarning("TAHAP11 tombol tidak ketemu: " + name);
    }
}
