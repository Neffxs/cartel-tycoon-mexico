using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 13, 1280x720 30fps, 52 detik:
/// pasang 5 bangunan -> Heat dinaikkan -> klik SUAP (Heat -35, cooldown)
/// -> tap Lab rekrut 2 penjaga -> SUV rival menyerang Lab, penjaga
/// baku tembak otomatis (muzzle flash + tracer) sampai SUV hancur ->
/// SUV kedua menyerang Farm tanpa penjaga, integritas turun -> bayar
/// TEBUSAN, SUV pergi -> cooldown suap dipercepat -> suap kedua.
/// Serangan dipicu manual di perekam; di game serangan datang otomatis
/// saat DirtyCash/wilayah memenuhi syarat (dicatat di log bukti).
/// Batchmode: -executeMethod RecordTahap13Preview.Run
/// </summary>
public static class RecordTahap13Preview
{
    const float Duration = 52f;
    static readonly Vector3[] Layout =
    {
        new Vector3(-118f, 0f, 14f), new Vector3(-102f, 0f, 16f),
        new Vector3(-84f, 0f, 15f),  new Vector3(-116f, 0f, -10f),
        new Vector3(-92f, 0f, -12f),
    };
    // SUV datang dari lapangan depan (selatan) agar selalu terlihat.
    static readonly Vector3 SpawnPoint = new Vector3(-98f, 0f, -28f);

    public static void Run()
    {
        RoadNetwork.Clear();
        var rig = PreviewKit.Open("tahap13");
        var research = Object.FindFirstObjectByType<ResearchTreeManager>();
        if (research != null) research.Init();
        var lieutenants = Object.FindFirstObjectByType<LieutenantSystem>();
        if (lieutenants != null) lieutenants.Init();
        var territory = Object.FindFirstObjectByType<TerritoryManager>();
        if (territory != null) territory.Init();
        var manager = Object.FindFirstObjectByType<RivalCartelManager>();
        manager.Init();
        manager.AutoAttacksEnabled = false; // pemicu manual, lihat ringkasan
        var canvas = Object.FindFirstObjectByType<Canvas>();
        var researchUi = Object.FindFirstObjectByType<ResearchTreeUI>();
        if (researchUi != null) researchUi.Init(canvas);
        var lieutenantUi = Object.FindFirstObjectByType<LieutenantUI>();
        if (lieutenantUi != null) lieutenantUi.Init(canvas);
        var threatUi = Object.FindFirstObjectByType<RivalThreatUI>();
        threatUi.Init(canvas);
        var upgradeUi = Object.FindFirstObjectByType<BuildingUpgradeUI>();
        upgradeUi.Init(canvas);
        var roads = Object.FindFirstObjectByType<RoadPlacementSystem>();
        roads.Init();
        var fleet = Object.FindFirstObjectByType<CourierFleet>();
        if (fleet != null) fleet.EnsureSpawned();
        var culling = Object.FindFirstObjectByType<PropCullingManager>();

        // Modal demo perekaman: kerajaan kaya DirtyCash (pemicu rival).
        rig.Economy.AddCleanCash(20000);
        rig.Economy.AddDirtyCash(6000);

        float[] kt = { 0f, 16f, 27f, 38f, 52f };
        Vector3[] targets =
        {
            new Vector3(-100f, 0f, 2f), new Vector3(-100f, 0f, 2f),
            new Vector3(-98f, 0f, 0f),  new Vector3(-100f, 0f, 2f),
            new Vector3(-100f, 0f, 0f),
        };
        float[] yaws = { 45f, 45f, 45f, 45f, 45f };
        float[] zooms = { 54f, 54f, 50f, 54f, 56f };
        rig.Iso.smoothing = 5f;
        rig.Iso.SetDesired(targets[0], yaws[0], zooms[0]);
        rig.Iso.SnapToDesired();

        int placed = 0;
        float nextPlace = 0.8f;
        int step = 0;
        ProductionBuilding farm = null, lab = null;
        float heatBeforeBribe = 0f, heatAfterBribe = 0f;
        int bribeCostPaid = 0, cleanBeforeBribe = 0;
        float labIntegrityMin = 100f, farmIntegrityMin = 100f;
        bool bannerSeen = false, suvDestroyed = false;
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
                        if (b is ProductionBuilding p2 &&
                            p2.inputKind != GoodsKind.None) lab = p2;
                    }
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.DragTo(new Vector3(-114f, 0f, 0f));
                    roads.DragTo(new Vector3(-88f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                }
            }

            if (step == 0 && t >= 6f)
            { rig.Economy.AddHeat(72f); step = 1; } // heat melonjak
            else if (step == 1 && t >= 8.5f)
            {
                heatBeforeBribe = rig.Economy.GlobalHeat;
                cleanBeforeBribe = rig.Economy.CleanCash;
                bribeCostPaid = manager.BribeCost;
                ClickButton("TombolSuap");
                heatAfterBribe = rig.Economy.GlobalHeat;
                step = 2;
            }
            else if (step == 2 && t >= 11f && lab != null)
            { upgradeUi.SelectBuilding(lab); step = 3; } // tap Lab
            else if (step == 3 && t >= 12.5f) { ClickButton("TombolPenjaga"); step = 4; }
            else if (step == 4 && t >= 14f) { ClickButton("TombolPenjaga"); step = 5; }
            else if (step == 5 && t >= 15.5f) { ClickButton("TombolTutupUpgrade"); step = 6; }
            else if (step == 6 && t >= 17f && lab != null)
            {
                manager.TriggerAttack(lab,
                    SpawnPoint - lab.transform.position);
                step = 7;
            }
            else if (step == 7 && t >= 28f && farm != null &&
                     !manager.AttackActive)
            {
                manager.TriggerAttack(farm,
                    SpawnPoint - farm.transform.position);
                step = 8;
            }
            else if (step == 8 && t >= 36f)
            { ClickButton("TombolTebusan"); step = 9; }
            else if (step == 9 && t >= 41f)
            {
                // Heat naik lagi; cooldown + gaji penjaga dipercepat
                // agar muat satu video (seperti gaji letnan Tahap 12).
                float want = 82f - rig.Economy.GlobalHeat;
                if (want > 0f) rig.Economy.AddHeat(want);
                manager.Tick(65f);
                step = 10;
            }
            else if (step == 10 && t >= 43.5f)
            { ClickButton("TombolSuap"); step = 11; } // suap kedua

            if (threatUi.BannerVisible) bannerSeen = true;
            if (manager.AttacksRepelled > 0) suvDestroyed = true;
            if (lab != null)
                labIntegrityMin = Mathf.Min(labIntegrityMin,
                                            manager.IntegrityOf(lab));
            if (farm != null)
                farmIntegrityMin = Mathf.Min(farmIntegrityMin,
                                             manager.IntegrityOf(farm));

            rig.Label.text =
                t < 6f ? "TAHAP 13 — suap pejabat, geng rival & baku tembak" :
                t < 8.5f ? "Heat melonjak 72 — raid polisi mengancam!" :
                t < 11f ? "Klik SUAP: bayar CleanCash, Heat turun 35, cooldown 60 dtk" :
                t < 15.5f ? "Tap Lab -> rekrut 2 penjaga keamanan ($400/orang)" :
                t < 17f ? "Penjaga siaga di Lab. DirtyCash besar menarik rival..." :
                t < 28f ? "SUV RIVAL menyerang Lab — penjaga baku tembak otomatis!" :
                t < 36f ? "SUV kedua menyerang Farm TANPA penjaga — integritas turun!" :
                t < 41f ? "Bayar TEBUSAN — SUV rival pergi" :
                t < 43.5f ? "Cooldown suap + gaji penjaga (dipercepat utk preview)" :
                t < 47f ? "Suap kedua: Heat turun lagi 35" :
                          "Kerajaan aman: penjaga siaga, pejabat jinak";
            rig.Stats.text =
                "Clean $" + rig.Economy.CleanCash.ToString("N0") +
                "  Dirty $" + rig.Economy.DirtyCash.ToString("N0") +
                "  Heat " + Mathf.RoundToInt(rig.Economy.GlobalHeat) +
                "  Suap x" + manager.TotalBribes +
                " (cd " + Mathf.CeilToInt(manager.BribeCooldownRemaining) + "d)" +
                "  Penjaga " + manager.TotalGuards +
                (manager.AttackActive
                    ? "  SUV HP " + Mathf.CeilToInt(manager.ActiveSuvHp) : "") +
                (lab != null ? "  Lab " +
                    Mathf.CeilToInt(manager.IntegrityOf(lab)) + "%" : "") +
                (farm != null ? "  Farm " +
                    Mathf.CeilToInt(manager.IntegrityOf(farm)) + "%" : "");

            PreviewKit.TickWorld(rig, dt);
            manager.Tick(dt);
            if (lieutenants != null) lieutenants.Tick(dt);
            if (fleet != null && t >= 6f) fleet.Tick(dt);
            if (upgradeUi.IsOpen) upgradeUi.Refresh();
            threatUi.Refresh();
            // Label fase sembunyi saat panel bangunan terbuka.
            rig.Label.enabled = !upgradeUi.IsOpen;
            rig.Stats.enabled = !upgradeUi.IsOpen;
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);
        Debug.Log("RECORD_TAHAP13_OK frames=" + frames +
                  " bribeCost=" + bribeCostPaid +
                  " heatBribe=" + heatBeforeBribe.ToString("F0") + "->" +
                  heatAfterBribe.ToString("F0") +
                  " cleanBribe=" + cleanBeforeBribe +
                  " bribes=" + manager.TotalBribes +
                  " guards=" + manager.TotalGuards +
                  " guardSalaries=" + manager.TotalGuardSalariesPaid +
                  " attacks=" + manager.AttacksLaunched +
                  " repelled=" + manager.AttacksRepelled +
                  " ransoms=" + manager.RansomsPaid +
                  " shots=" + manager.ShotsFired +
                  " bannerSeen=" + bannerSeen +
                  " suvDestroyed=" + suvDestroyed +
                  " labIntegrityMin=" + labIntegrityMin.ToString("F0") +
                  " farmIntegrityMin=" + farmIntegrityMin.ToString("F0") +
                  " threatMet=" + manager.ThreatConditionsMet +
                  " threatChance=" + manager.ThreatChance.ToString("F2") +
                  " clean=" + rig.Economy.CleanCash +
                  " heat=" + rig.Economy.GlobalHeat.ToString("F0") +
                  " trip=" + (fleet != null ? fleet.TotalTrips : 0));
    }

    static void ClickButton(string name)
    {
        var go = GameObject.Find(name);
        if (go != null) go.GetComponent<Button>().onClick.Invoke();
        else Debug.LogWarning("TAHAP13 tombol tidak ketemu: " + name);
    }
}
