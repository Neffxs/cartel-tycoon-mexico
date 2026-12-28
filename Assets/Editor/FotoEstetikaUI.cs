using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Rombak estetika UI: 3 foto final 1920x1080 (Main Menu EN,
/// HUD + drawer BANGUN, modal dossier Capo) + verifikasi bug
/// PASANG/BATAL, LAPORAN, badai pasir, sumur minyak, lokalisasi
/// Continue. Tanpa APK, scene tidak disimpan.
/// Batchmode: -executeMethod FotoEstetikaUI.Run
/// </summary>
public static class FotoEstetikaUI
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

        // ---------- FOTO 1: Main Menu (EN: Continue buildings) --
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
        // Toggle kanan atas saja (Legacy/Brand/Settings/
        // Skenario); UI lain tidak di-init agar pencahayaan
        // menu tidak berubah jadi malam.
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
            Debug.Log("ESTETIKA_CONTINUE_EN label=\"" +
                      (menu.ContinueLabel != null
                          ? menu.ContinueLabel.text : "?") + "\"");
        }
        loc.ForceRefresh();
        Shoot(menuCanvas, "estetika-foto1-mainmenu.png");

        // ---------- Gameplay ----------
        var rig = PreviewKit.Open("estetika");
        var canvas = Object.FindFirstObjectByType<Canvas>();
        settings = Object.FindFirstObjectByType<GameSettingsManager>();
        if (settings == null)
            settings = new GameObject("SettingsFoto")
                .AddComponent<GameSettingsManager>();
        settings.Init();
        loc = new GameObject("LocalizationFoto")
            .AddComponent<LocalizationManager>();
        var hud = new GameObject("HudOverhaulFoto")
            .AddComponent<HudOverhaul>();
        hud.BuildNow(canvas);
        settings.SetLanguage(
            GameSettingsManager.GameLanguage.Indonesian);
        hud.RefreshTopBar();
        loc.ForceRefresh();
        HideOverlays(canvas);

        VerifyBugs(hud, canvas, rig);

        // ---------- FOTO 2: HUD + drawer BANGUN ----------
        HideOverlays(canvas);
        hud.OpenDrawer(0);
        hud.RefreshTopBar();
        loc.ForceRefresh();
        Shoot(canvas, "estetika-foto2-hud-bangun.png", rig);

        // ---------- FOTO 3: modal dossier Capo ----------
        hud.CloseDrawers();
        var lieutenants =
            Object.FindFirstObjectByType<LieutenantSystem>();
        var lieutenantUi =
            Object.FindFirstObjectByType<LieutenantUI>();
        if (lieutenants != null && lieutenantUi != null)
        {
            lieutenants.Init();
            lieutenantUi.Init(canvas);
            lieutenants.BeginSuccession(
                "Raid federal menangkap Capo!");
            lieutenantUi.ShowSuccession();
        }
        hud.EnforceModalGate();
        loc.ForceRefresh();
        Shoot(canvas, "estetika-foto3-modal-dossier.png", rig);
        PreviewKit.Close(rig);

        PlayerPrefs.SetInt("set_language", prevLang);
        PlayerPrefs.Save();
        Application.logMessageReceived -= OnLog;
        Debug.Log("ESTETIKA_VERIFY_DONE redErrors=" + _redErrors);
        foreach (var line in _errorLines)
            Debug.Log("ESTETIKA_RED " + line);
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

    static void VerifyBugs(HudOverhaul hud, Canvas canvas,
                           PreviewKit.Rig rig)
    {
        // a) PASANG/BATAL sembunyi saat tidak placement / modal.
        var pasang = HudOverhaul.FindRecursive(
            canvas.transform, "TombolPasang");
        var batal = HudOverhaul.FindRecursive(
            canvas.transform, "TombolBatal");
        hud.EnforceFloatingGate();
        Debug.Log("ESTETIKA_BUG_A awal pasang=" +
                  Active(pasang) + " batal=" + Active(batal) +
                  " (harap False/False)");
        var placement = rig.Placement;
        if (placement != null)
        {
            placement.StartPlacement();
            hud.EnforceFloatingGate();
            Debug.Log("ESTETIKA_BUG_A placement pasang=" +
                      Active(pasang) + " batal=" + Active(batal) +
                      " (harap True/True)");
            // Modal lain terbuka -> sembunyi lagi.
            var modal = FindModal(canvas);
            if (modal != null)
            {
                modal.SetActive(true);
                hud.EnforceFloatingGate();
                Debug.Log("ESTETIKA_BUG_A modalTerbuka pasang=" +
                          Active(pasang) + " batal=" +
                          Active(batal) + " modal=" + modal.name +
                          " (harap False/False)");
                modal.SetActive(false);
            }
            placement.CancelPlacement();
            hud.EnforceFloatingGate();
            Debug.Log("ESTETIKA_BUG_A setelahBatal pasang=" +
                      Active(pasang) + " batal=" + Active(batal) +
                      " (harap False/False)");
        }

        // b) LAPORAN: kartu progres lebar, teks tidak menumpuk.
        hud.OpenDrawer(3);
        hud.ShowTab(3, 4); // Pencapaian
        var chip = HudOverhaul.FindRecursive(
            canvas.transform, "ChipPencapaian");
        var misi = HudOverhaul.FindRecursive(
            canvas.transform, "TombolMisiHarian");
        Debug.Log("ESTETIKA_BUG_B chip=" + Size(chip) +
                  " misi=" + Size(misi) +
                  " chipLabel=\"" + Label(chip) + "\"");
        hud.ShowTab(3, 0); // Analitik
        var bintang = HudOverhaul.FindRecursive(
            canvas.transform, "PanelBintangTeror");
        int stretched = 0;
        if (bintang != null)
            foreach (var t in bintang.GetComponentsInChildren<Text>(true))
                if (t.transform.parent == bintang &&
                    t.rectTransform.anchorMin == Vector2.zero &&
                    t.rectTransform.anchorMax == Vector2.one)
                    stretched++;
        Debug.Log("ESTETIKA_BUG_B bintang=" + Size(bintang) +
                  " teksStretchPenuh=" + stretched +
                  " (harap 0)");
        hud.CloseDrawers();

        // c) Badai pasir: fog tidak ditebalkan.
        var dayNight =
            Object.FindFirstObjectByType<DayNightCycleManager>();
        if (dayNight != null)
        {
            dayNight.Init();
            dayNight.ApplyNow();
            float startBefore = RenderSettings.fogStartDistance;
            float endBefore = RenderSettings.fogEndDistance;
            dayNight.ForceSandstorm(0.5f);
            // Majukan intensitas badai ke penuh.
            for (int i = 0; i < 40; i++) dayNight.Tick(0.5f);
            dayNight.ApplyNow();
            Debug.Log("ESTETIKA_BUG_C fog sebelum=" +
                      startBefore.ToString("F0") + "/" +
                      endBefore.ToString("F0") + " badai=" +
                      RenderSettings.fogStartDistance.ToString("F0") +
                      "/" +
                      RenderSettings.fogEndDistance.ToString("F0") +
                      " intensitas=" +
                      dayNight.SandstormIntensity.ToString("F2"));
            dayNight.EndSandstorm();
            dayNight.ApplyNow();
        }

        // d) Sumur minyak: cincin transparan + menara bor.
        var scenario =
            Object.FindFirstObjectByType<CustomScenarioSystem>();
        if (scenario != null)
        {
            scenario.Init();
            scenario.ResetScenario();
            foreach (var node in scenario.Nodes)
            {
                if (node.kind != "Sumur Minyak" ||
                    node.root == null) continue;
                var ring = node.root.transform.Find("Cincin");
                var derrick = node.root.transform.Find("BalokBor");
                float alpha = -1f;
                if (ring != null)
                {
                    var r = ring.GetComponent<Renderer>();
                    if (r != null && r.sharedMaterial != null)
                        alpha = r.sharedMaterial.color.a;
                }
                Debug.Log("ESTETIKA_BUG_D sumurMinyak alphaCincin=" +
                          alpha.ToString("F2") + " menaraBor=" +
                          (derrick != null));
                break;
            }
        }
    }

    static GameObject FindModal(Canvas canvas)
    {
        foreach (string name in new[]
                 { "PanelRiset", "ModalRiset", "PanelPenelitian",
                   "PanelBank", "PanelKripto", "PanelKoran",
                   "PanelCodex", "PanelPengaturan", "PanelJeda" })
        {
            var t = HudOverhaul.FindRecursive(canvas.transform, name);
            if (t != null) return t.gameObject;
        }
        // Fallback: panel besar non-aktif pertama di host.
        for (int i = 0; i < canvas.transform.childCount; i++)
        {
            var child = canvas.transform.GetChild(i);
            var rt = child as RectTransform;
            if (rt != null && !child.gameObject.activeSelf &&
                rt.sizeDelta.x >= 500f && rt.sizeDelta.y >= 350f &&
                child.GetComponent<Image>() != null)
                return child.gameObject;
        }
        return null;
    }

    static bool Active(Transform t) =>
        t != null && t.gameObject.activeInHierarchy;
    static string Size(Transform t) => t == null ? "null"
        : ((RectTransform)t).sizeDelta.ToString();
    static string Label(Transform t)
    {
        if (t == null) return "null";
        var text = t.GetComponentInChildren<Text>(true);
        return text != null ? text.text : "";
    }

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
            Debug.Log("ESTETIKA_FOTO_GAGAL noCam");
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
        Debug.Log("ESTETIKA_FOTO " + fileName);
    }
}
