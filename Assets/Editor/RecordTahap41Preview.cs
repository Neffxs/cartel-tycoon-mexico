using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
    /// Satu rekaman preview TAHAP 41, 1280x720 30fps, ±26 detik:
    /// Legacy Ledger kosong (Capo berkuasa) -> Export Dock +
    /// Laundromat mencuci DirtyCash ekspor -> wilayah ke-2
    /// dikuasai + Marco direkrut -> Hari 12 panel pemerintahan
    /// berjalan -> raid federal: Don Alejandro jatuh, tercatat
    /// permanen (12 hari, $ dicuci, wilayah, sebab) -> Marco
    /// naik Capo (pemerintahan baru) -> Hari 19 Marco jatuh,
    /// catatan ke-2 -> Lucia naik -> save+load pulih -> save
    /// dihapus, buku sejarah tetap 2 catatan.
    /// Khusus rekaman (diungkap): modal $150.000, buku sejarah
    /// dikosongkan (asli dibackup/dipulihkan), hari dimajukan,
    /// tas ekspor dipindah manual, suksesi dipicu langsung,
    /// tutorial dilewati, serangan rival mati, popup ditutup,
    /// truk/van diparkir, save+legacy asli dipulihkan.
    /// Batchmode: -executeMethod RecordTahap41Preview.Run
    /// </summary>
public static class RecordTahap41Preview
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
        string legacyPath = CartelHallOfFame.LegacyPath;
        string legacyBackup = File.Exists(legacyPath)
            ? File.ReadAllText(legacyPath) : null;

        var rig = PreviewKit.Open("tahap41");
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
        tutorialUi.Init(canvas);        // Tahap 41: hall of fame & buku sejarah dinasti.
        var hall = Object.FindFirstObjectByType<CartelHallOfFame>();
        hall.Init();
        var hallUi = Object.FindFirstObjectByType<HallOfFameUI>();
        hallUi.Init(canvas);
        hallUi.ClosePanel();
        // Demo diungkap: modal awal $150.000 (bangun Export +
        // Laundromat, buka wilayah ke-2, rekrut 2 letnan),
        // buku sejarah dikosongkan khusus rekaman (file asli
        // dibackup/dipulihkan), tutorial dilewati agar kartu
        // tidak menutupi panel.
        lieutenants.RestoreState(new System.Collections.Generic.List<int>(),
            new System.Collections.Generic.Dictionary<int, BuildingBase>(),
            -1, 0, 0);
        lieutenants.ResetSkills();
        rig.Economy.RestoreState(150000, 0, 0f);
        rig.Economy.RestoreTerrorState(0f, 0);
        tutorial.ResetTutorial();
        tutorial.SkipTutorial();
        tutorialUi.Refresh();
        hall.ClearLegacyForTesting();
        hall.BeginReign(lieutenants.CapoName, false);
        hallUi.Refresh();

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
        void AdvanceDay(int day)
        {
            // Diungkap: hari dimajukan (simulasi pemerintahan
            // yang sudah berjalan berhari-hari).
            ledger.RestoreState(day, 0.35f, ledger.Current.Clone(),
                ledger.LastDay, Mathf.Max(0, day - 1));
        }
        void ExportAndTransfer(int units)
        {
            var dock = FindDock();
            var laundry = FindLaundry();
            if (dock == null || laundry == null) return;
            dock.DeliverGoods(units);
            int moved = dock.Vault.TakeCash(dock.Vault.Stored);
            laundry.Vault.AddCash(moved);
        }

        int step = 0, placed = 0;
        bool panelEmpty = false;
        string reign1 = "";
        int regionsBefore = hall.CurrentRegionsConquered;
        int regionsAfter = -1;
        bool unlocked = false, hiredMarco = false, hiredLucia = false;
        int laundered1 = -1, reignDays1 = -1;
        int entries1 = -1, entry1Days = -1, entry1Laundered = -1;
        int entry1Regions = -1;
        string entry1Name = "", entry1Cause = "";
        bool promotedMarco = false;
        string reign2 = "";
        int entries2 = -1, entry2Days = -1, entry2Laundered = -1;
        string entry2Name = "";
        bool promotedLucia = false;
        bool savedOk = false, loadedOk = false;
        string loadReign = "";
        int loadEntries = -1;
        int legacyAfterDeleteSave = -1;
        bool panelFinal = false;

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
                case 0 when t >= 0.6f: // panel: sejarah masih kosong
                    hallUi.OpenPanel();
                    panelEmpty = hallUi.IsPanelOpen &&
                                 hall.EntryCount == 0;
                    reign1 = hall.ReignCapoName;
                    step = 1; break;
                case 1 when t >= 3.0f: // Export + Laundromat + ekspor
                    hallUi.ClosePanel();
                    if (PlaceByName(rig, "Export Dock",
                                    new Vector3(-92f, 0f, 16f)))
                        placed++;
                    if (PlaceByName(rig, "Laundromat",
                                    new Vector3(-76f, 0f, 16f)))
                        placed++;
                    // Diungkap: tas DirtyCash dipindah manual
                    // (simulasi konvoi tiba di Laundromat).
                    ExportAndTransfer(4);
                    step = 2; break;
                case 2 when t >= 6.4f: // wilayah ke-2 + rekrut Marco
                    for (int r = 0; r < territory.regions.Length; r++)
                        if (!territory.regions[r].unlocked)
                        { unlocked = territory.TryUnlock(r); break; }
                    regionsAfter = hall.CurrentRegionsConquered;
                    hiredMarco = lieutenants.TryHire(0);
                    step = 3; break;
                case 3 when t >= 8.8f: // Hari 12, panel pemerintahan
                    AdvanceDay(12);
                    laundered1 = hall.CurrentReignLaundered;
                    reignDays1 = hall.CurrentReignDays;
                    hallUi.OpenPanel();
                    step = 4; break;
                case 4 when t >= 11.4f: // Capo jatuh: raid federal
                    hallUi.ClosePanel();
                    // Diungkap: suksesi dipicu langsung
                    // (simulasi raid federal menangkap Capo).
                    lieutenants.BeginSuccession(
                        "Raid federal menangkap " +
                        lieutenants.CapoName + "!");
                    entries1 = hall.EntryCount;
                    if (hall.LatestEntry != null)
                    {
                        entry1Name = hall.LatestEntry.capoName;
                        entry1Days = hall.LatestEntry.daysSurvived;
                        entry1Laundered =
                            hall.LatestEntry.cleanLaundered;
                        entry1Regions =
                            hall.LatestEntry.regionsConquered;
                        entry1Cause =
                            hall.LatestEntry.causeOfDownfall;
                    }
                    hallUi.OpenPanel();
                    step = 5; break;
                case 5 when t >= 14.2f: // Marco naik jadi Capo
                    hallUi.ClosePanel();
                    promotedMarco = lieutenants.TryPromoteToCapo(0);
                    lieutenantUi.CloseModal();
                    lieutenantUi.SuccessionRoot.SetActive(false);
                    hall.Tick(0f); // pemerintahan baru dimulai
                    hallUi.OpenPanel(); // catatan Don Alejandro
                    reign2 = hall.ReignCapoName;
                    hiredLucia = lieutenants.TryHire(1);
                    ExportAndTransfer(3);
                    step = 6; break;
                case 6 when t >= 16.2f: // tutup panel, cuci jalan
                    hallUi.ClosePanel();
                    step = 7; break;
                case 7 when t >= 17.6f: // Hari 19: Marco jatuh
                    AdvanceDay(19);
                    lieutenants.BeginSuccession(
                        "Heat menyentuh 100 tiga kali — " +
                        lieutenants.CapoName + " harus turun!");
                    entries2 = hall.EntryCount;
                    if (hall.LatestEntry != null)
                    {
                        entry2Name = hall.LatestEntry.capoName;
                        entry2Days = hall.LatestEntry.daysSurvived;
                        entry2Laundered =
                            hall.LatestEntry.cleanLaundered;
                    }
                    promotedLucia = lieutenants.TryPromoteToCapo(1);
                    lieutenantUi.CloseModal();
                    lieutenantUi.SuccessionRoot.SetActive(false);
                    hall.Tick(0f);
                    hallUi.OpenPanel();
                    step = 8; break;
                case 8 when t >= 20.4f: // save + load JSON
                    savedOk = saveManager.SaveGame("preview tahap41");
                    loadedOk = saveManager.LoadGame();
                    loadReign = hall.ReignCapoName;
                    loadEntries = hall.EntryCount;
                    lieutenantUi.CloseModal();
                    hallUi.OpenPanel();
                    step = 9; break;
                case 9 when t >= 22.8f: // save dihapus, sejarah ada
                    SaveLoadManager.DeleteSave();
                    var peek = CartelHallOfFame.PeekLegacy();
                    legacyAfterDeleteSave =
                        peek != null && peek.entries != null
                            ? peek.entries.Count : -1;
                    hallUi.OpenPanel();
                    panelFinal = hallUi.IsPanelOpen;
                    step = 10; break;
            }

            rig.Label.text =
                step <= 1 ? "TAHAP 41 — Legacy Ledger: belum ada Capo yang jatuh" :
                step == 2 ? "Ekspor 4 unit, Laundromat mencuci DirtyCash" :
                step == 3 ? "Wilayah ke-2 dikuasai, Marco direkrut jadi letnan" :
                step == 4 ? "Hari 12: pemerintahan Don Alejandro tercatat berjalan" :
                step == 5 ? "Raid federal! Capo jatuh — masuk buku sejarah" :
                step <= 7 ? "Marco naik jadi Capo, pemerintahan baru dimulai" :
                step == 8 ? "Marco jatuh juga: 2 Capo kini di Hall of Fame" :
                step == 9 ? "Save + load: pemerintahan & sejarah pulih" :
                             "Save dihapus pun buku sejarah dinasti tetap ada";
            rig.Stats.text =
                "Capo " + hall.ReignCapoName +
                "  Hari pemerintahan " + hall.CurrentReignDays +
                "  Dicuci $" + hall.CurrentReignLaundered.ToString("N0") +
                "  Wilayah " + hall.CurrentRegionsConquered +
                "  Catatan sejarah " + hall.EntryCount;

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
            if (step >= 8) { lieutenantUi.CloseModal(); lieutenantUi.SuccessionRoot.SetActive(false); }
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
            hall.Tick(dt);
            hallUi.Tick(dt);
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
        if (legacyBackup != null)
            File.WriteAllText(legacyPath, legacyBackup);
        else if (File.Exists(legacyPath)) File.Delete(legacyPath);

        bool ok = step == 10 && panelEmpty && placed == 2 &&
                  unlocked && regionsAfter == regionsBefore + 1 &&
                  hiredMarco && hiredLucia &&
                  laundered1 > 0 && reignDays1 == 12 &&
                  entries1 == 1 && entry1Name == reign1 &&
                  entry1Days == 12 && entry1Laundered > 0 &&
                  entry1Regions == regionsAfter &&
                  entry1Cause.Contains("Raid federal") &&
                  promotedMarco && reign2.Contains("Marco") &&
                  entries2 == 2 && entry2Name.Contains("Marco") &&
                  entry2Days == 8 && entry2Laundered > 0 &&
                  promotedLucia && savedOk && loadedOk &&
                  loadReign.Contains("Lucia") && loadEntries == 2 &&
                  legacyAfterDeleteSave == 2 && panelFinal;
        Debug.Log("RECORD_TAHAP41_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " panelKosong=" + panelEmpty +
                  " bangunan=" + placed +
                  " wilayah=" + regionsBefore + "->" + regionsAfter +
                  " rekrut=" + hiredMarco + "/" + hiredLucia +
                  " cuciReign1=$" + laundered1 +
                  " hariReign1=" + reignDays1 +
                  " catatan1=" + entries1 + " " + entry1Name +
                  " hari=" + entry1Days +
                  " cuci=$" + entry1Laundered +
                  " wilayah=" + entry1Regions +
                  " sebab=" + entry1Cause +
                  " promosiMarco=" + promotedMarco +
                  " reign2=" + reign2 +
                  " catatan2=" + entries2 + " " + entry2Name +
                  " hari=" + entry2Days +
                  " cuci=$" + entry2Laundered +
                  " promosiLucia=" + promotedLucia +
                  " loadReign=" + loadReign +
                  " loadCatatan=" + loadEntries +
                  " legacySesudahSaveDihapus=" +
                  legacyAfterDeleteSave +
                  " panelFinal=" + panelFinal +
                  " saveAsliDipulihkan=" + (saveBackup != null) +
                  " legacyAsliDipulihkan=" +
                  (legacyBackup != null));
    }
}
