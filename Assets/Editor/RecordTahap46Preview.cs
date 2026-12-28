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
/// Satu rekaman preview TAHAP 46, 1280x720 30fps, ±26 detik:
/// tombol JEDA -> modal PENGATURAN (baris Kode Simpanan) ->
/// EKSPOR KODE (kode CTM1 Base64 GZip JSON tersalin ke
/// clipboard + tampil di kolom) -> keadaan diubah nyata
/// (CleanCash awal -> $12.345, DirtyCash $777, heat 25)
/// -> IMPOR KODE dari kolom (progres pulih persis, bangunan
/// dimuat ulang) -> kode rusak ditolak (save lokal utuh) ->
/// impor lagi dari clipboard (kolom kosong) -> bahasa
/// English (EXPORT/IMPORT CODE) -> ATUR ULANG + ekspor
/// terakhir -> save+load statistik ekspor/impor persisten
/// -> tutup & lanjut 1x.
/// Khusus rekaman (diungkap): modal $60.000, tutorial
/// dilewati, serangan rival mati, truk diparkir, save asli
/// + cadangan .bak + clipboard asli + PlayerPrefs
/// pengaturan asli + level kualitas + nilai aset URP asli
/// dipulihkan di akhir.
/// Batchmode: -executeMethod RecordTahap46Preview.Run
/// </summary>
public static class RecordTahap46Preview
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

        var rig = PreviewKit.Open("tahap46");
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
        // Diungkap: mulai dari bawaan bahasa Indonesia.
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
        branding.RefreshBranding();
        brandingUi.Refresh();
        // Save awal nyata agar status kode lokal tampil.
        saveManager.SaveGame("preview tahap46 awal");

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(new Vector3(-76f, 0f, 10f), 0f, 78f);
        rig.Iso.SnapToDesired();
        rig.Label.fontSize = 23;
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 34f);
        rig.Stats.fontSize = 18;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(16f, 2f);
        ledger.SetDayFraction(0.35f);

        int step = 0;
        bool pauseOk = false, modalOk = false, exportOk = false;
        bool changedOk = false, importOk = false;
        bool corruptOk = false, pasteOk = false;
        bool englishOk = false, persistOk = false, closeOk = false;
        string exportedCode = "";
        int cashAtExport = 0;
        string saveHashBeforeCorrupt = "";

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
                        Time.timeScale == 0f;
                    step = 1; break;
                case 1 when t >= 5.0f: // PENGATURAN + baris kode
                    settingsUi.PressOpenSettings();
                    modalOk = settingsUi.IsPanelOpen &&
                        settingsUi.TitleText == "PENGATURAN" &&
                        settingsUi.CodeInput != null &&
                        settingsUi.CodeStatusText.Contains("Save lokal");
                    step = 2; break;
                case 2 when t >= 7.4f: // EKSPOR KODE -> clipboard
                    cashAtExport = rig.Economy.CleanCash;
                    settingsUi.PressExportCode();
                    exportedCode = settingsUi.LastExportedCode;
                    bool decodeOk = SaveLoadManager
                        .TryDecodeSaveCode(exportedCode,
                            out string decodedJson, out _);
                    exportOk = exportedCode.StartsWith("CTM1.") &&
                        exportedCode.Length > 200 &&
                        GUIUtility.systemCopyBuffer == exportedCode &&
                        settingsUi.CodeInput.text == exportedCode &&
                        decodeOk && decodedJson.Contains("\"cleanCash\": " + cashAtExport) &&
                        saveManager.SaveCodeExportCount >= 1;
                    step = 3; break;
                case 3 when t >= 9.8f: // keadaan diubah nyata
                    rig.Economy.RestoreState(12345, 777, 25f);
                    changedOk = rig.Economy.CleanCash == 12345 &&
                        rig.Economy.DirtyCash == 777;
                    step = 4; break;
                case 4 when t >= 12.2f: // IMPOR dari kolom kode
                    settingsUi.PressImportCode();
                    lieutenantUi.CloseModal();
                    importOk = rig.Economy.CleanCash == cashAtExport &&
                        rig.Economy.DirtyCash == 0 &&
                        settingsUi.CodeStatusText
                            .Contains("Impor berhasil") &&
                        saveManager.SaveCodeImportCount >= 1;
                    saveHashBeforeCorrupt =
                        File.ReadAllText(savePath);
                    step = 5; break;
                case 5 when t >= 14.6f: // kode rusak ditolak
                    int cashBeforeCorrupt = rig.Economy.CleanCash;
                    settingsUi.CodeInput.text =
                        "CTM1.XXXXkode-rusakXXXX.12345678";
                    settingsUi.PressImportCode();
                    corruptOk = rig.Economy.CleanCash == cashBeforeCorrupt &&
                        settingsUi.CodeStatusText
                            .Contains("Impor gagal") &&
                        File.ReadAllText(savePath) ==
                            saveHashBeforeCorrupt;
                    step = 6; break;
                case 6 when t >= 17.0f: // impor dari clipboard
                    settingsUi.CodeInput.text = "";
                    GUIUtility.systemCopyBuffer = exportedCode;
                    settingsUi.PressImportCode();
                    lieutenantUi.CloseModal();
                    pasteOk = rig.Economy.CleanCash == cashAtExport &&
                        settingsUi.CodeStatusText
                            .Contains("Impor berhasil") &&
                        saveManager.SaveCodeImportCount >= 2;
                    step = 7; break;
                case 7 when t >= 19.4f: // bahasa English seketika
                    settingsUi.PressLanguage(1);
                    englishOk = settingsUi.TitleText == "SETTINGS" &&
                        settings.Localize("export_code") ==
                            "EXPORT CODE" &&
                        settings.Localize("import_code") ==
                            "IMPORT CODE";
                    step = 8; break;
                case 8 when t >= 21.8f: // reset + ekspor + persisten
                    settingsUi.PressReset();
                    settings.ApplyGraphics(force: true);
                    settingsUi.PressExportCode();
                    int cashFinal = rig.Economy.CleanCash;
                    int exports = saveManager.SaveCodeExportCount;
                    int imports = saveManager.SaveCodeImportCount;
                    saveManager.SaveGame("preview tahap46 akhir");
                    saveManager.LoadGame();
                    lieutenantUi.CloseModal();
                    persistOk = exports >= 2 && imports >= 2 &&
                        saveManager.SaveCodeExportCount == exports &&
                        saveManager.SaveCodeImportCount == imports &&
                        rig.Economy.CleanCash == cashFinal &&
                        !settings.IsEnglish;
                    settingsUi.Refresh();
                    step = 9; break;
                case 9 when t >= 24.2f: // tutup + lanjut 1x
                    settingsUi.PressCloseSettings();
                    settingsUi.PressResume();
                    closeOk = !settingsUi.IsPanelOpen &&
                        !settingsUi.IsPauseOpen &&
                        Time.timeScale == 1f;
                    step = 10; break;
            }

            rig.Label.text =
                step == 0 ? "TAHAP 46 — Kode Simpanan Base64" :
                step == 1 ? "Menu Jeda: waktu berhenti" :
                step == 2 ? "Modal PENGATURAN — baris Kode Simpanan" :
                step == 3 ? "EKSPOR KODE: tersalin ke clipboard" :
                step == 4 ? "Keadaan diubah: $12.345 (simulasi progres lain)" :
                step == 5 ? "IMPOR KODE: progres pulih persis dari kode" :
                step == 6 ? "Kode rusak ditolak — save lokal utuh" :
                step == 7 ? "Impor dari clipboard (kolom kosong)" :
                step == 8 ? "English: EXPORT CODE / IMPORT CODE" :
                step == 9 ? "Reset + ekspor lagi: statistik persisten" :
                             "Tutup — permainan lanjut 1x";
            rig.Stats.text =
                "CleanCash $" + rig.Economy.CleanCash.ToString("N0") +
                "  DirtyCash $" + rig.Economy.DirtyCash.ToString("N0") +
                "  Heat " + rig.Economy.GlobalHeat.ToString("F0") +
                "  PanjangKode " +
                (exportedCode.Length > 0
                    ? exportedCode.Length.ToString() : "-") +
                "  Ekspor " + saveManager.SaveCodeExportCount +
                "x  Impor " + saveManager.SaveCodeImportCount + "x" +
                "  Bahasa " + (settings.IsEnglish ? "EN" : "ID");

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
        if (bakBackup != null)
            File.WriteAllText(savePath + ".bak", bakBackup);
        else if (File.Exists(savePath + ".bak"))
            File.Delete(savePath + ".bak");
        GUIUtility.systemCopyBuffer = clipboardBackup ?? "";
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

        bool ok = step == 10 && placed == 3 &&
                  pauseOk && modalOk && exportOk && changedOk &&
                  importOk && corruptOk && pasteOk && englishOk &&
                  persistOk && closeOk;
        Debug.Log("RECORD_TAHAP46_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " jeda=" + pauseOk +
                  " modalKode=" + modalOk +
                  " eksporClipboard=" + exportOk +
                  " panjangKode=" + exportedCode.Length +
                  " keadaanDiubah=" + changedOk +
                  " imporPulih=" + importOk +
                  " kodeRusakDitolak=" + corruptOk +
                  " imporClipboard=" + pasteOk +
                  " english=" + englishOk +
                  " persisten=" + persistOk +
                  " tutup=" + closeOk +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
