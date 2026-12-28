using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 19, 1280x720 30fps, ±26 detik:
/// rekrut 3 letnan + tugaskan (bar loyalitas 80%) -> gaji harian
/// hari ke-1 terbayar dari CleanCash (loyalitas naik) -> heat 85:
/// loyalitas letnan bertugas terkuras -> Marco & Ernesto
/// diistirahatkan (loyalitas pulih) sementara Rosa tetap di zona
/// heat -> CleanCash habis: gaji telat berhari-hari, loyalitas
/// anjlok -> Rosa 0% BERKHIANAT mencuri $500 DirtyCash dari
/// brankas Export Dock (tas uang terlihat hilang) -> Ernesto 0%
/// BERKHIANAT membocorkan lokasi ke polisi (heat +30) -> Marco
/// yang rajin istirahat tetap loyal -> save JSON + load:
/// loyalitas Marco, statistik pengkhianatan pulih persis.
/// Khusus rekaman (diungkap di ringkasan): modal demo CleanCash,
/// $600 DirtyCash ditaruh di brankas dock, heat dinaikkan lalu
/// diturunkan ke 40, waktu letnan dipercepat per hari, save asli
/// pengguna dibackup dan dipulihkan di akhir.
/// Batchmode: -executeMethod RecordTahap19Preview.Run
/// </summary>
public static class RecordTahap19Preview
{
    const float Duration = 26f;
    static readonly Vector3 Valle = new Vector3(-102f, 0f, 4f);
    // Indeks Definitions: Marco Enforcer, Ernesto Accountant, Rosa.
    const int Marco = 0, Ernesto = 2, Rosa = 3;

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

        var rig = PreviewKit.Open("tahap19");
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
        storyUi.HideDialogue(); // fokus rekaman: loyalitas letnan
        var concealment = Object.FindFirstObjectByType<ConcealmentSystem>();
        concealment.Init();
        var concealmentUi = Object.FindFirstObjectByType<ConcealmentUI>();
        concealmentUi.Init(canvas);
        concealmentUi.ClosePanel();
        var convoy = Object.FindFirstObjectByType<CashConvoySystem>();
        convoy.Init();

        // Modal demo perekaman (diungkap di ringkasan).
        rig.Economy.AddCleanCash(20000);

        rig.Iso.smoothing = 2.4f;
        rig.Iso.SetDesired(Valle, 45f, 62f);
        rig.Iso.SnapToDesired();
        rig.Label.rectTransform.anchoredPosition = new Vector2(330f, 238f);
        rig.Label.rectTransform.sizeDelta = new Vector2(800f, 40f);
        rig.Label.fontSize = 28;
        rig.Stats.rectTransform.anchoredPosition = new Vector2(330f, 204f);
        rig.Stats.rectTransform.sizeDelta = new Vector2(800f, 34f);
        rig.Stats.fontSize = 20;

        // Majukan waktu letnan per detik game (realistis, dipercepat).
        void Advance(float seconds)
        {
            for (float s = 0f; s < seconds; s += 1f)
                lieutenants.Tick(1f);
            lieutenantUi.Refresh();
        }

        int step = 0;
        bool savedOk = false, loadedOk = false;
        float marcoLoyaltySaved = -1f, marcoLoyaltyLoaded = -1f;
        int betrayalsSaved = -1, betrayalsLoaded = -1;
        int stolenSaved = -1, stolenLoaded = -1;
        int vaultBeforeSteal = -1, vaultAfterSteal = -1;
        float heatBeforeLeak = -1f, heatAfterLeak = -1f;
        int cleanBeforePayday = -1, cleanAfterPayday = -1;

        int frames = Mathf.RoundToInt(Duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;

            switch (step)
            {
                case 0 when t >= 0.6f: // bangunan + rekrut + tugaskan
                    PlaceByName(rig, "Farm", new Vector3(-116f, 0f, 12f));
                    PlaceByName(rig, "Lab", new Vector3(-98f, 0f, 14f));
                    PlaceByName(rig, "Export Dock",
                                new Vector3(-100f, 0f, -14f));
                    PlaceByName(rig, "Laundromat",
                                new Vector3(-80f, 0f, 13f));
                    // $600 DirtyCash fisik di brankas dock (panggung
                    // rekaman) — nanti dicuri Rosa saat berkhianat.
                    var dock = FindBuilding(rig, "Export Dock")
                        as ExportDock;
                    if (dock != null) dock.Vault.AddCash(600);
                    lieutenants.TryHire(Marco);
                    lieutenants.TryHire(Ernesto);
                    lieutenants.TryHire(Rosa);
                    lieutenants.TryAssign(Marco,
                        FindBuilding(rig, "Farm"));
                    lieutenants.TryAssign(Rosa,
                        FindBuilding(rig, "Lab"));
                    lieutenants.TryAssign(Ernesto,
                        FindBuilding(rig, "Laundromat"));
                    lieutenantUi.OpenModal();
                    lieutenantUi.SetScroll(0f);
                    step = 1; break;
                case 1 when t >= 3.6f: // hari 1: gaji harian terbayar
                    cleanBeforePayday = rig.Economy.CleanCash;
                    Advance(60f);
                    cleanAfterPayday = rig.Economy.CleanCash;
                    step = 2; break;
                case 2 when t >= 6.2f: // heat tinggi menguras loyalitas
                    rig.Economy.AddHeat(85f);
                    Advance(25f);
                    step = 3; break;
                case 3 when t >= 8.8f: // istirahat vs tetap di zona heat
                    lieutenants.Unassign(Marco);
                    lieutenants.Unassign(Ernesto);
                    Advance(20f);
                    step = 4; break;
                case 4 when t >= 11.4f: // hari 2 terbayar, lalu kas habis
                    lieutenants.TryAssign(Ernesto,
                        FindBuilding(rig, "Laundromat"));
                    Advance(15f); // gaji hari ke-2 terbayar penuh
                    // Kas bersih habis (panggung rekaman): gaji
                    // berikutnya pasti telat.
                    rig.Economy.TrySpendCleanCash(rig.Economy.CleanCash);
                    // Heat diturunkan ke 40 (panggung rekaman) agar
                    // bocoran Ernesto nanti tidak langsung raid.
                    if (rig.Economy.GlobalHeat > 40f)
                        rig.Economy.ReduceHeat(
                            rig.Economy.GlobalHeat - 40f);
                    lieutenantUi.Refresh();
                    step = 5; break;
                case 5 when t >= 14.0f: // 2 hari gaji telat
                    Advance(120f);
                    step = 6; break;
                case 6 when t >= 16.6f: // Rosa 0%: curi brankas
                    var dock2 = FindBuilding(rig, "Export Dock")
                        as ExportDock;
                    vaultBeforeSteal = dock2 != null
                        ? dock2.Vault.Stored : -1;
                    lieutenantUi.CloseModal(); // lihat brankas + banner
                    Advance(60f);
                    vaultAfterSteal = dock2 != null
                        ? dock2.Vault.Stored : -1;
                    step = 7; break;
                case 7 when t >= 19.4f: // Ernesto 0%: bocor ke polisi
                    lieutenantUi.CloseBetrayalBanner();
                    heatBeforeLeak = rig.Economy.GlobalHeat;
                    Advance(120f); // 2 hari telat lagi: Ernesto 0%
                    heatAfterLeak = rig.Economy.GlobalHeat;
                    step = 8; break;
                case 8 when t >= 22.2f: // save + load
                    lieutenantUi.CloseBetrayalBanner();
                    savedOk = saveManager.SaveGame("preview tahap19");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null)
                    {
                        betrayalsSaved = peek.betrayalCount;
                        stolenSaved = peek.totalStolenDirtyCash;
                        foreach (var ld in peek.lieutenants)
                            if (ld.index == Marco)
                                marcoLoyaltySaved = ld.loyalty;
                    }
                    loadedOk = saveManager.LoadGame();
                    marcoLoyaltyLoaded = lieutenants.LoyaltyOf(Marco);
                    betrayalsLoaded = lieutenants.BetrayalCount;
                    stolenLoaded = lieutenants.TotalStolenDirtyCash;
                    lieutenantUi.OpenModal();
                    lieutenantUi.SetScroll(0f);
                    step = 9; break;
            }

            // Kamera: lebar di Valle; dekat Export Dock saat Rosa
            // mencuri tas uang dari brankasnya.
            if (step == 7)
                rig.Iso.SetDesired(new Vector3(-100f, 0f, -14f), 45f, 40f);
            else
                rig.Iso.SetDesired(Valle, 45f, 62f);

            rig.Label.text =
                step <= 1 ? "TAHAP 19 — Rekrut & tugaskan letnan" :
                step == 2 ? "Gaji harian terbayar — loyalitas naik" :
                step == 3 ? "Heat 85! Loyalitas bertugas terkuras" :
                step == 4 ? "Istirahat pulih, Rosa tetap terkuras" :
                step == 5 ? "CleanCash habis — gaji akan telat!" :
                step == 6 ? "Gaji telat 2 hari — loyalitas anjlok" :
                step == 7 ? "Rosa BERKHIANAT — curi brankas!" :
                step == 8 ? "Ernesto BERKHIANAT — bocor ke polisi!" :
                             "Save + load: loyalitas Marco pulih";
            rig.Stats.text =
                "Clean $" + rig.Economy.CleanCash.ToString("N0") +
                "  Heat " + rig.Economy.GlobalHeat.ToString("F0") +
                "  Loyal M/E/R " +
                (lieutenants.IsHired(Marco)
                    ? lieutenants.LoyaltyOf(Marco).ToString("F0") : "X") +
                "/" +
                (lieutenants.IsHired(Ernesto)
                    ? lieutenants.LoyaltyOf(Ernesto).ToString("F0") : "X") +
                "/" +
                (lieutenants.IsHired(Rosa)
                    ? lieutenants.LoyaltyOf(Rosa).ToString("F0") : "X") +
                "%  Khianat " + lieutenants.BetrayalCount;

            rig.Economy.Tick(dt);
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

        bool ok = step == 9 && savedOk && loadedOk &&
                  cleanBeforePayday - cleanAfterPayday == 350 &&
                  lieutenants.BetrayalCount == 2 &&
                  lieutenants.TotalStolenDirtyCash == 500 &&
                  vaultBeforeSteal == 600 && vaultAfterSteal == 100 &&
                  heatAfterLeak - heatBeforeLeak >= 29f &&
                  lieutenants.IsHired(Marco) &&
                  !lieutenants.IsHired(Ernesto) &&
                  !lieutenants.IsHired(Rosa) &&
                  marcoLoyaltySaved > 50f &&
                  Mathf.Abs(marcoLoyaltySaved - marcoLoyaltyLoaded) < 0.6f &&
                  betrayalsSaved == 2 && betrayalsLoaded == 2 &&
                  stolenSaved == 500 && stolenLoaded == 500 &&
                  lieutenants.DaysElapsed == 7;
        Debug.Log("RECORD_TAHAP19_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " gajiHari1=" + (cleanBeforePayday - cleanAfterPayday) +
                  " hari=" + lieutenants.DaysElapsed +
                  " gajiTelatTotal=" + lieutenants.TotalMissedSalaries +
                  " pengkhianatan=" + lieutenants.BetrayalCount +
                  " dicuri=" + lieutenants.TotalStolenDirtyCash +
                  " brankas=" + vaultBeforeSteal + "->" + vaultAfterSteal +
                  " heatBocor=" + heatBeforeLeak.ToString("F0") + "->" +
                  heatAfterLeak.ToString("F0") +
                  " loyalMarcoSave=" + marcoLoyaltySaved.ToString("F1") +
                  " loyalMarcoLoad=" + marcoLoyaltyLoaded.ToString("F1") +
                  " pesanTerakhir=" + lieutenants.LastBetrayalMessage +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
