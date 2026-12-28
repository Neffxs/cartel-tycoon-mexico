using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Satu rekaman preview TAHAP 14, 1280x720 30fps, 42 detik:
/// Main Menu (kamera menyapu compound gurun, 3 mode + slider volume)
/// -> klik CAREER -> bangun 5 bangunan + jalan + unlock Llanos +
/// riset + 2 letnan + upgrade Farm Lv2 + truk ke-3 + 2 penjaga Lab
/// -> panel SIMPAN/MUAT, auto-save 30 dtk dipercepat + simpan manual
/// -> keadaan SENGAJA dirusak (uang/heat berubah, wilayah terkunci
/// lagi, riset/letnan/jalan hilang, Warehouse dibongkar, truk sisa 1)
/// -> MUAT SAVE: semuanya pulih persis dari JSON.
/// Sesudah rekaman: uji log Hardcore permadeath + Sandbox CleanCash
/// tanpa batas. Save lama pengguna (bila ada) dibackup & dipulihkan;
/// save demo dihapus di akhir. Modal demo CleanCash ditambah khusus
/// rekaman (saldo awal Career tetap $5.000).
/// Batchmode: -executeMethod RecordTahap14Preview.Run
/// </summary>
public static class RecordTahap14Preview
{
    const float MenuDuration = 9f;
    const float Duration = 42f;
    static readonly Vector3[] Layout =
    {
        new Vector3(-118f, 0f, 14f), new Vector3(-102f, 0f, 16f),
        new Vector3(-84f, 0f, 15f),  new Vector3(-116f, 0f, -10f),
        new Vector3(-92f, 0f, -12f),
    };

    public static void Run()
    {
        // Backup save asli agar demo tidak menimpanya permanen.
        string savePath = SaveLoadManager.SavePath;
        string backup = File.Exists(savePath)
            ? File.ReadAllText(savePath) : null;

        string frameDir = System.Environment.GetFolderPath(
            System.Environment.SpecialFolder.UserProfile) +
            "/workspace/game-tycoon/frames/tahap14";
        Directory.CreateDirectory(frameDir);
        foreach (string f in Directory.GetFiles(frameDir)) File.Delete(f);

        int frame = 0;
        RecordMenu(frameDir, ref frame);
        RecordGame(frameDir, ref frame);

        // Pulihkan save asli / hapus save demo.
        if (backup != null) File.WriteAllText(savePath, backup);
        else if (File.Exists(savePath)) File.Delete(savePath);
        Debug.Log("RECORD_TAHAP14_DONE frames=" + frame +
                  " saveAsliDipulihkan=" + (backup != null));
    }

    // ---------------------------------------------------------- menu
    static void RecordMenu(string frameDir, ref int frame)
    {
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        var menu = Object.FindFirstObjectByType<MainMenuUI>();
        var canvas = Object.FindFirstObjectByType<Canvas>();
        menu.Init(canvas);
        var audio = Object.FindFirstObjectByType<GameAudioManager>();
        if (audio != null) audio.Init();
        var cam = menu.viewCamera;
        // Canvas overlay tidak masuk RenderTexture perekam: pakai
        // ScreenSpaceCamera khusus sesi rekaman (scene tersimpan tetap
        // overlay untuk game/APK).
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 10f;
        var rt = new RenderTexture(PreviewKit.Width, PreviewKit.Height,
                                   24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.aspect = (float)PreviewKit.Width / PreviewKit.Height;

        var label = MakeLabel(canvas.transform, 64f, 30);
        var stats = MakeLabel(canvas.transform, 24f, 24);
        bool clickedCareer = false;
        int frames = Mathf.RoundToInt(MenuDuration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++, frame++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;
            menu.Tick(dt);
            if (!clickedCareer && t >= 7.6f)
            { ClickButton("TombolCareer"); clickedCareer = true; }
            label.text = t < 4f
                ? "TAHAP 14 — Main Menu: kamera menyapu compound gurun"
                : t < 7.6f
                ? "3 mode: Career, Hardcore (permadeath), Sandbox + slider volume"
                : "Klik CAREER / CAMPAIGN -> masuk Valle Inicial";
            stats.text = "Musik " +
                Mathf.RoundToInt(GameAudioManager.MusicVolume * 100f) +
                "%  SFX " +
                Mathf.RoundToInt(GameAudioManager.SfxVolume * 100f) +
                "%  (gitar Meksiko + angin gurun prosedural)";
            Capture(cam, rt, frameDir, frame);
        }
        cam.targetTexture = null;
        Object.DestroyImmediate(rt);
    }

    // ---------------------------------------------------------- game
    static void RecordGame(string frameDir, ref int frame)
    {
        RoadNetwork.Clear();
        var rig = PreviewKit.Open("tahap14-main-temp");
        rig.FrameDir = frameDir; // frame lanjut nomor menu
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
        audio.Init();
        var saveManager = Object.FindFirstObjectByType<SaveLoadManager>();
        saveManager.Init();
        var saveUi = Object.FindFirstObjectByType<SaveLoadUI>();
        saveUi.Init(canvas);
        // Pilihan menu tadi: Career game baru (save awal ditulis).
        saveManager.BeginSession();
        var culling = Object.FindFirstObjectByType<PropCullingManager>();

        // Modal demo perekaman (diungkap di ringkasan).
        rig.Economy.AddCleanCash(30000);
        rig.Economy.AddDirtyCash(4000);

        float[] kt = { 0f, 33f };
        Vector3[] targets =
        {
            new Vector3(-100f, 0f, 2f), new Vector3(-100f, 0f, 2f),
        };
        float[] yaws = { 45f, 45f };
        float[] zooms = { 54f, 56f };
        rig.Iso.smoothing = 5f;
        rig.Iso.SetDesired(targets[0], yaws[0], zooms[0]);
        rig.Iso.SnapToDesired();

        int llanos = -1;
        for (int i = 0; i < territory.regions.Length; i++)
            if (territory.regions[i].regionName == "Llanos del Centro")
                llanos = i;

        int placed = 0;
        float nextPlace = 0.8f;
        int step = 0;
        ProductionBuilding farm = null, lab = null;
        WarehouseBuilding warehouse = null;
        // Bukti round-trip.
        int savedClean = 0, savedDirty = 0, savedBuildings = 0,
            savedRoads = 0, savedTrucks = 0, savedResearch = 0,
            savedLieutenants = 0, savedGuards = 0, savedFarmLevel = 0;
        float savedHeat = 0f;
        bool savedLlanos = false, loadedOk = false;
        int loadedClean = -1, loadedDirty = -1;
        float loadedHeat = -1f;
        int autoSavesBefore = 0;

        float gameDuration = Duration - MenuDuration;
        int frames = Mathf.RoundToInt(gameDuration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++, frame++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;
            PreviewKit.CameraAt(rig, t, kt, targets, yaws, zooms, dt);
            if (culling != null && i % 15 == 0) culling.Refresh();

            if (placed < Layout.Length && t >= nextPlace)
            {
                rig.Placement.StartPlacement(
                    rig.Placement.buildingOptions[placed]);
                rig.Placement.MovePreviewTo(Layout[placed]);
                rig.Placement.ConfirmPlacement();
                placed++;
                nextPlace = t + 0.9f;
                if (placed == Layout.Length)
                {
                    foreach (var b in rig.Economy.Buildings)
                    {
                        if (b is ProductionBuilding p &&
                            p.inputKind == GoodsKind.None) farm = p;
                        if (b is ProductionBuilding p2 &&
                            p2.inputKind != GoodsKind.None) lab = p2;
                        if (b is WarehouseBuilding w) warehouse = w;
                    }
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, true);
                    roads.DragTo(new Vector3(-114f, 0f, 0f));
                    roads.DragTo(new Vector3(-88f, 0f, 0f));
                    roads.SetRoadMode(RoadNetwork.RoadKind.Asphalt, false);
                }
            }

            if (step == 0 && t >= 6f)
            {
                // Kerajaan jadi: wilayah, riset, letnan, upgrade, truk,
                // penjaga, heat.
                if (llanos >= 0) territory.TryUnlock(llanos);
                research.TryBuy(0); // Hydroponic
                research.TryBuy(4); // Turbo Diesel
                lieutenants.TryHire(3); // Rosa (Agronomist)
                lieutenants.TryHire(1); // Lucia (Chemist)
                if (farm != null) lieutenants.TryAssign(3, farm);
                if (lab != null) lieutenants.TryAssign(1, lab);
                if (farm != null) farm.TryUpgrade(); // Lv2
                fleet.BuyTruck();                    // truk ke-3
                if (lab != null) { rival.HireGuard(lab); rival.HireGuard(lab); }
                rig.Economy.AddHeat(42f);
                step = 1;
            }
            else if (step == 1 && t >= 10f)
            { ClickButton("TombolSimpanMuat"); step = 2; } // panel save
            else if (step == 2 && t >= 13f)
            {
                autoSavesBefore = saveManager.SaveCount;
                saveManager.Tick(31f); // auto-save 30 dtk dipercepat
                step = 3;
            }
            else if (step == 3 && t >= 15f)
            {
                ClickButton("TombolSimpan"); // simpan manual JSON
                savedClean = rig.Economy.CleanCash;
                savedDirty = rig.Economy.DirtyCash;
                savedHeat = rig.Economy.GlobalHeat;
                savedBuildings = CountPlayerBuildings(rig, territory);
                savedRoads = RoadNetwork.TileCount;
                savedTrucks = fleet.OwnedTrucks;
                savedResearch = research.UnlockedCount;
                savedLieutenants = lieutenants.HiredCount;
                savedGuards = rival.TotalGuards;
                savedFarmLevel = farm != null ? farm.Level : 0;
                savedLlanos = llanos >= 0 &&
                              territory.IsRegionUnlocked(llanos);
                step = 4;
            }
            else if (step == 4 && t >= 17f)
            { ClickButton("TombolTutupSimpan"); step = 5; }
            else if (step == 5 && t >= 19f)
            {
                // Rusak keadaan SENGAJA: bukti load benar-benar memulihkan.
                rig.Economy.RestoreState(999, 111, 3f);
                var locked = new bool[territory.regions.Length];
                territory.RestoreUnlocked(locked);
                research.RestoreUnlocked(new List<int>());
                lieutenants.RestoreState(new List<int>(),
                    new Dictionary<int, BuildingBase>(), -1, 0, 0);
                rival.ClearGuardsAndIntegrity();
                roads.ClearAllRoads();
                if (warehouse != null)
                {
                    rig.Economy.UnregisterBuilding(warehouse);
                    Object.DestroyImmediate(warehouse.gameObject);
                    warehouse = null;
                }
                fleet.RestoreTrucks(new List<Vector3>
                    { new Vector3(-100f, 0f, -24f) });
                step = 6;
            }
            else if (step == 6 && t >= 23f)
            { ClickButton("TombolSimpanMuat"); step = 7; }
            else if (step == 7 && t >= 25.5f)
            {
                ClickButton("TombolMuat"); // MUAT SAVE -> pulih semua
                loadedOk = true;
                // Nilai persis sesudah load (sebelum ekonomi jalan lagi).
                loadedClean = rig.Economy.CleanCash;
                loadedDirty = rig.Economy.DirtyCash;
                loadedHeat = rig.Economy.GlobalHeat;
                // Referensi bangunan lama sudah diganti hasil load.
                farm = null; lab = null; warehouse = null;
                foreach (var b in rig.Economy.Buildings)
                {
                    if (b is ProductionBuilding p &&
                        p.inputKind == GoodsKind.None) farm = p;
                    if (b is ProductionBuilding p2 &&
                        p2.inputKind != GoodsKind.None) lab = p2;
                    if (b is WarehouseBuilding w) warehouse = w;
                }
                step = 8;
            }

            rig.Label.text =
                t < 6f ? "Career: bangun 5 bangunan + jalan aspal" :
                t < 10f ? "Unlock Llanos, riset, 2 letnan, Farm Lv2, truk ke-3, penjaga" :
                t < 13f ? "Panel SIMPAN/MUAT: mode, auto-save, slider volume" :
                t < 15f ? "Auto-save 30 detik (dipercepat utk preview) tersimpan" :
                t < 17f ? "SIMPAN manual: JSON ke persistentDataPath" :
                t < 19f ? "Kerajaan tersimpan utuh" :
                t < 23f ? "Keadaan DIRUSAK sengaja: uang/heat/wilayah/riset/jalan hilang" :
                t < 25.5f ? "Buka panel lagi untuk memuat save" :
                t < 29f ? "MUAT SAVE: semuanya pulih persis dari JSON!" :
                          "Round-trip terbukti: bangunan, jalan, truk, letnan kembali";
            rig.Stats.text =
                "Clean $" + rig.Economy.CleanCash.ToString("N0") +
                "  Dirty $" + rig.Economy.DirtyCash.ToString("N0") +
                "  Heat " + Mathf.RoundToInt(rig.Economy.GlobalHeat) +
                "  Bangunan " + CountPlayerBuildings(rig, territory) +
                "  Jalan " + RoadNetwork.TileCount +
                "  Truk " + fleet.OwnedTrucks +
                "  Riset " + research.UnlockedCount +
                "  Letnan " + lieutenants.HiredCount +
                "  Penjaga " + rival.TotalGuards;
            rig.Label.enabled = !saveUi.IsOpen;
            rig.Stats.enabled = !saveUi.IsOpen;

            PreviewKit.TickWorld(rig, dt);
            rival.Tick(dt);
            lieutenants.Tick(dt);
            if (t >= 5f) fleet.Tick(dt);
            saveUi.Tick(dt);
            audio.Tick(dt);
            PreviewKit.Capture(rig, frame);
        }
        PreviewKit.Close(rig);

        bool roundTrip =
            loadedOk &&
            loadedClean == savedClean &&
            loadedDirty == savedDirty &&
            Mathf.Abs(loadedHeat - savedHeat) < 0.6f &&
            CountPlayerBuildings(rig, territory) == savedBuildings &&
            RoadNetwork.TileCount == savedRoads &&
            fleet.OwnedTrucks == savedTrucks &&
            research.UnlockedCount == savedResearch &&
            lieutenants.HiredCount == savedLieutenants &&
            rival.TotalGuards == savedGuards &&
            farm != null && farm.Level == savedFarmLevel &&
            warehouse != null &&
            (llanos < 0 || territory.IsRegionUnlocked(llanos) == savedLlanos) &&
            lieutenants.AssignedBuilding(3) == farm &&
            lieutenants.AssignedBuilding(1) == lab;
        Debug.Log("RECORD_TAHAP14_OK frames=" + frame +
                  " mode=" + saveManager.Mode +
                  " saves=" + saveManager.SaveCount +
                  " autoSaveTerbukti=" +
                  (saveManager.SaveCount > autoSavesBefore) +
                  " loads=" + saveManager.LoadCount +
                  " roundTrip=" + roundTrip +
                  " clean=" + savedClean + "->" + loadedClean +
                  " dirty=" + savedDirty + "->" + loadedDirty +
                  " heat=" + savedHeat.ToString("F0") + "->" +
                  loadedHeat.ToString("F0") +
                  " buildings=" + savedBuildings + "->" +
                  CountPlayerBuildings(rig, territory) +
                  " roads=" + savedRoads + "->" + RoadNetwork.TileCount +
                  " trucks=" + savedTrucks + "->" + fleet.OwnedTrucks +
                  " research=" + savedResearch + "->" +
                  research.UnlockedCount +
                  " lieutenants=" + savedLieutenants + "->" +
                  lieutenants.HiredCount +
                  " guards=" + savedGuards + "->" + rival.TotalGuards +
                  " farmLevel=" + savedFarmLevel + "->" +
                  (farm != null ? farm.Level : 0) +
                  " llanos=" + savedLlanos + "->" +
                  (llanos >= 0 && territory.IsRegionUnlocked(llanos)) +
                  " jsonBytes=" + (File.Exists(SaveLoadManager.SavePath)
                      ? new FileInfo(SaveLoadManager.SavePath).Length : 0));

        TestHardcoreAndSandbox(saveManager, lieutenants);
    }

    /// <summary>
    /// Uji log sesudah rekaman: Sandbox CleanCash tanpa batas, lalu
    /// Hardcore permadeath (suksesi tanpa letnan -> game over, save
    /// dihapus). JSON demo diubah mode-nya lalu dimuat ulang.
    /// </summary>
    static void TestHardcoreAndSandbox(SaveLoadManager saveManager,
                                       LieutenantSystem lieutenants)
    {
        string path = SaveLoadManager.SavePath;
        if (!File.Exists(path)) return;
        string json = File.ReadAllText(path);

        File.WriteAllText(path, json.Replace("\"mode\": 0", "\"mode\": 2"));
        bool sandboxLoaded = saveManager.LoadGame();
        var eco = EconomyAndHeatManager.Instance;
        Debug.Log("TAHAP14_SANDBOX_TEST loaded=" + sandboxLoaded +
                  " mode=" + saveManager.Mode +
                  " clean=" + (eco != null ? eco.CleanCash : -1));

        File.WriteAllText(path, json.Replace("\"mode\": 0", "\"mode\": 1"));
        bool hardcoreLoaded = saveManager.LoadGame();
        lieutenants.RestoreState(new List<int>(),
            new Dictionary<int, BuildingBase>(), -1, 0, 0);
        lieutenants.BeginSuccession("Uji perekam Tahap 14");
        Debug.Log("TAHAP14_HARDCORE_TEST loaded=" + hardcoreLoaded +
                  " mode=" + saveManager.Mode +
                  " gameOver=" + saveManager.IsHardcoreGameOver +
                  " saveTerhapus=" + !File.Exists(path));
    }

    static int CountPlayerBuildings(PreviewKit.Rig rig,
                                    TerritoryManager territory)
    {
        int n = 0;
        foreach (var b in rig.Economy.Buildings)
        {
            if (b == null || !b.IsPlaced || !b.enabled) continue;
            bool reveal = false;
            if (territory != null && territory.regions != null)
                foreach (var r in territory.regions)
                    if (r.revealRoot != null &&
                        b.transform.IsChildOf(r.revealRoot.transform))
                        reveal = true;
            if (!reveal) n++;
        }
        return n;
    }

    static Text MakeLabel(Transform canvas, float y, int fontSize)
    {
        var go = new GameObject("LabelPreviewMenu", typeof(RectTransform),
                                typeof(Text));
        go.transform.SetParent(canvas, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = new Vector2(24f, y);
        rect.sizeDelta = new Vector2(1400f, 48f);
        var text = go.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.fontStyle = FontStyle.Bold;
        text.color = Color.white;
        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    static void Capture(Camera cam, RenderTexture rt, string dir, int frame)
    {
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(PreviewKit.Width, PreviewKit.Height,
                                TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, PreviewKit.Width, PreviewKit.Height),
                       0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(dir, $"frame_{frame:D4}.png"),
                           tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = null;
    }

    static void ClickButton(string name)
    {
        var go = GameObject.Find(name);
        if (go != null) go.GetComponent<Button>().onClick.Invoke();
        else Debug.LogWarning("TAHAP14 tombol tidak ketemu: " + name);
    }
}
