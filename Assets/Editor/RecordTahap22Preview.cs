using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 22, 1280x720 30fps, ±26 detik:
/// 2 Farm + Lab + 3 bisnis legal (Avocado Orchard, Gas Station,
/// Textile Factory) -> popup inspector tap Farm timur: Prioritas
/// TINGGI, Farm barat RENDAH -> truk di tengah memilih Farm
/// TINGGI lebih dulu -> inspector Lab: PAUSE (produksi berhenti,
/// papan PAUSE, Heat mendingin) -> bisnis legal membayar CleanCash
/// stabil Heat 0 + meredam Heat tetangga -> Lab diaktifkan lagi,
/// Gas Station di-Pause (pendapatannya berhenti) -> save JSON +
/// load: prioritas/Pause/total legal pulih -> semua aktif lagi.
/// Khusus rekaman (diungkap di ringkasan): modal+Heat demo, stok
/// Farm dipaksa sama, truk lain diparkir, save asli pengguna
/// dibackup dan dipulihkan.
/// Batchmode: -executeMethod RecordTahap22Preview.Run
/// </summary>
public static class RecordTahap22Preview
{
    const float Duration = 26f;
    static readonly Vector3 Focus = new Vector3(-100f, 0f, -1f);

    static bool PlaceByName(PreviewKit.Rig rig, string kind, Vector3 pos)
    {
        foreach (var option in rig.Placement.buildingOptions)
        {
            var bb = option.GetComponent<BuildingBase>();
            if (bb == null || bb.buildingName != kind) continue;
            rig.Placement.StartPlacement(option);
            rig.Placement.MovePreviewTo(pos);
            rig.Placement.ConfirmPlacement();
            return true;
        }
        return false;
    }

    static BuildingBase FindAt(PreviewKit.Rig rig, string kind, float x)
    {
        BuildingBase best = null;
        foreach (BuildingBase b in rig.Economy.Buildings)
            if (b != null && b.buildingName == kind &&
                (best == null ||
                 Mathf.Abs(b.transform.position.x - x) <
                 Mathf.Abs(best.transform.position.x - x)))
                best = b;
        return best;
    }

    public static void Run()
    {
        RoadNetwork.Clear();
        string savePath = SaveLoadManager.SavePath;
        string saveBackup = File.Exists(savePath)
            ? File.ReadAllText(savePath) : null;

        var rig = PreviewKit.Open("tahap22");
        var research = Object.FindFirstObjectByType<ResearchTreeManager>();
        research.Init();
        var lieutenants = Object.FindFirstObjectByType<LieutenantSystem>();
        lieutenants.Init();
        var territory = Object.FindFirstObjectByType<TerritoryManager>();
        territory.Init();
        var rival = Object.FindFirstObjectByType<RivalCartelManager>();
        rival.Init();
        rival.AutoAttacksEnabled = false;
        var canvas = Object.FindFirstObjectByType<Canvas>();
        Object.FindFirstObjectByType<ResearchTreeUI>().Init(canvas);
        var lieutenantUi = Object.FindFirstObjectByType<LieutenantUI>();
        lieutenantUi.Init(canvas);
        lieutenantUi.CloseModal();
        Object.FindFirstObjectByType<RivalThreatUI>().Init(canvas);
        var inspector = Object.FindFirstObjectByType<BuildingUpgradeUI>();
        inspector.Init(canvas);
        inspector.Close();
        var roads = Object.FindFirstObjectByType<RoadPlacementSystem>();
        roads.Init();
        var fleet = Object.FindFirstObjectByType<CourierFleet>();
        fleet.EnsureSpawned();
        var audio = Object.FindFirstObjectByType<GameAudioManager>();
        if (audio != null) audio.Init();
        var saveManager = Object.FindFirstObjectByType<SaveLoadManager>();
        saveManager.Init();
        var saveUi = Object.FindFirstObjectByType<SaveLoadUI>();
        if (saveUi != null) saveUi.Init(canvas);
        var minimap = Object.FindFirstObjectByType<MinimapUI>();
        minimap.Init(canvas);
        var culling = Object.FindFirstObjectByType<PropCullingManager>();
        if (culling != null) culling.Init();
        var story = Object.FindFirstObjectByType<StoryCampaignManager>();
        story.Init();
        var storyUi = Object.FindFirstObjectByType<StoryDialogueUI>();
        storyUi.Init(canvas);
        storyUi.HideDialogue(); // fokus rekaman: inspector + bisnis legal
        if (storyUi.TrackerRoot != null)
            storyUi.TrackerRoot.SetActive(false); // khusus rekaman
        var concealment = Object.FindFirstObjectByType<ConcealmentSystem>();
        concealment.Init();
        var concealmentUi = Object.FindFirstObjectByType<ConcealmentUI>();
        concealmentUi.Init(canvas);
        concealmentUi.ClosePanel();
        var convoy = Object.FindFirstObjectByType<CashConvoySystem>();
        convoy.Init();
        var response = Object.FindFirstObjectByType<TerrorResponseSystem>();
        response.Init();
        var contracts = Object.FindFirstObjectByType<DynamicContractManager>();
        contracts.Init();
        contracts.ResetContracts();
        var terrorUi = Object.FindFirstObjectByType<TerrorContractUI>();
        terrorUi.Init(canvas);
        terrorUi.ClosePanel();
        terrorUi.CloseBanner();
        var checkpoints =
            Object.FindFirstObjectByType<PoliceCheckpointSystem>();
        checkpoints.Init();
        checkpoints.ResetCheckpoints();
        var checkpointUi = Object.FindFirstObjectByType<CheckpointUI>();
        checkpointUi.Init(canvas);
        checkpointUi.ClosePanel();
        checkpointUi.CloseBanner();

        // Modal + Heat demo perekaman (diungkap di ringkasan).
        rig.Economy.RestoreState(30000, 0, 40f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.4f;
        rig.Iso.SetDesired(Focus, 0f, 60f);
        rig.Iso.SnapToDesired();
        rig.Label.rectTransform.anchoredPosition = new Vector2(330f, 398f);
        rig.Label.rectTransform.sizeDelta = new Vector2(800f, 40f);
        rig.Label.fontSize = 28;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(300f, 364f);
        rig.Stats.rectTransform.sizeDelta = new Vector2(900f, 34f);
        rig.Stats.fontSize = 18;

        BuildingBase FarmWest() => FindAt(rig, "Farm", -116f);
        BuildingBase FarmEast() => FindAt(rig, "Farm", -100f);
        ProductionBuilding Lab() =>
            FindAt(rig, "Lab", -84f) as ProductionBuilding;
        FrontBusinessBuilding Front(string kind) =>
            FindAt(rig, kind, -100f) as FrontBusinessBuilding;
        int FrontTotal()
        {
            int total = 0;
            foreach (BuildingBase b in rig.Economy.Buildings)
                if (b is FrontBusinessBuilding f) total += f.TotalEarned;
            return total;
        }

        int step = 0;
        float jobSourceX = 999f;
        string jobDestName = "";
        int cleanBeforeIncome = -1, cleanAfterIncome = -1;
        int frontAfterIncome = -1;
        float heatAtLabPause = -1f, heatAfterLabPause = -1f;
        int labInputAtPause = -1, labInputAfterPause = -1;
        int labGoodsAtPause = -1, labGoodsAfterPause = -1;
        int gasTotalAtPause = -1, gasTotalAfterPause = -1;
        int frontTotalAtGasPause = -1, frontTotalAfterGasPause = -1;
        bool savedOk = false, loadedOk = false;
        int saveFarmEastPriority = -1, saveFarmWestPriority = -1;
        bool saveGasPaused = false;
        int saveGasTotal = -1;
        int loadFarmEastPriority = -1, loadFarmWestPriority = -1;
        bool loadGasPaused = false;
        int loadGasTotal = -1;
        int pausedFinal = -1;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            // Truk selain truk demo diparkir jauh (khusus rekaman).
            for (int c = 1; c < fleet.Couriers.Count; c++)
            {
                fleet.Couriers[c].ResetJob();
                fleet.Couriers[c].transform.position =
                    new Vector3(-132f, 0f, 30f + c * 4f);
            }
            foreach (var van in fleet.Vans)
            {
                van.ResetJob();
                van.transform.position = new Vector3(-132f, 0f, -30f);
            }

            switch (step)
            {
                case 0 when t >= 0.6f: // bangun semua + jalan
                    PlaceByName(rig, "Farm", new Vector3(-116f, 0f, -15f));
                    PlaceByName(rig, "Farm", new Vector3(-100f, 0f, -15f));
                    PlaceByName(rig, "Lab", new Vector3(-84f, 0f, -15f));
                    PlaceByName(rig, "Avocado Orchard",
                                new Vector3(-116f, 0f, 13f));
                    PlaceByName(rig, "Gas Station",
                                new Vector3(-100f, 0f, 13f));
                    PlaceByName(rig, "Textile Factory",
                                new Vector3(-84f, 0f, 13f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.BeginStroke();
                    roads.DragTo(new Vector3(-128f, 0f, 0f));
                    roads.DragTo(new Vector3(-72f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                    // Stok kedua Farm disamakan (khusus rekaman) agar
                    // pilihan truk murni ditentukan prioritas.
                    (FarmWest() as ProductionBuilding)
                        .RestoreStock(10, 0, 0);
                    (FarmEast() as ProductionBuilding)
                        .RestoreStock(10, 0, 0);
                    var truck0 = fleet.Couriers[0];
                    truck0.ResetJob();
                    truck0.transform.position = new Vector3(-108f, 0f, 0f);
                    inspector.SelectBuilding(FarmEast());
                    step = 1; break;
                case 1 when t >= 2.6f: // atur prioritas via inspector
                    inspector.PressPriority(2); // Farm timur TINGGI
                    inspector.SelectBuilding(FarmWest());
                    inspector.PressPriority(0); // Farm barat RENDAH
                    inspector.SelectBuilding(FarmEast());
                    step = 2; break;
                case 2 when t >= 4.4f: // truk memilih Farm TINGGI
                    inspector.Close();
                    var truck = fleet.Couriers[0];
                    truck.ResetJob();
                    truck.transform.position = new Vector3(-108f, 0f, 0f);
                    cleanBeforeIncome = rig.Economy.CleanCash;
                    step = 3; break;
                case 3 when t >= 5.6f:
                    var active = fleet.Couriers[0];
                    if (active.JobSource != null)
                        jobSourceX = active.JobSource.transform.position.x;
                    jobDestName = active.JobDest != null
                        ? active.JobDest.buildingName : "";
                    step = 4; break;
                case 4 when t >= 7.6f: // Pause Lab via inspector
                    inspector.SelectBuilding(Lab());
                    inspector.PressPauseToggle();
                    heatAtLabPause = rig.Economy.GlobalHeat;
                    labInputAtPause = Lab().StoredInput;
                    labGoodsAtPause = Lab().StoredGoods;
                    step = 5; break;
                case 5 when t >= 11.4f: // bukti Pause + redaman Heat
                    heatAfterLabPause = rig.Economy.GlobalHeat;
                    labInputAfterPause = Lab().StoredInput;
                    labGoodsAfterPause = Lab().StoredGoods;
                    inspector.Close();
                    step = 6; break;
                case 6 when t >= 13.4f: // 2 siklus pendapatan legal
                    cleanAfterIncome = rig.Economy.CleanCash;
                    frontAfterIncome = FrontTotal();
                    inspector.SelectBuilding(Front("Gas Station"));
                    step = 7; break;
                case 7 when t >= 16.4f: // Lab aktif lagi, Gas Pause
                    inspector.SelectBuilding(Lab());
                    inspector.PressPauseToggle();
                    inspector.SelectBuilding(Front("Gas Station"));
                    inspector.PressPauseToggle();
                    gasTotalAtPause = Front("Gas Station").TotalEarned;
                    frontTotalAtGasPause = FrontTotal();
                    step = 8; break;
                case 8 when t >= 20.2f: // pendapatan Gas berhenti
                    gasTotalAfterPause = Front("Gas Station").TotalEarned;
                    frontTotalAfterGasPause = FrontTotal();
                    inspector.Close();
                    savedOk = saveManager.SaveGame("preview tahap22");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                        foreach (var bd in peek.buildings)
                        {
                            if (bd.kind == "Farm" && bd.x > -108f)
                                saveFarmEastPriority = bd.priority;
                            if (bd.kind == "Farm" && bd.x < -108f)
                                saveFarmWestPriority = bd.priority;
                            if (bd.kind == "Gas Station")
                            {
                                saveGasPaused = bd.paused;
                                saveGasTotal = bd.frontTotalEarned;
                            }
                        }
                    loadedOk = saveManager.LoadGame();
                    loadFarmEastPriority = (int)FarmEast().Priority;
                    loadFarmWestPriority = (int)FarmWest().Priority;
                    loadGasPaused = Front("Gas Station").IsPaused;
                    loadGasTotal = Front("Gas Station").TotalEarned;
                    inspector.SelectBuilding(FarmEast());
                    step = 9; break;
                case 9 when t >= 23.6f: // semua aktif lagi
                    inspector.SelectBuilding(Front("Gas Station"));
                    inspector.PressPauseToggle();
                    inspector.Close();
                    pausedFinal = 0;
                    foreach (BuildingBase b in rig.Economy.Buildings)
                        if (b != null && b.IsPaused) pausedFinal++;
                    step = 10; break;
            }

            rig.Iso.SetDesired(Focus, 0f, 60f);
            rig.Label.text =
                step <= 1 ? "TAHAP 22 — Inspector, prioritas & bisnis legal" :
                step == 2 ? "Farm timur TINGGI, Farm barat RENDAH" :
                step <= 4 ? "Truk memilih Farm prioritas TINGGI dulu" :
                step == 5 ? "Lab di-PAUSE: operasi berhenti, Heat mendingin" :
                step == 6 ? "Papan PAUSE di Lab, Heat terus turun" :
                step == 7 ? "3 bisnis legal: CleanCash stabil, Heat 0" :
                step == 8 ? "Lab aktif lagi, Gas Station di-PAUSE" :
                step == 9 ? "Save + load: prioritas & Pause pulih" :
                             "Semua aktif: bisnis legal terus membayar";
            rig.Stats.text =
                "Clean $" + rig.Economy.CleanCash.ToString("N0") +
                "  Heat " + rig.Economy.GlobalHeat.ToString("F1") +
                "  Legal total $" + FrontTotal().ToString("N0") +
                "  Truk: " + fleet.Couriers[0].StatusText;

            PreviewKit.TickWorld(rig, dt);
            contracts.Tick(dt);
            response.Tick(dt);
            checkpoints.Tick(dt);
            terrorUi.Tick(dt);
            checkpointUi.Tick(dt);
            fleet.Tick(dt);
            rival.Tick(dt);
            story.Tick(dt);
            storyUi.Tick(dt);
            concealmentUi.Tick(dt);
            minimap.Tick(dt);
            rig.Iso.StepSmoothing(dt);
            if (culling != null && i % 15 == 0) culling.Refresh();
            if (audio != null) audio.Tick(dt);
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);

        if (saveBackup != null) File.WriteAllText(savePath, saveBackup);
        else if (File.Exists(savePath)) File.Delete(savePath);

        bool ok = step == 10 && savedOk && loadedOk &&
                  Mathf.Abs(jobSourceX - (-100f)) < 0.1f &&
                  jobDestName == "Lab" &&
                  cleanAfterIncome - cleanBeforeIncome == 450 &&
                  frontAfterIncome == 450 &&
                  heatAtLabPause - heatAfterLabPause >= 2f &&
                  labInputAtPause == labInputAfterPause &&
                  labGoodsAtPause == labGoodsAfterPause &&
                  gasTotalAtPause == 140 &&
                  gasTotalAfterPause == gasTotalAtPause &&
                  frontTotalAfterGasPause - frontTotalAtGasPause == 155 &&
                  saveFarmEastPriority == 2 &&
                  saveFarmWestPriority == 0 &&
                  saveGasPaused && saveGasTotal == 140 &&
                  loadFarmEastPriority == 2 &&
                  loadFarmWestPriority == 0 &&
                  loadGasPaused && loadGasTotal == 140 &&
                  pausedFinal == 0;
        Debug.Log("RECORD_TAHAP22_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " sumberTrukX=" + jobSourceX +
                  " tujuanTruk=" + jobDestName +
                  " cleanLegal2Siklus=" +
                  (cleanAfterIncome - cleanBeforeIncome) +
                  " frontTotal=" + frontAfterIncome +
                  " heatPause=" + heatAtLabPause.ToString("F1") + "->" +
                  heatAfterLabPause.ToString("F1") +
                  " labInputPause=" + labInputAtPause + "->" +
                  labInputAfterPause +
                  " labGoodsPause=" + labGoodsAtPause + "->" +
                  labGoodsAfterPause +
                  " gasPauseTotal=" + gasTotalAtPause + "->" +
                  gasTotalAfterPause +
                  " frontSaatGasPause=+" +
                  (frontTotalAfterGasPause - frontTotalAtGasPause) +
                  " savePrio=" + saveFarmEastPriority + "/" +
                  saveFarmWestPriority + " saveGasPause=" + saveGasPaused +
                  " saveGasTotal=" + saveGasTotal +
                  " loadPrio=" + loadFarmEastPriority + "/" +
                  loadFarmWestPriority + " loadGasPause=" + loadGasPaused +
                  " loadGasTotal=" + loadGasTotal +
                  " pauseAkhir=" + pausedFinal +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
