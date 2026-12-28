using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 24, 1280x720 30fps, ±26 detik:
/// Valle Inicial (Warehouse + Smuggling Airstrip + Export Dock +
/// Logistics Helipad) dan Llanos del Centro yang baru dibuka
/// (Airstrip + Warehouse + Helipad + Laundromat) -> panel UDARA:
/// rute pesawat BARANG Valle->Llanos dan rute helikopter TAS UANG
/// Valle->Llanos dibuat lewat UI -> pesawat memuat 12
/// ProcessedGoods dari Warehouse, bayar BBM, terbang melewati
/// perbatasan antar-region tanpa pos pemeriksaan -> mendarat,
/// barang masuk Warehouse Llanos -> helikopter mengantar $3.000
/// tas uang dari brankas Export Dock ke brankas Laundromat ->
/// pesawat leg balik (backhaul) + helikopter pulang kosong ->
/// save JSON + load: 2 rute + statistik penerbangan pulih.
/// Khusus rekaman (diungkap di ringkasan): modal demo, Llanos
/// dibuka dengan TryUnlock nyata ($5.000), stok Warehouse dan
/// ekspor awal diisi langsung, truk/van lain diparkir, save asli
/// pengguna dibackup dan dipulihkan.
/// Batchmode: -executeMethod RecordTahap24Preview.Run
/// </summary>
public static class RecordTahap24Preview
{
    const float Duration = 26f;
    static readonly Vector3 Valle = new Vector3(-108f, 0f, -6f);
    static readonly Vector3 Llanos = new Vector3(100f, 0f, -6f);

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

        var rig = PreviewKit.Open("tahap24");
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
        storyUi.HideDialogue(); // fokus rekaman: rute udara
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
        // Tahap 24: sistem + panel rute udara.
        var air = Object.FindFirstObjectByType<AirLogisticsSystem>();
        air.Init();
        air.ResetAirLogistics();
        var airUi = Object.FindFirstObjectByType<AirLogisticsUI>();
        airUi.Init(canvas);
        airUi.ClosePanel();

        // Modal demo perekaman (diungkap): cukup untuk unlock
        // Llanos $5.000 + 8 bangunan + BBM beberapa leg.
        rig.Economy.RestoreState(90000, 0, 15f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(Valle, 0f, 78f);
        rig.Iso.SnapToDesired();
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 600f);
        rig.Label.rectTransform.sizeDelta = new Vector2(780f, 38f);
        rig.Label.fontSize = 27;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(16f, 572f);
        rig.Stats.rectTransform.sizeDelta = new Vector2(780f, 28f);
        rig.Stats.fontSize = 17;

        AirBaseBuilding AirstripA() =>
            FindAt(rig, "Smuggling Airstrip", -104f) as AirBaseBuilding;
        AirBaseBuilding AirstripB() =>
            FindAt(rig, "Smuggling Airstrip", 88f) as AirBaseBuilding;
        AirBaseBuilding HelipadA() =>
            FindAt(rig, "Logistics Helipad", -104f) as AirBaseBuilding;
        AirBaseBuilding HelipadB() =>
            FindAt(rig, "Logistics Helipad", 88f) as AirBaseBuilding;
        WarehouseBuilding WarehouseA() =>
            FindAt(rig, "Warehouse", -128f) as WarehouseBuilding;
        WarehouseBuilding WarehouseB() =>
            FindAt(rig, "Warehouse", 112f) as WarehouseBuilding;
        ExportDock Dock() => FindAt(rig, "Export Dock", -128f) as ExportDock;
        LaunderingBuilding Laundry() =>
            FindAt(rig, "Laundromat", 112f) as LaunderingBuilding;

        int step = 0;
        bool unlocked = false;
        int placed = 0;
        int dockEarned = -1;
        bool planeRoute = false, heliRoute = false;
        bool panelSeen = false;
        int warehouseAAfterLoad = -1;
        int maxWarehouseB = 0;
        int maxLaundryCash = 0;
        float maxPlaneAltitude = 0f;
        float maxHeliAltitude = 0f;
        bool planeFlew = false, heliFlew = false;
        int fuelAfterFirstLegs = -1;
        int flightsBeforeSave = -1, goodsBeforeSave = -1;
        int cashBeforeSave = -1, fuelBeforeSave = -1;
        bool savedOk = false, loadedOk = false;
        int saveRoutes = -1, saveFlights = -1, saveFuel = -1;
        int loadRoutes = -1, loadFlights = -1, loadGoods = -1;
        int loadCash = -1, loadFuel = -1;
        Vector3 camTarget = Valle;
        float camZoom = 78f;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            // Truk/van diparkir jauh (khusus rekaman): fokus udara.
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

            // Pantau hasil nyata tiap frame.
            if (WarehouseB() != null)
                maxWarehouseB = Mathf.Max(maxWarehouseB,
                    WarehouseB().StoredProcessed);
            if (Laundry() != null)
                maxLaundryCash = Mathf.Max(maxLaundryCash,
                    Laundry().Vault.Stored + Laundry().TotalLaundered);
            foreach (var route in air.Routes)
            {
                if (route.phase !=
                    AirLogisticsSystem.RoutePhase.Flying) continue;
                float y = route.aircraft.transform.position.y;
                if (route.aircraft.IsPlane)
                {
                    planeFlew = true;
                    maxPlaneAltitude = Mathf.Max(maxPlaneAltitude, y);
                }
                else
                {
                    heliFlew = true;
                    maxHeliAltitude = Mathf.Max(maxHeliAltitude, y);
                }
            }

            switch (step)
            {
                case 0 when t >= 0.6f: // unlock + bangun 2 region
                    for (int r = 0; r < territory.regions.Length; r++)
                        if (territory.regions[r].regionName ==
                            "Llanos del Centro")
                            unlocked = territory.TryUnlock(r);
                    if (PlaceByName(rig, "Warehouse",
                                    new Vector3(-128f, 0f, -18f))) placed++;
                    if (PlaceByName(rig, "Smuggling Airstrip",
                                    new Vector3(-104f, 0f, -18f))) placed++;
                    if (PlaceByName(rig, "Export Dock",
                                    new Vector3(-128f, 0f, 14f))) placed++;
                    if (PlaceByName(rig, "Logistics Helipad",
                                    new Vector3(-104f, 0f, 14f))) placed++;
                    if (PlaceByName(rig, "Smuggling Airstrip",
                                    new Vector3(88f, 0f, -18f))) placed++;
                    if (PlaceByName(rig, "Warehouse",
                                    new Vector3(112f, 0f, -18f))) placed++;
                    if (PlaceByName(rig, "Logistics Helipad",
                                    new Vector3(88f, 0f, 14f))) placed++;
                    if (PlaceByName(rig, "Laundromat",
                                    new Vector3(112f, 0f, 14f))) placed++;
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.BeginStroke();
                    roads.DragTo(new Vector3(-138f, 0f, 0f));
                    roads.DragTo(new Vector3(-90f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                    // Stok + hasil ekspor awal (diungkap).
                    WarehouseA().RestoreStock(0, 16, 16);
                    dockEarned = Dock().DeliverGoods(10); // $3.000
                    airUi.OpenPanel();
                    airUi.SelectRoute(AirstripA(), AirstripB(),
                                      AirCargoKind.ProcessedGoods);
                    panelSeen = airUi.IsPanelOpen;
                    step = 1; break;
                case 1 when t >= 2.6f: // rute pesawat lewat panel UI
                    planeRoute = airUi.PressCreateRoute();
                    airUi.SelectRoute(HelipadA(), HelipadB(),
                                      AirCargoKind.CashBags);
                    step = 2; break;
                case 2 when t >= 3.1f: // rute helikopter lewat panel
                    heliRoute = airUi.PressCreateRoute();
                    warehouseAAfterLoad = WarehouseA().StoredProcessed;
                    step = 3; break;
                case 3 when t >= 3.9f: // tutup panel, lihat memuat
                    airUi.ClosePanel();
                    step = 4; break;
                case 4 when t >= 5.4f: // kedua pesawat berangkat
                    fuelAfterFirstLegs = air.FuelSpent;
                    step = 5; break;
                case 5 when t >= 13.6f: // tiba + bongkar di Llanos
                    step = 6; break;
                case 6 when t >= 17.4f: // leg balik / pulang
                    step = 7; break;
                case 7 when t >= 20.8f: // save + load rute udara
                    flightsBeforeSave = air.FlightsCompleted;
                    goodsBeforeSave = air.GoodsFlown;
                    cashBeforeSave = air.CashFlown;
                    fuelBeforeSave = air.FuelSpent;
                    savedOk = saveManager.SaveGame("preview tahap24");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                    {
                        saveRoutes = peek.airRoutes.Count;
                        saveFlights = peek.airFlights;
                        saveFuel = peek.airFuelSpent;
                    }
                    loadedOk = saveManager.LoadGame();
                    loadRoutes = air.Routes.Count;
                    loadFlights = air.FlightsCompleted;
                    loadGoods = air.GoodsFlown;
                    loadCash = air.CashFlown;
                    loadFuel = air.FuelSpent;
                    airUi.OpenPanel();
                    step = 8; break;
                case 8 when t >= 23.4f: // tutup panel, operasi lanjut
                    airUi.ClosePanel();
                    step = 9; break;
            }

            // Kamera: Valle -> ikuti pesawat -> Llanos -> lebar
            // antar-region -> Valle lagi.
            var plane = air.Routes.Count > 0
                ? air.Routes[0].aircraft : null;
            // Target digeser +Z sejauh ketinggian/tan(pitch) agar
            // pesawat di udara tampil di tengah layar, bukan keluar.
            bool following = plane != null &&
                ((t >= 4.7f && t < 9.6f) || (t >= 13.6f && t < 17.4f));
            rig.Iso.smoothing = following ? 7f : 2.6f;
            if (t < 4.7f) { camTarget = Valle; camZoom = 78f; }
            else if (t < 9.6f && plane != null)
            {
                // Lead searah terbang mengimbangi lag smoothing.
                Vector3 lead = plane.transform.forward * 16f;
                camTarget = plane.transform.position + lead +
                            new Vector3(0f, 0f, 23f);
                camTarget.y = 0f;
                camZoom = 92f;
            }
            else if (t < 13.6f) { camTarget = Llanos; camZoom = 78f; }
            else if (t < 17.4f && plane != null)
            {
                Vector3 lead = plane.transform.forward * 16f;
                camTarget = plane.transform.position + lead +
                            new Vector3(0f, 0f, 23f);
                camTarget.y = 0f;
                camZoom = 92f;
            }
            else if (t < 20.8f) { camTarget = Valle; camZoom = 78f; }
            else if (t < 23.4f) { camTarget = Llanos; camZoom = 78f; }
            else { camTarget = Valle; camZoom = 78f; }
            rig.Iso.SetDesired(camTarget, 0f, camZoom);

            rig.Label.text =
                step <= 1 ? "TAHAP 24 — Bandara rahasia & helipad" :
                step == 2 ? "Panel UDARA: rute pesawat BARANG dibuat" :
                step == 3 ? "Rute helikopter TAS UANG dibuat" :
                step == 4 ? "Memuat barang & tas uang, BBM dibayar" :
                step == 5 ? "Terbang lewati pos pemeriksaan & sungai!" :
                step == 6 ? "Tiba di Llanos: barang & uang dibongkar" :
                step == 7 ? "Leg balik: backhaul + heli pulang" :
                step == 8 ? "Save + load: rute & statistik pulih" :
                             "Rute udara jalan terus antar-region";
            rig.Stats.text =
                "Rute " + air.Routes.Count +
                "  Terbang " + air.FlightsCompleted + "x" +
                "  Barang " + air.GoodsFlown +
                "  Uang $" + air.CashFlown.ToString("N0") +
                "  BBM $" + air.FuelSpent.ToString("N0") +
                "  Gudang Llanos " + maxWarehouseB +
                "  Laundry $" + maxLaundryCash.ToString("N0");

            PreviewKit.TickWorld(rig, dt);
            air.Tick(dt);
            airUi.Tick(dt);
            ledger.Tick(dt);
            ambience.Tick(dt);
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

        bool ok = step == 9 && unlocked && placed == 8 &&
                  dockEarned == 3000 && panelSeen &&
                  planeRoute && heliRoute &&
                  warehouseAAfterLoad == 4 &&
                  planeFlew && heliFlew &&
                  maxPlaneAltitude > 18f && maxHeliAltitude > 12f &&
                  fuelAfterFirstLegs >= 600 &&
                  maxWarehouseB >= 12 && maxLaundryCash >= 3000 &&
                  flightsBeforeSave >= 3 && goodsBeforeSave >= 12 &&
                  cashBeforeSave >= 3000 && fuelBeforeSave >= 1000 &&
                  savedOk && loadedOk &&
                  saveRoutes == 2 && saveFlights == flightsBeforeSave &&
                  saveFuel == fuelBeforeSave &&
                  loadRoutes == 2 && loadFlights == flightsBeforeSave &&
                  loadGoods == goodsBeforeSave &&
                  loadCash == cashBeforeSave &&
                  loadFuel == fuelBeforeSave;
        Debug.Log("RECORD_TAHAP24_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " unlockLlanos=" + unlocked +
                  " bangunan=" + placed +
                  " eksporAwal=" + dockEarned +
                  " panel=" + panelSeen +
                  " rutePesawat=" + planeRoute +
                  " ruteHeli=" + heliRoute +
                  " gudangValleSisa=" + warehouseAAfterLoad +
                  " pesawatTerbang=" + planeFlew +
                  " altPesawat=" + maxPlaneAltitude.ToString("F1") +
                  " heliTerbang=" + heliFlew +
                  " altHeli=" + maxHeliAltitude.ToString("F1") +
                  " bbmLegPertama=" + fuelAfterFirstLegs +
                  " gudangLlanosMaks=" + maxWarehouseB +
                  " laundryMaks=" + maxLaundryCash +
                  " sebelumSave terbang=" + flightsBeforeSave +
                  " barang=" + goodsBeforeSave +
                  " uang=" + cashBeforeSave +
                  " bbm=" + fuelBeforeSave +
                  " saveRute=" + saveRoutes +
                  " saveTerbang=" + saveFlights +
                  " saveBbm=" + saveFuel +
                  " loadRute=" + loadRoutes +
                  " loadTerbang=" + loadFlights +
                  " loadBarang=" + loadGoods +
                  " loadUang=" + loadCash +
                  " loadBbm=" + loadFuel +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
