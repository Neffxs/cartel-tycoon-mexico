using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
    /// Satu rekaman preview TAHAP 40, 1280x720 30fps, ±26 detik:
    /// kartu tooltip + panah/bingkai sorot tombol FARM -> Farm
    /// dibangun (langkah 2 sorot JALAN) -> 6 tile jalan tanah
    /// (langkah 3 sorot EXPORT) -> Export Dock + ekspor 3 unit
    /// jadi DirtyCash brankas (langkah 4 sorot LAUNDRY) ->
    /// Laundromat mencuci jadi CleanCash (langkah 5 sorot SUAP
    /// PEJABAT) -> Heat dinaikkan lalu suap menurunkannya 35,
    /// tutorial tamat + hadiah $1.000 -> save JSON + load
    /// (keadaan tamat pulih) -> ulangi tutorial -> SKIP
    /// TUTORIAL -> ulangi lagi, kartu langkah 1 tampil.
    /// Khusus rekaman (diungkap): modal awal $6.000, tas hasil
    /// ekspor dipindah manual ke brankas Laundromat (simulasi
    /// konvoi tiba), Heat +50 sebelum suap agar penurunan
    /// terlihat, serangan rival otomatis mati, popup ditutup,
    /// truk/van diparkir, save asli dibackup/dipulihkan.
    /// Batchmode: -executeMethod RecordTahap40Preview.Run
    /// </summary>
public static class RecordTahap40Preview
{
    const float Duration = 26f;
    static readonly Vector3 Valle = new Vector3(-86f, 0f, 14f);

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

        var rig = PreviewKit.Open("tahap40");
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
        // Tahap 33: siklus siang-malam & badai pasir gurun.
        var weather =
            Object.FindFirstObjectByType<DayNightCycleManager>();
        weather.Init();
        weather.ResetWeather();
        var weatherUi =
            Object.FindFirstObjectByType<DayNightWeatherUI>();
        weatherUi.Init(canvas);
        weatherUi.CloseBanner();
        weatherUi.ClosePanel();
        // Tahap 35: pencapaian & skin.
        var achievements =
            Object.FindFirstObjectByType<AchievementManager>();
        achievements.Init();
        achievements.ResetAchievements();
        var achievementUi =
            Object.FindFirstObjectByType<AchievementUI>();
        achievementUi.Init(canvas);
        achievementUi.ClosePanel();
        // Tahap 36: penyelundupan laut & dermaga rahasia.
        var sea = Object.FindFirstObjectByType<SeaSmugglingSystem>();
        sea.Init();
        sea.ResetSeaSmuggling();
        var seaUi = Object.FindFirstObjectByType<SeaSmugglingUI>();
        seaUi.Init(canvas);
        seaUi.ClosePanel();
        // Tahap 37: jaringan informan & sadap radar polisi.
        var intel = Object.FindFirstObjectByType<InformantNetworkSystem>();
        intel.Init();
        intel.ResetInformants();
        var intelUi = Object.FindFirstObjectByType<InformantNetworkUI>();
        intelUi.Init(canvas);
        intelUi.ClosePanel();
        // Tahap 38: kripto & rekening offshore.
        var crypto = Object.FindFirstObjectByType<CryptoOffshoreSystem>();
        crypto.Init();
        crypto.ResetCrypto();
        var cryptoUi = Object.FindFirstObjectByType<CryptoOffshoreUI>();
        cryptoUi.Init(canvas);
        cryptoUi.ClosePanel();
        // Tahap 39: map seed & skenario kustom.
        var scenario = Object.FindFirstObjectByType<CustomScenarioSystem>();
        scenario.Init();
        scenario.ResetScenario();
        var scenarioUi = Object.FindFirstObjectByType<CustomScenarioUI>();
        scenarioUi.Init(canvas);
        scenarioUi.ClosePanel();
        // Tahap 40: tutorial terpandu 3 menit pertama.
        var tutorial =
            Object.FindFirstObjectByType<GuidedTutorialManager>();
        tutorial.Init();
        var tutorialUi =
            Object.FindFirstObjectByType<GuidedTutorialUI>();
        tutorialUi.Init(canvas);        // Demo diungkap: modal awal $6.000 (sedikit di atas
        // bawaan $5.000 agar suap langkah 5 pasti terbayar).
        lieutenants.RestoreState(new System.Collections.Generic.List<int>(),
            new System.Collections.Generic.Dictionary<int, BuildingBase>(),
            -1, 0, 0);
        lieutenants.ResetSkills();
        rig.Economy.RestoreState(6000, 0, 0f);
        rig.Economy.RestoreTerrorState(0f, 0);
        tutorial.ResetTutorial();
        tutorialUi.ShowCard();

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(Valle, 0f, 92f);
        rig.Iso.SnapToDesired();
        rig.Label.fontSize = 23;
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 34f);
        rig.Stats.fontSize = 18;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(16f, 2f);
        ledger.SetDayFraction(0.35f);

        ExportDock FindDock()
        {
            foreach (var b in rig.Economy.Buildings)
                if (b is ExportDock dock && dock.IsPlaced) return dock;
            return null;
        }
        LaunderingBuilding FindLaundry()
        {
            foreach (var b in rig.Economy.Buildings)
                if (b is LaunderingBuilding laundry && laundry.IsPlaced)
                    return laundry;
            return null;
        }

        int step = 0, placed = 0, roadTiles = 0;
        string target1 = "", target2 = "", target3 = "",
               target4 = "", target5 = "";
        bool card1 = false, highlight1 = false;
        int stepAfterFarm = -1, stepAfterRoad = -1,
            stepAfterExport = -1, stepAfterLaundry = -1;
        int exportEarned = 0, goodsSold = 0, transferred = 0;
        int cleanBeforeLaunder = -1, cleanAfterLaunder = -1;
        int launderedTotal = 0;
        float heatBeforeBribe = -1f, heatAfterBribe = -1f;
        int cleanBeforeBribe = -1, cleanAfterBribe = -1;
        bool bribed = false, completed = false;
        int stepsCompleted = -1;
        bool savedOk = false, loadedOk = false;
        bool saveCompleted = false, loadCompleted = false;
        int loadStep = -1, loadSteps = -1;
        int stepAfterRestart = -1;
        bool skipped = false, cardAfterSkip = true;
        int stepFinal = -1;
        bool cardFinal = false;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            for (int c = 0; c < fleet.Couriers.Count; c++)
            {
                fleet.Couriers[c].ResetJob();
                fleet.Couriers[c].transform.position =
                    new Vector3(-152f - c * 12f, 0f, -42f);
                fleet.Couriers[c].transform.rotation =
                    Quaternion.Euler(0f, 90f, 0f);
            }
            foreach (var van in fleet.Vans)
            {
                van.ResetJob();
                van.transform.position = new Vector3(-140f, 0f, -42f);
                van.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            }
            ledger.SetDayFraction(0.35f);

            switch (step)
            {
                case 0 when t >= 0.6f: // langkah 1: sorot FARM
                    tutorialUi.Refresh();
                    card1 = tutorialUi.IsCardVisible;
                    highlight1 = tutorialUi.IsHighlightVisible;
                    target1 = tutorialUi.HighlightedTarget;
                    step = 1; break;
                case 1 when t >= 2.8f: // bangun Farm -> langkah 2
                    if (PlaceByName(rig, "Farm",
                                    new Vector3(-118f, 0f, 16f)))
                        placed++;
                    tutorial.Tick(0f);
                    tutorialUi.Refresh();
                    stepAfterFarm = (int)tutorial.CurrentStep;
                    target2 = tutorialUi.HighlightedTarget;
                    step = 2; break;
                case 2 when t >= 5.2f: // jalan 6 tile -> langkah 3
                    for (int k = 0; k < 6; k++)
                        if (roads.PlaceTileAt(
                                new Vector3(-110f + k * 2f, 0f, 16f),
                                RoadNetwork.RoadKind.Dirt))
                            roadTiles++;
                    tutorial.Tick(0f);
                    tutorialUi.Refresh();
                    stepAfterRoad = (int)tutorial.CurrentStep;
                    target3 = tutorialUi.HighlightedTarget;
                    step = 3; break;
                case 3 when t >= 7.6f: // ekspor -> langkah 4
                    if (PlaceByName(rig, "Export Dock",
                                    new Vector3(-92f, 0f, 16f)))
                        placed++;
                    var dock = FindDock();
                    if (dock != null)
                    {
                        exportEarned = dock.DeliverGoods(3);
                        goodsSold = dock.GoodsSold;
                    }
                    tutorial.Tick(0f);
                    tutorialUi.Refresh();
                    stepAfterExport = (int)tutorial.CurrentStep;
                    target4 = tutorialUi.HighlightedTarget;
                    step = 4; break;
                case 4 when t >= 10.0f: // Laundromat + tas tiba
                    if (PlaceByName(rig, "Laundromat",
                                    new Vector3(-76f, 0f, 16f)))
                        placed++;
                    var laundry = FindLaundry();
                    var dock2 = FindDock();
                    if (laundry != null && dock2 != null)
                    {
                        // Diungkap: simulasi konvoi tiba membawa
                        // tas DirtyCash hasil ekspor.
                        transferred = dock2.Vault.TakeCash(
                            dock2.Vault.Stored);
                        laundry.Vault.AddCash(transferred);
                    }
                    cleanBeforeLaunder = rig.Economy.CleanCash;
                    step = 5; break;
                case 5 when t >= 14.0f: // cuci beres -> langkah 5
                    tutorialUi.Refresh();
                    stepAfterLaundry = (int)tutorial.CurrentStep;
                    target5 = tutorialUi.HighlightedTarget;
                    var laundry2 = FindLaundry();
                    launderedTotal = laundry2 != null
                        ? laundry2.TotalLaundered : 0;
                    cleanAfterLaunder = rig.Economy.CleanCash;
                    // Diungkap: Heat dinaikkan agar penurunan
                    // oleh suap terlihat jelas.
                    rig.Economy.AddHeat(50f);
                    step = 6; break;
                case 6 when t >= 16.4f: // suap -> tamat + hadiah
                    heatBeforeBribe = rig.Economy.GlobalHeat;
                    cleanBeforeBribe = rig.Economy.CleanCash;
                    bribed = rival.TryBribe();
                    tutorial.Tick(0f);
                    tutorialUi.Refresh();
                    heatAfterBribe = rig.Economy.GlobalHeat;
                    cleanAfterBribe = rig.Economy.CleanCash;
                    completed = tutorial.Completed;
                    stepsCompleted = tutorial.StepsCompleted;
                    step = 7; break;
                case 7 when t >= 18.6f: // save + load JSON
                    savedOk = saveManager.SaveGame("preview tahap40");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                        saveCompleted = peek.tutorialCompleted;
                    loadedOk = saveManager.LoadGame();
                    loadCompleted = tutorial.Completed;
                    loadStep = (int)tutorial.CurrentStep;
                    loadSteps = tutorial.StepsCompleted;
                    tutorialUi.Refresh();
                    step = 8; break;
                case 8 when t >= 20.6f: // ulangi tutorial
                    tutorialUi.PressToggle();
                    stepAfterRestart = (int)tutorial.CurrentStep;
                    step = 9; break;
                case 9 when t >= 22.6f: // SKIP TUTORIAL
                    skipped = tutorialUi.PressSkip();
                    cardAfterSkip = tutorialUi.IsCardVisible;
                    step = 10; break;
                case 10 when t >= 24.0f: // ulangi lagi, kartu tampil
                    tutorialUi.PressToggle();
                    stepFinal = (int)tutorial.CurrentStep;
                    cardFinal = tutorialUi.IsCardVisible;
                    step = 11; break;
            }

            rig.Label.text =
                step <= 1 ? "TAHAP 40 — Tutorial 1/5: panah menyorot tombol FARM" :
                step == 2 ? "Farm terpasang! Langkah 2/5: sorot tombol JALAN" :
                step == 3 ? "Jalan tersambung! Langkah 3/5: sorot tombol EXPORT" :
                step == 4 ? "Ekspor 3 unit jadi DirtyCash! Langkah 4/5: LAUNDRY" :
                step == 5 ? "Laundromat mencuci DirtyCash jadi CleanCash" :
                step == 6 ? "Langkah 5/5: Heat tinggi, sorot SUAP PEJABAT" :
                step == 7 ? "Suap berhasil: Heat -35, tutorial tamat + hadiah $1.000" :
                step == 8 ? "Save + load: keadaan tutorial tamat pulih" :
                step == 9 ? "Tombol TUTORIAL mengulang dari langkah 1" :
                step == 10 ? "SKIP TUTORIAL: kartu & panah hilang" :
                             "Tutorial bisa diulang kapan saja dari tombol TUTORIAL";
            rig.Stats.text =
                "Langkah " + Mathf.Min((int)tutorial.CurrentStep + 1, 5) +
                "/5  Beres " + tutorial.StepsCompleted +
                "  Target " + (tutorialUi.HighlightedTarget == ""
                    ? "-" : tutorialUi.HighlightedTarget) +
                "  Heat " + rig.Economy.GlobalHeat.ToString("F0") +
                "  Clean $" + rig.Economy.CleanCash.ToString("N0") +
                "  Dirty $" + rig.Economy.DirtyCash.ToString("N0") +
                "  Jalan " + RoadNetwork.TileCount + " tile";

            PreviewKit.TickWorld(rig, dt);
            maintenance = Object.FindFirstObjectByType<MaintenanceSystem>();
            diplomacy.Tick(dt);
            diplomacyUi.Tick(dt);
            air.Tick(dt);
            airUi.Tick(dt);
            ledgerUi.Tick(dt);
            ledgerUi.ClosePanel();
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
            lieutenantUi.Tick(dt);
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
            weather.Tick(dt);
            weatherUi.Tick(dt);
            achievements.Tick(dt);
            achievementUi.Tick(dt);
            achievementUi.CloseToast();
            sea.Tick(dt);
            seaUi.Tick(dt);
            intel.Tick(dt);
            intelUi.Tick(dt);
            crypto.Tick(dt);
            cryptoUi.Tick(dt);
            scenario.Tick(dt);
            scenarioUi.Tick(dt);
            tutorial.Tick(dt);
            tutorialUi.Tick(dt);
            ambience.Tick(dt);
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

        bool ok = step == 11 && card1 && highlight1 &&
                  target1 == "TombolPilihFARM" &&
                  target2 == "TombolJalanTanah" &&
                  target3 == "TombolPilihEXPORT" &&
                  target4 == "TombolPilihLAUNDRY" &&
                  target5 == "TombolSuap" &&
                  placed == 3 && roadTiles >= 3 &&
                  stepAfterFarm == 1 && stepAfterRoad == 2 &&
                  stepAfterExport == 3 && stepAfterLaundry == 4 &&
                  goodsSold == 3 && exportEarned > 0 &&
                  transferred == exportEarned &&
                  launderedTotal > 0 &&
                  cleanAfterLaunder > cleanBeforeLaunder &&
                  bribed && heatBeforeBribe - heatAfterBribe > 30f &&
                  completed && stepsCompleted == 5 &&
                  savedOk && loadedOk && saveCompleted &&
                  loadCompleted && loadStep == 5 && loadSteps == 5 &&
                  stepAfterRestart == 0 && skipped &&
                  !cardAfterSkip && stepFinal == 0 && cardFinal;
        Debug.Log("RECORD_TAHAP40_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " kartu=" + card1 + " sorot=" + highlight1 +
                  " target=" + target1 + ">" + target2 + ">" +
                  target3 + ">" + target4 + ">" + target5 +
                  " bangunan=" + placed + " jalanTile=" + roadTiles +
                  " langkah=" + stepAfterFarm + ">" + stepAfterRoad +
                  ">" + stepAfterExport + ">" + stepAfterLaundry +
                  " eksporUnit=" + goodsSold +
                  " eksporDirty=$" + exportEarned +
                  " tasDipindah=$" + transferred +
                  " dicuci=$" + launderedTotal +
                  " cleanCuci=$" + cleanBeforeLaunder + "->" +
                  cleanAfterLaunder +
                  " suap=" + bribed +
                  " heat=" + heatBeforeBribe.ToString("F0") + "->" +
                  heatAfterBribe.ToString("F0") +
                  " cleanSuapHadiah=$" + cleanBeforeBribe + "->" +
                  cleanAfterBribe +
                  " tamat=" + completed + " beres=" + stepsCompleted +
                  " saveTamat=" + saveCompleted +
                  " loadTamat=" + loadCompleted +
                  " loadLangkah=" + loadStep + "/" + loadSteps +
                  " ulangi=" + stepAfterRestart +
                  " skip=" + skipped + " kartuSkip=" + cardAfterSkip +
                  " finalLangkah=" + stepFinal +
                  " kartuFinal=" + cardFinal +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
