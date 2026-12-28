using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 18, 1280x720 30fps, ±28 detik:
/// rantai Farm-Lab-Packaging-Export Dock jalan -> hasil ekspor
/// menumpuk sebagai TAS UANG terlihat di brankas Export Dock
/// (saldo Dirty global tetap $0, HUD menghitung total brankas) ->
/// Van Uang Lapis Baja otomatis menjemput tas saat ambang $1.500
/// tercapai dan mengantarnya ke brankas Laundromat -> tas dicuci
/// jadi CleanCash -> trip konvoi kedua -> save JSON + load, isi
/// brankas + statistik konvoi + van pulih persis.
/// Guliran checkpoint dipaksa lolos khusus rekaman, modal demo
/// CleanCash ditambah khusus rekaman, waktu dunia dipercepat x12,
/// save asli pengguna dibackup dan dipulihkan di akhir.
/// Batchmode: -executeMethod RecordTahap18Preview.Run
/// </summary>
public static class RecordTahap18Preview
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

    // Bangunan reveal wilayah juga terdaftar di Economy; pilih yang
    // terdekat Valle (bangunan pemain hasil placement rekaman).
    static ExportDock FindDock(PreviewKit.Rig rig)
    {
        ExportDock best = null;
        foreach (BuildingBase b in rig.Economy.Buildings)
            if (b is ExportDock d && (best == null ||
                Vector3.Distance(d.transform.position, Valle) <
                Vector3.Distance(best.transform.position, Valle)))
                best = d;
        return best;
    }

    static LaunderingBuilding FindLaundry(PreviewKit.Rig rig)
    {
        LaunderingBuilding best = null;
        foreach (BuildingBase b in rig.Economy.Buildings)
            if (b is LaunderingBuilding l && (best == null ||
                Vector3.Distance(l.transform.position, Valle) <
                Vector3.Distance(best.transform.position, Valle)))
                best = l;
        return best;
    }

    public static void Run()
    {
        RoadNetwork.Clear();
        string savePath = SaveLoadManager.SavePath;
        string saveBackup = File.Exists(savePath)
            ? File.ReadAllText(savePath) : null;

        var rig = PreviewKit.Open("tahap18");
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
        storyUi.HideDialogue(); // fokus rekaman: konvoi uang
        var concealment = Object.FindFirstObjectByType<ConcealmentSystem>();
        concealment.Init();
        var concealmentUi = Object.FindFirstObjectByType<ConcealmentUI>();
        concealmentUi.Init(canvas);
        concealmentUi.ClosePanel();
        var convoy = Object.FindFirstObjectByType<CashConvoySystem>();
        convoy.Init();

        // Modal demo perekaman (diungkap di ringkasan) + cover kopi
        // dan guliran checkpoint dipaksa lolos agar tas uang cepat
        // menumpuk di brankas dalam video pendek.
        rig.Economy.AddCleanCash(30000);
        concealmentUi.PressCover(1); // Kaleng Kopi
        concealment.ForceNextRoll(10f);

        rig.Iso.smoothing = 2.4f;
        rig.Iso.SetDesired(Valle, 45f, 62f);
        rig.Iso.SnapToDesired();
        rig.Label.rectTransform.anchoredPosition = new Vector2(330f, 238f);
        rig.Label.rectTransform.sizeDelta = new Vector2(800f, 40f);
        rig.Label.fontSize = 28;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(330f, 204f);
        rig.Stats.rectTransform.sizeDelta = new Vector2(800f, 34f);
        rig.Stats.fontSize = 20;

        int step = 0;
        float stepAt = 0f;
        int cleanBeforeLaunder = -1;
        bool savedOk = false, loadedOk = false;
        int savedVaultSum = -1, vaultSumAfterLoad = -1;
        int savedDelivered = -1, deliveredAfterLoad = -1;
        int savedTrips = -1, tripsAfterLoad = -1;
        int vansAfterLoad = 0;
        int maxDockVault = 0, maxLaundryVault = 0;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;
            var dock = FindDock(rig);
            var laundry = FindLaundry(rig);
            if (dock != null)
                maxDockVault = Mathf.Max(maxDockVault, dock.Vault.Stored);
            if (laundry != null)
                maxLaundryVault = Mathf.Max(maxLaundryVault,
                                            laundry.Vault.Stored);

            switch (step)
            {
                case 0 when t >= 0.6f: // rantai + Laundromat + jalan
                    PlaceByName(rig, "Farm", new Vector3(-116f, 0f, 12f));
                    PlaceByName(rig, "Lab", new Vector3(-98f, 0f, 14f));
                    PlaceByName(rig, "Warehouse",
                                new Vector3(-82f, 0f, -14f));
                    PlaceByName(rig, "Export Dock",
                                new Vector3(-100f, 0f, -14f));
                    PlaceByName(rig, "Packaging",
                                new Vector3(-118f, 0f, -8f));
                    PlaceByName(rig, "Laundromat",
                                new Vector3(-80f, 0f, 13f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.DragTo(new Vector3(-120f, 0f, 0f));
                    roads.DragTo(new Vector3(-72f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                    fleet.BuyTruck(); fleet.BuyTruck();
                    fleet.EnsureSpawned();
                    // Panggung rekaman: kendaraan yang spawn jauh dari
                    // Valle dipindah ke jalan Valle agar rantai terlihat
                    // dalam satu video (diungkap di ringkasan).
                    int slot = 0;
                    foreach (var c in fleet.Couriers)
                        if (Vector3.Distance(c.transform.position, Valle) > 60f)
                            c.transform.position =
                                new Vector3(-112f + slot++ * 6f, 0f, 0f);
                    foreach (var v in fleet.Vans)
                        if (Vector3.Distance(v.transform.position, Valle) > 60f)
                            v.transform.position = new Vector3(-78f, 0f, 0f);
                    Debug.Log("TAHAP18_STAGE truk=" + fleet.Couriers.Count +
                              " van=" + fleet.Vans.Count +
                              " vanPos=" + (fleet.Vans.Count > 0
                                  ? fleet.Vans[0].transform.position
                                        .ToString("F0") : "-"));
                    step = 1; stepAt = t; break;
                case 1 when dock != null && dock.Vault.Stored > 0:
                    // Tas uang pertama terlihat di brankas dock.
                    step = 2; stepAt = t; break;
                case 1 when t >= 14f:
                    step = 2; stepAt = t; break;
                case 2 when convoy.TotalCollected > 0:
                    // Van/kurir mengangkat tas dari brankas.
                    cleanBeforeLaunder = rig.Economy.CleanCash;
                    step = 3; stepAt = t; break;
                case 2 when t >= 18f:
                    step = 3; stepAt = t; break;
                case 3 when convoy.TotalDelivered > 0 &&
                            laundry != null && laundry.TotalLaundered > 0:
                    // Tas tiba di Laundromat dan mulai dicuci.
                    step = 4; stepAt = t; break;
                case 3 when t >= 22f:
                    step = 4; stepAt = t; break;
                case 4 when convoy.TripsCompleted >= 2 || t >= 22f:
                    step = 5; stepAt = t; break;
                case 5 when t >= stepAt + 0.8f: // save + load
                    savedOk = saveManager.SaveGame("preview tahap18");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                    {
                        savedVaultSum = 0;
                        foreach (var bd in peek.buildings)
                            savedVaultSum += bd.vaultStored;
                        savedDelivered = peek.cashDelivered;
                        savedTrips = peek.cashTrips;
                    }
                    loadedOk = saveManager.LoadGame();
                    var dockAfter = FindDock(rig);
                    var laundryAfter = FindLaundry(rig);
                    vaultSumAfterLoad =
                        (dockAfter != null ? dockAfter.Vault.Stored : 0) +
                        (laundryAfter != null
                            ? laundryAfter.Vault.Stored : 0);
                    deliveredAfterLoad = convoy.TotalDelivered;
                    tripsAfterLoad = convoy.TripsCompleted;
                    vansAfterLoad = fleet.Vans.Count;
                    step = 6; stepAt = t; break;
            }

            // Kamera: dekat ke Export Dock saat tas menumpuk, ikuti
            // arah Laundromat saat konvoi mengantar, lalu lebar.
            if (step == 2)
                rig.Iso.SetDesired(new Vector3(-100f, 0f, -14f), 45f, 42f);
            else if (step == 3 || step == 4)
                rig.Iso.SetDesired(new Vector3(-88f, 0f, 2f), 45f, 52f);
            else
                rig.Iso.SetDesired(Valle, 45f, 62f);

            rig.Label.text =
                step <= 1 ? "TAHAP 18 — Rantai ekspor jalan" :
                step == 2 ? "Tas uang menumpuk di BRANKAS!" :
                step == 3 ? "Van Lapis Baja menjemput tas!" :
                step == 4 ? "Tas tiba — dicuci jadi Clean" :
                step == 5 ? "Konvoi uang terus jalan" :
                             "Save + load: brankas pulih";
            rig.Stats.text =
                "Clean $" + rig.Economy.CleanCash.ToString("N0") +
                "  Brankas $" + rig.Economy.TotalVaultCash.ToString("N0") +
                "  Diantar $" + convoy.TotalDelivered.ToString("N0") +
                "  Trip " + convoy.TripsCompleted;

            // Dunia dipercepat khusus rekaman agar ekspor + konvoi +
            // pencucian muat dalam satu video pendek.
            float wdt = dt * (step >= 6 ? 1.5f : step >= 4 ? 6f : WorldSpeed);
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

        var finalLaundry = FindLaundry(rig);
        bool ok = step == 6 && savedOk && loadedOk &&
                  maxDockVault >= 1500 &&
                  convoy.TotalCollected >= 1500 &&
                  convoy.TotalDelivered >= 1500 &&
                  convoy.TripsCompleted >= 1 &&
                  maxLaundryVault > 0 &&
                  finalLaundry != null && finalLaundry.TotalLaundered > 0 &&
                  savedVaultSum == vaultSumAfterLoad &&
                  savedDelivered == deliveredAfterLoad &&
                  savedTrips == tripsAfterLoad &&
                  vansAfterLoad >= 1 &&
                  rig.Economy.DirtyCash == 0;
        Debug.Log("RECORD_TAHAP18_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " brankasDockMaks=" + maxDockVault +
                  " brankasLaundryMaks=" + maxLaundryVault +
                  " dijemput=" + convoy.TotalCollected +
                  " diantar=" + convoy.TotalDelivered +
                  " trip=" + convoy.TripsCompleted +
                  " dicuci=" + (finalLaundry != null
                      ? finalLaundry.TotalLaundered : -1) +
                  " cleanSebelumCuci=" + cleanBeforeLaunder +
                  " cleanAkhir=" + rig.Economy.CleanCash +
                  " dirtyGlobal=" + rig.Economy.DirtyCash +
                  " totalDirty=" + rig.Economy.TotalDirtyCash +
                  " heatAkhir=" + rig.Economy.GlobalHeat.ToString("F0") +
                  " savedVault=" + savedVaultSum +
                  " vaultSesudahLoad=" + vaultSumAfterLoad +
                  " vanSesudahLoad=" + vansAfterLoad +
                  " bangunan=" + rig.Economy.Buildings.Count +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
