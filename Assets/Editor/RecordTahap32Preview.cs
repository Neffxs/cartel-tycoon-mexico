using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
    /// Satu rekaman preview TAHAP 32, 1280x720 30fps, ±26 detik:
    /// Farm + Lab + Laundromat + Export Dock + Pom Bensin + jalan
    /// di Valle, baseline ekspor $300/unit & inspeksi rating 80%
    /// roll 70 lolos -> BORDER CRACKDOWN (banner merah, roll yang
    /// sama gagal rating 60%, 3/10 disita, rating pos 80->60) ->
    /// chip + panel -> BLACK MARKET BOOM (banner hijau, ekspor
    /// $450/unit +50%) -> chip + suap petugas berhasil ->
    /// CORRUPTION SCANDAL (banner ungu, suap pejabat & petugas
    /// ditolak tanpa memotong CleanCash, suap petugas berjalan
    /// dibekukan) -> panel -> skandal berakhir (jadwal acak 3-5
    /// hari, suap pejabat pulih Heat 40->5) -> peristiwa acak
    /// otomatis berikutnya (bukan pengulangan skandal) -> save
    /// JSON + load: peristiwa aktif & total 4x pulih.
    /// Khusus rekaman (diungkap di ringkasan): modal demo
    /// CleanCash $30.000, ekspor/inspeksi dipanggil langsung ke
    /// sistem nyata (tanpa kurir), roll inspeksi dipaksa 70 untuk
    /// perbandingan baseline vs crackdown, ketiga peristiwa
    /// dipaksa berurutan via ForceEvent dan jadwal acak terakhir
    /// dipersingkat (game normal: acak 3-5 hari, durasi 2 hari),
    /// Heat diatur 40 saat uji suap lalu ditahan 10, popup ledger
    /// ditutup, truk/van diparkir, save asli dibackup/dipulihkan.
    /// Batchmode: -executeMethod RecordTahap32Preview.Run
    /// </summary>
public static class RecordTahap32Preview
{
    const float Duration = 26f;
    static readonly Vector3 Valle = new Vector3(-100f, 0f, -8f);
    static readonly Vector3 ValleEast = new Vector3(-82f, 0f, -8f);
    static readonly Vector3 ValleWest = new Vector3(-116f, 0f, -8f);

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

    public static void Run()
    {
        RoadNetwork.Clear();
        string savePath = SaveLoadManager.SavePath;
        string saveBackup = File.Exists(savePath)
            ? File.ReadAllText(savePath) : null;

        var rig = PreviewKit.Open("tahap32");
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
        // Tahap 30: pinjaman bank darurat & aset mewah.
        var bank = Object.FindFirstObjectByType<BankLoanLuxurySystem>();
        bank.Init();
        bank.ResetBankLuxury();
        var bankUi = Object.FindFirstObjectByType<BankLuxuryUI>();
        bankUi.Init(canvas);
        bankUi.ClosePanel();
        // Tahap 31: kontrol kecepatan waktu & analitik grafik.
        var analytics =
            Object.FindFirstObjectByType<TimeControlAnalyticsSystem>();
        analytics.Init();
        analytics.ResetTimeAnalytics();
        var analyticsUi =
            Object.FindFirstObjectByType<TimeControlAnalyticsUI>();
        analyticsUi.Init(canvas);
        analyticsUi.ClosePanel();
        // Tahap 32: peristiwa dunia acak & krisis dinamis.
        var worldEvents =
            Object.FindFirstObjectByType<DynamicWorldEventManager>();
        worldEvents.Init();
        worldEvents.ResetWorldEvents();
        var worldUi =
            Object.FindFirstObjectByType<DynamicWorldEventUI>();
        worldUi.Init(canvas);
        worldUi.CloseBanner();
        worldUi.ClosePanel();
        lieutenants.RestoreState(new System.Collections.Generic.List<int>(),
            new System.Collections.Generic.Dictionary<int, BuildingBase>(),
            -1, 0, 0);
        // Modal demo perekaman (diungkap).
        rig.Economy.RestoreState(30000, 0, 10f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(Valle, 0f, 45f);
        rig.Iso.SnapToDesired();
        rig.Label.fontSize = 24;
        // Di bawah banner peristiwa (y -132..-220 dari atas)
        // agar label fase tidak menimpa judul banner.
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 436f);
        rig.Stats.fontSize = 22;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(16f, 2f);

        ExportDock dock = null;
        void FindBuildings()
        {
            foreach (var b in rig.Economy.Buildings)
                if (b is ExportDock d) dock = d;
        }
        // Majukan dunia sejumlah detik game (khusus rekaman).
        void SimulateSeconds(float seconds)
        {
            float left = seconds;
            while (left > 0f)
            {
                float chunk = Mathf.Min(0.5f, left);
                PreviewKit.TickWorld(rig, chunk);
                rig.Economy.RestoreState(rig.Economy.CleanCash,
                                         rig.Economy.DirtyCash, 10f);
                ledger.Tick(chunk);
                bank.Tick(chunk);
                lieutenants.Tick(chunk);
                worldEvents.Tick(chunk);
                left -= chunk;
            }
            ledgerUi.ClosePanel();
        }
        int PoliceRating80()
        {
            if (fleet.Couriers.Count == 0 || dock == null) return -1;
            var courier = fleet.Couriers[0];
            bool ok = courier.ForceCargoRouteForPreview(
                dock, rig.Economy.Buildings,
                GoodsKind.ConcealedGoods, 10, 80,
                CoverKind.CoffeeCans);
            int rating = ok ? checkpoints.EffectiveRating(courier) : -1;
            courier.ResetJob();
            return rating;
        }

        int step = 0;
        int placed = 0;
        int roadTiles = 0;
        int priceBase = -1, priceBoom = -1, priceAfterBoom = -1;
        int exportBase = -1, exportBoom = -1;
        bool inspectBasePassed = false, inspectCrackPassed = true;
        int inspectCrackSeized = -1, inspectCrackRating = -1;
        int policeRatingBase = -1, policeRatingCrack = -1;
        bool bannerCrack = false, chipCrack = false, panelCrack = false;
        bool bannerBoom = false, chipBoom = false;
        bool bribeOfficersOk = false, officersBribedBefore = false;
        bool bannerScandal = false, panelScandal = false;
        bool rivalBribeBlocked = false, officerBribeBlocked = false;
        bool officersFrozen = false;
        int cleanBeforeScandalBribes = -1, cleanAfterScandalBribes = -1;
        float nextDaysAfterEnd = -1f;
        bool rivalBribeAfterOk = false;
        int heatAfterBribe = -1;
        WorldEventKind autoKind = WorldEventKind.None;
        bool bannerAuto = false;
        bool savedOk = false, loadedOk = false;
        int saveActive = -1, saveTotal = -1;
        int loadActive = -1, loadTotal = -1;
        float loadSecondsLeft = -1f;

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
                case 0 when t >= 0.6f: // bangun Valle + baseline
                    if (PlaceByName(rig, "Farm",
                                    new Vector3(-124f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Lab",
                                    new Vector3(-112f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Laundromat",
                                    new Vector3(-100f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Export Dock",
                                    new Vector3(-88f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Gas Station",
                                    new Vector3(-76f, 0f, -15f))) placed++;
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.BeginStroke();
                    roads.DragTo(new Vector3(-132f, 0f, 0f));
                    roads.DragTo(new Vector3(-68f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                    roadTiles = RoadNetwork.TileCount;
                    FindBuildings();
                    ledger.ResetLedger();
                    analytics.ResetTimeAnalytics();
                    worldEvents.ResetWorldEvents();
                    worldUi.CloseBanner();
                    worldUi.ClosePanel();
                    rig.Economy.RestoreState(rig.Economy.CleanCash,
                                             0, 10f);
                    priceBase = dock != null ? dock.EffectivePrice : -1;
                    exportBase = dock != null ? dock.DeliverGoods(4) : -1;
                    // Baseline inspeksi: roll 70 < rating 80 = lolos.
                    concealment.ForceNextRoll(70f);
                    var baseResult = concealment.InspectShipment(
                        10, 80, CoverKind.CoffeeCans);
                    inspectBasePassed = baseResult.passed;
                    policeRatingBase = PoliceRating80();
                    rig.Economy.RestoreState(rig.Economy.CleanCash,
                                             rig.Economy.DirtyCash, 10f);
                    step = 1; break;
                case 1 when t >= 3.4f: // BORDER CRACKDOWN
                    worldEvents.ForceEvent(
                        WorldEventKind.BorderCrackdown);
                    bannerCrack = worldUi.IsBannerVisible;
                    // Roll yang sama (70) kini gagal: rating 80->60.
                    concealment.ForceNextRoll(70f);
                    var crackResult = concealment.InspectShipment(
                        10, 80, CoverKind.CoffeeCans);
                    inspectCrackPassed = crackResult.passed;
                    inspectCrackSeized = crackResult.seized;
                    inspectCrackRating = crackResult.rating;
                    policeRatingCrack = PoliceRating80();
                    rig.Economy.RestoreState(rig.Economy.CleanCash,
                                             rig.Economy.DirtyCash, 10f);
                    rig.Iso.SetDesired(ValleEast, 0f, 45f);
                    step = 2; break;
                case 2 when t >= 6.2f: // tutup banner -> chip + panel
                    worldUi.CloseBanner();
                    chipCrack = worldUi.IsChipVisible;
                    worldUi.OpenPanel();
                    panelCrack = worldUi.IsPanelOpen;
                    step = 3; break;
                case 3 when t >= 9.0f: // BLACK MARKET BOOM
                    worldUi.ClosePanel();
                    worldEvents.ForceEvent(
                        WorldEventKind.BlackMarketBoom);
                    bannerBoom = worldUi.IsBannerVisible;
                    priceBoom = dock != null ? dock.EffectivePrice : -1;
                    exportBoom = dock != null ? dock.DeliverGoods(4) : -1;
                    rig.Iso.SetDesired(ValleWest, 0f, 45f);
                    step = 4; break;
                case 4 when t >= 11.8f: // chip boom + suap petugas
                    worldUi.CloseBanner();
                    chipBoom = worldUi.IsChipVisible;
                    // Suap petugas berhasil SEBELUM skandal.
                    bribeOfficersOk = checkpoints.TryBribeOfficers();
                    officersBribedBefore = checkpoints.OfficersBribed;
                    step = 5; break;
                case 5 when t >= 14.6f: // CORRUPTION SCANDAL
                    worldEvents.ForceEvent(
                        WorldEventKind.CorruptionScandal);
                    bannerScandal = worldUi.IsBannerVisible;
                    priceAfterBoom = dock != null
                        ? dock.EffectivePrice : -1;
                    // Heat cukup untuk suap pejabat, tapi skandal
                    // harus menolak kedua suap tanpa memotong uang.
                    rig.Economy.RestoreState(rig.Economy.CleanCash,
                                             rig.Economy.DirtyCash, 40f);
                    cleanBeforeScandalBribes = rig.Economy.CleanCash;
                    rivalBribeBlocked = !rival.TryBribe();
                    officerBribeBlocked =
                        !checkpoints.TryBribeOfficers();
                    cleanAfterScandalBribes = rig.Economy.CleanCash;
                    officersFrozen = checkpoints.BribeSecondsLeft > 0f &&
                                     !checkpoints.OfficersBribed;
                    rig.Iso.SetDesired(Valle, 0f, 45f);
                    step = 6; break;
                case 6 when t >= 17.4f: // panel skandal
                    worldUi.CloseBanner();
                    worldUi.OpenPanel();
                    panelScandal = worldUi.IsPanelOpen;
                    step = 7; break;
                case 7 when t >= 20.2f: // skandal berakhir + acak
                    worldUi.ClosePanel();
                    worldEvents.EndActiveEvent();
                    nextDaysAfterEnd = worldEvents.NextEventDaysLeft;
                    // Suap pejabat jalan lagi sesudah skandal.
                    rig.Economy.RestoreState(rig.Economy.CleanCash,
                                             rig.Economy.DirtyCash, 40f);
                    rivalBribeAfterOk = rival.TryBribe();
                    heatAfterBribe =
                        Mathf.RoundToInt(rig.Economy.GlobalHeat);
                    rig.Economy.RestoreState(rig.Economy.CleanCash,
                                             rig.Economy.DirtyCash, 10f);
                    // Khusus rekaman: jadwal dipersingkat agar
                    // pemicu acak otomatis terlihat (game normal
                    // mengacak 3-5 hari; jenis tidak mengulang
                    // skandal terakhir).
                    worldEvents.SetNextEventInDays(0.02f);
                    SimulateSeconds(2f);
                    autoKind = worldEvents.ActiveEvent;
                    bannerAuto = worldUi.IsBannerVisible;
                    rig.Iso.SetDesired(ValleEast, 0f, 45f);
                    step = 8; break;
                case 8 when t >= 23.2f: // save + load
                    savedOk = saveManager.SaveGame("preview tahap32");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                    {
                        saveActive = peek.worldEventActive;
                        saveTotal = peek.worldEventTotal;
                    }
                    loadedOk = saveManager.LoadGame();
                    loadActive = (int)worldEvents.ActiveEvent;
                    loadTotal = worldEvents.TotalEventsTriggered;
                    loadSecondsLeft = worldEvents.EventSecondsLeft;
                    worldUi.CloseBanner();
                    worldUi.OpenPanel();
                    rig.Iso.SetDesired(Valle, 0f, 45f);
                    step = 9; break;
            }

            rig.Label.text =
                step <= 1 ? "TAHAP 32 — baseline: ekspor $300/unit, inspeksi rating 80% lolos" :
                step == 2 ? "BORDER CRACKDOWN: banner! gagal inspeksi 2x (80% -> 60%)" :
                step == 3 ? "Chip status + panel detail crackdown" :
                step == 4 ? "BLACK MARKET BOOM: nilai ekspor +50% ($450/unit)" :
                step == 5 ? "Boom aktif di chip; suap petugas berhasil" :
                step == 6 ? "CORRUPTION SCANDAL: semua suap ditolak & dibekukan" :
                step == 7 ? "Panel detail skandal korupsi" :
                step == 8 ? "Skandal berakhir: suap pulih, peristiwa acak berikutnya muncul" :
                             "Save + load: peristiwa aktif & statistik pulih";
            rig.Stats.text =
                "Peristiwa: " +
                DynamicWorldEventManager.TitleOf(
                    worldEvents.ActiveEvent) +
                (worldEvents.IsEventActive
                    ? " (" + worldEvents.EventDaysLeft.ToString("F1") +
                      " hari lagi)"
                    : "") +
                "  Total " + worldEvents.TotalEventsTriggered + "x";

            PreviewKit.TickWorld(rig, dt);
            maintenance = Object.FindFirstObjectByType<MaintenanceSystem>();
            diplomacy.Tick(dt);
            diplomacyUi.Tick(dt);
            air.Tick(dt);
            airUi.Tick(dt);
            ledger.Tick(dt);
            ledgerUi.Tick(dt);
            ledgerUi.ClosePanel(); // khusus rekaman, lihat ringkasan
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
            bank.Tick(dt);
            bankUi.Tick(dt);
            analyticsUi.Tick(dt);
            worldEvents.Tick(dt);
            worldUi.Tick(dt);
            rig.Iso.StepSmoothing(dt);
            if (culling != null && i % 15 == 0) culling.Refresh();
            if (audio != null) audio.Tick(dt);
            rig.Label.gameObject.SetActive(true);
            rig.Stats.gameObject.SetActive(true);
            rig.Label.transform.SetAsLastSibling();
            rig.Stats.transform.SetAsLastSibling();
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);

        if (saveBackup != null) File.WriteAllText(savePath, saveBackup);
        else if (File.Exists(savePath)) File.Delete(savePath);

        bool ok = step == 9 && placed == 5 && roadTiles >= 25 &&
                  priceBase == 300 && exportBase == 1200 &&
                  inspectBasePassed && policeRatingBase == 80 &&
                  bannerCrack && inspectCrackRating == 60 &&
                  !inspectCrackPassed && inspectCrackSeized == 3 &&
                  policeRatingCrack == 60 &&
                  chipCrack && panelCrack &&
                  bannerBoom && priceBoom == 450 &&
                  exportBoom == 1800 && chipBoom &&
                  bribeOfficersOk && officersBribedBefore &&
                  bannerScandal && priceAfterBoom == 300 &&
                  rivalBribeBlocked && officerBribeBlocked &&
                  cleanBeforeScandalBribes ==
                      cleanAfterScandalBribes &&
                  officersFrozen && panelScandal &&
                  nextDaysAfterEnd >= 3f && nextDaysAfterEnd <= 5f &&
                  rivalBribeAfterOk && heatAfterBribe == 5 &&
                  autoKind != WorldEventKind.None &&
                  autoKind != WorldEventKind.CorruptionScandal &&
                  bannerAuto &&
                  savedOk && loadedOk &&
                  saveActive == (int)autoKind && saveTotal == 4 &&
                  loadActive == (int)autoKind && loadTotal == 4 &&
                  loadSecondsLeft > 0f;
        Debug.Log("RECORD_TAHAP32_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " tileJalan=" + roadTiles +
                  " hargaBase=" + priceBase +
                  " eksporBase=" + exportBase +
                  " inspeksiBaseLolos=" + inspectBasePassed +
                  " ratingPosBase=" + policeRatingBase +
                  " bannerCrack=" + bannerCrack +
                  " ratingCrack=" + inspectCrackRating +
                  " inspeksiCrackLolos=" + inspectCrackPassed +
                  " disitaCrack=" + inspectCrackSeized +
                  " ratingPosCrack=" + policeRatingCrack +
                  " chipCrack=" + chipCrack +
                  " panelCrack=" + panelCrack +
                  " bannerBoom=" + bannerBoom +
                  " hargaBoom=" + priceBoom +
                  " eksporBoom=" + exportBoom +
                  " chipBoom=" + chipBoom +
                  " suapPetugasOk=" + bribeOfficersOk +
                  " bannerSkandal=" + bannerScandal +
                  " hargaSesudahBoom=" + priceAfterBoom +
                  " suapPejabatDiblokir=" + rivalBribeBlocked +
                  " suapPetugasDiblokir=" + officerBribeBlocked +
                  " cleanUtuhSaatSkandal=" +
                  (cleanBeforeScandalBribes ==
                   cleanAfterScandalBribes) +
                  " suapPetugasDibekukan=" + officersFrozen +
                  " panelSkandal=" + panelScandal +
                  " jadwalBerikutHari=" +
                  nextDaysAfterEnd.ToString("F1") +
                  " suapPejabatPulih=" + rivalBribeAfterOk +
                  " heatSesudahSuap=" + heatAfterBribe +
                  " peristiwaAcakOtomatis=" + autoKind +
                  " bannerAcak=" + bannerAuto +
                  " saveAktif=" + saveActive +
                  " saveTotal=" + saveTotal +
                  " loadAktif=" + loadActive +
                  " loadTotal=" + loadTotal +
                  " loadSisaDetik=" +
                  loadSecondsLeft.ToString("F0") +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
