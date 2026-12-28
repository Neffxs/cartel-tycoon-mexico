using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 25, 1280x720 30fps, ±26 detik:
/// markas Los Halcones di Llanos del Centro -> panel DIPLOMASI:
/// SABOTASE markas Halcones oleh regu Marco "El Martillo" (Enforcer)
/// -> ledakan, kekuatan 55->30, jarahan -> GENCATAN SENJATA lalu
/// PAKTA penyelundupan bersama dengan Cartel Escorpion -> SERBU
/// MARKAS Halcones: konvoi regu baku tembak di gerbang, markas
/// DIREBUT (bendera berganti teal, jarahan, reputasi) -> gencatan
/// dengan La Hermandad Roja membuat semua rival damai sehingga
/// serangan SUV Tahap 13 berhenti -> save JSON + load: keadaan
/// rival &amp; statistik pulih -> bagi hasil pakta + upeti markas
/// masuk sebagai DirtyCash.
/// Khusus rekaman (diungkap di ringkasan): modal demo, Llanos
/// dibuka dengan TryUnlock nyata ($5.000), Marco direkrut nyata,
/// 2 penjaga direkrut nyata, truk/van lain diparkir, save asli
/// pengguna dibackup dan dipulihkan.
/// Batchmode: -executeMethod RecordTahap25Preview.Run
/// </summary>
public static class RecordTahap25Preview
{
    const float Duration = 26f;
    static readonly Vector3 Valle = new Vector3(-108f, 0f, -6f);
    static readonly Vector3 Hq = new Vector3(148f, 0f, 38f);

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

        var rig = PreviewKit.Open("tahap25");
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
        storyUi.HideDialogue(); // fokus rekaman: diplomasi & turf war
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
        // Tahap 25: sistem + panel diplomasi & turf war.
        var diplomacy = Object.FindFirstObjectByType<DiplomacyTurfWarSystem>();
        diplomacy.Init();
        diplomacy.ResetDiplomacy();
        var diplomacyUi = Object.FindFirstObjectByType<DiplomacyUI>();
        diplomacyUi.Init(canvas);
        diplomacyUi.ClosePanel();

        // Modal demo perekaman (diungkap): unlock Llanos $5.000 +
        // 3 bangunan + rekrut Marco + 2 penjaga + semua aksi diplomasi.
        rig.Economy.RestoreState(60000, 0, 15f);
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

        var halcones = diplomacy.Rivals[0];
        var escorpion = diplomacy.Rivals[1];
        var hermandad = diplomacy.Rivals[2];

        int step = 0;
        bool unlocked = false;
        int placed = 0;
        bool hiredMarco = false;
        int guardsHired = 0;
        bool panelSeen = false;
        bool sabotageDispatched = false;
        int strengthAfterSabotage = -1;
        bool truceEscorpion = false, pactEscorpion = false;
        bool assaultDispatched = false;
        bool captured = false;
        bool truceHermandad = false;
        bool allPacified = false, attacksSuppressed = false;
        int lootBeforeSave = -1, dirtyBeforeSave = -1;
        bool savedOk = false, loadedOk = false;
        int saveRivals = -1, saveCaptured = -1, saveTruces = -1;
        int savePacts = -1, saveSabotages = -1;
        string loadHalcones = "", loadEscorpion = "", loadHermandad = "";
        int loadLoot = -1;
        float squadPower = 0f;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            // Truk/van diparkir jauh (khusus rekaman): fokus turf war.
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
                case 0 when t >= 0.6f: // unlock + bangun + rekrut + panel
                    for (int r = 0; r < territory.regions.Length; r++)
                        if (territory.regions[r].regionName ==
                            "Llanos del Centro")
                            unlocked = territory.TryUnlock(r);
                    if (PlaceByName(rig, "Warehouse",
                                    new Vector3(-128f, 0f, -18f))) placed++;
                    if (PlaceByName(rig, "Gas Station",
                                    new Vector3(-104f, 0f, 14f))) placed++;
                    if (PlaceByName(rig, "Warehouse",
                                    new Vector3(112f, 0f, 14f))) placed++;
                    hiredMarco = lieutenants.TryHire(0); // Marco Enforcer
                    var forwardBase = FindAt(rig, "Warehouse", 112f);
                    if (forwardBase != null && rival.HireGuard(forwardBase))
                        guardsHired++;
                    if (forwardBase != null && rival.HireGuard(forwardBase))
                        guardsHired++;
                    squadPower = diplomacy.SquadPower(0);
                    diplomacyUi.OpenPanel();
                    diplomacyUi.SelectRival(0);
                    panelSeen = diplomacyUi.IsPanelOpen;
                    step = 1; break;
                case 1 when t >= 1.8f: // sabotase lewat panel UI
                    sabotageDispatched = diplomacyUi.PressSabotage();
                    diplomacyUi.ClosePanel();
                    step = 2; break;
                case 2 when t >= 6.2f: // ledakan sabotase sudah terjadi
                    strengthAfterSabotage = halcones.strength;
                    diplomacyUi.OpenPanel();
                    diplomacyUi.SelectRival(1);
                    step = 3; break;
                case 3 when t >= 7.4f: // gencatan dengan Escorpion
                    truceEscorpion = diplomacyUi.PressTruce();
                    step = 4; break;
                case 4 when t >= 8.4f: // pakta bersama Escorpion
                    pactEscorpion = diplomacyUi.PressPact();
                    diplomacyUi.SelectRival(0);
                    step = 5; break;
                case 5 when t >= 9.4f: // serbu markas Halcones
                    assaultDispatched = diplomacyUi.PressAssault();
                    diplomacyUi.ClosePanel();
                    step = 6; break;
                case 6 when t >= 13.8f: // markas direbut, gencatan ketiga
                    captured = halcones.state ==
                               RivalRelationState.Captured;
                    diplomacyUi.OpenPanel();
                    diplomacyUi.SelectRival(2);
                    step = 7; break;
                case 7 when t >= 14.8f: // semua rival damai
                    truceHermandad = diplomacyUi.PressTruce();
                    allPacified = diplomacy.AllPacified;
                    attacksSuppressed = rival.DiplomacySuppressesAttacks;
                    step = 8; break;
                case 8 when t >= 16.2f: // save + load diplomasi
                    lootBeforeSave = diplomacy.TotalLootDirtyCash;
                    dirtyBeforeSave = rig.Economy.DirtyCash;
                    savedOk = saveManager.SaveGame("preview tahap25");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                    {
                        saveRivals = peek.diplomacyRivals.Count;
                        saveCaptured = peek.diplomacyCaptured;
                        saveTruces = peek.diplomacyTruces;
                        savePacts = peek.diplomacyPacts;
                        saveSabotages = peek.diplomacySabotages;
                    }
                    loadedOk = saveManager.LoadGame();
                    loadHalcones = halcones.state.ToString();
                    loadEscorpion = escorpion.state.ToString();
                    loadHermandad = hermandad.state.ToString();
                    loadLoot = diplomacy.TotalLootDirtyCash;
                    diplomacyUi.OpenPanel();
                    diplomacyUi.SelectRival(0);
                    step = 9; break;
                case 9 when t >= 19.6f: // tutup panel, pendapatan jalan
                    diplomacyUi.ClosePanel();
                    step = 10; break;
            }

            // Kamera: Valle -> markas Halcones -> lebar di akhir.
            Vector3 camTarget = t < 1.2f ? Valle : Hq;
            float camZoom = t < 1.2f ? 78f : t < 19.6f ? 68f : 85f;
            rig.Iso.SetDesired(camTarget, 0f, camZoom);

            rig.Label.text =
                step <= 1 ? "TAHAP 25 — Markas kartel rival & diplomasi" :
                step == 2 ? "Sabotase: regu Marco menyusup ke markas" :
                step == 3 ? "Kekuatan Halcones terkikis, jarahan masuk" :
                step == 4 ? "Gencatan senjata dengan Cartel Escorpion" :
                step == 5 ? "Pakta penyelundupan bersama ditandatangani" :
                step == 6 ? "SERBU MARKAS Los Halcones!" :
                step == 7 ? "Markas direbut! Bendera berganti warna kita" :
                step == 8 ? "Semua rival damai: serangan SUV berhenti" :
                step == 9 ? "Save + load: diplomasi & markas pulih" :
                             "Bagi hasil pakta + upeti markas masuk";
            rig.Stats.text =
                "Direbut " + diplomacy.CapturedCount + "/3" +
                "  Jarahan $" + diplomacy.TotalLootDirtyCash.ToString("N0") +
                "  Pakta $" + diplomacy.TotalPactIncome.ToString("N0") +
                "  Upeti $" + diplomacy.TotalTribute.ToString("N0") +
                "  Dirty $" + rig.Economy.DirtyCash.ToString("N0");

            PreviewKit.TickWorld(rig, dt);
            diplomacy.Tick(dt);
            diplomacyUi.Tick(dt);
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

        if (saveBackup != null) File.WriteAllText(savePath, saveBackup);
        else if (File.Exists(savePath)) File.Delete(savePath);

        bool ok = step == 10 && unlocked && placed == 3 &&
                  hiredMarco && guardsHired == 2 && panelSeen &&
                  squadPower >= 80f &&
                  sabotageDispatched && strengthAfterSabotage == 30 &&
                  truceEscorpion && pactEscorpion &&
                  assaultDispatched && captured &&
                  truceHermandad && allPacified && attacksSuppressed &&
                  lootBeforeSave == 3200 && dirtyBeforeSave >= 2500 &&
                  savedOk && loadedOk &&
                  saveRivals == 3 && saveCaptured == 1 &&
                  saveTruces == 2 && savePacts == 1 &&
                  saveSabotages == 1 &&
                  loadHalcones == "Captured" &&
                  loadEscorpion == "Pact" &&
                  loadHermandad == "Truce" &&
                  loadLoot == lootBeforeSave &&
                  diplomacy.TotalPactIncome >= 350 &&
                  diplomacy.TotalTribute >= 205;
        Debug.Log("RECORD_TAHAP25_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " unlockLlanos=" + unlocked +
                  " bangunan=" + placed +
                  " marco=" + hiredMarco +
                  " penjaga=" + guardsHired +
                  " kekuatanRegu=" + squadPower.ToString("F0") +
                  " panel=" + panelSeen +
                  " sabotase=" + sabotageDispatched +
                  " kuatHalconesSesudahSabotase=" + strengthAfterSabotage +
                  " gencatanEscorpion=" + truceEscorpion +
                  " paktaEscorpion=" + pactEscorpion +
                  " serbu=" + assaultDispatched +
                  " direbut=" + captured +
                  " gencatanHermandad=" + truceHermandad +
                  " semuaDamai=" + allPacified +
                  " seranganBerhenti=" + attacksSuppressed +
                  " jarahan=" + lootBeforeSave +
                  " dirtySebelumSave=" + dirtyBeforeSave +
                  " saveRival=" + saveRivals +
                  " saveDirebut=" + saveCaptured +
                  " saveGencatan=" + saveTruces +
                  " savePakta=" + savePacts +
                  " saveSabotase=" + saveSabotages +
                  " loadHalcones=" + loadHalcones +
                  " loadEscorpion=" + loadEscorpion +
                  " loadHermandad=" + loadHermandad +
                  " loadJarahan=" + loadLoot +
                  " bagiHasilPakta=" + diplomacy.TotalPactIncome +
                  " upeti=" + diplomacy.TotalTribute +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
