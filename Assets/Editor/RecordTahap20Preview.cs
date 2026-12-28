using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 20, 1280x720 30fps, ±26 detik:
/// tawaran kontrak ekspor dinamis muncul -> diterima -> 6 peti
/// terjual lewat checkpoint Export Dock (2 kiriman) -> bonus
/// CleanCash + reputasi -> heat melonjak: 2 bintang patroli
/// polisi -> raid: 3 bintang van SWAT -> 4 bintang helikopter
/// DEA + barikade jalan (kurir melambat 20% di zona blokade) ->
/// raid kedua: 5 bintang perburuan federal (2 helikopter) ->
/// operasi tenang: skor teror meluruh, helikopter ditarik ->
/// kontrak kedua diterima + 2 peti terkirim -> save JSON + load:
/// bintang teror, reputasi, dan progres kontrak pulih persis.
/// Khusus rekaman (diungkap di ringkasan): modal demo CleanCash,
/// tawaran kontrak dipaksa muncul dengan angka tetap, guliran
/// inspeksi checkpoint dipaksa lolos, kiriman diserahkan langsung
/// ke Export Dock, heat dinaikkan bertahap, peluruhan teror
/// dipercepat, save asli pengguna dibackup dan dipulihkan.
/// Batchmode: -executeMethod RecordTahap20Preview.Run
/// </summary>
public static class RecordTahap20Preview
{
    const float Duration = 26f;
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

    static BuildingBase FindBuilding(PreviewKit.Rig rig, string kind)
    {
        BuildingBase best = null;
        foreach (BuildingBase b in rig.Economy.Buildings)
            if (b != null && b.buildingName == kind && (best == null ||
                Vector3.Distance(b.transform.position, Valle) <
                Vector3.Distance(best.transform.position, Valle)))
                best = b;
        return best;
    }

    public static void Run()
    {
        RoadNetwork.Clear();
        string savePath = SaveLoadManager.SavePath;
        string saveBackup = File.Exists(savePath)
            ? File.ReadAllText(savePath) : null;

        var rig = PreviewKit.Open("tahap20");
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
        storyUi.HideDialogue(); // fokus rekaman: teror + kontrak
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
        rig.Economy.RestoreTerrorState(0f, 0);

        // Modal demo perekaman (diungkap di ringkasan).
        rig.Economy.AddCleanCash(20000);

        rig.Iso.smoothing = 2.4f;
        rig.Iso.SetDesired(Valle, 45f, 62f);
        rig.Iso.SnapToDesired();
        rig.Label.rectTransform.anchoredPosition = new Vector2(330f, 256f);
        rig.Label.rectTransform.sizeDelta = new Vector2(800f, 40f);
        rig.Label.fontSize = 28;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(330f, 222f);
        rig.Stats.rectTransform.sizeDelta = new Vector2(800f, 34f);
        rig.Stats.fontSize = 20;

        void Deliver(int units)
        {
            var dock = FindBuilding(rig, "Export Dock") as ExportDock;
            concealment.ForceNextRoll(10f); // checkpoint lolos
            dock.DeliverShipment(units, 90, CoverKind.AvocadoCrates,
                                 out int seized, out int earned);
            Debug.Log("TAHAP20_PREVIEW_KIRIM unit=" + units +
                      " disita=" + seized + " earned=" + earned +
                      " progresKontrak=" + contracts.CratesDelivered +
                      "/" + contracts.CratesRequired);
        }

        int step = 0;
        bool savedOk = false, loadedOk = false;
        int cleanBeforeBonus = -1, cleanAfterBonus = -1;
        int stars2 = -1, patrol2 = -1;
        int stars3 = -1, swat3 = -1;
        int stars4 = -1, heli4 = -1;
        int stars5 = -1, heli5 = -1;
        float blockadeFactor = -1f;
        int starsAfterDecay = -1, heliAfterDecay = -1;
        float terrorSaved = -1f, terrorLoaded = -1f;
        int repSaved = -1, repLoaded = -1;
        int deliveredSaved = -1, deliveredLoaded = -1;
        int completedSaved = -1, completedLoaded = -1;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            switch (step)
            {
                case 0 when t >= 0.6f: // bangunan + jalan + tawaran
                    PlaceByName(rig, "Farm", new Vector3(-116f, 0f, 12f));
                    PlaceByName(rig, "Lab", new Vector3(-98f, 0f, 14f));
                    PlaceByName(rig, "Export Dock",
                                new Vector3(-100f, 0f, -14f));
                    PlaceByName(rig, "Laundromat",
                                new Vector3(-80f, 0f, 13f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.BeginStroke();
                    roads.DragTo(new Vector3(-124f, 0f, 0f));
                    roads.DragTo(new Vector3(-72f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                    // Enforcer bertugas: Capo tidak ditangkap raid.
                    lieutenants.TryHire(0);
                    lieutenants.TryAssign(0, FindBuilding(rig, "Farm"));
                    contracts.ForceOffer("Pembeli Perbatasan Tijuana",
                                         6, 240f, 1500, 7);
                    terrorUi.OpenPanel();
                    step = 1; break;
                case 1 when t >= 3.4f: // terima kontrak
                    terrorUi.PressAccept();
                    step = 2; break;
                case 2 when t >= 5.0f: // kiriman pertama 3 peti
                    Deliver(3);
                    terrorUi.Refresh();
                    step = 3; break;
                case 3 when t >= 7.6f: // kiriman kedua: kontrak selesai
                    cleanBeforeBonus = rig.Economy.CleanCash;
                    Deliver(3);
                    cleanAfterBonus = rig.Economy.CleanCash;
                    terrorUi.Refresh();
                    step = 4; break;
                case 4 when t >= 9.8f: // heat melonjak: 2 bintang
                    terrorUi.ClosePanel();
                    rig.Economy.AddHeat(80f);
                    stars2 = rig.Economy.TerrorStars;
                    response.Tick(0.1f);
                    patrol2 = response.PatrolCount;
                    step = 5; break;
                case 5 when t >= 12.2f: // raid: 3 bintang SWAT
                    terrorUi.CloseBanner();
                    rig.Economy.AddHeat(19f); // heat 100 -> raid
                    stars3 = rig.Economy.TerrorStars;
                    response.Tick(0.1f);
                    swat3 = response.SwatCount;
                    step = 6; break;
                case 6 when t >= 14.8f: // 4 bintang: DEA + blokade
                    terrorUi.CloseBanner();
                    rig.Economy.AddHeat(60f);
                    stars4 = rig.Economy.TerrorStars;
                    response.Tick(0.1f);
                    heli4 = response.HelicopterCount;
                    blockadeFactor = response.BlockadeSpeedFactorAt(
                        response.BlockadePosition);
                    step = 7; break;
                case 7 when t >= 17.4f: // raid kedua: 5 bintang
                    terrorUi.CloseBanner();
                    rig.Economy.AddHeat(5f); // heat 100 -> raid lagi
                    stars5 = rig.Economy.TerrorStars;
                    response.Tick(0.1f);
                    heli5 = response.HelicopterCount;
                    step = 8; break;
                case 8 when t >= 19.8f: // tenang: teror meluruh
                    terrorUi.CloseBanner();
                    rig.Economy.ReduceHeat(rig.Economy.GlobalHeat);
                    // Peluruhan dipercepat khusus rekaman (±2 menit).
                    for (int s = 0; s < 12; s++) rig.Economy.Tick(10f);
                    starsAfterDecay = rig.Economy.TerrorStars;
                    response.Tick(0.1f);
                    heliAfterDecay = response.HelicopterCount;
                    step = 9; break;
                case 9 when t >= 22.2f: // kontrak 2 + save + load
                    contracts.ForceOffer(
                        "Sindikat Pelabuhan Mazatlan", 8, 300f, 2200, 9);
                    terrorUi.PressAccept();
                    Deliver(2);
                    savedOk = saveManager.SaveGame("preview tahap20");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                    {
                        terrorSaved = peek.terrorScore;
                        repSaved = peek.reputation;
                        deliveredSaved = peek.contractDelivered;
                        completedSaved = peek.contractsCompleted;
                    }
                    loadedOk = saveManager.LoadGame();
                    terrorLoaded = rig.Economy.TerrorScore;
                    repLoaded = rig.Economy.Reputation;
                    deliveredLoaded = contracts.CratesDelivered;
                    completedLoaded = contracts.ContractsCompleted;
                    response.Tick(0.1f);
                    terrorUi.OpenPanel();
                    step = 10; break;
            }

            // Kamera: lebar di Valle; dekat blokade saat DEA datang.
            if (step == 7 || step == 8)
                rig.Iso.SetDesired(new Vector3(-100f, 0f, -4f), 45f, 48f);
            else
                rig.Iso.SetDesired(Valle, 45f, 62f);

            rig.Label.text =
                step <= 1 ? "TAHAP 20 — Tawaran kontrak ekspor dinamis" :
                step == 2 ? "Kontrak diterima: 6 peti dalam 4 menit" :
                step == 3 ? "3/6 peti terjual lewat checkpoint" :
                step == 4 ? "Kontrak selesai: bonus + reputasi!" :
                step == 5 ? "Heat 81: 2 BINTANG — patroli polisi!" :
                step == 6 ? "Raid! 3 BINTANG — van SWAT dikerahkan" :
                step == 7 ? "4 BINTANG — helikopter DEA blokade jalan!" :
                step == 8 ? "5 BINTANG — PERBURUAN FEDERAL DEA!" :
                step == 9 ? "Tenang: skor teror meluruh, DEA ditarik" :
                             "Save + load: teror & kontrak pulih";
            rig.Stats.text =
                "Clean $" + rig.Economy.CleanCash.ToString("N0") +
                "  Heat " + rig.Economy.GlobalHeat.ToString("F0") +
                "  Teror " + rig.Economy.TerrorStars + "/5 (" +
                rig.Economy.TerrorScore.ToString("F0") + ")" +
                "  Rep " + rig.Economy.Reputation +
                "  Patroli/SWAT/DEA " + response.PatrolCount + "/" +
                response.SwatCount + "/" + response.HelicopterCount +
                "  Kontrak " + contracts.State + " " +
                contracts.CratesDelivered + "/" +
                contracts.CratesRequired;

            rig.Economy.Tick(dt);
            contracts.Tick(dt);
            response.Tick(dt);
            terrorUi.Tick(dt);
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
                  cleanAfterBonus - cleanBeforeBonus == 1500 &&
                  stars2 == 2 && patrol2 == 2 &&
                  stars3 == 3 && swat3 == 2 &&
                  stars4 == 4 && heli4 == 1 &&
                  Mathf.Abs(blockadeFactor - 0.20f) < 0.01f &&
                  stars5 == 5 && heli5 == 2 &&
                  starsAfterDecay == 3 && heliAfterDecay == 0 &&
                  repSaved == 7 && repLoaded == 7 &&
                  deliveredSaved == 2 && deliveredLoaded == 2 &&
                  completedSaved == 1 && completedLoaded == 1 &&
                  Mathf.Abs(terrorSaved - terrorLoaded) < 0.6f &&
                  contracts.State ==
                      DynamicContractManager.ContractState.Active;
        Debug.Log("RECORD_TAHAP20_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bonus=" + (cleanAfterBonus - cleanBeforeBonus) +
                  " bintang2=" + stars2 + " patroli=" + patrol2 +
                  " bintang3=" + stars3 + " swat=" + swat3 +
                  " bintang4=" + stars4 + " dea=" + heli4 +
                  " faktorBlokade=" + blockadeFactor.ToString("F2") +
                  " bintang5=" + stars5 + " dea5=" + heli5 +
                  " setelahLuruh=" + starsAfterDecay +
                  " deaLuruh=" + heliAfterDecay +
                  " terorSave=" + terrorSaved.ToString("F1") +
                  " terorLoad=" + terrorLoaded.ToString("F1") +
                  " rep=" + repSaved + "->" + repLoaded +
                  " kontrakProgres=" + deliveredSaved + "->" +
                  deliveredLoaded +
                  " kontrakSelesai=" + completedSaved + "->" +
                  completedLoaded +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
