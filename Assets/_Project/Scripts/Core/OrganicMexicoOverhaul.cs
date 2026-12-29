using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Unity.AI.Navigation;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>
    /// Overhaul peta organik yang sinkron dengan TerritoryManager &
    /// BuildingPlacementSystem. Menggantikan visual grid/wafel/brokoli
    /// dari BiomeMexico/ContinuousMapMexico tanpa mengubah gameplay.
    /// </summary>
    public class OrganicMexicoOverhaul : MonoBehaviour
    {
        public static OrganicMexicoOverhaul Instance { get; private set; }

        static Vector2[] _centers;
        static Vector2[] _halves;
        static bool _regionsReady;

        bool _done;
        Transform _root;
        readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        readonly List<Vector3> _occupied = new List<Vector3>();
        readonly List<Vector3> _housePos = new List<Vector3>();
        readonly List<Vector3> _townTrees = new List<Vector3>();

        static readonly string[] LegacyPrefixes =
        {
            "Pad_", "Batas", "Mesa", "Sungai", "Highway", "Pantai", "BusaPantai",
            "Bantaran", "Alang", "HutanKontinu", "JalanRayaKontinu", "JalanRaya",
            "SpurGerbang", "SungaiPantaiKontinu", "ContinuousMap", "BiomeMexico",
            "Pohon", "Pinus", "Palem", "Saguaro", "RumahAdobe", "Gereja",
            "NeutralTown", "KotaNetral", "KotaTepi", "Scatter", "Kontainer",
            "CraneTruss", "KakiCrane", "BoomCrane", "KabinCrane", "KabelCrane",
            "KontainerGantung", "NpcTraffic", "JembatanSpur", "KotaTepiJalan"
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded += (s, m) => TryCreate(s);
            TryCreate(SceneManager.GetActiveScene());
        }

        static void TryCreate(Scene scene)
        {
            if (scene.name != "Main") return;
            if (FindFirstObjectByType<OrganicMexicoOverhaul>() != null) return;
            new GameObject("OrganicMexicoOverhaul").AddComponent<OrganicMexicoOverhaul>();
        }

        void Awake()
        {
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        IEnumerator Start()
        {
            yield return null; // tunggu TerritoryManager & bootstrap lama selesai
            if (_done) yield break;
            _done = true;

            RefreshRegionCache();
            DisableLegacyComponents();
            HideLegacyVisuals();
            yield return null;

            SyncBuildableZones();

            _root = new GameObject("OrganicMapRoot").transform;
            _root.SetParent(transform, false);

            BuildTerrain();
            yield return null;

            BuildWaterAndCoast();
            BuildHighwaysVisual();
            yield return null;

            CollectOccupied();
            BuildTowns();
            BuildForest();
            BuildBordersUnderTerritory();
            yield return null;

            RebuildNavMeshIfPossible();

            var culling = FindFirstObjectByType<PropCullingManager>();
            if (culling != null) culling.RegisterRoot(_root);

            Debug.Log("ORGANIC_OVERHAUL_SELESAI");
        }

        // ------------------------------------------------ region sync
        public static void RefreshRegionCache()
        {
            var tm = TerritoryManager.Instance;
            if (tm == null) tm = FindFirstObjectByType<TerritoryManager>();

            if (tm != null && tm.regions != null && tm.regions.Length > 0)
            {
                int n = tm.regions.Length;
                _centers = new Vector2[n];
                _halves = new Vector2[n];
                for (int i = 0; i < n; i++)
                {
                    _centers[i] = tm.regions[i].center;
                    _halves[i] = tm.regions[i].half;
                }
            }
            else
            {
                _centers = new[]
                {
                    new Vector2(-390f,393f), new Vector2(0f,393f), new Vector2(390f,393f),
                    new Vector2(-450f,0f), new Vector2(-150f,0f), new Vector2(150f,0f),
                    new Vector2(450f,0f), new Vector2(-390f,-393f), new Vector2(0f,-393f),
                    new Vector2(390f,-393f)
                };
                _halves = new[]
                {
                    new Vector2(157.5f,157.5f), new Vector2(157.5f,157.5f),
                    new Vector2(157.5f,157.5f), new Vector2(120f,150f),
                    new Vector2(120f,150f), new Vector2(120f,150f),
                    new Vector2(120f,150f), new Vector2(157.5f,157.5f),
                    new Vector2(157.5f,157.5f), new Vector2(157.5f,157.5f)
                };
            }
            _regionsReady = true;
        }

        static void EnsureRegions()
        {
            if (!_regionsReady || _centers == null) RefreshRegionCache();
        }

        void SyncBuildableZones()
        {
            var placement = FindFirstObjectByType<BuildingPlacementSystem>();
            if (placement == null) return;
            EnsureRegions();
            var zones = new Vector4[_centers.Length];
            for (int i = 0; i < _centers.Length; i++)
                zones[i] = new Vector4(_centers[i].x, _centers[i].y, _halves[i].x, _halves[i].y);
            placement.buildableZones = zones;
        }

        // ------------------------------------------------ matikan sistem lama
        void DisableLegacyComponents()
        {
            foreach (var b in FindObjectsByType<BiomeMexico>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (b != null) b.enabled = false;

            foreach (var c in FindObjectsByType<ContinuousMapMexico>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c != null) c.enabled = false;
        }

        void HideLegacyVisuals()
        {
            var exact = new HashSet<Transform>();
            var ancestors = new HashSet<Transform>();

            var tm = TerritoryManager.Instance ?? FindFirstObjectByType<TerritoryManager>();
            if (tm != null && tm.regions != null)
            {
                foreach (var r in tm.regions)
                {
                    if (r.markerRoot != null) ProtectExact(r.markerRoot.transform, exact, ancestors);
                    if (r.borderRoot != null) ProtectExact(r.borderRoot.transform, exact, ancestors);
                    if (r.revealRoot != null) ProtectSubtree(r.revealRoot.transform, exact, ancestors);
                }
            }

            foreach (var b in FindObjectsByType<BuildingBase>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (b != null) ProtectSubtree(b.transform, exact, ancestors);

            var scene = SceneManager.GetActiveScene();
            foreach (var rootGo in scene.GetRootGameObjects())
                HideRec(rootGo.transform, exact, ancestors);
        }

        static void ProtectExact(Transform t, HashSet<Transform> exact, HashSet<Transform> anc)
        {
            if (t == null) return;
            exact.Add(t);
            for (Transform p = t.parent; p != null; p = p.parent) anc.Add(p);
        }

        static void ProtectSubtree(Transform t, HashSet<Transform> exact, HashSet<Transform> anc)
        {
            if (t == null) return;
            foreach (var x in t.GetComponentsInChildren<Transform>(true))
            {
                exact.Add(x);
                for (Transform p = x.parent; p != null; p = p.parent) anc.Add(p);
            }
        }

        void HideRec(Transform parent, HashSet<Transform> exact, HashSet<Transform> anc)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform ch = parent.GetChild(i);
                if (ch == null) continue;
                string n = ch.name;

                if (n == "Ground" || n == "OrganicMapRoot") continue;
                if (n.StartsWith("ModelHD_Port")) continue;
                if (exact.Contains(ch)) continue;
                if (anc.Contains(ch)) { HideRec(ch, exact, anc); continue; }

                if (IsLegacyVisual(n))
                {
                    ch.gameObject.SetActive(false);
                    continue;
                }
                HideRec(ch, exact, anc);
            }
        }

        static bool IsLegacyVisual(string n)
        {
            if (n == "Ground" || n == "OrganicMapRoot") return false;
            if (n.StartsWith("ModelHD_Port")) return false;
            if (n.StartsWith("ModelHD_")) return true;
            for (int i = 0; i < LegacyPrefixes.Length; i++)
                if (n.StartsWith(LegacyPrefixes[i])) return true;
            return false;
        }

        // ------------------------------------------------ geografi
        public static float CoastX(float z) =>
            -552f + 26f * Mathf.Sin(z * 0.0075f) + 16f * Mathf.Sin(z * 0.019f + 1.7f);

        public static float RiverNorthZ(float x) =>
            210f + 36f * Mathf.Sin(x * 0.0052f) + 12f * Mathf.Sin(x * 0.014f + 1.2f);

        public static float RiverSouthZ(float x) =>
            -210f + 34f * Mathf.Sin(x * 0.0048f + 2.1f) + 12f * Mathf.Sin(x * 0.013f - 0.6f);

        static float HwyNsX(float z) => 24f * Mathf.Sin(z * 0.0053f);
        static float HwyEwNorthZ(float x) => 174f + 18f * Mathf.Sin(x * 0.0053f);
        static float HwyEwSouthZ(float x) => -174f + 18f * Mathf.Sin(x * 0.0053f + 1f);

        static float Smooth(float a, float b, float v)
        {
            float t = Mathf.Clamp01((v - a) / (b - a));
            return t * t * (3f - 2f * t);
        }

        public static float HeightAt(float x, float z)
        {
            EnsureRegions();

            float coast = CoastX(z);
            float h = 2f;
            float n1 = Mathf.PerlinNoise(x * 0.0055f + 11f, z * 0.0055f + 5f);
            float n2 = Mathf.PerlinNoise(x * 0.018f + 3f, z * 0.018f + 17f);
            float ridge = 1f - Mathf.Abs(n1 * 2f - 1f);

            float desert = Smooth(130f, 300f, z);
            float sierra = Smooth(180f, 520f, x + 50f * Mathf.Sin(z * 0.006f));

            h += desert * ((n1 - 0.5f) * 14f + (n2 - 0.5f) * 4f);
            h += sierra * (8f + ridge * 30f + n2 * 7f);
            h += Smooth(-140f, -460f, z) * ((n1 - 0.4f) * 10f + n2 * 4f);
            h += (1f - Mathf.Max(desert, sierra)) * ((n2 - 0.5f) * 3.5f);

            float dR = Mathf.Min(Mathf.Abs(z - RiverNorthZ(x)), Mathf.Abs(z - RiverSouthZ(x)));
            h = Mathf.Lerp(-4.2f, h, Smooth(12f, 36f, dR));
            h = Mathf.Lerp(-3.5f, h, Smooth(coast - 18f, coast + 32f, x));

            float dRoad = Mathf.Min(Mathf.Abs(x - HwyNsX(z)),
                Mathf.Min(Mathf.Abs(z - HwyEwNorthZ(x)), Mathf.Abs(z - HwyEwSouthZ(x))));
            h = Mathf.Lerp(0.4f, h, Smooth(10f, 28f, dRoad));

            // Zona bangun datar y=0 tepat; transisi keluar organik lebar.
            float flat = 0f;
            for (int i = 0; i < _centers.Length; i++)
            {
                float dx = Mathf.Abs(x - _centers[i].x);
                float dz = Mathf.Abs(z - _centers[i].y);
                float ox = Mathf.Max(0f, dx - _halves[i].x);
                float oz = Mathf.Max(0f, dz - _halves[i].y);
                if (ox <= 0f && oz <= 0f) { flat = 1f; break; }

                float dOut = Mathf.Sqrt(ox * ox + oz * oz);
                float warp = (n2 - 0.5f) * 28f;
                float f = 1f - Smooth(0f, 78f, Mathf.Max(0f, dOut + warp));
                if (f > flat) flat = f;
            }
            h = Mathf.Lerp(h, 0f, flat);
            return h;
        }

        static bool InsideAnyZone(float x, float z, float margin)
        {
            EnsureRegions();
            for (int i = 0; i < _centers.Length; i++)
                if (Mathf.Abs(x - _centers[i].x) <= _halves[i].x + margin &&
                    Mathf.Abs(z - _centers[i].y) <= _halves[i].y + margin)
                    return true;
            return false;
        }

        static bool NearHighway(float x, float z, float d) =>
            Mathf.Abs(x - HwyNsX(z)) < d ||
            Mathf.Abs(z - HwyEwNorthZ(x)) < d ||
            Mathf.Abs(z - HwyEwSouthZ(x)) < d;

        // ------------------------------------------------ terrain
        void BuildTerrain()
        {
            var ground = GameObject.Find("Ground");
            if (ground == null) ground = new GameObject("Ground");

            const int N = 160;
            var verts = new Vector3[N * N];
            var uvs = new Vector2[N * N];
            var tris = new int[(N - 1) * (N - 1) * 6];

            int vi = 0;
            for (int j = 0; j < N; j++)
            {
                float z = -600f + 1200f * j / (N - 1f);
                for (int i = 0; i < N; i++)
                {
                    float x = -600f + 1200f * i / (N - 1f);
                    verts[vi] = new Vector3(x, HeightAt(x, z), z);
                    uvs[vi] = new Vector2(i / (N - 1f), j / (N - 1f));
                    vi++;
                }
            }

            int ti = 0;
            for (int j = 0; j < N - 1; j++)
            {
                for (int i = 0; i < N - 1; i++)
                {
                    int a = j * N + i, b = a + 1, c = a + N, d = c + 1;
                    tris[ti++] = a; tris[ti++] = c; tris[ti++] = b;
                    tris[ti++] = b; tris[ti++] = c; tris[ti++] = d;
                }
            }

            var mesh = new Mesh { name = "OrganicGroundMesh" };
            mesh.indexFormat = IndexFormat.UInt32;
            mesh.vertices = verts;
            mesh.uv = uvs;
            mesh.triangles = tris;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();

            var mf = ground.GetComponent<MeshFilter>();
            if (mf == null) mf = ground.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mc = ground.GetComponent<MeshCollider>();
            if (mc == null) mc = ground.AddComponent<MeshCollider>();
            mc.sharedMesh = mesh;

            const int S = 512;
            var tex = new Texture2D(S, S, TextureFormat.RGB24, true)
            {
                name = "OrganicGroundTex",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                anisoLevel = 4
            };
            var px = new Color[S * S];
            for (int j = 0; j < S; j++)
            {
                float z = -600f + 1200f * j / (S - 1f);
                for (int i = 0; i < S; i++)
                {
                    float x = -600f + 1200f * i / (S - 1f);
                    px[j * S + i] = GroundColor(x, z);
                }
            }
            tex.SetPixels(px);
            tex.Apply(true);

            var mat = Mat("Mat_OrgGround", Color.white, 0.04f);
            mat.SetTexture("_BaseMap", tex);
            mat.SetTextureScale("_BaseMap", Vector2.one);

            var mr = ground.GetComponent<MeshRenderer>();
            if (mr == null) mr = ground.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
        }

        static Color GroundColor(float x, float z)
        {
            float n1 = Mathf.PerlinNoise(x * 0.01f + 21f, z * 0.01f + 4f);
            float n2 = Mathf.PerlinNoise(x * 0.035f + 7f, z * 0.035f + 13f);

            Color valley = Color.Lerp(new Color(0.24f, 0.33f, 0.16f), new Color(0.34f, 0.42f, 0.20f), n1);
            Color desert = Color.Lerp(new Color(0.66f, 0.50f, 0.32f), new Color(0.74f, 0.58f, 0.38f), n1);
            Color sierra = Color.Lerp(new Color(0.25f, 0.30f, 0.18f), new Color(0.40f, 0.38f, 0.30f), n2);

            float desertMask = Smooth(120f, 300f, z + (n2 - 0.5f) * 60f);
            float sierraMask = Smooth(170f, 480f, x + (n1 - 0.5f) * 90f);

            Color c = Color.Lerp(valley, desert, desertMask);
            c = Color.Lerp(c, sierra, sierraMask * 0.85f);

            float dR = Mathf.Min(Mathf.Abs(z - RiverNorthZ(x)), Mathf.Abs(z - RiverSouthZ(x)));
            c = Color.Lerp(c, new Color(0.26f, 0.38f, 0.18f), (1f - Mathf.Clamp01((dR - 10f) / 35f)) * 0.5f);

            float coast = CoastX(z);
            float sand = 1f - Mathf.Clamp01((x - coast) / 45f);
            c = Color.Lerp(c, new Color(0.80f, 0.70f, 0.50f), sand * 0.9f);
            if (x < coast - 8f)
                c = Color.Lerp(c, new Color(0.18f, 0.36f, 0.38f), Mathf.Clamp01((coast - 8f - x) / 45f));

            return c * (0.92f + n2 * 0.14f);
        }

        // ------------------------------------------------ air & pantai
        void BuildWaterAndCoast()
        {
            var holder = new GameObject("OrganicWater").transform;
            holder.SetParent(_root, false);

            var mbWater = new MeshBuilder();
            var mbBank = new MeshBuilder();
            var mbFoam = new MeshBuilder();
            var mbSand = new MeshBuilder();
            var mbShallow = new MeshBuilder();

            foreach (bool north in new[] { true, false })
            {
                var mid = new List<Vector3>();
                for (float x = -590f; x <= 590f; x += 12f)
                {
                    float z = north ? RiverNorthZ(x) : RiverSouthZ(x);
                    mid.Add(new Vector3(x, -1.2f, z));
                }
                mbWater.AddRibbonFlat(mid, 22f, 0f);
                mbBank.AddRibbonFlat(Offset(mid, 14f), 7f, 0.55f);
                mbBank.AddRibbonFlat(Offset(mid, -14f), 7f, 0.55f);
                mbFoam.AddRibbonFlat(Offset(mid, 10.5f), 1.4f, 0.75f);
                mbFoam.AddRibbonFlat(Offset(mid, -10.5f), 1.4f, 0.75f);
            }

            var sand = new List<Vector3>();
            var shallow = new List<Vector3>();
            var foam = new List<Vector3>();
            for (float z = -600f; z <= 600f; z += 12f)
            {
                float cx = CoastX(z);
                sand.Add(new Vector3(cx + 8f, 0f, z));
                shallow.Add(new Vector3(cx - 28f, -0.9f, z));
                foam.Add(new Vector3(cx - 3f, -0.5f, z));
            }
            mbSand.AddRibbonGround(sand, 44f, 0.12f);
            mbShallow.AddRibbonFlat(shallow, 46f, 0f);
            mbFoam.AddRibbonFlat(foam, 3.2f, 0.25f);

            MeshGo(holder, "SungaiAir", mbWater, Mat("Mat_OrgWater", new Color(0.13f, 0.43f, 0.50f), 0.6f));
            MeshGo(holder, "SungaiBank", mbBank, Mat("Mat_OrgBank", new Color(0.50f, 0.44f, 0.30f), 0.08f));
            MeshGo(holder, "SungaiFoam", mbFoam, Mat("Mat_OrgFoam", new Color(0.85f, 0.92f, 0.90f), 0.2f, 0f, 0.55f));
            MeshGo(holder, "PantaiPasir", mbSand, Mat("Mat_OrgSand", new Color(0.82f, 0.72f, 0.52f), 0.08f));
            MeshGo(holder, "AirDangkal", mbShallow, Mat("Mat_OrgShallow", new Color(0.38f, 0.68f, 0.66f), 0.4f, 0f, 0.65f));
        }

        // ------------------------------------------------ jalan raya
        void BuildHighwaysVisual()
        {
            var holder = new GameObject("OrganicHighways").transform;
            holder.SetParent(_root, false);

            var ns = new List<Vector3>();
            for (float z = -590f; z <= 590f; z += 14f) ns.Add(new Vector3(HwyNsX(z), 0f, z));

            var ewn = new List<Vector3>();
            var ews = new List<Vector3>();
            for (float x = -590f; x <= 590f; x += 14f)
            {
                ewn.Add(new Vector3(x, 0f, HwyEwNorthZ(x)));
                ews.Add(new Vector3(x, 0f, HwyEwSouthZ(x)));
            }

            var mbAsphalt = new MeshBuilder();
            var mbGravel = new MeshBuilder();
            var mbEdge = new MeshBuilder();
            var mbDash = new MeshBuilder();
            var mbConc = new MeshBuilder();
            var mbSteel = new MeshBuilder();

            foreach (var route in new[] { ns, ewn, ews })
            {
                mbAsphalt.AddRibbonGround(route, 9.4f, 0.28f);
                mbGravel.AddRibbonGround(Offset(route, 6.3f), 3.0f, 0.16f);
                mbGravel.AddRibbonGround(Offset(route, -6.3f), 3.0f, 0.16f);
                mbEdge.AddRibbonGround(Offset(route, 4.4f), 0.32f, 0.34f);
                mbEdge.AddRibbonGround(Offset(route, -4.4f), 0.32f, 0.34f);

                for (int i = 2; i < route.Count - 2; i += 2)
                {
                    Vector3 a = route[i - 1], b = route[i];
                    if (Mathf.Abs(a.z - RiverNorthZ(a.x)) < 20f ||
                        Mathf.Abs(a.z - RiverSouthZ(a.x)) < 20f) continue;
                    mbDash.AddGroundQuad(a, b, 0.35f, 0.36f);
                }
            }

            // Jembatan highway NS di 2 sungai.
            foreach (bool north in new[] { true, false })
            {
                float x = 0f, z = 0f;
                for (int it = 0; it < 4; it++)
                {
                    z = north ? RiverNorthZ(x) : RiverSouthZ(x);
                    x = HwyNsX(z);
                }
                AddBridge(mbConc, mbSteel, mbAsphalt, new Vector3(x, 0f, z), 11f);
            }

            MeshGo(holder, "Aspal", mbAsphalt, Mat("Mat_OrgAsphalt", new Color(0.18f, 0.18f, 0.20f), 0.16f));
            MeshGo(holder, "Bahu", mbGravel, Mat("Mat_OrgGravel", new Color(0.52f, 0.45f, 0.34f), 0.06f));
            MeshGo(holder, "Tepi", mbEdge, Mat("Mat_OrgEdge", new Color(0.82f, 0.80f, 0.74f), 0.2f));
            MeshGo(holder, "Marka", mbDash, Mat("Mat_OrgDash", new Color(0.85f, 0.68f, 0.18f), 0.2f));
            MeshGo(holder, "BetonJembatan", mbConc, Mat("Mat_OrgConcrete", new Color(0.58f, 0.56f, 0.50f), 0.18f));
            MeshGo(holder, "BajaJembatan", mbSteel, Mat("Mat_OrgSteel", new Color(0.42f, 0.45f, 0.47f), 0.3f, 0.5f));
        }

        void AddBridge(MeshBuilder conc, MeshBuilder steel, MeshBuilder asphalt,
                       Vector3 pos, float width)
        {
            conc.AddBox(pos + new Vector3(0f, 1.15f, 0f), new Vector3(width, 0.65f, 42f), 0f);
            asphalt.AddBox(pos + new Vector3(0f, 1.52f, 0f), new Vector3(width - 1.2f, 0.12f, 42f), 0f);
            steel.AddBox(pos + new Vector3(-(width * 0.5f - 0.25f), 2.15f, 0f), new Vector3(0.3f, 1.2f, 42f), 0f);
            steel.AddBox(pos + new Vector3(width * 0.5f - 0.25f, 2.15f, 0f), new Vector3(0.3f, 1.2f, 42f), 0f);
        }

        // ------------------------------------------------ kota organik
        void CollectOccupied()
        {
            _occupied.Clear();
            foreach (var b in FindObjectsByType<BuildingBase>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (b != null) _occupied.Add(b.transform.position);
        }

        void BuildTowns()
        {
            var holder = new GameObject("OrganicTowns").transform;
            holder.SetParent(_root, false);

            var wall1 = new MeshBuilder();
            var wall2 = new MeshBuilder();
            var wall3 = new MeshBuilder();
            var wall4 = new MeshBuilder();
            var roofA = new MeshBuilder();
            var roofB = new MeshBuilder();
            var detail = new MeshBuilder();
            var walls = new[] { wall1, wall2, wall3, wall4 };

            var rng = new System.Random(7411);

            for (int r = 0; r < _centers.Length; r++)
            {
                Vector2 c = _centers[r];
                Vector2 h = _halves[r];
                int target = Mathf.Clamp(Mathf.RoundToInt((h.x + h.y) * 0.14f), 24, 42);
                int placed = 0, attempts = 0;

                while (placed < target && attempts < 500)
                {
                    attempts++;
                    float ang = (float)(rng.NextDouble() * Math.PI * 2f);
                    float rad = 0.52f + (float)rng.NextDouble() * 0.38f;
                    float x = c.x + Mathf.Cos(ang) * rad * (h.x - 14f);
                    float z = c.y + Mathf.Sin(ang) * rad * (h.y - 14f);

                    if (Mathf.Abs(x - c.x) > h.x - 12f || Mathf.Abs(z - c.y) > h.y - 12f) continue;

                    float dc = Mathf.Sqrt((x - c.x) * (x - c.x) + (z - c.y) * (z - c.y));
                    if (dc < 42f) continue; // sisakan tengah untuk marker/reveal/player
                    if (NearHighway(x, z, 16f)) continue;
                    if (NearAny(x, z, _occupied, 24f)) continue;
                    if (NearAny(x, z, _housePos, 15f)) continue;

                    float w = 6.8f + (float)rng.NextDouble() * 4.2f;
                    float d = 5.8f + (float)rng.NextDouble() * 3.2f;
                    float hh = 3.8f + (float)rng.NextDouble() * 2.0f;
                    if (rng.NextDouble() < 0.2) hh += 2.8f;
                    float yaw = -ang * Mathf.Rad2Deg + 90f + (float)(rng.NextDouble() - 0.5) * 30f;

                    var wb = walls[rng.Next(0, 4)];
                    wb.AddBox(new Vector3(x, hh * 0.5f, z), new Vector3(w, hh, d), yaw);
                    (rng.Next(0, 2) == 0 ? roofA : roofB).AddPrism(new Vector3(x, hh, z), w + 1.1f, d + 1.1f, 1.8f, yaw);

                    Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                    Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;

                    detail.AddBox(new Vector3(x, 0f, z) + fwd * (d * 0.5f) + Vector3.up * 1.6f,
                        new Vector3(1.4f, 3.1f, 0.15f), yaw);
                    detail.AddBox(new Vector3(x, 0f, z) + right * (w * 0.28f) + Vector3.up * (hh * 0.58f),
                        new Vector3(1.3f, 1.5f, 0.15f), yaw);

                    _housePos.Add(new Vector3(x, 0f, z));
                    placed++;

                    if (rng.NextDouble() < 0.5)
                    {
                        float ta = (float)(rng.NextDouble() * Math.PI * 2f);
                        float tr = 6f + (float)rng.NextDouble() * 8f;
                        _townTrees.Add(new Vector3(x + Mathf.Cos(ta) * tr, 0f, z + Mathf.Sin(ta) * tr));
                    }
                }
            }

            MeshGo(holder, "Dinding1", wall1, Mat("Mat_OrgWall1", new Color(0.84f, 0.78f, 0.65f), 0.12f));
            MeshGo(holder, "Dinding2", wall2, Mat("Mat_OrgWall2", new Color(0.74f, 0.60f, 0.44f), 0.12f));
            MeshGo(holder, "Dinding3", wall3, Mat("Mat_OrgWall3", new Color(0.66f, 0.42f, 0.30f), 0.12f));
            MeshGo(holder, "Dinding4", wall4, Mat("Mat_OrgWall4", new Color(0.48f, 0.55f, 0.58f), 0.12f));
            MeshGo(holder, "AtapA", roofA, Mat("Mat_OrgRoofA", new Color(0.54f, 0.30f, 0.20f), 0.12f));
            MeshGo(holder, "AtapB", roofB, Mat("Mat_OrgRoofB", new Color(0.62f, 0.38f, 0.25f), 0.12f));
            MeshGo(holder, "Detail", detail, Mat("Mat_OrgDetail", new Color(0.22f, 0.20f, 0.18f), 0.16f));
        }

        static bool NearAny(float x, float z, List<Vector3> list, float dist)
        {
            float d2 = dist * dist;
            for (int i = 0; i < list.Count; i++)
            {
                float dx = x - list[i].x, dz = z - list[i].z;
                if (dx * dx + dz * dz < d2) return true;
            }
            return false;
        }

        // ------------------------------------------------ hutan organik
        void BuildForest()
        {
            var holder = new GameObject("OrganicForest").transform;
            holder.SetParent(_root, false);

            var trunk = new MeshBuilder();
            var dark = new MeshBuilder();
            var olive = new MeshBuilder();
            var pine = new MeshBuilder();
            var scrub = new MeshBuilder();

            var rng = new System.Random(20261229);

            // Pohon dekoratif kota
            foreach (var p in _townTrees)
            {
                if (NearHighway(p.x, p.z, 9f)) continue;
                float s = 0.55f + (float)rng.NextDouble() * 0.35f;
                AddTree(trunk, dark, olive, pine, p.x, p.z, s, rng, false);
            }

            int placed = 0;

            // Sabuk pinggir region untuk menutup sudut kotak secara organik
            for (int r = 0; r < _centers.Length; r++)
            {
                Vector2 c = _centers[r];
                Vector2 h = _halves[r];
                int ringTarget = 70;
                int ringPlaced = 0;
                for (int attempt = 0; attempt < 500 && ringPlaced < ringTarget; attempt++)
                {
                    float ang = (float)(rng.NextDouble() * Math.PI * 2f);
                    float d = 4f + (float)rng.NextDouble() * 42f;
                    float cos = Mathf.Cos(ang), sin = Mathf.Sin(ang);
                    float rx = h.x + d, rz = h.y + d;
                    float x = c.x + cos * rx;
                    float z = c.y + sin * rz;

                    if (Mathf.Abs(x) > 585f || Mathf.Abs(z) > 585f) continue;
                    if (x < CoastX(z) + 22f) continue;
                    if (InsideAnyZone(x, z, -2f)) continue;
                    if (NearHighway(x, z, 18f)) continue;
                    if (Mathf.Abs(z - RiverNorthZ(x)) < 20f ||
                        Mathf.Abs(z - RiverSouthZ(x)) < 20f) continue;

                    float gy = HeightAt(x, z);
                    if (gy < 0.2f) continue;

                    float s = 0.72f + (float)rng.NextDouble() * 0.55f;
                    AddTree(trunk, dark, olive, pine, x, z, s, rng, false);
                    ringPlaced++;
                    placed++;
                }
            }

            // Hutan liar luar zona
            for (int i = 0; i < 14000 && placed < 1900; i++)
            {
                float x = (float)(rng.NextDouble() * 2 - 1) * 580f;
                float z = (float)(rng.NextDouble() * 2 - 1) * 580f;

                if (x < CoastX(z) + 26f) continue;
                if (InsideAnyZone(x, z, 10f)) continue;
                if (NearHighway(x, z, 18f)) continue;
                if (Mathf.Abs(z - RiverNorthZ(x)) < 22f ||
                    Mathf.Abs(z - RiverSouthZ(x)) < 22f) continue;

                float cluster = Mathf.PerlinNoise(x * 0.016f + 5f, z * 0.016f + 11f);
                if (cluster < 0.47f) continue;

                float desert = Smooth(130f, 300f, z);
                if (desert > 0.65f && cluster < 0.62f) continue;

                float gy = HeightAt(x, z);
                if (gy < 0.4f) continue;

                float s = 0.75f + (float)rng.NextDouble() * 0.65f;
                AddTree(trunk, dark, olive, pine, x, z, s, rng, desert > 0.6f);
                placed++;
            }

            // Semak rendah (termasuk dalam region, hindari pusat kota)
            for (int i = 0; i < 1600; i++)
            {
                float x = (float)(rng.NextDouble() * 2 - 1) * 580f;
                float z = (float)(rng.NextDouble() * 2 - 1) * 580f;

                if (x < CoastX(z) + 20f) continue;
                if (NearHighway(x, z, 12f)) continue;
                if (Mathf.Abs(z - RiverNorthZ(x)) < 16f ||
                    Mathf.Abs(z - RiverSouthZ(x)) < 16f) continue;
                if (NearAny(x, z, _housePos, 9f)) continue;
                if (NearAny(x, z, _occupied, 12f)) continue;

                bool nearCenter = false;
                for (int r = 0; r < _centers.Length; r++)
                {
                    float dx = x - _centers[r].x, dz = z - _centers[r].y;
                    if (dx * dx + dz * dz < 38f * 38f) { nearCenter = true; break; }
                }
                if (nearCenter) continue;

                float gy = HeightAt(x, z);
                if (gy < 0.2f) continue;

                float s = 0.55f + (float)rng.NextDouble() * 0.55f;
                scrub.AddBall(new Vector3(x, gy + 0.5f * s, z),
                    new Vector3(1.6f, 1.1f, 1.6f) * s, rng.Next(0, 360), 6, 4);
            }

            MeshGo(holder, "Batang", trunk, Mat("Mat_OrgTrunk", new Color(0.28f, 0.20f, 0.13f), 0.1f));
            MeshGo(holder, "TajukGelap", dark, Mat("Mat_OrgDarkGreen", new Color(0.12f, 0.22f, 0.12f), 0.08f));
            MeshGo(holder, "TajukZaitun", olive, Mat("Mat_OrgOlive", new Color(0.22f, 0.30f, 0.15f), 0.08f));
            MeshGo(holder, "Pinus", pine, Mat("Mat_OrgPine", new Color(0.10f, 0.20f, 0.14f), 0.08f));
            MeshGo(holder, "Semak", scrub, Mat("Mat_OrgScrub", new Color(0.34f, 0.33f, 0.20f), 0.08f));
        }

        static void AddTree(MeshBuilder trunk, MeshBuilder dark, MeshBuilder olive,
                            MeshBuilder pine, float x, float z, float s,
                            System.Random rng, bool desertScrub)
        {
            float gy = HeightAt(x, z);
            float yaw = rng.Next(0, 360);

            if (desertScrub)
            {
                dark.AddBall(new Vector3(x, gy + 1.1f * s, z),
                    new Vector3(2.3f, 1.7f, 2.3f) * s, yaw, 6, 4);
                return;
            }

            float desert = Smooth(130f, 300f, z);
            float sierra = Smooth(170f, 480f, x);

            if (desert > 0.58f)
            {
                dark.AddBall(new Vector3(x, gy + 1.1f * s, z),
                    new Vector3(2.2f, 1.7f, 2.2f) * s, yaw, 6, 4);
                return;
            }

            if (sierra > 0.55f && rng.NextDouble() < 0.55)
            {
                trunk.AddCyl(new Vector3(x, gy + 2.1f * s, z), 0.3f * s, 4.2f * s, yaw, 6);
                pine.AddCone(new Vector3(x, gy + 6.2f * s, z), 2.6f * s, 6.8f * s, yaw);
                pine.AddCone(new Vector3(x, gy + 9.6f * s, z), 1.9f * s, 5.0f * s, yaw + 25f);
                return;
            }

            trunk.AddCyl(new Vector3(x, gy + 2.2f * s, z), 0.36f * s, 4.4f * s, yaw, 6);
            var mb = (rng.Next(0, 3) == 0) ? olive : dark;
            Vector3 c = new Vector3(x, gy + 6.6f * s, z);
            mb.AddBall(c, new Vector3(5.8f, 4.2f, 5.4f) * s, yaw);
            mb.AddBall(c + new Vector3(1.9f * s, 0.8f * s, 1.2f * s),
                new Vector3(4.0f, 3.2f, 4.0f) * s, yaw + 40f);
            mb.AddBall(c + new Vector3(-1.6f * s, 0.9f * s, -1.1f * s),
                new Vector3(3.8f, 3.0f, 4.2f) * s, yaw + 90f);
        }

        // ------------------------------------------------ border
        void BuildBordersUnderTerritory()
        {
            var tm = TerritoryManager.Instance ?? FindFirstObjectByType<TerritoryManager>();
            if (tm == null || tm.regions == null) return;

            var borderMat = Mat("Mat_OrgBorder", new Color(0.82f, 0.58f, 0.22f), 0.2f, 0f, 0.55f);

            for (int i = 0; i < tm.regions.Length && i < _centers.Length; i++)
            {
                var region = tm.regions[i];
                if (region.borderRoot == null) continue;

                foreach (Transform ch in region.borderRoot.transform)
                    ch.gameObject.SetActive(false);

                var mb = new MeshBuilder();
                const int N = 360;
                Vector2 c = _centers[i];
                Vector2 h = _halves[i];

                for (int k = 0; k < N; k += 8)
                {
                    Vector2 p0 = BorderPoint(c, h, i, k / (float)N * Mathf.PI * 2f);
                    Vector2 p1 = BorderPoint(c, h, i, (k + 1) / (float)N * Mathf.PI * 2f);
                    mb.AddGroundQuad(new Vector3(p0.x, 0f, p0.y),
                                     new Vector3(p1.x, 0f, p1.y), 1.25f, 0.30f);
                }

                var go = new GameObject("OrganicBorder");
                go.transform.SetParent(region.borderRoot.transform, false);
                go.transform.position = Vector3.zero;
                go.transform.rotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;

                go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh("OrganicBorder_" + i);
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = borderMat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = true;
            }
        }

        static Vector2 BorderPoint(Vector2 c, Vector2 h, int region, float theta)
        {
            float rx = h.x + 8f;
            float rz = h.y + 8f;
            const float p = 3.2f;
            float cos = Mathf.Cos(theta), sin = Mathf.Sin(theta);
            float ex = Mathf.Sign(cos) * Mathf.Pow(Mathf.Abs(cos), 2f / p);
            float ez = Mathf.Sign(sin) * Mathf.Pow(Mathf.Abs(sin), 2f / p);
            float wob = 1f + 0.045f * Mathf.Sin(theta * 3f + region * 1.7f)
                           + 0.025f * Mathf.Sin(theta * 7f + region);
            return new Vector2(c.x + ex * rx * wob, c.y + ez * rz * wob);
        }

        // ------------------------------------------------ navmesh
        void RebuildNavMeshIfPossible()
        {
            var surfaces = FindObjectsByType<NavMeshSurface>(FindObjectsSortMode.None);
            if (surfaces == null || surfaces.Length == 0) return;
            float t0 = Time.realtimeSinceStartup;
            foreach (var s in surfaces)
                if (s != null) s.BuildNavMesh();
            Debug.Log("ORGANIC_NAVMESH_REBUILD dt=" +
                      (Time.realtimeSinceStartup - t0).ToString("0.00") + "s");
        }

        // ------------------------------------------------ helpers
        Material Mat(string name, Color c, float smooth = 0.12f, float metallic = 0f, float alpha = 1f)
        {
            if (_mats.TryGetValue(name, out var m)) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
            c.a = alpha;
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Cull", 0f);
            if (alpha < 1f)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            m.enableInstancing = true;
            _mats[name] = m;
            return m;
        }

        static List<Vector3> Offset(List<Vector3> pts, float off)
        {
            var res = new List<Vector3>(pts.Count);
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 a = pts[Mathf.Max(0, i - 1)];
                Vector3 b = pts[Mathf.Min(pts.Count - 1, i + 1)];
                Vector3 dir = b - a; dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
                dir.Normalize();
                Vector3 perp = new Vector3(dir.z, 0f, -dir.x);
                res.Add(pts[i] + perp * off);
            }
            return res;
        }

        void MeshGo(Transform parent, string name, MeshBuilder mb, Material mat)
        {
            if (mb == null || mb.VertCount == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = true;
        }

        // ------------------------------------------------ mesh builder internal
        class MeshBuilder
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>();
            public int VertCount => _v.Count;

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (_v.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(_v);
                m.SetUVs(0, _uv);
                var tris = new int[_v.Count];
                for (int i = 0; i < tris.Length; i++) tris[i] = i;
                m.triangles = tris;
                m.RecalculateNormals();
                m.RecalculateBounds();
                return m;
            }

            void Tri(Vector3 a, Vector3 b, Vector3 c)
            {
                _v.Add(a); _v.Add(b); _v.Add(c);
                _uv.Add(Vector2.zero); _uv.Add(Vector2.right); _uv.Add(Vector2.up);
            }

            static Vector3 Rot(Vector3 p, float yawDeg)
            {
                float r = yawDeg * Mathf.Deg2Rad;
                float cos = Mathf.Cos(r), sin = Mathf.Sin(r);
                return new Vector3(p.x * cos + p.z * sin, p.y, -p.x * sin + p.z * cos);
            }

            public void AddBox(Vector3 center, Vector3 size, float yaw)
            {
                Vector3 h = size * 0.5f;
                Vector3[] c = new Vector3[8];
                int idx = 0;
                foreach (float sy in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                foreach (float sx in new[] { -1f, 1f })
                    c[idx++] = center + Rot(new Vector3(sx * h.x, sy * h.y, sz * h.z), yaw);

                int[][] faces =
                {
                    new[] { 4, 5, 7, 6 }, new[] { 1, 0, 2, 3 },
                    new[] { 0, 1, 5, 4 }, new[] { 3, 2, 6, 7 },
                    new[] { 2, 0, 4, 6 }, new[] { 1, 3, 7, 5 },
                };
                foreach (var f in faces)
                {
                    Tri(c[f[0]], c[f[1]], c[f[2]]);
                    Tri(c[f[0]], c[f[2]], c[f[3]]);
                }
            }

            public void AddPrism(Vector3 baseCenter, float w, float d, float h, float yaw)
            {
                Vector3 P(float x, float y, float z) => baseCenter + Rot(new Vector3(x, y, z), yaw);
                Vector3 a = P(-w / 2, 0, -d / 2), b = P(w / 2, 0, -d / 2);
                Vector3 c2 = P(w / 2, 0, d / 2), e = P(-w / 2, 0, d / 2);
                Vector3 r1 = P(0, h, -d / 2), r2 = P(0, h, d / 2);
                Tri(a, b, r1);
                Tri(c2, e, r2);
                Tri(b, c2, r2); Tri(b, r2, r1);
                Tri(e, a, r1); Tri(e, r1, r2);
            }

            public void AddCone(Vector3 center, float radius, float height, float yaw)
            {
                const int seg = 8;
                Vector3 apex = center + Vector3.up * height * 0.5f;
                Vector3 baseC = center - Vector3.up * height * 0.5f;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = (i / (float)seg * 360f + yaw) * Mathf.Deg2Rad;
                    float a1 = ((i + 1) / (float)seg * 360f + yaw) * Mathf.Deg2Rad;
                    Vector3 p0 = baseC + new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                    Vector3 p1 = baseC + new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                    Tri(p0, apex, p1);
                    Tri(p1, baseC, p0);
                }
            }

            public void AddCyl(Vector3 center, float radius, float height, float yaw, int seg = 8)
            {
                Vector3 top = center + Vector3.up * height * 0.5f;
                Vector3 bot = center - Vector3.up * height * 0.5f;
                for (int i = 0; i < seg; i++)
                {
                    float a0 = (i / (float)seg * 360f + yaw) * Mathf.Deg2Rad;
                    float a1 = ((i + 1) / (float)seg * 360f + yaw) * Mathf.Deg2Rad;
                    Vector3 t0 = top + new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                    Vector3 t1 = top + new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                    Vector3 b0 = bot + new Vector3(Mathf.Cos(a0) * radius, 0f, Mathf.Sin(a0) * radius);
                    Vector3 b1 = bot + new Vector3(Mathf.Cos(a1) * radius, 0f, Mathf.Sin(a1) * radius);
                    Tri(b0, t0, b1); Tri(b1, t0, t1);
                    Tri(t0, top, t1);
                    Tri(b1, bot, b0);
                }
            }

            public void AddBall(Vector3 center, Vector3 size, float yaw, int seg = 8, int rings = 5)
            {
                var pts = new Vector3[rings + 1][];
                for (int rI = 0; rI <= rings; rI++)
                {
                    float phi = rI / (float)rings * Mathf.PI;
                    pts[rI] = new Vector3[seg];
                    for (int s = 0; s < seg; s++)
                    {
                        float th = s / (float)seg * Mathf.PI * 2f;
                        Vector3 local = new Vector3(
                            Mathf.Sin(phi) * Mathf.Cos(th) * size.x * 0.5f,
                            Mathf.Cos(phi) * size.y * 0.5f,
                            Mathf.Sin(phi) * Mathf.Sin(th) * size.z * 0.5f);
                        pts[rI][s] = center + Rot(local, yaw);
                    }
                }
                for (int rI = 0; rI < rings; rI++)
                    for (int s = 0; s < seg; s++)
                    {
                        int s2 = (s + 1) % seg;
                        Tri(pts[rI][s], pts[rI + 1][s], pts[rI][s2]);
                        Tri(pts[rI][s2], pts[rI + 1][s], pts[rI + 1][s2]);
                    }
            }

            public void AddGroundQuad(Vector3 a, Vector3 b, float width, float lift)
            {
                Vector3 dir = b - a; dir.y = 0f;
                if (dir.sqrMagnitude < 0.0001f) return;
                dir.Normalize();
                Vector3 perp = new Vector3(dir.z, 0f, -dir.x) * width * 0.5f;
                Vector3 aL = a - perp, aR = a + perp;
                Vector3 bL = b - perp, bR = b + perp;
                aL.y = HeightAt(aL.x, aL.z) + lift;
                aR.y = HeightAt(aR.x, aR.z) + lift;
                bL.y = HeightAt(bL.x, bL.z) + lift;
                bR.y = HeightAt(bR.x, bR.z) + lift;
                Tri(aL, bL, aR);
                Tri(aR, bL, bR);
            }

            public void AddRibbonGround(List<Vector3> pts, float width, float lift)
            {
                if (pts == null || pts.Count < 2) return;
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    Vector3 a = pts[Mathf.Max(0, i - 1)];
                    Vector3 b = pts[Mathf.Min(pts.Count - 1, i + 1)];
                    Vector3 dir = b - a; dir.y = 0f;
                    if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
                    dir.Normalize();
                    Vector3 perp = new Vector3(dir.z, 0f, -dir.x) * width * 0.5f;

                    Vector3 p0 = pts[i], p1 = pts[i + 1];
                    Vector3 l0 = p0 - perp, r0 = p0 + perp;
                    Vector3 l1 = p1 - perp, r1 = p1 + perp;

                    l0.y = HeightAt(l0.x, l0.z) + lift;
                    r0.y = HeightAt(r0.x, r0.z) + lift;
                    l1.y = HeightAt(l1.x, l1.z) + lift;
                    r1.y = HeightAt(r1.x, r1.z) + lift;

                    Tri(l0, l1, r0);
                    Tri(r0, l1, r1);
                }
            }

            public void AddRibbonFlat(List<Vector3> pts, float width, float lift)
            {
                if (pts == null || pts.Count < 2) return;
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    Vector3 a = pts[Mathf.Max(0, i - 1)];
                    Vector3 b = pts[Mathf.Min(pts.Count - 1, i + 1)];
                    Vector3 dir = b - a; dir.y = 0f;
                    if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
                    dir.Normalize();
                    Vector3 perp = new Vector3(dir.z, 0f, -dir.x) * width * 0.5f;

                    Vector3 p0 = pts[i], p1 = pts[i + 1];
                    Vector3 l0 = p0 - perp, r0 = p0 + perp;
                    Vector3 l1 = p1 - perp, r1 = p1 + perp;

                    l0.y = p0.y + lift;
                    r0.y = p0.y + lift;
                    l1.y = p1.y + lift;
                    r1.y = p1.y + lift;

                    Tri(l0, l1, r0);
                    Tri(r0, l1, r1);
                }
            }
        }
    }
}
