using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 23, 1280x720 30fps, ±26 detik:
/// Farm + Lab + Laundromat + Export Dock + Gas Station di siang
/// hari (asap Lab/Laundromat naik, lampu truk mati) -> transaksi
/// nyata tercatat (ekspor $1.200, cuci uang, pendapatan legal,
/// rekrut letnan) -> senja lalu malam (matahari redup, lampu truk
/// menyala) -> raid polisi (sirene merah-biru berkedip di bangunan
/// yang ditutup) -> suap pejabat + gaji harian letnan tercatat ->
/// popup LEDGER hari berjalan diciutkan/dibentangkan -> akhir hari:
/// popup ringkasan Hari 1 muncul otomatis -> save JSON + load:
/// buku Hari 2 + ringkasan Hari 1 pulih -> pagi lagi, semua jalan.
/// Khusus rekaman (diungkap di ringkasan): modal/DirtyCash demo,
/// jam hari dilompatkan ke senja/malam/akhir hari, timer gaji
/// letnan dimajukan 60 detik, Heat dipaksa memicu raid, ekspor
/// dipanggil langsung ke Export Dock, truk lain diparkir, save
/// asli pengguna dibackup dan dipulihkan.
/// Batchmode: -executeMethod RecordTahap23Preview.Run
/// </summary>
public static class RecordTahap23Preview
{
    const float Duration = 26f;
    static readonly Vector3 Focus = new Vector3(-100f, 0f, -1f);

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

    static BuildingBase FindAt(PreviewKit.Rig rig, string kind, float x)
    {
        BuildingBase best = null;
        foreach (BuildingBase b in rig.Economy.Buildings)
            if (b != null && b.buildingName == kind &&
                (best == null ||
                 Mathf.Abs(b.transform.position.x - x) <
                 Mathf.Abs(best.transform.position.x - x)))
                best = b;
        return best;
    }

    public static void Run()
    {
        RoadNetwork.Clear();
        string savePath = SaveLoadManager.SavePath;
        string saveBackup = File.Exists(savePath)
            ? File.ReadAllText(savePath) : null;

        var rig = PreviewKit.Open("tahap23");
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
        storyUi.HideDialogue(); // fokus rekaman: dunia hidup + ledger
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
        // Tahap 23: buku harian + suasana dunia + popup ledger.
        var ledger = Object.FindFirstObjectByType<DailyLedgerManager>();
        ledger.Init();
        ledger.ResetLedger(); // Hari 1 pagi, buku kosong
        var ambience = Object.FindFirstObjectByType<WorldAmbienceSystem>();
        ambience.Init();
        var ledgerUi = Object.FindFirstObjectByType<DailyLedgerUI>();
        ledgerUi.Init(canvas);
        ledgerUi.ClosePanel();

        // Modal + DirtyCash + Heat demo perekaman (diungkap).
        rig.Economy.RestoreState(30000, 1000, 20f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.4f;
        rig.Iso.SetDesired(Focus, 0f, 64f);
        rig.Iso.SnapToDesired();
        rig.Label.rectTransform.anchoredPosition = new Vector2(330f, 398f);
        rig.Label.rectTransform.sizeDelta = new Vector2(800f, 40f);
        rig.Label.fontSize = 28;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(300f, 364f);
        rig.Stats.rectTransform.sizeDelta = new Vector2(900f, 34f);
        rig.Stats.fontSize = 18;

        ExportDock Dock() => FindAt(rig, "Export Dock", -88f) as ExportDock;
        bool TruckLightsOn()
        {
            var truck = fleet.Couriers[0];
            if (truck.headlights == null) return false;
            foreach (var light in truck.headlights)
                if (light != null && light.enabled &&
                    light.intensity > 1f)
                    return true;
            return false;
        }

        int step = 0;
        bool dayLightsOff = false, duskLightsOn = false;
        bool nightLightsOn = false, morningLightsOff = false;
        float sunDay = -1f, sunNight = -1f;
        int smokeEmittersDay = -1, smokeParticlesDay = -1;
        int exportEarned = -1;
        bool hired = false, bribed = false;
        int expectedSalary = -1;
        int bribeCost = -1;
        bool sirenSeen = false, sirenRedSeen = false, sirenBlueSeen = false;
        string raidBuilding = "";
        bool popupCollapsed = false, popupExpanded = false;
        bool dayEndPopup = false;
        var beforeClose = new DailyLedgerManager.DayTotals();
        var closedDay = new DailyLedgerManager.DayTotals();
        bool savedOk = false, loadedOk = false;
        int saveLedgerDay = -1, saveDaysClosed = -1;
        int saveLastGross = -1, saveLastNet = -1;
        int loadLedgerDay = -1, loadDaysClosed = -1;
        int loadLastGross = -1, loadLastNet = -1;
        int loadCurrentGross = -1;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            // Truk selain truk demo diparkir jauh (khusus rekaman).
            for (int c = 1; c < fleet.Couriers.Count; c++)
            {
                fleet.Couriers[c].ResetJob();
                fleet.Couriers[c].transform.position =
                    new Vector3(-132f, 0f, 30f + c * 4f);
            }
            foreach (var van in fleet.Vans)
            {
                van.ResetJob();
                van.transform.position = new Vector3(-132f, 0f, -30f);
            }
            if (ambience.IsRaidSirenActive)
            {
                sirenSeen = true;
                if (ambience.SirenRedPhase) sirenRedSeen = true;
                else sirenBlueSeen = true;
            }

            switch (step)
            {
                case 0 when t >= 0.6f: // bangun semua + jalan, siang
                    PlaceByName(rig, "Farm", new Vector3(-124f, 0f, -15f));
                    PlaceByName(rig, "Lab", new Vector3(-112f, 0f, -15f));
                    PlaceByName(rig, "Laundromat",
                                new Vector3(-100f, 0f, -15f));
                    PlaceByName(rig, "Export Dock",
                                new Vector3(-88f, 0f, -15f));
                    PlaceByName(rig, "Gas Station",
                                new Vector3(-124f, 0f, 13f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.BeginStroke();
                    roads.DragTo(new Vector3(-132f, 0f, 0f));
                    roads.DragTo(new Vector3(-68f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                    (FindAt(rig, "Farm", -124f) as ProductionBuilding)
                        .RestoreStock(10, 0, 0);
                    var truck0 = fleet.Couriers[0];
                    truck0.ResetJob();
                    truck0.transform.position = new Vector3(-100f, 0f, 0f);
                    // Transaksi nyata: ekspor 4 unit ke brankas dock.
                    exportEarned = Dock().DeliverGoods(4);
                    // Rekrut 2 letnan (gaji harian $90 + $110); satu
                    // cadangan bila raid menangkap Capo dan suksesi
                    // mempromosikan salah satunya.
                    hired = lieutenants.TryHire(3) &&
                            lieutenants.TryHire(7);
                    step = 1; break;
                case 1 when t >= 3.4f: // bukti siang: asap + lampu mati
                    dayLightsOff = !ambience.HeadlightsOn &&
                                   !TruckLightsOn();
                    sunDay = ambience.SunFactor;
                    smokeEmittersDay = ambience.SmokeEmitterCount;
                    smokeParticlesDay = ambience.SmokeParticleCount;
                    ledger.SetDayFraction(0.78f); // lompat ke senja
                    step = 2; break;
                case 2 when t >= 6.2f: // senja: lampu truk menyala
                    duskLightsOn = ambience.HeadlightsOn && TruckLightsOn();
                    ledger.SetDayFraction(0.88f); // lompat ke malam awal
                    step = 3; break;
                case 3 when t >= 8.6f: // malam + raid polisi
                    nightLightsOn = ambience.HeadlightsOn &&
                                    TruckLightsOn();
                    sunNight = ambience.SunFactor;
                    // Heat dipaksa 100: raid nyata menutup 1 bangunan.
                    rig.Economy.AddHeat(100f);
                    raidBuilding = ambience.RaidSirenBuilding != null
                        ? ambience.RaidSirenBuilding.buildingName : "";
                    step = 4; break;
                case 4 when t >= 12.4f: // suap + gaji tercatat
                    // Jam ditahan di senja akhir agar buku Hari 1
                    // tidak tertutup otomatis sebelum suap/gaji
                    // tercatat (lompatan jam khusus rekaman).
                    ledger.SetDayFraction(0.80f);
                    bribeCost = rival.BribeCost;
                    bribed = rival.TryBribe();
                    // Raid bisa menangkap Capo: selesaikan suksesi
                    // agar gaji letnan tersisa tetap terbayar.
                    if (lieutenants.IsSuccessionOpen)
                        lieutenants.TryPromoteToCapo(3);
                    expectedSalary = lieutenants.TotalDailySalary;
                    // Timer gaji harian dimajukan 60 detik (rekaman).
                    lieutenants.Tick(60f);
                    ledgerUi.OpenPanel(); // buku hari berjalan
                    step = 5; break;
                case 5 when t >= 15.2f: // popup diciutkan
                    ledgerUi.PressCollapseToggle();
                    popupCollapsed = ledgerUi.IsPanelOpen &&
                                     ledgerUi.IsCollapsed;
                    step = 6; break;
                case 6 when t >= 17.0f: // popup dibentangkan lagi
                    ledgerUi.PressCollapseToggle();
                    popupExpanded = ledgerUi.IsPanelOpen &&
                                    !ledgerUi.IsCollapsed;
                    step = 7; break;
                case 7 when t >= 19.0f: // akhir hari: tutup buku
                    beforeClose = ledger.Current.Clone();
                    ledger.SetDayFraction(0.999f);
                    ledger.Tick(0.2f); // melewati tengah malam
                    closedDay = ledger.LastDay != null
                        ? ledger.LastDay.Clone()
                        : new DailyLedgerManager.DayTotals();
                    dayEndPopup = ledgerUi.IsPanelOpen &&
                                  ledgerUi.ShowingClosedDay &&
                                  !ledgerUi.IsCollapsed;
                    step = 8; break;
                case 8 when t >= 22.2f: // save + load buku harian
                    savedOk = saveManager.SaveGame("preview tahap23");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                    {
                        saveLedgerDay = peek.ledgerDay;
                        saveDaysClosed = peek.ledgerDaysClosed;
                        saveLastGross = peek.ledgerLastDay.GrossRevenue;
                        saveLastNet = peek.ledgerLastDay.NetProfit;
                    }
                    loadedOk = saveManager.LoadGame();
                    loadLedgerDay = ledger.CurrentDay;
                    loadDaysClosed = ledger.DaysClosed;
                    loadLastGross = ledger.LastDay != null
                        ? ledger.LastDay.GrossRevenue : -1;
                    loadLastNet = ledger.LastDay != null
                        ? ledger.LastDay.NetProfit : -1;
                    loadCurrentGross = ledger.Current.GrossRevenue;
                    ledgerUi.ClosePanel();
                    ledger.SetDayFraction(0.30f); // pagi lagi
                    step = 9; break;
                case 9 when t >= 24.6f: // pagi: lampu mati lagi
                    morningLightsOff = !ambience.HeadlightsOn &&
                                       !TruckLightsOn();
                    step = 10; break;
            }

            rig.Iso.SetDesired(Focus, 0f, 64f);
            rig.Label.text =
                step <= 1 ? "TAHAP 23 — Dunia hidup & laporan harian" :
                step == 2 ? "Siang: asap Lab/Laundromat, lampu truk mati" :
                step == 3 ? "Senja: lampu kendaraan menyala" :
                step == 4 ? "Malam: raid polisi, sirene merah-biru!" :
                step == 5 ? "Suap + gaji letnan tercatat di buku" :
                step == 6 ? "Popup LEDGER diciutkan" :
                step == 7 ? "Popup LEDGER dibentangkan: rincian hari ini" :
                step == 8 ? "Akhir Hari 1: ringkasan keuangan otomatis" :
                step == 9 ? "Save + load: buku Hari 2 & ringkasan pulih" :
                             "Pagi Hari 2: lampu mati, operasi jalan lagi";
            rig.Stats.text =
                "Hari " + ledger.CurrentDay + " " + ledger.PhaseName +
                "  Kotor $" + ledger.Current.GrossRevenue.ToString("N0") +
                "  Dicuci $" + ledger.Current.laundered.ToString("N0") +
                "  Suap $" + ledger.Current.bribes.ToString("N0") +
                "  Gaji $" + ledger.Current.salaries.ToString("N0") +
                "  Laba $" + ledger.Current.NetProfit.ToString("N0") +
                "  Asap " + ambience.SmokeEmitterCount + " cerobong";

            PreviewKit.TickWorld(rig, dt);
            ledger.Tick(dt);
            ambience.Tick(dt);
            ledgerUi.Tick(dt);
            contracts.Tick(dt);
            response.Tick(dt);
            checkpoints.Tick(dt);
            terrorUi.Tick(dt);
            checkpointUi.Tick(dt);
            // Khusus rekaman: banner teror/pos ditutup agar fokus
            // ke asap, lampu, sirene, dan popup ledger.
            terrorUi.CloseBanner();
            checkpointUi.CloseBanner();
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
                  dayLightsOff && duskLightsOn && nightLightsOn &&
                  morningLightsOff &&
                  sunDay > 0.95f && sunNight < 0.35f &&
                  smokeEmittersDay >= 2 && smokeParticlesDay > 10 &&
                  exportEarned == 1200 && hired && bribed &&
                  sirenSeen && sirenRedSeen && sirenBlueSeen &&
                  raidBuilding != "" &&
                  popupCollapsed && popupExpanded && dayEndPopup &&
                  closedDay.day == 1 &&
                  closedDay.exportRevenue == 1200 &&
                  closedDay.legalRevenue > 0 &&
                  closedDay.laundered > 0 &&
                  closedDay.bribes == bribeCost &&
                  expectedSalary > 0 &&
                  closedDay.salaries == expectedSalary &&
                  closedDay.otherExpenses >= 3600 &&
                  closedDay.GrossRevenue == beforeClose.GrossRevenue &&
                  closedDay.NetProfit == beforeClose.NetProfit &&
                  closedDay.NetProfit == closedDay.laundered +
                      closedDay.legalRevenue + closedDay.otherIncome -
                      closedDay.bribes - closedDay.salaries -
                      closedDay.otherExpenses &&
                  saveLedgerDay == 2 && saveDaysClosed == 1 &&
                  saveLastGross == closedDay.GrossRevenue &&
                  saveLastNet == closedDay.NetProfit &&
                  loadLedgerDay == 2 && loadDaysClosed == 1 &&
                  loadLastGross == closedDay.GrossRevenue &&
                  loadLastNet == closedDay.NetProfit &&
                  loadCurrentGross == 0;
        Debug.Log("RECORD_TAHAP23_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " lampuSiangMati=" + dayLightsOff +
                  " lampuSenja=" + duskLightsOn +
                  " lampuMalam=" + nightLightsOn +
                  " lampuPagiMati=" + morningLightsOff +
                  " matahari=" + sunDay.ToString("F2") + "->" +
                  sunNight.ToString("F2") +
                  " asapCerobong=" + smokeEmittersDay +
                  " asapPartikel=" + smokeParticlesDay +
                  " ekspor=" + exportEarned +
                  " rekrut=" + hired + " suap=" + bribed +
                  "/" + bribeCost +
                  " sirene=" + sirenSeen + "/" + sirenRedSeen + "/" +
                  sirenBlueSeen + " raidDi=" + raidBuilding +
                  " popupCiut=" + popupCollapsed +
                  " popupBentang=" + popupExpanded +
                  " popupAkhirHari=" + dayEndPopup +
                  " hari1Kotor=" + closedDay.GrossRevenue +
                  " eksporR=" + closedDay.exportRevenue +
                  " legal=" + closedDay.legalRevenue +
                  " dicuci=" + closedDay.laundered +
                  " suapR=" + closedDay.bribes +
                  " gaji=" + closedDay.salaries +
                  " pengeluaranLain=" + closedDay.otherExpenses +
                  " labaBersih=" + closedDay.NetProfit +
                  " saveHari=" + saveLedgerDay + "/" + saveDaysClosed +
                  " saveKotorLaba=" + saveLastGross + "/" + saveLastNet +
                  " loadHari=" + loadLedgerDay + "/" + loadDaysClosed +
                  " loadKotorLaba=" + loadLastGross + "/" + loadLastNet +
                  " loadBukuBaruKotor=" + loadCurrentGross +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
