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
/// Satu rekaman preview TAHAP 49, 1280x720 30fps, ±26 detik:
/// transaksi besar nyata +$25.000 (tas uang & teks melayang
/// dari pool) -> buka KORAN (headline transaksi) -> tab
/// TRANSAKSI -> tutup, RAID POLISI nyata (ledakan +
/// proyektil tracer dari pool, tercatat di koran) ->
/// SERANGAN RIVAL nyata (efek pool dipakai ulang, entri
/// pertempuran) -> koran tab PERTEMPURAN -> tab RAID ->
/// stress pool (20 proyektil + 8 ledakan + tas + teks,
/// Created tidak bertambah = zero-GC) -> koran SEMUA +
/// statistik pool -> save + ubah + load (koran & statistik
/// pool pulih) -> English.
/// Khusus rekaman (diungkap): modal $60.000, tutorial
/// dilewati, serangan rival otomatis mati (serangan demo
/// dipicu manual), truk diparkir, save asli + cadangan
/// .bak + clipboard asli + PlayerPrefs pengaturan asli +
/// level kualitas + nilai aset URP asli dipulihkan akhir.
/// Batchmode: -executeMethod RecordTahap49Preview.Run
/// </summary>
public static class RecordTahap49Preview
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

        var rig = PreviewKit.Open("tahap49");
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
        history.ResetHistory();
        pool.ResetPools();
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
        saveManager.SaveGame("preview tahap49 awal");

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(new Vector3(-86f, 0f, 20f), 0f, 40f);
        rig.Iso.SnapToDesired();
        rig.Label.fontSize = 23;
        rig.Label.rectTransform.anchoredPosition = new Vector2(412f, 196f);
        rig.Stats.fontSize = 16;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(412f, 168f);
        ledger.SetDayFraction(0.35f);

        int step = 0;
        bool transaksiOk = false, koranOk = false, tabTransaksiOk = false;
        bool raidOk = false, rivalOk = false, tabBattleOk = false;
        bool tabRaidOk = false, stressOk = false, semuaOk = false;
        bool persistOk = false, englishOk = false;
        int createdAwal = pool.TotalCreated;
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
                case 0 when t >= 2.4f: // transaksi besar nyata
                    rig.Economy.AddCleanCash(25000);
                    Vector3 lp = laundromat != null
                        ? laundromat.transform.position
                        : new Vector3(-68f, 0f, 18f);
                    for (int b = 0; b < 5; b++)
                        pool.SpawnCashBag(lp + new Vector3(
                            -8f + b * 4f, 3.2f, -9f), 7f);
                    pool.SpawnFloatingText(lp + new Vector3(0f, 9f, -9f),
                        "+$25,000", new Color(0.45f, 1f, 0.50f), 3.2f);
                    transaksiOk =
                        history.CountOf(
                            EventHistoryCategory.Transaction) >= 1 &&
                        pool.CashBags.ActiveCount == 5 &&
                        pool.FloatingTexts.ActiveCount >= 1;
                    step = 1; break;
                case 1 when t >= 4.8f: // buka KORAN
                    historyUi.PressNewspaperButton();
                    koranOk = historyUi.IsPanelOpen &&
                        historyUi.VisibleEntryCount >= 1 &&
                        historyUi.HeadlineText.Contains("TRANSAKSI") &&
                        history.NewspaperOpens >= 1;
                    step = 2; break;
                case 2 when t >= 7.2f: // tab TRANSAKSI
                    historyUi.PressCategory(0);
                    tabTransaksiOk =
                        historyUi.VisibleEntryCount >= 1 &&
                        historyUi.VisibleEntryCount ==
                            history.CountOf(
                                EventHistoryCategory.Transaction);
                    step = 3; break;
                case 3 when t >= 9.6f: // tutup + RAID nyata
                    historyUi.ClosePanel();
                    rig.Economy.AddHeat(200f);
                    raidOk = rig.Economy.RaidSecondsRemaining > 0f &&
                        history.CountOf(
                            EventHistoryCategory.Raid) >= 1 &&
                        pool.Explosions.ActiveCount >= 1 &&
                        pool.Projectiles.ActiveCount >= 6;
                    step = 4; break;
                case 4 when t >= 12.0f: // SERANGAN RIVAL nyata
                    bool started = laundromat != null &&
                        rival.TriggerAttack(laundromat);
                    rivalUi.Refresh();
                    history.Tick(0.01f);
                    // Rentetan kedua: objek pool dipakai ulang.
                    if (laundromat != null)
                        history.BattleEffects(
                            laundromat.transform.position,
                            "PERTAHANKAN!");
                    rivalOk = started && rival.AttackActive &&
                        history.CountOf(
                            EventHistoryCategory.Battle) >= 1 &&
                        pool.TotalReused > 0;
                    step = 5; break;
                case 5 when t >= 14.4f: // koran tab PERTEMPURAN
                    historyUi.OpenPanel();
                    historyUi.PressCategory(2);
                    tabBattleOk = historyUi.IsPanelOpen &&
                        historyUi.VisibleEntryCount >= 1 &&
                        historyUi.HeadlineText.Contains("RIVAL");
                    step = 6; break;
                case 6 when t >= 16.8f: // tab RAID
                    historyUi.PressCategory(1);
                    tabRaidOk = historyUi.VisibleEntryCount >= 1 &&
                        historyUi.HeadlineText.Contains("RAID");
                    step = 7; break;
                case 7 when t >= 19.2f: // stress pool zero-GC
                    historyUi.ClosePanel();
                    pool.DespawnAll();
                    Vector3 c = new Vector3(-86f, 4f, 14f);
                    for (int p = 0; p < 20; p++)
                    {
                        float a = p * 18f * Mathf.Deg2Rad;
                        pool.SpawnProjectile(
                            c + new Vector3(Mathf.Cos(a) * 26f, 3f,
                                            Mathf.Sin(a) * 26f),
                            c, 42f);
                    }
                    for (int e = 0; e < 8; e++)
                        pool.SpawnExplosion(c + new Vector3(
                            -21f + e * 6f, 1f, -6f), 1.1f);
                    for (int b = 0; b < 8; b++)
                        pool.SpawnCashBag(c + new Vector3(
                            -18f + b * 5f, 1f, 9f), 5f);
                    pool.SpawnFloatingText(c + new Vector3(0f, 8f, 0f),
                        "ZERO-GC!", new Color(1f, 0.85f, 0.35f), 3f);
                    stressOk = pool.TotalCreated == createdAwal &&
                        pool.TotalExpansions == 0 &&
                        pool.Projectiles.ActiveCount == 20 &&
                        pool.Explosions.ActiveCount == 8;
                    step = 8; break;
                case 8 when t >= 21.6f: // koran SEMUA + statistik
                    historyUi.OpenPanel();
                    historyUi.PressCategory(-1);
                    semuaOk = historyUi.VisibleEntryCount ==
                            history.Entries.Count &&
                        history.Entries.Count >= 3 &&
                        historyUi.FooterText.Contains("zero-GC");
                    step = 9; break;
                case 9 when t >= 24.0f: // save+ubah+load, English
                    int savedEntries = history.Entries.Count;
                    int savedTotal = history.TotalRecorded;
                    int savedReused = pool.TotalReused;
                    saveManager.SaveGame("preview tahap49 koran");
                    history.Record(EventHistoryCategory.World,
                        "Berita sisipan sesudah save",
                        "Entri ini harus hilang setelah load.", 0);
                    saveManager.LoadGame();
                    lieutenantUi.CloseModal();
                    historyUi.OpenPanel();
                    settingsUi.PressLanguage(1);
                    historyUi.Refresh();
                    persistOk =
                        history.Entries.Count == savedEntries &&
                        history.TotalRecorded == savedTotal &&
                        pool.TotalReused == savedReused;
                    englishOk = settings.IsEnglish &&
                        historyUi.TitleText.Contains("EVENT HISTORY");
                    step = 10; break;
            }

            rig.Label.text =
                step == 0 ? "TAHAP 49 — Tombol KORAN di HUD" :
                step == 1 ? "Transaksi +$25.000: tas uang & teks dari pool" :
                step == 2 ? "Koran EL DIARIO: headline transaksi besar" :
                step == 3 ? "Tab TRANSAKSI koran riwayat" :
                step == 4 ? "RAID POLISI! Ledakan + tracer dari pool" :
                step == 5 ? "SERANGAN RIVAL — efek pool dipakai ulang" :
                step == 6 ? "Koran tab PERTEMPURAN" :
                step == 7 ? "Koran tab RAID" :
                step == 8 ? "Stress pool: 20 proyektil + 8 ledakan, zero-GC" :
                step == 9 ? "Koran SEMUA + statistik pool" :
                             "Save+load pulih, English: EVENT HISTORY";
            rig.Stats.text =
                "Berita " + history.Entries.Count +
                " (transaksi " +
                history.CountOf(EventHistoryCategory.Transaction) +
                " raid " +
                history.CountOf(EventHistoryCategory.Raid) +
                " tempur " +
                history.CountOf(EventHistoryCategory.Battle) + ")" +
                "  Pool dibuat " + pool.TotalCreated +
                " dipakaiUlang " + pool.TotalReused +
                " aktif " + pool.TotalActive +
                " ekspansi " + pool.TotalExpansions;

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
            pool.Tick(dt);
            history.Tick(dt);
            historyUi.Tick(dt);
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
                  transaksiOk && koranOk && tabTransaksiOk &&
                  raidOk && rivalOk && tabBattleOk && tabRaidOk &&
                  stressOk && semuaOk && persistOk && englishOk;
        Debug.Log("RECORD_TAHAP49_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " transaksi=" + transaksiOk +
                  " koran=" + koranOk +
                  " tabTransaksi=" + tabTransaksiOk +
                  " raidPool=" + raidOk +
                  " rivalPool=" + rivalOk +
                  " tabPertempuran=" + tabBattleOk +
                  " tabRaid=" + tabRaidOk +
                  " stressZeroGc=" + stressOk +
                  " koranSemua=" + semuaOk +
                  " persisten=" + persistOk +
                  " english=" + englishOk +
                  " berita=" + history.Entries.Count +
                  " poolDibuat=" + pool.TotalCreated +
                  " poolDipakaiUlang=" + pool.TotalReused +
                  " poolSpawn=" + pool.TotalSpawned +
                  " poolEkspansi=" + pool.TotalExpansions +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
