using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 21, 1280x720 30fps, ±26 detik:
/// panel POS JAGA (0 bintang, belum ada pos) -> Heat melonjak
/// 2 BINTANG: pos pemeriksaan didirikan di jalan aspal
/// (barikade, mobil patroli, petugas, rambu STOP) -> truk
/// muatan tanpa samaran (rating 35%) dihentikan & diperiksa:
/// 3/5 unit DISITA -> suap petugas lewat panel -> truk kedua
/// DILOLOSKAN petugas disuap -> raid 3 BINTANG: pos kedua
/// didirikan, suap habis (waktu dipercepat) -> truk ketiga
/// gagal telak: PENYERGAPAN, 5/5 disita + denda $400 ->
/// save JSON + load: statistik pos pulih -> keadaan tenang:
/// bintang turun, semua pos ditarik.
/// Khusus rekaman (diungkap di ringkasan): modal demo
/// CleanCash, heat dinaikkan bertahap, posisi pos pertama
/// dipaksa di depan kamera, muatan+rute truk dipaksa, guliran
/// pemeriksaan dipaksa, sisa suap dipercepat habis, save asli
/// pengguna dibackup dan dipulihkan.
/// Batchmode: -executeMethod RecordTahap21Preview.Run
/// </summary>
public static class RecordTahap21Preview
{
    const float Duration = 26f;
    static readonly Vector3 Focus = new Vector3(-96f, 0f, 0f);
    static readonly Vector3 PosPoint = new Vector3(-98f, 0f, 0f);

    static bool PlaceByName(PreviewKit.Rig rig, string kind, Vector3 pos)
    {
        foreach (var option in rig.Placement.buildingOptions)
        {
            var bb = option.GetComponent<BuildingBase>();
            if (bb == null || bb.buildingName != kind) continue;
            rig.Placement.StartPlacement(option);
            rig.Placement.MovePreviewTo(pos);
            rig.Placement.ConfirmPlacement();
            return true;
        }
        return false;
    }

    static BuildingBase FindBuilding(PreviewKit.Rig rig, string kind)
    {
        BuildingBase best = null;
        foreach (BuildingBase b in rig.Economy.Buildings)
            if (b != null && b.buildingName == kind && (best == null ||
                Vector3.Distance(b.transform.position, Focus) <
                Vector3.Distance(best.transform.position, Focus)))
                best = b;
        return best;
    }

    public static void Run()
    {
        RoadNetwork.Clear();
        string savePath = SaveLoadManager.SavePath;
        string saveBackup = File.Exists(savePath)
            ? File.ReadAllText(savePath) : null;

        var rig = PreviewKit.Open("tahap21");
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
        Object.FindFirstObjectByType<BuildingUpgradeUI>().Init(canvas);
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
        storyUi.HideDialogue(); // fokus rekaman: pos pemeriksaan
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
        rig.Economy.RestoreTerrorState(0f, 0);
        checkpoints.ResetCheckpoints();
        var checkpointUi = Object.FindFirstObjectByType<CheckpointUI>();
        checkpointUi.Init(canvas);
        checkpointUi.ClosePanel();
        checkpointUi.CloseBanner();

        // Modal demo perekaman (diungkap di ringkasan).
        rig.Economy.AddCleanCash(20000);

        rig.Iso.smoothing = 2.4f;
        rig.Iso.SetDesired(Focus, 45f, 48f);
        rig.Iso.SnapToDesired();
        rig.Label.rectTransform.anchoredPosition = new Vector2(330f, 256f);
        rig.Label.rectTransform.sizeDelta = new Vector2(800f, 40f);
        rig.Label.fontSize = 28;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(300f, 222f);
        rig.Stats.rectTransform.sizeDelta = new Vector2(900f, 34f);
        rig.Stats.fontSize = 18;

        CourierVehicle Truck(int index) =>
            fleet.Couriers[Mathf.Min(index, fleet.Couriers.Count - 1)];

        bool SendTruck(int index, float roll)
        {
            var truck = Truck(index);
            truck.transform.position = new Vector3(-116f, 0f, 0f);
            truck.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            checkpoints.ForceNextRoll(roll);
            var dock = FindBuilding(rig, "Export Dock");
            bool ok = truck.ForceCargoRouteForPreview(
                dock, rig.Economy.Buildings, GoodsKind.ProcessedGoods,
                5, ConcealmentSystem.UnpackedRating, CoverKind.None);
            Debug.Log("TAHAP21_PREVIEW_KIRIM truk=" + index +
                      " ruteOk=" + ok + " rollDipaksa=" + roll);
            return ok;
        }

        int step = 0;
        bool savedOk = false, loadedOk = false;
        int stars2 = -1, posAt2 = -1;
        int seizedAfter1 = -1, cargoAfter1 = -1;
        int cleanBeforeBribe = -1, cleanAfterBribe = -1;
        int passedAfterBribe = -1;
        int stars3 = -1, posAt3 = -1;
        bool bribeExpired = false;
        int seizedAfterAmbush = -1, ambushes = -1;
        int cleanBeforeAmbush = -1;
        int inspSaved = -1, inspLoaded = -1;
        int seizedSaved = -1, seizedLoaded = -1;
        int bribesSaved = -1, bribesLoaded = -1;
        int posFinal = -1;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            switch (step)
            {
                case 0 when t >= 0.6f: // bangunan + jalan + panel
                    PlaceByName(rig, "Export Dock",
                                new Vector3(-82f, 0f, -14f));
                    PlaceByName(rig, "Laundromat",
                                new Vector3(-82f, 0f, 14f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.BeginStroke();
                    roads.DragTo(new Vector3(-124f, 0f, 0f));
                    roads.DragTo(new Vector3(-70f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                    lieutenants.TryHire(0);
                    lieutenants.TryAssign(0,
                        FindBuilding(rig, "Export Dock"));
                    checkpointUi.OpenPanel();
                    step = 1; break;
                case 1 when t >= 2.8f: // 2 bintang: pos didirikan
                    rig.Economy.AddHeat(90f); // teror 27 = 2 bintang
                    stars2 = rig.Economy.TerrorStars;
                    checkpoints.SyncToStars();
                    checkpoints.ForceFirstCheckpointAt(PosPoint);
                    posAt2 = checkpoints.CheckpointCount;
                    checkpointUi.Refresh();
                    step = 2; break;
                case 2 when t >= 4.4f: // truk 1: diperiksa, disita
                    checkpointUi.ClosePanel();
                    checkpointUi.CloseBanner();
                    terrorUi.CloseBanner();
                    SendTruck(0, 50f); // rating 35 -> sita sebagian
                    step = 3; break;
                case 3 when t >= 9.0f: // suap petugas lewat panel
                    seizedAfter1 = checkpoints.CargoSeizedUnits;
                    cargoAfter1 = Truck(0).CargoAmount;
                    cleanBeforeBribe = rig.Economy.CleanCash;
                    checkpointUi.OpenPanel();
                    step = 4; break;
                case 4 when t >= 10.0f:
                    checkpointUi.PressBribe();
                    cleanAfterBribe = rig.Economy.CleanCash;
                    step = 5; break;
                case 5 when t >= 10.9f: // truk 2: diloloskan suap
                    checkpointUi.ClosePanel();
                    SendTruck(1, 95f); // roll buruk, tapi disuap
                    step = 6; break;
                case 6 when t >= 15.0f: // raid: 3 bintang, pos ke-2
                    passedAfterBribe = checkpoints.InspectionsPassed;
                    // Parkir kendaraan lain jauh dari pos agar
                    // tidak ada pemeriksaan liar di luar naskah.
                    Truck(1).ResetJob();
                    Truck(1).transform.position =
                        new Vector3(-124f, 0f, 24f);
                    foreach (var van in fleet.Vans)
                    {
                        van.ResetJob();
                        van.transform.position =
                            new Vector3(-120f, 0f, 28f);
                    }
                    checkpointUi.CloseBanner();
                    rig.Economy.AddHeat(10f); // heat 100 -> raid, teror 3 bintang
                    stars3 = rig.Economy.TerrorStars;
                    checkpoints.SyncToStars();
                    // Suap dipercepat habis (simulasi waktu berlalu);
                    // pos pertama dikembalikan ke depan kamera.
                    checkpoints.Tick(121f);
                    bribeExpired = !checkpoints.OfficersBribed;
                    checkpoints.ForceFirstCheckpointAt(PosPoint);
                    posAt3 = checkpoints.CheckpointCount;
                    cleanBeforeAmbush = rig.Economy.CleanCash;
                    step = 7; break;
                case 7 when t >= 16.2f: // truk 3: penyergapan
                    checkpointUi.CloseBanner();
                    terrorUi.CloseBanner();
                    SendTruck(0, 95f); // rating 35, margin 60
                    step = 8; break;
                case 8 when t >= 22.4f: // save + load
                    seizedAfterAmbush = checkpoints.CargoSeizedUnits;
                    ambushes = checkpoints.AmbushCount;
                    savedOk = saveManager.SaveGame("preview tahap21");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                    {
                        inspSaved = peek.checkpointInspections;
                        seizedSaved = peek.checkpointSeizedUnits;
                        bribesSaved = peek.checkpointBribesPaid;
                    }
                    loadedOk = saveManager.LoadGame();
                    inspLoaded = checkpoints.InspectionsTotal;
                    seizedLoaded = checkpoints.CargoSeizedUnits;
                    bribesLoaded = checkpoints.BribesPaid;
                    checkpoints.ForceFirstCheckpointAt(PosPoint);
                    checkpointUi.OpenPanel();
                    step = 9; break;
                case 9 when t >= 24.6f: // tenang: pos ditarik
                    checkpointUi.ClosePanel();
                    rig.Economy.ReduceHeat(rig.Economy.GlobalHeat);
                    rig.Economy.RestoreTerrorState(
                        10f, rig.Economy.Reputation);
                    checkpoints.SyncToStars();
                    posFinal = checkpoints.CheckpointCount;
                    step = 10; break;
            }

            rig.Iso.SetDesired(Focus, 45f, 48f);
            rig.Label.text =
                step <= 1 ? "TAHAP 21 — Pos pemeriksaan jalan raya" :
                step == 2 ? "2 BINTANG: pos pemeriksaan didirikan!" :
                step == 3 ? "Truk tanpa samaran (35%) diperiksa..." :
                step == 4 ? "3/5 unit DISITA di pos! Suap petugas?" :
                step == 5 ? "Petugas disuap: kurir diloloskan 120 dtk" :
                step == 6 ? "Truk diloloskan petugas yang disuap" :
                step == 7 ? "Raid! 3 BINTANG: pos kedua, suap habis" :
                step == 8 ? "Suap habis: truk ketiga diperiksa..." :
                step == 9 ? "Save + load: statistik pos pulih" :
                             "Tenang: bintang turun, pos ditarik";
            rig.Stats.text =
                "Heat " + rig.Economy.GlobalHeat.ToString("F0") +
                "  Teror " + rig.Economy.TerrorStars + "/5" +
                "  Pos " + checkpoints.CheckpointCount +
                "  Suap " + (checkpoints.OfficersBribed
                    ? Mathf.CeilToInt(checkpoints.BribeSecondsLeft) + "s"
                    : "-") +
                "  Periksa " + checkpoints.InspectionsTotal +
                " lolos " + checkpoints.InspectionsPassed +
                " sita " + checkpoints.CargoSeizedUnits +
                " sergap " + checkpoints.AmbushCount;

            rig.Economy.Tick(dt);
            contracts.Tick(dt);
            response.Tick(dt);
            checkpoints.Tick(dt);
            terrorUi.Tick(dt);
            checkpointUi.Tick(dt);
            rig.Placement.RefreshFloatingButtons();
            rig.Hud.Refresh();
            fleet.Tick(dt);
            rival.Tick(dt);
            story.Tick(dt);
            storyUi.Tick(dt);
            concealmentUi.Tick(dt);
            minimap.Tick(dt);
            rig.Iso.StepSmoothing(dt);
            if (culling != null && i % 15 == 0) culling.Refresh();
            if (audio != null) audio.Tick(dt);
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);

        if (saveBackup != null) File.WriteAllText(savePath, saveBackup);
        else if (File.Exists(savePath)) File.Delete(savePath);

        bool ok = step == 10 && savedOk && loadedOk &&
                  stars2 == 2 && posAt2 == 1 &&
                  seizedAfter1 == 3 && cargoAfter1 == 2 &&
                  cleanBeforeBribe - cleanAfterBribe == 900 &&
                  passedAfterBribe == 1 &&
                  stars3 == 3 && posAt3 == 2 && bribeExpired &&
                  seizedAfterAmbush == 8 && ambushes == 1 &&
                  inspSaved == 3 && inspLoaded == 3 &&
                  seizedSaved == 8 && seizedLoaded == 8 &&
                  bribesSaved == 1 && bribesLoaded == 1 &&
                  posFinal == 0;
        Debug.Log("RECORD_TAHAP21_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bintang2=" + stars2 + " pos2=" + posAt2 +
                  " sita1=" + seizedAfter1 +
                  " sisaMuatan1=" + cargoAfter1 +
                  " biayaSuap=" + (cleanBeforeBribe - cleanAfterBribe) +
                  " lolosSuap=" + passedAfterBribe +
                  " bintang3=" + stars3 + " pos3=" + posAt3 +
                  " suapHabis=" + bribeExpired +
                  " sitaTotal=" + seizedAfterAmbush +
                  " sergap=" + ambushes +
                  " cleanSblmSergap=" + cleanBeforeAmbush +
                  " periksaSave=" + inspSaved + "->" + inspLoaded +
                  " sitaSave=" + seizedSaved + "->" + seizedLoaded +
                  " suapSave=" + bribesSaved + "->" + bribesLoaded +
                  " posAkhir=" + posFinal +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
