using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Potret karakter Capo &amp; Letnan: atur import Sprite (2D and
/// UI) untuk Assets/_Project/Art/Portraits/*.png, lalu 3 foto
/// 1920x1080 (dossier suksesi Capo, modal Letnan, dialog cerita
/// Capo) + verifikasi 9 potret .png termuat. Scene tidak
/// disimpan. Batchmode: -executeMethod FotoPotretKarakter.Run
/// </summary>
public static class FotoPotretKarakter
{
    const int W = 1920, H = 1080;
    static string _outDir;
    static int _redErrors;
    static readonly List<string> _errorLines = new List<string>();

    static readonly string[] Ids =
    {
        "capo", "marco", "lucia", "ernesto", "rosa",
        "diego", "carmen", "javier", "valeria",
    };

    public static void Run()
    {
        Application.logMessageReceived += OnLog;
        _outDir = System.Environment.GetFolderPath(
                      System.Environment.SpecialFolder.UserProfile)
                  + "/workspace/your_files/game-tycoon-preview";
        Directory.CreateDirectory(_outDir);

        SetupImporters();

        var rig = PreviewKit.Open("potret");
        var canvas = Object.FindFirstObjectByType<Canvas>();
        var settings = Object.FindFirstObjectByType<GameSettingsManager>();
        if (settings == null)
            settings = new GameObject("SettingsFoto")
                .AddComponent<GameSettingsManager>();
        settings.Init();
        settings.SetLanguage(
            GameSettingsManager.GameLanguage.Indonesian);

        var loc = new GameObject("LocalizationFoto")
            .AddComponent<LocalizationManager>();
        var minimap = Object.FindFirstObjectByType<MinimapUI>();
        if (minimap != null) minimap.Init(canvas);
        var hud = new GameObject("HudOverhaulFoto")
            .AddComponent<HudOverhaul>();
        hud.BuildNow(canvas);
        hud.CloseDrawers();
        hud.RefreshTopBar();
        loc.ForceRefresh();

        var lt = Object.FindFirstObjectByType<LieutenantUI>();
        if (lt == null)
            lt = new GameObject("LieutenantUIFoto")
                .AddComponent<LieutenantUI>();
        lt.Init(canvas);
        var story = Object.FindFirstObjectByType<StoryDialogueUI>();
        if (story == null)
            story = new GameObject("StoryUIFoto")
                .AddComponent<StoryDialogueUI>();
        story.Init(canvas);
        HideOverlays(canvas);

        // Verifikasi 9 potret asli termuat dari database.
        int loaded = 0;
        foreach (string id in Ids)
        {
            bool ok = CharacterPortraitDatabase.TryGetPngPortrait(
                id, out var sprite) && sprite != null;
            if (ok) loaded++;
            Debug.Log("POTRET " + id + " png=" + ok +
                      (ok ? " ukuran=" + sprite.texture.width + "x" +
                            sprite.texture.height : ""));
        }
        Debug.Log("POTRET_TOTAL termuat=" + loaded + "/9" +
                  " alejandroAlias=" +
                  CharacterPortraitDatabase.TryGetPngPortrait(
                      "alejandro", out _) +
                  " rivalFallback=" +
                  !CharacterPortraitDatabase.TryGetPngPortrait(
                      "cuervo", out _));

        // FOTO 1: dossier suksesi (Capo + kartu kandidat letnan)
        lt.ShowSuccession();
        lt.SuccessionRoot.transform.SetAsLastSibling();
        Shoot(canvas, "potret-foto1-suksesi-capo.png", rig);
        lt.SuccessionRoot.SetActive(false);

        // FOTO 2: modal Letnan (baris potret 8 letnan)
        lt.OpenModal();
        lt.ModalRoot.transform.SetAsLastSibling();
        Shoot(canvas, "potret-foto2-modal-letnan.png", rig);
        lt.CloseModal();

        // FOTO 3: dialog cerita Capo Alejandro
        story.ShowDialogue();
        story.Tick(2f);
        if (story.DialogueRoot != null)
        {
            story.DialogueRoot.SetActive(true);
            story.DialogueRoot.transform.SetAsLastSibling();
        }
        Shoot(canvas, "potret-foto3-dialog-capo.png", rig);
        PreviewKit.Close(rig);

        Application.logMessageReceived -= OnLog;
        Debug.Log("POTRET_VERIFY_DONE redErrors=" + _redErrors);
        foreach (string line in _errorLines)
            Debug.Log("POTRET_RED " + line);
    }

    /// <summary>
    /// Art/Portraits = Sprite (2D and UI); salinan Resources =
    /// Texture biasa agar Resources.Load&lt;Texture2D&gt; jalan di
    /// build. Keduanya ASTC 6x6 di Android, maks 512.
    /// </summary>
    static void SetupImporters()
    {
        AssetDatabase.Refresh();
        foreach (string id in Ids)
        {
            SetupOne("Assets/_Project/Art/Portraits/" + id + ".png",
                     true);
            SetupOne("Assets/Resources/Portraits/" + id + ".png",
                     false);
        }
        AssetDatabase.Refresh();
    }

    static void SetupOne(string path, bool sprite)
    {
        var importer = AssetImporter.GetAtPath(path)
            as TextureImporter;
        if (importer == null)
        {
            Debug.Log("POTRET_IMPORT_GAGAL " + path);
            return;
        }
        importer.textureType = sprite
            ? TextureImporterType.Sprite
            : TextureImporterType.Default;
        if (sprite)
            importer.spriteImportMode = SpriteImportMode.Single;
        importer.mipmapEnabled = false;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = 1024;
        var android = importer.GetPlatformTextureSettings("Android");
        android.overridden = true;
        android.maxTextureSize = 1024;
        android.format = TextureImporterFormat.ASTC_6x6;
        importer.SetPlatformTextureSettings(android);
        importer.SaveAndReimport();
        Debug.Log("POTRET_IMPORT " + path + " type=" +
                  importer.textureType);
    }

    static void HideOverlays(Canvas canvas)
    {
        foreach (string name in new[]
                 { "KartuTutorial", "SorotTutorial",
                   "PanahTutorial", "TrackerCerita" })
        {
            var t = HudOverhaul.FindRecursive(canvas.transform, name);
            if (t != null) t.gameObject.SetActive(false);
        }
        if (canvas != null)
            foreach (Transform child in canvas.transform)
                if (child.name.StartsWith("LabelPreview"))
                    child.gameObject.SetActive(false);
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
                      PreviewKit.Rig rig)
    {
        var cam = rig.Cam;
        var rt = new RenderTexture(W, H, 24,
                                   RenderTextureFormat.ARGB32);
        var prevMode = canvas.renderMode;
        var prevCam = canvas.worldCamera;
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 1f;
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
        cam.targetTexture = rig.Rt;
        canvas.renderMode = prevMode;
        canvas.worldCamera = prevCam;
        Object.DestroyImmediate(rt);
        Debug.Log("POTRET_FOTO " + fileName);
    }
}
