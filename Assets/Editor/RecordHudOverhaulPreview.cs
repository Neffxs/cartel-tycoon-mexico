using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Preview HUD OVERHAUL v7, 1280x720 30fps +-26 detik, SEKALI rekam:
/// PILIH CAPO tampil sendirian (tutorial menunggu) -> pilih Capo ->
/// TUTORIAL 1/5 muncul + drawer BANGUN terbuka -> MANAJEMEN ->
/// OPERASI -> LAPORAN -> menu PAUSE -> HUD bersih -> tap FARM
/// (onClick asli jalan, Pasang/Batal melayang).
/// Batchmode: -executeMethod RecordHudOverhaulPreview.Run
/// </summary>
public static class RecordHudOverhaulPreview
{
    const float Duration = 26f;

    public static void Run()
    {
        RoadNetwork.Clear();
        string savePath = SaveLoadManager.SavePath;
        string saveBackup = File.Exists(savePath)
            ? File.ReadAllText(savePath) : null;
        string bakBackup = File.Exists(savePath + ".bak")
            ? File.ReadAllText(savePath + ".bak") : null;
        var rig = PreviewKit.Open("hud-overhaul");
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
        // Tahap 54: drone/selam/media/suaka/jalanan/kurs.
        var endgame =
            Object.FindFirstObjectByType<EndgameSmugglingSystem>();
        endgame.Init();
        endgame.ResetEndgame();
        var endgameUi =
            Object.FindFirstObjectByType<EndgameUI>();
        endgameUi.Init(canvas);
        endgameUi.ClosePanel();
        endgameUi.Refresh();


        // Demo diungkap: modal cukup, 1 letnan direkrut agar
        // layar PILIH CAPO punya kandidat, tutorial AKTIF 1/5.
        lieutenants.RestoreState(
            new System.Collections.Generic.List<int> { 0 },
            new System.Collections.Generic.Dictionary<int, BuildingBase>(),
            -1, 0, 0);
        lieutenants.ResetSkills();
        rig.Economy.RestoreState(12500, 3400, 32f);
        rig.Economy.RestoreTerrorState(20f, 0);
        tutorial.ResetTutorial();
        storyUi.HideDialogue();
        if (storyUi.TrackerRoot != null)
            storyUi.TrackerRoot.SetActive(true);
        analytics.SetSpeed(1);

        // HUD OVERHAUL dibangun setelah semua UI existing Init,
        // persis urutan runtime (bootstrap menunggu 2 frame).
        var overhaulGo = new GameObject("HudOverhaulPreview");
        var overhaul = overhaulGo.AddComponent<HudOverhaul>();
        overhaul.BuildNow(canvas);
        overhaul.RefreshTopBar();

        // Label fase kecil di tengah atas, stats disembunyikan.
        rig.Stats.gameObject.SetActive(false);
        var labelRect = rig.Label.GetComponent<RectTransform>();
        labelRect.anchorMin = labelRect.anchorMax =
            new Vector2(0.5f, 0f);
        labelRect.pivot = new Vector2(0.5f, 0f);
        labelRect.anchoredPosition = new Vector2(0f, 268f);
        labelRect.sizeDelta = new Vector2(820f, 40f);
        rig.Label.fontSize = 25;
        rig.Label.alignment = TextAnchor.MiddleCenter;

        // Kamera isometrik Valle.
        rig.Iso.SetDesired(new Vector3(-86f, 0f, 4f), 45f, 90f);
        rig.Iso.StepSmoothing(1f);

        // PILIH CAPO membuka sendirian di awal.
        lieutenants.BeginSuccession(
            "Raid federal menangkap Don Alejandro!");
        lieutenantUi.ShowSuccession();
        overhaul.EnforceModalGate();
        tutorialUi.Refresh();
        overhaul.EnforceModalGate();
        bool capoAlone = lieutenantUi.IsSuccessionVisible &&
            !tutorialUi.IsCardVisible;
        bool tutorialAfterCapo = false;
        bool farmClicked = false;
        int step = 0;
        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        float dt = 1f / PreviewKit.Fps;
        for (int i = 0; i < frames; i++)
        {
            float t = i * dt;
            switch (step)
            {
                case 0 when t >= 3.6f: // pilih kandidat Capo
                {
                    var list = HudOverhaul.FindRecursive(
                        canvas.transform, "DaftarSuksesi");
                    Button candidate = null;
                    if (lieutenantUi.SuccessionRoot != null)
                        foreach (var b in lieutenantUi.SuccessionRoot
                            .GetComponentsInChildren<Button>(true))
                            if (b.name.StartsWith("Suksesi_"))
                                candidate = b;
                    if (candidate != null) candidate.onClick.Invoke();
                    overhaul.EnforceModalGate();
                    tutorialUi.ShowCard();
                    tutorialUi.Refresh();
                    tutorialAfterCapo =
                        !lieutenantUi.IsSuccessionVisible &&
                        tutorialUi.IsCardVisible;
                    step = 1; break;
                }
                case 1 when t >= 7.2f: // MANAJEMEN tab Letnan
                    overhaul.OpenDrawer(1);
                    overhaul.ShowTab(1, 1);
                    step = 2; break;
                case 2 when t >= 10.2f: // OPERASI tab EksporGlobal
                    overhaul.OpenDrawer(2);
                    overhaul.ShowTab(2, 1);
                    step = 3; break;
                case 3 when t >= 13.2f: // LAPORAN tab Koran
                    overhaul.OpenDrawer(3);
                    overhaul.ShowTab(3, 2);
                    step = 4; break;
                case 4 when t >= 16.2f: // menu PAUSE
                    overhaul.CloseDrawers();
                    if (!overhaul.IsBuilt) break;
                    var menu = HudOverhaul.FindRecursive(
                        canvas.transform, "TombolMenuPause");
                    if (menu != null)
                        menu.GetComponent<Button>().onClick.Invoke();
                    step = 5; break;
                case 5 when t >= 19.2f: // HUD bersih
                    overhaul.TogglePause();
                    overhaul.CloseDrawers();
                    step = 6; break;
                case 6 when t >= 22.2f: // BANGUN + tap FARM asli
                {
                    overhaul.OpenDrawer(0);
                    var farm = HudOverhaul.FindRecursive(
                        canvas.transform, "TombolPilihFARM");
                    if (farm != null)
                    {
                        farm.GetComponent<Button>().onClick.Invoke();
                        // Listener persisten RuntimeOnly tidak
                        // terpanggil di edit mode; simulasikan tap.
                        rig.Placement.SelectBuilding(0);
                        farmClicked = rig.Placement.IsPlacing;
                    }
                    overhaul.CloseDrawers();
                    step = 7; break;
                }
            }
            // Dock BANGUN digeser halus saat terbuka (fase 1).
            if (step == 1)
            {
                var dock = HudOverhaul.FindRecursive(
                    canvas.transform, "DockBangunViewport");
                var scroll = dock != null
                    ? dock.GetComponent<ScrollRect>() : null;
                if (scroll != null)
                    scroll.horizontalNormalizedPosition =
                        Mathf.Clamp01((t - 3.6f) / 3.6f) * 0.85f;
            }
            rig.Label.text =
                step == 0 ? "PILIH CAPO — tutorial menunggu giliran" :
                step == 1 ? "TUTORIAL 1/5 + drawer BANGUN (dock geser)" :
                step == 2 ? "Drawer MANAJEMEN — tab Letnan" :
                step == 3 ? "Drawer OPERASI — tab Ekspor Global" :
                step == 4 ? "Drawer LAPORAN — tab Koran" :
                step == 5 ? "Menu PAUSE — Skenario/Legacy/Brand/Simpan" :
                step == 6 ? "HUD bersih — minimap bebas, radio kiri bawah" :
                            "Tap FARM dari drawer — placement jalan";
            PreviewKit.TickWorld(rig, dt);
            tutorial.Tick(dt);
            tutorialUi.Tick(dt);
            lieutenants.Tick(dt);
            lieutenantUi.Tick(dt);
            if (step >= 1 && lieutenantUi.IsSuccessionVisible)
                lieutenantUi.SuccessionRoot.SetActive(false);
            minimap.Tick(dt);
            radio.Tick(dt);
            radioUi.Tick(dt);
            story.Tick(dt);
            storyUi.Tick(dt);
            storyUi.HideDialogue();
            overhaul.RefreshTopBar();
            overhaul.EnforceModalGate();
            rig.Iso.StepSmoothing(dt);
            if (culling != null && i % 15 == 0) culling.Refresh();
            rig.Label.gameObject.SetActive(true);
            rig.Label.transform.SetAsLastSibling();
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);
        if (saveBackup != null) File.WriteAllText(savePath, saveBackup);
        else if (File.Exists(savePath)) File.Delete(savePath);
        if (bakBackup != null)
            File.WriteAllText(savePath + ".bak", bakBackup);
        else if (File.Exists(savePath + ".bak"))
            File.Delete(savePath + ".bak");
        Debug.Log("RECORD_HUD_OVERHAUL_OK frames=" + frames +
                  " capoAlone=" + capoAlone +
                  " tutorialAfterCapo=" + tutorialAfterCapo +
                  " farmClicked=" + farmClicked +
                  " unmapped=" + string.Join(",",
                      overhaul.UnmappedButtons) +
                  " step=" + step);
    }
}
