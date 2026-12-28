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
/// Satu rekaman preview TAHAP 45, 1280x720 30fps, ±26 detik:
/// tombol JEDA -> Menu Jeda (waktu berhenti, pilihan
/// kecepatan 2x pemain tidak hilang) -> modal PENGATURAN
/// bahasa Indonesia -> slider Master/Musik/SFX + sensitivitas
/// geser/zoom digerakkan (AudioListener, volume audio, dan
/// kamera isometrik berubah nyata; geser kamera dibuktikan
/// lewat PanByScreenDelta) -> preset Grafis URP Rendah lalu
/// Tinggi (QualitySettings + renderScale/shadow/MSAA aset
/// URP berubah nyata) -> bahasa English seketika (judul,
/// baris, Menu Jeda berubah) -> LANJUTKAN (kecepatan 2x
/// pulih) -> save+load: semua pengaturan persisten ->
/// ATUR ULANG BAWAAN -> tutup & lanjut 1x.
/// Khusus rekaman (diungkap): modal $60.000, kecepatan awal
/// diset 2x untuk membuktikan jeda memulihkannya, preset
/// grafis diterapkan paksa di edit-mode lewat
/// ApplyGraphics(force) karena batchmode bukan play-mode
/// (di game nyata otomatis saat bermain), tutorial
/// dilewati, serangan rival mati, truk diparkir, save asli
/// + PlayerPrefs pengaturan asli + level kualitas + nilai
/// aset URP asli dipulihkan di akhir.
/// Batchmode: -executeMethod RecordTahap45Preview.Run
/// </summary>
public static class RecordTahap45Preview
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

        var rig = PreviewKit.Open("tahap45");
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
        // Tahap 45: pengaturan lengkap & bahasa.
        var settings = Object.FindFirstObjectByType<GameSettingsManager>();
        settings.Init();
        var settingsUi = Object.FindFirstObjectByType<SettingsUI>();
        settingsUi.Init(canvas);
        settingsUi.PressResume();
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
        dailyUi.Refresh();
        // Diungkap: mulai dari bawaan + kecepatan pilihan 2x
        // untuk membuktikan Menu Jeda memulihkannya persis.
        settings.ResetDefaults();
        settings.ApplyGraphics(force: true);
        analytics.SetSpeed(2);
        settingsUi.Refresh();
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
        bool pauseOk = false, modalOk = false, sliderOk = false;
        bool panOk = false, lowOk = false, highOk = false;
        bool englishOk = false, resumeOk = false;
        bool persistOk = false, resetOk = false, closeOk = false;
        float panMoved = 0f;
        string titleId = "", titleEn = "";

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
                case 0 when t >= 2.6f: // tombol JEDA -> Menu Jeda
                    settingsUi.PressToggle();
                    pauseOk = settingsUi.IsPauseOpen &&
                        analytics.IsMenuPaused &&
                        Time.timeScale == 0f &&
                        analytics.SelectedSpeed == 2;
                    step = 1; break;
                case 1 when t >= 5.0f: // PENGATURAN (Indonesia)
                    settingsUi.PressOpenSettings();
                    titleId = settingsUi.TitleText;
                    modalOk = settingsUi.IsPanelOpen &&
                        titleId == "PENGATURAN" &&
                        settings.Language ==
                            GameSettingsManager.GameLanguage
                                .Indonesian;
                    step = 2; break;
                case 2 when t >= 7.4f: // gerakkan 5 slider
                    settingsUi.SetMasterSlider(0.6f);
                    settingsUi.SetMusicSlider(0.4f);
                    settingsUi.SetSfxSlider(0.5f);
                    settingsUi.SetPanSlider(1.6f);
                    settingsUi.SetZoomSlider(0.6f);
                    sliderOk =
                        Mathf.Abs(AudioListener.volume - 0.6f) < 0.01f &&
                        Mathf.Abs(GameAudioManager.MusicVolume - 0.4f) < 0.01f &&
                        Mathf.Abs(GameAudioManager.SfxVolume - 0.5f) < 0.01f &&
                        Mathf.Abs(rig.Iso.panSensitivity - 1.6f) < 0.01f &&
                        Mathf.Abs(rig.Iso.zoomSensitivity - 0.6f) < 0.01f;
                    // Bukti geser nyata: 100px pada sens 1,6x.
                    rig.Iso.SetDesired(new Vector3(-76f, 0f, 10f),
                                       0f, 78f);
                    Vector3 before = rig.Iso.DesiredTarget;
                    rig.Iso.PanByScreenDelta(new Vector2(100f, 0f));
                    panMoved = Vector3.Distance(before,
                        rig.Iso.DesiredTarget);
                    rig.Iso.SetDesired(new Vector3(-76f, 0f, 10f),
                                       0f, 78f);
                    panOk = panMoved > 5f;
                    step = 3; break;
                case 3 when t >= 9.8f: // Grafis Rendah (URP nyata)
                    settingsUi.PressQuality(0);
                    settings.ApplyGraphics(force: true);
                    settingsUi.Refresh();
                    lowOk = settings.Quality ==
                            GameSettingsManager.GraphicsPreset.Low &&
                        settings.AppliedQualityName == "Low" &&
                        Mathf.Abs(settings.AppliedRenderScale - 0.70f) < 0.01f &&
                        settings.AppliedShadowDistance == 80f &&
                        settings.AppliedMsaa == 1;
                    step = 4; break;
                case 4 when t >= 12.2f: // Grafis Tinggi
                    settingsUi.PressQuality(2);
                    settings.ApplyGraphics(force: true);
                    settingsUi.Refresh();
                    highOk = settings.Quality ==
                            GameSettingsManager.GraphicsPreset.High &&
                        settings.AppliedQualityName == "High" &&
                        Mathf.Abs(settings.AppliedRenderScale - 1.00f) < 0.01f &&
                        settings.AppliedShadowDistance == 220f &&
                        settings.AppliedMsaa == 4;
                    step = 5; break;
                case 5 when t >= 14.6f: // bahasa English seketika
                    settingsUi.PressLanguage(1);
                    titleEn = settingsUi.TitleText;
                    englishOk = titleEn == "SETTINGS" &&
                        settings.IsEnglish &&
                        settings.Localize("pause") == "PAUSE" &&
                        settingsUi.InfoText.Contains("English");
                    step = 6; break;
                case 6 when t >= 17.0f: // tutup -> Menu Jeda EN
                    settingsUi.PressCloseSettings();
                    step = 7; break;
                case 7 when t >= 18.4f: // RESUME: kecepatan 2x pulih
                    settingsUi.PressResume();
                    resumeOk = !settingsUi.IsPauseOpen &&
                        !settingsUi.IsPanelOpen &&
                        !analytics.IsMenuPaused &&
                        Time.timeScale == 2f;
                    analytics.SetSpeed(1);
                    step = 8; break;
                case 8 when t >= 19.8f: // save+load persisten
                    saveManager.SaveGame("preview tahap45");
                    saveManager.LoadGame();
                    lieutenantUi.CloseModal();
                    settings.ApplyGraphics(force: true);
                    settingsUi.OpenPause();
                    settingsUi.PressOpenSettings();
                    persistOk =
                        Mathf.Abs(settings.MasterVolume - 0.6f) < 0.01f &&
                        Mathf.Abs(settings.PanSensitivity - 1.6f) < 0.01f &&
                        Mathf.Abs(settings.ZoomSensitivity - 0.6f) < 0.01f &&
                        settings.Quality ==
                            GameSettingsManager.GraphicsPreset.High &&
                        settings.IsEnglish &&
                        settingsUi.TitleText == "SETTINGS";
                    step = 9; break;
                case 9 when t >= 22.4f: // atur ulang bawaan
                    settingsUi.PressReset();
                    settings.ApplyGraphics(force: true);
                    settingsUi.Refresh();
                    resetOk =
                        Mathf.Abs(settings.MasterVolume - 1f) < 0.01f &&
                        Mathf.Abs(settings.PanSensitivity - 1f) < 0.01f &&
                        settings.Quality ==
                            GameSettingsManager.GraphicsPreset.Medium &&
                        !settings.IsEnglish &&
                        settingsUi.TitleText == "PENGATURAN" &&
                        Mathf.Abs(settings.AppliedRenderScale - 0.85f) < 0.01f;
                    step = 10; break;
                case 10 when t >= 24.2f: // tutup + lanjut 1x
                    settingsUi.PressCloseSettings();
                    settingsUi.PressResume();
                    closeOk = !settingsUi.IsPanelOpen &&
                        !settingsUi.IsPauseOpen &&
                        Time.timeScale == 1f;
                    step = 11; break;
            }

            rig.Label.text =
                step == 0 ? "TAHAP 45 — Tombol JEDA di HUD" :
                step == 1 ? "Menu Jeda: waktu berhenti (pilihan 2x aman)" :
                step == 2 ? "Modal PENGATURAN — Bahasa Indonesia" :
                step == 3 ? "Slider digerakkan: volume + sensitivitas nyata" :
                step == 4 ? "Grafis URP Rendah: renderScale 0,70 MSAA 1x" :
                step == 5 ? "Grafis URP Tinggi: renderScale 1,00 MSAA 4x" :
                step == 6 ? "Language switched instantly: SETTINGS" :
                step == 7 ? "Back to PAUSED menu (English)" :
                step == 8 ? "RESUME: kecepatan pilihan 2x pulih" :
                step == 9 ? "Save+load: pengaturan persisten (EN, Tinggi)" :
                step == 10 ? "ATUR ULANG BAWAAN: Indonesia, Sedang" :
                             "Tutup — permainan lanjut 1x";
            rig.Stats.text =
                "Master " + Mathf.RoundToInt(settings.MasterVolume * 100f) +
                "%  Musik " + Mathf.RoundToInt(settings.MusicVolume * 100f) +
                "%  SFX " + Mathf.RoundToInt(settings.SfxVolume * 100f) +
                "%  Geser " + settings.PanSensitivity.ToString("F2") +
                "x  Zoom " + settings.ZoomSensitivity.ToString("F2") +
                "x  Grafis " + settings.Quality +
                "  Bahasa " + (settings.IsEnglish ? "EN" : "ID") +
                "  timeScale " + Time.timeScale.ToString("F0") + "x";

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
            settingsUi.Tick(dt);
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
        // Pulihkan pengaturan asli: PlayerPrefs, listener,
        // level kualitas, dan nilai aset URP (file proyek
        // tidak pernah disimpan dari perekaman ini).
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

        bool ok = step == 11 && placed == 3 &&
                  pauseOk && modalOk && sliderOk && panOk &&
                  lowOk && highOk && englishOk && resumeOk &&
                  persistOk && resetOk && closeOk;
        Debug.Log("RECORD_TAHAP45_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " jeda=" + pauseOk +
                  " modalID=\"" + titleId + "\"" +
                  " slider=" + sliderOk +
                  " geserKamera=" + panMoved.ToString("F1") + "u" +
                  " grafisRendah=" + lowOk +
                  " grafisTinggi=" + highOk +
                  " modalEN=\"" + titleEn + "\"" +
                  " resume2x=" + resumeOk +
                  " persisten=" + persistOk +
                  " resetBawaan=" + resetOk +
                  " tutup=" + closeOk +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
