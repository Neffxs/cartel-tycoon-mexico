using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.Rendering.Universal;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
    /// Satu rekaman preview TAHAP 53, 1280x720 30fps, ±26 detik:
    /// panel BENCANA & VASSAL -> Lab kepanasan terbakar,
    /// Pos Pemadam memadamkan (semburan air, kerusakan
    /// ringan) -> kekeringan, farm diairi Menara Air
    /// (produksi tetap normal) -> gaji tertunda: moral
    /// anjlok, pekerja mogok (papan mogok, produksi
    /// berhenti) -> gaji+bonus dibayar, mogok berakhir ->
    /// kontrak kereta: 10 ProcessedGoods dimuat, kereta
    /// berangkat di rel -> rekrut geng vassal wilayah jauh
    /// -> upeti mingguan ditagih + kereta tiba dibayar
    /// uang kotor -> save/ubah/load (moral, statistik,
    /// vassal pulih) -> English.
    /// Khusus rekaman (diungkap): modal $120.000, Heat 25,
    /// tutorial dilewati, serangan rival otomatis mati, truk
    /// diparkir di Valle, stok gudang 20 ProcessedGoods,
    /// kebakaran & kekeringan dipaksa mulai, saldo sengaja
    /// dikosongkan sesaat agar gaji tertunda lalu dipulihkan
    /// untuk membayar gaji, upeti dipaksa jatuh tempo,
    /// save asli + cadangan .bak + clipboard + PlayerPrefs
    /// + kualitas + URP dipulihkan.
    /// Batchmode: -executeMethod RecordTahap53Preview.Run
    /// </summary>
public static class RecordTahap53Preview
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
        string bakBackup = File.Exists(savePath + ".bak")
            ? File.ReadAllText(savePath + ".bak") : null;
        string clipboardBackup = GUIUtility.systemCopyBuffer;
        // Cadangan pengaturan asli perangkat (dipulihkan akhir).
        string[] prefKeys = { "set_master", "vol_musik", "vol_sfx",
            "set_pan_sens", "set_zoom_sens", "set_quality",
            "set_language" };
        var prefBackup = new System.Collections.Generic
            .Dictionary<string, float>();
        var prefIntBackup = new System.Collections.Generic
            .Dictionary<string, int>();
        foreach (string key in prefKeys)
        {
            if (!PlayerPrefs.HasKey(key)) continue;
            if (key == "set_quality" || key == "set_language")
                prefIntBackup[key] = PlayerPrefs.GetInt(key);
            else prefBackup[key] = PlayerPrefs.GetFloat(key);
        }
        float listenerBackup = AudioListener.volume;
        int qualityBackup = QualitySettings.GetQualityLevel();
        var urpBackup = GraphicsSettings.currentRenderPipeline
            as UniversalRenderPipelineAsset;
        float renderScaleBackup = urpBackup != null
            ? urpBackup.renderScale : -1f;
        float shadowBackup = urpBackup != null
            ? urpBackup.shadowDistance : -1f;
        int msaaBackup = urpBackup != null
            ? urpBackup.msaaSampleCount : -1;

        var rig = PreviewKit.Open("tahap53");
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
        var rivalUi = Object.FindFirstObjectByType<RivalThreatUI>();
        rivalUi.Init(canvas);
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
        // Sesi gameplay dimulai (seperti Start di game nyata)
        // agar impor kode langsung memuat dunia.
        GameSession.PendingAction = GameSession.Pending.None;
        saveManager.BeginSession();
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
        // Tahap 45: pengaturan lengkap & bahasa.
        var settings = Object.FindFirstObjectByType<GameSettingsManager>();
        settings.Init();
        var settingsUi = Object.FindFirstObjectByType<SettingsUI>();
        settingsUi.Init(canvas);
        settingsUi.PressResume();
        // Tahap 47: radio Meksiko + widget HUD.
        var radio = Object.FindFirstObjectByType<MexicanRadioSystem>();
        radio.Init();
        radio.ResetRadio();
        var radioUi = Object.FindFirstObjectByType<MexicanRadioUI>();
        radioUi.Init(canvas);
        radioUi.Refresh();
        // Tahap 48: kamera aksi + Cartel Codex.
        var codex = Object.FindFirstObjectByType<ActionCameraCodexSystem>();
        codex.Init();
        codex.ResetCodex();
        var codexUi = Object.FindFirstObjectByType<CartelCodexUI>();
        codexUi.Init(canvas);
        codexUi.ClosePanel();
        codexUi.Refresh();
        // Tahap 49: object pooling zero-GC + koran riwayat.
        var pool = Object.FindFirstObjectByType<ObjectPoolManager>();
        pool.Init();
        pool.ResetPools();
        var history = Object.FindFirstObjectByType<EventHistorySystem>();
        history.Init();
        var historyUi = Object.FindFirstObjectByType<EventHistoryUI>();
        historyUi.Init(canvas);
        historyUi.ClosePanel();
        historyUi.Refresh();
        // Tahap 50: heatmap taktis + balancing JSON.
        var balance = Object.FindFirstObjectByType<GameBalanceManager>();
        balance.Init();
        var tactical =
            Object.FindFirstObjectByType<TacticalMapOverlaySystem>();
        tactical.Init();
        tactical.ResetTactical();
        var tacticalUi = Object.FindFirstObjectByType<TacticalMapUI>();
        tacticalUi.Init(canvas);
        tacticalUi.ClosePanel();
        tacticalUi.Refresh();
        // Tahap 51: ekspor global + garasi + kalender.
        var global = Object.FindFirstObjectByType<GlobalTradeSystem>();
        global.Init();
        global.ResetGlobalTrade();
        var globalUi = Object.FindFirstObjectByType<GlobalExportUI>();
        globalUi.Init(canvas);
        globalUi.ClosePanel();
        globalUi.Refresh();
        // Tahap 52: safe house + terowongan + agen ganda.
        var underground =
            Object.FindFirstObjectByType<UndergroundNetworkSystem>();
        underground.Init();
        underground.ResetUnderground();
        var undergroundUi =
            Object.FindFirstObjectByType<UndergroundUI>();
        undergroundUi.Init(canvas);
        undergroundUi.ClosePanel();
        undergroundUi.Refresh();
        // Tahap 53: bencana/moral/kereta/vassal.
        var disaster =
            Object.FindFirstObjectByType<DisasterMoraleVassalSystem>();
        disaster.Init();
        disaster.ResetDisasterMoraleVassal();
        var disasterUi =
            Object.FindFirstObjectByType<DisasterMoraleUI>();
        disasterUi.Init(canvas);
        disasterUi.ClosePanel();
        disasterUi.Refresh();

        // Demo diungkap: modal $120.000, Heat 25, tutorial dilewati.
        lieutenants.RestoreState(
            new System.Collections.Generic.List<int> { 0 },
            new System.Collections.Generic.Dictionary<int, BuildingBase>(),
            -1, 0, 0);
        lieutenants.ResetSkills();
        rig.Economy.RestoreState(120000, 0, 25f);
        rig.Economy.RestoreTerrorState(0f, 0);
        tutorial.ResetTutorial();
        tutorial.SkipTutorial();
        tutorialUi.Refresh();
        achievements.ResetAchievements();
        history.ResetHistory();
        pool.ResetPools();
        offline.ResetOffline();
        offlineUi.Refresh();
        dailyUi.Refresh();
        settings.ResetDefaults();
        settings.ApplyGraphics(force: true);
        analytics.SetSpeed(1);
        settingsUi.Refresh();
        int placed = 0;
        // Baris depan: kereta (barat) -> Lab -> menara air,
        // agar kereta berjalan melintasi depan kamera dan
        // kebakaran Lab terlihat jelas. Baris belakang:
        // Farm -> pos pemadam -> gudang.
        if (PlaceByName(rig, "Freight Station",
                        new Vector3(-104f, 0f, 18f))) placed++;
        if (PlaceByName(rig, "Lab",
                        new Vector3(-86f, 0f, 18f))) placed++;
        if (PlaceByName(rig, "Water Tower",
                        new Vector3(-68f, 0f, 18f))) placed++;
        if (PlaceByName(rig, "Farm",
                        new Vector3(-104f, 0f, 38f))) placed++;
        if (PlaceByName(rig, "Fire Station",
                        new Vector3(-86f, 0f, 38f))) placed++;
        if (PlaceByName(rig, "Warehouse",
                        new Vector3(-68f, 0f, 38f))) placed++;
        // Demo diungkap: stok gudang untuk kontrak kereta.
        foreach (var b in rig.Economy.Buildings)
        {
            if (b is ProductionBuilding prod &&
                b.buildingName == "Farm")
                prod.RestoreStock(6, 0, 0);
            if (b is WarehouseBuilding ware)
                ware.RestoreStock(0, 20, 0);
        }
        branding.RefreshBranding();
        brandingUi.Refresh();
        saveManager.SaveGame("preview tahap53 awal");

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(new Vector3(-85f, 0f, 27f), 0f, 80f);
        rig.Iso.SnapToDesired();
        rig.Label.fontSize = 20;
        rig.Label.rectTransform.anchoredPosition = new Vector2(300f, 66f);
        rig.Label.rectTransform.sizeDelta = new Vector2(680f, 52f);
        rig.Label.horizontalOverflow = HorizontalWrapMode.Wrap;
        rig.Stats.fontSize = 14;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(300f, 30f);
        rig.Stats.rectTransform.sizeDelta = new Vector2(680f, 34f);
        rig.Stats.horizontalOverflow = HorizontalWrapMode.Wrap;
        ledger.SetDayFraction(0.35f);

        ProductionBuilding farm = null, lab = null;
        WarehouseBuilding warehouse = null;
        FireStationBuilding fireStation = null;
        WaterTowerBuilding waterTower = null;
        FreightStationBuilding freightStation = null;
        foreach (var b in rig.Economy.Buildings)
        {
            if (b is ProductionBuilding p && b.buildingName == "Farm")
                farm = p;
            if (b is ProductionBuilding p2 && b.buildingName == "Lab")
                lab = p2;
            if (b is WarehouseBuilding w) warehouse = w;
            if (b is FireStationBuilding fs) fireStation = fs;
            if (b is WaterTowerBuilding wt) waterTower = wt;
            if (b is FreightStationBuilding fr) freightStation = fr;
        }

        int step = 0;
        bool panelOk = false, fireOk = false, droughtOk = false;
        bool strikeOk = false, payOk = false, trainOk = false;
        bool vassalOk = false, tributeOk = false;
        bool trainArrivedOk = false;
        bool persistOk = false, englishOk = false;
        float labConditionBefore = lab != null
            ? lab.StructuralCondition : 0f;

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
            rig.Economy.RestoreState(rig.Economy.CleanCash,
                                     rig.Economy.DirtyCash, 25f);

            switch (step)
            {
                case 0 when t >= 2.4f: // panel bencana & vassal
                    disasterUi.PressDisasterButton();
                    panelOk = disasterUi.IsPanelOpen &&
                        disasterUi.TitleText.Contains("BENCANA") &&
                        disasterUi.DisasterText.Contains(
                            "Pos pemadam: 1") &&
                        disasterUi.DisasterText.Contains(
                            "Menara air: 1") &&
                        disasterUi.MoraleText.Contains(
                            "Moral pekerja 70") &&
                        disaster.FireStationCount == 1 &&
                        disaster.WaterTowerCount == 1 &&
                        disaster.FreightStationCount == 1;
                    step = 1; break;
                case 1 when t >= 4.8f: // Lab terbakar, dipadamkan
                    disasterUi.ClosePanel();
                    labConditionBefore = lab.StructuralCondition;
                    disaster.StartFire(lab);
                    fireOk = disaster.FireActive &&
                        disaster.FireContained &&
                        disaster.FireTargetName == "Lab" &&
                        !lab.IsPaused;
                    step = 2; break;
                case 2 when t >= 7.2f: // kekeringan, farm diairi
                    disaster.StartDrought();
                    droughtOk = disaster.DroughtActive &&
                        disaster.ProtectingWaterTower(farm) != null &&
                        disaster.ProductionMultiplier(farm) >= 0.99f &&
                        disaster.FireActive;
                    step = 3; break;
                case 3 when t >= 9.6f: // gaji tertunda -> mogok
                    // Demo diungkap: saldo dikosongkan sesaat.
                    rig.Economy.RestoreState(50,
                        rig.Economy.DirtyCash, 25f);
                    disaster.ProcessWageDue();
                    strikeOk = disaster.StrikeActive &&
                        disaster.Morale < 35f &&
                        farm.IsPaused && lab.IsPaused &&
                        disaster.WagesDelayed == 1 &&
                        disaster.WageArrears ==
                            disaster.DailyWageBill &&
                        disaster.DailyWageBill == 336;
                    step = 4; break;
                case 4 when t >= 12.0f: // gaji+bonus, mogok usai
                    // Demo diungkap: saldo dipulihkan.
                    rig.Economy.RestoreState(60000,
                        rig.Economy.DirtyCash, 25f);
                    disasterUi.OpenPanel();
                    disasterUi.PressPayWages();
                    disasterUi.PressBonus();
                    payOk = !disaster.StrikeActive &&
                        !farm.IsPaused && !lab.IsPaused &&
                        disaster.WageArrears == 0 &&
                        disaster.Morale >= 70f &&
                        disaster.TotalWagesPaid >= 336 &&
                        disaster.TotalBonusesPaid == 600 &&
                        disaster.FiresContained == 1 &&
                        labConditionBefore -
                            lab.StructuralCondition < 8f;
                    step = 5; break;
                case 5 when t >= 14.4f: // kontrak kereta
                    warehouse.RestoreStock(0, 20, 0); // stok pasti
                    disasterUi.PressTrainContract();
                    disasterUi.ClosePanel();
                    trainOk = disaster.TrainActive &&
                        disaster.TrainContracts == 1 &&
                        warehouse.StoredProcessed == 10;
                    step = 6; break;
                case 6 when t >= 16.8f: // rekrut vassal
                {
                    int cleanBefore = rig.Economy.CleanCash;
                    disasterUi.OpenPanel();
                    disasterUi.PressRecruitVassal();
                    vassalOk = disaster.VassalCount == 1 &&
                        cleanBefore - rig.Economy.CleanCash == 8000 &&
                        disaster.TributeAmount > 0;
                    disasterUi.ClosePanel();
                    step = 7; break;
                }
                case 7 when t >= 19.2f: // tagih upeti mingguan
                {
                    disaster.ForceTributeDue(); // demo diungkap
                    int dirtyBefore = rig.Economy.DirtyCash;
                    int amount = disaster.TributeAmount;
                    disasterUi.OpenPanel();
                    disasterUi.PressCollectTribute();
                    tributeOk = amount > 0 &&
                        disaster.TotalTributeCollected == amount &&
                        rig.Economy.DirtyCash - dirtyBefore ==
                            amount &&
                        !disaster.TributeDue;
                    step = 8; break;
                }
                case 8 when t >= 21.6f: // kereta tiba + panel
                    trainArrivedOk = !disaster.TrainActive &&
                        disaster.TrainRevenue == 4500 &&
                        disaster.TrainUnitsShipped == 10;
                    disasterUi.Refresh();
                    step = 9; break;
                case 9 when t >= 24.0f: // save/ubah/load + English
                {
                    saveManager.SaveGame("preview tahap53 bencana");
                    disaster.ResetDisasterMoraleVassal();
                    saveManager.LoadGame();
                    lieutenantUi.CloseModal();
                    persistOk = disaster.VassalCount == 1 &&
                        disaster.TrainContracts == 1 &&
                        disaster.TrainRevenue == 4500 &&
                        disaster.FiresContained == 1 &&
                        disaster.DroughtsSeen == 1 &&
                        disaster.WagesDelayed == 1 &&
                        disaster.StrikesSeen == 1 &&
                        disaster.TotalTributeCollected > 0 &&
                        disaster.Morale >= 70f &&
                        !disaster.StrikeActive;
                    settingsUi.PressLanguage(1);
                    disasterUi.OpenPanel();
                    disasterUi.Refresh();
                    englishOk = settings.IsEnglish &&
                        disasterUi.TitleText.Contains(
                            "DISASTERS, MORALE") &&
                        disasterUi.DisasterText.Contains(
                            "Fire stations: 1");
                    step = 10; break;
                }
            }

            rig.Label.text =
                step == 0 ? "TAHAP 53 — Tombol BENCANA & VASSAL di HUD" :
                step == 1 ? "Panel: pemadam, menara air, moral, kereta, vassal" :
                step == 2 ? "Lab kepanasan terbakar — Pos Pemadam memadamkan" :
                step == 3 ? "Kekeringan: farm diairi Menara Air, produksi normal" :
                step == 4 ? "Gaji tertunda: moral anjlok, pekerja MOGOK" :
                step == 5 ? "Gaji + bonus dibayar: mogok berakhir" :
                step == 6 ? "Kontrak kereta: 10 barang dimuat, kereta berangkat" :
                step == 7 ? "Geng vassal wilayah jauh direkrut" :
                step == 8 ? "Upeti mingguan vassal ditagih" :
                step == 9 ? "Kereta tiba dibayar — panel bencana & vassal" :
                             "Save/load pulih + English: DISASTERS & VASSALS";
            rig.Stats.text =
                "Moral " + Mathf.RoundToInt(disaster.Morale) +
                (disaster.StrikeActive ? " MOGOK" : "") +
                "  pemadam " + disaster.FireStationCount +
                " air " + disaster.WaterTowerCount +
                " stasiun " + disaster.FreightStationCount +
                "  api " + disaster.FiresContained + "/" +
                disaster.FiresSeen +
                " kering " + disaster.DroughtsSeen +
                "  kereta " + disaster.TrainContracts +
                "x $" + disaster.TrainRevenue +
                "  vassal " + disaster.VassalCount +
                " upeti $" + disaster.TotalTributeCollected;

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
            rivalUi.Refresh();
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
            branding.Tick(dt);
            brandingUi.Tick(dt);
            offlineUi.Tick(dt);
            dailyUi.Tick(dt);
            settingsUi.Tick(dt);
            radio.Tick(dt);
            radioUi.Tick(dt);
            codex.Tick(dt);
            codexUi.Tick(dt);
            pool.Tick(dt);
            history.Tick(dt);
            historyUi.Tick(dt);
            tactical.Tick(dt);
            tacticalUi.Tick(dt);
            global.Tick(dt);
            globalUi.Tick(dt);
            underground.Tick(dt);
            undergroundUi.Tick(dt);
            disaster.Tick(dt);
            disasterUi.Tick(dt);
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
        if (bakBackup != null)
            File.WriteAllText(savePath + ".bak", bakBackup);
        else if (File.Exists(savePath + ".bak"))
            File.Delete(savePath + ".bak");
        GameBalanceConfig.ReloadAndApply(forceApply: true);
        GUIUtility.systemCopyBuffer = clipboardBackup ?? "";
        foreach (string key in prefKeys)
        {
            if (prefBackup.TryGetValue(key, out float fv))
                PlayerPrefs.SetFloat(key, fv);
            else if (prefIntBackup.TryGetValue(key, out int iv))
                PlayerPrefs.SetInt(key, iv);
            else PlayerPrefs.DeleteKey(key);
        }
        PlayerPrefs.Save();
        AudioListener.volume = listenerBackup;
        QualitySettings.SetQualityLevel(qualityBackup, true);
        if (urpBackup != null)
        {
            urpBackup.renderScale = renderScaleBackup;
            urpBackup.shadowDistance = shadowBackup;
            urpBackup.msaaSampleCount = msaaBackup;
        }
        Time.timeScale = 1f;

        bool ok = step == 10 && placed == 6 &&
                  panelOk && fireOk && droughtOk && strikeOk &&
                  payOk && trainOk && vassalOk && tributeOk &&
                  trainArrivedOk && persistOk && englishOk;
        Debug.Log("RECORD_TAHAP53_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " panel=" + panelOk +
                  " kebakaran=" + fireOk +
                  " kekeringan=" + droughtOk +
                  " mogok=" + strikeOk +
                  " gajiBonus=" + payOk +
                  " kereta=" + trainOk +
                  " vassal=" + vassalOk +
                  " upeti=" + tributeOk +
                  " keretaTiba=" + trainArrivedOk +
                  " persisten=" + persistOk +
                  " english=" + englishOk +
                  " moral=" + Mathf.RoundToInt(disaster.Morale) +
                  " apiTertangani=" + disaster.FiresContained +
                  "/" + disaster.FiresSeen +
                  " hasilKereta=$" + disaster.TrainRevenue +
                  " upetiTotal=$" +
                  disaster.TotalTributeCollected +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
