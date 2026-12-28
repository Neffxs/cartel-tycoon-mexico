using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Fix crash Android v2 (tap CAREER force-close di S10 Lite):
/// - Run(): Player Settings Android persisten (OpenGLES3 SAJA,
///   Vulkan mati; stripping Minimal; write Internal; versi 1.1/2),
///   papan menu dua sisi, audit scene Main (tanpa menyimpan Main).
/// - VerifyTransitions(): play-mode batchmode MainMenu ->
///   Career/Hardcore/Sandbox, hitung error merah.
/// - RecordMenuFix(): preview SEKALI 720p30 ~26 dtk papan menu.
/// </summary>
[InitializeOnLoad]
public static class FixCrashAndroidV2
{
    // ---------------- player settings + sign + audit ----------------
    public static void ApplyPlayerSettings()
    {
        PlayerSettings.SetUseDefaultGraphicsAPIs(
            BuildTarget.Android, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.Android,
            new[] { GraphicsDeviceType.OpenGLES3 });
        PlayerSettings.SetManagedStrippingLevel(
            NamedBuildTarget.Android,
            ManagedStrippingLevel.Minimal);
        // Write Permission Internal (Unity 6: SD card off).
        PlayerSettings.Android.forceSDCardPermission = false;
        PlayerSettings.SetScriptingBackend(
            NamedBuildTarget.Android,
            ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures =
            AndroidArchitecture.ARM64;
        PlayerSettings.bundleVersion = "1.1";
        PlayerSettings.Android.bundleVersionCode = 2;
        AssetDatabase.SaveAssets();
        var apis = PlayerSettings.GetGraphicsAPIs(
            BuildTarget.Android);
        Debug.Log("FIXV2_SETTINGS graphicsAPIs=" +
                  string.Join(",", apis) +
                  " useDefault=" +
                  PlayerSettings.GetUseDefaultGraphicsAPIs(
                      BuildTarget.Android) +
                  " stripping=" +
                  PlayerSettings.GetManagedStrippingLevel(
                      NamedBuildTarget.Android) +
                  " forceSDCard=" +
                  PlayerSettings.Android.forceSDCardPermission +
                  " version=" + PlayerSettings.bundleVersion +
                  " code=" +
                  PlayerSettings.Android.bundleVersionCode);
    }

    public static void Run()
    {
        ApplyPlayerSettings();
        FixMenuSign();
        AuditMain();
        Debug.Log("FIXV2_RUN_DONE");
    }

    static void FixMenuSign()
    {
        EditorSceneManager.OpenScene(
            "Assets/Scenes/MainMenu.unity");
        GameObject front = null, back = null, board = null;
        foreach (var go in UnityEngine.Object
                     .FindObjectsByType<GameObject>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
        {
            if (go.name == "Teks_CARTEL TYCOON MEXICO")
                front = go;
            if (go.name ==
                "TeksBelakang_CARTEL TYCOON MEXICO")
                back = go;
            if (go.name == "Papan_CARTEL TYCOON MEXICO")
                board = go;
        }
        if (front == null || board == null)
        {
            Debug.LogError("FIXV2_SIGN papan/teks tidak " +
                           "ditemukan front=" + (front != null) +
                           " board=" + (board != null));
            return;
        }
        Debug.Log("FIXV2_SIGN boardPos=" +
                  board.transform.position +
                  " frontPos=" + front.transform.position +
                  " frontRotY=" +
                  front.transform.eulerAngles.y +
                  " backAda=" + (back != null));
        if (back == null)
        {
            back = UnityEngine.Object.Instantiate(front);
            back.name = "TeksBelakang_CARTEL TYCOON MEXICO";
            back.transform.SetParent(front.transform.parent,
                                     false);
        }
        // TextMesh rotasi 0 terbaca benar dari sisi -Z
        // (selatan); muka utara (+Z, kamera menu awal) rotasi
        // 180. Papan asli hanya punya muka selatan sehingga
        // dari kamera awal terlihat cermin - kini dua sisi.
        Vector3 bp = board.transform.position;
        front.transform.position =
            new Vector3(bp.x, bp.y, bp.z - 0.11f);
        front.transform.rotation = Quaternion.identity;
        front.transform.localScale = Vector3.one;
        back.transform.position =
            new Vector3(bp.x, bp.y, bp.z + 0.11f);
        back.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
        back.transform.localScale = Vector3.one;
        // Material font bawaan (GUI/Text Shader) memakai
        // ZTest Always: teks sisi jauh tembus papan. Karena
        // itu MainMenuUI runtime menoggle hanya muka yang
        // menghadap kamera (lihat UpdateSignFace).
        foreach (var go in new[] { front, back })
        {
            var tm = go.GetComponent<TextMesh>();
            var font = Resources.GetBuiltinResource<Font>(
                "LegacyRuntime.ttf");
            if (tm != null && font != null)
            {
                tm.font = font;
                var rend = go.GetComponent<MeshRenderer>();
                if (rend != null)
                    rend.sharedMaterial = font.material;
            }
        }
        EditorSceneManager.MarkSceneDirty(
            SceneManager.GetActiveScene());
        EditorSceneManager.SaveScene(
            SceneManager.GetActiveScene());
        Debug.Log("FIXV2_SIGN frontRotY=0 backRotY=180 " +
                  "frontPos=" + front.transform.position +
                  " backPos=" + back.transform.position);
    }

    static void AuditMain()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");
        var gos = UnityEngine.Object.FindObjectsByType<GameObject>(
            FindObjectsInactive.Include, FindObjectsSortMode.None);
        var renderers = UnityEngine.Object
            .FindObjectsByType<Renderer>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
        var behaviours = UnityEngine.Object
            .FindObjectsByType<MonoBehaviour>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);
        long tris = 0;
        int activeRenderers = 0;
        foreach (var r in renderers)
        {
            if (r.enabled && r.gameObject.activeInHierarchy)
                activeRenderers++;
            var mf = r.GetComponent<MeshFilter>();
            if (mf != null && mf.sharedMesh != null)
                tris += mf.sharedMesh.triangles.Length / 3;
        }
        int managers = 0;
        foreach (var b in behaviours)
            if (b != null && (b.GetType().Name.EndsWith("Manager") ||
                              b.GetType().Name.EndsWith("System")))
                managers++;
        Debug.Log("FIXV2_AUDIT_MAIN gameObjects=" + gos.Length +
                  " renderers=" + renderers.Length +
                  " activeRenderers=" + activeRenderers +
                  " monoBehaviours=" + behaviours.Length +
                  " managersSystems=" + managers +
                  " meshTrisTotal=" + tris);
        // Sengaja TIDAK menyimpan scene Main (biner, jangan
        // disentuh) - audit baca saja.
    }

    // ---------------- verifikasi transisi play-mode ----------------
    const string FlagKey = "FIXV2_VERIFY_ACTIVE";
    const string StageKey = "FIXV2_VERIFY_STAGE";
    const string ErrorsKey = "FIXV2_VERIFY_ERRORS";
    const string DeadlineKey = "FIXV2_VERIFY_DEADLINE";
    const string FrameKey = "FIXV2_VERIFY_FRAME";
    static bool _hooked;

    static FixCrashAndroidV2()
    {
        if (SessionState.GetBool(FlagKey, false)) Hook();
    }

    static void Hook()
    {
        if (_hooked) return;
        _hooked = true;
        Application.logMessageReceived += OnLog;
        EditorApplication.update += Tick;
    }

    static void OnLog(string condition, string stack,
                      LogType type)
    {
        if (type == LogType.Error ||
            type == LogType.Exception ||
            type == LogType.Assert)
        {
            int n = SessionState.GetInt(ErrorsKey, 0) + 1;
            SessionState.SetInt(ErrorsKey, n);
            Debug.Log("FIXV2_VERIFY_RED#" + n + " " + condition);
        }
    }

    public static void VerifyTransitions()
    {
        // Backup save editor agar uji NewGame tidak merusak.
        string savePath = SaveLoadManager.SavePath;
        string backupPath = savePath + ".fixv2bak";
        if (File.Exists(savePath))
            File.Copy(savePath, backupPath, true);
        else if (File.Exists(backupPath))
            File.Delete(backupPath);
        SessionState.SetBool(FlagKey, true);
        SessionState.SetInt(StageKey, 0);
        SessionState.SetInt(ErrorsKey, 0);
        SessionState.SetInt(FrameKey, 0);
        PlayerPrefs.SetInt("set_quality", 1); // Medium
        PlayerPrefs.Save();
        EditorSceneManager.OpenScene(
            "Assets/Scenes/MainMenu.unity");
        Hook();
        Debug.Log("FIXV2_VERIFY_START quality=Medium");
        EditorApplication.isPlaying = true;
    }

    static void SetStage(int stage, double seconds)
    {
        SessionState.SetInt(StageKey, stage);
        SessionState.SetFloat(DeadlineKey,
            (float)(EditorApplication.timeSinceStartup + seconds));
        SessionState.SetInt(FrameKey, Time.frameCount);
        Debug.Log("FIXV2_VERIFY_STAGE=" + stage +
                  " scene=" +
                  SceneManager.GetActiveScene().name);
    }

    static bool Waited(int frames)
    {
        return Time.frameCount -
               SessionState.GetInt(FrameKey, 0) >= frames;
    }

    static void Tick()
    {
        if (!SessionState.GetBool(FlagKey, false)) return;
        int stage = SessionState.GetInt(StageKey, 0);
        double deadline = SessionState.GetFloat(DeadlineKey, 0f);
        if (deadline > 0 &&
            EditorApplication.timeSinceStartup > deadline &&
            stage < 90)
        {
            Debug.LogError("FIXV2_VERIFY_TIMEOUT stage=" + stage +
                           " scene=" +
                           SceneManager.GetActiveScene().name);
            Finish(false);
            return;
        }
        string scene = SceneManager.GetActiveScene().name;
        switch (stage)
        {
            case 0: // tunggu MainMenu hidup
                if (EditorApplication.isPlaying &&
                    scene == "MainMenu" && Waited(30))
                {
                    var menu = UnityEngine.Object
                        .FindFirstObjectByType<MainMenuUI>();
                    if (menu == null) { Fail("MainMenuUI null"); return; }
                    Debug.Log("FIXV2_VERIFY_TAP_CAREER");
                    SetStage(1, 300);
                    menu.StartCareer();
                }
                break;
            case 1:
                if (scene == "Main" && Waited(240))
                {
                    CheckMain("Career", GameMode.Career);
                    BackToMenu(2);
                }
                break;
            case 2:
                if (scene == "MainMenu" && Waited(30))
                {
                    var menu = UnityEngine.Object
                        .FindFirstObjectByType<MainMenuUI>();
                    if (menu == null) { Fail("menu2 null"); return; }
                    Debug.Log("FIXV2_VERIFY_TAP_HARDCORE");
                    SetStage(3, 300);
                    menu.StartHardcore();
                }
                break;
            case 3:
                if (scene == "Main" && Waited(240))
                {
                    CheckMain("Hardcore", GameMode.Hardcore);
                    BackToMenu(4);
                }
                break;
            case 4:
                if (scene == "MainMenu" && Waited(30))
                {
                    var menu = UnityEngine.Object
                        .FindFirstObjectByType<MainMenuUI>();
                    if (menu == null) { Fail("menu3 null"); return; }
                    Debug.Log("FIXV2_VERIFY_TAP_SANDBOX");
                    SetStage(5, 300);
                    menu.StartSandbox();
                }
                break;
            case 5:
                if (scene == "Main" && Waited(240))
                {
                    CheckMain("Sandbox", GameMode.Sandbox);
                    Finish(true);
                }
                break;
            case 90: // keluar play mode lalu exit
                if (!EditorApplication.isPlaying)
                {
                    int errors = SessionState.GetInt(ErrorsKey, 0);
                    bool ok = SessionState.GetBool(
                        "FIXV2_VERIFY_OK", false);
                    RestoreSave();
                    SessionState.SetBool(FlagKey, false);
                    Debug.Log("FIXV2_VERIFY_DONE ok=" + ok +
                              " redErrors=" + errors);
                    EditorApplication.Exit(
                        ok && errors == 0 ? 0 : 1);
                }
                break;
        }
    }

    static void CheckMain(string label, GameMode expected)
    {
        var eco = EconomyAndHeatManager.Instance;
        var save = SaveLoadManager.Instance;
        var balance = GameBalanceManager.Instance;
        Debug.Log("FIXV2_VERIFY_MAIN " + label +
                  " mode=" + (save != null
                      ? save.Mode.ToString() : "null") +
                  " expected=" + expected +
                  " clean=" + (eco != null
                      ? eco.CleanCash.ToString() : "null") +
                  " balanceSource=" + GameBalanceConfig.Source +
                  " balanceMgr=" + (balance != null) +
                  " graphics=" + SystemInfo.graphicsDeviceType);
        if (eco == null || save == null || save.Mode != expected)
            Debug.LogError("FIXV2_VERIFY_CHECK_GAGAL " + label);
        if (expected == GameMode.Sandbox && eco != null &&
            eco.CleanCash < 100000000)
            Debug.LogError("FIXV2_VERIFY_SANDBOX_CASH_GAGAL");
    }

    static void BackToMenu(int nextStage)
    {
        var save = SaveLoadManager.Instance;
        SetStage(nextStage, 180);
        if (save != null)
            MainMenuUI.LoadSceneAsyncSafe(save, "MainMenu");
        else SceneManager.LoadScene("MainMenu");
    }

    static void Fail(string why)
    {
        Debug.LogError("FIXV2_VERIFY_FAIL " + why);
        Finish(false);
    }

    static void Finish(bool ok)
    {
        SessionState.SetBool("FIXV2_VERIFY_OK", ok);
        SessionState.SetInt(StageKey, 90);
        SessionState.SetFloat(DeadlineKey, 0f);
        EditorApplication.isPlaying = false;
    }

    static void RestoreSave()
    {
        try
        {
            string savePath = SaveLoadManager.SavePath;
            string backupPath = savePath + ".fixv2bak";
            if (File.Exists(backupPath))
            {
                File.Copy(backupPath, savePath, true);
                File.Delete(backupPath);
            }
            else if (File.Exists(savePath))
                File.Delete(savePath);
        }
        catch (Exception ex)
        {
            Debug.LogWarning("FIXV2 restore save: " + ex.Message);
        }
    }

    /// <summary>Still verifikasi papan dari utara+selatan.</summary>
    public static void StillMenuSign()
    {
        EditorSceneManager.OpenScene(
            "Assets/Scenes/MainMenu.unity");
        var menu = UnityEngine.Object
            .FindFirstObjectByType<MainMenuUI>();
        var canvas = UnityEngine.Object
            .FindFirstObjectByType<Canvas>();
        menu.Init(canvas);
        var cam = menu.viewCamera;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 10f;
        var rt = new RenderTexture(PreviewKit.Width,
            PreviewKit.Height, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.aspect = (float)PreviewKit.Width / PreviewKit.Height;
        // Kamera utara (+Z, sudut awal) lalu selatan (-Z):
        // Tick memutar 4.5 dtk/derajat dari 35 derajat.
        menu.Tick(0.1f);
        Capture(cam, rt, "/tmp", 9101);
        File.Move("/tmp/frame_9101.png", "/tmp/sign_utara.png");
        menu.Tick(32f); // +144 derajat -> menghadap selatan
        Capture(cam, rt, "/tmp", 9102);
        File.Move("/tmp/frame_9102.png", "/tmp/sign_selatan.png");
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(rt);
        Debug.Log("FIXV2_SIGN_STILL_DONE");
    }

    // ---------------- preview menu-fix SEKALI ----------------
    public static void RecordMenuFix()
    {
        EditorSceneManager.OpenScene(
            "Assets/Scenes/MainMenu.unity");
        var menu = UnityEngine.Object
            .FindFirstObjectByType<MainMenuUI>();
        var canvas = UnityEngine.Object
            .FindFirstObjectByType<Canvas>();
        menu.Init(canvas);
        var audio = UnityEngine.Object
            .FindFirstObjectByType<GameAudioManager>();
        if (audio != null) audio.Init();
        var cam = menu.viewCamera;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 10f;
        var rt = new RenderTexture(PreviewKit.Width,
            PreviewKit.Height, 24, RenderTextureFormat.ARGB32);
        cam.targetTexture = rt;
        cam.aspect = (float)PreviewKit.Width / PreviewKit.Height;

        string frameDir = Environment.GetFolderPath(
            Environment.SpecialFolder.UserProfile) +
            "/workspace/game-tycoon/frames/menu-fix";
        Directory.CreateDirectory(frameDir);
        foreach (string f in Directory.GetFiles(frameDir))
            File.Delete(f);

        // Warmup: frame pertama edit-mode gelap (ambient
        // belum terpasang), render buang beberapa kali.
        for (int w = 0; w < 5; w++)
        {
            menu.Tick(0.01f);
            Canvas.ForceUpdateCanvases();
            cam.Render();
        }
        var label = MakeLabel(canvas.transform, 64f, 30);
        var stats = MakeLabel(canvas.transform, 24f, 24);
        // holdSeconds 1.5: tiap fase label ditahan >=1.5 dtk.
        const float duration = 26f;
        int frames = Mathf.RoundToInt(duration * PreviewKit.Fps);
        for (int i = 0; i < frames; i++)
        {
            float t = i / (float)PreviewKit.Fps;
            float dt = 1f / PreviewKit.Fps;
            // Orbit dipercepat khusus preview agar dua sisi
            // papan terlihat dalam satu rekaman 26 detik.
            menu.Tick(dt * 2.2f);
            label.text = t < 6f
                ? "MENU-FIX v2 — papan CARTEL TYCOON MEXICO sisi depan (tidak cermin)"
                : t < 13f
                ? "Kamera mengorbit: papan dua sisi, teks tetap terbaca benar"
                : t < 20f
                ? "Sisi belakang papan juga terbaca (bukan bayangan cermin)"
                : "Main Menu v2: tap CAREER memuat async + overlay MEMUAT";
            stats.text = "OpenGLES3 saja (Vulkan mati) • stripping Minimal" +
                         " • musik prosedural lebih lembut";
            Capture(cam, rt, frameDir, i);
        }
        cam.targetTexture = null;
        UnityEngine.Object.DestroyImmediate(rt);
        Debug.Log("RECORD_MENU_FIX_DONE frames=" + frames +
                  " dir=" + frameDir);
    }

    static Text MakeLabel(Transform canvas, float y, int fontSize)
    {
        var go = new GameObject("LabelPreviewMenuFix",
            typeof(RectTransform), typeof(Text));
        go.transform.SetParent(canvas, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 0f);
        rect.pivot = new Vector2(0f, 0f);
        rect.anchoredPosition = new Vector2(24f, y);
        rect.sizeDelta = new Vector2(1230f, 56f);
        var text = go.GetComponent<Text>();
        text.font = Resources.GetBuiltinResource<Font>(
            "LegacyRuntime.ttf");
        text.fontSize = fontSize;
        text.fontStyle = FontStyle.Bold;
        text.color = Color.white;
        var shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
        shadow.effectDistance = new Vector2(2f, -2f);
        return text;
    }

    static void Capture(Camera cam, RenderTexture rt,
                        string dir, int frame)
    {
        Canvas.ForceUpdateCanvases();
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(PreviewKit.Width,
            PreviewKit.Height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, PreviewKit.Width,
                                PreviewKit.Height), 0, 0);
        tex.Apply();
        File.WriteAllBytes(Path.Combine(dir,
            $"frame_{frame:D4}.png"), tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);
        RenderTexture.active = null;
    }
}
