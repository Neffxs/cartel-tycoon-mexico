using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 34, 1280x720 30fps, ±26 detik:
/// Valle + rekrut Marco/Carmen/Javier & tugaskan -> roster
/// (Lv/poin/bar XP/tombol SKILL) -> panel pohon skill Marco,
/// buka Enforcer T1 -> XP naik Lv3, Enforcer T2+T3
/// (pertahanan +30%) -> Carmen Smuggler T1-T3 (rating pos
/// 40->85, sitaan x0,40, anti-sergap) -> Javier Negotiator
/// T1-T3 (suap pejabat & petugas + gaji/upkeep -35%) ->
/// suap sungguhan harga diskon -> save JSON + load (level/
/// tier/poin pulih) -> hari gaji harian harga diskon ->
/// panel skill akhir semua efek maks.
/// Khusus rekaman (diungkap): modal demo CleanCash $30.000,
/// XP diberi sekaligus via GrantExperience (game normal: XP
/// dari bertugas 0,5/dtk, gaji terbayar, lolos pos, suap,
/// pukul mundur rival), jam pagi ditahan, popup ledger
/// ditutup, truk/van diparkir, save asli dibackup/dipulihkan.
/// Batchmode: -executeMethod RecordTahap34Preview.Run
/// </summary>
public static class RecordTahap34Preview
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

        var rig = PreviewKit.Open("tahap34");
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
        lieutenants.ResetSkills();
        // Modal demo perekaman (diungkap).
        rig.Economy.RestoreState(30000, 0, 40f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(Valle, 0f, 45f);
        rig.Iso.SnapToDesired();
        rig.Label.fontSize = 23;
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 34f);
        rig.Stats.fontSize = 18;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(16f, 2f);
        ledger.SetDayFraction(0.35f);
        weather.ApplyNow();

        BuildingBase FindBuilding(string kind)
        {
            foreach (var b in rig.Economy.Buildings)
                if (b != null && b.buildingName == kind) return b;
            return null;
        }

        int step = 0, placed = 0, roadTiles = 0;
        bool hiredMarco = false, hiredCarmen = false, hiredJavier = false;
        bool assignedAll = false, rosterOpen = false;
        int salaryBase = -1, bribeBase = -1, checkpointBribeBase = -1;
        bool skillMarcoOpen = false, enforcerT1 = false;
        int marcoLevelAfterXp = -1, marcoPointsAfterXp = -1;
        bool enforcerT2 = false, enforcerT3 = false, toastLevel = false;
        float defenseMult = -1f, squadBefore = -1f, squadAfter = -1f;
        int ratingBefore = -1, ratingAfter = -1;
        bool smugglerAll = false, antiAmbush = false;
        float seizureMult = -1f;
        bool negotiatorAll = false;
        int bribeAfter = -1, checkpointBribeAfter = -1, salaryAfter = -1;
        float discount = -1f;
        bool bribeOk = false, checkpointBribeOk = false;
        int cleanBeforeBribes = -1, cleanAfterBribes = -1;
        bool savedOk = false, loadedOk = false;
        int saveSkillCount = -1, saveMarcoTier = -1, saveMarcoLevel = -1;
        int loadMarcoTier = -1, loadCarmenTier = -1, loadJavierTier = -1;
        int loadMarcoLevel = -1;
        int cleanBeforeSalary = -1, cleanAfterSalary = -1;
        int daysBefore = -1, daysAfter = -1;
        bool panelFinal = false;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            for (int c = 0; c < fleet.Couriers.Count; c++)
            {
                if (step < 3 || step > 3)
                {
                    fleet.Couriers[c].ResetJob();
                    fleet.Couriers[c].transform.position = c == 0
                        ? new Vector3(-92f, 0f, 3f)
                        : new Vector3(-150f, 0f, 34f + c * 4f);
                }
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
                case 0 when t >= 0.6f: // bangun + rekrut + tugaskan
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
                    hiredMarco = lieutenants.TryHire(0);   // Marco
                    hiredCarmen = lieutenants.TryHire(5);  // Carmen
                    hiredJavier = lieutenants.TryHire(6);  // Javier
                    assignedAll =
                        lieutenants.TryAssign(0, FindBuilding("Lab")) &&
                        lieutenants.TryAssign(5,
                            FindBuilding("Export Dock")) &&
                        lieutenants.TryAssign(6,
                            FindBuilding("Laundromat"));
                    salaryBase = lieutenants.TotalDailySalary;
                    bribeBase = rival.BribeCost;
                    checkpointBribeBase = checkpoints.BribeCost;
                    squadBefore = diplomacy.SquadPower(0);
                    lieutenantUi.OpenModal();
                    lieutenantUi.SetScroll(0f);
                    rosterOpen = lieutenantUi.IsOpen;
                    step = 1; break;
                case 1 when t >= 3.4f: // panel skill Marco, Enforcer T1
                    lieutenantUi.OpenSkillTree(0);
                    skillMarcoOpen = lieutenantUi.IsSkillTreeOpen;
                    enforcerT1 = lieutenants.TryUnlockSkill(0,
                        LieutenantSkillBranch.Enforcer, 1);
                    lieutenantUi.Refresh();
                    step = 2; break;
                case 2 when t >= 6.2f: // XP -> Lv3, Enforcer T2+T3
                    lieutenants.GrantExperience(0, 200f,
                        "demo perekaman");
                    marcoLevelAfterXp = lieutenants.LevelOf(0);
                    marcoPointsAfterXp = lieutenants.SkillPointsOf(0);
                    toastLevel = lieutenantUi.IsLevelUpVisible;
                    enforcerT2 = lieutenants.TryUnlockSkill(0,
                        LieutenantSkillBranch.Enforcer, 2);
                    enforcerT3 = lieutenants.TryUnlockSkill(0,
                        LieutenantSkillBranch.Enforcer, 3);
                    defenseMult = lieutenants.DefensePowerMultiplier(
                        FindBuilding("Lab"));
                    squadAfter = diplomacy.SquadPower(0);
                    lieutenantUi.Refresh();
                    step = 3; break;
                case 3 when t >= 9.0f: // Carmen Smuggler T1-T3
                    lieutenantUi.OpenSkillTree(5);
                    var courier = fleet.Couriers[0];
                    courier.transform.position =
                        new Vector3(-92f, 0f, 3f);
                    courier.ForceCargoRouteForPreview(
                        FindBuilding("Export Dock"),
                        rig.Economy.Buildings,
                        GoodsKind.ProcessedGoods, 10, 40, CoverKind.None);
                    ratingBefore = checkpoints.EffectiveRating(courier);
                    lieutenants.GrantExperience(5, 200f,
                        "demo perekaman");
                    smugglerAll =
                        lieutenants.TryUnlockSkill(5,
                            LieutenantSkillBranch.Smuggler, 1) &&
                        lieutenants.TryUnlockSkill(5,
                            LieutenantSkillBranch.Smuggler, 2) &&
                        lieutenants.TryUnlockSkill(5,
                            LieutenantSkillBranch.Smuggler, 3);
                    ratingAfter = checkpoints.EffectiveRating(courier);
                    seizureMult = lieutenants.SmugglerSeizureMultiplier;
                    antiAmbush = lieutenants.SmugglerPreventsAmbush;
                    lieutenantUi.Refresh();
                    step = 4; break;
                case 4 when t >= 11.8f: // Javier Negotiator T1-T3
                    lieutenantUi.OpenSkillTree(6);
                    lieutenants.GrantExperience(6, 200f,
                        "demo perekaman");
                    negotiatorAll =
                        lieutenants.TryUnlockSkill(6,
                            LieutenantSkillBranch.Negotiator, 1) &&
                        lieutenants.TryUnlockSkill(6,
                            LieutenantSkillBranch.Negotiator, 2) &&
                        lieutenants.TryUnlockSkill(6,
                            LieutenantSkillBranch.Negotiator, 3);
                    discount = lieutenants.NegotiatorDiscount;
                    bribeAfter = rival.BribeCost;
                    checkpointBribeAfter = checkpoints.BribeCost;
                    salaryAfter = lieutenants.TotalDailySalary;
                    lieutenantUi.Refresh();
                    step = 5; break;
                case 5 when t >= 14.6f: // suap sungguhan harga diskon
                    lieutenantUi.CloseSkillTree();
                    lieutenantUi.OpenModal();
                    lieutenantUi.SetScroll(0.55f);
                    cleanBeforeBribes = rig.Economy.CleanCash;
                    bribeOk = rival.TryBribe();
                    checkpointBribeOk = checkpoints.TryBribeOfficers();
                    cleanAfterBribes = rig.Economy.CleanCash;
                    lieutenantUi.Refresh();
                    step = 6; break;
                case 6 when t >= 17.4f: // save + load
                    savedOk = saveManager.SaveGame("preview tahap34");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null && peek.lieutenantSkills != null)
                    {
                        saveSkillCount = peek.lieutenantSkills.Count;
                        foreach (var sk in peek.lieutenantSkills)
                            if (sk.index == 0)
                            {
                                saveMarcoTier = sk.enforcerTier;
                                saveMarcoLevel = sk.level;
                            }
                    }
                    loadedOk = saveManager.LoadGame();
                    loadMarcoTier = lieutenants.SkillTierOf(0,
                        LieutenantSkillBranch.Enforcer);
                    loadCarmenTier = lieutenants.SkillTierOf(5,
                        LieutenantSkillBranch.Smuggler);
                    loadJavierTier = lieutenants.SkillTierOf(6,
                        LieutenantSkillBranch.Negotiator);
                    loadMarcoLevel = lieutenants.LevelOf(0);
                    lieutenantUi.OpenModal();
                    lieutenantUi.OpenSkillTree(6);
                    step = 7; break;
                case 7 when t >= 20.2f: // hari gaji harian diskon
                    lieutenantUi.CloseSkillTree();
                    lieutenantUi.OpenModal();
                    lieutenantUi.SetScroll(0f);
                    cleanBeforeSalary = rig.Economy.CleanCash;
                    daysBefore = lieutenants.DaysElapsed;
                    lieutenants.Tick(60f); // 1 hari game
                    cleanAfterSalary = rig.Economy.CleanCash;
                    daysAfter = lieutenants.DaysElapsed;
                    lieutenantUi.Refresh();
                    step = 8; break;
                case 8 when t >= 23.0f: // panel akhir Marco
                    lieutenantUi.OpenSkillTree(0);
                    panelFinal = lieutenantUi.IsSkillTreeOpen;
                    rig.Iso.SetDesired(Valle, 0f, 45f);
                    step = 9; break;
            }

            ledger.SetDayFraction(0.35f);
            rig.Label.text =
                step <= 1 ? "TAHAP 34 — Roster letnan: Lv, XP, poin & tombol SKILL" :
                step == 2 ? "Pohon skill Marco: Enforcer T1 terbuka (pertahanan +10%)" :
                step == 3 ? "XP naik Lv3 — Enforcer T3: pertahanan +30%" :
                step == 4 ? "Carmen Smuggler T3: muatan tersembunyi di pos pemeriksaan" :
                step == 5 ? "Javier Negotiator T3: suap & upkeep -35%" :
                step == 6 ? "Suap pejabat + petugas dibayar harga diskon Negotiator" :
                step == 7 ? "Save + load: level, tier skill & poin pulih dari JSON" :
                step == 8 ? "Gaji harian 3 letnan dibayar harga diskon upkeep" :
                             "Spesialisasi lengkap: Smuggler + Enforcer + Negotiator T3";
            rig.Stats.text =
                "Marco " +
                lieutenants.SpecializationNameOf(0) +
                "  Carmen " + lieutenants.SpecializationNameOf(5) +
                "  Javier " + lieutenants.SpecializationNameOf(6) +
                "  Pos +" + lieutenants.SmugglerCheckpointRatingBonus +
                "  Suap/upkeep -" +
                (lieutenants.NegotiatorDiscount * 100f).ToString("F0") +
                "%  Gaji $" + lieutenants.TotalDailySalary + "/hari";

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
                  hiredMarco && hiredCarmen && hiredJavier &&
                  assignedAll && rosterOpen &&
                  salaryBase == 450 && bribeBase == 2750 &&
                  checkpointBribeBase == 600 &&
                  skillMarcoOpen && enforcerT1 &&
                  marcoLevelAfterXp == 3 && marcoPointsAfterXp == 2 &&
                  toastLevel && enforcerT2 && enforcerT3 &&
                  Mathf.Abs(defenseMult - 1.30f) < 0.01f &&
                  squadAfter > squadBefore * 1.2f &&
                  ratingBefore == 40 && ratingAfter == 85 &&
                  smugglerAll && antiAmbush &&
                  Mathf.Abs(seizureMult - 0.40f) < 0.01f &&
                  negotiatorAll &&
                  Mathf.Abs(discount - 0.35f) < 0.01f &&
                  bribeAfter == 1787 && checkpointBribeAfter == 390 &&
                  salaryAfter == 293 &&
                  bribeOk && checkpointBribeOk &&
                  cleanBeforeBribes - cleanAfterBribes ==
                      bribeAfter + checkpointBribeAfter &&
                  savedOk && loadedOk && saveSkillCount >= 3 &&
                  saveMarcoTier == 3 && saveMarcoLevel == 3 &&
                  loadMarcoTier == 3 && loadCarmenTier == 3 &&
                  loadJavierTier == 3 && loadMarcoLevel == 3 &&
                  daysAfter == daysBefore + 1 &&
                  cleanBeforeSalary - cleanAfterSalary == salaryAfter &&
                  panelFinal;
        Debug.Log("RECORD_TAHAP34_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " tileJalan=" + roadTiles +
                  " rekrut=" + hiredMarco + "/" + hiredCarmen + "/" +
                  hiredJavier + " tugas=" + assignedAll +
                  " roster=" + rosterOpen +
                  " gajiDasar=" + salaryBase +
                  " suapDasar=" + bribeBase +
                  " suapPosDasar=" + checkpointBribeBase +
                  " panelMarco=" + skillMarcoOpen +
                  " enforcerT1=" + enforcerT1 +
                  " marcoLevel=" + marcoLevelAfterXp +
                  " marcoPoin=" + marcoPointsAfterXp +
                  " toastLevel=" + toastLevel +
                  " enforcerT3=" + enforcerT3 +
                  " pertahananX=" + defenseMult.ToString("F2") +
                  " regu=" + squadBefore.ToString("F0") + "->" +
                  squadAfter.ToString("F0") +
                  " ratingPos=" + ratingBefore + "->" + ratingAfter +
                  " smugglerT3=" + smugglerAll +
                  " sitaanX=" + seizureMult.ToString("F2") +
                  " antiSergap=" + antiAmbush +
                  " negotiatorT3=" + negotiatorAll +
                  " diskon=" + (discount * 100f).ToString("F0") + "%" +
                  " suap=" + bribeBase + "->" + bribeAfter +
                  " suapPos=" + checkpointBribeBase + "->" +
                  checkpointBribeAfter +
                  " gaji=" + salaryBase + "->" + salaryAfter +
                  " suapDibayar=" + bribeOk + "/" + checkpointBribeOk +
                  " selisihSuap=" +
                  (cleanBeforeBribes - cleanAfterBribes) +
                  " saveSkill=" + saveSkillCount +
                  " saveMarco=T" + saveMarcoTier + "Lv" + saveMarcoLevel +
                  " loadTier=" + loadMarcoTier + "/" + loadCarmenTier +
                  "/" + loadJavierTier + " loadMarcoLv=" + loadMarcoLevel +
                  " hariGaji=" + daysBefore + "->" + daysAfter +
                  " selisihGaji=" +
                  (cleanBeforeSalary - cleanAfterSalary) +
                  " panelAkhir=" + panelFinal +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
