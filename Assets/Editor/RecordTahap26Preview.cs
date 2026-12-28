using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 26, 1280x720 30fps, ±26 detik:
/// Farm + Lab + Laundromat + jalan aspal utuh 100% (popup
/// inspector menunjukkan KONDISI STRUKTUR) -> aus operasi nyata
/// terlihat turun -> baku tembak rival beruntun merusak Lab ke
/// +-35% (retak tanah, puing, papan RUSAK!, asap naik, efisiensi
/// turun di bawah 50% kondisi) dan Farm ke +-45%, jalan sekitar
/// ikut rusak (retak + lubang, kurir melambat) + lalu lintas
/// berat dipercepat mengauskan segmen jalan timur -> tombol
/// REPAIR popup memulihkan Lab 100% memakai CleanCash (papan
/// DIPERBAIKI) -> PERBAIKI JALAN memulihkan tile sekitar Lab ->
/// save JSON + load: kondisi Farm yang masih rusak, jalan timur
/// yang masih aus, dan statistik perawatan pulih persis ->
/// REPAIR Farm + PERBAIKI JALAN dari Laundromat: semua 100%.
/// Khusus rekaman (diungkap di ringkasan): modal demo, kerusakan
/// baku tembak diterapkan sekaligus setara belasan tembakan
/// rival (4%/tembakan), aus lalu lintas segmen timur dipercepat,
/// truk/van diparkir, save asli pengguna dibackup dan dipulihkan.
/// Batchmode: -executeMethod RecordTahap26Preview.Run
/// </summary>
public static class RecordTahap26Preview
{
    const float Duration = 26f;
    static readonly Vector3 Valle = new Vector3(-108f, 0f, -8f);

    static bool PlaceByName(PreviewKit.Rig rig, string kind, Vector3 pos)
    {
        foreach (var option in rig.Placement.buildingOptions)
        {
            var bb = option.GetComponent<BuildingBase>();
            if (bb == null || bb.buildingName != kind) continue;
            rig.Placement.StartPlacement(option);
            rig.Placement.MovePreviewTo(pos);
            bool valid = rig.Placement.PreviewIsValid;
            rig.Placement.ConfirmPlacement();
            return valid;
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

        var rig = PreviewKit.Open("tahap26");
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
        storyUi.HideDialogue(); // fokus rekaman: perawatan & perbaikan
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
        var ledger = Object.FindFirstObjectByType<DailyLedgerManager>();
        ledger.Init();
        ledger.ResetLedger();
        var ambience = Object.FindFirstObjectByType<WorldAmbienceSystem>();
        ambience.Init();
        var ledgerUi = Object.FindFirstObjectByType<DailyLedgerUI>();
        ledgerUi.Init(canvas);
        ledgerUi.ClosePanel();
        var air = Object.FindFirstObjectByType<AirLogisticsSystem>();
        air.Init();
        air.ResetAirLogistics();
        var airUi = Object.FindFirstObjectByType<AirLogisticsUI>();
        airUi.Init(canvas);
        airUi.ClosePanel();
        var diplomacy = Object.FindFirstObjectByType<DiplomacyTurfWarSystem>();
        diplomacy.Init();
        diplomacy.ResetDiplomacy();
        var diplomacyUi = Object.FindFirstObjectByType<DiplomacyUI>();
        diplomacyUi.Init(canvas);
        diplomacyUi.ClosePanel();
        // Tahap 26: sistem perawatan & perbaikan.
        var maintenance = Object.FindFirstObjectByType<MaintenanceSystem>();
        maintenance.Init();
        maintenance.ResetMaintenance();

        // Modal demo perekaman (diungkap): 3 bangunan + jalan aspal
        // + semua biaya repair.
        rig.Economy.RestoreState(30000, 0, 10f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(Valle, 0f, 60f);
        rig.Iso.SnapToDesired();
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 600f);
        rig.Label.rectTransform.sizeDelta = new Vector2(860f, 38f);
        rig.Label.fontSize = 27;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(16f, 572f);
        rig.Stats.rectTransform.sizeDelta = new Vector2(860f, 28f);
        rig.Stats.fontSize = 17;

        int step = 0;
        int placed = 0;
        int roadTiles = 0;
        float labWearBeforeDamage = -1f;
        float labAfterDamage = -1f, farmAfterDamage = -1f;
        float labEfficiencyDamaged = -1f;
        int damagedRoadTiles = 0;
        float roadSpeedDamaged = -1f;
        float eastRoadCondition = -1f;
        int repairCostQuoted = -1, cleanBeforeRepair = -1;
        bool repairedLab = false;
        float labAfterRepair = -1f;
        bool repairedRoads = false;
        float roadNearLabAfterRepair = -1f;
        float farmBeforeSave = -1f, eastBeforeSave = -1f;
        bool savedOk = false, loadedOk = false;
        float saveFarmCondition = -1f, saveEastRoadCondition = -1f;
        int saveRepairs = -1, saveRoadTiles = -1, saveSpent = -1;
        float loadFarmCondition = -1f, loadLabCondition = -1f;
        float loadEastRoadCondition = -1f;
        int loadRepairs = -1;
        bool repairedFarm = false, repairedEastRoads = false;
        float finalFarm = -1f, finalEastRoad = -1f;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            // Truk/van diparkir jauh (khusus rekaman): fokus kerusakan.
            for (int c = 0; c < fleet.Couriers.Count; c++)
            {
                fleet.Couriers[c].ResetJob();
                fleet.Couriers[c].transform.position =
                    new Vector3(-150f, 0f, 34f + c * 4f);
            }
            foreach (var van in fleet.Vans)
            {
                van.ResetJob();
                van.transform.position = new Vector3(-150f, 0f, -34f);
            }

            var lab = FindAt(rig, "Lab", -112f);
            var farm = FindAt(rig, "Farm", -124f);
            var laundry = FindAt(rig, "Laundromat", -100f);

            switch (step)
            {
                case 0 when t >= 0.6f: // bangun + jalan + popup kondisi
                    if (PlaceByName(rig, "Farm",
                                    new Vector3(-124f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Lab",
                                    new Vector3(-112f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Laundromat",
                                    new Vector3(-100f, 0f, -15f))) placed++;
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.BeginStroke();
                    roads.DragTo(new Vector3(-132f, 0f, 0f));
                    roads.DragTo(new Vector3(-76f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                    roadTiles = RoadNetwork.TileCount;
                    lab = FindAt(rig, "Lab", -112f);
                    if (lab != null) inspector.SelectBuilding(lab);
                    step = 1; break;
                case 1 when t >= 3.4f: // aus operasi + baku tembak
                    labWearBeforeDamage = lab.StructuralCondition;
                    inspector.Close();
                    // Setara belasan tembakan rival (4%/tembakan)
                    // + jalan sekitar kena baku tembak.
                    lab.ApplyStructuralDamage(65f, "baku tembak rival");
                    farm.ApplyStructuralDamage(55f, "baku tembak rival");
                    RoadNetwork.DamageNear(lab.transform.position,
                                           20f, 70f);
                    labAfterDamage = lab.StructuralCondition;
                    farmAfterDamage = farm.StructuralCondition;
                    labEfficiencyDamaged = lab.EfficiencyMultiplier;
                    damagedRoadTiles = maintenance.DamagedRoadTileCount;
                    roadSpeedDamaged = RoadNetwork.SpeedMultiplierAt(
                        new Vector3(-112f, 0f, 0f));
                    step = 2; break;
                case 2 when t >= 6.4f: // lalu lintas berat segmen timur
                    // Aus lalu lintas dipercepat (diungkap): panggilan
                    // WearAt yang sama seperti kurir melintas, diulang
                    // setara ratusan lintasan truk di segmen timur.
                    for (int x = -88; x <= -80; x += 2)
                        for (int k = 0; k < 350; k++)
                            RoadNetwork.WearAt(new Vector3(x, 0f, 0f),
                                               0.2f);
                    eastRoadCondition = RoadNetwork.ConditionOf(
                        RoadNetwork.CellOf(new Vector3(-82f, 0f, 0f)));
                    inspector.SelectBuilding(lab);
                    inspector.Refresh();
                    step = 3; break;
                case 3 when t >= 9.4f: // REPAIR Lab dari popup
                    repairCostQuoted = lab.RepairCost;
                    cleanBeforeRepair = rig.Economy.CleanCash;
                    repairedLab = inspector.PressRepair();
                    labAfterRepair = lab.StructuralCondition;
                    step = 4; break;
                case 4 when t >= 12.0f: // PERBAIKI JALAN sekitar Lab
                    repairedRoads = inspector.PressRepairRoads();
                    roadNearLabAfterRepair = RoadNetwork.ConditionOf(
                        RoadNetwork.CellOf(new Vector3(-112f, 0f, 0f)));
                    inspector.Close(); // lihat Lab + jalan pulih
                    step = 5; break;
                case 5 when t >= 14.6f: // save + load kondisi
                    inspector.Close();
                    farmBeforeSave = farm.StructuralCondition;
                    eastBeforeSave = RoadNetwork.ConditionOf(
                        RoadNetwork.CellOf(new Vector3(-82f, 0f, 0f)));
                    savedOk = saveManager.SaveGame("preview tahap26");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                    {
                        foreach (var bd in peek.buildings)
                            if (bd.kind == "Farm")
                                saveFarmCondition = bd.structuralCondition;
                        foreach (var rd in peek.roads)
                            if (rd.cellX == -41 && rd.cellY == 0)
                                saveEastRoadCondition = rd.condition;
                        saveRepairs = peek.maintenanceBuildingRepairs;
                        saveRoadTiles =
                            peek.maintenanceRoadTilesRepaired;
                        saveSpent = peek.maintenanceRepairSpent;
                    }
                    loadedOk = saveManager.LoadGame();
                    var farmLoaded = FindAt(rig, "Farm", -124f);
                    var labLoaded = FindAt(rig, "Lab", -112f);
                    loadFarmCondition = farmLoaded != null
                        ? farmLoaded.StructuralCondition : -1f;
                    loadLabCondition = labLoaded != null
                        ? labLoaded.StructuralCondition : -1f;
                    loadEastRoadCondition = RoadNetwork.ConditionOf(
                        RoadNetwork.CellOf(new Vector3(-82f, 0f, 0f)));
                    loadRepairs = maintenance.TotalBuildingRepairs;
                    if (farmLoaded != null)
                        inspector.SelectBuilding(farmLoaded);
                    step = 6; break;
                case 6 when t >= 18.2f: // REPAIR Farm sesudah load
                    repairedFarm = inspector.PressRepair();
                    var farmNow = FindAt(rig, "Farm", -124f);
                    finalFarm = farmNow != null
                        ? farmNow.StructuralCondition : -1f;
                    var laundryNow = FindAt(rig, "Laundromat", -100f);
                    if (laundryNow != null)
                        inspector.SelectBuilding(laundryNow);
                    step = 7; break;
                case 7 when t >= 20.8f: // PERBAIKI JALAN timur
                    repairedEastRoads = inspector.PressRepairRoads();
                    finalEastRoad = RoadNetwork.ConditionOf(
                        RoadNetwork.CellOf(new Vector3(-82f, 0f, 0f)));
                    step = 8; break;
                case 8 when t >= 23.2f: // tutup popup, shot akhir
                    inspector.Close();
                    step = 9; break;
            }

            float camZoom = t < 23.2f ? 60f : 70f;
            rig.Iso.SetDesired(Valle, 0f, camZoom);

            var labNow = FindAt(rig, "Lab", -112f);
            var farmNow2 = FindAt(rig, "Farm", -124f);
            rig.Label.text =
                step <= 1 ? "TAHAP 26 — Kondisi struktur 100%, popup inspector" :
                step == 2 ? "Baku tembak! Lab & Farm rusak, asap + retak" :
                step == 3 ? "Efisiensi turun, jalan rusak memperlambat kurir" :
                step == 4 ? "REPAIR: Lab pulih 100% memakai CleanCash" :
                step == 5 ? "PERBAIKI JALAN: tile sekitar Lab pulih" :
                step == 6 ? "Save + load: kondisi rusak & statistik pulih" :
                step == 7 ? "REPAIR Farm sesudah load" :
                step == 8 ? "PERBAIKI JALAN segmen timur" :
                             "Semua diperbaiki: bangunan & jalan bagus lagi";
            rig.Stats.text =
                "Lab " + (labNow != null
                    ? labNow.StructuralCondition.ToString("F0") : "-") +
                "%  Farm " + (farmNow2 != null
                    ? farmNow2.StructuralCondition.ToString("F0") : "-") +
                "%  Jalan rusak " + maintenance.DamagedRoadTileCount +
                " tile  Repair " + maintenance.TotalBuildingRepairs +
                "x  Biaya $" +
                maintenance.TotalRepairSpent.ToString("N0") +
                "  Clean $" + rig.Economy.CleanCash.ToString("N0");

            PreviewKit.TickWorld(rig, dt);
            maintenance = Object.FindFirstObjectByType<MaintenanceSystem>();
            diplomacy.Tick(dt);
            diplomacyUi.Tick(dt);
            air.Tick(dt);
            airUi.Tick(dt);
            ledger.Tick(dt);
            ambience.Tick(dt);
            ledgerUi.Tick(dt);
            contracts.Tick(dt);
            response.Tick(dt);
            checkpoints.Tick(dt);
            terrorUi.Tick(dt);
            checkpointUi.Tick(dt);
            terrorUi.CloseBanner();
            checkpointUi.CloseBanner();
            fleet.Tick(dt);
            rival.Tick(dt);
            lieutenants.Tick(dt);
            story.Tick(dt);
            storyUi.Tick(dt);
            concealmentUi.Tick(dt);
            minimap.Tick(dt);
            if (inspector.IsOpen) inspector.Refresh();
            rig.Iso.StepSmoothing(dt);
            if (culling != null && i % 15 == 0) culling.Refresh();
            if (audio != null) audio.Tick(dt);
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);

        if (saveBackup != null) File.WriteAllText(savePath, saveBackup);
        else if (File.Exists(savePath)) File.Delete(savePath);

        bool ok = step == 9 && placed == 3 && roadTiles >= 25 &&
                  labWearBeforeDamage > 99f &&
                  labWearBeforeDamage < 100f &&
                  labAfterDamage > 30f && labAfterDamage < 40f &&
                  farmAfterDamage > 40f && farmAfterDamage < 50f &&
                  labEfficiencyDamaged > 0.7f &&
                  labEfficiencyDamaged < 0.9f &&
                  damagedRoadTiles >= 5 &&
                  roadSpeedDamaged > 0.9f && roadSpeedDamaged < 1.6f &&
                  eastRoadCondition < 50f &&
                  repairCostQuoted > 0 && repairedLab &&
                  labAfterRepair >= 99.9f &&
                  repairedRoads && roadNearLabAfterRepair >= 99.9f &&
                  savedOk && loadedOk &&
                  Mathf.Abs(saveFarmCondition - farmBeforeSave) < 1.5f &&
                  Mathf.Abs(saveEastRoadCondition - eastBeforeSave) < 1.5f &&
                  saveRepairs == 1 && saveRoadTiles >= 5 &&
                  saveSpent > 0 &&
                  Mathf.Abs(loadFarmCondition - farmBeforeSave) < 2f &&
                  loadLabCondition >= 99f &&
                  Mathf.Abs(loadEastRoadCondition - eastBeforeSave) < 2f &&
                  loadRepairs == 1 &&
                  repairedFarm && finalFarm >= 99.9f &&
                  repairedEastRoads && finalEastRoad >= 99.9f &&
                  maintenance.TotalBuildingRepairs == 2 &&
                  maintenance.DamagedBuildingCount == 0 &&
                  maintenance.DamagedRoadTileCount == 0;
        Debug.Log("RECORD_TAHAP26_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " tileJalan=" + roadTiles +
                  " ausLabSebelumRusak=" +
                  labWearBeforeDamage.ToString("F2") +
                  " labSesudahBakuTembak=" +
                  labAfterDamage.ToString("F1") +
                  " farmSesudahBakuTembak=" +
                  farmAfterDamage.ToString("F1") +
                  " efisiensiLabRusak=" +
                  labEfficiencyDamaged.ToString("F2") +
                  " tileJalanRusak=" + damagedRoadTiles +
                  " kecepatanJalanRusak=" +
                  roadSpeedDamaged.ToString("F2") +
                  " jalanTimurAus=" + eastRoadCondition.ToString("F1") +
                  " biayaRepairLab=" + repairCostQuoted +
                  " repairLab=" + repairedLab +
                  " labSesudahRepair=" + labAfterRepair.ToString("F1") +
                  " repairJalan=" + repairedRoads +
                  " jalanLabSesudahRepair=" +
                  roadNearLabAfterRepair.ToString("F1") +
                  " saveFarm=" + saveFarmCondition.ToString("F1") +
                  " saveJalanTimur=" +
                  saveEastRoadCondition.ToString("F1") +
                  " saveRepair=" + saveRepairs +
                  " saveTileJalan=" + saveRoadTiles +
                  " saveBiaya=" + saveSpent +
                  " loadFarm=" + loadFarmCondition.ToString("F1") +
                  " loadLab=" + loadLabCondition.ToString("F1") +
                  " loadJalanTimur=" +
                  loadEastRoadCondition.ToString("F1") +
                  " loadRepair=" + loadRepairs +
                  " repairFarm=" + repairedFarm +
                  " repairJalanTimur=" + repairedEastRoads +
                  " totalRepairAkhir=" +
                  maintenance.TotalBuildingRepairs +
                  " totalBiayaAkhir=" + maintenance.TotalRepairSpent +
                  " bangunanRusakAkhir=" +
                  maintenance.DamagedBuildingCount +
                  " jalanRusakAkhir=" +
                  maintenance.DamagedRoadTileCount +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
