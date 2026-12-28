using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
    /// Satu rekaman preview TAHAP 38, 1280x720 30fps, ±26 detik:
    /// Laundromat lama + tas fisik di brankasnya -> kantor Crypto
    /// &amp; Offshore dibangun $25.000 (endgame) -> panel KRIPTO,
    /// SAPU DIGITAL mengonversi $2.500 DirtyCash global jadi
    /// $2.125 CleanCash TANPA tas/konvoi -> siklus otomatis
    /// berikutnya -> AUDIT SIBER dipicu: Heat melonjak +12,
    /// banner, konversi beku -> audit selesai, konversi jalan
    /// lagi -> save JSON + load (total konversi/audit pulih) ->
    /// panel statistik KRIPTO.
    /// Khusus rekaman (diungkap): modal demo CleanCash $90.000,
    /// DirtyCash global $18.000 + brankas Laundromat $9.000 dan
    /// Heat 30 mewakili kerajaan endgame berjalan, audit siber
    /// dipicu langsung dengan beku dipersingkat 4 detik (game
    /// normal: otomatis tiap ±90 detik, beku 15 detik), popup
    /// ditutup, truk/van diparkir, save asli dibackup/dipulihkan.
    /// Batchmode: -executeMethod RecordTahap38Preview.Run
    /// </summary>
public static class RecordTahap38Preview
{
    const float Duration = 26f;
    static readonly Vector3 Valle = new Vector3(-86f, 0f, 14f);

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

        var rig = PreviewKit.Open("tahap38");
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
        // Demo diungkap: Valle Inicial terbuka (awal game memang
        // terbuka), modal endgame + DirtyCash global menumpuk +
        // Heat 30 mewakili kerajaan yang sudah berjalan.
        var regionStates = new bool[territory.regions.Length];
        for (int r = 0; r < regionStates.Length; r++)
            regionStates[r] =
                territory.regions[r].regionName == "Valle Inicial";
        territory.RestoreUnlocked(regionStates);
        lieutenants.RestoreState(new System.Collections.Generic.List<int>(),
            new System.Collections.Generic.Dictionary<int, BuildingBase>(),
            -1, 0, 0);
        lieutenants.ResetSkills();
        rig.Economy.RestoreState(90000, 18000, 30f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(Valle, 0f, 92f);
        rig.Iso.SnapToDesired();
        rig.Label.fontSize = 23;
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 34f);
        rig.Stats.fontSize = 18;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(16f, 2f);
        ledger.SetDayFraction(0.35f);

        BuildingBase FindBuilding(string kind)
        {
            foreach (var b in rig.Economy.Buildings)
                if (b != null && b.buildingName == kind) return b;
            return null;
        }
        CryptoOffshoreBuilding FindOffice() =>
            FindBuilding("Crypto & Offshore") as CryptoOffshoreBuilding;

        int step = 0, placed = 0;
        int cleanBeforeBuild = -1, cleanAfterBuild = -1;
        int officeCost = -1;
        bool panelOpen = false;
        bool swept = false;
        int dirtyAfterSweep = -1, vaultAfterSweep = -1;
        int cyclesAfterAuto = -1, totalAfterAuto = -1;
        float heatBeforeAudit = -1f, heatAfterAudit = -1f;
        bool auditBanner = false, auditFrozen = false;
        int totalDuringFreeze = -1;
        bool convertDuringFreezeFailed = false;
        bool resumed = false;
        int cyclesFinal = -1, totalDirtyFinal = -1;
        int totalCleanFinal = -1, auditsFinal = -1;
        bool savedOk = false, loadedOk = false;
        int saveCryptoDirty = -1, loadCryptoDirty = -1;
        int loadCryptoClean = -1, loadAudits = -1;
        int loadSystemDirty = -1;
        bool panelFinal = false;
        CryptoOffshoreBuilding office = null;
        LaunderingBuilding laundry = null;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            for (int c = 0; c < fleet.Couriers.Count; c++)
            {
                fleet.Couriers[c].ResetJob();
                fleet.Couriers[c].transform.position =
                    new Vector3(-152f - c * 12f, 0f, -42f);
                fleet.Couriers[c].transform.rotation =
                    Quaternion.Euler(0f, 90f, 0f);
            }
            foreach (var van in fleet.Vans)
            {
                van.ResetJob();
                van.transform.position = new Vector3(-140f, 0f, -42f);
                van.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            }
            ledger.SetDayFraction(0.35f);

            switch (step)
            {
                case 0 when t >= 0.6f: // Laundromat lama + kantor kripto
                    cleanBeforeBuild = rig.Economy.CleanCash;
                    if (PlaceByName(rig, "Laundromat",
                                    new Vector3(-118f, 0f, 16f)))
                        placed++;
                    laundry = FindBuilding("Laundromat")
                        as LaunderingBuilding;
                    // Tas fisik menumpuk di brankas Laundromat.
                    if (laundry != null) laundry.RestoreVault(9000);
                    if (PlaceByName(rig, "Lab",
                                    new Vector3(-118f, 0f, -26f)))
                        placed++;
                    if (PlaceByName(rig, "Crypto & Offshore",
                                    new Vector3(-92f, 0f, -2f)))
                        placed++;
                    office = FindOffice();
                    if (office != null)
                    {
                        officeCost = office.buildCost;
                        // Demo diungkap: beku audit dipersingkat.
                        office.auditFreezeSeconds = 4f;
                        office.SetNextAuditIn(90f);
                    }
                    cleanAfterBuild = rig.Economy.CleanCash;
                    step = 1; break;
                case 1 when t >= 1.6f: // panel KRIPTO
                    cryptoUi.OpenPanel();
                    panelOpen = cryptoUi.IsPanelOpen;
                    rig.Iso.SetDesired(new Vector3(-92f, 0f, -2f),
                                       0f, 66f);
                    step = 2; break;
                case 2 when t >= 3.2f: // SAPU DIGITAL via panel
                    swept = cryptoUi.PressConvertNow();
                    dirtyAfterSweep = rig.Economy.DirtyCash;
                    vaultAfterSweep = laundry != null
                        ? laundry.Vault.Stored : -1;
                    cryptoUi.ClosePanel();
                    rig.Iso.SetDesired(new Vector3(-92f, 0f, -2f),
                                       0f, 50f);
                    step = 3; break;
                case 3 when t >= 9.2f: // siklus otomatis berikutnya
                    cyclesAfterAuto = office.ConvertCycles;
                    totalAfterAuto = office.TotalConvertedDirty;
                    step = 4; break;
                case 4 when t >= 10.6f: // AUDIT SIBER dipicu (demo)
                    heatBeforeAudit = rig.Economy.GlobalHeat;
                    office.ForceAuditNow();
                    heatAfterAudit = rig.Economy.GlobalHeat;
                    auditFrozen = office.AuditActive;
                    step = 5; break;
                case 5 when t >= 12.2f: // selama beku: tidak konversi
                    auditBanner = cryptoUi.IsBannerVisible;
                    convertDuringFreezeFailed =
                        !cryptoUi.PressConvertNow();
                    totalDuringFreeze = office.TotalConvertedDirty;
                    rig.Iso.SetDesired(new Vector3(-92f, 0f, -2f),
                                       0f, 44f);
                    step = 6; break;
                case 6 when t >= 17.6f: // audit selesai, konversi jalan
                    resumed = !office.AuditActive &&
                              office.ConvertCycles > cyclesAfterAuto;
                    cyclesFinal = office.ConvertCycles;
                    totalDirtyFinal = office.TotalConvertedDirty;
                    totalCleanFinal = office.TotalCleanReceived;
                    auditsFinal = office.Audits;
                    rig.Iso.SetDesired(Valle, 0f, 92f);
                    step = 7; break;
                case 7 when t >= 19.2f: // save + load JSON
                    savedOk = saveManager.SaveGame("preview tahap38");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                        saveCryptoDirty = peek.cryptoSystemDirty;
                    loadedOk = saveManager.LoadGame();
                    office = FindOffice();
                    if (office != null)
                    {
                        loadCryptoDirty = office.TotalConvertedDirty;
                        loadCryptoClean = office.TotalCleanReceived;
                        loadAudits = office.Audits;
                        office.auditFreezeSeconds = 4f;
                        office.SetNextAuditIn(90f);
                    }
                    loadSystemDirty = crypto.TotalDirtyConverted;
                    step = 8; break;
                case 8 when t >= 21.2f: // panel statistik akhir
                    cryptoUi.OpenPanel();
                    panelFinal = cryptoUi.IsPanelOpen;
                    step = 9; break;
            }

            rig.Label.text =
                step <= 1 ? "TAHAP 38 — Laundromat lama + tas fisik $9.000 di brankas" :
                step == 2 ? "Kantor Crypto & Offshore dibangun $25.000 (endgame)" :
                step == 3 ? "SAPU DIGITAL: $2.500 DirtyCash -> $2.125 CleanCash, tanpa tas/konvoi" :
                step == 4 ? "Siklus otomatis tiap 5 dtk @85% — volume besar digital" :
                step == 5 ? "AUDIT SIBER! Heat melonjak +12, konversi BEKU" :
                step == 6 ? "Selama audit konversi berhenti total (banner KRIPTO)" :
                step == 7 ? "Audit selesai — konversi digital jalan lagi" :
                step == 8 ? "Save + load: total konversi & audit pulih dari JSON" :
                             "Panel KRIPTO: throughput, audit berikutnya & statistik";
            rig.Stats.text =
                "Kantor " + crypto.OfficeCount +
                "  Terkonversi $" + crypto.TotalDirtyConverted.ToString("N0") +
                " -> $" + crypto.TotalCleanReceived.ToString("N0") +
                "  Audit " + crypto.TotalAudits + "x" +
                "  Dirty $" + rig.Economy.TotalDirtyCash.ToString("N0") +
                "  Heat " + rig.Economy.GlobalHeat.ToString("F0") +
                "  Clean $" + rig.Economy.CleanCash.ToString("N0");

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

        bool ok = step == 9 && placed == 3 &&
                  officeCost == CryptoOffshoreSystem.SetupCost &&
                  cleanBeforeBuild - cleanAfterBuild >= officeCost &&
                  panelOpen && swept &&
                  dirtyAfterSweep == 18000 - 2500 &&
                  vaultAfterSweep > 8000 &&
                  cyclesAfterAuto == 2 && totalAfterAuto == 5000 &&
                  auditFrozen && auditBanner &&
                  heatAfterAudit - heatBeforeAudit > 10f &&
                  convertDuringFreezeFailed &&
                  totalDuringFreeze == totalAfterAuto &&
                  resumed && cyclesFinal == 3 &&
                  totalDirtyFinal == 7500 && totalCleanFinal == 6375 &&
                  auditsFinal == 1 &&
                  savedOk && loadedOk &&
                  saveCryptoDirty == 7500 &&
                  loadCryptoDirty == 7500 && loadCryptoClean == 6375 &&
                  loadAudits == 1 && loadSystemDirty == 7500 &&
                  panelFinal;
        Debug.Log("RECORD_TAHAP38_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " biayaKantor=$" + officeCost +
                  " cleanBangun=$" + cleanBeforeBuild + "->" +
                  cleanAfterBuild +
                  " panel=" + panelOpen + " sapu=" + swept +
                  " dirtySesudahSapu=$" + dirtyAfterSweep +
                  " brankasLaundry=$" + vaultAfterSweep +
                  " siklusOtomatis=" + cyclesAfterAuto +
                  " totalOtomatis=$" + totalAfterAuto +
                  " heatAudit=" + heatBeforeAudit.ToString("F0") +
                  "->" + heatAfterAudit.ToString("F0") +
                  " beku=" + auditFrozen + " banner=" + auditBanner +
                  " gagalSaatBeku=" + convertDuringFreezeFailed +
                  " totalSaatBeku=$" + totalDuringFreeze +
                  " jalanLagi=" + resumed +
                  " siklusAkhir=" + cyclesFinal +
                  " totalDirty=$" + totalDirtyFinal +
                  " totalClean=$" + totalCleanFinal +
                  " audit=" + auditsFinal +
                  " saveSistem=$" + saveCryptoDirty +
                  " loadKantor=$" + loadCryptoDirty + "/$" +
                  loadCryptoClean + " loadAudit=" + loadAudits +
                  " loadSistem=$" + loadSystemDirty +
                  " panelAkhir=" + panelFinal +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
