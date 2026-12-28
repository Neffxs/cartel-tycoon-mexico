using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
    /// Satu rekaman preview TAHAP 30, 1280x720 30fps, ±26 detik:
    /// Farm + Lab + Laundromat + jalan di Valle, rekrut 4 letnan
    /// (slot penuh, letnan ke-5 ditolak) -> deret lahan DIJUAL +
    /// gedung BANCO -> panel BANK: pinjam darurat $40.000 ->
    /// beli Private Hacienda (reputasi +15, slot 5, letnan ke-5
    /// berhasil direkrut) -> 1 hari dipercepat: cicilan otomatis
    /// $5.200 (bunga $1.200 + pokok $4.000) + gaji letnan ->
    /// beli Exclusive Nightclub + Cartel Monument (reputasi 65,
    /// slot 8) -> save JSON + load: pinjaman/aset/slot pulih.
    /// Khusus rekaman (diungkap di ringkasan): modal demo $20.000,
    /// 1 hari game dipercepat, truk/van diparkir, save asli
    /// dibackup/dipulihkan.
    /// Batchmode: -executeMethod RecordTahap30Preview.Run
    /// </summary>
public static class RecordTahap30Preview
{
    const float Duration = 26f;
    static readonly Vector3 Valle = new Vector3(-108f, 0f, -8f);
    static readonly Vector3 RowWest = new Vector3(-122f, 0f, -40f);
    static readonly Vector3 RowEast = new Vector3(-78f, 0f, -40f);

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

        var rig = PreviewKit.Open("tahap30");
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
        lieutenants.RestoreState(new System.Collections.Generic.List<int>(),
            new System.Collections.Generic.Dictionary<int, BuildingBase>(),
            -1, 0, 0);
        // Modal demo perekaman (diungkap): $20.000, reputasi 0.
        rig.Economy.RestoreState(20000, 0, 10f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(Valle, 0f, 45f);
        rig.Iso.SnapToDesired();
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 548f);

        int step = 0;
        int placed = 0;
        int roadTiles = 0;
        int hiredFirst = 0;
        bool fifthRejected = false;
        string fifthReason = "";
        int capStart = -1, capAfterHacienda = -1;
        int capAfterNightclub = -1, capEnd = -1;
        int cleanAfterHire = -1, cleanAfterBorrow = -1;
        int cleanAfterHacienda = -1, cleanAfterFifth = -1;
        int cleanAfterDay = -1, cleanAfterNightclub = -1;
        int cleanEnd = -1;
        bool borrowed = false, panelSeen = false;
        bool boughtHacienda = false, boughtNightclub = false;
        bool boughtMonument = false, fifthHired = false;
        int repAfterHacienda = -1, repEnd = -1;
        int outstandingAfterDay = -1, interestPaid = -1;
        int hiredEnd = -1;
        bool savedOk = false, loadedOk = false;
        int saveOutstanding = -1, loadOutstanding = -1;
        int saveOwned = -1, loadOwned = -1;
        int saveCap = -1, loadHired = -1, loadRep = -1;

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
                case 0 when t >= 0.6f: // bangun Valle + 4 letnan
                    if (PlaceByName(rig, "Farm",
                                    new Vector3(-124f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Lab",
                                    new Vector3(-112f, 0f, -15f))) placed++;
                    if (PlaceByName(rig, "Laundromat",
                                    new Vector3(-100f, 0f, -15f))) placed++;
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.BeginStroke();
                    roads.DragTo(new Vector3(-132f, 0f, 0f));
                    roads.DragTo(new Vector3(-76f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                    roadTiles = RoadNetwork.TileCount;
                    // 4 letnan termurah: Rosa, Diego, Valeria, Ernesto.
                    foreach (int idx in new[] { 3, 4, 7, 2 })
                        if (lieutenants.TryHire(idx)) hiredFirst++;
                    capStart = bank.MaxLieutenants;
                    fifthRejected = !lieutenants.CanHire(0,
                                                         out fifthReason);
                    cleanAfterHire = rig.Economy.CleanCash;
                    step = 1; break;
                case 1 when t >= 3.2f: // lahan DIJUAL + BANCO
                    rig.Iso.SetDesired(RowWest, 0f, 45f);
                    step = 2; break;
                case 2 when t >= 6.0f: // panel BANK + pinjam $40rb
                    bankUi.OpenPanel();
                    panelSeen = bankUi.IsPanelOpen;
                    borrowed = bankUi.PressBorrow(2);
                    cleanAfterBorrow = rig.Economy.CleanCash;
                    step = 3; break;
                case 3 when t >= 8.8f: // beli Hacienda + letnan ke-5
                    boughtHacienda =
                        bankUi.PressBuyLuxury(LuxuryKind.Hacienda);
                    cleanAfterHacienda = rig.Economy.CleanCash;
                    repAfterHacienda = rig.Economy.Reputation;
                    capAfterHacienda = bank.MaxLieutenants;
                    fifthHired = lieutenants.TryHire(0); // Marco
                    cleanAfterFifth = rig.Economy.CleanCash;
                    bankUi.ClosePanel();
                    rig.Iso.SetDesired(
                        new Vector3(-130f, 0f, -40f), 0f, 45f);
                    step = 4; break;
                case 4 when t >= 11.6f: // 1 hari: cicilan + gaji
                    bank.Tick(60f);        // khusus rekaman: dipercepat
                    lieutenants.Tick(60f); // gaji harian 5 letnan
                    outstandingAfterDay = bank.LoanOutstanding;
                    interestPaid = bank.TotalInterestPaid;
                    cleanAfterDay = rig.Economy.CleanCash;
                    rig.Iso.SetDesired(
                        new Vector3(-104f, 0f, -40f), 0f, 45f);
                    step = 5; break;
                case 5 when t >= 14.4f: // panel: beli Nightclub
                    bankUi.OpenPanel();
                    boughtNightclub =
                        bankUi.PressBuyLuxury(LuxuryKind.Nightclub);
                    cleanAfterNightclub = rig.Economy.CleanCash;
                    capAfterNightclub = bank.MaxLieutenants;
                    step = 6; break;
                case 6 when t >= 17.2f: // beli Monument, lihat deret
                    boughtMonument =
                        bankUi.PressBuyLuxury(LuxuryKind.Monument);
                    cleanEnd = rig.Economy.CleanCash;
                    repEnd = rig.Economy.Reputation;
                    capEnd = bank.MaxLieutenants;
                    hiredEnd = lieutenants.HiredCount;
                    bankUi.ClosePanel();
                    rig.Iso.SetDesired(RowEast, 0f, 45f);
                    step = 7; break;
                case 7 when t >= 20.2f: // panel ringkasan akhir
                    bankUi.OpenPanel();
                    rig.Iso.SetDesired(RowWest, 0f, 45f);
                    step = 8; break;
                case 8 when t >= 23.2f: // save + load
                    bankUi.ClosePanel();
                    savedOk = saveManager.SaveGame("preview tahap30");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                    {
                        saveOutstanding = peek.loanOutstanding;
                        saveOwned = peek.luxuryOwned != null
                            ? peek.luxuryOwned.FindAll(x => x).Count : -1;
                    }
                    loadedOk = saveManager.LoadGame();
                    loadOutstanding = bank.LoanOutstanding;
                    loadOwned = bank.OwnedCount;
                    saveCap = bank.MaxLieutenants;
                    loadHired = lieutenants.HiredCount;
                    loadRep = rig.Economy.Reputation;
                    rig.Iso.SetDesired(RowEast, 0f, 45f);
                    step = 9; break;
            }

            rig.Label.text =
                step <= 1 ? "TAHAP 30 — 4 letnan, slot penuh (maks 4)" :
                step == 2 ? "Lahan DIJUAL + gedung BANCO di Valle" :
                step == 3 ? "Panel BANK: pinjam darurat $40.000" :
                step == 4 ? "Hacienda terbeli: reputasi +15, slot 5" :
                step == 5 ? "Cicilan otomatis $5.200 + gaji letnan" :
                step == 6 ? "Nightclub terbeli: reputasi +20, slot 6" :
                step == 7 ? "Monument terbeli: reputasi 65, slot 8" :
                step == 8 ? "Panel: pinjaman + 3 aset mewah dimiliki" :
                             "Save + load: pinjaman & aset pulih";
            rig.Stats.text =
                "Clean $" + rig.Economy.CleanCash.ToString("N0") +
                "  Pinjaman $" + bank.LoanOutstanding.ToString("N0") +
                "  Cicilan $" + bank.NextPaymentDue.ToString("N0") +
                "/hari  Reputasi " + rig.Economy.Reputation +
                "  Letnan " + lieutenants.HiredCount + "/" +
                bank.MaxLieutenants +
                "  Aset mewah " + bank.OwnedCount + "/3";

            PreviewKit.TickWorld(rig, dt);
            maintenance = Object.FindFirstObjectByType<MaintenanceSystem>();
            diplomacy.Tick(dt);
            diplomacyUi.Tick(dt);
            air.Tick(dt);
            airUi.Tick(dt);
            ledger.Tick(dt);
            // ambience.Tick dilewati khusus rekaman (pola Tahap 28:
            // plume asap partikel crash di renderer batchmode).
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
            towns.Tick(dt);
            townUi.Tick(dt);
            bank.Tick(dt);
            bankUi.Tick(dt);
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

        bool ok = step == 9 && placed == 3 && roadTiles >= 25 &&
                  hiredFirst == 4 && capStart == 4 && fifthRejected &&
                  panelSeen && borrowed &&
                  cleanAfterBorrow - cleanAfterHire == 40000 &&
                  boughtHacienda &&
                  cleanAfterBorrow - cleanAfterHacienda == 7000 &&
                  repAfterHacienda == 15 && capAfterHacienda == 5 &&
                  fifthHired &&
                  cleanAfterHacienda - cleanAfterFifth == 2500 &&
                  outstandingAfterDay == 36000 && interestPaid == 1200 &&
                  cleanAfterFifth - cleanAfterDay == 5200 + 560 &&
                  boughtNightclub &&
                  cleanAfterDay - cleanAfterNightclub == 10000 &&
                  capAfterNightclub == 6 &&
                  boughtMonument &&
                  cleanAfterNightclub - cleanEnd == 15000 &&
                  repEnd == 65 && capEnd == 8 && hiredEnd == 5 &&
                  savedOk && loadedOk &&
                  saveOutstanding == 36000 && loadOutstanding == 36000 &&
                  saveOwned == 3 && loadOwned == 3 &&
                  saveCap == 8 && loadHired == 5 && loadRep == 65;
        Debug.Log("RECORD_TAHAP30_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " tileJalan=" + roadTiles +
                  " letnanAwal=" + hiredFirst +
                  " slotAwal=" + capStart +
                  " letnan5Ditolak=" + fifthRejected +
                  " alasan='" + fifthReason + "'" +
                  " pinjam=" + borrowed +
                  " cleanPinjam=" + cleanAfterHire + "->" +
                  cleanAfterBorrow +
                  " hacienda=" + boughtHacienda +
                  " reputasiHacienda=" + repAfterHacienda +
                  " slotHacienda=" + capAfterHacienda +
                  " letnan5=" + fifthHired +
                  " cicilanSisaPokok=" + outstandingAfterDay +
                  " bungaTerbayar=" + interestPaid +
                  " cleanHari=" + cleanAfterFifth + "->" +
                  cleanAfterDay +
                  " nightclub=" + boughtNightclub +
                  " slotNightclub=" + capAfterNightclub +
                  " monument=" + boughtMonument +
                  " reputasiAkhir=" + repEnd +
                  " slotAkhir=" + capEnd +
                  " letnanAkhir=" + hiredEnd +
                  " cleanAkhir=" + cleanEnd +
                  " savePokok=" + saveOutstanding +
                  " loadPokok=" + loadOutstanding +
                  " saveAset=" + saveOwned +
                  " loadAset=" + loadOwned +
                  " loadSlot=" + saveCap +
                  " loadLetnan=" + loadHired +
                  " loadReputasi=" + loadRep +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
