using System.IO;
using UnityEditor;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 27, 1280x720 30fps, ±26 detik:
/// Farm + Lab + Laundromat + jalan dengan HUD lengkap dan tombol
/// MODE FOTO di menu atas -> masuk mode foto: semua HUD hilang,
/// bar sinematik muncul -> preset SUDUT JALAN (pitch rendah,
/// zoom dekat setinggi jalan) -> ORBIT otomatis + MIRING (tilt)
/// -> AMBIL FOTO: PNG bersih 1920x1080 tersimpan -> SEMBUNYIKAN
/// UI: hanya tombol TAMPILKAN UI -> UI dipulihkan, PANORAMA ->
/// KELUAR: HUD kembali persis, pitch isometrik 50 -> save JSON +
/// load: statistik foto pulih.
/// Khusus rekaman (diungkap di ringkasan): modal demo, label fase
/// preview ditampilkan lagi di atas frame bersih (bukan HUD game),
/// truk/van diparkir, save asli pengguna dibackup dan dipulihkan.
/// Batchmode: -executeMethod RecordTahap27Preview.Run
/// </summary>
public static class RecordTahap27Preview
{
    const float Duration = 26f;
    static readonly Vector3 Valle = new Vector3(-108f, 0f, -8f);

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

    static int ActiveCanvasChildren(Canvas canvas)
    {
        int n = 0;
        for (int i = 0; i < canvas.transform.childCount; i++)
            if (canvas.transform.GetChild(i).gameObject.activeSelf) n++;
        return n;
    }

    public static void Run()
    {
        RoadNetwork.Clear();
        string savePath = SaveLoadManager.SavePath;
        string saveBackup = File.Exists(savePath)
            ? File.ReadAllText(savePath) : null;

        var rig = PreviewKit.Open("tahap27");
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

        // Modal demo perekaman (diungkap): 3 bangunan + jalan aspal
        // + jalan aspal.
        rig.Economy.RestoreState(30000, 0, 10f);
        rig.Economy.RestoreTerrorState(0f, 0);

        rig.Iso.smoothing = 2.6f;
        rig.Iso.SetDesired(Valle, 0f, 45f);
        rig.Iso.SnapToDesired();
        rig.Label.rectTransform.anchoredPosition = new Vector2(16f, 548f);

        int step = 0;
        int placed = 0;
        int roadTiles = 0;
        int hudBefore = -1, hudInPhoto = -1, hiddenCount = -1;
        bool entered = false, barVisible = false;
        float streetPitch = -1f, streetZoom = -1f;
        float orbitYawStart = 0f, orbitYawEnd = 0f, tiltAfter = -1f;
        string photoPath = "";
        long photoBytes = 0;
        bool uiHiddenBarOff = false, restoreVisible = false;
        bool uiRestoredBarOn = false;
        float panoramaPitch = -1f, panoramaZoom = -1f;
        bool exited = false;
        int hudAfterExit = -1;
        float pitchAfterExit = -1f;
        bool savedOk = false, loadedOk = false;
        int savePhotos = -1, loadPhotos = -1;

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
                case 0 when t >= 0.6f: // bangun + jalan, HUD lengkap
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
                    step = 1; break;
                case 1 when t >= 3.2f: // MODE FOTO dari menu atas
                    hudBefore = ActiveCanvasChildren(canvas);
                    entered = photoUi.PressPhotoButton();
                    hiddenCount = photo.HiddenHudCount;
                    hudInPhoto = ActiveCanvasChildren(canvas);
                    barVisible = photoUi.BarRoot != null &&
                                 photoUi.BarRoot.activeSelf;
                    step = 2; break;
                case 2 when t >= 6.0f: // SUDUT JALAN low-angle
                    rig.Iso.SetDesired(new Vector3(-112f, 0f, -6f),
                                       180f, 30f);
                    photoUi.PressStreetLevel();
                    streetPitch = rig.Iso.DesiredPitch;
                    streetZoom = rig.Iso.DesiredZoom;
                    step = 3; break;
                case 3 when t >= 9.0f: // ORBIT otomatis + tilt
                    orbitYawStart = rig.Iso.DesiredYaw;
                    photoUi.PressOrbit();
                    photoUi.PressTilt(6f);
                    photoUi.PressTilt(6f);
                    tiltAfter = rig.Iso.DesiredRoll;
                    step = 4; break;
                case 4 when t >= 12.4f: // AMBIL FOTO bersih
                    orbitYawEnd = rig.Iso.DesiredYaw;
                    photoPath = photoUi.PressCapture();
                    photoBytes = photoPath.Length > 0 &&
                                 File.Exists(photoPath)
                        ? new FileInfo(photoPath).Length : 0;
                    step = 5; break;
                case 5 when t >= 14.8f: // SEMBUNYIKAN UI
                    photoUi.PressHideUi();
                    uiHiddenBarOff = photoUi.BarRoot != null &&
                                     !photoUi.BarRoot.activeSelf;
                    restoreVisible = photoUi.RestoreRoot != null &&
                                     photoUi.RestoreRoot.activeSelf;
                    step = 6; break;
                case 6 when t >= 17.4f: // TAMPILKAN UI + PANORAMA
                    photoUi.PressRestoreUi();
                    uiRestoredBarOn = photoUi.BarRoot != null &&
                                      photoUi.BarRoot.activeSelf;
                    photoUi.PressPanorama();
                    panoramaPitch = rig.Iso.DesiredPitch;
                    panoramaZoom = rig.Iso.DesiredZoom;
                    step = 7; break;
                case 7 when t >= 20.2f: // KELUAR, HUD kembali
                    photoUi.PressExit();
                    exited = !photo.IsActive && !rig.Iso.IsPhotoMode;
                    hudAfterExit = ActiveCanvasChildren(canvas);
                    pitchAfterExit = rig.Iso.DesiredPitch;
                    rig.Iso.SetDesired(Valle, 0f, 45f);
                    step = 8; break;
                case 8 when t >= 22.6f: // save + load statistik foto
                    savedOk = saveManager.SaveGame("preview tahap27");
                    var peek = SaveLoadManager.PeekSave();
                    if (peek != null) savePhotos = peek.photoPhotosTaken;
                    loadedOk = saveManager.LoadGame();
                    loadPhotos = photo.PhotosTaken;
                    rig.Iso.SetDesired(Valle, 0f, 45f);
                    step = 9; break;
            }

            rig.Label.text =
                step <= 1 ? "TAHAP 27 — HUD lengkap, tombol MODE FOTO di atas" :
                step == 2 ? "Mode foto: semua HUD hilang, bar sinematik" :
                step == 3 ? "SUDUT JALAN: kamera rendah setinggi jalan" :
                step == 4 ? "ORBIT otomatis + MIRING (tilt)" :
                step == 5 ? "AMBIL FOTO: PNG bersih tanpa UI tersimpan" :
                step == 6 ? "SEMBUNYIKAN UI: frame bersih total" :
                step == 7 ? "TAMPILKAN UI lagi + PANORAMA lebar" :
                step == 8 ? "KELUAR: HUD kembali, kamera isometrik" :
                             "Save + load: statistik foto pulih";
            rig.Stats.text =
                "Pitch " + rig.Iso.CurrentPitch.ToString("F0") +
                "  Zoom " + rig.Iso.zoom.ToString("F0") +
                "  Tilt " + rig.Iso.CurrentRoll.ToString("F0") +
                "  HUD disembunyikan " + photo.HiddenHudCount +
                "  Foto " + photo.PhotosTaken +
                (photo.LastPhotoPath.Length > 0
                    ? "  " + Path.GetFileName(photo.LastPhotoPath) : "");

            PreviewKit.TickWorld(rig, dt);
            maintenance = Object.FindFirstObjectByType<MaintenanceSystem>();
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
            if (inspector.IsOpen) inspector.Refresh();
            photo.Tick(dt);
            photoUi.Tick(dt);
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
                  entered && barVisible && hiddenCount >= 8 &&
                  hudInPhoto < hudBefore &&
                  streetPitch > 12f && streetPitch < 16f &&
                  streetZoom > 10f && streetZoom < 14f &&
                  orbitYawEnd > orbitYawStart + 15f &&
                  tiltAfter > 11f && tiltAfter < 13f &&
                  photoPath.Length > 0 && photoBytes > 20000 &&
                  uiHiddenBarOff && restoreVisible &&
                  uiRestoredBarOn &&
                  panoramaPitch > 36f && panoramaPitch < 40f &&
                  panoramaZoom > 50f &&
                  exited && hudAfterExit >= hudBefore - 1 &&
                  pitchAfterExit > 49f && pitchAfterExit < 51f &&
                  savedOk && loadedOk &&
                  savePhotos == 1 && loadPhotos == 1;
        Debug.Log("RECORD_TAHAP27_OK frames=" + frames +
                  " ok=" + ok + " step=" + step +
                  " bangunan=" + placed +
                  " tileJalan=" + roadTiles +
                  " hudSebelum=" + hudBefore +
                  " hudDiFoto=" + hudInPhoto +
                  " hudDisembunyikan=" + hiddenCount +
                  " masukFoto=" + entered +
                  " barTampil=" + barVisible +
                  " pitchJalan=" + streetPitch.ToString("F1") +
                  " zoomJalan=" + streetZoom.ToString("F1") +
                  " orbitYaw=" + orbitYawStart.ToString("F1") +
                  "->" + orbitYawEnd.ToString("F1") +
                  " tilt=" + tiltAfter.ToString("F1") +
                  " foto=" + photoPath +
                  " fotoBytes=" + photoBytes +
                  " uiDisembunyikan=" + uiHiddenBarOff +
                  " tombolTampilkan=" + restoreVisible +
                  " uiDipulihkan=" + uiRestoredBarOn +
                  " pitchPanorama=" + panoramaPitch.ToString("F1") +
                  " zoomPanorama=" + panoramaZoom.ToString("F1") +
                  " keluar=" + exited +
                  " hudSesudahKeluar=" + hudAfterExit +
                  " pitchSesudahKeluar=" + pitchAfterExit.ToString("F1") +
                  " saveFoto=" + savePhotos +
                  " loadFoto=" + loadPhotos +
                  " saveAsliDipulihkan=" + (saveBackup != null));
    }
}
