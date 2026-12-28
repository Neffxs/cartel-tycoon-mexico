using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
    /// Satu rekaman preview TAHAP 29, 1280x720 30fps, ±26 detik:
    /// Farm + Lab + Laundromat + jalan di Valle + Warehouse di
    /// Llanos (unlock nyata) -> kota netral Llanos (kemakmuran
    /// 30%, opini 40%, 1 kios) -> laporan warga terjadi (heat+6)
    /// + simulasi baku tembak di Mesa Alta (opini jatuh), panel
    /// KOTA -> pasok Kopi/Alpukat/Bahan Bakar sesuai permintaan
    /// ($2.250): kemakmuran 66%, opini 67%, cap cuci x1,35
    /// (100->135/siklus) -> kedamaian dipercepat + laporan warga
    /// ditekan -> save JSON + load: kota pulih.
    /// Khusus rekaman (diungkap di ringkasan): modal demo, roll
    /// laporan warga tetap 0,30, baku tembak Mesa disimulasikan
    /// lewat API yang sama dengan perang markas, waktu damai
    /// dipercepat, truk/van diparkir, save asli dibackup/dipulihkan.
    /// Batchmode: -executeMethod RecordTahap29Preview.Run
    /// </summary>
public static class RecordTahap29Preview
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

    static int ActiveCanvasChildren(Canvas canvas)
    {
        int n = 0;
        for (int i = 0; i < canvas.transform.childCount; i++)
            if (canvas.transform.GetChild(i).gameObject.activeSelf) n++;
        return n;
    }

    public static void Run()
    {
        RoadNetwork.Clear();
        string savePath = SaveLoadManager.SavePath;
        string saveBackup = File.Exists(savePath)
            ? File.ReadAllText(savePath) : null;

        var rig = PreviewKit.Open("tahap29");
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
        // Tahap 27: mode foto & kamera sinematik.
        var photo = Object.FindFirstObjectByType<PhotoModeSystem>();
        photo.Init();
        photo.ResetPhotoMode();
        var photoUi = Object.FindFirstObjectByType<PhotoModeUI>();
        photoUi.Init(canvas);
        // Tahap 28: wali kota wilayah & pemilu.
        var mayors = Object.FindFirstObjectByType<RegionalMayorSystem>();
        mayors.Init();
        mayors.ResetMayors();
        var mayorUi = Object.FindFirstObjectByType<RegionalMayorUI>();
        mayorUi.Init(canvas);
        mayorUi.ClosePanel();
        // Tahap 29: kemakmuran kota netral & opini penduduk.
        var towns = Object.FindFirstObjectByType<TownProsperityManager>();
        towns.Init();
        towns.ResetTowns();
        var townUi = Object.FindFirstObjectByType<TownProsperityUI>();
        townUi.Init(canvas);
        townUi.ClosePanel();
        int valle = -1, llanos = -1;
        for (int r = 0; r < territory.regions.Length; r++)
        {
            if (territory.regions[r].regionName == "Valle Inicial")
                valle = r;
            if (territory.regions[r].regionName == "Llanos del Centro")
                llanos = r;
        }
        var town = towns.TownNamed("Llanos del Centro");
        var mesa = towns.TownNamed("Mesa Alta");
        LaunderingBuilding laundromat = null;

        // Modal demo perekaman (diungkap): 3 bangunan + jalan aspal.
        rig.Economy.RestoreState(60000, 0, 10f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(Valle, 0f, 45f);
        rig.Iso.SnapToDesired();
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 548f);

        int step = 0;
        int placed = 0;
        int roadTiles = 0;
        bool unlockedLlanos = false;
        int townCount = towns.Towns.Count;
        float prospStart = -1f, opinionStart = -1f;
        float tipChanceStart = -1f, tipChanceEnd = -1f;
        int launderBefore = -1, launderAfter = -1;
        float capBefore = -1f, capAfter = -1f;
        bool tipFired = false, tipSuppressed = false;
        float heatBeforeTip = -1f, heatAfterTip = -1f;
        float mesaOpinionAfter = -1f;
        bool panelSeen = false;
        bool supplied1 = false, supplied2 = false, supplied3 = false;
        float prosp1 = -1f, prosp2 = -1f, prosp3 = -1f;
        float opinion3 = -1f;
        int cleanBeforeSupply = -1, cleanAfterSupply = -1;
        float prospPeace = -1f, opinionPeace = -1f;
        bool savedOk = false, loadedOk = false;
        float saveProsp = -1f, loadProsp = -1f;
        float saveOpinion = -1f, loadOpinion = -1f;
        int saveSupplies = -1, loadSupplies = -1;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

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

            switch (step)
            {
                case 0 when t >= 0.6f: // bangun Valle + Llanos + jalan
                    if (llanos >= 0)
                        unlockedLlanos = territory.TryUnlock(llanos);
                    if (PlaceByName(rig, "Farm",
                                    new Vector3(-124f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Lab",
                                    new Vector3(-112f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Laundromat",
                                    new Vector3(-100f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Warehouse",
                                    new Vector3(112f, 0f, 14f))) placed++;
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.BeginStroke();
                    roads.DragTo(new Vector3(-132f, 0f, 0f));
                    roads.DragTo(new Vector3(-76f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                    roadTiles = RoadNetwork.TileCount;
                    foreach (var lb in Object.FindObjectsByType<
                                 LaunderingBuilding>(
                                 FindObjectsSortMode.None))
                        if (Vector3.Distance(lb.transform.position,
                                new Vector3(-100f, 0f, -15f)) < 6f)
                            laundromat = lb;
                    prospStart = town.prosperity;
                    opinionStart = town.opinion;
                    tipChanceStart = towns.CivilianTipChance;
                    capBefore = towns.LaunderCapMultiplier;
                    launderBefore = laundromat != null
                        ? laundromat.EffectiveAmount : -1;
                    step = 1; break;
                case 1 when t >= 3.2f: // kota netral Llanos dekat
                    rig.Iso.SetDesired(town.position + new Vector3(0f, 0f, -14f),
                                       0f, 82f);
                    step = 2; break;
                case 2 when t >= 6.0f: // laporan warga + panel KOTA
                    heatBeforeTip = rig.Economy.GlobalHeat;
                    tipFired = towns.TryCivilianTip(0.30f);
                    heatAfterTip = rig.Economy.GlobalHeat;
                    // Simulasi baku tembak perang markas di Mesa Alta
                    // (API sama dengan DiplomacyTurfWarSystem).
                    towns.ReportGunfight(mesa.position);
                    mesaOpinionAfter = mesa.opinion;
                    townUi.SelectTown("Llanos del Centro");
                    townUi.OpenPanel();
                    panelSeen = townUi.IsPanelOpen;
                    cleanBeforeSupply = rig.Economy.CleanCash;
                    step = 3; break;
                case 3 when t >= 9.2f: // pasok Kopi (diminta)
                    supplied1 = townUi.PressSupplyDemanded();
                    prosp1 = town.prosperity;
                    step = 4; break;
                case 4 when t >= 11.8f: // pasok Alpukat (diminta)
                    supplied2 = townUi.PressSupplyDemanded();
                    prosp2 = town.prosperity;
                    step = 5; break;
                case 5 when t >= 14.4f: // pasok Bahan Bakar (diminta)
                    supplied3 = townUi.PressSupplyDemanded();
                    prosp3 = town.prosperity;
                    opinion3 = town.opinion;
                    cleanAfterSupply = rig.Economy.CleanCash;
                    capAfter = towns.LaunderCapMultiplier;
                    launderAfter = laundromat != null
                        ? laundromat.EffectiveAmount : -1;
                    step = 6; break;
                case 6 when t >= 17.6f: // damai + laporan ditekan
                    townUi.ClosePanel();
                    rig.Iso.SetDesired(town.position + new Vector3(0f, 0f, -14f),
                                       0f, 82f);
                    towns.Tick(25f); // khusus rekaman: damai dipercepat
                    prospPeace = town.prosperity;
                    opinionPeace = town.opinion;
                    tipChanceEnd = towns.CivilianTipChance;
                    tipSuppressed = !towns.TryCivilianTip(0.30f);
                    step = 7; break;
                case 7 when t >= 20.6f: // panel: efek tercatat
                    townUi.SelectTown("Llanos del Centro");
                    townUi.OpenPanel();
                    rig.Iso.SetDesired(Valle, 0f, 45f);
                    step = 8; break;
                case 8 when t >= 23.2f: // save + load kota
                    townUi.ClosePanel();
                    savedOk = saveManager.SaveGame("preview tahap29");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null && peek.towns != null)
                    {
                        var saved = peek.towns.Find(
                            x => x.regionName == "Llanos del Centro");
                        if (saved != null)
                        {
                            saveProsp = saved.prosperity;
                            saveOpinion = saved.opinion;
                        }
                        saveSupplies = peek.townSupplies;
                    }
                    loadedOk = saveManager.LoadGame();
                    var loaded = towns.TownNamed("Llanos del Centro");
                    loadProsp = loaded.prosperity;
                    loadOpinion = loaded.opinion;
                    loadSupplies = towns.TotalSupplies;
                    rig.Iso.SetDesired(Valle, 0f, 45f);
                    step = 9; break;
            }

            rig.Label.text =
                step <= 1 ? "TAHAP 29 — Valle + Llanos, tombol KOTA" :
                step == 2 ? "Kota Llanos: kemakmuran 30%, opini 40%" :
                step == 3 ? "Warga melapor! Heat naik, panel KOTA" :
                step == 4 ? "Pasok Kopi $500 (diminta kota)" :
                step == 5 ? "Pasok Alpukat $750 (diminta kota)" :
                step == 6 ? "Pasok Bahan Bakar: cap cuci x1,35!" :
                step == 7 ? "Kota damai: warga diam, 3 kios pasar" :
                step == 8 ? "Panel: cap cuci + laporan warga turun" :
                             "Save + load: kemakmuran kota pulih";
            rig.Stats.text =
                "Kota " + townCount +
                "  Llanos makmur " + town.prosperity.ToString("F0") +
                "% opini " + town.opinion.ToString("F0") + "%" +
                "  Cap cuci x" +
                towns.LaunderCapMultiplier.ToString("F2") +
                "  Laporan " +
                (towns.CivilianTipChance * 100f).ToString("F0") + "%" +
                "  Heat " + rig.Economy.GlobalHeat.ToString("F0") +
                "  Clean $" + rig.Economy.CleanCash.ToString("N0");

            PreviewKit.TickWorld(rig, dt);
            maintenance = Object.FindFirstObjectByType<MaintenanceSystem>();
            diplomacy.Tick(dt);
            diplomacyUi.Tick(dt);
            air.Tick(dt);
            airUi.Tick(dt);
            ledger.Tick(dt);
            // ambience.Tick dilewati khusus rekaman (pola Tahap 28:
            // plume asap partikel crash di renderer batchmode).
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
            photo.Tick(dt);
            photoUi.Tick(dt);
            mayors.Tick(dt);
            mayorUi.Tick(dt);
            towns.Tick(dt);
            townUi.Tick(dt);
            rig.Iso.StepSmoothing(dt);
            if (culling != null && i % 15 == 0) culling.Refresh();
            if (audio != null) audio.Tick(dt);
            // Label fase preview (bukan HUD game) tetap di atas frame.
            rig.Label.gameObject.SetActive(true);
            rig.Stats.gameObject.SetActive(true);
            rig.Label.transform.SetAsLastSibling();
            rig.Stats.transform.SetAsLastSibling();
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);

        if (saveBackup != null) File.WriteAllText(savePath, saveBackup);
        else if (File.Exists(savePath)) File.Delete(savePath);

        bool ok = step == 9 && placed == 4 && roadTiles >= 25 &&
                  unlockedLlanos && townCount == 4 &&
                  prospStart > 29f && prospStart < 31f &&
                  opinionStart > 39f && opinionStart < 41f &&
                  tipChanceStart > 0.42f && tipChanceStart < 0.44f &&
                  capBefore > 0.99f && capBefore < 1.01f &&
                  launderBefore == 100 &&
                  tipFired && heatAfterTip > heatBeforeTip + 5f &&
                  mesaOpinionAfter > 24f && mesaOpinionAfter < 26f &&
                  panelSeen &&
                  supplied1 && prosp1 > 38f && prosp1 < 40f &&
                  supplied2 && prosp2 > 50f && prosp2 < 52f &&
                  supplied3 && prosp3 > 65f && prosp3 < 67f &&
                  opinion3 > 66f && opinion3 < 68f &&
                  cleanBeforeSupply - cleanAfterSupply == 2250 &&
                  capAfter > 1.34f && capAfter < 1.36f &&
                  launderAfter == 135 &&
                  prospPeace > 66f && prospPeace < 68f &&
                  opinionPeace > 68f && opinionPeace < 69f &&
                  tipChanceEnd > 0.19f && tipChanceEnd < 0.22f &&
                  tipSuppressed &&
                  savedOk && loadedOk &&
                  saveProsp > 66f && loadProsp > 66f &&
                  saveOpinion > 68f && loadOpinion > 68f &&
                  saveSupplies == 3 && loadSupplies == 3;
        Debug.Log("RECORD_TAHAP29_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " tileJalan=" + roadTiles +
                  " llanosTerbuka=" + unlockedLlanos +
                  " kota=" + townCount +
                  " kemakmuran=" + prospStart.ToString("F0") + "->" +
                  prosp1.ToString("F0") + "->" + prosp2.ToString("F0") +
                  "->" + prosp3.ToString("F0") + "->" +
                  prospPeace.ToString("F0") +
                  " opini=" + opinionStart.ToString("F0") + "->" +
                  opinion3.ToString("F0") + "->" +
                  opinionPeace.ToString("F0") +
                  " opiniMesa=" + mesaOpinionAfter.ToString("F0") +
                  " laporan=" + tipFired + "/" + tipSuppressed +
                  " peluang=" + (tipChanceStart * 100f).ToString("F0") +
                  "%->" + (tipChanceEnd * 100f).ToString("F0") + "%" +
                  " heatTip=" + heatBeforeTip.ToString("F0") + "->" +
                  heatAfterTip.ToString("F0") +
                  " pasokTotal=" +
                  (cleanBeforeSupply - cleanAfterSupply) +
                  " capCuci=x" + capBefore.ToString("F2") + "->x" +
                  capAfter.ToString("F2") +
                  " cuciPerSiklus=" + launderBefore + "->" +
                  launderAfter +
                  " saveMakmur=" + saveProsp.ToString("F0") +
                  " loadMakmur=" + loadProsp.ToString("F0") +
                  " saveOpini=" + saveOpinion.ToString("F0") +
                  " loadOpini=" + loadOpinion.ToString("F0") +
                  " savePasokan=" + saveSupplies +
                  " loadPasokan=" + loadSupplies +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
