using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
    /// Satu rekaman preview TAHAP 31, 1280x720 30fps, ±26 detik:
    /// Farm + Lab + Laundromat + Export Dock + Pom Bensin + jalan
    /// di Valle, ekspor 4 unit -> PAUSE (dunia & jam hari beku,
    /// kamera tetap bergerak) -> 3x (pencucian berjalan 3x) ->
    /// selesaikan Hari 1 dipercepat, ekspor Hari 2, panel ANALITIK
    /// (batang pendapatan + garis efisiensi) -> 2x, Hari 2 selesai
    /// -> panel 3 hari -> 1x, Hari 3 selesai + ekspor Hari 4 ->
    /// panel 4 hari + bangunan teratas -> save JSON + load:
    /// kecepatan 2x & riwayat 3 hari pulih.
    /// Khusus rekaman (diungkap di ringkasan): modal demo
    /// CleanCash $30.000 + DirtyCash $9.000 untuk dicuci, ekspor
    /// dipanggil langsung ke Export Dock (tanpa kurir), akhir hari
    /// dipercepat, delta dunia perekam dikali kecepatan pilihan
    /// (meniru Time.timeScale di game), popup ledger akhir hari
    /// ditutup + heat ditahan 10 agar raid/suksesi tidak
    /// menutupi panel analitik, truk/van diparkir,
    /// save asli dibackup/dipulihkan.
    /// Batchmode: -executeMethod RecordTahap31Preview.Run
    /// </summary>
public static class RecordTahap31Preview
{
    const float Duration = 26f;
    static readonly Vector3 Valle = new Vector3(-100f, 0f, -8f);
    static readonly Vector3 ValleEast = new Vector3(-82f, 0f, -8f);
    static readonly Vector3 ValleWest = new Vector3(-116f, 0f, -8f);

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

        var rig = PreviewKit.Open("tahap31");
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
        lieutenants.RestoreState(new System.Collections.Generic.List<int>(),
            new System.Collections.Generic.Dictionary<int, BuildingBase>(),
            -1, 0, 0);
        // Modal demo perekaman (diungkap).
        rig.Economy.RestoreState(30000, 0, 10f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(Valle, 0f, 45f);
        rig.Iso.SnapToDesired();
        rig.Label.fontSize = 24;
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 530f);
        rig.Stats.fontSize = 22;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(16f, 2f);

        ExportDock dock = null;
        LaunderingBuilding laundry = null;
        void FindBuildings()
        {
            foreach (var b in rig.Economy.Buildings)
            {
                if (b is ExportDock d) dock = d;
                if (b is LaunderingBuilding l) laundry = l;
            }
        }
        // Majukan dunia sejumlah detik game (khusus rekaman:
        // akhir hari dipercepat, transaksi tetap dari sistem nyata).
        void SimulateSeconds(float seconds)
        {
            float left = seconds;
            while (left > 0f)
            {
                float chunk = Mathf.Min(0.5f, left);
                PreviewKit.TickWorld(rig, chunk);
                // Khusus rekaman: heat ditahan agar raid/suksesi
                // tidak menutupi panel analitik.
                rig.Economy.RestoreState(rig.Economy.CleanCash,
                                         rig.Economy.DirtyCash, 10f);
                ledger.Tick(chunk);
                bank.Tick(chunk);
                lieutenants.Tick(chunk);
                left -= chunk;
            }
            ledgerUi.ClosePanel(); // fokus panel analitik
        }
        void FinishDay()
        {
            int day = ledger.CurrentDay;
            int guard = 0;
            while (ledger.CurrentDay == day && guard++ < 200)
                SimulateSeconds(0.5f);
        }

        int step = 0;
        int placed = 0;
        int roadTiles = 0;
        int exportDay1 = -1, exportDay2 = -1;
        int exportDay3 = -1, exportDay4 = -1;
        bool pauseSet = false, speed3Set = false;
        bool speed2Set = false, speed1Set = false;
        float pauseFraction = -1f, pauseFractionAfter = -1f;
        int pauseClean = -1, pauseCleanAfter = -1;
        int pauseLaundered = -1, pauseLaunderedAfter = -1;
        Vector3 pauseCamPos = Vector3.zero;
        float pauseCamMoved = 0f;
        float timeScalePause = -1f, timeScale3 = -1f;
        int launderedAt3xStart = -1, launderedAt3xEnd = -1;
        bool invalidSpeedRejected = false;
        bool forcedPauseOk = false;
        int historyAfterDay1 = -1, historyAfterDay2 = -1;
        int historyAfterDay3 = -1;
        int chartDaysPanel1 = -1, chartDaysPanel2 = -1;
        int chartDaysFinal = -1;
        bool panelSeen = false;
        string topName = "";
        int topValue = -1;
        int grossDay1 = -1, launderedDay1 = -1;
        bool savedOk = false, loadedOk = false;
        int saveSpeed = -1, saveHistory = -1;
        int loadSpeed = -1, loadHistory = -1, loadDay = -1;
        float loadTimeScale = -1f;
        string loadTopName = "";
        int loadTopValue = -1;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            for (int c = 0; c < fleet.Couriers.Count; c++)
            {
                fleet.Couriers[c].ResetJob();
                fleet.Couriers[c].transform.position =
                    new Vector3(-150f, 0f, 34f + c * 4f);
            }
            foreach (var van in fleet.Vans)
            {
                van.ResetJob();
                van.transform.position = new Vector3(-150f, 0f, -34f);
            }

            switch (step)
            {
                case 0 when t >= 0.6f: // bangun Valle + ekspor Hari 1
                    if (PlaceByName(rig, "Farm",
                                    new Vector3(-124f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Lab",
                                    new Vector3(-112f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Laundromat",
                                    new Vector3(-100f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Export Dock",
                                    new Vector3(-88f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Gas Station",
                                    new Vector3(-76f, 0f, -15f))) placed++;
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.BeginStroke();
                    roads.DragTo(new Vector3(-132f, 0f, 0f));
                    roads.DragTo(new Vector3(-68f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                    roadTiles = RoadNetwork.TileCount;
                    FindBuildings();
                    // Buku & analitik mulai bersih sesudah bangun;
                    // DirtyCash demo $9.000 siap dicuci Laundromat.
                    ledger.ResetLedger();
                    analytics.ResetTimeAnalytics();
                    rig.Economy.RestoreState(rig.Economy.CleanCash,
                                             9000, 10f);
                    exportDay1 = dock != null ? dock.DeliverGoods(4) : -1;
                    step = 1; break;
                case 1 when t >= 3.2f: // PAUSE: dunia beku
                    pauseSet = analyticsUi.PressSpeed(0);
                    timeScalePause = Time.timeScale;
                    pauseFraction = ledger.DayFraction;
                    pauseClean = rig.Economy.CleanCash;
                    pauseLaundered = laundry != null
                        ? laundry.TotalLaundered : -1;
                    pauseCamPos = rig.Cam.transform.position;
                    rig.Iso.SetDesired(ValleEast, 0f, 45f);
                    step = 2; break;
                case 2 when t >= 6.0f: // cek beku, lalu 3x
                    pauseFractionAfter = ledger.DayFraction;
                    pauseCleanAfter = rig.Economy.CleanCash;
                    pauseLaunderedAfter = laundry != null
                        ? laundry.TotalLaundered : -1;
                    pauseCamMoved = Vector3.Distance(
                        pauseCamPos, rig.Cam.transform.position);
                    speed3Set = analyticsUi.PressSpeed(3);
                    timeScale3 = Time.timeScale;
                    launderedAt3xStart = pauseLaunderedAfter;
                    rig.Iso.SetDesired(ValleWest, 0f, 45f);
                    step = 3; break;
                case 3 when t >= 8.8f: // Hari 1 selesai, panel
                    launderedAt3xEnd = laundry != null
                        ? laundry.TotalLaundered : -1;
                    FinishDay();
                    historyAfterDay1 = analytics.History.Count;
                    if (analytics.History.Count > 0)
                    {
                        grossDay1 = analytics.History[0].GrossRevenue;
                        launderedDay1 = analytics.History[0].laundered;
                    }
                    exportDay2 = dock != null ? dock.DeliverGoods(6) : -1;
                    analyticsUi.OpenPanel();
                    panelSeen = analyticsUi.IsPanelOpen;
                    chartDaysPanel1 = analytics.ChartDays().Count;
                    step = 4; break;
                case 4 when t >= 11.6f: // 2x, Hari 2 selesai
                    analyticsUi.ClosePanel();
                    speed2Set = analyticsUi.PressSpeed(2);
                    FinishDay();
                    historyAfterDay2 = analytics.History.Count;
                    exportDay3 = dock != null ? dock.DeliverGoods(5) : -1;
                    rig.Iso.SetDesired(Valle, 0f, 45f);
                    step = 5; break;
                case 5 when t >= 14.4f: // panel 3 hari
                    analyticsUi.OpenPanel();
                    chartDaysPanel2 = analytics.ChartDays().Count;
                    step = 6; break;
                case 6 when t >= 17.2f: // 1x, Hari 3 selesai + Hari 4
                    analyticsUi.ClosePanel();
                    speed1Set = analyticsUi.PressSpeed(1);
                    FinishDay();
                    historyAfterDay3 = analytics.History.Count;
                    exportDay4 = dock != null ? dock.DeliverGoods(5) : -1;
                    SimulateSeconds(18f);
                    rig.Iso.SetDesired(ValleEast, 0f, 45f);
                    step = 7; break;
                case 7 when t >= 20.2f: // panel akhir 4 hari
                    analyticsUi.OpenPanel();
                    chartDaysFinal = analytics.ChartDays().Count;
                    var top = analytics.TopBuildings(5);
                    if (top.Count > 0)
                    {
                        topName = top[0].name;
                        topValue = top[0].value;
                    }
                    step = 8; break;
                case 8 when t >= 23.2f: // 2x + save/load
                    analyticsUi.ClosePanel();
                    analyticsUi.PressSpeed(2);
                    invalidSpeedRejected = !analytics.SetSpeed(9) &&
                        analytics.SelectedSpeed == 2;
                    analytics.SetForcedPause(true);
                    bool forcedZero = Time.timeScale == 0f;
                    analytics.SetForcedPause(false);
                    forcedPauseOk = forcedZero && Time.timeScale == 2f;
                    savedOk = saveManager.SaveGame("preview tahap31");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                    {
                        saveSpeed = peek.timeSpeed;
                        saveHistory = peek.analyticsHistory != null
                            ? peek.analyticsHistory.Count : -1;
                    }
                    loadedOk = saveManager.LoadGame();
                    loadSpeed = analytics.SelectedSpeed;
                    loadHistory = analytics.History.Count;
                    loadDay = ledger.CurrentDay;
                    loadTimeScale = Time.timeScale;
                    var loadTop = analytics.TopBuildings(5);
                    if (loadTop.Count > 0)
                    {
                        loadTopName = loadTop[0].name;
                        loadTopValue = loadTop[0].value;
                    }
                    analyticsUi.OpenPanel();
                    rig.Iso.SetDesired(Valle, 0f, 45f);
                    step = 9; break;
            }

            // Perekam meniru Time.timeScale: delta dunia dikali
            // kecepatan pilihan (sesudah tombol fase ini ditekan),
            // kamera/UI tetap delta nyata.
            float worldDt = dt * analytics.EffectiveTimeScale;
            rig.Label.text =
                step <= 1 ? "TAHAP 31 — bar waktu di HUD atas (1x)" :
                step == 2 ? "PAUSE: dunia beku, kamera tetap jalan" :
                step == 3 ? "3x: pencucian & jam hari 3x lebih cepat" :
                step == 4 ? "ANALITIK: batang pendapatan + garis cuci" :
                step == 5 ? "2x: Hari 2 selesai dipercepat" :
                step == 6 ? "Panel analitik 3 hari" :
                step == 7 ? "1x: Hari 3 selesai, Hari 4 berjalan" :
                step == 8 ? "Panel akhir: 4 hari + bangunan teratas" :
                             "Save + load: kecepatan 2x & riwayat pulih";
            rig.Stats.text =
                "Kecepatan " +
                (analytics.SelectedSpeed == 0
                    ? "PAUSE" : analytics.SelectedSpeed + "x") +
                "  Hari " + ledger.CurrentDay +
                "  Riwayat " + analytics.History.Count + " hari";

            PreviewKit.TickWorld(rig, worldDt);
            maintenance = Object.FindFirstObjectByType<MaintenanceSystem>();
            diplomacy.Tick(worldDt);
            diplomacyUi.Tick(dt);
            air.Tick(worldDt);
            airUi.Tick(dt);
            ledger.Tick(worldDt);
            ledgerUi.Tick(dt);
            ledgerUi.ClosePanel(); // khusus rekaman, lihat ringkasan
            contracts.Tick(worldDt);
            response.Tick(worldDt);
            checkpoints.Tick(worldDt);
            terrorUi.Tick(dt);
            checkpointUi.Tick(dt);
            terrorUi.CloseBanner();
            checkpointUi.CloseBanner();
            fleet.Tick(worldDt);
            rival.Tick(worldDt);
            lieutenants.Tick(worldDt);
            story.Tick(worldDt);
            storyUi.Tick(dt);
            concealmentUi.Tick(dt);
            minimap.Tick(dt);
            if (inspector.IsOpen) inspector.Refresh();
            photo.Tick(worldDt);
            photoUi.Tick(dt);
            mayors.Tick(worldDt);
            mayorUi.Tick(dt);
            towns.Tick(worldDt);
            townUi.Tick(dt);
            bank.Tick(worldDt);
            bankUi.Tick(dt);
            analyticsUi.Tick(dt);
            rig.Iso.StepSmoothing(dt);
            if (culling != null && i % 15 == 0) culling.Refresh();
            if (audio != null) audio.Tick(worldDt);
            rig.Label.gameObject.SetActive(true);
            rig.Stats.gameObject.SetActive(true);
            rig.Label.transform.SetAsLastSibling();
            rig.Stats.transform.SetAsLastSibling();
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);
        analytics.ResetSpeedForMenu(); // editor kembali 1x

        if (saveBackup != null) File.WriteAllText(savePath, saveBackup);
        else if (File.Exists(savePath)) File.Delete(savePath);

        bool ok = step == 9 && placed == 5 && roadTiles >= 25 &&
                  exportDay1 == 1200 && exportDay2 == 1800 &&
                  exportDay3 == 1500 && exportDay4 == 1500 &&
                  pauseSet && timeScalePause == 0f &&
                  pauseFraction == pauseFractionAfter &&
                  pauseClean == pauseCleanAfter &&
                  pauseLaundered == pauseLaunderedAfter &&
                  pauseCamMoved > 1f &&
                  speed3Set && timeScale3 == 3f &&
                  launderedAt3xEnd > launderedAt3xStart &&
                  historyAfterDay1 == 1 && grossDay1 > 1200 &&
                  launderedDay1 > 0 &&
                  panelSeen && chartDaysPanel1 == 2 &&
                  speed2Set && historyAfterDay2 == 2 &&
                  chartDaysPanel2 == 3 &&
                  speed1Set && historyAfterDay3 == 3 &&
                  chartDaysFinal == 4 &&
                  topName == "Export Dock" && topValue == 6000 &&
                  invalidSpeedRejected && forcedPauseOk &&
                  savedOk && loadedOk &&
                  saveSpeed == 2 && saveHistory == 3 &&
                  loadSpeed == 2 && loadHistory == 3 &&
                  loadDay == 4 && loadTimeScale == 2f &&
                  loadTopName == "Export Dock" && loadTopValue == 6000;
        Debug.Log("RECORD_TAHAP31_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " tileJalan=" + roadTiles +
                  " eksporH1=" + exportDay1 +
                  " eksporH2=" + exportDay2 +
                  " eksporH3=" + exportDay3 +
                  " eksporH4=" + exportDay4 +
                  " pause=" + pauseSet +
                  " timeScalePause=" + timeScalePause +
                  " fraksiHariBeku=" +
                  (pauseFraction == pauseFractionAfter) +
                  " cleanBeku=" + (pauseClean == pauseCleanAfter) +
                  " cuciBeku=" +
                  (pauseLaundered == pauseLaunderedAfter) +
                  " kameraBergerakPause=" +
                  pauseCamMoved.ToString("F1") +
                  " timeScale3=" + timeScale3 +
                  " cuciSaat3x=" + launderedAt3xStart + "->" +
                  launderedAt3xEnd +
                  " riwayatH1=" + historyAfterDay1 +
                  " kotorH1=" + grossDay1 +
                  " dicuciH1=" + launderedDay1 +
                  " grafikPanel1=" + chartDaysPanel1 +
                  " riwayatH2=" + historyAfterDay2 +
                  " grafikPanel2=" + chartDaysPanel2 +
                  " riwayatH3=" + historyAfterDay3 +
                  " grafikAkhir=" + chartDaysFinal +
                  " teratas=" + topName + " $" + topValue +
                  " kecepatanInvalidDitolak=" + invalidSpeedRejected +
                  " pausePaksaPulih2x=" + forcedPauseOk +
                  " saveKecepatan=" + saveSpeed +
                  " saveRiwayat=" + saveHistory +
                  " loadKecepatan=" + loadSpeed +
                  " loadRiwayat=" + loadHistory +
                  " loadHari=" + loadDay +
                  " loadTimeScale=" + loadTimeScale +
                  " loadTeratas=" + loadTopName + " $" + loadTopValue +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
