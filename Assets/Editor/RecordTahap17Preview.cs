using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 17, 1280x720 30fps, ±28 detik:
/// panel SAMARAN (3 cover komoditas legal) -> bangun Packaging
/// (tombol toolbar PACKING baru) -> rantai nyata Farm-Lab-Packaging-
/// Export Dock, kiriman tersamar Kaleng Kopi LOLOS checkpoint ->
/// ganti Peti Alpukat, kiriman DISITA + Heat melonjak -> ganti
/// Suku Cadang rating 92% lolos lagi -> save JSON + load, cover +
/// statistik inspeksi + bangunan Packaging pulih persis.
/// Guliran inspeksi dipaksa (ForceNextRoll) khusus rekaman agar
/// lolos &amp; sita dua-duanya terlihat; di game guliran acak 0-100
/// melawan rating. Modal demo CleanCash ditambah khusus rekaman,
/// waktu dunia dipercepat x12, save asli pengguna dibackup dan
/// dipulihkan di akhir.
/// Batchmode: -executeMethod RecordTahap17Preview.Run
/// </summary>
public static class RecordTahap17Preview
{
    const float Duration = 28f;
    const float WorldSpeed = 12f; // percepatan dunia khusus rekaman
    static readonly Vector3 Valle = new Vector3(-102f, 0f, 4f);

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

    static PackagingAndConcealment FindPacker(PreviewKit.Rig rig)
    {
        foreach (BuildingBase b in rig.Economy.Buildings)
            if (b is PackagingAndConcealment pk) return pk;
        return null;
    }

    public static void Run()
    {
        RoadNetwork.Clear();
        string savePath = SaveLoadManager.SavePath;
        string saveBackup = File.Exists(savePath)
            ? File.ReadAllText(savePath) : null;

        var rig = PreviewKit.Open("tahap17");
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
        Object.FindFirstObjectByType<LieutenantUI>().Init(canvas);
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
        storyUi.HideDialogue(); // fokus rekaman: penyamaran
        var concealment = Object.FindFirstObjectByType<ConcealmentSystem>();
        concealment.Init();
        var concealmentUi = Object.FindFirstObjectByType<ConcealmentUI>();
        concealmentUi.Init(canvas);
        concealmentUi.OpenPanel();

        // Modal demo perekaman (diungkap di ringkasan) + guliran
        // pertama dipaksa lolos agar terlihat di video pendek.
        rig.Economy.AddCleanCash(30000);
        concealment.ForceNextRoll(20f);

        rig.Iso.smoothing = 2.4f;
        rig.Iso.SetDesired(Valle, 45f, 62f);
        rig.Iso.SnapToDesired();
        // Label fase di atas tengah agar tidak tertutup panel SAMARAN.
        rig.Label.rectTransform.anchoredPosition = new Vector2(460f, 238f);
        rig.Label.rectTransform.sizeDelta = new Vector2(640f, 40f);
        rig.Label.fontSize = 28;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(460f, 204f);
        rig.Stats.rectTransform.sizeDelta = new Vector2(640f, 34f);
        rig.Stats.fontSize = 21;

        int step = 0;
        float stepAt = 0f;
        float heatBeforeSeizure = -1f, heatAfterSeizure = -1f;
        int passedAtSeizureStep = 0;
        bool savedOk = false, loadedOk = false;
        int cleanAtSave = -1, cleanAfterLoad = -1;
        int savedCover = -1, savedPassed = -1, savedFailed = -1;
        int packersAfterLoad = 0;
        int passedAtLoad = -1, failedAtLoad = -1;
        CoverKind coverAfterLoad = CoverKind.None;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            switch (step)
            {
                case 0 when t >= 0.6f: // rantai dasar + jalan + truk
                    PlaceByName(rig, "Farm", new Vector3(-116f, 0f, 12f));
                    PlaceByName(rig, "Lab", new Vector3(-98f, 0f, 14f));
                    PlaceByName(rig, "Warehouse",
                                new Vector3(-82f, 0f, -14f));
                    PlaceByName(rig, "Export Dock",
                                new Vector3(-100f, 0f, -14f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.DragTo(new Vector3(-120f, 0f, 0f));
                    roads.DragTo(new Vector3(-76f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                    fleet.BuyTruck(); fleet.BuyTruck();
                    step = 1; stepAt = t; break;
                case 1 when t >= stepAt + 1.8f: // bangun Packaging
                    concealmentUi.ClosePanel();
                    PlaceByName(rig, "Packaging",
                                new Vector3(-118f, 0f, -8f));
                    concealmentUi.Refresh();
                    step = 2; stepAt = t; break;
                case 2 when t >= stepAt + 1.6f: // pilih Kaleng Kopi
                    concealmentUi.OpenPanel();
                    concealmentUi.PressCover(1);
                    step = 3; stepAt = t; break;
                case 3 when t >= stepAt + 1.4f &&
                            concealmentUi.IsPanelOpen:
                    concealmentUi.ClosePanel();
                    stepAt = t; break;
                case 3 when concealment.ShipmentsPassed >= 1 || t >= 13f:
                    // Lolos pertama terlihat; ganti alpukat + paksa sita.
                    concealmentUi.PressCover(0);
                    concealment.ForceNextRoll(95f);
                    concealmentUi.OpenPanel();
                    heatBeforeSeizure = rig.Economy.GlobalHeat;
                    passedAtSeizureStep = concealment.ShipmentsPassed;
                    step = 4; stepAt = t; break;
                case 4 when concealment.ShipmentsFailed >= 1 ||
                            t >= stepAt + 7f:
                    heatAfterSeizure = rig.Economy.GlobalHeat;
                    concealmentUi.PressCover(2); // Suku Cadang 92%
                    concealmentUi.ClosePanel();
                    concealment.ForceNextRoll(50f);
                    step = 5; stepAt = t; break;
                case 5 when (concealment.ShipmentsPassed >
                                 passedAtSeizureStep &&
                             t >= stepAt + 2.2f) || t >= 23.5f:
                    step = 6; stepAt = t; break;
                case 6 when t >= stepAt + 1.2f: // save + load
                    cleanAtSave = rig.Economy.CleanCash;
                    savedOk = saveManager.SaveGame("preview tahap17");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                    {
                        savedCover = peek.concealmentCover;
                        savedPassed = peek.shipmentsPassed;
                        savedFailed = peek.shipmentsFailed;
                    }
                    loadedOk = saveManager.LoadGame();
                    cleanAfterLoad = rig.Economy.CleanCash;
                    coverAfterLoad = concealment.SelectedCover;
                    passedAtLoad = concealment.ShipmentsPassed;
                    failedAtLoad = concealment.ShipmentsFailed;
                    packersAfterLoad = FindPacker(rig) != null ? 1 : 0;
                    concealmentUi.OpenPanel();
                    concealmentUi.Refresh();
                    step = 7; stepAt = t; break;
            }

            // Kamera mendekat ke Packaging saat baru dibangun agar
            // bangunan barunya terlihat jelas, lalu kembali lebar.
            if (step == 2 || step == 3)
                rig.Iso.SetDesired(new Vector3(-118f, 0f, -8f), 45f, 40f);
            else
                rig.Iso.SetDesired(Valle, 45f, 62f);

            rig.Label.text =
                step <= 1 ? "TAHAP 17 — Panel SAMARAN" :
                step == 2 ? "Bangunan PACKING baru!" :
                step == 3 ? "Kaleng Kopi 80% — rantai jalan" :
                step == 4 ? "LOLOS! Ganti Alpukat 65%" :
                step == 5 ? "DISITA! Heat melonjak" :
                step == 6 ? "Suku Cadang 92% lolos lagi" :
                             "Save + load: pulih persis";
            rig.Stats.text =
                "Clean $" + rig.Economy.CleanCash.ToString("N0") +
                "  Dirty $" + rig.Economy.DirtyCash.ToString("N0") +
                "  Heat " + Mathf.RoundToInt(rig.Economy.GlobalHeat) +
                "  Lolos " + concealment.ShipmentsPassed +
                "  Disita " + concealment.ShipmentsFailed;

            // Dunia dipercepat khusus rekaman agar rantai logistik +
            // 3 inspeksi checkpoint muat dalam satu video pendek.
            float wdt = dt * (step >= 7 ? 2f : WorldSpeed);
            foreach (BuildingBase bb in rig.Economy.Buildings)
                bb.TickBuilding(wdt);
            rig.Economy.Tick(wdt);
            rig.Placement.RefreshFloatingButtons();
            rig.Hud.Refresh();
            fleet.Tick(wdt);
            rival.Tick(dt);
            lieutenants.Tick(dt);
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

        // Pulihkan save asli pengguna.
        if (saveBackup != null) File.WriteAllText(savePath, saveBackup);
        else if (File.Exists(savePath)) File.Delete(savePath);

        bool ok = step == 7 && savedOk && loadedOk &&
                  concealment.ShipmentsPassed >= 2 &&
                  concealment.ShipmentsFailed >= 1 &&
                  concealment.GoodsSeized >= 1 &&
                  savedCover == (int)CoverKind.AutoParts &&
                  coverAfterLoad == CoverKind.AutoParts &&
                  savedPassed == passedAtLoad &&
                  savedFailed == failedAtLoad &&
                  packersAfterLoad == 1 &&
                  cleanAtSave == cleanAfterLoad && cleanAtSave > 0 &&
                  rig.Economy.DirtyCash > 0;
        Debug.Log("RECORD_TAHAP17_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " lolos=" + concealment.ShipmentsPassed +
                  " disitaKali=" + concealment.ShipmentsFailed +
                  " unitDisita=" + concealment.GoodsSeized +
                  " coverAkhir=" + concealment.SelectedCover +
                  " heatSebelumSita=" + heatBeforeSeizure.ToString("F0") +
                  " heatSesudahSita=" + heatAfterSeizure.ToString("F0") +
                  " cleanAkhir=" + rig.Economy.CleanCash +
                  " dirtyAkhir=" + rig.Economy.DirtyCash +
                  " heatAkhir=" + rig.Economy.GlobalHeat.ToString("F0") +
                  " savedCover=" + savedCover +
                  " savedLolos=" + savedPassed +
                  " savedDisita=" + savedFailed +
                  " packerSesudahLoad=" + packersAfterLoad +
                  " bangunan=" + rig.Economy.Buildings.Count +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
