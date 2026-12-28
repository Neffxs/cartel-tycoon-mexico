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
/// Satu rekaman preview TAHAP 48, 1280x720 30fps, ±26 detik:
/// tombol CODEX -> panel ensiklopedia (34 entri) -> filter
/// BANGUNAN -> cari "laundromat" (detail biaya/heat nyata)
/// -> kategori LETNAN + cari "hantu" (skill Hantu
/// Perbatasan) -> tutup, RAID POLISI nyata (heat 100),
/// banner aksi muncul -> KETUK banner, kamera meluncur
/// halus ke bangunan terpanas + cincin penanda -> tiba ->
/// SERANGAN RIVAL nyata, ketuk banner rival LAMA ->
/// kamera terbang ke target -> tiba -> save + ubah
/// pencarian + load (statistik Codex pulih) -> English.
/// Khusus rekaman (diungkap): modal $60.000, tutorial
/// dilewati, serangan rival otomatis mati (serangan demo
/// dipicu manual), truk diparkir, save asli + cadangan
/// .bak + clipboard asli + PlayerPrefs pengaturan asli +
/// level kualitas + nilai aset URP asli dipulihkan akhir.
/// Batchmode: -executeMethod RecordTahap48Preview.Run
/// </summary>
public static class RecordTahap48Preview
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

        var rig = PreviewKit.Open("tahap48");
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
        // Demo diungkap: modal $60.000, tutorial dilewati.
        lieutenants.RestoreState(
            new System.Collections.Generic.List<int> { 0 },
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
        saveManager.SaveGame("preview tahap48 awal");

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(new Vector3(-38f, 0f, -28f), 0f, 62f);
        rig.Iso.SnapToDesired();
        rig.Label.fontSize = 23;
        rig.Label.rectTransform.anchoredPosition = new Vector2(412f, 196f);
        rig.Stats.fontSize = 16;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(412f, 168f);
        ledger.SetDayFraction(0.35f);

        int step = 0;
        bool openOk = false, buildingOk = false, searchOk = false;
        bool skillOk = false, raidOk = false, flyOk = false;
        bool arriveOk = false, rivalOk = false, rivalArriveOk = false;
        bool persistOk = false, englishOk = false;
        Vector3 raidDestination = Vector3.zero;
        Vector3 rivalDestination = Vector3.zero;
        BuildingBase laundromat = null;
        foreach (var b in rig.Economy.Buildings)
            if (b != null && b.buildingName == "Laundromat" && b.IsPlaced)
                laundromat = b;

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
                case 0 when t >= 2.4f: // buka CODEX (semua entri)
                    codexUi.PressCodexButton();
                    openOk = codexUi.IsPanelOpen &&
                        codex.Entries.Count >= 30 &&
                        codexUi.VisibleEntryCount == codex.Entries.Count &&
                        codex.CodexOpens >= 1;
                    step = 1; break;
                case 1 when t >= 4.8f: // filter BANGUNAN
                    codexUi.PressCategory(0);
                    buildingOk = codexUi.VisibleEntryCount >= 10 &&
                        codexUi.VisibleEntryCount < codex.Entries.Count;
                    step = 2; break;
                case 2 when t >= 7.2f: // cari "laundromat"
                    codexUi.SetSearchText("laundromat");
                    searchOk = codexUi.VisibleEntryCount == 1 &&
                        codexUi.DetailTitle == "Laundromat" &&
                        codexUi.DetailText.Contains("Biaya bangun") &&
                        codex.CodexSearches >= 1;
                    step = 3; break;
                case 3 when t >= 9.6f: // LETNAN + cari "hantu"
                    codexUi.PressCategory(3);
                    codexUi.SetSearchText("hantu");
                    skillOk = codexUi.VisibleEntryCount >= 1 &&
                        codexUi.DetailTitle.Contains("Hantu Perbatasan") &&
                        codexUi.DetailText.Contains("anti-sergap");
                    step = 4; break;
                case 4 when t >= 12.0f: // tutup + RAID nyata
                    codexUi.ClosePanel();
                    rig.Economy.AddHeat(200f);
                    codex.Tick(0.01f);
                    codexUi.Tick(0.01f);
                    var alert = codex.CurrentAlert();
                    raidDestination = alert.position;
                    raidOk = rig.Economy.RaidSecondsRemaining > 0f &&
                        alert.valid && alert.kind == "raid" &&
                        codexUi.IsAlertVisible &&
                        codexUi.AlertText.Contains("KETUK KE LOKASI");
                    step = 5; break;
                case 5 when t >= 14.4f: // KETUK banner aksi
                    bool tapped = codexUi.PressAlertBanner();
                    flyOk = tapped && codex.IsFlying &&
                        codex.BannerTaps >= 1 &&
                        Vector3.Distance(codex.FlightDestination,
                                         raidDestination) < 2f &&
                        codex.MarkerVisible;
                    step = 6; break;
                case 6 when t >= 16.8f: // tiba di lokasi raid
                    Vector3 cur = rig.Iso.target; cur.y = 0f;
                    arriveOk = !codex.IsFlying &&
                        codex.CameraArrivals >= 1 &&
                        Vector3.Distance(cur, raidDestination) < 3f;
                    step = 7; break;
                case 7 when t >= 19.2f: // SERANGAN RIVAL nyata
                    bool started = laundromat != null &&
                        rival.TriggerAttack(laundromat);
                    rivalUi.Refresh();
                    codex.Tick(0.01f);
                    var rivalAlert = codex.CurrentAlert();
                    rivalDestination = rivalAlert.position;
                    // Ketuk banner rival LAMA (Button terpasang).
                    var rivalButton = rivalUi.BannerRoot != null
                        ? rivalUi.BannerRoot.GetComponent<
                            UnityEngine.UI.Button>() : null;
                    if (rivalButton != null)
                        rivalButton.onClick.Invoke();
                    rivalOk = started && rival.AttackActive &&
                        rivalAlert.valid &&
                        rivalAlert.kind == "rival" &&
                        rivalButton != null && codex.IsFlying &&
                        codex.BannerTaps >= 2;
                    step = 8; break;
                case 8 when t >= 21.6f: // tiba di target rival
                    Vector3 cur2 = rig.Iso.target; cur2.y = 0f;
                    rivalArriveOk = !codex.IsFlying &&
                        codex.CameraArrivals >= 2 &&
                        Vector3.Distance(cur2, rivalDestination) < 3f &&
                        codex.MarkerVisible;
                    step = 9; break;
                case 9 when t >= 24.0f: // save+ubah+load, English
                    int savedTaps = codex.BannerTaps;
                    int savedFlights = codex.CameraFlights;
                    int savedSearches = codex.CodexSearches;
                    saveManager.SaveGame("preview tahap48 codex");
                    codexUi.OpenPanel();
                    codexUi.SetSearchText("bintang");
                    saveManager.LoadGame();
                    lieutenantUi.CloseModal();
                    codexUi.OpenPanel();
                    settingsUi.PressLanguage(1);
                    codexUi.Refresh();
                    persistOk = codex.BannerTaps == savedTaps &&
                        codex.CameraFlights == savedFlights &&
                        codex.CodexSearches == savedSearches &&
                        codex.LastSearch == "hantu";
                    englishOk = settings.IsEnglish &&
                        codexUi.TitleText.Contains("ENCYCLOPEDIA");
                    step = 10; break;
            }

            rig.Label.text =
                step == 0 ? "TAHAP 48 — Tombol CODEX di HUD" :
                step == 1 ? "Cartel Codex: " + codex.Entries.Count + " entri ensiklopedia" :
                step == 2 ? "Filter BANGUNAN dari prefab nyata" :
                step == 3 ? "Cari 'laundromat': biaya & heat asli" :
                step == 4 ? "LETNAN + cari 'hantu': skill Smuggler T3" :
                step == 5 ? "RAID POLISI! Banner aksi bisa diketuk" :
                step == 6 ? "Kamera meluncur ke lokasi raid…" :
                step == 7 ? "Tiba! Cincin penanda di bangunan terpanas" :
                step == 8 ? "SERANGAN RIVAL — ketuk banner rival lama" :
                step == 9 ? "Kamera terbang ke Laundromat yang diserang" :
                             "Save+load pulih, English: ENCYCLOPEDIA";
            rig.Stats.text =
                "Entri " + codexUi.VisibleEntryCount + "/" +
                codex.Entries.Count +
                "  KetukBanner " + codex.BannerTaps +
                "  Terbang " + codex.CameraFlights +
                "  Tiba " + codex.CameraArrivals +
                "  Cari " + codex.CodexSearches + "x" +
                "  RaidSisa " +
                rig.Economy.RaidSecondsRemaining.ToString("F0") +
                " dtk  Rival " +
                (rival.AttackActive ? "MENYERANG" : "-") +
                "  Kamera (" +
                rig.Iso.target.x.ToString("F0") + "," +
                rig.Iso.target.z.ToString("F0") + ")";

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
            radio.Tick(dt);
            radioUi.Tick(dt);
            codex.Tick(dt);
            codexUi.Tick(dt);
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
                  openOk && buildingOk && searchOk && skillOk &&
                  raidOk && flyOk && arriveOk && rivalOk &&
                  rivalArriveOk && persistOk && englishOk;
        Debug.Log("RECORD_TAHAP48_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " bukaCodex=" + openOk +
                  " filterBangunan=" + buildingOk +
                  " cariLaundromat=" + searchOk +
                  " skillHantu=" + skillOk +
                  " raidBanner=" + raidOk +
                  " ketukTerbang=" + flyOk +
                  " tibaRaid=" + arriveOk +
                  " bannerRivalLama=" + rivalOk +
                  " tibaRival=" + rivalArriveOk +
                  " persisten=" + persistOk +
                  " english=" + englishOk +
                  " entri=" + codex.Entries.Count +
                  " ketuk=" + codex.BannerTaps +
                  " terbang=" + codex.CameraFlights +
                  " tiba=" + codex.CameraArrivals +
                  " bannerTerpasang=" + codex.AttachedBannerCount +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
