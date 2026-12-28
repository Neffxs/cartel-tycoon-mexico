using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
    /// Satu rekaman preview TAHAP 39, 1280x720 30fps, ±26 detik:
    /// layar SKENARIO KUSTOM (input kode peta SINALOA77 + slider
    /// CleanCash awal $20.000, agresi polisi x2,0, 5 kartel rival)
    /// -> ACAK SEED -> mulai dengan skenario (kas awal diterapkan,
    /// 12 node resource + 6 situs kota tergenerasi dari seed) ->
    /// seed lain beda peta, seed sama peta sama persis -> Farm
    /// dekat node + Laundromat dekat kota -> PANEN NODE jadi
    /// DirtyCash -> DAGANG KOTA jadi CleanCash legal -> Heat +10
    /// jadi +20 karena agresi x2,0 -> peluang rival 5 vs 0 ->
    /// save JSON + load (seed/penempatan/statistik pulih) ->
    /// panel SKENARIO akhir.
    /// Khusus rekaman (diungkap): semua region dibuka agar
    /// bangunan bisa dekat node/kota hasil seed di mana pun
    /// jatuhnya, serangan rival otomatis mati, popup ditutup,
    /// truk/van diparkir, save asli dibackup/dipulihkan.
    /// Batchmode: -executeMethod RecordTahap39Preview.Run
    /// </summary>
public static class RecordTahap39Preview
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


    // Bangun dekat titik seed: coba cincin offset sampai valid.
    static bool PlaceNear(PreviewKit.Rig rig, string kind, Vector3 center)
    {
        foreach (var option in rig.Placement.buildingOptions)
        {
            var bb = option.GetComponent<BuildingBase>();
            if (bb == null || bb.buildingName != kind) continue;
            rig.Placement.StartPlacement(option);
            foreach (float radius in new[] { 20f, 28f, 36f, 46f, 58f })
            for (int a = 0; a < 12; a++)
            {
                float rad = a * 30f * Mathf.Deg2Rad;
                rig.Placement.MovePreviewTo(center + new Vector3(
                    Mathf.Sin(rad) * radius, 0f,
                    Mathf.Cos(rad) * radius));
                if (!rig.Placement.PreviewIsValid) continue;
                rig.Placement.ConfirmPlacement();
                return true;
            }
            rig.Placement.CancelPlacement();
            return false;
        }
        return false;
    }

    public static void Run()
    {
        RoadNetwork.Clear();
        string savePath = SaveLoadManager.SavePath;
        string saveBackup = File.Exists(savePath)
            ? File.ReadAllText(savePath) : null;

        var rig = PreviewKit.Open("tahap39");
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
        // Demo diungkap: semua region dibuka agar Farm/Laundromat
        // bisa dibangun dekat node/kota hasil seed di mana pun
        // jatuhnya (di game nyata node di region terkunci menunggu
        // region dibuka), modal awal bawaan $5.000.
        var regionStates = new bool[territory.regions.Length];
        for (int r = 0; r < regionStates.Length; r++)
            regionStates[r] = true;
        territory.RestoreUnlocked(regionStates);
        lieutenants.RestoreState(new System.Collections.Generic.List<int>(),
            new System.Collections.Generic.Dictionary<int, BuildingBase>(),
            -1, 0, 0);
        lieutenants.ResetSkills();
        rig.Economy.RestoreState(5000, 0, 0f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(Valle, 0f, 92f);
        rig.Iso.SnapToDesired();
        rig.Label.fontSize = 23;
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 34f);
        rig.Stats.fontSize = 18;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(16f, 2f);
        ledger.SetDayFraction(0.35f);

        CustomScenarioSystem.SeedNode FirstNode(bool town)
        {
            foreach (var n in scenario.Nodes)
                if (n.isTown == town) return n;
            return null;
        }

        int step = 0, placed = 0;
        bool panelOpen = false;
        string randomSeed = "";
        int cleanAfterStart = -1;
        int nodeCount = -1, townCount = -1;
        Vector3 nodePos = Vector3.zero, townPos = Vector3.zero;
        string nodeKind = "", townKind = "";
        int nodeRich = 0, townRich = 0;
        bool deterministic = false, differentSeedDiffers = false;
        bool harvested = false;
        int dirtyBeforeHarvest = -1, dirtyAfterHarvest = -1;
        bool traded = false;
        int cleanBeforeTrade = -1, cleanAfterTrade = -1;
        float heatBefore = -1f, heatAfter = -1f;
        float chance5 = -1f, chance0 = -1f;
        bool savedOk = false, loadedOk = false;
        string saveSeed = "", loadSeed = "";
        int loadHarvests = -1, loadTrades = -1, loadRivals = -1;
        float loadPolice = -1f;
        Vector3 loadNodePos = Vector3.zero;
        bool panelFinal = false;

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
                case 0 when t >= 0.6f: // layar Custom Scenario
                    scenarioUi.OpenPanel();
                    panelOpen = scenarioUi.IsPanelOpen;
                    scenarioUi.SetValues("SINALOA77", 20000, 2.0f, 5);
                    step = 1; break;
                case 1 when t >= 2.6f: // tombol ACAK SEED
                    randomSeed = scenarioUi.PressRandomSeed();
                    step = 2; break;
                case 2 when t >= 4.0f: // mulai dgn skenario pilihan
                    scenarioUi.SetValues("SINALOA77", 20000, 2.0f, 5);
                    scenarioUi.PressStartWithScenario();
                    cleanAfterStart = rig.Economy.CleanCash;
                    nodeCount = scenario.ResourceCount;
                    townCount = scenario.TownCount;
                    var n0 = FirstNode(false);
                    var t0 = FirstNode(true);
                    nodePos = n0.position; nodeKind = n0.kind;
                    nodeRich = n0.richness;
                    townPos = t0.position; townKind = t0.kind;
                    townRich = t0.richness;
                    step = 3; break;
                case 3 when t >= 5.6f: // deterministik + bangun dekat
                    scenario.ApplyScenario("OTRO1234", 20000, 2.0f, 5,
                                           false);
                    differentSeedDiffers =
                        FirstNode(false).position != nodePos;
                    scenario.ApplyScenario("SINALOA77", 20000, 2.0f, 5,
                                           true);
                    deterministic =
                        FirstNode(false).position == nodePos &&
                        FirstNode(true).position == townPos;
                    scenarioUi.ClosePanel();
                    if (PlaceNear(rig, "Farm", nodePos)) placed++;
                    if (PlaceNear(rig, "Laundromat", townPos)) placed++;
                    rig.Iso.SetDesired(nodePos, 0f, 58f);
                    rig.Iso.SnapToDesired();
                    step = 4; break;
                case 4 when t >= 8.6f: // panen node resource
                    scenarioUi.OpenPanel();
                    dirtyBeforeHarvest = rig.Economy.DirtyCash;
                    harvested = scenarioUi.PressHarvest();
                    dirtyAfterHarvest = rig.Economy.DirtyCash;
                    step = 5; break;
                case 5 when t >= 11.0f: // ke situs kota
                    scenarioUi.ClosePanel();
                    rig.Iso.SetDesired(townPos, 0f, 58f);
                    rig.Iso.SnapToDesired();
                    step = 6; break;
                case 6 when t >= 13.4f: // dagang legal kota
                    scenarioUi.OpenPanel();
                    cleanBeforeTrade = rig.Economy.CleanCash;
                    traded = scenarioUi.PressTrade();
                    cleanAfterTrade = rig.Economy.CleanCash;
                    step = 7; break;
                case 7 when t >= 15.8f: // agresi polisi x2.0
                    scenarioUi.ClosePanel();
                    heatBefore = rig.Economy.GlobalHeat;
                    rig.Economy.AddHeat(10f);
                    heatAfter = rig.Economy.GlobalHeat;
                    rig.Iso.SetDesired(nodePos, 0f, 70f);
                    step = 8; break;
                case 8 when t >= 17.8f: // jumlah rival -> peluang
                    chance5 = rival.ThreatChance;
                    scenario.ApplyScenario("SINALOA77", 20000, 2.0f, 0,
                                           false);
                    chance0 = rival.ThreatChance;
                    scenario.ApplyScenario("SINALOA77", 20000, 2.0f, 5,
                                           false);
                    scenarioUi.OpenPanel();
                    step = 9; break;
                case 9 when t >= 19.8f: // save + load JSON
                    scenarioUi.ClosePanel();
                    savedOk = saveManager.SaveGame("preview tahap39");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null) saveSeed = peek.scenarioSeed;
                    loadedOk = saveManager.LoadGame();
                    loadSeed = scenario.Seed;
                    loadHarvests = scenario.Harvests;
                    loadTrades = scenario.Trades;
                    loadRivals = scenario.RivalCount;
                    loadPolice = scenario.PoliceAggression;
                    loadNodePos = FirstNode(false).position;
                    rig.Iso.SetDesired(townPos, 0f, 80f);
                    step = 10; break;
                case 10 when t >= 22.2f: // panel akhir
                    scenarioUi.OpenPanel();
                    panelFinal = scenarioUi.IsPanelOpen;
                    step = 11; break;
            }

            rig.Label.text =
                step <= 1 ? "TAHAP 39 — Layar SKENARIO KUSTOM: kode peta + 3 slider" :
                step == 2 ? "Tombol ACAK SEED membuat kode alfanumerik baru" :
                step == 3 ? "Mulai SINALOA77: CleanCash awal $20.000, polisi x2,0, 5 rival" :
                step == 4 ? "12 node resource + 6 kota dari seed (sama = peta sama)" :
                step == 5 ? "PANEN NODE dekat Farm -> DirtyCash" :
                step == 6 ? "Situs kota hasil seed: rumah + menara + cincin oranye" :
                step == 7 ? "DAGANG KOTA dekat Laundromat -> CleanCash legal" :
                step == 8 ? "Agresi polisi x2,0: Heat +10 jadi +20" :
                step == 9 ? "5 kartel rival: peluang serangan naik (0 = aman)" :
                step == 10 ? "Save + load: seed & penempatan pulih persis" :
                             "Panel SKENARIO: seed, node/kota & statistik";
            rig.Stats.text =
                "Seed " + scenario.Seed +
                "  Node " + scenario.ResourceCount +
                "  Kota " + scenario.TownCount +
                "  Polisi x" + scenario.PoliceAggression.ToString("F1") +
                "  Rival " + scenario.RivalCount +
                "  Panen " + scenario.Harvests + "x" +
                "  Dagang " + scenario.Trades + "x" +
                "  Heat " + rig.Economy.GlobalHeat.ToString("F0") +
                "  Clean $" + rig.Economy.CleanCash.ToString("N0") +
                "  Dirty $" + rig.Economy.DirtyCash.ToString("N0");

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
            scenario.Tick(dt);
            scenarioUi.Tick(dt);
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

        bool ok = step == 11 && panelOpen &&
                  randomSeed.Length == 8 &&
                  cleanAfterStart == 20000 &&
                  nodeCount == CustomScenarioSystem.ResourceNodeCount &&
                  townCount == CustomScenarioSystem.TownSiteCount &&
                  deterministic && differentSeedDiffers &&
                  placed == 2 && harvested &&
                  dirtyAfterHarvest - dirtyBeforeHarvest ==
                      300 * nodeRich &&
                  traded &&
                  cleanAfterTrade - cleanBeforeTrade ==
                      200 * townRich &&
                  heatAfter - heatBefore > 18f &&
                  chance5 > 0.2f && chance0 == 0f &&
                  savedOk && loadedOk &&
                  saveSeed == "SINALOA77" && loadSeed == "SINALOA77" &&
                  loadHarvests == 1 && loadTrades == 1 &&
                  loadRivals == 5 &&
                  Mathf.Abs(loadPolice - 2.0f) < 0.01f &&
                  loadNodePos == nodePos && panelFinal;
        Debug.Log("RECORD_TAHAP39_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " panel=" + panelOpen +
                  " seedAcak=" + randomSeed +
                  " cleanAwal=$" + cleanAfterStart +
                  " node=" + nodeCount + " kota=" + townCount +
                  " node0=" + nodeKind + " x" + nodeRich + " " +
                  nodePos.ToString("F0") +
                  " kota0=" + townKind + " x" + townRich + " " +
                  townPos.ToString("F0") +
                  " deterministik=" + deterministic +
                  " seedBedaBeda=" + differentSeedDiffers +
                  " bangunan=" + placed +
                  " panen=" + harvested + " dirty=$" +
                  dirtyBeforeHarvest + "->" + dirtyAfterHarvest +
                  " dagang=" + traded + " clean=$" +
                  cleanBeforeTrade + "->" + cleanAfterTrade +
                  " heat=" + heatBefore.ToString("F0") + "->" +
                  heatAfter.ToString("F0") +
                  " peluangRival5=" + chance5.ToString("F2") +
                  " peluangRival0=" + chance0.ToString("F2") +
                  " saveSeed=" + saveSeed + " loadSeed=" + loadSeed +
                  " loadPanen=" + loadHarvests +
                  " loadDagang=" + loadTrades +
                  " loadRival=" + loadRivals +
                  " loadPolisi=x" + loadPolice.ToString("F1") +
                  " loadNodeSama=" + (loadNodePos == nodePos) +
                  " panelAkhir=" + panelFinal +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
