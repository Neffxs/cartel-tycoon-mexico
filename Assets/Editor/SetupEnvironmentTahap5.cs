using System.Collections.Generic;
using System.IO;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using GameTycoon.Camera;
using GameTycoon.UI;

/// <summary>
/// TAHAP 5: lingkungan peta 120x120 Meksiko utara (Sinaloa) dataran tinggi kering.
/// Aditif di atas scene Tahap 1-4 (tidak menjalankan ulang SetupTycoonScene):
/// terrain gurun prosedural (mesh + tekstur cat), zona tengah datar 50x50 dengan
/// grid 2x2 tetap selaras, mesa batu merah-coklat, canyon barat, highway selatan,
/// airstrip timur, pagar perbatasan, scatter kaktus/batu/semak/palem KETAT di luar
/// zona playable, cahaya sore hangat, fog berdebu, URP Post (Bloom/ACES/grading).
/// NavMesh di-rebake hanya volume playable 52x52.
/// Batchmode: -executeMethod SetupEnvironmentTahap5.Run
/// </summary>
public static class SetupEnvironmentTahap5
{
    const string ScenePath = "Assets/Scenes/Main.unity";
    const string EnvDir = "Assets/_Project/Environment";
    const string MatDir = "Assets/_Project/Materials";
    const float MapHalf = 60f;        // peta 120x120
    const float FlatHalf = 27f;       // datar penuh sampai sini (grid 50x50 di +-25)
    const float ScatterMin = 29f;     // scatter hanya di luar kotak +-29

    static readonly List<Vector4> Mesas = new List<Vector4>(); // x,z,radius,tinggi

    [MenuItem("GameTycoon/Setup Environment Tahap 5")]
    public static void Run()
    {
        Random.InitState(20261224);
        Directory.CreateDirectory(EnvDir);
        EditorSceneManager.OpenScene(ScenePath);

        // Bersihkan hasil Tahap 5 sebelumnya (idempoten, bisa diulang).
        foreach (string n in new[] { "Environment_Tahap5", "GridPad", "Global Volume - Meksiko Sore" })
        {
            var old = GameObject.Find(n);
            if (old != null) Object.DestroyImmediate(old);
        }

        var env = new GameObject("Environment_Tahap5");
        var mesasRoot = Child(env.transform, "Mesas");
        var roadsRoot = Child(env.transform, "Roads");
        var scatterRoot = Child(env.transform, "Scatter");
        var propsRoot = Child(env.transform, "Props");

        // ---------------------------------------------------------- terrain
        Mesh terrainMesh = BuildTerrainMesh();
        SaveMeshAsset(terrainMesh, EnvDir + "/TerrainMeksiko.asset");
        Texture2D terrainTex = PaintTerrainTexture();
        Material terrainMat = MakeMaterial("Env_TerrainGurun", terrainTex, Color.white, Vector2.one);

        var ground = GameObject.Find("Ground");
        if (ground == null) { Debug.LogError("TAHAP5_GAGAL Ground tidak ditemukan"); return; }
        ground.transform.position = Vector3.zero;
        ground.transform.rotation = Quaternion.identity;
        ground.transform.localScale = Vector3.one;
        ground.GetComponent<MeshFilter>().sharedMesh = terrainMesh;
        ground.GetComponent<Renderer>().sharedMaterial = terrainMat;
        var groundCol = ground.GetComponent<MeshCollider>();
        if (groundCol != null) groundCol.sharedMesh = terrainMesh;

        // ------------------------------------------- pad grid 50x50 (zona bangun)
        Material padMat = MakeMaterial("Env_PadGrid", PaintGridPadTexture(), Color.white, Vector2.one);
        var pad = GameObject.CreatePrimitive(PrimitiveType.Plane);
        pad.name = "GridPad";
        pad.transform.position = new Vector3(0f, 0.03f, 0f);
        pad.transform.localScale = new Vector3(5f, 1f, 5f); // 50x50, sel 2 unit
        pad.GetComponent<Renderer>().sharedMaterial = padMat;
        Object.DestroyImmediate(pad.GetComponent<Collider>());

        // ---------------------------------------------------------- mesa & spire
        Material mesaMat = MakeMaterial("Env_MesaBatu", PaintStrataTexture(), Color.white, new Vector2(3f, 1f));
        Mesas.Clear();
        // x, z, radius, tinggi — semua jauh di luar zona playable.
        float[][] mesaDefs =
        {
            new[] { -48f,  44f, 17f, 13f },  // barat laut besar
            new[] {  -8f,  56f, 20f, 15f },  // utara tengah (latar)
            new[] {  34f,  52f, 15f, 11f },  // timur laut
            new[] { -56f,   6f, 13f, 10f },  // barat (seberang canyon)
            new[] {  57f, -14f, 12f,  9f },  // timur
            new[] { -52f, -52f, 15f, 11f },  // barat daya
            new[] {  54f, -52f, 16f, 12f },  // tenggara
            new[] {  12f, -58f, 18f, 10f },  // selatan (seberang highway)
        };
        foreach (float[] d in mesaDefs)
        {
            Mesas.Add(new Vector4(d[0], d[1], d[2], d[3]));
            var mesa = new GameObject("Mesa_" + (int)d[0] + "_" + (int)d[1]);
            mesa.transform.SetParent(mesasRoot, false);
            mesa.transform.position = new Vector3(d[0], HeightAt(d[0], d[1]) - 1.5f, d[1]);
            mesa.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            var mf = mesa.AddComponent<MeshFilter>();
            mf.sharedMesh = BuildMesaMesh(d[2], d[3], Random.Range(0f, 100f));
            var mr = mesa.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mesaMat;
            mr.shadowCastingMode = ShadowCastingMode.On;
        }
        // Spire batu ramping dekat canyon.
        foreach (float[] d in new[] { new[] { -36f, 30f, 3.2f, 9f }, new[] { -35f, -26f, 2.6f, 7f }, new[] { 36f, 34f, 2.8f, 8f } })
        {
            Mesas.Add(new Vector4(d[0], d[1], d[2] + 1f, d[3]));
            var spire = new GameObject("Spire_" + (int)d[0] + "_" + (int)d[1]);
            spire.transform.SetParent(mesasRoot, false);
            spire.transform.position = new Vector3(d[0], HeightAt(d[0], d[1]) - 1f, d[1]);
            spire.AddComponent<MeshFilter>().sharedMesh = BuildMesaMesh(d[2], d[3], Random.Range(0f, 100f));
            var mr = spire.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mesaMat;
            mr.shadowCastingMode = ShadowCastingMode.On;
        }

        // ---------------------------------------------------------- jalan & airstrip
        Material asphaltMat = MakeMaterial("Env_Highway", PaintHighwayTexture(), Color.white, new Vector2(14f, 1f));
        AddPlane(roadsRoot, "HighwaySelatan", new Vector3(0f, 0.07f, -40f),
                 new Vector3(12f, 1f, 0.7f), asphaltMat); // 120 x 7
        Material stripMat = MakeMaterial("Env_Airstrip", PaintAirstripTexture(), Color.white, Vector2.one);
        AddPlane(roadsRoot, "AirstripTimur", new Vector3(44f, 0.07f, 6f),
                 new Vector3(0.8f, 1f, 8.4f), stripMat); // 8 x 84
        Material dirtMat = MakeMaterial("Env_JalanTanah", null, new Color(0.62f, 0.47f, 0.30f), Vector2.one);
        AddPlane(roadsRoot, "JalanTanahSelatan", new Vector3(0f, 0.05f, -32.5f),
                 new Vector3(0.45f, 1f, 1.6f), dirtMat); // grid -> highway
        AddPlane(roadsRoot, "JalanTanahTimur", new Vector3(34.5f, 0.05f, 6f),
                 new Vector3(2.0f, 1f, 0.45f), dirtMat); // grid -> airstrip

        // ---------------------------------------------------------- props perbatasan
        Material postMat = MakeMaterial("Env_TiangPagar", null, new Color(0.35f, 0.30f, 0.27f), Vector2.one);
        Material woodMat = MakeMaterial("Env_KayuMenara", null, new Color(0.45f, 0.32f, 0.20f), Vector2.one);
        Material roofMat = MakeMaterial("Env_AtapMerah", null, new Color(0.62f, 0.26f, 0.18f), Vector2.one);

        // Pagar perbatasan sepanjang sisi selatan highway (z=-45, koridor datar).
        var fence = Child(propsRoot, "PagarPerbatasan");
        for (float x = -58f; x <= 58f; x += 4f)
        {
            if (Mathf.Abs(x) < 3f) continue; // celah gerbang di jalan tanah
            AddBox(fence, "Tiang", new Vector3(x, 1.1f, -45f), new Vector3(0.14f, 2.2f, 0.14f), postMat);
        }
        foreach (float y in new[] { 1.15f, 1.95f })
        {
            AddBox(fence, "KawatKiri", new Vector3(-30.5f, y, -45f), new Vector3(55f, 0.035f, 0.035f), postMat);
            AddBox(fence, "KawatKanan", new Vector3(30.5f, y, -45f), new Vector3(55f, 0.035f, 0.035f), postMat);
        }

        // Menara pengawas dekat gerbang.
        var tower = Child(propsRoot, "MenaraPengawas");
        tower.position = new Vector3(7f, 0f, -46.5f);
        foreach (Vector2 c in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(-1, 1), new Vector2(1, 1) })
        {
            var leg = AddBox(tower, "Kaki", new Vector3(c.x * 1.1f, 2.6f, c.y * 1.1f),
                             new Vector3(0.22f, 5.4f, 0.22f), woodMat);
            leg.transform.rotation = Quaternion.Euler(c.y * 7f, 0f, -c.x * 7f);
        }
        AddBox(tower, "Kabin", new Vector3(0f, 6.1f, 0f), new Vector3(3.2f, 2.1f, 3.2f), woodMat);
        AddBox(tower, "Atap", new Vector3(0f, 7.45f, 0f), new Vector3(3.9f, 0.35f, 3.9f), roofMat);

        // Windsock di airstrip.
        var sock = Child(propsRoot, "Windsock");
        sock.position = new Vector3(38.5f, 0f, -24f);
        AddBox(sock, "Tiang", new Vector3(0f, 2.2f, 0f), new Vector3(0.12f, 4.4f, 0.12f), postMat);
        Material orangeMat = MakeMaterial("Env_Oranye", null, new Color(0.95f, 0.45f, 0.12f), Vector2.one);
        var cone = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        cone.name = "Kerucut";
        cone.transform.SetParent(sock, false);
        cone.transform.localPosition = new Vector3(1.0f, 4.25f, 0f);
        cone.transform.localRotation = Quaternion.Euler(0f, 0f, 82f);
        cone.transform.localScale = new Vector3(0.55f, 1.0f, 0.55f);
        cone.GetComponent<Renderer>().sharedMaterial = orangeMat;
        Object.DestroyImmediate(cone.GetComponent<Collider>());

        // Aset eksternal sebagai dressing (semua di luar zona playable).
        PlaceAsset(propsRoot, "airplane", new Vector3(44f, 0.07f, 22f), 6f, 178f);
        PlaceAsset(propsRoot, "pickup", new Vector3(-16f, 0.07f, -38.4f), 2.3f, 90f);
        PlaceAsset(propsRoot, "suv", new Vector3(20f, 0.07f, -41.6f), 2.3f, -90f);
        PlaceAsset(propsRoot, "house", new Vector3(-35f, HeightAt(-35f, -31f), -31f), 3.2f, 25f);
        PlaceAsset(propsRoot, "house", new Vector3(-41f, HeightAt(-41f, -29f), -29f), 2.7f, -15f);

        // ---------------------------------------------------------- scatter
        int cactus = ScatterPrefab(scatterRoot, "cactus", 75, 0.8f, 1.8f, 0f);
        int rocks = ScatterPrefab(scatterRoot, "rock", 65, 0.6f, 2.1f, 0.18f);
        int shrubs = ScatterShrubs(scatterRoot, 140);
        int palms = ScatterPalms(scatterRoot);

        // ---------------------------------------------------------- cahaya & atmosfer
        var lightGo = GameObject.Find("Directional Light");
        var light = lightGo.GetComponent<Light>();
        light.color = new Color(1f, 0.80f, 0.58f);       // sore Meksiko hangat
        light.intensity = 1.75f;
        light.shadows = LightShadows.Soft;
        light.shadowStrength = 0.88f;
        light.shadowBias = 0.04f;
        light.shadowNormalBias = 0.35f;
        lightGo.transform.rotation = Quaternion.Euler(36f, -52f, 0f); // matahari rendah barat

        Material skyMat = MakeSkyboxMaterial();
        RenderSettings.skybox = skyMat;
        RenderSettings.sun = light;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.40f, 0.50f, 0.68f);
        RenderSettings.ambientEquatorColor = new Color(0.70f, 0.56f, 0.42f);
        RenderSettings.ambientGroundColor = new Color(0.42f, 0.30f, 0.20f);
        RenderSettings.reflectionIntensity = 0.45f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.93f, 0.77f, 0.57f); // debu hangat
        RenderSettings.fogStartDistance = 85f;
        RenderSettings.fogEndDistance = 260f;

        // ---------------------------------------------------------- kamera & post
        var camGo = GameObject.Find("Main Camera");
        var cam = camGo.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.backgroundColor = new Color(0.93f, 0.77f, 0.57f);
        cam.farClipPlane = 500f;
        var iso = camGo.GetComponent<MobileIsometricCamera>();
        iso.panLimit = 42f;   // bisa menjelajah peta 120x120
        iso.maxZoom = 82f;
        iso.zoom = 34f;
        var camData = cam.GetUniversalAdditionalCameraData();
        camData.renderPostProcessing = true;
        camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        camData.renderShadows = true;

        var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(
            "Assets/Settings/URP-Pipeline.asset");
        if (pipeline != null)
        {
            pipeline.shadowDistance = 190f;
            pipeline.shadowCascadeCount = 4;
            EditorUtility.SetDirty(pipeline);
        }

        VolumeProfile profile = BuildVolumeProfile();
        var volumeGo = new GameObject("Global Volume - Meksiko Sore");
        var volume = volumeGo.AddComponent<Volume>();
        volume.isGlobal = true;
        volume.priority = 1f;
        volume.weight = 1f;
        volume.sharedProfile = profile;

        // Bar heat: Image Filled butuh sprite agar fillAmount bekerja
        // (tanpa sprite bar selalu penuh — bug lama Tahap 3).
        var hud = Object.FindFirstObjectByType<TycoonHUDManager>();
        if (hud != null && hud.heatFill != null)
        {
            string spritePath = MatDir + "/Env_Putih.png";
            if (!File.Exists(spritePath))
            {
                var white = new Texture2D(4, 4, TextureFormat.RGB24, false);
                var px = new Color[16];
                for (int i = 0; i < px.Length; i++) px[i] = Color.white;
                white.SetPixels(px); white.Apply();
                File.WriteAllBytes(spritePath, white.EncodeToPNG());
                Object.DestroyImmediate(white);
                AssetDatabase.ImportAsset(spritePath);
                var imp = (TextureImporter)AssetImporter.GetAtPath(spritePath);
                imp.textureType = TextureImporterType.Sprite;
                imp.SaveAndReimport();
            }
            hud.heatFill.sprite = AssetDatabase.LoadAssetAtPath<Sprite>(spritePath);
            hud.heatFill.type = UnityEngine.UI.Image.Type.Filled;
            hud.heatFill.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
            hud.heatFill.fillOrigin = 0;
        }

        // ---------------------------------------------------------- NavMesh playable saja
        var surface = ground.GetComponent<NavMeshSurface>();
        if (surface == null) surface = ground.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Volume;
        surface.center = new Vector3(0f, 1f, 0f);
        surface.size = new Vector3(52f, 6f, 52f);
        surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
        surface.BuildNavMesh();

        // ---------------------------------------------------------- verifikasi & simpan
        if (surface.navMeshData != null) NavMesh.AddNavMeshData(surface.navMeshData);
        var path = new NavMeshPath();
        bool pathOk = NavMesh.CalculatePath(new Vector3(-20f, 0f, -20f),
                                            new Vector3(20f, 0f, 20f),
                                            NavMesh.AllAreas, path);
        bool sampleOk = NavMesh.SamplePosition(new Vector3(0f, 0f, 0f),
                                               out NavMeshHit hit, 2f, NavMesh.AllAreas);

        float minScatter = float.MaxValue;
        foreach (Transform t in scatterRoot.GetComponentsInChildren<Transform>())
        {
            if (t == scatterRoot) continue;
            float cheb = Mathf.Max(Mathf.Abs(t.position.x), Mathf.Abs(t.position.z));
            if (cheb < minScatter) minScatter = cheb;
        }

        EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());
        bool saved = EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log("TAHAP5_OK saved=" + saved +
                  " terrain=120x120 cactus=" + cactus + " rocks=" + rocks +
                  " shrubs=" + shrubs + " palms=" + palms +
                  " mesas=" + mesaDefs.Length +
                  " minScatterCheb=" + minScatter.ToString("F1") +
                  " navData=" + (surface.navMeshData != null) +
                  " pathOk=" + pathOk + " pathStatus=" + path.status +
                  " corners=" + path.corners.Length +
                  " sampleOk=" + sampleOk + " sampleY=" + hit.position.y.ToString("F2") +
                  " fog=" + RenderSettings.fog + " post=" + camData.renderPostProcessing);
    }

    // ================================================================ ketinggian
    /// <summary>Ketinggian terrain: datar di zona bangun, bukit/mesa rim di luar,
    /// canyon barat, koridor highway & airstrip diratakan.</summary>
    public static float HeightAt(float x, float z)
    {
        float cheb = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
        float outside = SmoothStep(FlatHalf, 42f, cheb);
        float dunes = (Mathf.PerlinNoise(x * 0.045f + 13.7f, z * 0.045f + 7.3f) - 0.5f) * 3.4f
                    + (Mathf.PerlinNoise(x * 0.16f + 3.1f, z * 0.16f + 9.4f) - 0.5f) * 0.8f;
        float rim = SmoothStep(44f, MapHalf, cheb) *
                    (2.2f + Mathf.PerlinNoise(x * 0.03f + 21f, z * 0.03f + 5f) * 3.2f);
        float northRise = SmoothStep(30f, MapHalf, z) * 2.4f;
        float h = (dunes + rim + northRise) * outside;

        // Canyon/arroyo berkelok di barat (x sekitar -44), dasar di bawah dataran.
        float xc = -44f + Mathf.Sin(z * 0.055f) * 5f;
        float canyonFade = SmoothStep(-58f, -44f, z) * (1f - SmoothStep(28f, 42f, z));
        float dCanyon = (x - xc) / 4.6f;
        h -= 3.6f * Mathf.Exp(-dCanyon * dCanyon) * canyonFade * outside;
        // Dinding canyon terangkat di kedua sisi.
        float dWall = (Mathf.Abs(x - xc) - 7f) / 3.5f;
        h += 1.1f * Mathf.Exp(-dWall * dWall) * canyonFade * outside;

        // Koridor highway selatan (z=-40) diratakan.
        float highwayFlat = SmoothStep(4.6f, 10f, Mathf.Abs(z + 40f));
        h *= highwayFlat;
        // Koridor airstrip timur (x=44, z -36..48) diratakan.
        float stripZ = SmoothStep(-44f, -34f, z) * (1f - SmoothStep(46f, 56f, z));
        float stripFlat = Mathf.Lerp(1f, SmoothStep(5.6f, 11f, Mathf.Abs(x - 44f)), stripZ);
        h *= stripFlat;
        return h;
    }

    static float SmoothStep(float a, float b, float v)
    {
        float t = Mathf.Clamp01((v - a) / (b - a));
        return t * t * (3f - 2f * t);
    }

    // ================================================================ mesh
    static Mesh BuildTerrainMesh()
    {
        const float step = 1.5f;
        int n = Mathf.RoundToInt(MapHalf * 2f / step) + 1; // 81
        var verts = new Vector3[n * n];
        var uvs = new Vector2[n * n];
        for (int j = 0; j < n; j++)
        for (int i = 0; i < n; i++)
        {
            float x = -MapHalf + i * step;
            float z = -MapHalf + j * step;
            verts[j * n + i] = new Vector3(x, HeightAt(x, z), z);
            uvs[j * n + i] = new Vector2((x + MapHalf) / (MapHalf * 2f),
                                         (z + MapHalf) / (MapHalf * 2f));
        }
        var tris = new List<int>((n - 1) * (n - 1) * 6);
        for (int j = 0; j < n - 1; j++)
        for (int i = 0; i < n - 1; i++)
        {
            int a = j * n + i, b = a + 1, c = a + n, d = c + 1;
            tris.Add(a); tris.Add(c); tris.Add(b);
            tris.Add(b); tris.Add(c); tris.Add(d);
        }
        var mesh = new Mesh { name = "TerrainMeksiko" };
        mesh.vertices = verts;
        mesh.uv = uvs;
        mesh.triangles = tris.ToArray();
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>Mesa frustum berundak (talus -> dinding -> puncak rata), flat-shaded.</summary>
    static Mesh BuildMesaMesh(float radius, float height, float seed)
    {
        const int seg = 16;
        // profil: (faktor radius, faktor tinggi)
        float[][] profile =
        {
            new[] { 1.18f, 0f }, new[] { 1.02f, 0.22f }, new[] { 0.94f, 0.55f },
            new[] { 0.90f, 0.82f }, new[] { 0.86f, 1f },
        };
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();

        Vector3 RingPoint(int ring, int i)
        {
            float ang = i / (float)seg * Mathf.PI * 2f;
            float wobble = 0.82f + Mathf.PerlinNoise(
                Mathf.Cos(ang) * 1.6f + seed, Mathf.Sin(ang) * 1.6f + seed) * 0.42f;
            float r = radius * profile[ring][0] * wobble;
            return new Vector3(Mathf.Cos(ang) * r,
                               height * profile[ring][1], Mathf.Sin(ang) * r);
        }

        for (int ring = 0; ring < profile.Length - 1; ring++)
        for (int i = 0; i < seg; i++)
        {
            Vector3 a = RingPoint(ring, i), b = RingPoint(ring, i + 1);
            Vector3 c = RingPoint(ring + 1, i), d = RingPoint(ring + 1, i + 1);
            float u0 = i / (float)seg, u1 = (i + 1) / (float)seg;
            AddQuad(verts, uvs, tris, a, b, c, d,
                    new Vector2(u0, profile[ring][1]), new Vector2(u1, profile[ring][1]),
                    new Vector2(u0, profile[ring + 1][1]), new Vector2(u1, profile[ring + 1][1]));
        }
        // Puncak rata (kipas segitiga ke tengah).
        int top = profile.Length - 1;
        for (int i = 0; i < seg; i++)
        {
            Vector3 a = RingPoint(top, i), b = RingPoint(top, i + 1);
            var center = new Vector3(0f, height, 0f);
            int s = verts.Count;
            verts.Add(a); verts.Add(b); verts.Add(center);
            uvs.Add(new Vector2(a.x / radius * 0.25f + 0.5f, 1f));
            uvs.Add(new Vector2(b.x / radius * 0.25f + 0.5f, 1f));
            uvs.Add(new Vector2(0.5f, 1f));
            tris.Add(s); tris.Add(s + 2); tris.Add(s + 1);
        }
        var mesh = new Mesh { name = "Mesa" };
        mesh.vertices = verts.ToArray();
        mesh.uv = uvs.ToArray();
        mesh.triangles = tris.ToArray();
        mesh.RecalculateNormals(); // vertex tak berbagi -> flat shading
        mesh.RecalculateBounds();
        return mesh;
    }

    static void AddQuad(List<Vector3> verts, List<Vector2> uvs, List<int> tris,
                        Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                        Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud)
    {
        int s = verts.Count;
        verts.Add(a); verts.Add(b); verts.Add(c); verts.Add(d);
        uvs.Add(ua); uvs.Add(ub); uvs.Add(uc); uvs.Add(ud);
        tris.Add(s); tris.Add(s + 2); tris.Add(s + 1);
        tris.Add(s + 1); tris.Add(s + 2); tris.Add(s + 3);
    }

    // ================================================================ tekstur
    static Texture2D PaintTerrainTexture()
    {
        const int size = 1024;
        var pixels = new Color[size * size];
        var lightSand = new Color(0.76f, 0.55f, 0.34f);
        var deepSand = new Color(0.61f, 0.41f, 0.24f);
        var scrub = new Color(0.47f, 0.46f, 0.27f);
        var rockRed = new Color(0.56f, 0.34f, 0.23f);
        var canyonFloor = new Color(0.60f, 0.40f, 0.26f);
        for (int py = 0; py < size; py++)
        for (int px = 0; px < size; px++)
        {
            float x = px / (float)size * MapHalf * 2f - MapHalf;
            float z = py / (float)size * MapHalf * 2f - MapHalf;
            float h = HeightAt(x, z);
            float n1 = Mathf.PerlinNoise(x * 0.06f + 40f, z * 0.06f + 40f);
            float n2 = Mathf.PerlinNoise(x * 0.35f + 80f, z * 0.35f + 80f);
            Color col = Color.Lerp(deepSand, lightSand, n1);
            // Bercak semak kering di luar zona bangun.
            float cheb = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
            if (cheb > FlatHalf && n2 > 0.62f)
                col = Color.Lerp(col, scrub, Mathf.Clamp01((n2 - 0.62f) * 2.2f) * 0.65f);
            // Tanah tinggi & dinding canyon kemerahan; dasar canyon lebih gelap.
            if (h > 2.6f) col = Color.Lerp(col, rockRed, Mathf.Clamp01((h - 2.6f) / 4f) * 0.7f);
            if (h < -0.6f) col = Color.Lerp(col, canyonFloor, Mathf.Clamp01((-h - 0.6f) / 3f) * 0.8f);
            // Speckle pasir/kerikil deterministik.
            float hash = Frac(Mathf.Sin(px * 12.9898f + py * 78.233f) * 43758.5453f);
            float speck = 0.92f + hash * 0.16f;
            pixels[py * size + px] = new Color(col.r * speck, col.g * speck, col.b * speck);
        }
        return SaveTexture("Env_TerrainGurun.png", size, size, pixels);
    }

    static Texture2D PaintGridPadTexture()
    {
        const int size = 1024, cells = 25; // sel 2 unit di pad 50x50
        float cell = size / (float)cells;
        var pixels = new Color[size * size];
        var a = new Color(0.72f, 0.53f, 0.34f);   // tanah padat ochre
        var b = new Color(0.67f, 0.49f, 0.31f);
        var line = new Color(0.45f, 0.31f, 0.18f);
        for (int py = 0; py < size; py++)
        for (int px = 0; px < size; px++)
        {
            bool onLine = px % cell < 2.5f || py % cell < 2.5f;
            bool checker = ((int)(px / cell) + (int)(py / cell)) % 2 == 0;
            Color col = onLine ? line : (checker ? a : b);
            float hash = Frac(Mathf.Sin(px * 12.9898f + py * 78.233f) * 43758.5453f);
            float speck = 0.94f + hash * 0.12f;
            pixels[py * size + px] = new Color(col.r * speck, col.g * speck, col.b * speck);
        }
        return SaveTexture("Env_PadGrid.png", size, size, pixels);
    }

    static Texture2D PaintHighwayTexture()
    {
        const int w = 256, h = 128;
        var pixels = new Color[w * h];
        var asphalt = new Color(0.23f, 0.22f, 0.21f);
        var shoulder = new Color(0.55f, 0.44f, 0.31f);
        for (int py = 0; py < h; py++)
        for (int px = 0; px < w; px++)
        {
            float v = py / (float)h;
            Color col = (v < 0.06f || v > 0.94f) ? shoulder : asphalt;
            if (Mathf.Abs(v - 0.12f) < 0.018f || Mathf.Abs(v - 0.88f) < 0.018f)
                col = new Color(0.92f, 0.90f, 0.85f);                 // garis tepi
            if (Mathf.Abs(v - 0.5f) < 0.022f && px % 128 < 64)
                col = new Color(0.95f, 0.78f, 0.25f);                 // marka tengah kuning
            float hash = Frac(Mathf.Sin(px * 12.9898f + py * 78.233f) * 43758.5453f);
            float speck = 0.9f + hash * 0.2f;
            pixels[py * w + px] = new Color(col.r * speck, col.g * speck, col.b * speck);
        }
        return SaveTexture("Env_Highway.png", w, h, pixels);
    }

    static Texture2D PaintAirstripTexture()
    {
        const int w = 128, h = 1024;
        var pixels = new Color[w * h];
        var strip = new Color(0.30f, 0.29f, 0.28f);
        var white = new Color(0.93f, 0.92f, 0.88f);
        for (int py = 0; py < h; py++)
        for (int px = 0; px < w; px++)
        {
            float u = px / (float)w, v = py / (float)h;
            Color col = strip;
            if (u < 0.045f || u > 0.955f) col = white;                       // garis tepi
            if (Mathf.Abs(u - 0.5f) < 0.035f && py % 96 < 52) col = white;  // centerline
            bool threshold = v < 0.045f || v > 0.955f;                       // piano keys
            if (threshold && (int)(u * 8f) % 2 == 0 && u > 0.12f && u < 0.88f) col = white;
            float hash = Frac(Mathf.Sin(px * 12.9898f + py * 78.233f) * 43758.5453f);
            float speck = 0.9f + hash * 0.2f;
            pixels[py * w + px] = new Color(col.r * speck, col.g * speck, col.b * speck);
        }
        return SaveTexture("Env_Airstrip.png", w, h, pixels);
    }

    static Texture2D PaintStrataTexture()
    {
        const int w = 256, h = 256;
        var pixels = new Color[w * h];
        Color[] bands =
        {
            new Color(0.62f, 0.38f, 0.26f), new Color(0.72f, 0.48f, 0.32f),
            new Color(0.54f, 0.32f, 0.22f), new Color(0.78f, 0.58f, 0.40f),
            new Color(0.66f, 0.42f, 0.28f), new Color(0.58f, 0.35f, 0.24f),
        };
        for (int py = 0; py < h; py++)
        for (int px = 0; px < w; px++)
        {
            float v = py / (float)h;
            float wob = Mathf.PerlinNoise(px * 0.05f, py * 0.008f) * 0.05f;
            int band = Mathf.Clamp((int)((v + wob) * bands.Length), 0, bands.Length - 1);
            Color col = bands[band];
            float hash = Frac(Mathf.Sin(px * 12.9898f + py * 78.233f) * 43758.5453f);
            float speck = 0.88f + hash * 0.24f;
            pixels[py * w + px] = new Color(col.r * speck, col.g * speck, col.b * speck);
        }
        return SaveTexture("Env_MesaBatu.png", w, h, pixels);
    }

    static float Frac(float v) => v - Mathf.Floor(v);

    static Texture2D SaveTexture(string fileName, int w, int h, Color[] pixels)
    {
        var tex = new Texture2D(w, h, TextureFormat.RGB24, true);
        tex.SetPixels(pixels);
        tex.Apply();
        string path = MatDir + "/" + fileName;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
        Object.DestroyImmediate(tex);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // ================================================================ scatter
    static bool ScatterSpotOk(float x, float z)
    {
        float cheb = Mathf.Max(Mathf.Abs(x), Mathf.Abs(z));
        if (cheb < ScatterMin || cheb > MapHalf - 1.5f) return false;   // ketat luar playable
        if (Mathf.Abs(z + 40f) < 6.5f) return false;                    // highway
        if (Mathf.Abs(x - 44f) < 7.5f && z > -40f && z < 52f) return false; // airstrip
        if (Mathf.Abs(x) < 4f && z < -24f && z > -46f) return false;    // jalan tanah selatan
        if (Mathf.Abs(z - 6f) < 4f && x > 24f && x < 46f) return false; // jalan tanah timur
        if (x < -27f && x > -47f && z < -24f && z > -37f) return false; // kampung rumah
        foreach (Vector4 m in Mesas)
        {
            float dx = x - m.x, dz = z - m.y;
            if (dx * dx + dz * dz < (m.z * 1.05f) * (m.z * 1.05f)) return false;
        }
        return true;
    }

    static int ScatterPrefab(Transform root, string asset, int count,
                             float scaleMin, float scaleMax, float sink)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/ExternalAssets/Normalized/" + asset + "_Normalized.prefab");
        if (prefab == null) { Debug.LogWarning("TAHAP5 aset hilang: " + asset); return 0; }
        int placed = 0, tries = 0;
        while (placed < count && tries < count * 40)
        {
            tries++;
            float x = Random.Range(-MapHalf + 2f, MapHalf - 2f);
            float z = Random.Range(-MapHalf + 2f, MapHalf - 2f);
            if (!ScatterSpotOk(x, z)) continue;
            float slope = Mathf.Abs(HeightAt(x + 1f, z) - HeightAt(x - 1f, z));
            if (slope > 1.6f) continue;
            float s = Random.Range(scaleMin, scaleMax);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = asset + "_scatter";
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(x, HeightAt(x, z) - sink * s, z);
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            go.transform.localScale = Vector3.one * s;
            StripColliders(go);
            placed++;
        }
        return placed;
    }

    static int ScatterShrubs(Transform root, int count)
    {
        Material shrubMat = MakeMaterial("Env_SemakKering", null,
            new Color(0.42f, 0.44f, 0.25f), Vector2.one);
        int placed = 0, tries = 0;
        while (placed < count && tries < count * 40)
        {
            tries++;
            float x = Random.Range(-MapHalf + 2f, MapHalf - 2f);
            float z = Random.Range(-MapHalf + 2f, MapHalf - 2f);
            if (!ScatterSpotOk(x, z)) continue;
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "SemakKering";
            go.transform.SetParent(root, false);
            float s = Random.Range(0.7f, 1.7f);
            go.transform.position = new Vector3(x, HeightAt(x, z) + 0.18f * s, z);
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            go.transform.localScale = new Vector3(s, s * 0.45f, s * Random.Range(0.7f, 1f));
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = shrubMat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            placed++;
        }
        return placed;
    }

    static int ScatterPalms(Transform root)
    {
        // Palem hanya di titik "oasis": dekat kampung & ujung selatan airstrip.
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/ExternalAssets/Normalized/palm_Normalized.prefab");
        if (prefab == null) return 0;
        Vector2[] spots =
        {
            new Vector2(-32f, -20f), new Vector2(-46f, -18f), new Vector2(-31f, 20f),
            new Vector2(35f, -28f), new Vector2(53f, -32f), new Vector2(35f, 42f),
            new Vector2(-30f, 33f), new Vector2(31f, -33f), new Vector2(30f, 34f),
        };
        int placed = 0;
        foreach (Vector2 spot in spots)
        {
            if (!ScatterSpotOk(spot.x, spot.y)) continue;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            go.name = "palm_oasis";
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(spot.x, HeightAt(spot.x, spot.y), spot.y);
            go.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            go.transform.localScale = Vector3.one * Random.Range(1.6f, 2.2f);
            StripColliders(go);
            placed++;
        }
        return placed;
    }

    // ================================================================ post & sky
    static VolumeProfile BuildVolumeProfile()
    {
        string path = EnvDir + "/MeksikoSoreVolumeProfile.asset";
        AssetDatabase.DeleteAsset(path);
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, path);

        var bloom = profile.Add<Bloom>(true);
        bloom.threshold.Override(0.82f);
        bloom.intensity.Override(0.38f);
        bloom.scatter.Override(0.62f);

        var tonemap = profile.Add<Tonemapping>(true);
        tonemap.mode.Override(TonemappingMode.ACES);

        var color = profile.Add<ColorAdjustments>(true);
        color.postExposure.Override(-0.12f);
        color.contrast.Override(9f);
        color.saturation.Override(7f);
        color.colorFilter.Override(new Color(1f, 0.93f, 0.84f));

        var whiteBalance = profile.Add<WhiteBalance>(true);
        whiteBalance.temperature.Override(14f);
        whiteBalance.tint.Override(-4f);

        var vignette = profile.Add<Vignette>(true);
        vignette.intensity.Override(0.20f);
        vignette.smoothness.Override(0.55f);

        EditorUtility.SetDirty(profile);
        AssetDatabase.SaveAssets();
        return profile;
    }

    static Material MakeSkyboxMaterial()
    {
        string path = MatDir + "/Env_LangitSore.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Skybox/Procedural"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetFloat("_SunSize", 0.045f);
        mat.SetFloat("_SunSizeConvergence", 6f);
        mat.SetFloat("_AtmosphereThickness", 1.35f);
        mat.SetColor("_SkyTint", new Color(0.45f, 0.60f, 0.82f));
        mat.SetColor("_GroundColor", new Color(0.72f, 0.54f, 0.36f));
        mat.SetFloat("_Exposure", 1.15f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    // ================================================================ bantu
    static Transform Child(Transform parent, string name)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        return go.transform;
    }

    static Material MakeMaterial(string name, Texture2D tex, Color color, Vector2 tiling)
    {
        string path = MatDir + "/" + name + ".mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetColor("_BaseColor", color);
        mat.SetTexture("_BaseMap", tex);
        mat.SetTextureScale("_BaseMap", tiling);
        mat.SetFloat("_Smoothness", 0.05f);
        mat.SetFloat("_Metallic", 0f);
        EditorUtility.SetDirty(mat);
        AssetDatabase.SaveAssets();
        return mat;
    }

    static void SaveMeshAsset(Mesh mesh, string path)
    {
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);
        AssetDatabase.SaveAssets();
    }

    static GameObject AddPlane(Transform parent, string name, Vector3 pos,
                               Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static GameObject AddBox(Transform parent, string name, Vector3 pos,
                             Vector3 scale, Material mat)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static void PlaceAsset(Transform root, string asset, Vector3 pos, float scale, float yaw)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(
            "Assets/_Project/ExternalAssets/Normalized/" + asset + "_Normalized.prefab");
        if (prefab == null) { Debug.LogWarning("TAHAP5 aset hilang: " + asset); return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.name = asset + "_props";
        go.transform.SetParent(root, false);
        go.transform.position = pos;
        go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
        go.transform.localScale = Vector3.one * scale;
        StripColliders(go);
    }

    static void StripColliders(GameObject go)
    {
        foreach (var col in go.GetComponentsInChildren<Collider>())
            Object.DestroyImmediate(col);
    }
}
