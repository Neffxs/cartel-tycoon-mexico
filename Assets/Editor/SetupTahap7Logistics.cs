using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using GameTycoon.Logistics;
using static BuildingKit;

/// <summary>
/// TAHAP 7: prefab truk kurir pickup detail (roda berputar, partikel debu,
/// muatan peti), armada otomatis di scene, dan re-bake NavMesh seluruh
/// peta 120x120 dengan tipe agen CourierTruck radius 0,9 agar truk tidak
/// menembus batu/bangunan. Rantai: Farm RawCrops -> Lab refine ->
/// ProcessedGoods -> Warehouse buffer -> ExportDock DirtyCash besar.
/// Batchmode: -executeMethod SetupTahap7Logistics.Run
/// </summary>
public static class SetupTahap7Logistics
{
    [MenuItem("GameTycoon/Setup Tahap 7 Logistik Kurir")]
    public static void Run()
    {
        GameObject courierPrefab = BuildCourierPrefab();

        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity");

        // Armada kurir otomatis (2 truk) di scene.
        var fleetGo = GameObject.Find("LogistikKurir");
        if (fleetGo == null) fleetGo = new GameObject("LogistikKurir");
        var fleet = fleetGo.GetComponent<CourierFleet>();
        if (fleet == null) fleet = fleetGo.AddComponent<CourierFleet>();
        fleet.courierPrefab = courierPrefab;
        fleet.courierCount = 2;

        // Re-bake NavMesh 120x120, agen CourierTruck radius 0,9.
        var ground = GameObject.Find("Ground");
        var surface = ground.GetComponent<NavMeshSurface>();
        if (surface == null) surface = ground.AddComponent<NavMeshSurface>();
        surface.agentTypeID = CourierVehicle.CourierAgentTypeId;
        surface.collectObjects = CollectObjects.Volume;
        surface.center = new Vector3(0f, 8f, 0f);
        surface.size = new Vector3(120f, 44f, 120f);
        surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
        surface.BuildNavMesh();
        if (surface.navMeshData != null) NavMesh.AddNavMeshData(surface.navMeshData);

        var settings = NavMesh.GetSettingsByID(CourierVehicle.CourierAgentTypeId);
        var path = new NavMeshPath();
        bool pathOk = NavMesh.CalculatePath(new Vector3(-20f, 0f, -20f),
                                            new Vector3(20f, 0f, 20f),
                                            NavMesh.AllAreas, path);
        float pathLen = 0f;
        for (int i = 1; i < path.corners.Length; i++)
            pathLen += Vector3.Distance(path.corners[i - 1], path.corners[i]);
        bool sampleOk = NavMesh.SamplePosition(new Vector3(0f, 0f, 0f),
                                               out NavMeshHit hit, 2f, NavMesh.AllAreas);
        bool highwayOk = NavMesh.SamplePosition(new Vector3(-30f, 0f, -40f),
                                                out NavMeshHit hHit, 4f, NavMesh.AllAreas);
        bool airstripOk = NavMesh.SamplePosition(new Vector3(44f, 0f, 6f),
                                                 out NavMeshHit aHit, 4f, NavMesh.AllAreas);

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), "Assets/Scenes/Main.unity");
        AssetDatabase.SaveAssets();
        Debug.Log("TAHAP7_OK saved=" + saved +
                  " agentRadius=" + settings.agentRadius +
                  " agentHeight=" + settings.agentHeight +
                  " navSize=" + surface.size +
                  " navData=" + (surface.navMeshData != null) +
                  " pathOk=" + pathOk + " status=" + path.status +
                  " corners=" + path.corners.Length +
                  " pathLen=" + pathLen.ToString("F1") +
                  " sampleOk=" + sampleOk + " sampleY=" + hit.position.y.ToString("F2") +
                  " highwayOk=" + highwayOk + " airstripOk=" + airstripOk +
                  " fleet=" + fleet.courierCount);
    }

    static GameObject BuildCourierPrefab()
    {
        var root = new GameObject("CourierTruck");
        var agent = root.AddComponent<NavMeshAgent>();
        agent.agentTypeID = CourierVehicle.CourierAgentTypeId;
        agent.radius = CourierVehicle.AgentRadius;
        agent.height = 2.4f;
        agent.speed = 7f;
        agent.angularSpeed = 220f;
        agent.acceleration = 14f;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.HighQualityObstacleAvoidance;
        agent.updatePosition = false;
        agent.updateRotation = false;

        var courier = root.AddComponent<CourierVehicle>();
        courier.cargoCapacity = 5;
        courier.speed = 7f;
        courier.rawPickupThreshold = 4;

        var visual = Child(root.transform, "ModelVisual", Vector3.zero);

        // Pickup eksternal CC0 diskala panjang +-4,4 unit, sumbu panjang ke Z.
        GameObject truck = External(visual.transform, "pickup", 4.4f, Vector3.zero);
        Bounds b = Measure(truck);
        if (b.size.x > b.size.z)
        {
            truck.transform.localRotation *= Quaternion.Euler(0f, 90f, 0f);
            b = Measure(truck);
            Vector3 c = b.center;
            truck.transform.localPosition -= new Vector3(c.x, b.min.y, c.z);
            b = Measure(truck);
        }
        Debug.Log("TAHAP7_TRUCK bounds=" + b.size.ToString("F2") +
                  " minY=" + b.min.y.ToString("F2"));

        // Roda: pakai roda model bila ada, selain itu tambah roda sendiri.
        var wheels = new List<Transform>();
        foreach (Transform t in truck.GetComponentsInChildren<Transform>())
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains("wheel") || n.Contains("tire")) wheels.Add(t);
        }
        if (wheels.Count < 4)
        {
            wheels.Clear();
            float hx = Mathf.Max(0.8f, b.size.x * 0.5f - 0.08f);
            float hz = Mathf.Max(1.2f, b.size.z * 0.32f);
            foreach (Vector2 c in new[] { new Vector2(-hx, -hz), new Vector2(hx, -hz),
                                          new Vector2(-hx, hz), new Vector2(hx, hz) })
            {
                var wheel = Cyl(visual.transform, "RodaKurir",
                                new Vector3(c.x, 0.42f, c.y), 0.42f, 0.3f, Black,
                                new Vector3(0f, 0f, 90f));
                Cyl(wheel.transform, "Velg", Vector3.zero, 0.2f, 0.34f, Steel,
                    new Vector3(0f, 0f, 0f));
                wheels.Add(wheel.transform);
            }
        }
        courier.wheels = wheels.ToArray();
        courier.wheelRadius = 0.42f;

        // Muatan peti + terpal di bak belakang (terlihat saat membawa barang).
        var cargo = Child(visual.transform, "Muatan", new Vector3(0f, 1.02f, -1.15f));
        Box(cargo.transform, "PetiMuatanA", new Vector3(-0.42f, 0.32f, 0f),
            new Vector3(0.8f, 0.64f, 0.95f), Wood);
        Box(cargo.transform, "PetiMuatanB", new Vector3(0.42f, 0.32f, -0.1f),
            new Vector3(0.8f, 0.64f, 0.8f), DarkWood);
        Box(cargo.transform, "TerpalMuatan", new Vector3(0f, 0.72f, -0.05f),
            new Vector3(1.7f, 0.16f, 1.1f), CropA);
        cargo.SetActive(false);
        courier.cargoRoot = cargo.transform;

        // Lampu depan menyala + light bar oranye di atap kabin.
        foreach (float sx in new[] { -0.62f, 0.62f })
            Ball(visual.transform, "LampuDepan", new Vector3(sx, 0.78f, b.max.z - 0.05f),
                 Vector3.one * 0.3f, LampGlow);
        Box(visual.transform, "LightBar", new Vector3(0f, b.max.y + 0.1f, 0.55f),
            new Vector3(1.15f, 0.2f, 0.34f),
            Mat("LightBarOranye", new Color(1f, 0.55f, 0.1f), 0f, 0.4f,
                new Color(2.2f, 1.1f, 0.15f)));

        // Partikel debu gurun di belakang truk.
        var dustGo = Child(root.transform, "DebuKurir", new Vector3(0f, 0.35f, -2.15f));
        var dust = dustGo.AddComponent<ParticleSystem>();
        var main = dust.main;
        main.duration = 1f;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1.15f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 1.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
        main.startColor = new ParticleSystem.MinMaxGradient(
            new Color(0.85f, 0.70f, 0.50f, 0.34f));
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 220;
        var emission = dust.emission;
        emission.rateOverTime = 0f; // CourierVehicle mengatur saat bergerak
        var shape = dust.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 20f;
        shape.radius = 0.38f;
        shape.rotation = new Vector3(0f, 180f, 0f); // menyembur ke belakang
        var colorOverLife = dust.colorOverLifetime;
        colorOverLife.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[] { new GradientColorKey(new Color(0.85f, 0.70f, 0.50f), 0f),
                    new GradientColorKey(new Color(0.90f, 0.78f, 0.60f), 1f) },
            new[] { new GradientAlphaKey(0.34f, 0f), new GradientAlphaKey(0f, 1f) });
        colorOverLife.color = new ParticleSystem.MinMaxGradient(gradient);
        var renderer = dustGo.GetComponent<ParticleSystemRenderer>();
        renderer.material = DustMaterial();
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        courier.dust = dust;

        string path = "Assets/_Project/Prefabs/CourierTruck.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Debug.Log("TAHAP7_PREFAB CourierTruck wheels=" + wheels.Count +
                  " cargo=" + courier.cargoCapacity + " radius=" + agent.radius);
        Object.DestroyImmediate(root);
        return prefab;
    }

    static Material DustMaterial()
    {
        string texPath = MatDir + "/Bld_DebuLembut.png";
        if (!File.Exists(texPath))
        {
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y),
                                           new Vector2(S * 0.5f, S * 0.5f)) / (S * 0.5f);
                float a = Mathf.Clamp01(1f - d);
                px[y * S + x] = new Color(1f, 1f, 1f, a * a);
            }
            tex.SetPixels(px);
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
        }
        string matPath = MatDir + "/Bld_DebuKurir.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                            ?? Shader.Find("Universal Render Pipeline/Unlit");
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
        mat.SetColor("_BaseColor", new Color(0.88f, 0.74f, 0.54f, 0.5f));
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
        return mat;
    }
}
