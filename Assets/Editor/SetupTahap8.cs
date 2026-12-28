using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Logistics;

/// <summary>
/// TAHAP 8: perbaikan visual + polish UI di atas peta 800.
/// 1) Jembatan Paso Fronterizo: pilar di luar guardrail beton, ramp
///    aspal halus kedua ujung; papan FRONTERA OESTE keluar dari tebing.
/// 2) Kapal kargo tertambat di samping crane kuning Costa Esmeralda.
/// 3) Grid lantai sembunyi saat main normal (overlay hanya saat
///    placement); kota netral jadi rumah adobe berjarak + pohon.
/// 4) CourierVehicle: pivot roda spin sumbu X, headlight + lampu rem.
/// 5) Tombol TRUCK ($300) di toolbar bawah.
/// Batchmode: -executeMethod SetupTahap8.Run
/// </summary>
public static class SetupTahap8
{
    const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("GameTycoon/Setup Tahap 8")]
    public static void Run()
    {
        Random.InitState(20261224);
        EditorSceneManager.OpenScene(ScenePath);
        var env = GameObject.Find("Environment_Peta800");
        if (env == null) { Debug.LogError("TAHAP8_GAGAL Environment_Peta800 hilang"); return; }

        int bridges = FixBridges(env.transform);
        bool signMoved = MoveFronteraOesteSign(env.transform);
        bool ship = MoorCargoShip(env.transform);
        int overlays = SetupGridOverlays(env.transform);
        int towns = RebuildNeutralTowns(env.transform);
        bool truckPrefab = UpdateCourierPrefab();
        bool truckButton = AddTruckButton();

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(
            EditorSceneManager.GetActiveScene(), ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("TAHAP8_OK saved=" + saved + " bridges=" + bridges +
                  " signMoved=" + signMoved + " ship=" + ship +
                  " gridOverlays=" + overlays + " towns=" + towns +
                  " truckPrefab=" + truckPrefab + " truckButton=" + truckButton);
    }

    static Transform FindDeep(Transform root, string name)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t;
        return null;
    }

    static List<Transform> FindAllDeep(Transform root, string name)
    {
        var list = new List<Transform>();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) list.Add(t);
        return list;
    }

    // ------------------------------------------------------------ 1 jembatan
    static int FixBridges(Transform env)
    {
        int count = 0;
        foreach (Transform bridge in FindAllDeep(env, "JembatanSungai"))
        {
            count++;
            // Hapus ramp lama yang patah + pilar lama di dalam guardrail.
            var toDelete = new List<GameObject>();
            foreach (Transform child in bridge)
                if (child.name == "RampJembatan" || child.name == "PilarJembatan" ||
                    child.name.StartsWith("RampHalus") ||
                    child.name.StartsWith("PilarLuar") ||
                    child.name.StartsWith("GuardrailRamp"))
                    toDelete.Add(child.gameObject);
            foreach (GameObject go in toDelete) Object.DestroyImmediate(go);

            // Pilar beton DI LUAR guardrail (guardrail di x=+-6,2).
            foreach (float sx in new[] { -8.4f, 8.4f })
            {
                foreach (float sz in new[] { -15f, 0f, 15f })
                {
                    BuildingKit.Cyl(bridge, "PilarLuar", new Vector3(sx, -0.9f, sz),
                                    1.25f, 5.4f, BuildingKit.Concrete);
                    BuildingKit.Box(bridge, "PilarLuarKaki",
                                    new Vector3(sx, -3.4f, sz),
                                    new Vector3(3.4f, 0.9f, 3.4f),
                                    BuildingKit.Concrete);
                }
                // Balok penghubung pilar ke dek, di luar pagar.
                BuildingKit.Box(bridge, "PilarLuarBalok", new Vector3(sx, 1.75f, 0f),
                                new Vector3(0.8f, 0.7f, 34f), BuildingKit.Concrete);
                foreach (float sz in new[] { -15f, 0f, 15f })
                    BuildingKit.Box(bridge, "PilarLuarLengan",
                                    new Vector3(sx * 0.82f, 1.35f, sz),
                                    new Vector3(3.2f, 0.55f, 1.1f),
                                    BuildingKit.Concrete);
            }

            // Ramp aspal halus: 6 segmen menurun dari dek (atas 1,55)
            // ke tanah gurun (0,22) sepanjang 20 unit di kedua ujung.
            foreach (float dir in new[] { -1f, 1f })
            {
                const int segments = 6;
                const float length = 20f;
                for (int i = 0; i < segments; i++)
                {
                    float f0 = i / (float)segments;
                    float f1 = (i + 1) / (float)segments;
                    float y0 = Mathf.Lerp(1.42f, 0.20f, Smooth(f0));
                    float y1 = Mathf.Lerp(1.42f, 0.20f, Smooth(f1));
                    float z0 = dir * (22.5f + f0 * length);
                    float z1 = dir * (22.5f + f1 * length);
                    float segLen = Mathf.Sqrt((z1 - z0) * (z1 - z0) +
                                              (y1 - y0) * (y1 - y0)) + 0.25f;
                    float angle = Mathf.Atan2(y0 - y1, Mathf.Abs(z1 - z0)) *
                                  Mathf.Rad2Deg * dir;
                    BuildingKit.Box(bridge, "RampHalus",
                        new Vector3(0f, (y0 + y1) * 0.5f, (z0 + z1) * 0.5f),
                        new Vector3(12.4f, 0.42f, segLen), BuildingKit.Asphalt,
                        new Vector3(angle, 0f, 0f));
                    // Marka tengah mengikuti ramp.
                    BuildingKit.Box(bridge, "RampHalusMarka",
                        new Vector3(0f, (y0 + y1) * 0.5f + 0.24f, (z0 + z1) * 0.5f),
                        new Vector3(0.55f, 0.07f, segLen * 0.62f),
                        BuildingKit.Yellow, new Vector3(angle, 0f, 0f));
                    // Guardrail beton ramp menurun di kedua sisi.
                    foreach (float sx in new[] { -6.2f, 6.2f })
                        BuildingKit.Box(bridge, "GuardrailRamp",
                            new Vector3(sx, (y0 + y1) * 0.5f + 0.72f,
                                        (z0 + z1) * 0.5f),
                            new Vector3(0.42f, 1.05f, segLen),
                            BuildingKit.Concrete, new Vector3(angle, 0f, 0f));
                }
                // Apron aspal rata menyambung highway di tanah.
                BuildingKit.Box(bridge, "RampHalusApron",
                    new Vector3(0f, 0.24f, dir * 45.5f),
                    new Vector3(12.4f, 0.3f, 7f), BuildingKit.Asphalt);
            }
        }
        return count;
    }

    static float Smooth(float t) => t * t * (3f - 2f * t);

    static bool MoveFronteraOesteSign(Transform env)
    {
        Transform sign = FindDeep(env, "Papan_Frontera Oeste");
        if (sign == null) return false;
        // Dari tepi tebing selatan zona ke tanah datar di dalam region,
        // menghadap jalan masuk selatan.
        sign.position = new Vector3(-260f, 0f, 178f);
        return true;
    }

    // ------------------------------------------------------------ 2 kapal
    static bool MoorCargoShip(Transform env)
    {
        Transform port = FindDeep(env, "Landmark_CoastalPort_Costa Esmeralda");
        if (port == null) return false;
        Transform ship = FindDeep(port, "KapalKargo");
        if (ship == null) return false;
        // Tertambat sejajar dermaga, tepat di samping crane kuning
        // (crane di lokal x=-30; boom menjangkau ke x=-56).
        ship.localPosition = new Vector3(-63f, -1.15f, 2f);
        ship.localRotation = Quaternion.identity;

        var old = new List<GameObject>();
        foreach (Transform child in port)
            if (child.name.StartsWith("TaliTambat") ||
                child.name.StartsWith("Fender") ||
                child.name == "NamaKapal")
                old.Add(child.gameObject);
        foreach (GameObject go in old) Object.DestroyImmediate(go);

        // Tali tambat dari haluan/buritan ke bollard dermaga.
        foreach (float z in new[] { -24f, 26f })
        {
            Vector3 from = new Vector3(-57f, 3.4f, z);
            Vector3 to = new Vector3(-49f, 1.6f, z * 0.72f);
            Vector3 mid = (from + to) * 0.5f;
            float len = Vector3.Distance(from, to);
            var rope = BuildingKit.Cyl(port, "TaliTambat", mid, 0.09f, len,
                                       BuildingKit.Black);
            rope.transform.rotation = Quaternion.FromToRotation(
                Vector3.up, (to - from).normalized);
            BuildingKit.Cyl(port, "TaliTambatBollard",
                            new Vector3(to.x, 1.7f, to.z), 0.42f, 1.1f,
                            BuildingKit.Steel);
        }
        // Fender ban antara lambung dan dermaga.
        foreach (float z in new[] { -18f, 0f, 18f })
            BuildingKit.Cyl(port, "Fender", new Vector3(-55.4f, 0.4f, z),
                            0.85f, 0.7f, BuildingKit.Black,
                            new Vector3(0f, 0f, 90f));
        BuildingKit.Sign(port, "MV ESMERALDA", new Vector3(-63f, 5.6f, -27.5f),
                         13f, BuildingKit.Black, Color.white, 1.7f);
        return true;
    }

    // ------------------------------------------------------------ 3 grid + kota
    static int SetupGridOverlays(Transform env)
    {
        Transform pads = FindDeep(env, "ZonaBangun");
        if (pads == null) return 0;
        var overlays = new List<GameObject>();
        // Material pad polos (tanpa garis) untuk main normal.
        Material plainPad = BuildingKit.Mat("PadPolos",
            new Color(0.80f, 0.63f, 0.40f), 0f, 0.12f);
        Material gridMat = MakeGridOverlayMaterial();

        var padList = new List<Transform>();
        foreach (Transform pad in pads)
            if (pad.name.StartsWith("Pad_")) padList.Add(pad);
        foreach (Transform pad in padList)
        {
            var renderer = pad.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = plainPad;
            string overlayName = "GridOverlay_" + pad.name.Substring(4);
            Transform existing = pads.Find(overlayName);
            GameObject overlay;
            if (existing != null) overlay = existing.gameObject;
            else
            {
                overlay = GameObject.CreatePrimitive(PrimitiveType.Plane);
                overlay.name = overlayName;
                overlay.transform.SetParent(pads, false);
                Object.DestroyImmediate(overlay.GetComponent<Collider>());
            }
            overlay.transform.position = pad.position + Vector3.up * 0.05f;
            overlay.transform.localScale = pad.localScale;
            var mr = overlay.GetComponent<Renderer>();
            var m = new Material(gridMat);
            // Tiling sama seperti pad lama: 1 sel tekstur = 2 unit.
            m.SetTextureScale("_BaseMap", new Vector2(
                pad.localScale.x * 5f, pad.localScale.z * 5f));
            mr.sharedMaterial = m;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            overlay.SetActive(false); // sembunyi saat main normal
            overlays.Add(overlay);
        }
        var placement = Object.FindFirstObjectByType<BuildingPlacementSystem>();
        if (placement != null)
        {
            placement.gridOverlays = overlays.ToArray();
            EditorUtility.SetDirty(placement);
        }
        return overlays.Count;
    }

    static Material MakeGridOverlayMaterial()
    {
        const string path = "Assets/_Project/Materials/GridOverlayTex.png";
        if (!System.IO.File.Exists(path))
        {
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var px = new Color[S * S];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                bool line = x < 3 || y < 3;
                px[y * S + x] = line
                    ? new Color(1f, 0.95f, 0.75f, 0.34f)   // garis halus
                    : new Color(1f, 1f, 1f, 0.045f);       // tile tipis
            }
            tex.SetPixels(px);
            tex.Apply();
            System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path);
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            imp.wrapMode = TextureWrapMode.Repeat;
            imp.maxTextureSize = 256;
            imp.alphaIsTransparency = true;
            imp.SaveAndReimport();
        }
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_BaseMap",
            AssetDatabase.LoadAssetAtPath<Texture2D>(path));
        mat.SetFloat("_Surface", 1f);
        mat.SetFloat("_Blend", 0f);
        mat.SetFloat("_ZWrite", 0f);
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        return mat;
    }

    static int RebuildNeutralTowns(Transform env)
    {
        int towns = 0;
        foreach (Transform town in FindAllDeep(env, "Landmark_NeutralTown_Frontera Oeste"))
            towns += RebuildTown(town);
        foreach (string region in new[]
                 { "Mesa Alta", "Llanos del Centro", "Bahia del Sur" })
        {
            Transform town = FindDeep(env, "Landmark_NeutralTown_" + region);
            if (town != null) towns += RebuildTown(town);
        }
        return towns;
    }

    static int RebuildTown(Transform town)
    {
        // Buang kotak warna-warni lama (rumah primitif + aset house).
        var toDelete = new List<GameObject>();
        foreach (Transform child in town)
            if (child.name == "RumahAdobe" || child.name == "Aset_house" ||
                child.name.StartsWith("RumahTahap8") ||
                child.name.StartsWith("PohonKota"))
                toDelete.Add(child.gameObject);
        foreach (GameObject go in toDelete) Object.DestroyImmediate(go);

        // Rumah adobe Meksiko berjarak mengelilingi plaza + pohon.
        int houses = 0;
        for (int i = 0; i < 10; i++)
        {
            float ang = i / 10f * Mathf.PI * 2f + 0.30f;
            if (Mathf.Abs(Mathf.DeltaAngle(ang * Mathf.Rad2Deg, 90f)) < 24f)
                continue; // sisi gereja
            float radius = 30f + (i % 2) * 7f;
            Vector3 pos = new Vector3(Mathf.Cos(ang) * radius, 0f,
                                      Mathf.Sin(ang) * radius);
            var house = new GameObject("RumahTahap8_" + i);
            house.transform.SetParent(town, false);
            house.transform.localPosition = pos;
            house.transform.localRotation =
                Quaternion.Euler(0f, -ang * Mathf.Rad2Deg + 90f, 0f);
            Transform h = house.transform;
            float w = 8.5f + (i % 3) * 1.7f;
            float d = 7.5f + (i % 2) * 1.5f;
            float wallH = 4.6f + (i % 3) * 0.7f;
            Material wall = i % 3 == 0 ? BuildingKit.Adobe
                          : i % 3 == 1 ? BuildingKit.Stucco
                          : BuildingKit.Mat("AdobeRosa",
                                new Color(0.88f, 0.62f, 0.50f), 0f, 0.25f);
            BuildingKit.Box(h, "Dinding", new Vector3(0f, wallH * 0.5f, 0f),
                            new Vector3(w, wallH, d), wall);
            BuildingKit.GableRoof(h, "AtapTerracotta",
                                  new Vector3(0f, wallH, 0f),
                                  w + 1.5f, d + 1.4f, 2.5f,
                                  BuildingKit.Terracotta);
            BuildingKit.Box(h, "Pintu", new Vector3(0f, 1.6f, -d * 0.5f - 0.08f),
                            new Vector3(1.6f, 3.2f, 0.16f), BuildingKit.DarkWood);
            foreach (float x in new[] { -w * 0.3f, w * 0.3f })
            {
                BuildingKit.Box(h, "Jendela",
                    new Vector3(x, wallH * 0.58f, -d * 0.5f - 0.08f),
                    new Vector3(1.4f, 1.6f, 0.14f), BuildingKit.WindowWarm);
                BuildingKit.Box(h, "Kusen",
                    new Vector3(x, wallH * 0.58f + 0.95f, -d * 0.5f - 0.1f),
                    new Vector3(1.8f, 0.24f, 0.2f), BuildingKit.Turquoise);
            }
            // Teras + tiang + pot bunga.
            BuildingKit.Box(h, "Teras", new Vector3(0f, 0.18f, -d * 0.5f - 1.3f),
                            new Vector3(w * 0.8f, 0.36f, 2.6f),
                            BuildingKit.Concrete);
            foreach (float x in new[] { -w * 0.36f, w * 0.36f })
                BuildingKit.Cyl(h, "TiangTeras",
                                new Vector3(x, 1.9f, -d * 0.5f - 2.3f),
                                0.14f, 3.8f, BuildingKit.DarkWood);
            BuildingKit.Box(h, "AtapTeras",
                            new Vector3(0f, 3.9f, -d * 0.5f - 1.3f),
                            new Vector3(w * 0.86f, 0.18f, 3f),
                            BuildingKit.Terracotta);
            houses++;

            // Pohon rindang di samping rumah.
            Vector3 treePos = pos + new Vector3(Mathf.Cos(ang + 0.5f) * 8f, 0f,
                                                Mathf.Sin(ang + 0.5f) * 8f);
            var tree = new GameObject("PohonKota_" + i);
            tree.transform.SetParent(town, false);
            tree.transform.localPosition = treePos;
            BuildingKit.Cyl(tree.transform, "Batang", new Vector3(0f, 2.2f, 0f),
                            0.34f, 4.4f, BuildingKit.DarkWood);
            BuildingKit.Ball(tree.transform, "Kanopi", new Vector3(0f, 5.6f, 0f),
                             new Vector3(5.4f, 3.6f, 5.4f), BuildingKit.CropA);
            BuildingKit.Ball(tree.transform, "Kanopi2",
                             new Vector3(1.6f, 4.7f, 0.8f),
                             new Vector3(3.6f, 2.6f, 3.6f), BuildingKit.CropB);
        }
        // Papan nama + tiang keluar ring rumah ke z=-48 agar tidak
        // menembus rumah pojok (mis. RumahTahap8_7).
        foreach (Transform child in town)
        {
            if (child.name == "TiangPapan" ||
                child.name.StartsWith("Papan_") ||
                child.name.StartsWith("Teks_"))
            {
                var lp = child.localPosition;
                child.localPosition = new Vector3(lp.x, lp.y, -48f);
            }
        }
        return houses > 0 ? 1 : 0;
    }

    // ------------------------------------------------------------ 4 prefab truk
    static bool UpdateCourierPrefab()
    {
        const string path = "Assets/_Project/Prefabs/CourierTruck.prefab";
        var contents = PrefabUtility.LoadPrefabContents(path);
        if (contents == null) return false;
        var courier = contents.GetComponent<CourierVehicle>();
        Transform visual = contents.transform.Find("ModelVisual");
        if (courier == null || visual == null)
        {
            PrefabUtility.UnloadPrefabContents(contents);
            return false;
        }

        // Pivot roda: spin sumbu X lokal pivot, roda anak tetap miring.
        var pivots = new List<Transform>();
        var oldWheels = new List<Transform>();
        foreach (Transform t in visual.GetComponentsInChildren<Transform>(true))
            if (t.name == "RodaKurir" || t.name == "PivotRoda")
                oldWheels.Add(t);
        foreach (Transform wheel in oldWheels)
        {
            if (wheel.name == "PivotRoda") { pivots.Add(wheel); continue; }
            if (wheel.parent != null && wheel.parent.name == "PivotRoda") continue;
            var pivot = new GameObject("PivotRoda");
            pivot.transform.SetParent(visual, false);
            pivot.transform.localPosition = wheel.localPosition;
            wheel.SetParent(pivot.transform, false);
            wheel.localPosition = Vector3.zero;
            pivots.Add(pivot.transform);
        }
        courier.wheels = pivots.ToArray();
        courier.wheelRadius = 0.42f;

        // Headlight: lampu sorot nyata + lensa menyala.
        var lights = new List<Light>();
        foreach (Transform t in visual.GetComponentsInChildren<Transform>(true))
            if (t.name == "SorotDepan")
            {
                var l = t.GetComponent<Light>();
                if (l != null) lights.Add(l);
            }
        if (lights.Count == 0)
        {
            Bounds b = BuildingKit.Measure(visual.gameObject);
            foreach (float sx in new[] { -0.62f, 0.62f })
            {
                var go = new GameObject("SorotDepan");
                go.transform.SetParent(visual, false);
                go.transform.localPosition =
                    new Vector3(sx, 0.85f, b.max.z - visual.position.z + 0.1f);
                go.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
                var light = go.AddComponent<Light>();
                light.type = LightType.Spot;
                light.color = new Color(1f, 0.92f, 0.72f);
                light.intensity = 10f;
                light.range = 9f;
                light.spotAngle = 42f;
                light.shadows = LightShadows.None;
                lights.Add(light);
            }
        }
        courier.headlights = lights.ToArray();

        // Lampu rem merah di buritan.
        var brakeRenderers = new List<Renderer>();
        foreach (Transform t in visual.GetComponentsInChildren<Transform>(true))
            if (t.name == "LampuRem")
                brakeRenderers.Add(t.GetComponent<Renderer>());
        if (brakeRenderers.Count == 0)
        {
            Bounds b = BuildingKit.Measure(visual.gameObject);
            foreach (float sx in new[] { -0.68f, 0.68f })
            {
                var lamp = BuildingKit.Box(visual, "LampuRem",
                    new Vector3(sx, 0.82f, b.min.z - visual.position.z - 0.04f),
                    new Vector3(0.42f, 0.3f, 0.12f), BuildingKit.Red);
                brakeRenderers.Add(lamp.GetComponent<Renderer>());
            }
        }
        courier.brakeLightRenderers = brakeRenderers.ToArray();
        courier.brakeLightOn = BuildingKit.Mat("LampuRemNyala",
            new Color(1f, 0.12f, 0.08f), 0f, 0.5f,
            new Color(3.2f, 0.25f, 0.15f));
        courier.brakeLightOff = BuildingKit.Mat("LampuRemMati",
            new Color(0.45f, 0.08f, 0.07f), 0f, 0.4f);

        // Debu gurun: partikel pasir lebih besar & menyebar ke belakang.
        if (courier.dust != null)
        {
            var main = courier.dust.main;
            main.startLifetime = 1.15f;
            main.startSpeed = 2.6f;
            main.startSize = 1.15f;
            main.startColor = new Color(0.85f, 0.68f, 0.45f, 0.42f);
            main.maxParticles = 420;
            var shape = courier.dust.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 26f;
            shape.radius = 0.55f;
        }

        PrefabUtility.SaveAsPrefabAsset(contents, path);
        PrefabUtility.UnloadPrefabContents(contents);
        return pivots.Count == 4 && lights.Count == 2 &&
               brakeRenderers.Count == 2;
    }

    // ------------------------------------------------------------ 5 tombol TRUCK
    static bool AddTruckButton()
    {
        var canvas = Object.FindFirstObjectByType<Canvas>();
        var fleet = Object.FindFirstObjectByType<CourierFleet>();
        if (canvas == null || fleet == null) return false;
        Transform existing = canvas.transform.Find("TombolTruck");
        Button button;
        if (existing != null) button = existing.GetComponent<Button>();
        else
        {
            button = MakeToolbarButton(canvas.transform, "TombolTruck",
                                       "TRUCK ($300)",
                                       new Color(0.85f, 0.45f, 0.12f),
                                       new Vector2(320f, 64f));
            UnityEventTools.AddVoidPersistentListener(
                button.onClick, fleet.BuyTruckButton);
        }
        return button != null;
    }

    public static Button MakeToolbarButton(Transform parent, string name,
                                           string label, Color color,
                                           Vector2 anchoredPos)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image),
                                typeof(Button));
        go.transform.SetParent(parent, false);
        var rect = go.GetComponent<RectTransform>();
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = new Vector2(230f, 64f);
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
        text.fontSize = 27;
        text.fontStyle = FontStyle.Bold;
        text.alignment = TextAnchor.MiddleCenter;
        text.color = Color.white;
        return go.GetComponent<Button>();
    }
}
