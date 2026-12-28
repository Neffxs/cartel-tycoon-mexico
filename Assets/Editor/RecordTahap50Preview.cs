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
    /// Satu rekaman preview TAHAP 50, 1280x720 30fps, ±26 detik:
    /// panel PETA TAKTIS (info GameBalanceConfig.json) ->
    /// heatmap HEAT POLISI (tint wilayah + label skor) ->
    /// ARUS LOGISTIK (kendaraan+stok) -> KEMAKMURAN KOTA ->
    /// NORMAL (overlay hilang) -> edit file JSON nyata
    /// (Farm $777/1,0 dtk, suap $2.100/$900) + MUAT ULANG
    /// JSON menerapkan langsung -> bangun Farm baru seharga
    /// JSON -> pulihkan JSON asli + muat ulang -> save mode
    /// heat + ubah + load (mode pulih) -> English.
    /// Khusus rekaman (diungkap): modal $60.000, Heat 72,
    /// tutorial dilewati, serangan rival otomatis mati, truk
    /// diparkir di Valle, stok Farm diisi, save asli +
    /// cadangan .bak + clipboard + file JSON edit asli +
    /// PlayerPrefs + kualitas + URP dipulihkan akhir.
    /// Batchmode: -executeMethod RecordTahap50Preview.Run
    /// </summary>
public static class RecordTahap50Preview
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
        string balancePath = GameBalanceConfig.EditablePath;
        string balanceBackup = File.Exists(balancePath)
            ? File.ReadAllText(balancePath) : null;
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

        var rig = PreviewKit.Open("tahap50");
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

        // Demo diungkap: modal $60.000, Heat 72, tutorial dilewati.
        lieutenants.RestoreState(
            new System.Collections.Generic.List<int> { 0 },
            new System.Collections.Generic.Dictionary<int, BuildingBase>(),
            -1, 0, 0);
        lieutenants.ResetSkills();
        rig.Economy.RestoreState(60000, 0, 72f);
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
        branding.RefreshBranding();
        brandingUi.Refresh();
        saveManager.SaveGame("preview tahap50 awal");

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

        int step = 0;
        bool panelOk = false, heatOk = false, logistikOk = false;
        bool makmurOk = false, normalOk = false, jsonOk = false;
        bool bangunJsonOk = false, pulihJsonOk = false;
        bool persistOk = false, englishOk = false;
        int cashBeforeFarm = 0;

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
                                     rig.Economy.DirtyCash, 72f);

            switch (step)
            {
                case 0 when t >= 2.4f: // panel taktis + info JSON
                    tacticalUi.PressTacticalButton();
                    panelOk = tacticalUi.IsPanelOpen &&
                        tacticalUi.TitleText.Contains("PETA TAKTIS") &&
                        tacticalUi.BalanceText.Contains("Farm $500") &&
                        tacticalUi.BalanceText.Contains("$1500") &&
                        tactical.OverlayQuadCount == 10;
                    step = 1; break;
                case 1 when t >= 4.8f: // heatmap HEAT POLISI
                    tacticalUi.PressMode(1);
                    tacticalUi.ClosePanel();
                    heatOk = tactical.Mode ==
                            TacticalMapMode.PoliceHeat &&
                        tactical.OverlayVisible &&
                        tactical.ScoreOf(valle) > 0.5f &&
                        tactical.DetailOf(valle).Contains("HEAT");
                    step = 2; break;
                case 2 when t >= 7.2f: // ARUS LOGISTIK
                    tacticalUi.PressMode(2);
                    logistikOk = tactical.Mode ==
                            TacticalMapMode.LogisticsFlow &&
                        tactical.DetailOf(valle)
                            .Contains("KENDARAAN 3") &&
                        tactical.ScoreOf(valle) > 0.6f;
                    step = 3; break;
                case 3 when t >= 9.6f: // KEMAKMURAN KOTA
                    tacticalUi.PressMode(3);
                    makmurOk = tactical.Mode ==
                            TacticalMapMode.TownProsperity &&
                        tactical.OverlayVisible &&
                        tactical.DetailOf(valle)
                            .Contains("BISNIS LEGAL 2");
                    step = 4; break;
                case 4 when t >= 12.0f: // NORMAL: overlay hilang
                    tacticalUi.PressMode(0);
                    normalOk = tactical.Mode ==
                            TacticalMapMode.Normal &&
                        !tactical.OverlayVisible;
                    step = 5; break;
                case 5 when t >= 14.4f: // edit JSON + muat ulang
                {
                    string json = File.ReadAllText(balancePath);
                    json = json.Replace("\"buildCost\": 500",
                                        "\"buildCost\": 777");
                    json = json.Replace(
                        "\"productionIntervalSeconds\": 2.0,",
                        "\"productionIntervalSeconds\": 1.0,");
                    json = json.Replace(
                        "\"productionIntervalSeconds\": 2,",
                        "\"productionIntervalSeconds\": 1,");
                    json = json.Replace(
                        "\"officialBaseCost\": 1500",
                        "\"officialBaseCost\": 2100");
                    json = json.Replace(
                        "\"checkpointBaseCost\": 600",
                        "\"checkpointBaseCost\": 900");
                    File.WriteAllText(balancePath, json);
                    tacticalUi.OpenPanel();
                    tacticalUi.PressReloadBalance();
                    jsonOk =
                        GameBalanceConfig.Current
                            .EntryFor("Farm").buildCost == 777 &&
                        farm != null && farm.buildCost == 777 &&
                        Mathf.Approximately(
                            farm.productionInterval, 1f) &&
                        RivalCartelManager.BribeBaseCost == 2100 &&
                        PoliceCheckpointSystem.BribeBaseCost == 900 &&
                        tacticalUi.BalanceText.Contains("Farm $777");
                    step = 6; break;
                }
                case 6 when t >= 16.8f: // bangun Farm harga JSON
                    tacticalUi.ClosePanel();
                    cashBeforeFarm = rig.Economy.CleanCash;
                    bool okPlace = PlaceByName(rig, "Farm",
                        new Vector3(-68f, 0f, 38f));
                    bangunJsonOk = okPlace &&
                        cashBeforeFarm - rig.Economy.CleanCash == 777;
                    if (okPlace) placed++;
                    step = 7; break;
                case 7 when t >= 19.2f: // pulihkan JSON asli
                    if (balanceBackup != null)
                        File.WriteAllText(balancePath,
                                          balanceBackup);
                    tacticalUi.OpenPanel();
                    tacticalUi.PressReloadBalance();
                    pulihJsonOk =
                        GameBalanceConfig.Current
                            .EntryFor("Farm").buildCost == 500 &&
                        farm != null && farm.buildCost == 500 &&
                        RivalCartelManager.BribeBaseCost == 1500 &&
                        tacticalUi.BalanceText.Contains("Farm $500");
                    step = 8; break;
                case 8 when t >= 21.6f: // save mode heat + load
                {
                    tacticalUi.PressMode(1);
                    tacticalUi.ClosePanel();
                    int savedSwitches = tactical.ModeSwitches;
                    int savedReloads =
                        GameBalanceConfig.ReloadCount;
                    saveManager.SaveGame("preview tahap50 taktis");
                    tactical.SetMode(TacticalMapMode.Normal);
                    saveManager.LoadGame();
                    lieutenantUi.CloseModal();
                    persistOk = tactical.Mode ==
                            TacticalMapMode.PoliceHeat &&
                        tactical.OverlayVisible &&
                        tactical.ModeSwitches == savedSwitches &&
                        GameBalanceConfig.ReloadCount ==
                            savedReloads;
                    step = 9; break;
                }
                case 9 when t >= 24.0f: // English
                    settingsUi.PressLanguage(1);
                    tacticalUi.OpenPanel();
                    tacticalUi.Refresh();
                    englishOk = settings.IsEnglish &&
                        tacticalUi.TitleText
                            .Contains("TACTICAL MAP") &&
                        tacticalUi.LegendText
                            .Contains("green safe");
                    step = 10; break;
            }

            if (farm == null)
                foreach (var b in rig.Economy.Buildings)
                    if (b is ProductionBuilding p &&
                        b.buildingName == "Farm") { farm = p; break; }
            rig.Label.text =
                step == 0 ? "TAHAP 50 — Tombol PETA TAKTIS di HUD" :
                step == 1 ? "Panel taktis: mode heatmap + GameBalanceConfig.json" :
                step == 2 ? "HEATMAP HEAT POLISI: tint wilayah + skor" :
                step == 3 ? "ARUS LOGISTIK: kendaraan + stok per wilayah" :
                step == 4 ? "KEMAKMURAN KOTA: kota netral + bisnis legal" :
                step == 5 ? "NORMAL: overlay hilang, peta utuh" :
                step == 6 ? "JSON diedit + MUAT ULANG: Farm $777, suap $2.100" :
                step == 7 ? "Farm baru dibangun seharga JSON $777" :
                step == 8 ? "JSON asli dipulihkan + muat ulang: Farm $500" :
                step == 9 ? "Save mode heat + load: mode pulih" :
                             "English: TACTICAL MAP";
            rig.Stats.text =
                "Mode " + tactical.Mode +
                " skorValle " + tactical.ScoreOf(valle)
                    .ToString("F2") +
                " (" + tactical.DetailOf(valle) + ")" +
                "  Farm $" + (farm != null ? farm.buildCost : -1) +
                " suap $" + RivalCartelManager.BribeBaseCost +
                " muatUlang " + GameBalanceConfig.ReloadCount + "x";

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
        if (balanceBackup != null)
            File.WriteAllText(balancePath, balanceBackup);
        else if (File.Exists(balancePath))
            File.Delete(balancePath);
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
                  panelOk && heatOk && logistikOk && makmurOk &&
                  normalOk && jsonOk && bangunJsonOk &&
                  pulihJsonOk && persistOk && englishOk;
        Debug.Log("RECORD_TAHAP50_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " panel=" + panelOk +
                  " heatmap=" + heatOk +
                  " logistik=" + logistikOk +
                  " kemakmuran=" + makmurOk +
                  " normal=" + normalOk +
                  " jsonEdit=" + jsonOk +
                  " bangunHargaJson=" + bangunJsonOk +
                  " jsonPulih=" + pulihJsonOk +
                  " persisten=" + persistOk +
                  " english=" + englishOk +
                  " mode=" + tactical.Mode +
                  " quad=" + tactical.OverlayQuadCount +
                  " skorValle=" + tactical.ScoreOf(valle)
                      .ToString("F2") +
                  " sumberJson=" + GameBalanceConfig.Source +
                  " saveAsliDipulihkan=" + (saveBackup != null) +
                  " jsonAsliDipulihkan=" +
                      (balanceBackup != null));
    }
}
