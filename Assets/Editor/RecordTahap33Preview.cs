using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 33, 1280x720 30fps, ±26 detik:
/// Farm + Lab + Laundromat + Export Dock + Pom Bensin + jalan
/// di Valle pagi hari (chip jam PAGI) -> SIANG PANAS matahari
/// tinggi -> BADAI PASIR dipaksa (banner, fog pasir menutup,
/// debu beterbangan, kendaraan x0,70, radius deteksi pos polisi
/// 5,5 -> 3,0) -> chip + panel -> save JSON + load (badai aktif
/// & total pulih) -> badai reda, SENJA oranye -> MALAM gelap
/// lampu kendaraan menyala -> pagi berikutnya + badai acak
/// otomatis dari jadwal -> badai reda, panel akhir.
/// Khusus rekaman (diungkap di ringkasan): modal demo CleanCash
/// $30.000, jam hari dipercepat sebagai time-lapse (fraksi hari
/// digerakkan manual, buku harian tidak ditick agar popup tutup
/// buku tidak muncul; game normal 1 hari = 60 detik), badai
/// pertama dipaksa via ForceSandstorm dan jadwal badai kedua
/// dipersingkat (game normal: acak 2-4 hari, durasi 0,5 hari),
/// popup ledger ditutup, truk/van diparkir, save asli
/// dibackup/dipulihkan.
/// Batchmode: -executeMethod RecordTahap33Preview.Run
/// </summary>
public static class RecordTahap33Preview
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

        var rig = PreviewKit.Open("tahap33");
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
        // Di bawah banner badai (y -232..-320 dari atas).
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 356f);
        rig.Stats.fontSize = 22;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(16f, 2f);

        int step = 0;
        int placed = 0;
        int roadTiles = 0;
        // Time-lapse khusus rekaman: fraksi hari tak terbungkus
        // (1,25 = pagi hari berikutnya).
        float fracAnim = 0.27f;
        float fracTarget = 0.27f;
        ledger.SetDayFraction(0.27f);
        weather.ApplyNow();

        string phaseMorning = "", phaseAfternoon = "";
        string phaseDusk = "", phaseNight = "";
        float pitchMorning = -1f, pitchAfternoon = -1f;
        float sunMorning = -1f, sunAfternoon = -1f, sunNight = -1f;
        bool chipMorning = false, bannerStorm = false;
        bool chipStorm = false, panelStorm = false;
        float speedMultStorm = -1f, detectMultStorm = -1f;
        float radiusBase = PoliceCheckpointSystem.InspectionRadius;
        float radiusStorm = -1f;
        int dustParticles = 0;
        bool headlightsNight = false;
        bool savedOk = false, loadedOk = false;
        bool saveStorm = false, loadStorm = false;
        int saveTotal = -1, loadTotal = -1;
        float loadSecondsLeft = -1f;
        bool autoStorm = false, bannerAuto = false;
        int totalAfterAuto = -1;
        float nextDaysAfterEnd = -1f;
        bool panelFinal = false;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            for (int c = 0; c < fleet.Couriers.Count; c++)
            {
                fleet.Couriers[c].ResetJob();
                fleet.Couriers[c].transform.position = c == 0
                    ? new Vector3(-92f, 0f, 3f)
                    : new Vector3(-150f, 0f, 34f + c * 4f);
                if (c == 0)
                    fleet.Couriers[c].transform.rotation =
                        Quaternion.Euler(0f, 90f, 0f);
            }
            foreach (var van in fleet.Vans)
            {
                van.ResetJob();
                van.transform.position = new Vector3(-150f, 0f, -34f);
            }

            switch (step)
            {
                case 0 when t >= 0.6f: // bangun Valle, pagi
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
                    weather.ResetWeather();
                    weatherUi.CloseBanner();
                    weatherUi.ClosePanel();
                    phaseMorning = weather.PhaseName;
                    pitchMorning = weather.SunPitch;
                    sunMorning = weather.SunFactor;
                    chipMorning = weatherUi.IsChipVisible;
                    step = 1; break;
                case 1 when t >= 3.6f: // siang panas
                    fracTarget = 0.52f;
                    rig.Iso.SetDesired(ValleEast, 0f, 45f);
                    step = 2; break;
                case 2 when t >= 6.6f: // BADAI PASIR
                    phaseAfternoon = weather.PhaseName;
                    pitchAfternoon = weather.SunPitch;
                    sunAfternoon = weather.SunFactor;
                    fracTarget = 0.58f;
                    weather.ForceSandstorm();
                    bannerStorm = weatherUi.IsBannerVisible;
                    rig.Iso.SetDesired(ValleWest, 0f, 45f);
                    step = 3; break;
                case 3 when t >= 9.6f: // chip + panel badai penuh
                    weatherUi.CloseBanner();
                    chipStorm = weatherUi.IsChipVisible;
                    weatherUi.OpenPanel();
                    panelStorm = weatherUi.IsPanelOpen;
                    speedMultStorm = weather.VehicleSpeedMultiplier;
                    detectMultStorm =
                        weather.PoliceDetectionMultiplier;
                    radiusStorm = checkpoints.EffectiveInspectionRadius;
                    dustParticles = weather.DustParticleCount;
                    step = 4; break;
                case 4 when t >= 12.6f: // save + load saat badai
                    weatherUi.ClosePanel();
                    savedOk = saveManager.SaveGame("preview tahap33");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                    {
                        saveStorm = peek.sandstormActive;
                        saveTotal = peek.sandstormTotal;
                    }
                    loadedOk = saveManager.LoadGame();
                    loadStorm = weather.SandstormActive;
                    loadTotal = weather.TotalSandstorms;
                    loadSecondsLeft = weather.SandstormSecondsLeft;
                    // Load memulihkan fraksi hari tersimpan; samakan
                    // time-lapse rekaman agar tidak melompat.
                    fracAnim = 0.58f;
                    fracTarget = 0.58f;
                    weatherUi.CloseBanner();
                    weatherUi.OpenPanel();
                    rig.Iso.SetDesired(Valle, 0f, 45f);
                    step = 5; break;
                case 5 when t >= 15.6f: // badai reda -> senja
                    weatherUi.ClosePanel();
                    weather.EndSandstorm();
                    fracTarget = 0.78f;
                    rig.Iso.SetDesired(ValleEast, 0f, 45f);
                    step = 6; break;
                case 6 when t >= 18.6f: // malam
                    phaseDusk = weather.PhaseName;
                    fracTarget = 0.95f;
                    rig.Iso.SetDesired(ValleWest, 0f, 45f);
                    step = 7; break;
                case 7 when t >= 21.4f: // pagi lagi + badai acak
                    phaseNight = weather.PhaseName;
                    sunNight = weather.SunFactor;
                    headlightsNight = ambience.HeadlightsOn;
                    fracTarget = 1.25f;
                    // Khusus rekaman: jadwal dipersingkat agar
                    // pemicu acak otomatis terlihat (game normal
                    // mengacak 2-4 hari).
                    weather.SetNextSandstormInDays(0.02f);
                    for (int s = 0; s < 4; s++) weather.Tick(0.5f);
                    autoStorm = weather.SandstormActive;
                    bannerAuto = weatherUi.IsBannerVisible;
                    totalAfterAuto = weather.TotalSandstorms;
                    rig.Iso.SetDesired(Valle, 0f, 45f);
                    step = 8; break;
                case 8 when t >= 24.0f: // reda + panel akhir
                    weather.EndSandstorm();
                    nextDaysAfterEnd =
                        weather.NextSandstormDaysLeft;
                    weatherUi.CloseBanner();
                    weatherUi.OpenPanel();
                    panelFinal = weatherUi.IsPanelOpen;
                    step = 9; break;
            }

            // Time-lapse jam hari khusus rekaman (diungkap).
            fracAnim = Mathf.MoveTowards(fracAnim, fracTarget,
                                         dt * 0.11f);
            ledger.SetDayFraction(Mathf.Repeat(fracAnim, 1f));

            rig.Label.text =
                step <= 1 ? "TAHAP 33 — PAGI: matahari terbit, chip jam & cuaca" :
                step == 2 ? "SIANG PANAS: matahari tinggi, cahaya putih-kuning" :
                step == 3 ? "BADAI PASIR! Banner peringatan, fog & debu menutup" :
                step == 4 ? "Badai penuh: kendaraan -30%, deteksi polisi -45%" :
                step == 5 ? "Save + load: badai aktif & statistik pulih" :
                step == 6 ? "Badai reda — SENJA oranye, matahari rendah barat" :
                step == 7 ? "MALAM: gelap biru, lampu kendaraan menyala" :
                step == 8 ? "Badai pasir acak otomatis muncul dari jadwal" :
                             "Badai reda: panel siklus & jadwal berikutnya";
            rig.Stats.text =
                weather.ClockText + " " + weather.PhaseName +
                "  Cuaca: " + weather.WeatherName +
                "  Kendaraan x" +
                weather.VehicleSpeedMultiplier.ToString("F2") +
                "  Deteksi polisi x" +
                weather.PoliceDetectionMultiplier.ToString("F2") +
                "  Badai total " + weather.TotalSandstorms + "x";

            PreviewKit.TickWorld(rig, dt);
            maintenance = Object.FindFirstObjectByType<MaintenanceSystem>();
            diplomacy.Tick(dt);
            diplomacyUi.Tick(dt);
            air.Tick(dt);
            airUi.Tick(dt);
            ledgerUi.Tick(dt);
            ledgerUi.ClosePanel(); // khusus rekaman, lihat ringkasan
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

        bool ok = step == 9 && placed == 5 && roadTiles >= 25 &&
                  phaseMorning == "PAGI" && chipMorning &&
                  phaseAfternoon == "SIANG PANAS" &&
                  pitchAfternoon > pitchMorning + 15f &&
                  sunAfternoon > sunMorning &&
                  bannerStorm && chipStorm && panelStorm &&
                  Mathf.Abs(speedMultStorm - 0.70f) < 0.02f &&
                  Mathf.Abs(detectMultStorm - 0.55f) < 0.02f &&
                  Mathf.Abs(radiusStorm - radiusBase * 0.55f) < 0.1f &&
                  dustParticles > 50 &&
                  savedOk && loadedOk && saveStorm && loadStorm &&
                  saveTotal == 1 && loadTotal == 1 &&
                  loadSecondsLeft > 0f &&
                  phaseDusk == "SENJA" &&
                  phaseNight == "MALAM" && sunNight < 0.25f &&
                  headlightsNight &&
                  autoStorm && bannerAuto && totalAfterAuto == 2 &&
                  nextDaysAfterEnd >= 2f && nextDaysAfterEnd <= 4f &&
                  panelFinal;
        Debug.Log("RECORD_TAHAP33_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " tileJalan=" + roadTiles +
                  " fasePagi=" + phaseMorning +
                  " pitchPagi=" + pitchMorning.ToString("F0") +
                  " terangPagi=" + sunMorning.ToString("F2") +
                  " chipPagi=" + chipMorning +
                  " faseSiang=" + phaseAfternoon +
                  " pitchSiang=" + pitchAfternoon.ToString("F0") +
                  " terangSiang=" + sunAfternoon.ToString("F2") +
                  " bannerBadai=" + bannerStorm +
                  " chipBadai=" + chipStorm +
                  " panelBadai=" + panelStorm +
                  " pengaliKendaraan=" +
                  speedMultStorm.ToString("F2") +
                  " pengaliDeteksi=" +
                  detectMultStorm.ToString("F2") +
                  " radiusPos=" + radiusBase.ToString("F1") +
                  "->" + radiusStorm.ToString("F1") +
                  " partikelDebu=" + dustParticles +
                  " saveBadai=" + saveStorm +
                  " saveTotal=" + saveTotal +
                  " loadBadai=" + loadStorm +
                  " loadTotal=" + loadTotal +
                  " loadSisaDetik=" +
                  loadSecondsLeft.ToString("F0") +
                  " faseSenja=" + phaseDusk +
                  " faseMalam=" + phaseNight +
                  " terangMalam=" + sunNight.ToString("F2") +
                  " lampuMalam=" + headlightsNight +
                  " badaiAcakOtomatis=" + autoStorm +
                  " bannerAcak=" + bannerAuto +
                  " totalSesudahAcak=" + totalAfterAuto +
                  " jadwalBerikutHari=" +
                  nextDaysAfterEnd.ToString("F1") +
                  " panelAkhir=" + panelFinal +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
