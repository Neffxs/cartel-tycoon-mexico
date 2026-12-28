using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
    /// Satu rekaman preview TAHAP 51, 1280x720 30fps, ±26 detik:
    /// panel EKSPOR GLOBAL (3 pasar berkuota) -> pilih Eropa
    /// (x1,60) -> kiriman nyata ke Export Dock lolos
    /// checkpoint, hasil premium kuota masuk brankas ->
    /// Asia + demand pasar berfluktuasi -> garasi beli Lapis
    /// Baja (pelat muncul di truk) -> Mesin Cepat +
    /// Kompartemen Rahasia (spoiler/kotak, kapasitas naik)
    /// -> kalender maju ke April: AUDIT PAJAK 10% pendapatan
    /// Front Business dipotong -> September PANEN BOOM Farm
    /// x1,5 -> Desember audit ke-2 -> save/ubah/load (pasar,
    /// garasi, kalender pulih) -> English.
    /// Khusus rekaman (diungkap): modal $60.000, Heat 25,
    /// tutorial dilewati, serangan rival otomatis mati, truk
    /// diparkir di Valle, total pendapatan front demo
    /// $20.000, guliran inspeksi dipaksa lolos, hari
    /// kalender dimajukan mensimulasikan waktu berlalu,
    /// save asli + cadangan .bak + clipboard + PlayerPrefs
    /// + kualitas + URP dipulihkan akhir.
    /// Batchmode: -executeMethod RecordTahap51Preview.Run
    /// </summary>
public static class RecordTahap51Preview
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

        var rig = PreviewKit.Open("tahap51");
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

        // Demo diungkap: modal $60.000, Heat 25, tutorial dilewati.
        lieutenants.RestoreState(
            new System.Collections.Generic.List<int> { 0 },
            new System.Collections.Generic.Dictionary<int, BuildingBase>(),
            -1, 0, 0);
        lieutenants.ResetSkills();
        rig.Economy.RestoreState(60000, 0, 25f);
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
        if (PlaceByName(rig, "Avocado Orchard",
                        new Vector3(-104f, 0f, 18f))) placed++;
        if (PlaceByName(rig, "Gas Station",
                        new Vector3(-86f, 0f, 18f))) placed++;
        if (PlaceByName(rig, "Laundromat",
                        new Vector3(-68f, 0f, 18f))) placed++;
        if (PlaceByName(rig, "Farm",
                        new Vector3(-104f, 0f, 38f))) placed++;
        if (PlaceByName(rig, "Lab",
                        new Vector3(-86f, 0f, 38f))) placed++;
        if (PlaceByName(rig, "Export Dock",
                        new Vector3(-68f, 0f, 38f))) placed++;
        // Demo diungkap: pendapatan legal front $20.000 agar
        // audit pajak April memotong pajak nyata 10%.
        foreach (var b in rig.Economy.Buildings)
            if (b is FrontBusinessBuilding front)
                front.RestoreFrontTotals(
                    front.buildingName == "Avocado Orchard"
                        ? 12000 : 8000);
        branding.RefreshBranding();
        brandingUi.Refresh();
        saveManager.SaveGame("preview tahap51 awal");

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(new Vector3(-70f, 0f, 14f), 0f, 165f);
        rig.Iso.SnapToDesired();
        rig.Label.fontSize = 23;
        rig.Label.rectTransform.anchoredPosition = new Vector2(412f, 122f);
        rig.Stats.fontSize = 16;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(412f, 94f);
        ledger.SetDayFraction(0.35f);

        int valle = territory.RegionIndexAt(new Vector3(-86f, 0f, 18f));
        ProductionBuilding farm = null;
        foreach (var b in rig.Economy.Buildings)
            if (b is ProductionBuilding p && b.buildingName == "Farm")
                farm = p;
        if (farm != null) farm.RestoreStock(18, 0, 0); // stok demo
        ExportDock dock = null;
        foreach (var b in rig.Economy.Buildings)
            if (b is ExportDock e) dock = e;
        float farmIntervalAwal = farm != null
            ? farm.EffectiveInterval : -1f;
        int kapasitasAwal = fleet.Couriers.Count > 0
            ? fleet.Couriers[0].EffectiveCargoCapacity : -1;

        int step = 0;
        bool panelOk = false, eropaOk = false, eksporOk = false;
        bool asiaOk = false, bajaOk = false, garasiOk = false;
        bool auditOk = false, panenOk = false, desemberOk = false;
        bool persistOk = false, englishOk = false;
        int earnedEkspor = 0;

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
                case 0 when t >= 2.4f: // panel 3 pasar global
                    globalUi.PressGlobalButton();
                    panelOk = globalUi.IsPanelOpen &&
                        globalUi.TitleText.Contains("EKSPOR GLOBAL") &&
                        globalUi.MarketText.Contains("Amerika Utara") &&
                        globalUi.MarketText.Contains("40/40") &&
                        globalUi.CalendarText.Contains("Januari");
                    step = 1; break;
                case 1 when t >= 4.8f: // pilih Eropa x1,45 demand 1,10
                    globalUi.PressDestination(1);
                    eropaOk = global.Selected ==
                            GlobalDestination.Europe &&
                        global.CurrentPriceMultiplier > 1.55f &&
                        global.CurrentQuotaRemaining == 25 &&
                        global.CurrentCustomsPenalty == 5;
                    step = 2; break;
                case 2 when t >= 7.2f: // kiriman nyata ke Export Dock
                {
                    globalUi.ClosePanel();
                    int expected = dock != null
                        ? global.EarnedFor(5,
                              dock.EffectivePrice * 1.35f) : -1;
                    concealment.ForceNextRoll(10f); // demo: lolos
                    int seized = -1, earned = -1;
                    int sold = dock != null
                        ? dock.DeliverShipment(5, 92,
                              CoverKind.AutoParts,
                              out seized, out earned)
                        : -1;
                    earnedEkspor = earned;
                    eksporOk = sold == 5 && seized == 0 &&
                        earned == expected &&
                        earned > 5 * dock.EffectivePrice &&
                        global.QuotaRemainingOf(1) == 20 &&
                        dock.Vault.Stored == earned &&
                        global.ShippedOf(1) == 5;
                    step = 3; break;
                }
                case 3 when t >= 9.6f: // Asia + demand berfluktuasi
                    global.RefreshMarket(); // simulasi siklus pasar
                    globalUi.OpenPanel();
                    globalUi.PressDestination(2);
                    asiaOk = global.Selected ==
                            GlobalDestination.Asia &&
                        global.MarketCycles == 1 &&
                        !Mathf.Approximately(global.DemandOf(2), 0.90f) &&
                        global.CurrentQuotaRemaining == 16 &&
                        global.CurrentCustomsPenalty == 10;
                    step = 4; break;
                case 4 when t >= 12.0f: // beli Lapis Baja, lihat truk
                {
                    int cleanBefore = rig.Economy.CleanCash;
                    globalUi.PressUpgrade(0);
                    globalUi.ClosePanel();
                    rig.Iso.SetDesired(new Vector3(-92f, 0f, 0f),
                                       0f, 48f);
                    var truck0 = fleet.Couriers[0];
                    var plate = truck0.transform.Find(
                        "Tahap51GarasiVisual/PelatKiri");
                    bajaOk = global.ArmorLevel == 1 &&
                        cleanBefore - rig.Economy.CleanCash == 800 &&
                        Mathf.Approximately(
                            global.ArmorSeizureMultiplier, 0.85f) &&
                        plate != null && plate.gameObject.activeSelf;
                    step = 5; break;
                }
                case 5 when t >= 14.4f: // Mesin Cepat + Kompartemen
                {
                    globalUi.OpenPanel();
                    globalUi.PressUpgrade(1);
                    globalUi.PressUpgrade(2);
                    globalUi.ClosePanel();
                    var truck0 = fleet.Couriers[0];
                    var spoiler = truck0.transform.Find(
                        "Tahap51GarasiVisual/SpoilerCepat");
                    var box = truck0.transform.Find(
                        "Tahap51GarasiVisual/KompartemenBawah");
                    garasiOk = global.SpeedLevel == 1 &&
                        global.CompartmentLevel == 1 &&
                        Mathf.Approximately(
                            global.FleetSpeedMultiplier, 1.12f) &&
                        truck0.EffectiveCargoCapacity ==
                            kapasitasAwal + 2 &&
                        global.CompartmentRatingBonus == 7 &&
                        spoiler != null &&
                        spoiler.gameObject.activeSelf &&
                        box != null && box.gameObject.activeSelf;
                    step = 6; break;
                }
                case 6 when t >= 16.8f: // kalender -> April audit
                {
                    rig.Iso.SetDesired(new Vector3(-70f, 0f, 14f),
                                       0f, 165f);
                    int cleanBefore = rig.Economy.CleanCash;
                    global.AdvanceDays(9); // Jan -> April
                    globalUi.OpenPanel();
                    auditOk = global.Month == 4 &&
                        global.AuditsDone == 1 &&
                        global.LastAuditTax >= 2000 &&
                        cleanBefore - rig.Economy.CleanCash ==
                            global.LastAuditTax &&
                        global.TotalTaxPaid == global.LastAuditTax &&
                        global.QuotaRemainingOf(1) == 25 &&
                        globalUi.CalendarText.Contains("AUDIT PAJAK");
                    step = 7; break;
                }
                case 7 when t >= 19.2f: // kalender -> Sep panen boom
                    global.AdvanceDays(15); // April -> September
                    globalUi.Refresh();
                    panenOk = global.Month == 9 &&
                        global.HarvestBoomActive &&
                        global.HarvestBoomsSeen == 1 &&
                        farm != null &&
                        farm.EffectiveInterval <
                            farmIntervalAwal * 0.75f &&
                        globalUi.CalendarText.Contains("PANEN BOOM");
                    step = 8; break;
                case 8 when t >= 21.6f: // kalender -> Des audit ke-2
                    global.AdvanceDays(9); // Sep -> Desember
                    globalUi.Refresh();
                    desemberOk = global.Month == 12 &&
                        global.AuditsDone == 2 &&
                        !global.HarvestBoomActive &&
                        globalUi.CalendarText.Contains("Desember");
                    step = 9; break;
                case 9 when t >= 24.0f: // save/ubah/load + English
                {
                    saveManager.SaveGame("preview tahap51 global");
                    global.ResetGlobalTrade();
                    saveManager.LoadGame();
                    lieutenantUi.CloseModal();
                    persistOk =
                        global.Selected == GlobalDestination.Asia &&
                        global.ArmorLevel == 1 &&
                        global.SpeedLevel == 1 &&
                        global.CompartmentLevel == 1 &&
                        global.Month == 12 &&
                        global.AuditsDone == 2 &&
                        global.ShippedOf(1) == 5;
                    settingsUi.PressLanguage(1);
                    globalUi.OpenPanel();
                    globalUi.Refresh();
                    englishOk = settings.IsEnglish &&
                        globalUi.TitleText.Contains("GLOBAL EXPORT") &&
                        globalUi.CalendarText
                            .Contains("ANNUAL CALENDAR");
                    step = 10; break;
                }
            }

            if (farm == null)
                foreach (var b in rig.Economy.Buildings)
                    if (b is ProductionBuilding p &&
                        b.buildingName == "Farm") { farm = p; break; }
            rig.Label.text =
                step == 0 ? "TAHAP 51 — Tombol EKSPOR GLOBAL di HUD" :
                step == 1 ? "Panel: Amerika Utara / Eropa / Asia berkuota" :
                step == 2 ? "Eropa dipilih: harga x1,60, bea cukai -5 rating" :
                step == 3 ? "Kiriman 5 unit lolos: hasil premium masuk brankas dock" :
                step == 4 ? "Asia + permintaan pasar berfluktuasi" :
                step == 5 ? "Garasi: Lapis Baja Lv1 — pelat muncul di truk" :
                step == 6 ? "Mesin Cepat + Kompartemen Rahasia terpasang" :
                step == 7 ? "Kalender April: AUDIT PAJAK bisnis legal" :
                step == 8 ? "Kalender September: PANEN BOOM Farm x1,5" :
                step == 9 ? "Kalender Desember: audit pajak ke-2" :
                             "Save/load pulih + English: GLOBAL EXPORT";
            rig.Stats.text =
                "Pasar " + GlobalTradeSystem.DestinationName(
                    (int)global.Selected, false) +
                " x" + global.CurrentPriceMultiplier.ToString("F2") +
                " kuota " + global.CurrentQuotaRemaining +
                "  garasi B" + global.ArmorLevel +
                "/C" + global.SpeedLevel +
                "/R" + global.CompartmentLevel +
                "  " + global.CalendarText(false) +
                "  pajak $" + global.TotalTaxPaid.ToString("N0") +
                "  eksporEU $" + earnedEkspor;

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
                  panelOk && eropaOk && eksporOk && asiaOk &&
                  bajaOk && garasiOk && auditOk && panenOk &&
                  desemberOk && persistOk && englishOk;
        Debug.Log("RECORD_TAHAP51_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " panel=" + panelOk +
                  " eropa=" + eropaOk +
                  " eksporPremium=" + eksporOk +
                  " hasilEkspor=$" + earnedEkspor +
                  " asiaDemand=" + asiaOk +
                  " lapisBaja=" + bajaOk +
                  " garasi=" + garasiOk +
                  " auditApril=" + auditOk +
                  " panenBoom=" + panenOk +
                  " auditDesember=" + desemberOk +
                  " persisten=" + persistOk +
                  " english=" + englishOk +
                  " pasar=" + global.Selected +
                  " kalender=" + global.CalendarText(false) +
                  " pajakTotal=$" + global.TotalTaxPaid +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
