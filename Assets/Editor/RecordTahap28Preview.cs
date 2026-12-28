using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 28, 1280x720 30fps, ±26 detik:
/// Farm + Lab + Laundromat + jalan di Valle Inicial + Warehouse di
/// Llanos (unlock nyata) -> balai kota Valle + wali kota Korup ->
/// teror 3 bintang (2 pos pemeriksaan) + pemilu Valle dimulai,
/// panel WALI KOTA -> danai kampanye 2x $1.500 (dukungan 20->64%)
/// -> pemilu ditutup (waktu dipercepat): kandidat boneka menang,
/// bendera hijau SEKUTU, pos pemeriksaan 2->1 -> heat 100: raid
/// menghindari Valle sekutu, kena bangunan Llanos -> save JSON +
/// load: wali kota sekutu pulih.
/// Khusus rekaman (diungkap di ringkasan): modal demo, pemilu
/// dimulai langsung + penutupan dipercepat, truk/van diparkir,
/// save asli pengguna dibackup dan dipulihkan.
/// Batchmode: -executeMethod RecordTahap28Preview.Run
/// </summary>
public static class RecordTahap28Preview
{
    const float Duration = 26f;
    static readonly Vector3 Valle = new Vector3(-108f, 0f, -8f);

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

    static int ActiveCanvasChildren(Canvas canvas)
    {
        int n = 0;
        for (int i = 0; i < canvas.transform.childCount; i++)
            if (canvas.transform.GetChild(i).gameObject.activeSelf) n++;
        return n;
    }

    public static void Run()
    {
        RoadNetwork.Clear();
        string savePath = SaveLoadManager.SavePath;
        string saveBackup = File.Exists(savePath)
            ? File.ReadAllText(savePath) : null;

        var rig = PreviewKit.Open("tahap28");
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
        int valle = -1, llanos = -1;
        for (int r = 0; r < territory.regions.Length; r++)
        {
            if (territory.regions[r].regionName == "Valle Inicial")
                valle = r;
            if (territory.regions[r].regionName == "Llanos del Centro")
                llanos = r;
        }
        BuildingBase raidTarget = null;
        rig.Economy.OnPoliceRaid += b => raidTarget = b;

        // Modal demo perekaman (diungkap): 3 bangunan + jalan aspal
        // + jalan aspal.
        rig.Economy.RestoreState(60000, 0, 10f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(Valle, 0f, 45f);
        rig.Iso.SnapToDesired();
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 548f);

        int step = 0;
        int placed = 0;
        int roadTiles = 0;
        bool unlockedLlanos = false;
        int mayorCount = mayors.Mayors.Count;
        string valleMayorBefore = "";
        string valleTraitBefore = "";
        int checkpointsBefore = -1, checkpointsAfter = -1;
        int starsBefore = -1;
        bool electionStarted = false, panelSeen = false;
        float supportStart = -1f, supportAfter1 = -1f;
        float supportAfter2 = -1f;
        int cleanBeforeFund = -1, cleanAfterFund = -1;
        bool funded1 = false, funded2 = false;
        bool alliedAfter = false;
        string valleMayorAfter = "";
        int alliedCount = -1, checkpointReduction = -1;
        string raidRegion = "";
        bool raidAvoidedValle = false;
        bool savedOk = false, loadedOk = false;
        int saveAllied = -1, loadAllied = -1;
        int saveWon = -1, loadWon = -1;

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
                case 0 when t >= 0.6f: // bangun Valle + Llanos + jalan
                    if (llanos >= 0)
                        unlockedLlanos = territory.TryUnlock(llanos);
                    if (PlaceByName(rig, "Farm",
                                    new Vector3(-124f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Lab",
                                    new Vector3(-112f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Laundromat",
                                    new Vector3(-100f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Warehouse",
                                    new Vector3(112f, 0f, 14f))) placed++;
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.BeginStroke();
                    roads.DragTo(new Vector3(-132f, 0f, 0f));
                    roads.DragTo(new Vector3(-76f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                    roadTiles = RoadNetwork.TileCount;
                    var vm = mayors.MayorOfRegion(valle);
                    valleMayorBefore = vm.mayorName;
                    valleTraitBefore = vm.TraitText;
                    step = 1; break;
                case 1 when t >= 3.2f: // balai kota Valle dekat
                    rig.Iso.SetDesired(new Vector3(-72f, 0f, 34f),
                                       0f, 55f);
                    step = 2; break;
                case 2 when t >= 6.0f: // teror 3* + pemilu + panel
                    rig.Economy.RestoreTerrorState(50f, 0);
                    checkpoints.SyncToStars();
                    starsBefore = rig.Economy.TerrorStars;
                    checkpointsBefore = checkpoints.CheckpointCount;
                    electionStarted = mayors.StartElection(valle);
                    supportStart = mayors.MayorOfRegion(valle).support;
                    mayorUi.SelectRegion(valle);
                    mayorUi.OpenPanel();
                    panelSeen = mayorUi.IsPanelOpen;
                    cleanBeforeFund = rig.Economy.CleanCash;
                    step = 3; break;
                case 3 when t >= 9.2f: // danai kampanye pertama
                    funded1 = mayorUi.PressFund();
                    supportAfter1 = mayors.MayorOfRegion(valle).support;
                    step = 4; break;
                case 4 when t >= 11.8f: // danai kedua, lewati 50%
                    funded2 = mayorUi.PressFund();
                    supportAfter2 = mayors.MayorOfRegion(valle).support;
                    cleanAfterFund = rig.Economy.CleanCash;
                    step = 5; break;
                case 5 when t >= 14.4f: // tutup pemilu (dipercepat)
                    mayorUi.ClosePanel();
                    rig.Iso.SetDesired(new Vector3(-72f, 0f, 34f),
                                       0f, 55f);
                    mayors.Tick(80f); // khusus rekaman: waktu dipercepat
                    var won = mayors.MayorOfRegion(valle);
                    alliedAfter = won.allied;
                    valleMayorAfter = won.mayorName;
                    alliedCount = mayors.AlliedCount;
                    checkpointReduction = mayors.CheckpointReduction;
                    checkpointsAfter = checkpoints.CheckpointCount;
                    step = 6; break;
                case 6 when t >= 17.6f: // raid menghindari Valle
                    rig.Economy.RestoreState(
                        rig.Economy.CleanCash, 0, 95f);
                    rig.Economy.AddHeat(10f); // heat 100 -> raid
                    if (raidTarget != null)
                    {
                        int ri = territory.RegionIndexAt(
                            raidTarget.transform.position);
                        raidRegion = ri >= 0
                            ? territory.regions[ri].regionName : "?";
                        raidAvoidedValle = ri != valle && ri >= 0;
                        rig.Iso.SetDesired(
                            raidTarget.transform.position, 0f, 40f);
                    }
                    step = 7; break;
                case 7 when t >= 20.6f: // panel: sekutu tercatat
                    mayorUi.SelectRegion(valle);
                    mayorUi.OpenPanel();
                    rig.Iso.SetDesired(Valle, 0f, 45f);
                    step = 8; break;
                case 8 when t >= 23.2f: // save + load wali kota
                    mayorUi.ClosePanel();
                    savedOk = saveManager.SaveGame("preview tahap28");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null && peek.mayors != null)
                    {
                        saveAllied = peek.mayors.FindAll(
                            m => m.allied).Count;
                        saveWon = peek.mayorElectionsWon;
                    }
                    loadedOk = saveManager.LoadGame();
                    loadAllied = mayors.AlliedCount;
                    loadWon = mayors.ElectionsWon;
                    rig.Iso.SetDesired(Valle, 0f, 45f);
                    step = 9; break;
            }

            rig.Label.text =
                step <= 1 ? "TAHAP 28 — Valle + Llanos, tombol WALI KOTA" :
                step == 2 ? "Balai kota Valle: wali kota Korup" :
                step == 3 ? "PEMILU Valle! Teror 3 bintang, 2 pos jaga" :
                step == 4 ? "Danai kampanye $1.500: dukungan naik" :
                step == 5 ? "Danai lagi: dukungan lewat 50%" :
                step == 6 ? "MENANG! Wali kota SEKUTU, pos jaga 2->1" :
                step == 7 ? "Raid menghindari Valle sekutu!" :
                step == 8 ? "Panel: sekutu + efek perlindungan" :
                             "Save + load: wali kota sekutu pulih";
            var selMayor = mayors.MayorOfRegion(valle);
            rig.Stats.text =
                "Wali kota " + mayorCount +
                "  Sekutu " + mayors.AlliedCount +
                "  Pos jaga " + checkpoints.CheckpointCount +
                "  Bintang " + rig.Economy.TerrorStars +
                "  Clean $" + rig.Economy.CleanCash.ToString("N0") +
                (selMayor != null && selMayor.electionActive
                    ? "  Dukungan " + selMayor.support.ToString("F0") + "%"
                    : "") +
                (raidRegion.Length > 0 ? "  Raid kena: " + raidRegion : "");

            PreviewKit.TickWorld(rig, dt);
            maintenance = Object.FindFirstObjectByType<MaintenanceSystem>();
            diplomacy.Tick(dt);
            diplomacyUi.Tick(dt);
            air.Tick(dt);
            airUi.Tick(dt);
            ledger.Tick(dt);
            // ambience.Tick dilewati khusus rekaman 28: plume asap
            // partikel crash di renderer batchmode setelah unlock
            // Llanos (ParticleSystemRenderer segfault).
            ledgerUi.Tick(dt);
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
            rig.Iso.StepSmoothing(dt);
            if (culling != null && i % 15 == 0) culling.Refresh();
            if (audio != null) audio.Tick(dt);
            // Label fase preview (bukan HUD game) tetap di atas frame.
            rig.Label.gameObject.SetActive(true);
            rig.Stats.gameObject.SetActive(true);
            rig.Label.transform.SetAsLastSibling();
            rig.Stats.transform.SetAsLastSibling();
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);

        if (saveBackup != null) File.WriteAllText(savePath, saveBackup);
        else if (File.Exists(savePath)) File.Delete(savePath);

        bool ok = step == 9 && placed == 4 && roadTiles >= 25 &&
                  unlockedLlanos && mayorCount == 10 &&
                  valleTraitBefore == "Korup" &&
                  starsBefore == 3 && checkpointsBefore == 2 &&
                  electionStarted && panelSeen &&
                  supportStart > 19f && supportStart < 21f &&
                  funded1 && supportAfter1 > 41f && supportAfter1 < 43f &&
                  funded2 && supportAfter2 > 63f && supportAfter2 < 65f &&
                  cleanBeforeFund - cleanAfterFund == 3000 &&
                  alliedAfter && alliedCount == 1 &&
                  valleMayorAfter.Length > 0 &&
                  valleMayorAfter != valleMayorBefore &&
                  checkpointReduction == 1 && checkpointsAfter == 1 &&
                  raidAvoidedValle &&
                  savedOk && loadedOk &&
                  saveAllied == 1 && loadAllied == 1 &&
                  saveWon == 1 && loadWon == 1;
        Debug.Log("RECORD_TAHAP28_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " tileJalan=" + roadTiles +
                  " llanosTerbuka=" + unlockedLlanos +
                  " waliKota=" + mayorCount +
                  " valleSebelum=" + valleMayorBefore + "/" +
                  valleTraitBefore +
                  " bintang=" + starsBefore +
                  " posSebelum=" + checkpointsBefore +
                  " pemilu=" + electionStarted +
                  " panel=" + panelSeen +
                  " dukungan=" + supportStart.ToString("F0") + "->" +
                  supportAfter1.ToString("F0") + "->" +
                  supportAfter2.ToString("F0") +
                  " danaTotal=" + (cleanBeforeFund - cleanAfterFund) +
                  " valleSesudah=" + valleMayorAfter +
                  " sekutu=" + alliedCount +
                  " penguranganPos=" + checkpointReduction +
                  " posSesudah=" + checkpointsAfter +
                  " raidKena=" + raidRegion +
                  " raidHindariValle=" + raidAvoidedValle +
                  " saveSekutu=" + saveAllied +
                  " loadSekutu=" + loadAllied +
                  " saveMenang=" + saveWon +
                  " loadMenang=" + loadWon +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
