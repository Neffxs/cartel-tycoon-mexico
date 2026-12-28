using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 36, 1280x720 30fps, ±26 detik:
/// pesisir Costa Esmeralda + panel LAUT (risiko deteksi siang)
/// -> ghost dermaga di darat merah (wajib garis pantai) ->
/// Speedboat berangkat MALAM memuat 16 unit tersamar Packaging
/// -> berlayar ke perairan internasional -> tukar muatan lolos,
/// hasil premium masuk brankas dermaga -> pulang -> Kapal Kargo
/// Malam muat 40 unit berangkat SIANG -> TERDETEKSI patroli
/// laut, 50% disita + Heat melonjak -> panel statistik ->
/// save JSON + load (rute pulang + statistik pulih) -> kapal
/// tiba kembali di dermaga senja.
/// Khusus rekaman (diungkap): modal demo CleanCash $60.000,
/// Costa Esmeralda dibuka (game normal: dibuka lewat ekspansi
/// wilayah), stok Packaging/Warehouse diisi mewakili produksi
/// sebelumnya, jam hari ditahan per fase (pagi/malam/siang/
/// senja), guliran deteksi dipaksa lolos lalu tertangkap agar
/// dua-duanya terlihat, popup ledger/toast ditutup, truk/van
/// diparkir, save asli dibackup/dipulihkan.
/// Batchmode: -executeMethod RecordTahap36Preview.Run
/// </summary>
public static class RecordTahap36Preview
{
    const float Duration = 26f;
    static readonly Vector3 Coast = new Vector3(-366f, 0f, -10f);
    static readonly Vector3 Offshore = new Vector3(-452f, 0f, -8f);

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

        var rig = PreviewKit.Open("tahap36");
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
        // Demo diungkap: Costa Esmeralda sudah dikuasai.
        var regionStates = new bool[territory.regions.Length];
        for (int r = 0; r < regionStates.Length; r++)
            regionStates[r] =
                territory.regions[r].regionName == "Costa Esmeralda" ||
                territory.regions[r].regionName == "Valle Inicial";
        territory.RestoreUnlocked(regionStates);
        lieutenants.RestoreState(new System.Collections.Generic.List<int>(),
            new System.Collections.Generic.Dictionary<int, BuildingBase>(),
            -1, 0, 0);
        lieutenants.ResetSkills();
        // Modal demo perekaman (diungkap).
        rig.Economy.RestoreState(60000, 0, 10f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(Coast, 0f, 50f);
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

        int step = 0, placed = 0;
        bool panelOpen = false, inlandInvalid = false;
        float dayRisk = -1f, nightRisk = -1f;
        bool speedboatRoute = false, cargoRoute = false;
        int speedboatCargo = -1, cargoCargo = -1;
        int shippedAfterBoat = -1, vaultAfterBoat = -1;
        int voyagesAfterBoat = -1;
        float heatBeforeCargo = -1f, heatAfterDetect = -1f;
        int seizedAfterCargo = -1, detections = -1;
        int shippedFinal = -1, earnedFinal = -1, fuelFinal = -1;
        bool panelStats = false;
        bool savedOk = false, loadedOk = false;
        int saveRoutes = -1, saveVessel = -1, savePhase = -1;
        int loadRoutes = -1, loadPhase = -1;
        int loadShipped = -1, loadSeized = -1, loadVault = -1;
        int voyagesFinal = -1;
        HiddenCoveDock dock = null;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            for (int c = 0; c < fleet.Couriers.Count; c++)
            {
                fleet.Couriers[c].ResetJob();
                fleet.Couriers[c].transform.position =
                    new Vector3(-318f - c * 14f, 0f, 34f);
                fleet.Couriers[c].transform.rotation =
                    Quaternion.Euler(0f, 90f, 0f);
            }
            foreach (var van in fleet.Vans)
            {
                van.ResetJob();
                van.transform.position = new Vector3(-296f, 0f, 34f);
                van.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            }

            // Jam hari ditahan per fase (diungkap).
            float dayFraction =
                step <= 1 ? 0.35f :   // pagi: panel + bangun
                step <= 4 ? 0.885f :  // malam baru turun: speedboat
                step <= 7 ? 0.50f :   // siang: kapal kargo
                0.82f;                // senja: pulang + akhir
            ledger.SetDayFraction(dayFraction);

            if (step == 1 && t >= 1.8f && !panelOpen)
            {
                seaUi.OpenPanel();
                panelOpen = seaUi.IsPanelOpen;
            }

            switch (step)
            {
                case 0 when t >= 0.6f: // bangun di pantai + panel
                    // Ghost dermaga di darat harus merah/tidak sah.
                    foreach (var option in rig.Placement.buildingOptions)
                    {
                        var bb = option.GetComponent<BuildingBase>();
                        if (bb == null ||
                            bb.buildingName != "Hidden Cove Dock")
                            continue;
                        rig.Placement.StartPlacement(option);
                        rig.Placement.MovePreviewTo(
                            new Vector3(-100f, 0f, -15f));
                        inlandInvalid = !rig.Placement.PreviewIsValid;
                        rig.Placement.CancelPlacement();
                    }
                    if (PlaceByName(rig, "Hidden Cove Dock",
                                    new Vector3(-366f, 0f, -14f)))
                        placed++;
                    if (PlaceByName(rig, "Packaging",
                                    new Vector3(-336f, 0f, -16f)))
                        placed++;
                    if (PlaceByName(rig, "Warehouse",
                                    new Vector3(-336f, 0f, 16f)))
                        placed++;
                    dock = FindBuilding("Hidden Cove Dock")
                        as HiddenCoveDock;
                    // Demo diungkap: stok hasil produksi sebelumnya.
                    var pack = FindBuilding("Packaging")
                        as PackagingAndConcealment;
                    if (pack != null)
                        pack.RestoreStock(0, 20, 20, 85,
                                          CoverKind.AvocadoCrates);
                    var ware = FindBuilding("Warehouse")
                        as WarehouseBuilding;
                    if (ware != null) ware.RestoreStock(0, 40, 40);
                    dayRisk = sea.DetectionChance(
                        SeaVesselKind.NightCargoVessel,
                        ConcealmentSystem.UnpackedRating);
                    seaUi.SelectRoute(dock, SeaVesselKind.Speedboat,
                                      true);
                    step = 1; break;
                case 1 when t >= 3.0f: // speedboat berangkat malam
                    seaUi.ClosePanel();
                    ledger.SetDayFraction(0.885f); // malam
                    nightRisk = sea.DetectionChance(
                        SeaVesselKind.Speedboat, 85);
                    sea.ForceNextRoll(99f); // demo: lolos patroli
                    speedboatRoute = seaUi.PressCreateRoute();
                    var boatRoute = sea.RouteFrom(dock);
                    speedboatCargo = boatRoute != null
                        ? boatRoute.cargoAmount : -1;
                    rig.Iso.SetDesired(Coast, 0f, 50f);
                    step = 2; break;
                case 2 when t >= 5.6f: // ikuti ke perairan intl
                    rig.Iso.SetDesired(Offshore, 0f, 58f);
                    step = 3; break;
                case 3 when t >= 8.6f: // tukar muatan selesai
                    shippedAfterBoat = sea.GoodsShipped;
                    vaultAfterBoat = dock != null
                        ? dock.Vault.Stored : -1;
                    rig.Iso.SetDesired(Coast, 0f, 52f);
                    step = 4; break;
                case 4 when t >= 11.6f: // kapal kargo siang hari
                    voyagesAfterBoat = sea.VoyagesCompleted;
                    sea.RemoveRoute(dock);
                    heatBeforeCargo = rig.Economy.GlobalHeat;
                    sea.ForceNextRoll(1f); // demo: terdeteksi
                    seaUi.SelectRoute(dock,
                        SeaVesselKind.NightCargoVessel, false);
                    cargoRoute = seaUi.PressCreateRoute();
                    var cargoRt = sea.RouteFrom(dock);
                    cargoCargo = cargoRt != null
                        ? cargoRt.cargoAmount : -1;
                    rig.Iso.SetDesired(Coast, 0f, 50f);
                    step = 5; break;
                case 5 when t >= 14.8f: // ikuti kapal kargo
                    rig.Iso.SetDesired(Offshore, 0f, 62f);
                    step = 6; break;
                case 6 when t >= 19.4f: // terdeteksi + disita
                    seizedAfterCargo = sea.GoodsSeized;
                    detections = sea.Detections;
                    heatAfterDetect = rig.Economy.GlobalHeat;
                    shippedFinal = sea.GoodsShipped;
                    earnedFinal = sea.DirtyEarned;
                    fuelFinal = sea.FuelSpent;
                    rig.Iso.SetDesired(Coast, 0f, 52f);
                    step = 7; break;
                case 7 when t >= 20.4f: // panel statistik
                    seaUi.OpenPanel();
                    panelStats = seaUi.IsPanelOpen;
                    step = 8; break;
                case 8 when t >= 22.2f: // save + load
                    seaUi.ClosePanel();
                    savedOk = saveManager.SaveGame("preview tahap36");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null && peek.seaRoutes != null &&
                        peek.seaRoutes.Count > 0)
                    {
                        saveRoutes = peek.seaRoutes.Count;
                        saveVessel = peek.seaRoutes[0].vesselKind;
                        savePhase = peek.seaRoutes[0].phase;
                    }
                    loadedOk = saveManager.LoadGame();
                    loadRoutes = sea.Routes.Count;
                    loadPhase = loadRoutes > 0
                        ? (int)sea.Routes[0].phase : -1;
                    loadShipped = sea.GoodsShipped;
                    loadSeized = sea.GoodsSeized;
                    var docksAfter = sea.AllDocks();
                    dock = docksAfter.Count > 0 ? docksAfter[0] : null;
                    loadVault = dock != null ? dock.Vault.Stored : -1;
                    rig.Iso.SetDesired(Coast, 0f, 50f);
                    step = 9; break;
                case 9 when t >= 25.0f: // kapal tiba di dermaga
                    voyagesFinal = sea.VoyagesCompleted;
                    step = 10; break;
            }

            // Kamera mengikuti kapal yang sedang berlayar agar
            // speedboat malam & kapal kargo terlihat jelas.
            if (step >= 2 && step <= 6 && sea.Routes.Count > 0 &&
                sea.Routes[0].vessel != null)
            {
                rig.Iso.smoothing = 8f;
                var vp = sea.Routes[0].vessel.transform.position;
                rig.Iso.SetDesired(
                    new Vector3(vp.x + 6f, 0f, vp.z), 0f, 45f);
            }
            else rig.Iso.smoothing = 2.6f;

            rig.Label.text =
                step <= 1 ? "TAHAP 36 — Hidden Cove Dock di pantai Costa + panel LAUT" :
                step == 2 ? "Speedboat memuat 16 unit tersamar, berangkat MALAM (risiko rendah)" :
                step == 3 ? "Berlayar ke perairan internasional melewati laut barat" :
                step == 4 ? "Tukar muatan lolos — hasil premium masuk brankas dermaga" :
                step == 5 ? "Kapal Kargo Malam muat 40 unit, berangkat SIANG (risiko tinggi)" :
                step == 6 ? "Kapal kargo berlayar ke rendezvous perairan internasional" :
                step == 7 ? "TERDETEKSI patroli laut — 50% muatan disita, Heat melonjak" :
                step == 8 ? "Panel LAUT: statistik pelayaran, sita, hasil & BBM" :
                step == 9 ? "Save + load: rute pulang & statistik pulih dari JSON" :
                             "Kapal tiba kembali di dermaga rahasia saat senja";
            rig.Stats.text =
                "Pelayaran " + sea.VoyagesCompleted +
                "  Terjual " + sea.GoodsShipped +
                "  Disita " + sea.GoodsSeized +
                "  Terdeteksi " + sea.Detections + "x" +
                "  Hasil $" + sea.DirtyEarned.ToString("N0") +
                "  BBM $" + sea.FuelSpent.ToString("N0") +
                "  Heat " + rig.Economy.GlobalHeat.ToString("F0");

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

        bool ok = step == 10 && placed == 3 && panelOpen &&
                  inlandInvalid &&
                  dayRisk > 0.15f && nightRisk >= 0f &&
                  nightRisk < dayRisk * 0.35f &&
                  speedboatRoute && speedboatCargo == 16 &&
                  shippedAfterBoat == 16 && vaultAfterBoat > 4000 &&
                  voyagesAfterBoat >= 1 &&
                  cargoRoute && cargoCargo == 40 &&
                  seizedAfterCargo == 20 && detections == 1 &&
                  heatAfterDetect > heatBeforeCargo + 5f &&
                  shippedFinal == 36 && earnedFinal > 8000 &&
                  fuelFinal > 0 && panelStats &&
                  savedOk && loadedOk && saveRoutes == 1 &&
                  saveVessel == (int)SeaVesselKind.NightCargoVessel &&
                  savePhase ==
                      (int)SeaSmugglingSystem.RoutePhase.SailingBack &&
                  loadRoutes == 1 &&
                  loadPhase ==
                      (int)SeaSmugglingSystem.RoutePhase.SailingBack &&
                  loadShipped == 36 && loadSeized == 20 &&
                  loadVault > 4000 && voyagesFinal >= 2;
        Debug.Log("RECORD_TAHAP36_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " panelAwal=" + panelOpen +
                  " daratTidakSah=" + inlandInvalid +
                  " risikoSiang=" + dayRisk.ToString("F3") +
                  " risikoMalam=" + nightRisk.ToString("F3") +
                  " speedboat=" + speedboatRoute + "/" +
                  speedboatCargo +
                  " terjualBoat=" + shippedAfterBoat +
                  " brankasBoat=$" + vaultAfterBoat +
                  " pelayaranBoat=" + voyagesAfterBoat +
                  " kargo=" + cargoRoute + "/" + cargoCargo +
                  " disita=" + seizedAfterCargo +
                  " terdeteksi=" + detections +
                  " heat=" + heatBeforeCargo.ToString("F1") + "->" +
                  heatAfterDetect.ToString("F1") +
                  " terjualAkhir=" + shippedFinal +
                  " hasil=$" + earnedFinal + " bbm=$" + fuelFinal +
                  " panelStats=" + panelStats +
                  " saveRute=" + saveRoutes + "/" + saveVessel +
                  "/" + savePhase +
                  " loadRute=" + loadRoutes + "/" + loadPhase +
                  " loadTerjual=" + loadShipped +
                  " loadDisita=" + loadSeized +
                  " loadBrankas=$" + loadVault +
                  " pelayaranAkhir=" + voyagesFinal +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
