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
        bool _watcherDone;
        float _startUnscaled;
        int _lateFrame;
        int _killedLegacyComponents;
        int _hiddenLegacyRoots;
        int _disabledVolumes;
        readonly HashSet<int> _stoppedParticleIds = new HashSet<int>();
        readonly List<ParticleSystem> _suppressedParticles =
            new List<ParticleSystem>();
        Transform _root;
        readonly Dictionary<string, Material> _mats = new Dictionary<string, Material>();
        readonly List<Vector3> _occupied = new List<Vector3>();
        readonly List<Vector3> _housePos = new List<Vector3>();
        readonly List<Vector3> _townTrees = new List<Vector3>();

        static readonly string[] LegacyComponentPatterns =
        {
            "Overhaul", "Master", "Prompt12", "Sketchfab", "TownRival",
            "Rival", "WorldAmbience", "Weather", "Sandstorm", "Badai",
            "Fog", "Ambience", "VisualHD", "Scatter", "BiomeMexico",
            "ContinuousMap", "SetupWorld", "Environment", "MapPopulator",
            "Deco", "PropPlacer", "Town", "City",
            // Sistem visual lama terbukti dari QA runtime.
            "VisualFaseB", "HDOverlay"
        };

        static readonly string[] ProtectedTypeNames =
        {
            "OrganicMexicoOverhaul", "TerritoryManager", "TerritoryMarker",
            "BuildingPlacementSystem", "RoadPlacementSystem",
            "EconomyAndHeatManager", "PropCullingManager",
            "NavMeshSurface", "MobileIsometricCamera", "SaveLoadManager",
            "GameAudioManager", "DayNightCycleManager",
            "RivalCartelManager", "TownProsperityManager",
            "RegionalMayorSystem", "DiplomacyTurfWarSystem",
            "InformantNetworkSystem", "CustomScenarioSystem",
            "CourierFleet", "CourierVehicle", "Aircraft", "SeaVessel",
            "GameManager", "Canvas", "EventSystem"
        };

        static readonly string[] LegacyPrefixes =
        {
            "Pad_", "Batas", "Mesa", "Sungai", "Highway", "Pantai", "BusaPantai",
            "Bantaran", "Alang", "HutanKontinu", "JalanRayaKontinu", "JalanRaya",
            "SpurGerbang", "SungaiPantaiKontinu", "ContinuousMap", "BiomeMexico",
            "Pohon", "Pinus", "Palem", "Saguaro", "RumahAdobe", "Gereja",
            "NeutralTown", "KotaNetral", "KotaTepi", "Scatter", "Kontainer",
            "CraneTruss", "KakiCrane", "BoomCrane", "KabinCrane", "KabelCrane",
            "KontainerGantung", "NpcTraffic", "JembatanSpur", "KotaTepiJalan",
            "MasterOverhaul", "Prompt12", "Sketchfab", "TownRival",
            "Sandstorm", "Badai", "DebuBadai", "Fog", "Ambience", "Weather",
            "Visual", "Environment", "Deco", "Brokoli", "Proxy", "KotaLama",
            "HighwayLama", "M2", "P12", "P14", "SFCull", "HDOverlay"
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
            _startUnscaled = Time.unscaledTime;
            RenderSettings.fog = false;
            SweepLegacySystems();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void LateUpdate()
        {
            // DayNightCycleManager tetap hidup sebagai gameplay
            // siang-malam/badai, tetapi tidak boleh menghidupkan
            // kembali fog cokelat sesudah Update-nya.
            RenderSettings.fog = false;
            for (int i = _suppressedParticles.Count - 1; i >= 0; i--)
            {
                var ps = _suppressedParticles[i];
                if (ps == null)
                {
                    _suppressedParticles.RemoveAt(i);
                    continue;
                }
                if (ps.isPlaying || ps.particleCount > 0)
                    ps.Stop(true,
                        ParticleSystemStopBehavior.StopEmittingAndClear);
            }

            // Guard awal: bootstrap/stager Android yang spawn atau
            // mengaktifkan root belakangan tetap tertangkap. Watcher
            // coroutine di bawah adalah jalur utama 90 frame/3 detik.
            _lateFrame++;
            if (Time.unscaledTime - _startUnscaled < 12f &&
                _lateFrame % 15 == 0)
                SweepLegacySystems();
        }

        IEnumerator Start()
        {
            if (_done) yield break;
            _done = true;
            if (_startUnscaled <= 0f) _startUnscaled = Time.unscaledTime;

            RefreshRegionCache();
            SweepLegacySystems();
            StartCoroutine(LegacyWatcher());
            yield return null; // beri TerritoryManager/gameplay selesai init

            SyncBuildableZones();

            _root = new GameObject("OrganicMapRoot").transform;
            _root.SetParent(transform, false);

            BuildTerrain();
            SweepLegacySystems();
            yield return null;

            BuildWaterAndCoast();
            BuildHighwaysVisual();
            SweepLegacySystems();
            yield return null;

            CollectOccupied();
            BuildTowns();
            BuildForest();
            BuildBordersUnderTerritory();
            SweepLegacySystems();
            yield return null;

            RebuildNavMeshIfPossible();

            // Optimize: Combine meshes by material to reduce draw calls
            CombineMeshesByMaterial(_root);

            // Sapu final pada frame yang sama, SEBELUM frame
            // berikutnya: delta besar sesudah rebuild sinkron tidak
            // memberi kesempatan bootstrap tertunda (mis.
            // MasterOverhaul delay 1,7 detik) untuk Apply, dan log
            // SELESAI tidak hilang karena scene keburu berganti.
            SweepLegacySystems();

            var culling = FindFirstObjectByType<PropCullingManager>();
            if (culling != null) culling.RegisterRoot(_root);

            // Register gameplay markers for distance culling
            RegisterGameplayMarkersForCulling(culling);

            Debug.Log("ORGANIC_LEGACY_SWEEP killed=" +
                      _killedLegacyComponents +
                      " hiddenRoots=" + _hiddenLegacyRoots +
                      " volumesOff=" + _disabledVolumes +
                      " particlesStopped=" + _stoppedParticleIds.Count +
                      " fog=" + RenderSettings.fog);
            Debug.Log("ORGANIC_OVERHAUL_SELESAI");
        }

        IEnumerator LegacyWatcher()
        {
            int frame = 0;
            while (frame < 90 ||
                   Time.unscaledTime - _startUnscaled < 3f)
            {
                yield return null;
                frame++;
                if (frame % 15 == 0) SweepLegacySystems();
            }
            SweepLegacySystems();
            _watcherDone = true;
            Debug.Log("ORGANIC_WATCHER_SELESAI frames=" + frame +
                      " elapsed=" +
                      (Time.unscaledTime - _startUnscaled).ToString("0.00") +
                      "s killed=" + _killedLegacyComponents +
                      " hiddenRoots=" + _hiddenLegacyRoots +
                      " volumesOff=" + _disabledVolumes +
                      " particlesStopped=" + _stoppedParticleIds.Count);
        }

        void SweepLegacySystems()
        {
            KillAllLegacySystems();
            HideLegacyVisuals();
            SuppressFogAndParticles();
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
        void KillAllLegacySystems()
        {
            foreach (var b in FindObjectsByType<MonoBehaviour>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (b == null || b == this || !b.enabled) continue;
                var type = b.GetType();
                string typeName = type.Name;
                string fullName = type.FullName ?? typeName;
                string ns = type.Namespace ?? "";

                // Proteksi inti/gameplay/UI selalu menang atas pola.
                if (b is BuildingBase) continue;
                if (ns.StartsWith("GameTycoon.UI") ||
                    ns.StartsWith("UnityEngine.UI") ||
                    ns.StartsWith("UnityEngine.EventSystems")) continue;
                if (typeName.EndsWith("UI", StringComparison.Ordinal))
                    continue;
                if (typeName.IndexOf("SaveLoad",
                        StringComparison.OrdinalIgnoreCase) >= 0 ||
                    typeName.IndexOf("Audio",
                        StringComparison.OrdinalIgnoreCase) >= 0)
                    continue;

                bool isProtected = false;
                for (int i = 0; i < ProtectedTypeNames.Length; i++)
                    if (typeName == ProtectedTypeNames[i])
                    { isProtected = true; break; }
                if (isProtected) continue;

                for (int i = 0; i < LegacyComponentPatterns.Length; i++)
                {
                    if (fullName.IndexOf(LegacyComponentPatterns[i],
                            StringComparison.OrdinalIgnoreCase) < 0)
                        continue;
                    b.enabled = false;
                    _killedLegacyComponents++;
                    break;
                }
            }
        }

        void SuppressFogAndParticles()
        {
            RenderSettings.fog = false;

            foreach (var volume in FindObjectsByType<Volume>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (volume == null || !volume.enabled) continue;
                volume.enabled = false;
                _disabledVolumes++;
            }

            _suppressedParticles.Clear();
            foreach (var ps in FindObjectsByType<ParticleSystem>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (ps == null) continue;
                string names = ps.gameObject.name;
                for (Transform p = ps.transform.parent; p != null;
                     p = p.parent)
                    names += "/" + p.name;

                if (!ContainsAny(names, "Sand", "Badai", "Debu",
                        "Dust", "Fog", "Storm"))
                    continue;

                _suppressedParticles.Add(ps);
                if (ps.isPlaying || ps.particleCount > 0)
                    _stoppedParticleIds.Add(ps.GetInstanceID());
                ps.Stop(true,
                    ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        static bool ContainsAny(string value, params string[] needles)
        {
            for (int i = 0; i < needles.Length; i++)
                if (value.IndexOf(needles[i],
                        StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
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

            // NavMeshSurface bisa berada di bawah Environment lama;
            // jangan sampai ikut nonaktif sebelum rebuild.
            foreach (var s in FindObjectsByType<NavMeshSurface>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
                if (s != null) ProtectSubtree(s.transform, exact, ancestors);

            var scene = SceneManager.GetActiveScene();
            foreach (var rootGo in scene.GetRootGameObjects())
                HideRec(rootGo.transform, exact, ancestors,
                    rootGo.name.StartsWith("Environment"));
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

        void HideRec(Transform parent, HashSet<Transform> exact,
                     HashSet<Transform> anc, bool forceLegacy = false)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                Transform ch = parent.GetChild(i);
                if (ch == null) continue;
                string n = ch.name;

                if (n == "Ground" || n.StartsWith("Organic")) continue;
                if (exact.Contains(ch)) continue;

                // Environment_Peta1200 berisi ratusan primitif lama
                // bernama generik (Cube/Cylinder/Semak). Seluruh
                // subtree-nya legacy kecuali marker/border/reveal/
                // BuildingBase yang dilindungi di atas.
                bool childForce = forceLegacy ||
                                  n.StartsWith("Environment");
                if (anc.Contains(ch))
                {
                    HideRec(ch, exact, anc, childForce);
                    continue;
                }

                if (childForce || IsLegacyVisual(n))
                {
                    if (ch.gameObject.activeSelf)
                    {
                        ch.gameObject.SetActive(false);
                        _hiddenLegacyRoots++;
                    }
                    continue;
                }
                HideRec(ch, exact, anc, childForce);
            }
        }

        static bool IsLegacyVisual(string n)
        {
            if (n == "Ground" || n.StartsWith("Organic")) return false;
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

        /// <summary>
        /// Multi-octave FBM noise untuk terrain organik.
        /// Returns value in [-1, 1] range.
        /// </summary>
        static float Fbm(float x, float z, int octaves, float frequency, float lacunarity, float persistence)
        {
            float sum = 0f;
            float amp = 1f;
            float freq = frequency;
            float maxAmp = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Mathf.PerlinNoise(x * freq, z * freq) * amp;
                maxAmp += amp;
                amp *= persistence;
                freq *= lacunarity;
            }
            return sum / maxAmp;
        }

        /// <summary>
        /// Ridge noise untuk punggung gunung tajam.
        /// </summary>
        static float Ridge(float x, float z, int octaves, float frequency, float lacunarity, float persistence)
        {
            float sum = 0f;
            float amp = 1f;
            float freq = frequency;
            float maxAmp = 0f;
            for (int i = 0; i < octaves; i++)
            {
                float n = Mathf.PerlinNoise(x * freq, z * freq);
                n = 1f - Mathf.Abs(n * 2f - 1f);
                n = n * n;
                sum += n * amp;
                maxAmp += amp;
                amp *= persistence;
                freq *= lacunarity;
            }
            return sum / maxAmp;
        }

        public static float HeightAt(float x, float z)
        {
            EnsureRegions();

            float coast = CoastX(z);
            float h = 2f;

            // Base continental noise (large scale)
            float baseNoise = Fbm(x * 0.0018f + 100f, z * 0.0018f + 200f, 3, 1f, 2.0f, 0.5f);
            h += baseNoise * 6f;

            // Desert region: rolling dunes + rocky outcrops
            float desertMask = Smooth(130f, 300f, z);
            if (desertMask > 0.05f)
            {
                float dunes = Fbm(x * 0.008f + 50f, z * 0.006f + 80f, 4, 1f, 2.1f, 0.55f);
                float rocky = Ridge(x * 0.015f + 30f, z * 0.015f + 60f, 3, 1f, 2.2f, 0.5f);
                h += desertMask * (dunes * 12f + rocky * 8f);
            }

            // Sierra region: mountain ridges + valleys
            float sierraMask = Smooth(180f, 520f, x + 50f * Mathf.Sin(z * 0.006f));
            if (sierraMask > 0.05f)
            {
                float ridges = Ridge(x * 0.012f + 10f, z * 0.012f + 40f, 5, 1f, 2.0f, 0.45f);
                float valleys = Fbm(x * 0.009f + 200f, z * 0.009f + 300f, 4, 1f, 2.1f, 0.5f);
                h += sierraMask * (ridges * 45f + valleys * 10f);
            }

            // Southern hills
            float southMask = Smooth(-140f, -460f, z);
            if (southMask > 0.05f)
            {
                float hills = Fbm(x * 0.01f + 400f, z * 0.01f + 500f, 3, 1f, 2.0f, 0.5f);
                h += southMask * hills * 14f;
            }

            // Central lowlands: gentle undulations
            float centralMask = 1f - Mathf.Max(desertMask, Mathf.Max(sierraMask, southMask));
            if (centralMask > 0.05f)
            {
                float gentle = Fbm(x * 0.006f + 600f, z * 0.006f + 700f, 3, 1f, 2.0f, 0.5f);
                h += centralMask * gentle * 5f;
            }

            // Road flattening
            float dRoad = Mathf.Min(Mathf.Abs(x - HwyNsX(z)),
                Mathf.Min(Mathf.Abs(z - HwyEwNorthZ(x)), Mathf.Abs(z - HwyEwSouthZ(x))));
            h = Mathf.Lerp(0.4f, h, Smooth(10f, 28f, dRoad));

            // Buildable zones flat at y=0 with organic transition
            float flat = 0f;
            for (int i = 0; i < _centers.Length; i++)
            {
                float dx = Mathf.Abs(x - _centers[i].x);
                float dz = Mathf.Abs(z - _centers[i].y);
                float ox = Mathf.Max(0f, dx - _halves[i].x);
                float oz = Mathf.Max(0f, dz - _halves[i].y);
                if (ox <= 0f && oz <= 0f) { flat = 1f; break; }

                float dOut = Mathf.Sqrt(ox * ox + oz * oz);
                float warp = (baseNoise - 0.5f) * 35f;
                float f = 1f - Smooth(0f, 90f, Mathf.Max(0f, dOut + warp));
                if (f > flat) flat = f;
            }
            h = Mathf.Lerp(h, 0f, flat);

            // Rivers carved AFTER plateau so valleys aren't flattened by zones
            float dR = Mathf.Min(Mathf.Abs(z - RiverNorthZ(x)),
                                 Mathf.Abs(z - RiverSouthZ(x)));
            h = Mathf.Lerp(-4.6f, h, Smooth(14f, 44f, dR));

            // Coast/sea transition - wider, smoother blend
            h = Mathf.Lerp(-3.5f, h, Smooth(coast - 28f, coast + 45f, x));

            // Terrain skirt / border mountains at map edges (800x800 map = ±600 usable)
            float edgeDist = Mathf.Max(Mathf.Abs(x) - 570f, Mathf.Abs(z) - 570f);
            if (edgeDist > 0f)
            {
                float edgeNoise = Ridge(x * 0.02f + 800f, z * 0.02f + 900f, 4, 1f, 2.0f, 0.5f);
                h += Smooth(0f, 60f, edgeDist) * edgeNoise * 35f;
            }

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

            const int N = 200;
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
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = true;
        }

        static Color GroundColor(float x, float z)
        {
            // Multi-octave color variation matching terrain
            float baseN = Fbm(x * 0.003f + 1000f, z * 0.003f + 1100f, 3, 1f, 2.0f, 0.5f);
            float detailN1 = Mathf.PerlinNoise(x * 0.012f + 21f, z * 0.012f + 4f);
            float detailN2 = Mathf.PerlinNoise(x * 0.04f + 7f, z * 0.04f + 13f);
            float rockyN = Ridge(x * 0.02f + 50f, z * 0.02f + 80f, 3, 1f, 2.0f, 0.5f);

            // Biome base colors - warmer, more natural palette
            Color valleyGrass = Color.Lerp(new Color(0.22f, 0.35f, 0.14f), new Color(0.32f, 0.44f, 0.18f), detailN1);
            Color valleyRocky = Color.Lerp(new Color(0.38f, 0.34f, 0.26f), new Color(0.46f, 0.40f, 0.30f), rockyN);
            
            // Warm terracotta/ochre desert sand (not bright yellow)
            Color desertSand = Color.Lerp(
                new Color(0.68f, 0.48f, 0.28f),  // terracotta
                new Color(0.76f, 0.55f, 0.35f),  // warm ochre
                detailN1
            );
            Color desertRocky = Color.Lerp(
                new Color(0.58f, 0.42f, 0.30f),
                new Color(0.65f, 0.48f, 0.34f),
                rockyN
            );
            
            // Sierra: darker, cooler tones with rocky variation
            Color sierraBase = Color.Lerp(
                new Color(0.20f, 0.26f, 0.16f),
                new Color(0.34f, 0.32f, 0.24f),
                detailN2
            );
            Color sierraRocky = Color.Lerp(
                new Color(0.32f, 0.30f, 0.22f),
                new Color(0.42f, 0.38f, 0.28f),
                rockyN
            );

            // Southern hills
            Color southGrass = Color.Lerp(
                new Color(0.26f, 0.32f, 0.18f),
                new Color(0.35f, 0.40f, 0.22f),
                detailN1
            );

            float desertMask = Smooth(120f, 300f, z + (detailN2 - 0.5f) * 60f);
            float sierraMask = Smooth(170f, 480f, x + (detailN1 - 0.5f) * 90f);
            float southMask = Smooth(-140f, -460f, z);
            float centralMask = 1f - Mathf.Max(desertMask, Mathf.Max(sierraMask, southMask));

            Color c = valleyGrass;
            c = Color.Lerp(c, valleyRocky, rockyN * 0.4f);
            
            if (desertMask > 0.05f)
            {
                Color desertBlend = Color.Lerp(desertSand, desertRocky, rockyN * 0.5f);
                c = Color.Lerp(c, desertBlend, desertMask);
            }
            if (sierraMask > 0.05f)
            {
                Color sierraBlend = Color.Lerp(sierraBase, sierraRocky, rockyN * 0.6f);
                c = Color.Lerp(c, sierraBlend, sierraMask * 0.9f);
            }
            if (southMask > 0.05f)
            {
                c = Color.Lerp(c, southGrass, southMask);
            }

            // River banks - lush vegetation
            float dR = Mathf.Min(Mathf.Abs(z - RiverNorthZ(x)), Mathf.Abs(z - RiverSouthZ(x)));
            float riverInfluence = 1f - Mathf.Clamp01((dR - 8f) / 30f);
            if (riverInfluence > 0f)
            {
                Color riverColor = new Color(0.18f, 0.35f, 0.14f);
                c = Color.Lerp(c, riverColor, riverInfluence * 0.55f);
            }

            // Coast transition - smooth blend to warm sand
            float coast = CoastX(z);
            float coastDist = x - coast;
            float sandBlend = 1f - Mathf.Clamp01(coastDist / 55f);
            if (sandBlend > 0f)
            {
                // Warm beach sand
                Color beachSand = Color.Lerp(
                    new Color(0.78f, 0.65f, 0.42f),
                    new Color(0.84f, 0.72f, 0.50f),
                    detailN1
                );
                c = Color.Lerp(c, beachSand, sandBlend * 0.85f);
            }
            // Shallow water color blend
            if (coastDist < -5f)
            {
                float waterBlend = Mathf.Clamp01((-5f - coastDist) / 50f);
                Color shallowWater = new Color(0.22f, 0.42f, 0.44f);
                c = Color.Lerp(c, shallowWater, waterBlend * 0.7f);
            }
            // Deep water
            if (coastDist < -35f)
            {
                float deepBlend = Mathf.Clamp01((-35f - coastDist) / 60f);
                Color deepWater = new Color(0.10f, 0.28f, 0.32f);
                c = Color.Lerp(c, deepWater, deepBlend);
            }

            // Subtle global variation
            return c * (0.94f + baseN * 0.1f);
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
            var mbDeep = new MeshBuilder();

            foreach (bool north in new[] { true, false })
            {
                var mid = new List<Vector3>();
                for (float x = -590f; x <= 590f; x += 12f)
                {
                    float z = north ? RiverNorthZ(x) : RiverSouthZ(x);
                    mid.Add(new Vector3(x, -1.0f, z));
                }
                mbWater.AddRibbonFlat(mid, 26f, 0f);
                // Bank mengikuti lereng terrain hasil ukiran sungai,
                // bukan pita datar yang menelan air/membuat wedge.
                mbBank.AddRibbonGround(Offset(mid, 17f), 8f, 0.18f);
                mbBank.AddRibbonGround(Offset(mid, -17f), 8f, 0.18f);
                mbFoam.AddRibbonFlat(Offset(mid, 12.2f), 1.6f, 0.15f);
                mbFoam.AddRibbonFlat(Offset(mid, -12.2f), 1.6f, 0.15f);
            }

            // Coast with smooth, organic transition - higher resolution sampling
            var sand = new List<Vector3>();
            var shallow = new List<Vector3>();
            var foam = new List<Vector3>();
            var deep = new List<Vector3>();
            for (float z = -600f; z <= 600f; z += 6f) // 2x density for smoother curves
            {
                float cx = CoastX(z);
                sand.Add(new Vector3(cx + 6f, 0.05f, z));
                shallow.Add(new Vector3(cx - 22f, -0.7f, z));
                foam.Add(new Vector3(cx - 2f, -0.3f, z));
                deep.Add(new Vector3(cx - 55f, -2.5f, z));
            }
            mbSand.AddRibbonGround(sand, 38f, 0.1f);
            mbShallow.AddRibbonFlat(shallow, 52f, 0f);
            mbFoam.AddRibbonFlat(foam, 2.8f, 0.22f);
            mbDeep.AddRibbonFlat(deep, 120f, 0f);

            MeshGo(holder, "SungaiAir", mbWater, Mat("Mat_OrgWater", new Color(0.13f, 0.43f, 0.50f), 0.6f));
            MeshGo(holder, "SungaiBank", mbBank, Mat("Mat_OrgBank", new Color(0.50f, 0.44f, 0.30f), 0.08f));
            MeshGo(holder, "SungaiFoam", mbFoam, Mat("Mat_OrgFoam", new Color(0.85f, 0.92f, 0.90f), 0.2f, 0f, 0.55f));
            MeshGo(holder, "PantaiPasir", mbSand, Mat("Mat_OrgSand", new Color(0.82f, 0.72f, 0.52f), 0.08f));
            MeshGo(holder, "AirDangkal", mbShallow, Mat("Mat_OrgShallow", new Color(0.28f, 0.52f, 0.54f), 0.4f, 0f, 0.65f));
            MeshGo(holder, "AirDalam", mbDeep, Mat("Mat_OrgDeep", new Color(0.08f, 0.24f, 0.30f), 0.8f, 0f, 1f));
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
                Vector3 bridgePos = new Vector3(x, 0f, z);
                AddBridge(mbConc, mbSteel, mbAsphalt, mbDash, mbGravel, mbEdge,
                    bridgePos, 10.5f, north);
            }

            MeshGo(holder, "Aspal", mbAsphalt, Mat("Mat_OrgAsphalt", new Color(0.18f, 0.18f, 0.20f), 0.16f), true);
            MeshGo(holder, "Bahu", mbGravel, Mat("Mat_OrgGravel", new Color(0.52f, 0.45f, 0.34f), 0.06f), true);
            MeshGo(holder, "Tepi", mbEdge, Mat("Mat_OrgEdge", new Color(0.82f, 0.80f, 0.74f), 0.2f), true);
            MeshGo(holder, "Marka", mbDash, Mat("Mat_OrgDash", new Color(0.85f, 0.68f, 0.18f), 0.2f), true);
            MeshGo(holder, "BetonJembatan", mbConc, Mat("Mat_OrgConcrete", new Color(0.42f, 0.38f, 0.32f), 0.18f), true);
            MeshGo(holder, "BajaJembatan", mbSteel, Mat("Mat_OrgSteel", new Color(0.52f, 0.54f, 0.55f), 0.3f, 0.5f), true);
        }

        void AddBridge(MeshBuilder conc, MeshBuilder steel, MeshBuilder asphalt,
                       MeshBuilder dash, MeshBuilder gravel, MeshBuilder edge,
                       Vector3 pos, float width, bool north)
        {
            const float length = 54f;
            const float approachLen = 8f; // approach ramp overlap 2-3m + extra for smooth transition
            
            // === DECK: Light gray asphalt (not dark concrete) ===
            // Concrete base
            conc.AddBox(pos + new Vector3(0f, 0.70f, 0f),
                new Vector3(width, 0.45f, length), 0f);
            // Light gray asphalt deck surface
            asphalt.AddBox(pos + new Vector3(0f, 1.00f, 0f),
                new Vector3(width - 0.8f, 0.15f, length), 0f);

            // === APPROACH RAMPS: Extend 2-3m overlap onto road surface ===
            float approachOverlap = 2.5f;
            float totalApproach = approachLen + approachOverlap;
            
            // North approach (z+ direction)
            asphalt.AddBox(pos + new Vector3(0f, 0.95f, length * 0.5f + totalApproach * 0.5f),
                new Vector3(width - 0.8f, 0.15f, totalApproach), 0f);
            // Gravel shoulders on approach
            gravel.AddBox(pos + new Vector3(width * 0.5f - 1.5f, 0.4f, length * 0.5f + totalApproach * 0.5f),
                new Vector3(3.0f, 0.3f, totalApproach), 0f);
            gravel.AddBox(pos + new Vector3(-width * 0.5f + 1.5f, 0.4f, length * 0.5f + totalApproach * 0.5f),
                new Vector3(3.0f, 0.3f, totalApproach), 0f);
            // Edge lines on approach
            edge.AddBox(pos + new Vector3(width * 0.5f - 0.16f, 0.55f, length * 0.5f + totalApproach * 0.5f),
                new Vector3(0.32f, 0.1f, totalApproach), 0f);
            edge.AddBox(pos + new Vector3(-width * 0.5f + 0.16f, 0.55f, length * 0.5f + totalApproach * 0.5f),
                new Vector3(0.32f, 0.1f, totalApproach), 0f);

            // South approach (z- direction)
            asphalt.AddBox(pos + new Vector3(0f, 0.95f, -length * 0.5f - totalApproach * 0.5f),
                new Vector3(width - 0.8f, 0.15f, totalApproach), 0f);
            gravel.AddBox(pos + new Vector3(width * 0.5f - 1.5f, 0.4f, -length * 0.5f - totalApproach * 0.5f),
                new Vector3(3.0f, 0.3f, totalApproach), 0f);
            gravel.AddBox(pos + new Vector3(-width * 0.5f + 1.5f, 0.4f, -length * 0.5f - totalApproach * 0.5f),
                new Vector3(3.0f, 0.3f, totalApproach), 0f);
            edge.AddBox(pos + new Vector3(width * 0.5f - 0.16f, 0.55f, -length * 0.5f - totalApproach * 0.5f),
                new Vector3(0.32f, 0.1f, totalApproach), 0f);
            edge.AddBox(pos + new Vector3(-width * 0.5f + 0.16f, 0.55f, -length * 0.5f - totalApproach * 0.5f),
                new Vector3(0.32f, 0.1f, totalApproach), 0f);

            // === MARKINGS: Yellow/white lines on deck ===
            // Edge lines (white)
            foreach (float sx in new[] { -1f, 1f })
                dash.AddBox(pos + new Vector3(sx * (width * 0.5f - 0.4f), 1.08f, 0f),
                    new Vector3(0.15f, 0.03f, length), 0f);
            // Center dashed line (yellow)
            for (float z = -length * 0.5f + 3f;
                 z <= length * 0.5f - 3f; z += 6f)
                dash.AddBox(pos + new Vector3(0f, 1.09f, z),
                    new Vector3(0.3f, 0.03f, 3f), 0f);

            // === RAILINGS: Clear side railings (not solid black blocks) ===
            foreach (float sx in new[] { -1f, 1f })
            {
                float rx = sx * (width * 0.5f - 0.3f);
                // Top rail - light gray steel
                steel.AddBox(pos + new Vector3(rx, 1.65f, 0f),
                    new Vector3(0.12f, 0.12f, length), 0f);
                // Mid rail
                steel.AddBox(pos + new Vector3(rx, 1.25f, 0f),
                    new Vector3(0.08f, 0.08f, length), 0f);
                // Posts every 4m
                for (float z = -length * 0.5f + 2f;
                     z <= length * 0.5f - 2f; z += 4f)
                    steel.AddBox(pos + new Vector3(rx, 1.25f, z),
                        new Vector3(0.14f, 0.6f, 0.14f), 0f);
                // Approach railings
                for (float z = length * 0.5f + 2f; z <= length * 0.5f + totalApproach - 2f; z += 4f)
                    steel.AddBox(pos + new Vector3(rx, 1.05f, z),
                        new Vector3(0.14f, 0.6f, 0.14f), 0f);
                for (float z = -length * 0.5f - totalApproach + 2f; z <= -length * 0.5f - 2f; z += 4f)
                    steel.AddBox(pos + new Vector3(rx, 1.05f, z),
                        new Vector3(0.14f, 0.6f, 0.14f), 0f);
            }

            // === PIERS: Tapered concrete piers ===
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                conc.AddBox(pos + new Vector3(sx * 3.6f, -1.85f, sz * 11f),
                    new Vector3(1.25f, 5.3f, 1.25f), 0f);
            // Pier caps
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
                conc.AddBox(pos + new Vector3(sx * 3.6f, 1.1f, sz * 11f),
                    new Vector3(1.4f, 0.3f, 1.4f), 0f);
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
            var plaza = new MeshBuilder(); // alun-alun/plaza center
            var walls = new[] { wall1, wall2, wall3, wall4 };

            var rng = new System.Random(7411);

            for (int r = 0; r < _centers.Length; r++)
            {
                Vector2 c = _centers[r];
                Vector2 h = _halves[r];
                int target = Mathf.Clamp(Mathf.RoundToInt((h.x + h.y) * 0.18f), 30, 55); // more houses
                int placed = 0, attempts = 0;

                // Alun-alun/plaza di tengah kota
                float plazaSize = Mathf.Min(h.x, h.y) * 0.35f;
                plaza.AddBox(new Vector3(c.x, 0.15f, c.y),
                    new Vector3(plazaSize, 0.3f, plazaSize), 0f);
                // Tile pattern untuk plaza
                for (float px = -plazaSize * 0.45f; px <= plazaSize * 0.45f; px += plazaSize * 0.2f)
                    for (float pz = -plazaSize * 0.45f; pz <= plazaSize * 0.45f; pz += plazaSize * 0.2f)
                        plaza.AddBox(new Vector3(c.x + px, 0.18f, c.y + pz),
                            new Vector3(plazaSize * 0.09f, 0.05f, plazaSize * 0.09f), 0f);

                // Organic cluster menggunakan Poisson-disc-like sampling dengan density falloff
                var candidates = new List<Vector2>();
                var active = new List<Vector2>();
                
                // Seed dengan beberapa titik dekat center (dense core)
                for (int seed = 0; seed < 8; seed++)
                {
                    float ang = seed * Mathf.PI * 0.25f + (float)rng.NextDouble() * 0.3f;
                    float rad = 12f + (float)rng.NextDouble() * 18f;
                    candidates.Add(new Vector2(c.x + Mathf.Cos(ang) * rad, c.y + Mathf.Sin(ang) * rad));
                }
                // Tambah kandidat random di area buildable
                for (int i = 0; i < 200; i++)
                {
                    float ang = (float)(rng.NextDouble() * Math.PI * 2f);
                    float rad = 0.3f + (float)rng.NextDouble() * 0.65f;
                    float x = c.x + Mathf.Cos(ang) * rad * (h.x - 10f);
                    float z = c.y + Mathf.Sin(ang) * rad * (h.y - 10f);
                    candidates.Add(new Vector2(x, z));
                }

                // Shuffle candidates
                for (int i = candidates.Count - 1; i > 0; i--)
                {
                    int j = rng.Next(i + 1);
                    (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
                }

                float minDist = 10f; // minimum jarak antar rumah
                float plazaRadius = plazaSize * 0.6f;

                foreach (var cand in candidates)
                {
                    if (placed >= target) break;
                    attempts++;
                    if (attempts > 2000) break;

                    float x = cand.x, z = cand.y;

                    // Bounds check
                    if (Mathf.Abs(x - c.x) > h.x - 8f || Mathf.Abs(z - c.y) > h.y - 8f) continue;

                    // Plaza radius - keep clear for plaza
                    float dc = Mathf.Sqrt((x - c.x) * (x - c.x) + (z - c.y) * (z - c.y));
                    if (dc < plazaRadius) continue;

                    // Density falloff: higher density near center, sparser at edges
                    float density = Mathf.Lerp(1f, 0.25f, Mathf.Clamp01(dc / (Mathf.Max(h.x, h.y) * 0.7f)));
                    if (rng.NextDouble() > density) continue; // reject based on distance from center

                    if (NearHighway(x, z, 14f)) continue;
                    if (NearAny(x, z, _occupied, 20f)) continue;
                    if (NearAny(x, z, _housePos, minDist)) continue;

                    // Orient rumah mengikuti kontur (menghadap ke center/plaza)
                    float toCenterAng = Mathf.Atan2(c.y - z, c.x - x);
                    float yaw = toCenterAng * Mathf.Rad2Deg + (float)(rng.NextDouble() - 0.5) * 25f;

                    float w = 5.5f + (float)rng.NextDouble() * 4.5f;
                    float d = 5.0f + (float)rng.NextDouble() * 3.5f;
                    float hh = 3.5f + (float)rng.NextDouble() * 2.5f;
                    if (dc < plazaRadius * 2f && rng.NextDouble() < 0.15f) hh += 3f; // taller near plaza

                    var wb = walls[rng.Next(0, 4)];
                    // Plinth/zoclo batu gelap 0,8 m agar dasar rumah terbaca di pasir
                    detail.AddBox(new Vector3(x, 0.4f, z),
                        new Vector3(w + 0.7f, 0.8f, d + 0.7f), yaw);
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

                    if (rng.NextDouble() < 0.4)
                    {
                        float ta = (float)(rng.NextDouble() * Math.PI * 2f);
                        float tr = 5f + (float)rng.NextDouble() * 7f;
                        _townTrees.Add(new Vector3(x + Mathf.Cos(ta) * tr, 0f, z + Mathf.Sin(ta) * tr));
                    }
                }

                // Secondary pass: fill gaps near placed houses (organic growth)
                for (int pass = 0; pass < 2 && placed < target; pass++)
                {
                    var existing = new List<Vector3>(_housePos);
                    foreach (var hp in existing)
                    {
                        if (placed >= target) break;
                        for (int sp = 0; sp < 3; sp++)
                        {
                            float ang = (float)(rng.NextDouble() * Math.PI * 2f);
                            float rad = 8f + (float)rng.NextDouble() * 12f;
                            float x = hp.x + Mathf.Cos(ang) * rad;
                            float z = hp.z + Mathf.Sin(ang) * rad;
                            
                            if (Mathf.Abs(x - c.x) > h.x - 8f || Mathf.Abs(z - c.y) > h.y - 8f) continue;
                            float dc = Mathf.Sqrt((x - c.x) * (x - c.x) + (z - c.y) * (z - c.y));
                            if (dc < plazaRadius) continue;
                            if (NearHighway(x, z, 12f)) continue;
                            if (NearAny(x, z, _occupied, 18f)) continue;
                            if (NearAny(x, z, _housePos, minDist * 0.85f)) continue;
                            
                            float toCenterAng = Mathf.Atan2(c.y - z, c.x - x);
                            float yaw = toCenterAng * Mathf.Rad2Deg + (float)(rng.NextDouble() - 0.5) * 20f;
                            float w = 5.5f + (float)rng.NextDouble() * 4.5f;
                            float d = 5.0f + (float)rng.NextDouble() * 3.5f;
                            float hh = 3.5f + (float)rng.NextDouble() * 2.2f;
                            
                            var wb = walls[rng.Next(0, 4)];
                            detail.AddBox(new Vector3(x, 0.4f, z), new Vector3(w + 0.7f, 0.8f, d + 0.7f), yaw);
                            wb.AddBox(new Vector3(x, hh * 0.5f, z), new Vector3(w, hh, d), yaw);
                            (rng.Next(0, 2) == 0 ? roofA : roofB).AddPrism(new Vector3(x, hh, z), w + 1.1f, d + 1.1f, 1.8f, yaw);
                            
                            Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                            detail.AddBox(new Vector3(x, 0f, z) + fwd * (d * 0.5f) + Vector3.up * 1.6f, new Vector3(1.4f, 3.1f, 0.15f), yaw);
                            
                            _housePos.Add(new Vector3(x, 0f, z));
                            placed++;
                        }
                    }
                }
            }

            MeshGo(holder, "AlunAlun", plaza, Mat("Mat_OrgPlaza", new Color(0.55f, 0.48f, 0.38f), 0.1f), true);
            MeshGo(holder, "Dinding1", wall1, Mat("Mat_OrgWall1", new Color(0.92f, 0.88f, 0.78f), 0.12f), true);
            MeshGo(holder, "Dinding2", wall2, Mat("Mat_OrgWall2", new Color(0.80f, 0.64f, 0.46f), 0.12f), true);
            MeshGo(holder, "Dinding3", wall3, Mat("Mat_OrgWall3", new Color(0.62f, 0.34f, 0.22f), 0.12f), true);
            MeshGo(holder, "Dinding4", wall4, Mat("Mat_OrgWall4", new Color(0.42f, 0.52f, 0.58f), 0.12f), true);
            MeshGo(holder, "AtapA", roofA, Mat("Mat_OrgRoofA", new Color(0.54f, 0.30f, 0.20f), 0.12f), true);
            MeshGo(holder, "AtapB", roofB, Mat("Mat_OrgRoofB", new Color(0.62f, 0.38f, 0.25f), 0.12f), true);
            MeshGo(holder, "Detail", detail, Mat("Mat_OrgDetail", new Color(0.20f, 0.18f, 0.16f), 0.16f), true);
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

            // Clustered groves menggunakan Poisson-disc sampling untuk natural clustering
            var groveCenters = new List<Vector2>();
            int numGroves = 180;
            for (int g = 0; g < numGroves; g++)
            {
                for (int attempt = 0; attempt < 50; attempt++)
                {
                    float x = (float)(rng.NextDouble() * 2 - 1) * 560f;
                    float z = (float)(rng.NextDouble() * 2 - 1) * 560f;

                    if (x < CoastX(z) + 40f) continue;
                    if (InsideAnyZone(x, z, 15f)) continue;
                    if (NearHighway(x, z, 25f)) continue;
                    if (Mathf.Abs(z - RiverNorthZ(x)) < 30f ||
                        Mathf.Abs(z - RiverSouthZ(x)) < 30f) continue;

                    float gy = HeightAt(x, z);
                    if (gy < 0.5f) continue;

                    bool tooClose = false;
                    foreach (var gc in groveCenters)
                    {
                        float dx = x - gc.x, dz = z - gc.y;
                        if (dx * dx + dz * dz < 120f * 120f) { tooClose = true; break; }
                    }
                    if (!tooClose)
                    {
                        groveCenters.Add(new Vector2(x, z));
                        break;
                    }
                }
            }

            // Tambah grove di lereng bukit dan bantaran sungai
            for (int r = 0; r < _centers.Length; r++)
            {
                Vector2 c = _centers[r];
                Vector2 h = _halves[r];
                for (int gc = 0; gc < 8; gc++)
                {
                    float ang = (float)(rng.NextDouble() * Math.PI * 2f);
                    float rad = h.x * 0.6f + (float)rng.NextDouble() * h.x * 0.5f;
                    float x = c.x + Mathf.Cos(ang) * rad;
                    float z = c.y + Mathf.Sin(ang) * rad;
                    if (Mathf.Abs(x) > 570f || Mathf.Abs(z) > 570f) continue;
                    if (x < CoastX(z) + 30f) continue;
                    if (NearHighway(x, z, 20f)) continue;
                    if (Mathf.Abs(z - RiverNorthZ(x)) < 25f || Mathf.Abs(z - RiverSouthZ(x)) < 25f) continue;
                    float gy = HeightAt(x, z);
                    if (gy < 0.3f) continue;
                    groveCenters.Add(new Vector2(x, z));
                }
            }

            // Riverine groves along rivers
            foreach (bool north in new[] { true, false })
            {
                for (float x = -550f; x <= 550f; x += 80f + (float)rng.NextDouble() * 60f)
                {
                    float z = north ? RiverNorthZ(x) : RiverSouthZ(x);
                    float offset = (float)(rng.NextDouble() - 0.5) * 60f;
                    z += offset;
                    if (x < CoastX(z) + 30f) continue;
                    if (InsideAnyZone(x, z, 10f)) continue;
                    float gy = HeightAt(x, z);
                    if (gy < 0.2f) continue;
                    groveCenters.Add(new Vector2(x, z));
                }
            }

            // Place trees in clustered groves
            foreach (var gc in groveCenters)
            {
                int treesInGrove = 8 + rng.Next(12); // 8-19 trees per grove
                float groveRadius = 15f + (float)rng.NextDouble() * 20f;
                
                for (int t = 0; t < treesInGrove && placed < 2200; t++)
                {
                    float ang = (float)(rng.NextDouble() * Math.PI * 2f);
                    float rad = (float)rng.NextDouble() * groveRadius;
                    float x = gc.x + Mathf.Cos(ang) * rad;
                    float z = gc.y + Mathf.Sin(ang) * rad;

                    if (Mathf.Abs(x) > 585f || Mathf.Abs(z) > 585f) continue;
                    if (x < CoastX(z) + 22f) continue;
                    if (InsideAnyZone(x, z, -5f)) continue; // allow some trees near zone edges
                    if (NearHighway(x, z, 15f)) continue;
                    if (Mathf.Abs(z - RiverNorthZ(x)) < 18f ||
                        Mathf.Abs(z - RiverSouthZ(x)) < 18f) continue;

                    float gy = HeightAt(x, z);
                    if (gy < 0.3f) continue;

                    float s = 0.7f + (float)rng.NextDouble() * 0.7f;
                    bool desert = Smooth(130f, 300f, z) > 0.6f;
                    AddTree(trunk, dark, olive, pine, x, z, s, rng, desert);
                    placed++;
                }
            }

            // Semak rendah (termasuk dalam region, hindari pusat kota)
            for (int i = 0; i < 1800; i++)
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

                float s = 0.5f + (float)rng.NextDouble() * 0.6f;
                scrub.AddBall(new Vector3(x, gy + 0.5f * s, z),
                    new Vector3(1.5f, 1.0f, 1.5f) * s, rng.Next(0, 360), 6, 4);
            }

            MeshGo(holder, "Batang", trunk, Mat("Mat_OrgTrunk", new Color(0.28f, 0.20f, 0.13f), 0.1f), true);
            MeshGo(holder, "TajukGelap", dark, Mat("Mat_OrgDarkGreen", new Color(0.12f, 0.22f, 0.12f), 0.08f), true);
            MeshGo(holder, "TajukZaitun", olive, Mat("Mat_OrgOlive", new Color(0.22f, 0.30f, 0.15f), 0.08f), true);
            MeshGo(holder, "Pinus", pine, Mat("Mat_OrgPine", new Color(0.10f, 0.20f, 0.14f), 0.08f), true);
            MeshGo(holder, "Semak", scrub, Mat("Mat_OrgScrub", new Color(0.34f, 0.33f, 0.20f), 0.08f), true);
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
            var surfaces = FindObjectsByType<NavMeshSurface>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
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

        void MeshGo(Transform parent, string name, MeshBuilder mb, Material mat,
                    bool castShadow = false)
        {
            if (mb == null || mb.VertCount == 0) return;
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadow
                ? ShadowCastingMode.On
                : ShadowCastingMode.Off;
            r.receiveShadows = true;
        }

        // ------------------------------------------------ draw call optimization
        void CombineMeshesByMaterial(Transform root)
        {
            var renderers = root.GetComponentsInChildren<MeshRenderer>();
            if (renderers == null || renderers.Length == 0) return;

            // Group by shared material
            var materialGroups = new Dictionary<Material, List<MeshFilter>>();
            foreach (var mr in renderers)
            {
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mat = mr.sharedMaterial;
                if (mat == null) continue;
                if (!materialGroups.ContainsKey(mat))
                    materialGroups[mat] = new List<MeshFilter>();
                materialGroups[mat].Add(mf);
            }

            int combinedCount = 0;
            int originalDrawCalls = renderers.Length;
            foreach (var kvp in materialGroups)
            {
                var mat = kvp.Key;
                var filters = kvp.Value;
                if (filters.Count <= 1) continue;

                var combine = new CombineInstance[filters.Count];
                for (int i = 0; i < filters.Count; i++)
                {
                    combine[i].mesh = filters[i].sharedMesh;
                    combine[i].transform = filters[i].transform.localToWorldMatrix;
                }

                var combinedMesh = new Mesh { name = "Combined_" + mat.name };
                combinedMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                combinedMesh.CombineMeshes(combine, true, true);

                // Create single combined object
                var go = new GameObject("Combined_" + mat.name);
                go.transform.SetParent(root, false);
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = combinedMesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = true;

                // Disable original renderers
                foreach (var f in filters)
                {
                    if (f != null && f.gameObject != go)
                        f.GetComponent<MeshRenderer>().enabled = false;
                }
                combinedCount++;
            }
            Debug.Log("ORGANIC_MESH_COMBINE groups=" + combinedCount +
                      " originalDrawCalls=" + originalDrawCalls +
                      " estimatedNewDrawCalls=" + (originalDrawCalls - combinedCount));
        }

        void RegisterGameplayMarkersForCulling(PropCullingManager culling)
        {
            if (culling == null) return;

            // Find all gameplay marker roots that need distance culling
            var markerTypes = new[]
            {
                "TerritoryMarker",
                "InformantNetwork",
                "MarkasRival",
                "RivalBase",
                "TurfWar",
                "DiplomacyMarker",
                "CourierMarker",
                "AircraftMarker",
                "SeaVesselMarker"
            };

            int registered = 0;
            foreach (var typeName in markerTypes)
            {
                var assemblies = System.AppDomain.CurrentDomain.GetAssemblies();
                foreach (var asm in assemblies)
                {
                    var type = asm.GetType(typeName);
                    if (type == null) continue;
                    var instances = FindObjectsByType(type, FindObjectsInactive.Include, FindObjectsSortMode.None);
                    foreach (var inst in instances)
                    {
                        var mb = inst as MonoBehaviour;
                        if (mb != null && mb.transform != null)
                        {
                            culling.RegisterRoot(mb.transform);
                            registered++;
                        }
                    }
                }
            }

            // Also register any TerritoryManager region markers
            var tm = TerritoryManager.Instance ?? FindFirstObjectByType<TerritoryManager>();
            if (tm != null && tm.regions != null)
            {
                foreach (var r in tm.regions)
                {
                    if (r.markerRoot != null) culling.RegisterRoot(r.markerRoot.transform);
                    if (r.borderRoot != null) culling.RegisterRoot(r.borderRoot.transform);
                }
            }

            Debug.Log("ORGANIC_MARKER_CULLING registered=" + registered);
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

// === INSPECTOR SETUP ===
// 1. Attach OrganicMexicoOverhaul to a GameObject in the Main scene (auto-bootstraps via RuntimeInitializeOnLoadMethod)
// 2. Ensure PropCullingManager exists in scene for distance culling of props/markers
// 3. TerritoryManager must be present for region sync (regions array with center/half)
// 4. BuildingPlacementSystem must be present for buildable zones sync
// 5. MobileIsometricCamera should exist for camera-aware culling radius
// 6. NavMeshSurface(s) in scene for automatic rebuild after terrain generation
// 7. All materials created at runtime via Mat() helper - no manual material assignment needed
// 8. Legacy systems auto-disabled by name patterns - ensure no custom scripts use blocked prefixes
// 9. For Android: PlayerSettings → minSdkVersion 24, targetSdkVersion 34, IL2CPP, Strip Engine Code = High
