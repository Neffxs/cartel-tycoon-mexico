using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 37, 1280x720 30fps, ±26 detik:
/// Valle Inicial Heat 82 + panel INTEL -> konvoi raid DEA &
/// raid rival direncanakan TANPA informan (tidak ada
/// peringatan/minimap bersih) -> rekrut informan Kantor Polisi
/// Valle ($600/minggu) + Kota Rival Llanos ($450/minggu),
/// kedua ancaman terungkap ~2 menit sebelumnya: banner, jalur
/// + hitung mundur minimap, konvoi terlihat -> suap pejabat
/// menurunkan Heat &lt; 55, konvoi DEA DIBATALKAN putar balik ->
/// raid rival tiba sesuai peringatan, SUV menyerang Lab ->
/// save JSON + load (informan pulih) -> seminggu berlalu,
/// retainer diperpanjang otomatis -> panel statistik INTEL.
/// Khusus rekaman (diungkap): modal demo CleanCash $20.000,
/// DirtyCash $3.000 + Heat 82 mewakili kerajaan berjalan,
/// perencanaan operasi dipicu langsung (game normal: otomatis
/// saat Heat >= 75 / syarat ancaman rival, cooldown 6 menit),
/// waktu intelijen dipercepat x7 sesudah rekrut dan seminggu
/// dilompati agar muat di video, guliran terbongkar dipaksa
/// aman, serangan rival otomatis dimatikan, popup ditutup,
/// truk/van diparkir, save asli dibackup/dipulihkan.
/// Batchmode: -executeMethod RecordTahap37Preview.Run
/// </summary>
public static class RecordTahap37Preview
{
    const float Duration = 26f;
    static readonly Vector3 Valle = new Vector3(-86f, 0f, 14f);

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

        var rig = PreviewKit.Open("tahap37");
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
        // Tahap 31: kontrol kecepatan waktu & analitik grafik.
        var analytics =
            Object.FindFirstObjectByType<TimeControlAnalyticsSystem>();
        analytics.Init();
        analytics.ResetTimeAnalytics();
        var analyticsUi =
            Object.FindFirstObjectByType<TimeControlAnalyticsUI>();
        analyticsUi.Init(canvas);
        analyticsUi.ClosePanel();
        // Tahap 32: peristiwa dunia acak & krisis dinamis.
        var worldEvents =
            Object.FindFirstObjectByType<DynamicWorldEventManager>();
        worldEvents.Init();
        worldEvents.ResetWorldEvents();
        var worldUi =
            Object.FindFirstObjectByType<DynamicWorldEventUI>();
        worldUi.Init(canvas);
        worldUi.CloseBanner();
        worldUi.ClosePanel();
        // Tahap 33: siklus siang-malam & badai pasir gurun.
        var weather =
            Object.FindFirstObjectByType<DayNightCycleManager>();
        weather.Init();
        weather.ResetWeather();
        var weatherUi =
            Object.FindFirstObjectByType<DayNightWeatherUI>();
        weatherUi.Init(canvas);
        weatherUi.CloseBanner();
        weatherUi.ClosePanel();
        // Tahap 35: pencapaian & skin.
        var achievements =
            Object.FindFirstObjectByType<AchievementManager>();
        achievements.Init();
        achievements.ResetAchievements();
        var achievementUi =
            Object.FindFirstObjectByType<AchievementUI>();
        achievementUi.Init(canvas);
        achievementUi.ClosePanel();
        // Tahap 36: penyelundupan laut & dermaga rahasia.
        var sea = Object.FindFirstObjectByType<SeaSmugglingSystem>();
        sea.Init();
        sea.ResetSeaSmuggling();
        var seaUi = Object.FindFirstObjectByType<SeaSmugglingUI>();
        seaUi.Init(canvas);
        seaUi.ClosePanel();
        // Tahap 37: jaringan informan & sadap radar polisi.
        var intel = Object.FindFirstObjectByType<InformantNetworkSystem>();
        intel.Init();
        intel.ResetInformants();
        var intelUi = Object.FindFirstObjectByType<InformantNetworkUI>();
        intelUi.Init(canvas);
        intelUi.ClosePanel();
        // Demo diungkap: Valle Inicial terbuka (awal game memang
        // terbuka), modal demo + DirtyCash menumpuk + Heat tinggi
        // mewakili kerajaan yang sudah berjalan.
        var regionStates = new bool[territory.regions.Length];
        int valleIndex = -1, llanosIndex = -1;
        for (int r = 0; r < regionStates.Length; r++)
        {
            regionStates[r] =
                territory.regions[r].regionName == "Valle Inicial";
            if (territory.regions[r].regionName == "Valle Inicial")
                valleIndex = r;
            if (territory.regions[r].regionName == "Llanos del Centro")
                llanosIndex = r;
        }
        territory.RestoreUnlocked(regionStates);
        lieutenants.RestoreState(new System.Collections.Generic.List<int>(),
            new System.Collections.Generic.Dictionary<int, BuildingBase>(),
            -1, 0, 0);
        lieutenants.ResetSkills();
        rig.Economy.RestoreState(20000, 3000, 82f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(Valle, 0f, 92f);
        rig.Iso.SnapToDesired();
        rig.Label.fontSize = 23;
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 34f);
        rig.Stats.fontSize = 18;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(16f, 2f);
        ledger.SetDayFraction(0.35f);

        BuildingBase FindBuilding(string kind)
        {
            foreach (var b in rig.Economy.Buildings)
                if (b != null && b.buildingName == kind) return b;
            return null;
        }

        int step = 0, placed = 0;
        bool plannedHidden = false, bannerHiddenBefore = false;
        int minimapThreatsBefore = -1;
        bool hiredPrecinct = false, hiredRival = false;
        int cleanAfterHire = -1, retainerWeekly = -1;
        bool revealedBoth = false, bannerShown = false;
        int minimapDots = -1, minimapSegments = -1;
        float deaRemainingAtReveal = -1f;
        bool bribed = false;
        float heatBeforeBribe = -1f, heatAfterBribe = -1f;
        int calledOff = -1;
        bool rivalArrived = false;
        int warnings = -1, arrived = -1;
        bool savedOk = false, loadedOk = false;
        int saveInformants = -1, loadInformants = -1;
        int loadRetainers = -1;
        int weeksAfterRenewal = -1, retainersAfterRenewal = -1;
        int cleanAfterRenewal = -1;
        bool panelFinal = false;
        BuildingBase lab = null;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            for (int c = 0; c < fleet.Couriers.Count; c++)
            {
                fleet.Couriers[c].ResetJob();
                fleet.Couriers[c].transform.position =
                    new Vector3(-152f - c * 12f, 0f, -42f);
                fleet.Couriers[c].transform.rotation =
                    Quaternion.Euler(0f, 90f, 0f);
            }
            foreach (var van in fleet.Vans)
            {
                van.ResetJob();
                van.transform.position = new Vector3(-140f, 0f, -42f);
                van.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
            }
            ledger.SetDayFraction(0.35f);

            switch (step)
            {
                case 0 when t >= 0.6f: // bangun di Valle Inicial
                    if (PlaceByName(rig, "Farm",
                                    new Vector3(-118f, 0f, 16f)))
                        placed++;
                    if (PlaceByName(rig, "Lab",
                                    new Vector3(-94f, 0f, -4f)))
                        placed++;
                    if (PlaceByName(rig, "Warehouse",
                                    new Vector3(-118f, 0f, -26f)))
                        placed++;
                    lab = FindBuilding("Lab");
                    step = 1; break;
                case 1 when t >= 1.4f: // operasi direncanakan, TANPA intel
                    var dea = intel.PlanDeaConvoy(lab);
                    var raid = intel.PlanRivalRaid(lab);
                    plannedHidden = dea != null && raid != null &&
                                    !dea.revealed && !raid.revealed;
                    intelUi.SelectSite(
                        InformantSiteKind.PolicePrecinct, valleIndex);
                    intelUi.OpenPanel();
                    step = 2; break;
                case 2 when t >= 2.6f: // rekrut 2 informan via panel
                    minimapThreatsBefore = minimap.IntelThreatCount;
                    bannerHiddenBefore = !intelUi.IsBannerVisible;
                    intelUi.SelectSite(
                        InformantSiteKind.PolicePrecinct, valleIndex);
                    hiredPrecinct = intelUi.PressHire();
                    intelUi.SelectSite(
                        InformantSiteKind.RivalTown, llanosIndex);
                    hiredRival = intelUi.PressHire();
                    cleanAfterHire = rig.Economy.CleanCash;
                    retainerWeekly = intel.WeeklyRetainerTotal;
                    revealedBoth = intel.RevealedThreats().Count == 2;
                    foreach (var threat in intel.RevealedThreats())
                        if (threat.kind == IntelThreatKind.DeaConvoyRaid)
                            deaRemainingAtReveal = threat.secondsLeft;
                    step = 3; break;
                case 3 when t >= 4.2f: // tutup panel, lihat konvoi+minimap
                    intelUi.ClosePanel();
                    bannerShown = intelUi.IsBannerVisible;
                    minimapDots = minimap.IntelDotCount;
                    minimapSegments = minimap.IntelPathSegmentCount;
                    step = 4; break;
                case 4 when t >= 8.5f: // suap pejabat: Heat turun
                    heatBeforeBribe = rig.Economy.GlobalHeat;
                    bribed = rival.TryBribe();
                    heatAfterBribe = rig.Economy.GlobalHeat;
                    step = 5; break;
                case 5 when t >= 10.5f: // konvoi DEA putar balik
                    calledOff = intel.ThreatsCalledOff;
                    rig.Iso.SetDesired(new Vector3(-94f, 0f, -4f),
                                       0f, 62f);
                    step = 6; break;
                case 6 when t >= 19.8f: // raid rival tiba & menyerang
                    rivalArrived = rival.AttackActive;
                    warnings = intel.WarningsRevealed;
                    arrived = intel.ThreatsArrived;
                    rig.Iso.SetDesired(new Vector3(-94f, 0f, -4f),
                                       0f, 42f);
                    step = 7; break;
                case 7 when t >= 20.8f: // save + load JSON
                    savedOk = saveManager.SaveGame("preview tahap37");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null && peek.informants != null)
                        saveInformants = peek.informants.Count;
                    loadedOk = saveManager.LoadGame();
                    loadInformants = intel.ActiveInformants;
                    loadRetainers = intel.TotalRetainersPaid;
                    lab = FindBuilding("Lab");
                    rig.Iso.SetDesired(Valle, 0f, 92f);
                    step = 8; break;
                case 8 when t >= 22.2f: // seminggu berlalu (dipercepat)
                    for (int s = 0; s < 430; s++)
                    {
                        intel.ForceNextBurnRoll(99f); // demo: tidak bocor
                        intel.Tick(1f);
                    }
                    weeksAfterRenewal = intel.TotalWeeksPaid;
                    retainersAfterRenewal = intel.TotalRetainersPaid;
                    cleanAfterRenewal = rig.Economy.CleanCash;
                    step = 9; break;
                case 9 when t >= 23.4f: // panel statistik akhir
                    intelUi.OpenPanel();
                    panelFinal = intelUi.IsPanelOpen;
                    step = 10; break;
            }

            // Kamera mengikuti konvoi DEA yang terungkap, lalu
            // konvoi rival yang mendekat.
            var revealed = intel.RevealedThreats();
            if (step >= 4 && step <= 5 && revealed.Count > 0)
            {
                rig.Iso.smoothing = 5f;
                var cp = revealed[0].ConvoyPosition;
                rig.Iso.SetDesired(new Vector3(cp.x, 0f, cp.z), 0f, 58f);
            }
            else if (step == 6 && revealed.Count > 0)
            {
                rig.Iso.smoothing = 5f;
                var cp = revealed[revealed.Count - 1].ConvoyPosition;
                rig.Iso.SetDesired(new Vector3(cp.x, 0f, cp.z), 0f, 62f);
            }
            else rig.Iso.smoothing = 2.6f;

            rig.Label.text =
                step <= 1 ? "TAHAP 37 — Kantor Polisi Valle & kota rival, Heat 82" :
                step == 2 ? "Operasi DEA + rival direncanakan TANPA informan: tidak ada peringatan" :
                step == 3 ? "2 informan direkrut (retainer mingguan) — ancaman terungkap 2 menit!" :
                step == 4 ? "Jalur konvoi + hitung mundur di minimap, konvoi DEA bergerak" :
                step == 5 ? "Suap pejabat: Heat turun di bawah 55 — raid DEA dibatalkan" :
                step == 6 ? "Konvoi DEA putar balik; raid rival terus mendekat (minimap)" :
                step == 7 ? "Raid rival TIBA sesuai peringatan — SUV menyerang Lab" :
                step == 8 ? "Save + load: informan & retainer pulih dari JSON" :
                step == 9 ? "Seminggu berlalu: retainer diperpanjang otomatis" :
                             "Panel INTEL: cakupan, peringatan & statistik jaringan";
            rig.Stats.text =
                "Informan " + intel.ActiveInformants +
                "  Retainer $" + intel.WeeklyRetainerTotal.ToString("N0") +
                "/minggu  Terungkap " + intel.WarningsRevealed + "x" +
                "  Batal " + intel.ThreatsCalledOff +
                "  Tiba " + intel.ThreatsArrived +
                "  Heat " + rig.Economy.GlobalHeat.ToString("F0") +
                "  Clean $" + rig.Economy.CleanCash.ToString("N0");

            PreviewKit.TickWorld(rig, dt);
            maintenance = Object.FindFirstObjectByType<MaintenanceSystem>();
            diplomacy.Tick(dt);
            diplomacyUi.Tick(dt);
            air.Tick(dt);
            airUi.Tick(dt);
            ledgerUi.Tick(dt);
            ledgerUi.ClosePanel();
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
            lieutenantUi.Tick(dt);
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
            analyticsUi.Tick(dt);
            worldEvents.Tick(dt);
            worldUi.Tick(dt);
            weather.Tick(dt);
            weatherUi.Tick(dt);
            achievements.Tick(dt);
            achievementUi.Tick(dt);
            achievementUi.CloseToast();
            sea.Tick(dt);
            seaUi.Tick(dt);
            // Waktu intelijen dipercepat x7 sesudah rekrut agar
            // hitung mundur 2 menit muat di video (diungkap).
            intel.Tick(dt * (step >= 3 ? 7f : 1f));
            intelUi.Tick(dt);
            ambience.Tick(dt);
            rig.Iso.StepSmoothing(dt);
            if (culling != null && i % 15 == 0) culling.Refresh();
            if (audio != null) audio.Tick(dt);
            rig.Label.gameObject.SetActive(true);
            rig.Stats.gameObject.SetActive(true);
            rig.Label.transform.SetAsLastSibling();
            rig.Stats.transform.SetAsLastSibling();
            PreviewKit.Capture(rig, i);
        }
        PreviewKit.Close(rig);

        if (saveBackup != null) File.WriteAllText(savePath, saveBackup);
        else if (File.Exists(savePath)) File.Delete(savePath);

        bool ok = step == 10 && placed == 3 && plannedHidden &&
                  minimapThreatsBefore == 0 && bannerHiddenBefore &&
                  hiredPrecinct && hiredRival &&
                  retainerWeekly ==
                      InformantNetworkSystem.PrecinctRetainerPerWeek +
                      InformantNetworkSystem.RivalRetainerPerWeek &&
                  revealedBoth && bannerShown &&
                  deaRemainingAtReveal > 110f &&
                  minimapDots == 2 && minimapSegments > 10 &&
                  bribed && heatBeforeBribe >= 75f &&
                  heatAfterBribe < InformantNetworkSystem.DeaCallOffHeat &&
                  calledOff == 1 && rivalArrived &&
                  warnings == 2 && arrived == 1 &&
                  savedOk && loadedOk && saveInformants == 2 &&
                  loadInformants == 2 && loadRetainers == 1050 &&
                  weeksAfterRenewal == 4 &&
                  retainersAfterRenewal == 2100 &&
                  cleanAfterRenewal < cleanAfterHire && panelFinal;
        Debug.Log("RECORD_TAHAP37_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " tersembunyi=" + plannedHidden +
                  " minimapSebelum=" + minimapThreatsBefore +
                  " bannerSebelum=" + bannerHiddenBefore +
                  " rekrut=" + hiredPrecinct + "/" + hiredRival +
                  " retainerMingguan=$" + retainerWeekly +
                  " cleanSesudahRekrut=$" + cleanAfterHire +
                  " terungkap=" + revealedBoth +
                  " sisaDeaSaatUngkap=" +
                  deaRemainingAtReveal.ToString("F0") + "dtk" +
                  " banner=" + bannerShown +
                  " titikMinimap=" + minimapDots +
                  " segmenJalur=" + minimapSegments +
                  " suap=" + bribed + " heat=" +
                  heatBeforeBribe.ToString("F0") + "->" +
                  heatAfterBribe.ToString("F0") +
                  " batal=" + calledOff +
                  " rivalTiba=" + rivalArrived +
                  " peringatan=" + warnings + " tiba=" + arrived +
                  " saveInforman=" + saveInformants +
                  " loadInforman=" + loadInformants +
                  " loadRetainer=$" + loadRetainers +
                  " mingguSesudahPerpanjang=" + weeksAfterRenewal +
                  " retainerTotal=$" + retainersAfterRenewal +
                  " cleanAkhir=$" + cleanAfterRenewal +
                  " panelAkhir=" + panelFinal +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
