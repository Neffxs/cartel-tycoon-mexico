using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 12, 1280x720 30fps, 54 detik:
/// pasang 5 bangunan -> modal LETNAN (8 potret, scroll) -> rekrut
/// Marco/Lucia/Ernesto -> tap Lab tugaskan Lucia (lepas + tugaskan
/// lagi) -> tap Laundromat tugaskan Ernesto -> tap Farm tugaskan
/// Marco -> gaji 1 menit dibayar -> heat 100 tiga kali (raid, Farm
/// dijaga Enforcer) -> layar Suksesi Capo (pause) -> promosikan
/// Lucia jadi Capo baru -> modal letnan status CAPO -> lanjut main.
/// Batchmode: -executeMethod RecordTahap12Preview.Run
/// </summary>
public static class RecordTahap12Preview
{
    const float Duration = 54f;
    static readonly Vector3[] Layout =
    {
        new Vector3(-118f, 0f, 14f), new Vector3(-102f, 0f, 16f),
        new Vector3(-84f, 0f, 15f),  new Vector3(-116f, 0f, -10f),
        new Vector3(-92f, 0f, -12f),
    };

    public static void Run()
    {
        RoadNetwork.Clear();
        var rig = PreviewKit.Open("tahap12");
        var research = Object.FindFirstObjectByType<ResearchTreeManager>();
        if (research != null) research.Init();
        var system = Object.FindFirstObjectByType<LieutenantSystem>();
        system.Init();
        var canvas = Object.FindFirstObjectByType<Canvas>();
        var researchUi = Object.FindFirstObjectByType<ResearchTreeUI>();
        if (researchUi != null) researchUi.Init(canvas);
        var lieutenantUi = Object.FindFirstObjectByType<LieutenantUI>();
        lieutenantUi.Init(canvas);
        var upgradeUi = Object.FindFirstObjectByType<BuildingUpgradeUI>();
        upgradeUi.Init(canvas);
        var roads = Object.FindFirstObjectByType<RoadPlacementSystem>();
        roads.Init();
        var fleet = Object.FindFirstObjectByType<CourierFleet>();
        if (fleet != null) fleet.EnsureSpawned();
        var culling = Object.FindFirstObjectByType<PropCullingManager>();

        // Modal demo perekaman agar rekrut 3 letnan terbukti satu video.
        rig.Economy.AddCleanCash(25000);
        rig.Economy.AddDirtyCash(3000);

        float[] kt = { 0f, 14f, 32f, 40f, 46f, 54f };
        Vector3[] targets =
        {
            new Vector3(-100f, 0f, 2f), new Vector3(-100f, 0f, 2f),
            new Vector3(-108f, 0f, 8f), new Vector3(-100f, 0f, 2f),
            new Vector3(-100f, 0f, 2f), new Vector3(-100f, 0f, 0f),
        };
        float[] yaws = { 45f, 45f, 45f, 45f, 45f, 45f };
        float[] zooms = { 54f, 54f, 42f, 56f, 56f, 58f };
        rig.Iso.smoothing = 5f;
        rig.Iso.SetDesired(targets[0], yaws[0], zooms[0]);
        rig.Iso.SnapToDesired();

        int placed = 0;
        float nextPlace = 0.8f;
        int step = 0;
        ProductionBuilding farm = null, lab = null;
        LaunderingBuilding laundry = null;
        float labIntervalBefore = 0f, launderRateBefore = 0f;
        int labGoodsBefore = 0, launderAmountBefore = 0;
        bool successionSeen = false;
        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;
            bool paused = system.IsSuccessionOpen;
            if (!paused)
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
                        if (b is ProductionBuilding p2 &&
                            p2.inputKind != GoodsKind.None) lab = p2;
                        if (b is LaunderingBuilding l) laundry = l;
                    }
                    labIntervalBefore = lab.EffectiveInterval;
                    labGoodsBefore = lab.EffectiveGoodsPerCycle;
                    launderRateBefore = laundry.EffectiveRate;
                    launderAmountBefore = laundry.EffectiveAmount;
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.DragTo(new Vector3(-114f, 0f, 0f));
                    roads.DragTo(new Vector3(-88f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                }
            }

            if (step == 0 && t >= 6f) { ClickButton("TombolLetnan"); step = 1; }
            else if (step == 1 && t >= 8.5f) { lieutenantUi.SetScroll(1f); step = 2; }
            else if (step == 2 && t >= 10f)
            { lieutenantUi.SetScroll(0f); ClickButton("LetnanAksi_marco"); step = 3; }
            else if (step == 3 && t >= 11.5f) { ClickButton("LetnanAksi_lucia"); step = 4; }
            else if (step == 4 && t >= 13f) { ClickButton("LetnanAksi_ernesto"); step = 5; }
            else if (step == 5 && t >= 14.5f) { ClickButton("TombolTutupLetnan"); step = 6; }
            else if (step == 6 && t >= 15.5f && lab != null)
            { upgradeUi.SelectBuilding(lab); step = 7; } // tap Lab
            else if (step == 7 && t >= 17f) { ClickButton("TombolLetnanBangunan"); step = 8; }
            else if (step == 8 && t >= 18.5f) { ClickButton("LetnanAksi_lucia"); step = 9; }
            else if (step == 9 && t >= 20f) { ClickButton("LetnanAksi_lucia"); step = 10; } // lepas
            else if (step == 10 && t >= 21.5f) { ClickButton("LetnanAksi_lucia"); step = 11; } // tugaskan lagi
            else if (step == 11 && t >= 23f) { ClickButton("TombolTutupLetnan"); step = 12; }
            else if (step == 12 && t >= 23.8f && laundry != null)
            { upgradeUi.SelectBuilding(laundry); step = 13; } // tap Laundromat
            else if (step == 13 && t >= 25f) { ClickButton("TombolLetnanBangunan"); step = 14; }
            else if (step == 14 && t >= 26.5f) { ClickButton("LetnanAksi_ernesto"); step = 15; }
            else if (step == 15 && t >= 28f) { ClickButton("TombolTutupLetnan"); step = 16; }
            else if (step == 16 && t >= 28.8f && farm != null)
            { upgradeUi.SelectBuilding(farm); step = 17; } // tap Farm
            else if (step == 17 && t >= 30f) { ClickButton("TombolLetnanBangunan"); step = 18; }
            else if (step == 18 && t >= 31.5f) { ClickButton("LetnanAksi_marco"); step = 19; }
            else if (step == 19 && t >= 33f)
            { ClickButton("TombolTutupLetnan"); ClickButton("TombolTutupUpgrade"); step = 20; }
            else if (step == 20 && t >= 34f)
            { system.Tick(60f); step = 21; } // gaji 1 menit dipercepat
            else if (step == 21 && t >= 36f)
            { rig.Economy.AddHeat(100f); step = 22; } // raid 1
            else if (step == 22 && t >= 38.5f)
            { rig.Economy.AddHeat(100f); step = 23; } // raid 2
            else if (step == 23 && t >= 41f)
            { rig.Economy.AddHeat(100f); step = 24; } // raid 3 -> suksesi
            else if (step == 24 && t >= 47f)
            { ClickButton("Suksesi_lucia"); step = 25; } // promosikan Lucia
            else if (step == 25 && t >= 48.5f) { ClickButton("TombolLetnan"); step = 26; }
            else if (step == 26 && t >= 51.5f) { ClickButton("TombolTutupLetnan"); step = 27; }

            if (system.IsSuccessionOpen) successionSeen = true;

            rig.Label.text =
                t < 6f ? "TAHAP 12 — sistem letnan & suksesi Capo" :
                t < 10f ? "Modal letnan: 8 orang, potret, pangkat, gaji, trait (scroll)" :
                t < 14.5f ? "Rekrut Marco (Enforcer), Lucia (Chemist), Ernesto (Accountant)" :
                t < 23f ? "Tap Lab -> tugaskan Lucia, lepas, tugaskan lagi" :
                t < 28f ? "Tap Laundromat -> tugaskan Ernesto (rate cuci naik)" :
                t < 33f ? "Tap Farm -> tugaskan Marco (Enforcer penjaga raid)" :
                t < 36f ? "Gaji 1 menit dibayar untuk 3 letnan" :
                t < 41f ? "Heat 100! Raid federal 1x, 2x... Farm dijaga Marco" :
                t < 47f ? "Heat 100 tiga kali — SUKSESI CAPO (game pause)" :
                t < 48.5f ? "Lucia dipromosikan jadi Capo baru, game lanjut" :
                t < 51.5f ? "Roster: Lucia = CAPO, trait-nya se-kerajaan" :
                            "Kerajaan jalan lagi di bawah Capo Lucia";
            rig.Stats.text =
                "Clean $" + rig.Economy.CleanCash.ToString("N0") +
                "  Heat " + Mathf.RoundToInt(rig.Economy.GlobalHeat) +
                "  Letnan " + system.HiredCount + "/8" +
                "  Raid " + system.RaidStrikes + "/3" +
                (lab != null ? "  Lab " + lab.EffectiveInterval.ToString("F2") +
                               "dtk +" + lab.EffectiveGoodsPerCycle + "/siklus" : "") +
                (laundry != null ? "  Cuci " +
                    Mathf.RoundToInt(laundry.EffectiveRate * 100f) + "% $" +
                    laundry.EffectiveAmount : "");

            if (!paused)
            {
                PreviewKit.TickWorld(rig, dt);
                system.Tick(dt);
                if (fleet != null && t >= 6f) fleet.Tick(dt);
            }
            if (upgradeUi.IsOpen) upgradeUi.Refresh();
            if (lieutenantUi.IsOpen) lieutenantUi.Refresh();
            // Label fase sembunyi saat modal/suksesi terbuka agar
            // tidak menimpa isi modal (modalnya sudah menjelaskan).
            bool overlayOpen = lieutenantUi.IsOpen || system.IsSuccessionOpen;
            rig.Label.enabled = !overlayOpen;
            rig.Stats.enabled = !overlayOpen;
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);
        Debug.Log("RECORD_TAHAP12_OK frames=" + frames +
                  " hired=" + system.HiredCount +
                  " capo=" + system.CapoName +
                  " successionSeen=" + successionSeen +
                  " successionOpen=" + system.IsSuccessionOpen +
                  " raidStrikes=" + system.RaidStrikes +
                  " salariesPaid=" + system.TotalSalariesPaid +
                  " labInterval=" + labIntervalBefore.ToString("F2") + "->" +
                  (lab != null ? lab.EffectiveInterval.ToString("F2") : "?") +
                  " labGoods=" + labGoodsBefore + "->" +
                  (lab != null ? lab.EffectiveGoodsPerCycle : 0) +
                  " launderRate=" + launderRateBefore.ToString("F2") + "->" +
                  (laundry != null ? laundry.EffectiveRate.ToString("F2") : "?") +
                  " launderAmount=" + launderAmountBefore + "->" +
                  (laundry != null ? laundry.EffectiveAmount : 0) +
                  " farmProtected=" +
                  (farm != null && system.IsRaidProtected(farm)) +
                  " farmRaidDisabled=" + (farm != null && farm.IsRaidDisabled) +
                  " clean=" + rig.Economy.CleanCash +
                  " heat=" + rig.Economy.GlobalHeat.ToString("F0") +
                  " trip=" + (fleet != null ? fleet.TotalTrips : 0));
    }

    static void ClickButton(string name)
    {
        var go = GameObject.Find(name);
        if (go != null) go.GetComponent<Button>().onClick.Invoke();
        else Debug.LogWarning("TAHAP12 tombol tidak ketemu: " + name);
    }
}
