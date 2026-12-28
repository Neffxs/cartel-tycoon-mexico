using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Unity.AI.Navigation;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;
using GameTycoon.Logistics;
using GameTycoon.UI;

/// <summary>
/// Membuat scene utama: Main Camera + MobileIsometricCamera, Ground 50x50
/// dengan NavMeshSurface ter-bake, prefab bangunan dasar, Canvas UI
/// (tombol BANGUN + tombol melayang PASANG/BATAL), dan
/// BuildingPlacementSystem. Jalankan: menu GameTycoon/Setup Scene,
/// atau batchmode -executeMethod SetupTycoonScene.Run
/// </summary>
public static class SetupTycoonScene
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string PrefabPath = "Assets/_Project/Prefabs/BangunanDasar.prefab";

    [MenuItem("GameTycoon/Setup Scene")]
    public static void Run()
    {
        Directory.CreateDirectory("Assets/Scenes");
        EnsureUrpPipeline();
        Material tanah = MakeGroundMaterial();
        GameObject buildingPrefab = MakeBuildingPrefab();
        GameObject[] buildingOptions = MakeBuildingOptionPrefabs();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---------------------------------------------------------- kamera
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        var cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
        cam.fieldOfView = 45f;
        cam.nearClipPlane = 0.3f;
        cam.farClipPlane = 300f;
        var iso = camGo.AddComponent<MobileIsometricCamera>();
        iso.target = Vector3.zero;
        iso.yaw = 45f;
        iso.pitch = 50f;
        iso.zoom = 28f;
        camGo.transform.position = new Vector3(-15f, 21f, -15f);
        camGo.transform.rotation = Quaternion.Euler(50f, 45f, 0f);

        // ---------------------------------------------------------- cahaya
        var lightGo = new GameObject("Directional Light");
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.2f;
        light.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // ------------------------------------------- ground 50x50 + NavMesh
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.localScale = new Vector3(5f, 1f, 5f); // plane 10x10 -> 50x50
        ground.GetComponent<Renderer>().sharedMaterial = tanah;
        var surface = ground.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
        surface.BuildNavMesh();
        Debug.Log("NAVMESH_BAKED data=" + (surface.navMeshData != null));

        // -------------------------------------------------------------- UI
        var canvasGo = new GameObject("Canvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = cam;
        canvas.planeDistance = 10f;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280f, 720f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        Button buildButton = MakeButton(canvasGo.transform, "TombolBangun", "BANGUN",
            new Color(0.15f, 0.45f, 0.9f), new Vector2(220f, 76f));
        var buildRect = buildButton.GetComponent<RectTransform>();
        buildRect.anchorMin = buildRect.anchorMax = new Vector2(0.5f, 0f);
        buildRect.anchoredPosition = new Vector2(0f, 64f);

        // Tombol pilih jenis bangunan (Farm/Lab/Gudang/Laundry/Export).
        string[] optionLabels = { "FARM", "LAB", "GUDANG", "LAUNDRY", "EXPORT" };
        Color[] optionColors =
        {
            new Color(0.2f, 0.7f, 0.3f), new Color(0.2f, 0.4f, 0.9f),
            new Color(0.45f, 0.45f, 0.48f), new Color(0.85f, 0.65f, 0.1f),
            new Color(0.85f, 0.25f, 0.25f),
        };
        var optionButtons = new Button[optionLabels.Length];
        for (int i = 0; i < optionLabels.Length; i++)
        {
            optionButtons[i] = MakeButton(canvasGo.transform,
                "TombolPilih" + optionLabels[i], optionLabels[i],
                optionColors[i], new Vector2(180f, 64f));
            var rect = optionButtons[i].GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.anchoredPosition = new Vector2((i - 2) * 196f, 150f);
        }

        Button confirmButton = MakeButton(canvasGo.transform, "TombolPasang", "PASANG",
            new Color(0.15f, 0.75f, 0.3f), new Vector2(150f, 64f));
        Button cancelButton = MakeButton(canvasGo.transform, "TombolBatal", "BATAL",
            new Color(0.85f, 0.25f, 0.25f), new Vector2(150f, 64f));
        confirmButton.gameObject.SetActive(false);
        cancelButton.gameObject.SetActive(false);

        var eventGo = new GameObject("EventSystem");
        eventGo.AddComponent<EventSystem>();
        eventGo.AddComponent<StandaloneInputModule>();

        // ------------------------------------------------- sistem penempatan
        var placementGo = new GameObject("BuildingPlacementSystem");
        var placement = placementGo.AddComponent<BuildingPlacementSystem>();
        placement.buildingPrefab = buildingOptions[0];
        placement.buildingOptions = buildingOptions;
        placement.isoCamera = iso;
        placement.viewCamera = cam;
        placement.canvasRect = canvasGo.GetComponent<RectTransform>();
        placement.buildButton = buildButton;
        placement.confirmButton = confirmButton;
        placement.cancelButton = cancelButton;
        for (int i = 0; i < optionButtons.Length; i++)
        {
            int index = i;
            // Listener persisten tidak bisa untuk closure; pakai
            // UnityEventTools agar tersimpan di scene.
            UnityEditor.Events.UnityEventTools.AddIntPersistentListener(
                optionButtons[i].onClick, placement.SelectBuilding, index);
        }


        // ------------------------------------------- ekonomi, heat & HUD
        var economyGo = new GameObject("EconomyAndHeatManager");
        economyGo.AddComponent<EconomyAndHeatManager>();

        var hudPanel = new GameObject("HUDPanel", typeof(RectTransform), typeof(Image));
        hudPanel.transform.SetParent(canvasGo.transform, false);
        var hudRect = hudPanel.GetComponent<RectTransform>();
        hudRect.anchorMin = hudRect.anchorMax = new Vector2(0f, 1f);
        hudRect.pivot = new Vector2(0f, 1f);
        hudRect.anchoredPosition = new Vector2(20f, -20f);
        hudRect.sizeDelta = new Vector2(360f, 150f);
        hudPanel.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.55f);

        Text cleanText = MakeHudText(hudPanel.transform, "CleanCash", "Clean: $5,000", -12f,
            new Color(0.45f, 1f, 0.55f));
        Text dirtyText = MakeHudText(hudPanel.transform, "DirtyCash", "Dirty: $0", -52f,
            new Color(1f, 0.75f, 0.35f));
        Text heatText = MakeHudText(hudPanel.transform, "Heat", "Heat: 0/100", -92f,
            Color.white);

        var heatBarBg = new GameObject("HeatBarBg", typeof(RectTransform), typeof(Image));
        heatBarBg.transform.SetParent(hudPanel.transform, false);
        var bgRect = heatBarBg.GetComponent<RectTransform>();
        bgRect.anchorMin = bgRect.anchorMax = new Vector2(0f, 1f);
        bgRect.pivot = new Vector2(0f, 1f);
        bgRect.anchoredPosition = new Vector2(16f, -128f);
        bgRect.sizeDelta = new Vector2(328f, 14f);
        heatBarBg.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.25f);

        var heatFillGo = new GameObject("HeatFill", typeof(RectTransform), typeof(Image));
        heatFillGo.transform.SetParent(heatBarBg.transform, false);
        var fillRect = heatFillGo.GetComponent<RectTransform>();
        fillRect.anchorMin = Vector2.zero;
        fillRect.anchorMax = Vector2.one;
        fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
        var heatFill = heatFillGo.GetComponent<Image>();
        heatFill.color = new Color(0.2f, 0.8f, 0.3f);
        heatFill.type = Image.Type.Filled;
        heatFill.fillMethod = Image.FillMethod.Horizontal;
        heatFill.fillAmount = 0f;

        var banner = new GameObject("RaidBanner", typeof(RectTransform), typeof(Image));
        banner.transform.SetParent(canvasGo.transform, false);
        var bannerRect = banner.GetComponent<RectTransform>();
        bannerRect.anchorMin = bannerRect.anchorMax = new Vector2(0.5f, 1f);
        bannerRect.pivot = new Vector2(0.5f, 1f);
        bannerRect.anchoredPosition = new Vector2(0f, -24f);
        bannerRect.sizeDelta = new Vector2(640f, 64f);
        banner.GetComponent<Image>().color = new Color(0.75f, 0.1f, 0.1f, 0.92f);
        Text bannerText = MakeHudText(banner.transform, "RaidText", "", -14f, Color.white);
        bannerText.alignment = TextAnchor.MiddleCenter;
        bannerText.fontSize = 30;
        var bannerTextRect = bannerText.GetComponent<RectTransform>();
        bannerTextRect.anchorMin = Vector2.zero;
        bannerTextRect.anchorMax = Vector2.one;
        bannerTextRect.offsetMin = bannerTextRect.offsetMax = Vector2.zero;
        banner.SetActive(false);

        var hud = canvasGo.AddComponent<TycoonHUDManager>();
        hud.cleanCashText = cleanText;
        hud.dirtyCashText = dirtyText;
        hud.heatText = heatText;
        hud.heatFill = heatFill;
        hud.raidBanner = banner;
        hud.raidBannerText = bannerText;

        EditorSceneManager.MarkSceneDirty(scene);
        bool saved = EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        Debug.Log("SETUP_OK saved=" + saved + " scene=" + ScenePath);
    }

    /// <summary>
    /// Pastikan URP benar-benar pipeline aktif (tanpa ini shader URP
    /// tampil magenta di built-in pipeline).
    /// </summary>
    static void EnsureUrpPipeline()
    {
        const string pipelinePath = "Assets/Settings/URP-Pipeline.asset";
        const string rendererPath = "Assets/Settings/URP-Renderer.asset";
        Directory.CreateDirectory("Assets/Settings");

        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
        if (pipeline == null)
        {
            var rendererData = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(rendererData, rendererPath);
            pipeline = UniversalRenderPipelineAsset.Create(rendererData);
            AssetDatabase.CreateAsset(pipeline, pipelinePath);
        }

        GraphicsSettings.defaultRenderPipeline = pipeline;
        int current = QualitySettings.GetQualityLevel();
        for (int i = 0; i < QualitySettings.names.Length; i++)
        {
            QualitySettings.SetQualityLevel(i, false);
            QualitySettings.renderPipeline = pipeline;
        }
        QualitySettings.SetQualityLevel(current, false);
        AssetDatabase.SaveAssets();
        Debug.Log("URP_OK pipeline=" + pipelinePath);
    }

    static Material MakeGroundMaterial()
    {
        // Tekstur grid 25x25 sel (tiap sel = 2 unit) agar snap grid terlihat.
        const int size = 1000, cells = 25, cell = size / cells;
        var tex = new Texture2D(size, size, TextureFormat.RGB24, false);
        var light = new Color(0.34f, 0.62f, 0.29f);
        var dark = new Color(0.29f, 0.55f, 0.26f);
        var line = new Color(0.21f, 0.42f, 0.20f);
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            bool onLine = x % cell < 3 || y % cell < 3;
            bool checker = (x / cell + y / cell) % 2 == 0;
            tex.SetPixel(x, y, onLine ? line : (checker ? light : dark));
        }
        tex.Apply();
        string pngPath = "Assets/_Project/Materials/GridTanah.png";
        File.WriteAllBytes(pngPath, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(pngPath);
        var imported = AssetDatabase.LoadAssetAtPath<Texture2D>(pngPath);

        string matPath = "Assets/_Project/Materials/Tanah.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.SetTexture("_BaseMap", imported);
        mat.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    static GameObject MakeBuildingPrefab()
    {
        Material biru = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Biru.mat");
        Material emas = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Emas.mat");
        Material hijau = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Hijau.mat");

        var root = new GameObject("BangunanDasar");
        root.AddComponent<BuildingBase>();
        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 1.5f, 0f);
        col.size = new Vector3(4f, 3f, 4f);
        var obstacle = root.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = new Vector3(0f, 1.5f, 0f);
        obstacle.size = new Vector3(4f, 3f, 4f);
        obstacle.carving = true;

        AddBox(root.transform, "Badan", new Vector3(0f, 1.5f, 0f),
               new Vector3(4f, 3f, 4f), biru);
        AddBox(root.transform, "Atap", new Vector3(0f, 3.25f, 0f),
               new Vector3(4.6f, 0.5f, 4.6f), emas);
        AddBox(root.transform, "Pintu", new Vector3(0f, 0.9f, 2.02f),
               new Vector3(1f, 1.8f, 0.1f), hijau);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        Debug.Log("PREFAB_OK " + PrefabPath);
        return prefab;
    }

    /// <summary>
    /// Lima prefab bangunan: Farm (hijau), Lab (biru), Warehouse (abu),
    /// Laundromat (emas), ExportDock (merah), bentuk Cube/Cylinder beda.
    /// </summary>
    static GameObject[] MakeBuildingOptionPrefabs()
    {
        Material hijau = LoadMaterial("Hijau", new Color(0.2f, 0.8f, 0.3f));
        Material biru = LoadMaterial("Biru", new Color(0.2f, 0.4f, 0.9f));
        Material abu = LoadMaterial("Abu", new Color(0.5f, 0.5f, 0.53f));
        Material emas = LoadMaterial("Emas", new Color(1f, 0.84f, 0f));
        Material merah = LoadMaterial("Merah", new Color(0.85f, 0.2f, 0.2f));

        var prefabs = new GameObject[5];

        // Farm: kubus hijau rendah + silo silinder.
        var farm = NewBuildingRoot("Farm");
        var farmScript = farm.AddComponent<ProductionBuilding>();
        farmScript.buildingName = "Farm";
        farmScript.buildCost = 500;
        farmScript.heatGeneratedPerTick = 0.02f;
        farmScript.maxCapacity = 10;
        AddBox(farm.transform, "Badan", new Vector3(-0.6f, 1f, 0f),
               new Vector3(2.8f, 2f, 3.6f), hijau);
        AddCylinder(farm.transform, "Silo", new Vector3(1.3f, 1.8f, -0.8f),
                    new Vector3(1.2f, 1.8f, 1.2f), hijau);
        prefabs[0] = SavePrefab(farm, "Farm");

        // Lab: silinder biru tinggi.
        var lab = NewBuildingRoot("Lab");
        var labScript = lab.AddComponent<ProductionBuilding>();
        labScript.buildingName = "Lab";
        labScript.buildCost = 1000;
        labScript.heatGeneratedPerTick = 0.1f;
        labScript.maxCapacity = 10;
        AddCylinder(lab.transform, "Tabung", new Vector3(0f, 2f, 0f),
                    new Vector3(3f, 2f, 3f), biru);
        AddBox(lab.transform, "Atap", new Vector3(0f, 4.2f, 0f),
               new Vector3(3.4f, 0.4f, 3.4f), biru);
        prefabs[1] = SavePrefab(lab, "Lab");

        // Warehouse: kubus abu lebar.
        var warehouse = NewBuildingRoot("Warehouse");
        var warehouseScript = warehouse.AddComponent<WarehouseBuilding>();
        warehouseScript.buildingName = "Warehouse";
        warehouseScript.buildCost = 600;
        warehouseScript.heatGeneratedPerTick = 0f;
        warehouseScript.maxCapacity = 50;
        AddBox(warehouse.transform, "Badan", new Vector3(0f, 1.4f, 0f),
               new Vector3(4f, 2.8f, 4f), abu);
        AddBox(warehouse.transform, "Pintu", new Vector3(0f, 1.1f, 2.02f),
               new Vector3(2.2f, 2.2f, 0.1f), abu);
        prefabs[2] = SavePrefab(warehouse, "Warehouse");

        // Laundromat: kubus emas + papan silinder.
        var laundromat = NewBuildingRoot("Laundromat");
        var laundromatScript = laundromat.AddComponent<LaunderingBuilding>();
        laundromatScript.buildingName = "Laundromat";
        laundromatScript.buildCost = 800;
        laundromatScript.heatGeneratedPerTick = 0f; // heat dari siklus cuci
        AddBox(laundromat.transform, "Badan", new Vector3(0f, 1.5f, 0f),
               new Vector3(3.6f, 3f, 3.6f), emas);
        AddCylinder(laundromat.transform, "Papan", new Vector3(0f, 3.6f, 0f),
                    new Vector3(1.6f, 0.35f, 1.6f), emas);
        prefabs[3] = SavePrefab(laundromat, "Laundromat");

        // ExportDock: kubus merah + cerobong silinder.
        var dock = NewBuildingRoot("ExportDock");
        var dockScript = dock.AddComponent<ExportDock>();
        dockScript.buildingName = "Export Dock";
        dockScript.buildCost = 700;
        dockScript.heatGeneratedPerTick = 0.05f;
        AddBox(dock.transform, "Badan", new Vector3(0f, 1.2f, 0f),
               new Vector3(4f, 2.4f, 3.4f), merah);
        AddCylinder(dock.transform, "Cerobong", new Vector3(1.2f, 3.2f, -0.8f),
                    new Vector3(0.9f, 1.6f, 0.9f), merah);
        prefabs[4] = SavePrefab(dock, "ExportDock");

        Debug.Log("PREFABS_OK Farm Lab Warehouse Laundromat ExportDock");
        return prefabs;
    }

    static GameObject NewBuildingRoot(string name)
    {
        var root = new GameObject(name);
        var col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 1.5f, 0f);
        col.size = new Vector3(4f, 3f, 4f);
        var obstacle = root.AddComponent<NavMeshObstacle>();
        obstacle.shape = NavMeshObstacleShape.Box;
        obstacle.center = new Vector3(0f, 1.5f, 0f);
        obstacle.size = new Vector3(4f, 3f, 4f);
        obstacle.carving = true;
        return root;
    }

    static GameObject SavePrefab(GameObject root, string name)
    {
        string path = "Assets/_Project/Prefabs/" + name + ".prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static Material LoadMaterial(string name, Color color)
    {
        string path = "Assets/_Project/Materials/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    static void AddCylinder(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var cyl = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cyl.name = name;
        cyl.transform.SetParent(parent, false);
        cyl.transform.localPosition = pos;
        cyl.transform.localScale = scale;
        if (mat != null) cyl.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(cyl.GetComponent<Collider>());
    }

    static void AddBox(Transform parent, string name, Vector3 pos, Vector3 scale, Material mat)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        box.name = name;
        box.transform.SetParent(parent, false);
        box.transform.localPosition = pos;
        box.transform.localScale = scale;
        if (mat != null) box.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(box.GetComponent<Collider>());
    }

    static Button MakeButton(Transform parent, string name, string label, Color color, Vector2 size)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.sizeDelta = size;
        go.GetComponent<Image>().color = color;

        var textGo = new GameObject("Label", typeof(RectTransform), typeof(Text));
        textGo.transform.SetParent(go.transform, false);
        var textRect = textGo.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = textRect.offsetMax = Vector2.zero;
        var text = textGo.GetComponent<Text>();
        text.text = label;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 30;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        text.raycastTarget = false;
        return go.GetComponent<Button>();
    }

    static Text MakeHudText(Transform parent, string name, string value, float y, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0f, 1f);
        rect.pivot = new Vector2(0f, 1f);
        rect.anchoredPosition = new Vector2(16f, y);
        rect.sizeDelta = new Vector2(340f, 36f);
        var text = go.GetComponent<Text>();
        text.text = value;
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 28;
        text.fontStyle = FontStyle.Bold;
        text.color = color;
        text.raycastTarget = false;
        return text;
    }
}
