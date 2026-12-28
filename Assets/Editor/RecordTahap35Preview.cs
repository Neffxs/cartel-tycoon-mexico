using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 35, 1280x720 30fps, ±26 detik:
/// Valle + panel 20 pencapaian (progres nyata, skin terkunci)
/// -> total cuci jangka panjang $100.000 tercapai: toast
/// antre + hadiah CleanCash + skin Kendaraan Emas terbuka ->
/// pasang skin emas (truk/van jadi emas) -> raid polisi nyata
/// saat teror bintang 5: pencapaian Tak Tersentuh DEA +
/// Kendaraan Taktis terbuka & dipasang -> semua region
/// terbuka: Penguasa Meksiko + Markas Emas dipasang (bangunan
/// markas emas + bendera) -> panel bawah (baris TERBUKA) ->
/// save JSON + load (pencapaian & kedua skin pulih) ->
/// lepas skin kendaraan (material asli pulih) -> pasang lagi.
/// Khusus rekaman (diungkap): modal demo CleanCash $30.000,
/// total cuci $100.000 & semua region dibuka sekaligus
/// mewakili progres jangka panjang (game normal: dicuci/
/// dibuka bertahap), teror diset bintang 5 sebelum raid
/// dipicu heat nyata, antrean toast dimajukan manual antar
/// fase, jam pagi ditahan, popup ledger ditutup, truk/van
/// diparkir terlihat, save asli dibackup/dipulihkan.
/// Batchmode: -executeMethod RecordTahap35Preview.Run
/// </summary>
public static class RecordTahap35Preview
{
    const float Duration = 26f;
    static readonly Vector3 Valle = new Vector3(-100f, 0f, -8f);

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

        var rig = PreviewKit.Open("tahap35");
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
        lieutenants.RestoreState(new System.Collections.Generic.List<int>(),
            new System.Collections.Generic.Dictionary<int, BuildingBase>(),
            -1, 0, 0);
        lieutenants.ResetSkills();
        // Modal demo perekaman (diungkap).
        rig.Economy.RestoreState(30000, 0, 10f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(Valle, 0f, 45f);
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

        int step = 0, placed = 0, roadTiles = 0;
        bool panelOpen = false;
        int unlockedStart = -1, cleanStart = -1;
        bool goldenVehicleLockedAtStart = false;
        int unlockedAfterLaunder = -1, cleanAfterLaunder = -1;
        int rewardAfterLaunder = -1;
        bool toastSeen = false, goldenVehicleUnlocked = false;
        bool goldenEquipped = false;
        int skinnedVehiclesGolden = -1;
        bool raidToast = false, tacticalUnlocked = false;
        bool tacticalEquipped = false;
        int raids = -1, fiveStarRaids = -1, terrorStars = -1;
        int regionsUnlocked = -1, totalRegions = -1;
        bool goldenHqUnlocked = false, goldenHqEquipped = false;
        int skinnedHq = -1;
        bool hqFlag = false;
        string hqName = "";
        bool panelBottom = false;
        bool savedOk = false, loadedOk = false;
        int saveUnlocked = -1, saveVehicleSkin = -1, saveHqSkin = -1;
        int loadUnlocked = -1, loadSkinnedVehicles = -1;
        int loadSkinnedHq = -1;
        bool skinRemoved = false;
        int skinnedAfterRemove = -1;
        bool goldenReequipped = false;
        int unlockedFinal = -1;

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
                    : new Vector3(-108f, 0f, 3f);
                fleet.Couriers[c].transform.rotation =
                    Quaternion.Euler(0f, 90f, 0f);
            }
            foreach (var van in fleet.Vans)
            {
                van.ResetJob();
                van.transform.position = new Vector3(-84f, 0f, 3f);
                van.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            }

            switch (step)
            {
                case 0 when t >= 0.6f: // bangun + panel awal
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
                    achievements.CheckAchievements();
                    unlockedStart = achievements.UnlockedCount;
                    cleanStart = rig.Economy.CleanCash;
                    goldenVehicleLockedAtStart =
                        !achievements.IsSkinUnlocked(SkinKind.Golden, true);
                    achievementUi.CloseToast();
                    achievementUi.OpenPanel();
                    achievementUi.SetScroll(0f);
                    panelOpen = achievementUi.IsPanelOpen;
                    step = 1; break;
                case 1 when t >= 3.4f: // cuci $100k -> toast + hadiah
                    achievementUi.ClosePanel();
                    var laundry = FindBuilding("Laundromat")
                        as LaunderingBuilding;
                    // Demo diungkap: total cuci jangka panjang.
                    if (laundry != null) laundry.RestoreTotal(100000);
                    achievements.CheckAchievements();
                    unlockedAfterLaunder = achievements.UnlockedCount;
                    cleanAfterLaunder = rig.Economy.CleanCash;
                    rewardAfterLaunder = achievements.TotalRewardCash;
                    goldenVehicleUnlocked =
                        achievements.IsSkinUnlocked(SkinKind.Golden, true);
                    toastSeen = achievementUi.IsToastVisible;
                    step = 2; break;
                case 2 when t >= 6.2f: // toast berikutnya + skin emas
                    achievementUi.CloseToast();
                    achievementUi.CloseToast();
                    goldenEquipped =
                        achievements.TrySetVehicleSkin(SkinKind.Golden);
                    skinnedVehiclesGolden =
                        achievements.SkinnedVehicleRendererCount;
                    achievementUi.Refresh();
                    step = 3; break;
                case 3 when t >= 9.0f: // raid bintang 5 nyata
                    achievementUi.CloseToast();
                    rig.Economy.RestoreTerrorState(100f, 0);
                    terrorStars = rig.Economy.TerrorStars;
                    rig.Economy.RestoreState(rig.Economy.CleanCash,
                                             rig.Economy.DirtyCash, 99f);
                    rig.Economy.AddHeat(5f); // heat 100 -> raid polisi
                    raids = achievements.RaidsSurvived;
                    fiveStarRaids = achievements.FiveStarRaidsSurvived;
                    tacticalUnlocked = achievements.IsSkinUnlocked(
                        SkinKind.Tactical, true);
                    raidToast = achievementUi.IsToastVisible;
                    step = 4; break;
                case 4 when t >= 11.8f: // pasang kendaraan taktis
                    achievementUi.CloseToast();
                    achievementUi.CloseToast();
                    tacticalEquipped = achievements.TrySetVehicleSkin(
                        SkinKind.Tactical);
                    rig.Economy.ReduceHeat(80f);
                    achievementUi.Refresh();
                    step = 5; break;
                case 5 when t >= 14.6f: // semua region + markas emas
                    // Demo diungkap: progres wilayah jangka panjang.
                    var states = new bool[territory.regions.Length];
                    for (int r = 0; r < states.Length; r++)
                        states[r] = true;
                    territory.RestoreUnlocked(states);
                    achievements.CheckAchievements();
                    regionsUnlocked = achievements.UnlockedRegions;
                    totalRegions = achievements.TotalRegions;
                    goldenHqUnlocked = achievements.IsSkinUnlocked(
                        SkinKind.Golden, false);
                    goldenHqEquipped =
                        achievements.TrySetHeadquartersSkin(
                            SkinKind.Golden);
                    skinnedHq =
                        achievements.SkinnedHeadquartersRendererCount;
                    hqFlag = achievements.HeadquartersFlagVisible;
                    hqName = achievements.Headquarters != null
                        ? achievements.Headquarters.buildingName : "";
                    step = 6; break;
                case 6 when t >= 17.4f: // panel bawah: baris terbuka
                    for (int q = 0; q < 8; q++)
                        achievementUi.CloseToast();
                    achievementUi.OpenPanel();
                    achievementUi.SetScroll(1f);
                    panelBottom = achievementUi.IsPanelOpen;
                    step = 7; break;
                case 7 when t >= 20.2f: // save + load
                    achievementUi.ClosePanel();
                    savedOk = saveManager.SaveGame("preview tahap35");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null && peek.achievementsUnlocked != null)
                    {
                        saveUnlocked = peek.achievementsUnlocked.Count;
                        saveVehicleSkin = peek.vehicleSkin;
                        saveHqSkin = peek.headquartersSkin;
                    }
                    loadedOk = saveManager.LoadGame();
                    achievements.RefreshSkins();
                    loadUnlocked = achievements.UnlockedCount;
                    loadSkinnedVehicles =
                        achievements.SkinnedVehicleRendererCount;
                    loadSkinnedHq =
                        achievements.SkinnedHeadquartersRendererCount;
                    step = 8; break;
                case 8 when t >= 23.0f: // lepas skin lalu pasang emas
                    skinRemoved =
                        achievements.TrySetVehicleSkin(SkinKind.None);
                    skinnedAfterRemove =
                        achievements.SkinnedVehicleRendererCount;
                    goldenReequipped =
                        achievements.TrySetVehicleSkin(SkinKind.Golden);
                    unlockedFinal = achievements.UnlockedCount;
                    achievementUi.OpenPanel();
                    achievementUi.SetScroll(0f);
                    rig.Iso.SetDesired(Valle, 0f, 45f);
                    step = 9; break;
            }

            ledger.SetDayFraction(0.35f);
            rig.Label.text =
                step <= 1 ? "TAHAP 35 — Panel 20 pencapaian: progres nyata, skin masih terkunci" :
                step == 2 ? "Cuci $100.000 tercapai — toast pencapaian + hadiah CleanCash" :
                step == 3 ? "Skin Kendaraan Emas terpasang: truk & van jadi emas" :
                step == 4 ? "Raid polisi bintang 5 dilewati — Tak Tersentuh DEA terbuka" :
                step == 5 ? "Skin Kendaraan Taktis terpasang: armada hitam-olive matte" :
                step == 6 ? "Semua region dikuasai — Markas Emas + bendera terpasang" :
                step == 7 ? "Daftar pencapaian: baris TERBUKA berwarna emas" :
                step == 8 ? "Save + load: pencapaian & kedua skin pulih dari JSON" :
                             "Skin dilepas (material asli pulih) lalu emas dipasang lagi";
            rig.Stats.text =
                "Pencapaian " + achievements.UnlockedCount + "/" +
                achievements.TotalCount +
                "  Hadiah $" + achievements.TotalRewardCash +
                "  Kendaraan " +
                achievements.SkinName(achievements.VehicleSkin, true) +
                "  Markas " +
                achievements.SkinName(achievements.HeadquartersSkin,
                                      false) +
                "  Region " + achievements.UnlockedRegions + "/" +
                achievements.TotalRegions;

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
                  panelOpen && unlockedStart >= 1 &&
                  goldenVehicleLockedAtStart &&
                  unlockedAfterLaunder >= unlockedStart + 2 &&
                  cleanAfterLaunder > cleanStart &&
                  rewardAfterLaunder >= 6250 &&
                  toastSeen && goldenVehicleUnlocked &&
                  goldenEquipped && skinnedVehiclesGolden > 0 &&
                  terrorStars == 5 && raids >= 1 && fiveStarRaids >= 1 &&
                  tacticalUnlocked && raidToast && tacticalEquipped &&
                  regionsUnlocked == totalRegions && totalRegions > 3 &&
                  goldenHqUnlocked && goldenHqEquipped && skinnedHq > 0 &&
                  hqFlag && panelBottom &&
                  savedOk && loadedOk && saveUnlocked >= 6 &&
                  saveVehicleSkin == (int)SkinKind.Tactical &&
                  saveHqSkin == (int)SkinKind.Golden &&
                  loadUnlocked == saveUnlocked &&
                  loadSkinnedVehicles > 0 && loadSkinnedHq > 0 &&
                  skinRemoved && skinnedAfterRemove == 0 &&
                  goldenReequipped && unlockedFinal >= 6;
        Debug.Log("RECORD_TAHAP35_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " tileJalan=" + roadTiles +
                  " panelAwal=" + panelOpen +
                  " terbukaAwal=" + unlockedStart +
                  " emasTerkunciAwal=" + goldenVehicleLockedAtStart +
                  " terbukaSetelahCuci=" + unlockedAfterLaunder +
                  " clean=" + cleanStart + "->" + cleanAfterLaunder +
                  " hadiah=" + rewardAfterLaunder +
                  " toast=" + toastSeen +
                  " emasKendaraan=" + goldenVehicleUnlocked + "/" +
                  goldenEquipped + " rendererEmas=" +
                  skinnedVehiclesGolden +
                  " bintang=" + terrorStars + " raid=" + raids +
                  " raidBintang5=" + fiveStarRaids +
                  " taktis=" + tacticalUnlocked + "/" +
                  tacticalEquipped + " toastRaid=" + raidToast +
                  " region=" + regionsUnlocked + "/" + totalRegions +
                  " markasEmas=" + goldenHqUnlocked + "/" +
                  goldenHqEquipped + " rendererMarkas=" + skinnedHq +
                  " bendera=" + hqFlag + " markas=" + hqName +
                  " panelBawah=" + panelBottom +
                  " saveTerbuka=" + saveUnlocked +
                  " saveSkin=" + saveVehicleSkin + "/" + saveHqSkin +
                  " loadTerbuka=" + loadUnlocked +
                  " loadRenderer=" + loadSkinnedVehicles + "/" +
                  loadSkinnedHq +
                  " lepasSkin=" + skinRemoved + "/" +
                  skinnedAfterRemove +
                  " pasangLagi=" + goldenReequipped +
                  " terbukaAkhir=" + unlockedFinal +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
