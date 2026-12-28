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
/// Satu rekaman preview TAHAP 43, 1280x720 30fps, ±26 detik:
/// Kebun Alpukat + Pom Bensin (bisnis legal) + Laundromat
/// beroperasi -> game "ditutup 2 jam" -> dibuka lagi: laporan
/// Welcome Back muncul OTOMATIS (legal + laundering, cap 8
/// jam, efisiensi 20%, tanpa Heat) -> NANTI (tombol OFFLINE
/// menunjukkan jumlah menunggu) -> dibuka lagi -> KLAIM:
/// CleanCash benar-benar masuk -> "ditutup 20 jam": laporan
/// dibatasi cap 8 jam -> save+load: pending persisten, tidak
/// dobel -> KLAIM kedua, statistik 2 klaim.
/// Khusus rekaman (diungkap): modal $60.000, DirtyCash
/// global + isi brankas diisi manual sebelum save, timestamp
/// savedAtUtc di file save dimundurkan 2 jam lalu 20 jam
/// untuk mensimulasikan game ditutup (jam sistem TIDAK
/// diubah), truk diparkir, tutorial dilewati, serangan rival
/// mati, save asli dibackup/dipulihkan.
/// Batchmode: -executeMethod RecordTahap43Preview.Run
/// </summary>
public static class RecordTahap43Preview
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

    // Diungkap: mundurkan savedAtUtc di file save untuk
    // mensimulasikan game ditutup selama hours jam.
    static bool BackdateSave(string path, double hours)
    {
        string json = File.ReadAllText(path);
        string stamp = System.DateTime.UtcNow.AddHours(-hours)
            .ToString("yyyy-MM-dd HH:mm:ss",
                      CultureInfo.InvariantCulture);
        string edited = Regex.Replace(json,
            "\"savedAtUtc\"\\s*:\\s*\"[^\"]*\"",
            "\"savedAtUtc\": \"" + stamp + "\"");
        if (edited == json) return false;
        File.WriteAllText(path, edited);
        return true;
    }

    static LaunderingBuilding FindLaundry(PreviewKit.Rig rig)
    {
        foreach (BuildingBase b in rig.Economy.Buildings)
            if (b is LaunderingBuilding laundry && b.IsPlaced)
                return laundry;
        return null;
    }

    public static void Run()
    {
        RoadNetwork.Clear();
        string savePath = SaveLoadManager.SavePath;
        string saveBackup = File.Exists(savePath)
            ? File.ReadAllText(savePath) : null;

        var rig = PreviewKit.Open("tahap43");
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
        bool reportAuto = false, nantiOk = false;
        bool reopenOk = false, claimOk = false;
        bool cappedOk = false, pendingPersist = false;
        bool claim2Ok = false, panelFinal = false;
        int pending1 = 0, front1 = 0, launder1 = 0, dirty1 = 0;
        int claimed1 = 0, cleanBeforeClaim = 0, cleanAfterClaim = 0;
        int pending2 = 0, claimed2 = 0;
        float heatAfterLoad = -1f;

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
                case 0 when t >= 2.6f: // tutup 2 jam, buka lagi
                    // Diungkap: DirtyCash global $6.000 + brankas
                    // Laundromat $4.000, Heat 0, lalu save dan
                    // timestamp dimundurkan 2 jam.
                    var laundry0 = FindLaundry(rig);
                    if (laundry0 != null) laundry0.RestoreVault(4000);
                    rig.Economy.RestoreState(rig.Economy.CleanCash,
                                             6000, 0f);
                    bool saved0 = saveManager.SaveGame(
                        "preview tahap43 tutup");
                    bool back0 = BackdateSave(savePath, 2.0);
                    bool loaded0 = saveManager.LoadGame();
                    lieutenantUi.CloseModal();
                    // Panel harus terbuka OTOMATIS dari event.
                    reportAuto = saved0 && back0 && loaded0 &&
                        offlineUi.IsPanelOpen && offline.HasPending;
                    pending1 = offline.PendingTotal;
                    front1 = offline.PendingFrontCash;
                    launder1 = offline.PendingLaunderCash;
                    dirty1 = offline.PendingDirtyConsumed;
                    heatAfterLoad = rig.Economy.GlobalHeat;
                    step = 1; break;
                case 1 when t >= 6.2f: // NANTI: laporan menunggu
                    offlineUi.ClosePanel();
                    offlineUi.Refresh();
                    nantiOk = !offlineUi.IsPanelOpen &&
                              offline.HasPending &&
                              offline.PendingTotal == pending1;
                    step = 2; break;
                case 2 when t >= 8.8f: // buka lagi via tombol
                    offlineUi.PressToggle();
                    reopenOk = offlineUi.IsPanelOpen &&
                               offline.PendingTotal == pending1;
                    step = 3; break;
                case 3 when t >= 11.4f: // KLAIM pertama
                    cleanBeforeClaim = rig.Economy.CleanCash;
                    claimed1 = offlineUi.PressClaim();
                    cleanAfterClaim = rig.Economy.CleanCash;
                    claimOk = claimed1 == pending1 &&
                        cleanAfterClaim ==
                            cleanBeforeClaim + claimed1 &&
                        !offline.HasPending &&
                        offline.TotalOfflineClaims == 1;
                    step = 4; break;
                case 4 when t >= 14.2f: // tutup panel, lihat kota
                    offlineUi.ClosePanel();
                    step = 5; break;
                case 5 when t >= 16.4f: // tutup 20 jam: cap 8 jam
                    var laundry5 = FindLaundry(rig);
                    if (laundry5 != null) laundry5.RestoreVault(3000);
                    rig.Economy.RestoreState(rig.Economy.CleanCash,
                                             3000, 0f);
                    saveManager.SaveGame("preview tahap43 cap");
                    BackdateSave(savePath, 20.0);
                    saveManager.LoadGame();
                    lieutenantUi.CloseModal();
                    pending2 = offline.PendingTotal;
                    cappedOk = offlineUi.IsPanelOpen &&
                        offline.HasPending &&
                        offline.PendingWasCapped &&
                        System.Math.Abs(offline.PendingSeconds -
                            OfflineEarningsManager
                                .MaxOfflineSeconds) < 1.0 &&
                        offline.PendingFrontCount == 2 &&
                        offline.PendingLaunderCount == 1;
                    step = 6; break;
                case 6 when t >= 19.6f: // save+load: pending awet
                    offlineUi.ClosePanel();
                    saveManager.SaveGame("preview tahap43 pending");
                    saveManager.LoadGame();
                    lieutenantUi.CloseModal();
                    pendingPersist = offline.HasPending &&
                        offline.PendingTotal == pending2;
                    offlineUi.OpenPanel();
                    step = 7; break;
                case 7 when t >= 22.2f: // KLAIM kedua
                    claimed2 = offlineUi.PressClaim();
                    claim2Ok = claimed2 == pending2 &&
                        !offline.HasPending &&
                        offline.TotalOfflineClaims == 2 &&
                        offline.TotalOfflineEarned ==
                            claimed1 + claimed2;
                    panelFinal = offlineUi.IsPanelOpen;
                    step = 8; break;
            }

            rig.Label.text =
                step == 0 ? "TAHAP 43 — Bisnis legal + Laundromat beroperasi" :
                step == 1 ? "Game dibuka lagi sesudah 2 jam: Welcome Back!" :
                step == 2 ? "NANTI: laporan menunggu di tombol OFFLINE" :
                step == 3 ? "Laporan dibuka lagi dari tombol OFFLINE" :
                step == 4 ? "KLAIM: CleanCash offline masuk saldo" :
                step == 5 ? "Kartel tetap bekerja saat game ditutup" :
                step == 6 ? "Pergi 20 jam: dihitung maks cap 8 jam" :
                step == 7 ? "Save + load: pending awet, tidak dobel" :
                             "Klaim kedua: statistik offline tercatat";
            rig.Stats.text =
                "Clean $" + rig.Economy.CleanCash.ToString("N0") +
                "  Dirty $" + rig.Economy.DirtyCash.ToString("N0") +
                "  Heat " + rig.Economy.GlobalHeat.ToString("F1") +
                "  Menunggu $" +
                offline.PendingTotal.ToString("N0") +
                "  Total klaim $" +
                offline.TotalOfflineEarned.ToString("N0") +
                " (" + offline.TotalOfflineClaims + "x)";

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

        bool ok = step == 8 && placed == 3 && reportAuto &&
                  nantiOk && reopenOk && claimOk && cappedOk &&
                  pendingPersist && claim2Ok && panelFinal &&
                  pending1 > 0 && front1 > 0 && launder1 > 0 &&
                  dirty1 == 10000 && heatAfterLoad < 1f &&
                  pending2 > pending1;
        Debug.Log("RECORD_TAHAP43_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " laporanOtomatis=" + reportAuto +
                  " pending1=$" + pending1 +
                  " legal=$" + front1 +
                  " launder=$" + launder1 +
                  " dirtyDicuci=$" + dirty1 +
                  " heatSesudahLoad=" +
                  heatAfterLoad.ToString("F2") +
                  " nanti=" + nantiOk +
                  " bukaLagi=" + reopenOk +
                  " klaim1=$" + claimed1 +
                  " cleanNaik=" +
                  (cleanAfterClaim - cleanBeforeClaim) +
                  " cap8Jam=" + cappedOk +
                  " pending2=$" + pending2 +
                  " pendingPersisten=" + pendingPersist +
                  " klaim2=$" + claimed2 +
                  " totalKlaim=" + offline.TotalOfflineClaims +
                  " panelFinal=" + panelFinal +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
