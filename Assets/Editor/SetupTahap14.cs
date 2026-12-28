using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Core;
using GameTycoon.UI;

/// <summary>
/// Tahap 14: Main Menu + mode + Save/Load JSON + audio + optimasi
/// Android (idempoten, tidak menjalankan setup tahap lain):
/// 1) Scene Main: pasang SaveLoadManager + GameAudioManager +
///    SaveLoadUI (tombol SIMPAN/MUAT) di GO "Tahap14SaveAudio".
/// 2) Scene MainMenu baru: compound gurun 3D (prefab bangunan/truk
///    yang ada, logika dimatikan) + kamera menyapu + MainMenuUI.
/// 3) Build Settings: MainMenu dulu, lalu Main.
/// 4) PlayerSettings Android: IL2CPP, ARM64, landscape saja,
///    nama produk Cartel Tycoon Mexico.
/// 5) URP mobile: render scale 0,85, shadowmap utama 1024, jarak
///    bayangan 200, 2 cascade, maks 2 lampu tambahan/objek;
///    GPU Instancing diaktifkan di semua material _Project.
///    (SRP Batcher sudah aktif; bake lightmap penuh peta 800 tidak
///    dilakukan di sini — dicatat sebagai keterbatasan.)
/// </summary>
public static class SetupTahap14
{
    const string MainScene = "Assets/Scenes/Main.unity";
    const string MenuScene = "Assets/Scenes/MainMenu.unity";

    [MenuItem("GameTycoon/Setup Tahap 14 Menu Save Android")]
    public static void Run()
    {
        ConfigurePlayerSettings();
        int instancing = EnableGpuInstancing();
        ConfigureUrpMobile();

        // ---- 1) scene Main: manager save/audio/UI
        EditorSceneManager.OpenScene(MainScene);
        var old = GameObject.Find("Tahap14SaveAudio");
        if (old != null) Object.DestroyImmediate(old);
        var go = new GameObject("Tahap14SaveAudio");
        var saveManager = go.AddComponent<SaveLoadManager>();
        saveManager.Init();
        var audio = go.AddComponent<GameAudioManager>();
        audio.Init();
        var saveUi = go.AddComponent<SaveLoadUI>();
        var canvas = Object.FindFirstObjectByType<Canvas>();
        saveUi.Init(canvas);
        EditorUtility.SetDirty(go);
        EditorSceneManager.MarkSceneDirty(
            EditorSceneManager.GetActiveScene());
        bool mainSaved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MainScene);

        bool hasSaveButton = saveUi.ButtonRoot != null;
        bool hasSavePanel = saveUi.PanelRoot != null;

        // ---- 2) scene MainMenu
        BuildMainMenuScene();
        bool menuSaved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), MenuScene);

        // ---- 3) urutan scene build
        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene(MenuScene, true),
            new EditorBuildSettingsScene(MainScene, true),
        };
        AssetDatabase.SaveAssets();

        Debug.Log("TAHAP14_OK mainSaved=" + mainSaved +
                  " menuSaved=" + menuSaved +
                  " saveButton=" + hasSaveButton +
                  " savePanel=" + hasSavePanel +
                  " instancingMaterials=" + instancing +
                  " backend=" + PlayerSettings.GetScriptingBackend(
                      NamedBuildTarget.Android) +
                  " arch=" + PlayerSettings.Android.targetArchitectures +
                  " orientation=" + PlayerSettings.defaultInterfaceOrientation +
                  " product=" + PlayerSettings.productName);
    }

    static void ConfigurePlayerSettings()
    {
        PlayerSettings.companyName = "Dixky";
        PlayerSettings.productName = "Cartel Tycoon Mexico";
        PlayerSettings.bundleVersion = "1.0";
        PlayerSettings.Android.bundleVersionCode = 1;
        PlayerSettings.SetApplicationIdentifier(
            NamedBuildTarget.Android, "com.dixky.carteltycoonmexico");
        PlayerSettings.SetScriptingBackend(
            NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures =
            AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion =
            AndroidSdkVersions.AndroidApiLevel25;
        // Target SDK eksplisit 35 (terpasang di SDK bawaan Unity):
        // build tidak perlu mengunduh platform baru.
        PlayerSettings.Android.targetSdkVersion =
            AndroidSdkVersions.AndroidApiLevel35;
        // Landscape saja (boleh putar kiri/kanan).
        PlayerSettings.defaultInterfaceOrientation =
            UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.useAnimatedAutorotation = true;
    }

    static int EnableGpuInstancing()
    {
        int count = 0;
        foreach (string guid in AssetDatabase.FindAssets(
                     "t:Material", new[] { "Assets/_Project" }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null || mat.enableInstancing) continue;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            count++;
        }
        return count;
    }

    static void ConfigureUrpMobile()
    {
        var asset = AssetDatabase.LoadAssetAtPath<Object>(
            "Assets/Settings/URP-Pipeline.asset");
        if (asset == null) return;
        var so = new SerializedObject(asset);
        SetFloat(so, "m_RenderScale", 0.85f);
        SetInt(so, "m_MainLightShadowmapResolution", 1024);
        SetFloat(so, "m_ShadowDistance", 200f);
        SetInt(so, "m_ShadowCascadeCount", 2);
        SetInt(so, "m_AdditionalLightsPerObjectLimit", 2);
        SetInt(so, "m_AdditionalLightsShadowmapResolution", 512);
        SetBool(so, "m_UseSRPBatcher", true);
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(asset);
    }

    static void SetFloat(SerializedObject so, string name, float v)
    {
        var p = so.FindProperty(name);
        if (p != null) p.floatValue = v;
    }
    static void SetInt(SerializedObject so, string name, int v)
    {
        var p = so.FindProperty(name);
        if (p != null) p.intValue = v;
    }
    static void SetBool(SerializedObject so, string name, bool v)
    {
        var p = so.FindProperty(name);
        if (p != null) p.boolValue = v;
    }

    // ------------------------------------------------------ scene menu
    static void BuildMainMenuScene()
    {
        var scene = EditorSceneManager.NewScene(
            NewSceneSetup.EmptyScene, NewSceneMode.Single);
        scene.name = "MainMenu";
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.92f, 0.78f, 0.58f);
        RenderSettings.fogStartDistance = 90f;
        RenderSettings.fogEndDistance = 260f;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.62f, 0.58f, 0.52f);

        var root = new GameObject("CompoundMenu").transform;

        // Tanah gurun + pad compound + jalan aspal.
        var sand = BuildingKit.Mat("MenuPasir",
            new Color(0.82f, 0.63f, 0.40f), 0f, 0.12f);
        BuildingKit.Box(root, "TanahGurun", new Vector3(0f, -0.55f, -20f),
            new Vector3(320f, 1f, 320f), sand);
        BuildingKit.Box(root, "PadCompound", new Vector3(0f, 0.02f, -4f),
            new Vector3(78f, 0.24f, 52f), BuildingKit.DirtPad);
        BuildingKit.Box(root, "JalanAspal", new Vector3(0f, 0.18f, 12f),
            new Vector3(110f, 0.12f, 7f), BuildingKit.Asphalt);
        BuildingKit.Box(root, "MarkaJalan", new Vector3(0f, 0.26f, 12f),
            new Vector3(110f, 0.04f, 0.35f), BuildingKit.Yellow);

        // Bangunan compound dari prefab yang ada (logika dimatikan).
        PlaceMenuPrefab(root, "Assets/_Project/Prefabs/Laundromat.prefab",
            new Vector3(0f, 0f, -18f), 0f);
        PlaceMenuPrefab(root, "Assets/_Project/Prefabs/Farm.prefab",
            new Vector3(-24f, 0f, -2f), 0f);
        PlaceMenuPrefab(root, "Assets/_Project/Prefabs/Lab.prefab",
            new Vector3(24f, 0f, -4f), 0f);
        PlaceMenuPrefab(root, "Assets/_Project/Prefabs/Warehouse.prefab",
            new Vector3(-24f, 0f, -20f), 0f);
        PlaceMenuPrefab(root, "Assets/_Project/Prefabs/ExportDock.prefab",
            new Vector3(25f, 0f, -21f), 0f);
        PlaceMenuPrefab(root, "Assets/_Project/Prefabs/CourierTruck.prefab",
            new Vector3(7f, 0f, 10.5f), 78f);
        PlaceMenuPrefab(root, "Assets/_Project/Prefabs/CourierTruck.prefab",
            new Vector3(-11f, 0f, 13.5f), -95f);

        // Mesa latar + kaktus + batu + palem.
        var mesa = BuildingKit.Mat("MenuMesa",
            new Color(0.68f, 0.40f, 0.26f), 0f, 0.15f);
        var mesa2 = BuildingKit.Mat("MenuMesa2",
            new Color(0.76f, 0.48f, 0.30f), 0f, 0.15f);
        BuildingKit.Box(root, "MesaKiri", new Vector3(-92f, 7f, -128f),
            new Vector3(80f, 15f, 26f), mesa);
        BuildingKit.Box(root, "MesaKanan", new Vector3(88f, 9f, -138f),
            new Vector3(92f, 19f, 30f), mesa2);
        BuildingKit.Box(root, "MesaTengah", new Vector3(-4f, 5f, -152f),
            new Vector3(110f, 11f, 24f), mesa);
        var cactus = BuildingKit.Mat("MenuKaktus",
            new Color(0.20f, 0.48f, 0.26f), 0f, 0.3f);
        var rock = BuildingKit.Mat("MenuBatu",
            new Color(0.55f, 0.46f, 0.38f), 0f, 0.15f);
        var rng = new System.Random(14014);
        for (int i = 0; i < 26; i++)
        {
            float x = (float)(rng.NextDouble() * 190.0 - 95.0);
            float z = (float)(rng.NextDouble() * 90.0 - 78.0);
            if (Mathf.Abs(x) < 44f && z > -34f && z < 24f) continue;
            if (i % 3 == 0)
            {
                float h = 2.6f + (float)rng.NextDouble() * 2.2f;
                BuildingKit.Cyl(root, "Kaktus", new Vector3(x, h * 0.5f, z),
                    0.34f, h, cactus);
                BuildingKit.Cyl(root, "LenganKaktus",
                    new Vector3(x + 0.62f, h * 0.62f, z), 0.2f, h * 0.42f,
                    cactus);
                BuildingKit.Box(root, "SambunganKaktus",
                    new Vector3(x + 0.32f, h * 0.45f, z),
                    new Vector3(0.64f, 0.36f, 0.36f), cactus);
            }
            else
                BuildingKit.Ball(root, "BatuGurun", new Vector3(x, 0.3f, z),
                    new Vector3(1.2f + (float)rng.NextDouble() * 2f, 0.8f,
                                1f + (float)rng.NextDouble() * 1.6f), rock);
        }
        for (int i = 0; i < 6; i++)
        {
            float x = -34f + i * 13.5f;
            var palm = BuildingKit.Child(root, "PalemMenu",
                new Vector3(x, 0f, -30f - (i % 2) * 5f));
            BuildingKit.Cyl(palm.transform, "BatangPalem",
                new Vector3(0.4f, 3.4f, 0f), 0.22f, 7f, BuildingKit.Wood,
                new Vector3(0f, 0f, -7f));
            for (int f = 0; f < 6; f++)
                BuildingKit.Box(palm.transform, "DaunPalem",
                    new Vector3(0.85f, 7.1f, 0f),
                    new Vector3(4.6f, 0.08f, 0.7f), cactus,
                    new Vector3(0f, f * 60f, 16f));
        }
        BuildingKit.Sign(root, "CARTEL TYCOON MEXICO",
            new Vector3(0f, 4.6f, 19f), 17f, BuildingKit.Black,
            new Color(0.98f, 0.80f, 0.30f), 1.5f);
        BuildingKit.Cyl(root, "TiangPapanKiri", new Vector3(-7.6f, 2f, 19f),
            0.18f, 4.2f, BuildingKit.Steel);
        BuildingKit.Cyl(root, "TiangPapanKanan", new Vector3(7.6f, 2f, 19f),
            0.18f, 4.2f, BuildingKit.Steel);

        // Cahaya sore hangat.
        var lightGo = new GameObject("MatahariSore");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.color = new Color(1f, 0.88f, 0.72f);
        light.intensity = 2.6f;
        light.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(48f, -38f, 0f);

        // Kamera menu.
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 46f;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 600f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.74f, 0.88f);
        camGo.AddComponent<AudioListener>();

        // Canvas + EventSystem.
        var canvasGo = new GameObject("CanvasMenu",
            typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        var eventGo = new GameObject("EventSystem",
            typeof(EventSystem), typeof(StandaloneInputModule));

        var menuGo = new GameObject("MainMenuTahap14");
        var menu = menuGo.AddComponent<MainMenuUI>();
        menu.viewCamera = cam;
        menu.orbitCenter = new Vector3(-9f, 2f, -6f); // compound kanan panel
        menu.orbitRadius = 52f;
        menu.orbitHeight = 27f;
        menu.Init(canvas);
        var audio = menuGo.AddComponent<GameAudioManager>();
        audio.Init();

        EditorSceneManager.MarkSceneDirty(scene);
    }

    static void PlaceMenuPrefab(Transform parent, string path,
                                Vector3 pos, float rotY)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            Debug.LogWarning("TAHAP14 prefab menu tidak ketemu: " + path);
            return;
        }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
        // Logika game mati di menu: hanya visual compound.
        foreach (var behaviour in go.GetComponentsInChildren<MonoBehaviour>(true))
            behaviour.enabled = false;
        foreach (var col in go.GetComponentsInChildren<Collider>(true))
            col.enabled = false;
        var obstacle = go.GetComponent<UnityEngine.AI.NavMeshObstacle>();
        if (obstacle != null) obstacle.enabled = false;
        var agent = go.GetComponent<UnityEngine.AI.NavMeshAgent>();
        if (agent != null) agent.enabled = false;
    }
}
