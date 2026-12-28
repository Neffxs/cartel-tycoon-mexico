using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 44, 1280x720 30fps, ±26 detik:
/// panel MISI HARIAN hari ini (3 misi dari tanggal perangkat
/// + streak login hari 1) -> klaim hadiah login $500 nyata
/// -> progres nyata: laundering $12.500 lewat
/// EconomyAndHeatManager + suap pejabat 2x lewat
/// RivalCartelManager (Heat turun, CleanCash terbayar) ->
/// klaim 3 hadiah misi (CleanCash + XP letnan Marco naik
/// level) -> besok (simulasi tanggal): streak 2 + 3 misi
/// segar -> save+load: misi/streak persisten -> klaim login
/// hari 2 $750 -> bolong 3 hari: streak reset hari 1.
/// Khusus rekaman (diungkap): modal $60.000, DirtyCash/
/// Heat diisi manual, Marco direkrut, event pengiriman
/// selesai disimulasikan 8x lewat NotifyDeliveryCompleted
/// (hook truk kurir nyata ada di CourierVehicle.DoDropoff,
/// truk diparkir), cooldown suap dipercepat 61 detik,
/// tanggal besok/bolong disimulasikan lewat parameter
/// CheckDateRollover (jam sistem TIDAK diubah), tutorial
/// dilewati, serangan rival mati, save asli dipulihkan.
/// Batchmode: -executeMethod RecordTahap44Preview.Run
/// </summary>
public static class RecordTahap44Preview
{
    const float Duration = 26f;
    static readonly Vector3 Valle = new Vector3(-86f, 0f, 4f);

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

        var rig = PreviewKit.Open("tahap44");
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

        // Tahap 42: branding nama, emblem & warna armada.
        var branding = Object.FindFirstObjectByType<CartelBrandingSystem>();
        branding.Init();
        var brandingUi = Object.FindFirstObjectByType<CartelBrandingUI>();
        brandingUi.Init(canvas);
        brandingUi.ClosePanel();
        // Tahap 43: pendapatan offline & laporan Welcome Back.
        var offline = Object.FindFirstObjectByType<OfflineEarningsManager>();
        offline.Init();
        var offlineUi = Object.FindFirstObjectByType<OfflineEarningsUI>();
        offlineUi.Init(canvas);
        offlineUi.ClosePanel();
        // Tahap 44: misi harian & login beruntun.
        var daily = Object.FindFirstObjectByType<DailyQuestManager>();
        daily.Init();
        var dailyUi = Object.FindFirstObjectByType<DailyQuestUI>();
        dailyUi.Init(canvas);
        dailyUi.ClosePanel();
        // Demo diungkap: modal $60.000, tutorial dilewati.
        lieutenants.RestoreState(new System.Collections.Generic.List<int>(),
            new System.Collections.Generic.Dictionary<int, BuildingBase>(),
            -1, 0, 0);
        lieutenants.ResetSkills();
        rig.Economy.RestoreState(60000, 0, 0f);
        rig.Economy.RestoreTerrorState(0f, 0);
        tutorial.ResetTutorial();
        tutorial.SkipTutorial();
        tutorialUi.Refresh();
        achievements.ResetAchievements();
        offline.ResetOffline();
        offlineUi.Refresh();
        daily.ResetDailyQuests();
        dailyUi.Refresh();
        // Diungkap: rekrut Marco sebagai penerima XP misi.
        bool hiredMarco = lieutenants.TryHire(0);
        int placed = 0;
        if (PlaceByName(rig, "Avocado Orchard",
                        new Vector3(-104f, 0f, 18f))) placed++;
        if (PlaceByName(rig, "Gas Station",
                        new Vector3(-86f, 0f, 18f))) placed++;
        if (PlaceByName(rig, "Laundromat",
                        new Vector3(-68f, 0f, 18f))) placed++;
        branding.RefreshBranding();
        brandingUi.Refresh();

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(new Vector3(-76f, 0f, 10f), 0f, 78f);
        rig.Iso.SnapToDesired();
        rig.Label.fontSize = 23;
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 34f);
        rig.Stats.fontSize = 18;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(16f, 2f);
        ledger.SetDayFraction(0.35f);

        int step = 0;
        bool panelOk = false, loginOk = false;
        bool progressOk = false, claimCashOk = false;
        bool claimXpOk = false, claimBribeOk = false;
        bool tomorrowOk = false, persistOk = false;
        bool login2Ok = false, resetOk = false;
        int loginClaimed = 0, cleanBeforeLogin = 0;
        int launderedClean = 0, bribesDone = 0;
        float heatBeforeBribe = 0f, heatAfterBribe = 0f;
        string questCashGranted = "", questXpGranted = "";
        string questBribeGranted = "";
        int marcoLevelBefore = 1, marcoLevelAfter = 1;
        float marcoXpAfter = 0f;
        int login2Claimed = 0;
        string todayKey = daily.QuestDate;
        System.DateTime today = System.DateTime.Now.Date;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            for (int c = 0; c < fleet.Couriers.Count; c++)
            {
                fleet.Couriers[c].ResetJob();
                fleet.Couriers[c].transform.position =
                    new Vector3(-98f + c * 11f, 0f, -2f);
                fleet.Couriers[c].transform.rotation =
                    Quaternion.Euler(0f, 90f, 0f);
            }
            foreach (var van in fleet.Vans)
            {
                van.ResetJob();
                van.transform.position = new Vector3(-76f, 0f, -2f);
                van.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            }
            ledger.SetDayFraction(0.35f);

            switch (step)
            {
                case 0 when t >= 2.6f: // buka panel misi hari ini
                    dailyUi.PressToggle();
                    panelOk = dailyUi.IsPanelOpen &&
                        daily.Quests.Count == 3 &&
                        daily.LoginStreak == 1 &&
                        daily.CanClaimLogin &&
                        daily.LoginRewardToday == 500 &&
                        daily.QuestDate == todayKey;
                    step = 1; break;
                case 1 when t >= 5.2f: // klaim hadiah login hari 1
                    cleanBeforeLogin = rig.Economy.CleanCash;
                    loginClaimed = dailyUi.PressClaimLogin();
                    loginOk = loginClaimed == 500 &&
                        rig.Economy.CleanCash >=
                            cleanBeforeLogin + 500 &&
                        !daily.CanClaimLogin &&
                        daily.TotalLoginRewardsClaimed == 1;
                    step = 2; break;
                case 2 when t >= 7.8f: // progres nyata 3 misi
                    // Diungkap: DirtyCash $20.000 + Heat 60.
                    rig.Economy.RestoreState(
                        rig.Economy.CleanCash, 20000, 60f);
                    int launderTarget = daily.Quests[1].target;
                    launderedClean = rig.Economy.LaunderMoney(
                        launderTarget, 0.8f, 2f);
                    heatBeforeBribe = rig.Economy.GlobalHeat;
                    for (int b = 0; b < daily.Quests[2].target; b++)
                    {
                        if (rival.TryBribe()) bribesDone++;
                        rival.Tick(61f); // percepat cooldown suap
                    }
                    heatAfterBribe = rig.Economy.GlobalHeat;
                    // Diungkap: event pengiriman selesai 8x
                    // (hook truk nyata di CourierVehicle).
                    for (int d = 0; d < daily.Quests[0].target; d++)
                        daily.NotifyDeliveryCompleted();
                    dailyUi.Refresh();
                    progressOk = launderedClean > 0 &&
                        bribesDone == daily.Quests[2].target &&
                        heatAfterBribe < heatBeforeBribe &&
                        daily.Quests[0].CanClaim &&
                        daily.Quests[1].CanClaim &&
                        daily.Quests[2].CanClaim &&
                        daily.ClaimableQuestCount == 3;
                    step = 3; break;
                case 3 when t >= 10.4f: // klaim misi pengiriman
                    int clean0 = rig.Economy.CleanCash;
                    questCashGranted = dailyUi.PressClaimQuest(0);
                    claimCashOk = questCashGranted != "" &&
                        daily.Quests[0].claimed &&
                        (daily.Quests[0].rewardCash == 0 ||
                         rig.Economy.CleanCash >= clean0 +
                             daily.Quests[0].rewardCash);
                    step = 4; break;
                case 4 when t >= 12.8f: // klaim misi laundering
                    marcoLevelBefore = lieutenants.LevelOf(0);
                    questXpGranted = dailyUi.PressClaimQuest(1);
                    marcoLevelAfter = lieutenants.LevelOf(0);
                    marcoXpAfter = lieutenants.ExperienceOf(0);
                    claimXpOk = questXpGranted != "" &&
                        daily.Quests[1].claimed &&
                        (daily.Quests[1].rewardXp == 0 ||
                         marcoLevelAfter > marcoLevelBefore ||
                         marcoXpAfter > 0f);
                    step = 5; break;
                case 5 when t >= 15.2f: // klaim misi suap
                    questBribeGranted = dailyUi.PressClaimQuest(2);
                    claimBribeOk = questBribeGranted != "" &&
                        daily.Quests[2].claimed &&
                        daily.TotalQuestsClaimed == 3;
                    step = 6; break;
                case 6 when t >= 17.4f: // tutup, lihat kota
                    dailyUi.ClosePanel();
                    step = 7; break;
                case 7 when t >= 18.8f: // besok: streak 2, misi segar
                    bool rolled = daily.CheckDateRollover(
                        today.AddDays(1));
                    dailyUi.OpenPanel();
                    tomorrowOk = rolled &&
                        daily.LoginStreak == 2 &&
                        daily.LoginRewardToday == 750 &&
                        daily.CanClaimLogin &&
                        daily.Quests.Count == 3 &&
                        daily.Quests[0].progress == 0 &&
                        !daily.Quests[0].claimed;
                    step = 8; break;
                case 8 when t >= 21.2f: // save+load lalu klaim login 2
                    saveManager.SaveGame("preview tahap44");
                    saveManager.LoadGame();
                    lieutenantUi.CloseModal();
                    dailyUi.OpenPanel();
                    persistOk = daily.LoginStreak == 2 &&
                        daily.CanClaimLogin &&
                        daily.TotalQuestsClaimed == 3 &&
                        daily.Quests.Count == 3;
                    login2Claimed = dailyUi.PressClaimLogin();
                    login2Ok = login2Claimed == 750 &&
                        daily.TotalLoginRewardsClaimed == 2;
                    step = 9; break;
                case 9 when t >= 23.6f: // bolong 3 hari: streak reset
                    bool rolled2 = daily.CheckDateRollover(
                        today.AddDays(4));
                    dailyUi.Refresh();
                    resetOk = rolled2 && daily.LoginStreak == 1 &&
                        daily.BestStreak == 2 &&
                        daily.CanClaimLogin &&
                        daily.LoginRewardToday == 500 &&
                        dailyUi.IsPanelOpen;
                    step = 10; break;
            }

            rig.Label.text =
                step == 0 ? "TAHAP 44 — Tombol MISI HARIAN: hadiah menunggu" :
                step == 1 ? "3 misi hari ini + streak login hari ke-1" :
                step == 2 ? "KLAIM LOGIN: $500 CleanCash masuk" :
                step == 3 ? "Progres nyata: cuci uang + suap + pengiriman" :
                step == 4 ? "Klaim hadiah misi pengiriman" :
                step == 5 ? "Klaim hadiah misi laundering (XP Marco)" :
                step == 6 ? "Klaim hadiah misi suap pejabat" :
                step == 7 ? "Semua misi hari ini beres!" :
                step == 8 ? "Besoknya: streak 2, 3 misi segar" :
                step == 9 ? "Save+load awet, klaim login hari 2 $750" :
                             "Bolong 3 hari: streak reset ke hari 1";
            rig.Stats.text =
                "Clean $" + rig.Economy.CleanCash.ToString("N0") +
                "  Heat " + rig.Economy.GlobalHeat.ToString("F1") +
                "  Streak " + daily.LoginStreak + " hari" +
                "  Misi diklaim " + daily.TotalQuestsClaimed +
                "  Login diklaim " +
                daily.TotalLoginRewardsClaimed +
                "  Marco Lv" + lieutenants.LevelOf(0);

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
            if (step >= 1) { lieutenantUi.CloseModal(); lieutenantUi.SuccessionRoot.SetActive(false); }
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

            branding.Tick(dt);
            brandingUi.Tick(dt);
            offlineUi.Tick(dt);
            dailyUi.Tick(dt);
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

        bool ok = step == 10 && placed == 3 && hiredMarco &&
                  panelOk && loginOk && progressOk &&
                  claimCashOk && claimXpOk && claimBribeOk &&
                  tomorrowOk && persistOk && login2Ok && resetOk;
        Debug.Log("RECORD_TAHAP44_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " marcoDirekrut=" + hiredMarco +
                  " tanggal=" + todayKey +
                  " panel=" + panelOk +
                  " login1=$" + loginClaimed +
                  " launderClean=$" + launderedClean +
                  " suap=" + bribesDone +
                  " heat=" + heatBeforeBribe.ToString("F1") +
                  "->" + heatAfterBribe.ToString("F1") +
                  " progres=" + progressOk +
                  " klaimKirim=\"" + questCashGranted + "\"" +
                  " klaimCuci=\"" + questXpGranted + "\"" +
                  " marcoLv=" + marcoLevelBefore + "->" +
                  marcoLevelAfter +
                  " klaimSuap=\"" + questBribeGranted + "\"" +
                  " besokStreak2=" + tomorrowOk +
                  " persisten=" + persistOk +
                  " login2=$" + login2Claimed +
                  " streakReset=" + resetOk +
                  " totalMisi=" + daily.TotalQuestsClaimed +
                  " totalLogin=" +
                  daily.TotalLoginRewardsClaimed +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
