using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Poles cepat UI: 3 foto 1920x1080 (Main Menu cerah, HUD
/// drawer BANGUN ringkas, gameplay tanpa grid/debug) +
/// verifikasi kartu/drawer, kartu duplikat, grid pad,
/// teks debug minimap, sprite badge. Tanpa APK, scene
/// tidak disimpan. Batchmode: -executeMethod FotoPolesUI.Run
/// </summary>
public static class FotoPolesUI
{
    const int W = 1920, H = 1080;
    static string _outDir;
    static int _redErrors;
    static readonly List<string> _errorLines = new List<string>();

    public static void Run()
    {
        Application.logMessageReceived += OnLog;
        _outDir = System.Environment.GetFolderPath(
                      System.Environment.SpecialFolder.UserProfile)
                  + "/workspace/your_files/game-tycoon-preview";
        Directory.CreateDirectory(_outDir);
        int prevLang = PlayerPrefs.GetInt("set_language", 0);

        // ---------- FOTO 1: Main Menu cerah ----------
        EditorSceneManager.OpenScene("Assets/Scenes/MainMenu.unity");
        var settings = Object.FindFirstObjectByType<GameSettingsManager>();
        if (settings == null)
            settings = new GameObject("SettingsFoto")
                .AddComponent<GameSettingsManager>();
        settings.Init();
        var loc = new GameObject("LocalizationFoto")
            .AddComponent<LocalizationManager>();
        var menu = Object.FindFirstObjectByType<MainMenuUI>();
        var menuCanvas = Object.FindFirstObjectByType<Canvas>();
        if (menu != null) menu.Init(menuCanvas);
        var hall = Object.FindFirstObjectByType<HallOfFameUI>();
        if (hall != null) hall.Init(menuCanvas);
        var brand = Object.FindFirstObjectByType<CartelBrandingUI>();
        if (brand != null) brand.Init(menuCanvas);
        var settingsUi = Object.FindFirstObjectByType<SettingsUI>();
        if (settingsUi != null) settingsUi.Init(menuCanvas);
        var scenarioUi =
            Object.FindFirstObjectByType<CustomScenarioUI>();
        if (scenarioUi != null) scenarioUi.Init(menuCanvas);
        settings.SetLanguage(GameSettingsManager.GameLanguage.English);
        if (menu != null)
        {
            menu.RefreshLanguage();
            menu.RefreshContinue();
            menu.Tick(0f);
        }
        loc.ForceRefresh();
        Debug.Log("POLES_MENU ambient=" + RenderSettings.ambientLight +
                  " fog=" + RenderSettings.fogStartDistance + "/" +
                  RenderSettings.fogEndDistance +
                  " badgeBorder=" + UiTheme.RoundedRect.border);
        Shoot(menuCanvas, "poles-foto1-mainmenu-cerah.png");

        // ---------- Gameplay ----------
        var rig = PreviewKit.Open("poles");
        var canvas = Object.FindFirstObjectByType<Canvas>();
        settings = Object.FindFirstObjectByType<GameSettingsManager>();
        if (settings == null)
            settings = new GameObject("SettingsFoto")
                .AddComponent<GameSettingsManager>();
        settings.Init();
        loc = new GameObject("LocalizationFoto")
            .AddComponent<LocalizationManager>();
        // Runtime: MinimapUI Awake membangun panel baru dulu,
        // HudOverhaul menyusul 2 frame kemudian.
        var minimap = Object.FindFirstObjectByType<MinimapUI>();
        if (minimap != null) minimap.Init(canvas);
        var hud = new GameObject("HudOverhaulFoto")
            .AddComponent<HudOverhaul>();
        hud.BuildNow(canvas);
        settings.SetLanguage(
            GameSettingsManager.GameLanguage.Indonesian);
        hud.RefreshTopBar();
        loc.ForceRefresh();
        HideOverlays(canvas);

        Verify(hud, canvas, rig);

        // ---------- FOTO 2: drawer BANGUN ringkas ----------
        HideOverlays(canvas);
        hud.OpenDrawer(0);
        hud.RefreshTopBar();
        loc.ForceRefresh();
        Shoot(canvas, "poles-foto2-drawer-ringkas.png", rig);

        // ---------- FOTO 3: gameplay tanpa grid/debug ----------
        hud.CloseDrawers();
        hud.RefreshTopBar();
        loc.ForceRefresh();
        Shoot(canvas, "poles-foto3-tanpa-grid.png", rig);
        PreviewKit.Close(rig);

        PlayerPrefs.SetInt("set_language", prevLang);
        PlayerPrefs.Save();
        Application.logMessageReceived -= OnLog;
        Debug.Log("POLES_VERIFY_DONE redErrors=" + _redErrors);
        foreach (var line in _errorLines)
            Debug.Log("POLES_RED " + line);
    }

    static void Verify(HudOverhaul hud, Canvas canvas,
                       PreviewKit.Rig rig)
    {
        hud.OpenDrawer(0);
        var panel = HudOverhaul.FindRecursive(
            canvas.transform, "PanelDrawer");
        var farm = HudOverhaul.FindRecursive(
            canvas.transform, "TombolPilihFARM");
        var bangun = HudOverhaul.FindRecursive(
            canvas.transform, "TombolBangun");
        Debug.Log("POLES_DRAWER panel=" + Size(panel) +
                  " kartuFarm=" + Size(farm) +
                  " (harap tinggi panel 104, kartu 84)" +
                  " tombolBangunAktif=" +
                  (bangun != null && bangun.gameObject.activeInHierarchy) +
                  " (harap False)");
        var badge = farm != null ? farm.Find("PillKategori") : null;
        var badgeImg = badge != null
            ? badge.GetComponent<Image>() : null;
        Debug.Log("POLES_BADGE sprite=" +
                  (badgeImg != null && badgeImg.sprite != null
                      ? badgeImg.sprite.border.ToString() : "null") +
                  " ukuran=" + Size(badge) +
                  " (border 10, bukan 62 oval)");
        hud.CloseDrawers();

        var placement = rig.Placement;
        if (placement != null)
        {
            Debug.Log("POLES_GRID normal pad=" +
                      placement.GridPadCount + " aktif=" +
                      placement.GridPadsActive + " (harap aktif 0)");
            placement.StartPlacement();
            Debug.Log("POLES_GRID placement aktif=" +
                      placement.GridPadsActive +
                      " (harap = pad)");
            placement.CancelPlacement();
            Debug.Log("POLES_GRID setelahBatal aktif=" +
                      placement.GridPadsActive + " (harap 0)");
        }

        var debug = HudOverhaul.FindRecursive(
            canvas.transform, "StatistikCulling");
        bool debugVisible = debug != null &&
                            debug.gameObject.activeInHierarchy;
        Debug.Log("POLES_MINIMAP debugCullingTampil=" +
                  debugVisible + " (harap False)");
    }

    static void HideOverlays(Canvas canvas)
    {
        foreach (string name in new[]
                 { "KartuTutorial", "DialogCerita",
                   "LayarSuksesiCapo", "SorotTutorial",
                   "PanahTutorial" })
        {
            var t = HudOverhaul.FindRecursive(canvas.transform, name);
            if (t != null) t.gameObject.SetActive(false);
        }
    }

    static string Size(Transform t) => t == null ? "null"
        : ((RectTransform)t).sizeDelta.ToString();

    static void OnLog(string condition, string stackTrace,
                      LogType type)
    {
        if (type == LogType.Error || type == LogType.Exception ||
            type == LogType.Assert)
        {
            _redErrors++;
            if (_errorLines.Count < 20)
                _errorLines.Add(condition);
        }
    }

    static void Shoot(Canvas canvas, string fileName,
                      PreviewKit.Rig rig = null)
    {
        var cam = rig != null ? rig.Cam
                              : Object.FindFirstObjectByType<Camera>();
        if (cam == null)
        {
            Debug.Log("POLES_FOTO_GAGAL noCam");
            return;
        }
        var rt = new RenderTexture(W, H, 24,
                                   RenderTextureFormat.ARGB32);
        var prevMode = canvas != null ? canvas.renderMode
                                      : RenderMode.ScreenSpaceOverlay;
        var prevCam = canvas != null ? canvas.worldCamera : null;
        if (canvas != null)
        {
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 1f;
        }
        cam.targetTexture = rt;
        cam.aspect = (float)W / H;
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, W, H), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(_outDir, fileName),
                           tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = null;
        cam.targetTexture = rig != null ? rig.Rt : null;
        if (canvas != null)
        {
            canvas.renderMode = prevMode;
            canvas.worldCamera = prevCam;
        }
        Object.DestroyImmediate(rt);
        Debug.Log("POLES_FOTO " + fileName);
    }
}
