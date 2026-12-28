using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 16, 1280x720 30fps, ±27 detik:
/// dialog Bab 1 (typewriter, potret Don Alejandro + Rosa) ->
/// bangun Farm, misi 1 selesai + hadiah -> misi 2 Warehouse ->
/// misi 3 jual 3 barang (rantai Farm-Lab-Warehouse-Export jalan
/// nyata, waktu dunia dipercepat x6 khusus rekaman) -> pilihan
/// bercabang "Bayar perlindungan" (-$800, Heat -15 nyata) ->
/// intro Bab 2 -> modal daftar 5 bab/15 misi -> save JSON +
/// load, keadaan cerita pulih persis. Modal demo CleanCash dan
/// Heat ditambah khusus rekaman; save asli pengguna dibackup dan
/// dipulihkan di akhir.
/// Batchmode: -executeMethod RecordTahap16Preview.Run
/// </summary>
public static class RecordTahap16Preview
{
    const float Duration = 28f;
    const float WorldSpeed = 10f; // percepatan dunia khusus rekaman
    static readonly Vector3 Valle = new Vector3(-100f, 0f, 0f);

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

    public static void Run()
    {
        RoadNetwork.Clear();
        string savePath = SaveLoadManager.SavePath;
        string saveBackup = File.Exists(savePath)
            ? File.ReadAllText(savePath) : null;

        var rig = PreviewKit.Open("tahap16");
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

        // Modal demo perekaman (diungkap di ringkasan).
        rig.Economy.AddCleanCash(20000);

        rig.Iso.smoothing = 2.4f;
        rig.Iso.SetDesired(Valle, 45f, 58f);
        rig.Iso.SnapToDesired();
        // Label fase di atas popup dialog agar tidak tertutup.
        rig.Label.rectTransform.anchoredPosition = new Vector2(24f, 356f);
        rig.Stats.rectTransform.anchoredPosition = new Vector2(24f, 318f);

        int step = 0;
        float stepAt = 0f;
        int cleanBeforeChoice = -1, cleanAfterChoice = -1;
        float heatBeforeChoice = -1f, heatAfterChoice = -1f;
        int goodsSoldAtComplete = -1;
        bool savedOk = false, loadedOk = false;
        int cleanAtSave = -1, cleanAfterLoad = -1;
        int savedStoryMission = -1, savedChoice = -1;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            switch (step)
            {
                case 0 when t >= 1.7f: // dialog Rosa (baris 2)
                    storyUi.PressNext(); step = 1; break;
                case 1 when t >= 3.3f: // objektif Farm aktif
                    storyUi.PressNext(); step = 2; stepAt = t; break;
                case 2 when t >= stepAt + 0.5f: // bangun Farm: misi 1
                    PlaceByName(rig, "Farm", new Vector3(-118f, 0f, 14f));
                    story.CheckObjectiveNow();
                    step = 3; stepAt = t; break;
                case 3 when t >= stepAt + 1.4f: // intro misi 2 (Diego)
                    storyUi.PressNext(); step = 4; stepAt = t; break;
                case 4 when t >= stepAt + 1.9f: // objektif Warehouse
                    storyUi.PressNext(); step = 5; stepAt = t; break;
                case 5 when t >= stepAt + 0.5f: // Warehouse: misi 2
                    PlaceByName(rig, "Warehouse",
                                new Vector3(-102f, 0f, 16f));
                    story.CheckObjectiveNow();
                    PlaceByName(rig, "Lab", new Vector3(-84f, 0f, 15f));
                    PlaceByName(rig, "Farm", new Vector3(-96f, 0f, -12f));
                    PlaceByName(rig, "Lab", new Vector3(-80f, 0f, -10f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.DragTo(new Vector3(-114f, 0f, 0f));
                    roads.DragTo(new Vector3(-88f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                    fleet.BuyTruck(); fleet.BuyTruck();
                    step = 6; stepAt = t; break;
                case 6 when t >= stepAt + 1.6f: // intro misi 3 (Lucia)
                    storyUi.PressNext(); step = 7; stepAt = t; break;
                case 7 when t >= stepAt + 2.2f: // baris Don Alejandro
                    storyUi.PressNext(); step = 8; stepAt = t; break;
                case 8 when t >= stepAt + 1.7f: // objektif jual 3 barang
                    storyUi.PressNext();
                    PlaceByName(rig, "Export Dock",
                                new Vector3(-116f, 0f, -10f));
                    step = 9; stepAt = t; break;
                case 9 when story.CurrentStage ==
                            StoryCampaignManager.Stage.Outro:
                    // Misi 3 selesai oleh penjualan nyata; Heat demo
                    // agar efek pilihan perlindungan terlihat.
                    goodsSoldAtComplete = story.ObjectiveProgress;
                    rig.Economy.AddHeat(15f);
                    step = 10; stepAt = t; break;
                case 10 when t >= stepAt + 1.6f: // tampilkan pilihan
                    storyUi.PressNext(); step = 11; stepAt = t; break;
                case 11 when t >= stepAt + 1.8f: // bayar perlindungan
                    cleanBeforeChoice = rig.Economy.CleanCash;
                    heatBeforeChoice = rig.Economy.GlobalHeat;
                    storyUi.PressChoice(0);
                    cleanAfterChoice = rig.Economy.CleanCash;
                    heatAfterChoice = rig.Economy.GlobalHeat;
                    step = 12; stepAt = t; break;
                case 12 when t >= stepAt + 2.0f: // modal daftar bab
                    storyUi.HideDialogue();
                    storyUi.OpenChapterModal();
                    step = 13; stepAt = t; break;
                case 13 when t >= stepAt + 2.2f: // save + load cerita
                    storyUi.CloseChapterModal();
                    cleanAtSave = rig.Economy.CleanCash;
                    savedOk = saveManager.SaveGame("preview tahap16");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                    {
                        savedStoryMission = peek.storyMission;
                        savedChoice = peek.storyChoices != null &&
                                      peek.storyChoices.Count > 0
                            ? peek.storyChoices[0] : -1;
                    }
                    loadedOk = saveManager.LoadGame();
                    cleanAfterLoad = rig.Economy.CleanCash;
                    storyUi.ShowDialogue();
                    step = 14; stepAt = t; break;
            }

            rig.Label.text =
                step <= 1 ? "TAHAP 16 — Dialog cerita Bab 1 (typewriter)" :
                step == 2 ? "Objektif di tracker kiri atas: bangun Farm" :
                step == 3 ? "Misi 1 selesai! Hadiah $500 CleanCash" :
                step <= 5 ? "Misi 2: bangun Warehouse" :
                step <= 8 ? "Misi 3: jual 3 barang lewat Export Dock" :
                step == 9 ? "Rantai Farm-Lab-Gudang-Dermaga berjalan..." :
                step == 10 ? "Misi 3 selesai — polisi mulai mengendus" :
                step == 11 ? "Pilihan bercabang: bayar perlindungan?" :
                step == 12 ? "Bab 2 dimulai: Uang & Pengaruh" :
                step == 13 ? "Daftar 5 bab / 15 misi + statusnya" :
                             "Save + load: cerita pulih di Bab 2";
            var m = story.CurrentMission;
            rig.Stats.text =
                "Clean $" + rig.Economy.CleanCash.ToString("N0") +
                "  Dirty $" + rig.Economy.DirtyCash.ToString("N0") +
                "  Heat " + Mathf.RoundToInt(rig.Economy.GlobalHeat) +
                (m != null
                    ? "  Misi " + (story.MissionIndex + 1) + "/15 " +
                      story.ObjectiveProgress + "/" +
                      story.ObjectiveTarget
                    : "  Kampanye selesai");

            // Dunia dipercepat khusus rekaman agar rantai logistik
            // menyelesaikan penjualan dalam satu video pendek.
            float wdt = dt * WorldSpeed;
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

        bool ok = step == 14 && savedOk && loadedOk &&
                  savedStoryMission == 3 && savedChoice == 20 &&
                  story.MissionIndex == 3 &&
                  story.ChoiceForMission(2) == 0 &&
                  goodsSoldAtComplete >= 3 &&
                  cleanBeforeChoice - cleanAfterChoice == 800 &&
                  heatBeforeChoice - heatAfterChoice >= 14.9f &&
                  cleanAtSave == cleanAfterLoad && cleanAtSave > 0;
        Debug.Log("RECORD_TAHAP16_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " misi=" + (story.MissionIndex + 1) + "/15" +
                  " tahap=" + story.CurrentStage +
                  " barangTerjualMisi3=" + goodsSoldAtComplete +
                  " pilihanMisi3=" + story.ChoiceForMission(2) +
                  " cleanSebelumPilihan=" + cleanBeforeChoice +
                  " cleanSesudahPilihan=" + cleanAfterChoice +
                  " heatSebelumPilihan=" + heatBeforeChoice.ToString("F0") +
                  " heatSesudahPilihan=" + heatAfterChoice.ToString("F0") +
                  " cleanAkhir=" + rig.Economy.CleanCash +
                  " dirtyAkhir=" + rig.Economy.DirtyCash +
                  " savedStoryMission=" + savedStoryMission +
                  " savedChoice=" + savedChoice +
                  " bangunan=" + rig.Economy.Buildings.Count +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
