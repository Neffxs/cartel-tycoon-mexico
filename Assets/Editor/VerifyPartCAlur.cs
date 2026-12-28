using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Verifikasi Part C (alur awal + kurir antar-region) Play Mode
/// batchmode: MainMenu -> Career (CleanCash 5000, lock endgame,
/// tutorial membuka drawer) -> foto tutorial/career/pause ->
/// Back membuka Pause -> bangun Farm -> Save (seeded tidak ikut)
/// -> kode Base64 -> Load -> rute Valle->Llanos terkunci=false,
/// unlock=true dan kurir menyeberangi celah -> Hardcore 5000 ->
/// Sandbox tanpa batas. Hasil ke
/// ~/workspace/game-tycoon/partc-verify.txt, foto 1920x1080 ke
/// ~/workspace/your_files/game-tycoon-preview/alur-foto*.png.
/// Batchmode TANPA -quit (xvfb):
/// -executeMethod VerifyPartCAlur.Run
/// </summary>
[InitializeOnLoad]
public static class VerifyPartCAlur
{
    const int W = 1920, H = 1080;
    static double _phaseStart;

    static int Phase
    {
        get => SessionState.GetInt("partc_phase", 0);
        set => SessionState.SetInt("partc_phase", value);
    }
    static int Fails
    {
        get => SessionState.GetInt("partc_fails", 0);
        set => SessionState.SetInt("partc_fails", value);
    }
    static int Errors
    {
        get => SessionState.GetInt("partc_errors", 0);
        set => SessionState.SetInt("partc_errors", value);
    }
    static bool Running
    {
        get => SessionState.GetBool("partc_running", false);
        set => SessionState.SetBool("partc_running", value);
    }
    static void AddLine(string line)
    {
        string raw = SessionState.GetString("partc_lines", "");
        SessionState.SetString("partc_lines",
            raw.Length == 0 ? line : raw + "\n" + line);
        Debug.Log("PARTC " + line);
    }
    static void Check(string name, bool ok, string detail = "")
    {
        if (!ok) Fails++;
        AddLine((ok ? "PASS " : "FAIL ") + name +
                (detail.Length > 0 ? " " + detail : ""));
    }

    static VerifyPartCAlur()
    {
        EditorApplication.update += Tick;
        Application.logMessageReceived += OnLog;
    }

    public static void Run()
    {
        SessionState.SetString("partc_lines", "");
        SessionState.SetString("partc_photos", "");
        Fails = 0;
        Errors = 0;
        Running = true;
        Phase = 0;
        _phaseStart = EditorApplication.timeSinceStartup;
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        EditorApplication.EnterPlaymode();
    }

    static void OnLog(string condition, string stack, LogType type)
    {
        if (!Running) return;
        if (type == LogType.Error || type == LogType.Exception ||
            type == LogType.Assert)
        {
            Errors++;
            AddLine("ERROR: " + condition);
        }
    }

    static void Next(int phase)
    {
        Phase = phase;
        _phaseStart = EditorApplication.timeSinceStartup;
    }

    static void Tick()
    {
        if (!Running || !EditorApplication.isPlaying) return;
        double now = EditorApplication.timeSinceStartup;
        double waited = now - _phaseStart;
        string scene = SceneManager.GetActiveScene().name;
        switch (Phase)
        {
            case 0: // MainMenu -> Career
                if (scene != "MainMenu" || waited < 2.0) return;
                StartMode("Career");
                Next(1);
                break;
            case 1: // Main Career: HUD + tutorial drawer
                if (!MainReady(waited)) return;
                if (waited < 2.0) return;
                CareerChecks();
                Next(11);
                break;
            case 11: // foto tutorial sesudah staging bersih
                if (waited < 0.7) return;
                TutorialPhotoAndStageCareer();
                Next(2);
                break;
            case 2: // foto Career (lock endgame terlihat)
                if (waited < 1.0) return;
                Shoot("alur-foto1-career-awal.png");
                var hud2 = HudOverhaul.Instance;
                hud2.CloseDrawers();
                hud2.HandleBack(); // Back tanpa drawer/modal = Pause
                Next(3);
                break;
            case 3: // foto Pause via Back, lalu tutup lagi
                if (waited < 0.8) return;
                var pause = FindInCanvas("PanelPauseMenu");
                Check("back-opens-pause",
                      pause != null && pause.activeInHierarchy);
                Shoot("alur-foto3-pause-back.png");
                HudOverhaul.Instance.HandleBack();
                Check("back-closes-pause",
                      pause == null || !pause.activeInHierarchy);
                BuildSaveLoad();
                Next(4);
                break;
            case 4: // sesudah Load: rute antar-region
                if (waited < 1.0) return;
                CrossRegionChecks();
                SceneManager.LoadScene("MainMenu");
                Next(5);
                break;
            case 5:
                if (scene != "MainMenu" || waited < 2.0) return;
                StartMode("Hardcore");
                Next(6);
                break;
            case 6:
                if (!MainReady(waited)) return;
                if (waited < 1.5) return;
                ModeChecks("Hardcore", 5000, locked: true);
                SceneManager.LoadScene("MainMenu");
                Next(7);
                break;
            case 7:
                if (scene != "MainMenu" || waited < 2.0) return;
                StartMode("Sandbox");
                Next(8);
                break;
            case 8:
                if (!MainReady(waited)) return;
                if (waited < 1.5) return;
                ModeChecks("Sandbox", SaveLoadManager.SandboxCleanCash,
                           locked: false);
                Finish();
                break;
        }
    }

    static void StartMode(string mode)
    {
        var menu = Object.FindFirstObjectByType<MainMenuUI>();
        Check("menu-" + mode, menu != null);
        if (menu == null) { Finish(); return; }
        AddLine("START " + mode);
        if (mode == "Career") menu.StartCareer();
        else if (mode == "Hardcore") menu.StartHardcore();
        else menu.StartSandbox();
    }

    static bool MainReady(double waited)
    {
        if (SceneManager.GetActiveScene().name != "Main")
        {
            if (waited > 120) { Check("timeout-main", false); Finish(); }
            return false;
        }
        var hud = HudOverhaul.Instance;
        if (hud == null || !hud.IsBuilt)
        {
            if (waited > 120) { Check("timeout-hud", false); Finish(); }
            return false;
        }
        return true;
    }

    static GameObject FindInCanvas(string name)
    {
        foreach (var canvas in Object.FindObjectsByType<Canvas>(
                     FindObjectsSortMode.None))
        {
            if (!canvas.isRootCanvas) continue;
            var found = HudOverhaul.FindRecursive(canvas.transform, name);
            if (found != null) return found.gameObject;
        }
        return null;
    }

    static Button GateButton(string name)
    {
        var go = FindInCanvas(name);
        return go != null ? go.GetComponent<Button>() : null;
    }

    static bool LockLabelVisible(Button button)
    {
        if (button == null) return false;
        foreach (var t in button.GetComponentsInChildren<Text>(true))
            if (t.gameObject.name == "KunciFitur" &&
                t.gameObject.activeSelf &&
                (t.text.Contains("TERKUNCI") ||
                 t.text.Contains("LOCKED")))
                return true;
        return false;
    }

    static void CareerChecks()
    {
        // Foto/alur dalam Bahasa Indonesia seperti pemakaian Dixky.
        if (GameSettingsManager.Instance != null)
            GameSettingsManager.Instance.SetLanguage(
                GameSettingsManager.GameLanguage.Indonesian);
        var eco = EconomyAndHeatManager.Instance;
        var save = SaveLoadManager.Instance;
        Check("career-mode", save != null &&
              save.Mode == GameMode.Career, "mode=" + save?.Mode);
        Check("career-cash-5000", eco != null && eco.CleanCash == 5000,
              "clean=" + eco?.CleanCash);
        AddLine("buildings-awal=" + eco.Buildings.Count + " " +
                string.Join(",", BuildingNames(eco)));
        Check("seeded-highways", RoadNetwork.SeededTileCount > 1500,
              "seeded=" + RoadNetwork.SeededTileCount +
              " player=" + RoadNetwork.PlayerTileCount +
              " total=" + RoadNetwork.TileCount);
        Check("terror-tuning",
              Mathf.Approximately(EconomyAndHeatManager.TerrorPerHeat,
                                  0.15f) &&
              Mathf.Approximately(EconomyAndHeatManager.TerrorPerRaid,
                                  10f),
              "perHeat=" + EconomyAndHeatManager.TerrorPerHeat +
              " perRaid=" + EconomyAndHeatManager.TerrorPerRaid);
        var entry = GameBalanceConfig.Current.EntryFor("Laundromat");
        Check("launder-heat-config", entry != null &&
              Mathf.Approximately(entry.launderHeatPerCycle, 0.5f),
              "launderHeatPerCycle=" + entry?.launderHeatPerCycle +
              " source=" + GameBalanceConfig.Source);
        int laundries = 0;
        bool launderHeatOk = true;
        foreach (var b in Object.FindObjectsByType<LaunderingBuilding>(
                     FindObjectsInactive.Include,
                     FindObjectsSortMode.None))
        {
            laundries++;
            if (!Mathf.Approximately(b.heatPerCycle, 0.5f))
                launderHeatOk = false;
        }
        Check("launder-heat-applied", laundries > 0 && launderHeatOk,
              "laundromat=" + laundries);

        // Lock progresif endgame di awal Career.
        HudOverhaul.Instance.ApplyFeatureLocks();
        var kripto = GateButton("TombolPilihKRIPTO");
        var drone = GateButton("TombolPilihDRONE");
        Check("locks-visible-career",
              kripto != null && !kripto.interactable &&
              LockLabelVisible(kripto) &&
              drone != null && !drone.interactable &&
              LockLabelVisible(drone),
              "kripto=" + (kripto != null && kripto.interactable) +
              " drone=" + (drone != null && drone.interactable));

        // Tutorial membuka drawer BANGUN + sorot FARM.
        var tutorialUi = Object.FindFirstObjectByType<GuidedTutorialUI>();
        if (tutorialUi != null) { tutorialUi.ShowCard(); tutorialUi.Refresh(); }
        var hud = HudOverhaul.Instance;
        Check("tutorial-opens-drawer",
              tutorialUi != null && tutorialUi.IsCardVisible &&
              tutorialUi.IsHighlightVisible &&
              tutorialUi.HighlightedTarget == "TombolPilihFARM" &&
              hud.OpenDrawerIndex == 0,
              "card=" + tutorialUi?.IsCardVisible +
              " highlight=" + tutorialUi?.HighlightedTarget +
              " drawer=" + hud.OpenDrawerIndex);
        // Dialog cerita disembunyikan seperti menekan LATER,
        // agar drawer + sorot tutorial terlihat penuh di foto.
        var storyUi = Object.FindFirstObjectByType<StoryDialogueUI>();
        if (storyUi != null) storyUi.HideDialogue();
        var farmButton = GateButton("TombolPilihFARM");
        if (farmButton != null) hud.ScrollToTarget(farmButton.transform);
        FrameValle();
    }

    static void TutorialPhotoAndStageCareer()
    {
        var tutorialUi = Object.FindFirstObjectByType<GuidedTutorialUI>();
        if (tutorialUi != null) tutorialUi.Refresh();
        Shoot("alur-foto2-tutorial-drawer.png");

        // Siapkan foto 1: skip tutorial, drawer BANGUN digeser
        // agar kartu endgame terkunci KRIPTO + DRONE terlihat.
        if (tutorialUi != null) tutorialUi.PressSkip();
        var hud = HudOverhaul.Instance;
        hud.OpenDrawer(0);
        hud.ApplyFeatureLocks();
        var anchor = GateButton("TombolPilihAIR") ??
                     GateButton("TombolPilihKRIPTO");
        if (anchor != null) hud.ScrollToTarget(anchor.transform);
    }

    static List<string> BuildingNames(EconomyAndHeatManager eco)
    {
        var names = new List<string>();
        foreach (var b in eco.Buildings)
            if (b != null) names.Add(b.buildingName);
        return names;
    }

    static void FrameValle()
    {
        var cam = UnityEngine.Camera.main;
        var iso = cam != null
            ? cam.GetComponent<MobileIsometricCamera>() : null;
        if (iso != null)
        {
            iso.SetDesired(new Vector3(-135f, 0f, 0f), 45f, 105f);
            iso.SnapToDesired();
        }
    }

    static BuildingBase PlaceViaPlacement(string buildingName,
                                          Vector3 at)
    {
        var placement = Object.FindFirstObjectByType<BuildingPlacementSystem>();
        var cam = UnityEngine.Camera.main;
        var iso = cam != null
            ? cam.GetComponent<MobileIsometricCamera>() : null;
        GameObject prefab = null;
        foreach (var option in placement.buildingOptions)
        {
            var bb = option.GetComponent<BuildingBase>();
            if (bb != null && bb.buildingName == buildingName)
                prefab = option;
        }
        if (prefab == null || iso == null) return null;
        iso.SetDesired(at, 45f, 68f);
        iso.SnapToDesired();
        placement.StartPlacement(prefab);
        AddLine("placement " + buildingName + " pos=" +
                placement.PreviewPosition + " valid=" +
                placement.PreviewIsValid);
        if (!placement.PreviewIsValid)
        {
            placement.CancelPlacement();
            return null;
        }
        int before = EconomyAndHeatManager.Instance.Buildings.Count;
        placement.ConfirmPlacement();
        var buildings = EconomyAndHeatManager.Instance.Buildings;
        for (int i = buildings.Count - 1; i >= 0; i--)
            if (buildings[i] != null &&
                buildings[i].buildingName == buildingName &&
                Vector3.Distance(buildings[i].transform.position, at) < 4f)
                return buildings[i];
        AddLine("placement hasil tidak ketemu before=" + before +
                " after=" + buildings.Count);
        return null;
    }

    static void BuildSaveLoad()
    {
        var eco = EconomyAndHeatManager.Instance;
        int cashBefore = eco.CleanCash;
        int buildingsBefore = eco.Buildings.Count;
        var farm = PlaceViaPlacement("Farm", new Vector3(-220f, 0f, 90f));
        Check("build-farm", farm != null &&
              eco.Buildings.Count == buildingsBefore + 1,
              "buildings=" + buildingsBefore + "->" +
              eco.Buildings.Count);
        Check("build-farm-cost", eco.CleanCash == cashBefore - 500,
              "clean=" + cashBefore + "->" + eco.CleanCash);

        var save = SaveLoadManager.Instance;
        Check("save-game", save.SaveGame("partc-verify"));
        var data = JsonUtility.FromJson<SaveLoadManager.SaveData>(
            File.ReadAllText(SaveLoadManager.SavePath));
        Check("save-seeded-excluded",
              data != null && data.roads.Count ==
                  RoadNetwork.PlayerTileCount,
              "saveRoads=" + data?.roads.Count +
              " playerTiles=" + RoadNetwork.PlayerTileCount +
              " seeded=" + RoadNetwork.SeededTileCount +
              " saveBuildings=" + data?.buildings.Count);
        string code = save.ExportSaveCode();
        Check("save-code-base64", code != null &&
              code.StartsWith(SaveLoadManager.SaveCodePrefix) &&
              code.Length > 100,
              "prefix=" + SaveLoadManager.SaveCodePrefix +
              " len=" + code?.Length);

        int cashSaved = eco.CleanCash;
        int buildingsSaved = eco.Buildings.Count;
        eco.AddCleanCash(777);
        Check("load-game", save.LoadGame());
        Check("load-restores",
              eco.CleanCash == cashSaved &&
              eco.Buildings.Count == buildingsSaved &&
              RoadNetwork.SeededTileCount > 1500,
              "clean=" + eco.CleanCash + "/" + cashSaved +
              " buildings=" + eco.Buildings.Count + "/" +
              buildingsSaved + " seeded=" +
              RoadNetwork.SeededTileCount +
              " playerTiles=" + RoadNetwork.PlayerTileCount);
    }

    static void CrossRegionChecks()
    {
        var eco = EconomyAndHeatManager.Instance;
        var territory = TerritoryManager.Instance;
        int llanos = -1;
        for (int i = 0; i < territory.regions.Length; i++)
            if (territory.regions[i].regionName == "Llanos del Centro")
                llanos = i;
        Check("llanos-found", llanos >= 0 &&
              !territory.IsRegionUnlocked(llanos),
              "index=" + llanos);
        if (llanos < 0) return;

        // Dana tes unlock (di luar alur foto/cash awal).
        eco.AddCleanCash(30000);
        Check("unlock-llanos-1", territory.TryUnlock(llanos),
              "clean=" + eco.CleanCash);
        var warehouse = PlaceViaPlacement(
            "Warehouse", new Vector3(150f, 0f, 30f));
        Check("build-warehouse-llanos", warehouse != null,
              "pos=" + warehouse?.transform.position);
        if (warehouse == null) return;

        var fleet = Object.FindFirstObjectByType<CourierFleet>();
        fleet.EnsureSpawned();
        Check("courier-exists", fleet.Couriers.Count > 0,
              "couriers=" + fleet.Couriers.Count);
        if (fleet.Couriers.Count == 0) return;
        var courier = fleet.Couriers[0];

        // Kunci lagi Llanos: rute dari Valle wajib ditolak gate.
        var states = new bool[territory.regions.Length];
        for (int i = 0; i < states.Length; i++)
            states[i] = territory.regions[i].unlocked;
        states[llanos] = false;
        territory.RestoreUnlocked(states);
        ResetCourier(courier, new Vector3(-108f, 0f, -40f));
        bool lockedRoute = courier.ForceCargoRouteForPreview(
            warehouse, eco.Buildings, GoodsKind.ProcessedGoods, 1, 90,
            CoverKind.None);
        Check("route-locked-false", !lockedRoute &&
              courier.CurrentState == CourierVehicle.State.Idle,
              "route=" + lockedRoute + " state=" +
              courier.CurrentState);

        // Unlock lagi: rute true dan kurir menyeberangi celah
        // antar-zona (x -30..30) sampai tujuan Llanos.
        eco.AddCleanCash(30000);
        Check("unlock-llanos-2", territory.TryUnlock(llanos),
              "clean=" + eco.CleanCash);
        ResetCourier(courier, new Vector3(-108f, 0f, -40f));
        // Sel seeded di rute untuk cek tidak aus.
        var seededCell = RoadNetwork.CellOf(new Vector3(0f, 0f, 0f));
        float seededConditionBefore =
            RoadNetwork.ConditionOf(seededCell);
        bool route = courier.ForceCargoRouteForPreview(
            warehouse, eco.Buildings, GoodsKind.ProcessedGoods, 1, 90,
            CoverKind.None);
        Check("route-unlocked-true", route,
              "state=" + courier.CurrentState);
        float maxX = courier.transform.position.x;
        int ticks = 0;
        for (; ticks < 600; ticks++)
        {
            courier.Tick(0.2f, eco.Buildings);
            maxX = Mathf.Max(maxX, courier.transform.position.x);
            if (courier.CurrentState == CourierVehicle.State.Idle &&
                ticks > 10)
                break;
        }
        Vector3 end = courier.transform.position;
        Check("courier-traverses-gap", maxX > 60f,
              "maxX=" + maxX.ToString("F1") + " ticks=" + ticks);
        Check("courier-arrives-llanos",
              Vector3.Distance(end, warehouse.transform.position) < 30f,
              "end=" + end + " dest=" +
              warehouse.transform.position + " state=" +
              courier.CurrentState + " cargo=" +
              courier.CargoAmount);
        Check("seeded-not-worn",
              RoadNetwork.IsSeeded(seededCell) &&
              Mathf.Approximately(RoadNetwork.ConditionOf(seededCell),
                                  seededConditionBefore),
              "cell=" + seededCell + " condition=" +
              RoadNetwork.ConditionOf(seededCell));
        var roadRoot = GameObject.Find("JalanPemain");
        int visualTiles = roadRoot != null
            ? roadRoot.transform.childCount : 0;
        Check("seeded-no-visual-tiles",
              visualTiles == RoadNetwork.PlayerTileCount,
              "visual=" + visualTiles + " playerTiles=" +
              RoadNetwork.PlayerTileCount);

        // Save sesudah unlock: seeded tetap tidak ikut.
        var save = SaveLoadManager.Instance;
        save.SaveGame("partc-verify-cross");
        var data = JsonUtility.FromJson<SaveLoadManager.SaveData>(
            File.ReadAllText(SaveLoadManager.SavePath));
        Check("save-seeded-excluded-cross",
              data != null && data.roads.Count ==
                  RoadNetwork.PlayerTileCount,
              "saveRoads=" + data?.roads.Count +
              " seeded=" + RoadNetwork.SeededTileCount);
    }

    static void ResetCourier(CourierVehicle courier, Vector3 at)
    {
        courier.ResetJob(keepCargo: false);
        var agent = courier.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null && agent.isOnNavMesh) agent.Warp(at);
        else courier.transform.position = at;
        courier.transform.rotation = Quaternion.identity;
    }

    static void ModeChecks(string mode, int expectedCash, bool locked)
    {
        var eco = EconomyAndHeatManager.Instance;
        var save = SaveLoadManager.Instance;
        Check(mode + "-cash", eco != null &&
              eco.CleanCash == expectedCash,
              "clean=" + eco?.CleanCash + " mode=" + save?.Mode);
        HudOverhaul.Instance.ApplyFeatureLocks();
        var kripto = GateButton("TombolPilihKRIPTO");
        Check(mode + "-locks", kripto != null &&
              kripto.interactable == !locked &&
              LockLabelVisible(kripto) == locked,
              "kriptoInteractable=" + kripto?.interactable);
        Check(mode + "-seeded", RoadNetwork.SeededTileCount > 1500 &&
              RoadNetwork.PlayerTileCount == 0,
              "seeded=" + RoadNetwork.SeededTileCount +
              " player=" + RoadNetwork.PlayerTileCount);
    }

    static void Shoot(string fileName)
    {
        // Render RT 1920x1080: canvas overlay dialihkan ke
        // ScreenSpaceCamera khusus foto, lalu dipulihkan.
        // Sorot tutorial dihitung ulang sesudah alih mode agar
        // bingkai sejajar tombol target di geometri RT.
        var cam = UnityEngine.Camera.main;
        if (cam == null)
        {
            Check("photo-" + fileName, false, "noCam");
            return;
        }
        string dir = System.Environment.GetFolderPath(
                         System.Environment.SpecialFolder.UserProfile) +
                     "/workspace/your_files/game-tycoon-preview";
        Directory.CreateDirectory(dir);
        string path = Path.Combine(dir, fileName);
        string pending = SessionState.GetString("partc_photos", "");
        SessionState.SetString("partc_photos",
            pending.Length == 0 ? path : pending + "\n" + path);
        var rt = new RenderTexture(W, H, 24, RenderTextureFormat.ARGB32);
        var canvases = new List<(Canvas canvas, RenderMode mode,
                                 UnityEngine.Camera worldCam)>();
        foreach (var canvas in Object.FindObjectsByType<Canvas>(
                     FindObjectsSortMode.None))
        {
            if (!canvas.isRootCanvas) continue;
            canvases.Add((canvas, canvas.renderMode, canvas.worldCamera));
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
        }
        float prevAspect = cam.aspect;
        cam.targetTexture = rt;
        cam.aspect = (float)W / H;
        Canvas.ForceUpdateCanvases();
        var tutorialUi = Object.FindFirstObjectByType<GuidedTutorialUI>();
        if (tutorialUi != null) tutorialUi.Refresh();
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = null;
        cam.targetTexture = null;
        cam.aspect = prevAspect;
        foreach (var entry in canvases)
        {
            entry.canvas.renderMode = entry.mode;
            entry.canvas.worldCamera = entry.worldCam;
        }
        Object.DestroyImmediate(rt);
        if (tutorialUi != null) tutorialUi.Refresh();
        AddLine("photo-saved " + fileName);
    }

    static void VerifyPhotos()
    {
        string pending = SessionState.GetString("partc_photos", "");
        if (pending.Length == 0)
        {
            Check("photos", false, "tidak ada foto");
            return;
        }
        foreach (string path in pending.Split('\n'))
        {
            bool ok = File.Exists(path);
            int w = 0, h = 0;
            long bytes = 0;
            if (ok)
            {
                byte[] head = File.ReadAllBytes(path);
                bytes = head.Length;
                if (head.Length > 24)
                {
                    w = (head[16] << 24) | (head[17] << 16) |
                        (head[18] << 8) | head[19];
                    h = (head[20] << 24) | (head[21] << 16) |
                        (head[22] << 8) | head[23];
                }
            }
            Check("photo-" + Path.GetFileName(path),
                  ok && w == W && h == H && bytes > 10000,
                  path + " " + w + "x" + h + " bytes=" + bytes);
        }
    }

    static void Finish()
    {
        if (!Running) return;
        Running = false;
        VerifyPhotos();
        AddLine("TOTAL_FAILS=" + Fails + " TOTAL_ERRORS=" + Errors);
        string path = System.Environment.GetFolderPath(
                          System.Environment.SpecialFolder.UserProfile) +
                      "/workspace/game-tycoon/partc-verify.txt";
        File.WriteAllText(path,
            SessionState.GetString("partc_lines", ""));
        Debug.Log("VERIFY_PARTC_DONE fails=" + Fails +
                  " errors=" + Errors);
        int exit = Fails == 0 && Errors == 0 ? 0 : 1;
        EditorApplication.ExitPlaymode();
        EditorApplication.Exit(exit);
    }
}
