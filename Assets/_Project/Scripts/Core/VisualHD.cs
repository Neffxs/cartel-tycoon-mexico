using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>
    /// Upgrade detail &amp; ketajaman HD (runtime, scene tidak
    /// disimpan ulang): material PBR prosedural menggantikan
    /// permukaan polos, pencahayaan Golden Hour Sinaloa + ACES
    /// + Bloom halus, air beranimasi + busa, micro-props
    /// (alas beton, peti/drum, AC atap, lampu jalan, tiang
    /// listrik), scatter berkelompok, asap cerobong.
    /// Semua prop visual-only (tanpa collider) di bawah satu
    /// root yang didaftarkan ke PropCullingManager.
    /// Post di Android mengikuti preset grafis dan baru
    /// dinyalakan setelah staging AndroidSceneStager selesai,
    /// agar frame pertama tetap ringan seperti sebelumnya.
    /// </summary>
    public class VisualHD : MonoBehaviour
    {
        public static VisualHD Instance { get; private set; }

        static readonly Dictionary<string, string> Swap =
            new Dictionary<string, string>
        {
            { "Peta1200_Terrain", "Mat_Terrain" },
            { "Env_TerrainGurun", "Mat_Terrain" },
            { "Tanah", "Mat_Terrain" },
            { "Bld_PasirTeluk", "Mat_Terrain" },
            { "Bld_MenuPasir", "Mat_Terrain" },
            { "Peta1200_Mesa", "Mat_Batu" },
            { "Env_MesaBatu", "Mat_Batu" },
            { "Bld_MenuMesa", "Mat_Batu" },
            { "Bld_MenuMesa2", "Mat_BatuGelap" },
            { "Bld_MenuBatu", "Mat_BatuGelap" },
            { "Bld_KarangTeluk", "Mat_BatuGelap" },
            { "Peta1200_Highway", "Mat_Aspal" },
            { "Env_Highway", "Mat_Aspal" },
            { "Bld_Asphalt", "Mat_Aspal" },
            { "Env_JalanTanah", "Mat_JalanTanah" },
            { "Bld_JalanTanahPeta", "Mat_JalanTanah" },
            { "Bld_Stucco", "Mat_Stucco" },
            { "Bld_Adobe", "Mat_Adobe" },
            { "Bld_AdobeRosa", "Mat_AdobeRosa" },
            { "Bld_StuccoSafeHouse", "Mat_Stucco" },
            { "Bld_KremMedia", "Mat_Krem" },
            { "Bld_KremPemadam", "Mat_Krem" },
            { "Bld_BataPemadam", "Mat_Bata" },
            { "Bld_DindingStasiun", "Mat_Adobe" },
            { "Env_AtapMerah", "Mat_Genteng" },
            { "Bld_Terracotta", "Mat_Genteng" },
            { "Bld_Corrugated", "Mat_Seng" },
            { "Bld_KanopiStasiun", "Mat_Seng" },
            { "Bld_Wood", "Mat_Kayu" },
            { "Bld_DarkWood", "Mat_KayuGelap" },
            { "Env_KayuMenara", "Mat_Kayu" },
            { "Bld_PapanKereta", "Mat_Kayu" },
            { "Bld_Concrete", "Mat_Beton" },
            { "Bld_Steel", "Mat_Metal" },
            { "Bld_PelatBaja", "Mat_Metal" },
            { "Bld_TangkiAir", "Mat_Metal" },
            { "Bld_PitaTangki", "Mat_MetalKarat" },
            { "Bld_KargoKarat", "Mat_MetalKarat" },
            { "Bld_RollDoor", "Mat_Seng" },
            { "Bld_KacaFintech", "Mat_Kaca" },
            { "Bld_KacaFintechTerang", "Mat_Kaca" },
            { "Bld_WindowTeal", "Mat_Kaca" },
            { "Bld_WindowWarm", "Mat_KacaHangat" },
            { "Bld_OceanPeta", "Mat_Air" },
            { "Bld_SungaiPeta", "Mat_Air" },
            { "Bld_Water", "Mat_Air" },
            { "Bld_RumputSafeHouse", "Mat_Rumput" },
            { "Bld_Kontainer0", "Mat_KontainerMerah" },
            { "Bld_Kontainer1", "Mat_KontainerBiru" },
            { "Bld_Kontainer2", "Mat_KontainerHijau" },
            { "Bld_Kontainer3", "Mat_KontainerKuning" },
            { "Bld_KontainerHijau", "Mat_KontainerHijau" },
            { "Bld_KontainerMerah", "Mat_KontainerMerah" },
            { "Bld_KontainerLaut0", "Mat_KontainerMerah" },
            { "Bld_KontainerLaut1", "Mat_KontainerBiru" },
            { "Bld_KontainerLaut2", "Mat_KontainerHijau" },
            { "Bld_KontainerLaut3", "Mat_KontainerKuning" },
            { "Bld_KontainerLaut4", "Mat_KontainerBiru" },
            { "Bld_KontainerLaut5", "Mat_KontainerMerah" },
        };

        readonly Dictionary<string, Material> _mats =
            new Dictionary<string, Material>();
        Material _water, _foam;
        Volume _volume;
        Bloom _bloom;
        float _postTimer = 1.2f;
        bool _postApplied;
        int _preset = 1; // Medium

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded += (s, m) => TryCreate(s);
            TryCreate(SceneManager.GetActiveScene());
        }

        static void TryCreate(Scene scene)
        {
            if (scene.name != "Main" && scene.name != "MainMenu")
                return;
            if (FindFirstObjectByType<VisualHD>() != null) return;
            new GameObject("VisualHDBootstrap")
                .AddComponent<VisualHD>();
        }

        static void Kill(Object o)
        {
            if (o == null) return;
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        Material Mat(string name)
        {
            if (_mats.TryGetValue(name, out var m)) return m;
            m = Resources.Load<Material>("HD/" + name);
            _mats[name] = m;
            return m;
        }

        void Awake()
        {
            Instance = this;
            QualitySettings.anisotropicFiltering =
                AnisotropicFiltering.Enable; // PerTexture
            Apply();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Jalankan upgrade (juga dipanggil perekam foto).</summary>
        bool _applied;
        public void Apply()
        {
            if (_applied) return;
            _applied = true;
            int swapped = SwapMaterials();
            GoldenHour();
            BuildVolume();
            var root = new GameObject("VisualHDProps");
            root.transform.SetParent(transform, false);
            int props = 0;
            bool main = SceneManager.GetActiveScene().name == "Main";
            if (main)
            {
                props += BuildingProps(root.transform);
                props += HighwayProps(root.transform);
                props += TownProps(root.transform);
                props += Scatter(root.transform, 46, 560f);
                props += WaterFoam(root.transform);
                props += ChimneySmoke(root.transform);
            }
            else
            {
                props += Scatter(root.transform, 10, 55f);
                props += WaterFoam(root.transform);
            }
            var culling = FindFirstObjectByType<PropCullingManager>();
            if (culling != null && main)
                culling.RegisterRoot(root.transform);
            Debug.Log("VISUAL_HD scene=" +
                      SceneManager.GetActiveScene().name +
                      " materialDiganti=" + swapped +
                      " props=" + props);
        }

        int SwapMaterials()
        {
            int count = 0;
            foreach (var r in FindObjectsByType<Renderer>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (r is ParticleSystemRenderer) continue;
                if (r.GetComponent<TextMesh>() != null) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null) continue;
                    string n = mats[i].name.Replace(" (Instance)", "");
                    if (Swap.TryGetValue(n, out string target))
                    {
                        // Mesh Ground ber-vertex-color gelap:
                        // varian tint terang agar pasir terbaca.
                        if (r.gameObject.name == "Ground" &&
                            target == "Mat_Terrain")
                            target = "Mat_TerrainGround";
                        var m = Mat(target);
                        if (m != null && mats[i] != m)
                        {
                            mats[i] = m;
                            changed = true;
                            count++;
                        }
                    }
                }
                if (changed) r.sharedMaterials = mats;
            }
            _water = Mat("Mat_Air");
            _foam = Mat("Mat_Busa");
            return count;
        }

        void GoldenHour()
        {
            foreach (var light in FindObjectsByType<Light>(
                         FindObjectsSortMode.None))
            {
                if (light.type != LightType.Directional) continue;
                light.color = new Color(1f, 0.886f, 0.69f); // #FFE2B0
                if (light.intensity < 1.2f) light.intensity = 1.45f;
                light.shadowStrength = 0.82f;
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor =
                new Color(0.42f, 0.50f, 0.66f);   // biru-abu
            RenderSettings.ambientEquatorColor =
                new Color(0.62f, 0.54f, 0.44f);
            RenderSettings.ambientGroundColor =
                new Color(0.38f, 0.30f, 0.22f);
            if (SceneManager.GetActiveScene().name == "MainMenu")
            {
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.Linear;
                RenderSettings.fogColor =
                    new Color(0.93f, 0.78f, 0.58f);
                RenderSettings.fogStartDistance = 90f;
                RenderSettings.fogEndDistance = 340f;
            }
        }

        void BuildVolume()
        {
            var profile = ScriptableObject.CreateInstance<VolumeProfile>();
            var tone = profile.Add<Tonemapping>();
            tone.mode.overrideState = true;
            tone.mode.value = TonemappingMode.ACES;
            var color = profile.Add<ColorAdjustments>();
            color.contrast.overrideState = true;
            color.contrast.value = 8f;
            color.saturation.overrideState = true;
            color.saturation.value = 10f;
            color.postExposure.overrideState = true;
            color.postExposure.value = 0.0f;
            _bloom = profile.Add<Bloom>();
            _bloom.threshold.overrideState = true;
            _bloom.threshold.value = 1.05f;
            _bloom.intensity.overrideState = true;
            _bloom.intensity.value = 0.32f;
            _bloom.scatter.overrideState = true;
            _bloom.scatter.value = 0.55f;
            var go = new GameObject("VisualHDVolume");
            go.transform.SetParent(transform, false);
            _volume = go.AddComponent<Volume>();
            _volume.isGlobal = true;
            _volume.priority = 50f;
            _volume.profile = profile;
        }

        /// <summary>Preset grafis dari GameSettingsManager:
        /// 0 Rendah (post mati), 1 Sedang (ACES, bloom tipis),
        /// 2 Tinggi (ACES + bloom). Editor/desktop selalu penuh.</summary>
        public void ApplyPost(int preset)
        {
            _preset = preset;
            _postApplied = false;
            _postTimer = Mathf.Min(_postTimer, 0.05f);
        }

        void Update()
        {
            float t = Time.time;
            if (_water != null)
            {
                _water.SetTextureOffset("_BaseMap",
                    new Vector2(t * 0.008f, t * 0.013f));
                _water.SetTextureOffset("_BumpMap",
                    new Vector2(-t * 0.011f, t * 0.007f));
            }
            if (_foam != null)
                _foam.SetTextureOffset("_BaseMap",
                    new Vector2(t * 0.005f, -t * 0.009f));
            if (!_postApplied)
            {
                _postTimer -= Time.unscaledDeltaTime;
                if (_postTimer <= 0f) EnablePost();
            }
        }

        void EnablePost()
        {
            _postApplied = true;
            bool android = Application.platform ==
                           RuntimePlatform.Android;
            bool post = !android || _preset >= 1;
            var cam = UnityEngine.Camera.main;
            if (cam != null)
            {
                var data = cam.GetUniversalAdditionalCameraData();
                if (data != null)
                {
                    data.renderPostProcessing = post;
                    data.antialiasing = post
                        ? AntialiasingMode.SubpixelMorphologicalAntiAliasing
                        : AntialiasingMode.None;
                }
                cam.allowMSAA = !android || _preset >= 1;
                cam.allowHDR = !android || _preset >= 2;
            }
            if (_volume != null) _volume.enabled = post;
            if (_bloom != null)
                _bloom.intensity.value =
                    (!android || _preset >= 2) ? 0.32f : 0.16f;
            Debug.Log("VISUAL_HD_POST preset=" + _preset +
                      " android=" + android + " post=" + post +
                      " ACES+bloom");
        }

        // ------------------------------------------------ micro-props
        GameObject Box(Transform parent, string name, Vector3 pos,
                       Vector3 scale, Material mat, float yaw = 0f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = scale;
            var col = go.GetComponent<Collider>();
            if (col != null) Kill(col);
            var r = go.GetComponent<Renderer>();
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.On;
            return go;
        }

        GameObject Cyl(Transform parent, string name, Vector3 pos,
                       float radius, float height, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.localScale =
                new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            var col = go.GetComponent<Collider>();
            if (col != null) Kill(col);
            if (mat != null)
                go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        int BuildingProps(Transform root)
        {
            int n = 0;
            var beton = Mat("Mat_Beton");
            var kayu = Mat("Mat_Kayu");
            var metal = Mat("Mat_Metal");
            var adobe = Mat("Mat_Adobe");
            foreach (var b in FindObjectsByType<BuildingBase>(
                         FindObjectsSortMode.None))
            {
                Vector3 p = b.transform.position;
                float fx = Mathf.Max(b.footprint.x, 8f);
                float fz = Mathf.Max(b.footprint.y, 8f);
                var rng = new System.Random(
                    b.buildingName.GetHashCode() +
                    (int)(p.x * 10f + p.z));
                // Alas beton rapi.
                Box(root, "AlasBeton_" + b.buildingName,
                    new Vector3(p.x, 0.06f, p.z),
                    new Vector3(fx + 3.5f, 0.12f, fz + 3.5f), beton);
                n++;
                // Dinding adobe rendah di belakang + samping.
                Box(root, "DindingAdobe",
                    new Vector3(p.x, 0.55f, p.z - fz * 0.5f - 1.6f),
                    new Vector3(fx + 3f, 1.1f, 0.35f), adobe);
                Box(root, "DindingAdobe",
                    new Vector3(p.x - fx * 0.5f - 1.6f, 0.55f, p.z),
                    new Vector3(0.35f, 1.1f, fz + 3f), adobe);
                n += 2;
                // Peti + drum di sudut depan.
                for (int i = 0; i < 3; i++)
                {
                    Box(root, "PetiKargo",
                        new Vector3(p.x + fx * 0.5f - 0.8f - i * 1.15f,
                                    0.45f, p.z + fz * 0.5f + 1.1f),
                        Vector3.one * 0.9f, kayu, rng.Next(0, 40));
                    n++;
                }
                Cyl(root, "Drum",
                    new Vector3(p.x - fx * 0.5f + 0.7f, 0.5f,
                                p.z + fz * 0.5f + 1.0f),
                    0.34f, 1.0f, metal);
                Cyl(root, "Drum",
                    new Vector3(p.x - fx * 0.5f + 1.5f, 0.5f,
                                p.z + fz * 0.5f + 1.15f),
                    0.34f, 1.0f, Mat("Mat_KontainerBiru"));
                n += 2;
                // Unit AC di atap (tinggi dari bounds renderer).
                float top = 5f;
                foreach (var r in b.GetComponentsInChildren<Renderer>())
                    if (r.enabled)
                        top = Mathf.Max(top, r.bounds.max.y);
                Box(root, "UnitAC",
                    new Vector3(p.x + fx * 0.22f, top + 0.35f,
                                p.z - fz * 0.18f),
                    new Vector3(1.5f, 0.7f, 1.1f), metal);
                Cyl(root, "Ventilasi",
                    new Vector3(p.x - fx * 0.25f, top + 0.5f,
                                p.z + fz * 0.15f),
                    0.32f, 1.0f, metal);
                n += 2;
                // Lampu sorot sudut alas.
                LampPost(root, new Vector3(p.x + fx * 0.5f + 1.4f, 0f,
                                           p.z + fz * 0.5f + 1.4f),
                         4.2f);
                n++;
            }
            return n;
        }

        void LampPost(Transform root, Vector3 basePos, float height)
        {
            var metal = Mat("Mat_Metal");
            Cyl(root, "TiangLampu",
                basePos + Vector3.up * height * 0.5f,
                0.09f, height, metal);
            var head = Box(root, "KepalaLampu",
                basePos + Vector3.up * height,
                new Vector3(0.55f, 0.16f, 0.3f), metal);
            var glow = Resources.Load<Material>("HD/Mat_KacaHangat");
            if (glow != null)
                Box(root, "BohlamLampu",
                    basePos + Vector3.up * (height - 0.14f),
                    new Vector3(0.42f, 0.1f, 0.22f), glow);
        }

        int HighwayProps(Transform root)
        {
            int n = 0;
            var kayu = Mat("Mat_KayuGelap");
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsSortMode.None))
            {
                if (t.name != "Highway") continue;
                var r = t.GetComponent<Renderer>();
                if (r == null) continue;
                Bounds bd = r.bounds;
                bool alongX = bd.size.x > bd.size.z;
                float len = alongX ? bd.size.x : bd.size.z;
                int steps = Mathf.Clamp((int)(len / 95f), 1, 8);
                for (int i = 0; i <= steps; i++)
                {
                    float f = steps == 0 ? 0.5f : (float)i / steps;
                    Vector3 edge = alongX
                        ? new Vector3(Mathf.Lerp(bd.min.x, bd.max.x, f),
                                      0f, bd.max.z + 2.2f)
                        : new Vector3(bd.max.x + 2.2f, 0f,
                                      Mathf.Lerp(bd.min.z, bd.max.z, f));
                    if (i % 2 == 0)
                    {
                        LampPost(root, edge, 5.2f);
                        n++;
                    }
                    else
                    {
                        // Tiang listrik + palang.
                        Cyl(root, "TiangListrik",
                            edge + Vector3.up * 3.4f, 0.14f, 6.8f,
                            kayu);
                        Box(root, "PalangListrik",
                            edge + Vector3.up * 6.3f,
                            alongX ? new Vector3(0.18f, 0.18f, 2.6f)
                                   : new Vector3(2.6f, 0.18f, 0.18f),
                            kayu);
                        n++;
                    }
                }
            }
            return n;
        }

        int TownProps(Transform root)
        {
            int n = 0;
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsSortMode.None))
            {
                if (t.name != "RumahAdobe") continue;
                Vector3 p = t.position;
                LampPost(root, p + new Vector3(3.4f, 0f, 3.4f), 3.8f);
                Box(root, "PetiKota", p + new Vector3(-3.2f, 0.4f, 2.6f),
                    Vector3.one * 0.8f, Mat("Mat_Kayu"), 24f);
                Cyl(root, "DrumKota", p + new Vector3(-2.4f, 0.45f, 3.1f),
                    0.3f, 0.9f, Mat("Mat_KontainerMerah"));
                n += 3;
            }
            return n;
        }

        int Scatter(Transform root, int clusters, float range)
        {
            int n = 0;
            var rng = new System.Random(20261228);
            var pads = new List<Bounds>();
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsSortMode.None))
                if (t.name.Contains("PadGrid") || t.name == "Highway")
                {
                    var r = t.GetComponent<Renderer>();
                    if (r != null) pads.Add(r.bounds);
                }
            var prickly = Resources.Load<GameObject>("HD/prickly");
            var batu = Mat("Mat_Batu");
            var rumput = Mat("Mat_Rumput");
            for (int c = 0; c < clusters; c++)
            {
                float cx = (float)(rng.NextDouble() * 2 - 1) * range;
                float cz = (float)(rng.NextDouble() * 2 - 1) * range;
                bool blocked = false;
                foreach (var bd in pads)
                    if (cx > bd.min.x - 6f && cx < bd.max.x + 6f &&
                        cz > bd.min.z - 6f && cz < bd.max.z + 6f)
                    { blocked = true; break; }
                if (blocked) continue;
                int items = 4 + rng.Next(4);
                for (int i = 0; i < items; i++)
                {
                    float x = cx + (float)(rng.NextDouble() * 16 - 8);
                    float z = cz + (float)(rng.NextDouble() * 16 - 8);
                    int kind = rng.Next(4);
                    if (kind == 0 && prickly != null)
                    {
                        var go = Instantiate(prickly, root, false);
                        go.name = "ScatterKaktusHD";
                        go.transform.position = new Vector3(x, 0f, z);
                        go.transform.rotation = Quaternion.Euler(
                            0f, rng.Next(0, 360), 0f);
                        float s = 0.8f + (float)rng.NextDouble() * 0.7f;
                        go.transform.localScale = Vector3.one * s;
                        foreach (var col in
                                 go.GetComponentsInChildren<Collider>())
                            Kill(col);
                    }
                    else if (kind == 1)
                    {
                        var rock = GameObject.CreatePrimitive(
                            PrimitiveType.Sphere);
                        rock.name = "ScatterBatuHD";
                        rock.transform.SetParent(root, false);
                        float s = 0.7f + (float)rng.NextDouble() * 1.8f;
                        rock.transform.position =
                            new Vector3(x, s * 0.28f, z);
                        rock.transform.rotation = Quaternion.Euler(
                            rng.Next(0, 30), rng.Next(0, 360), 0f);
                        rock.transform.localScale =
                            new Vector3(s, s * 0.62f, s * 0.85f);
                        var col = rock.GetComponent<Collider>();
                        if (col != null) Kill(col);
                        rock.GetComponent<Renderer>().sharedMaterial =
                            batu;
                    }
                    else if (kind == 2)
                    {
                        // Rumpun rumput zaitun kering.
                        var patch = GameObject.CreatePrimitive(
                            PrimitiveType.Cylinder);
                        patch.name = "ScatterRumputHD";
                        patch.transform.SetParent(root, false);
                        float s = 2.2f + (float)rng.NextDouble() * 3f;
                        patch.transform.position =
                            new Vector3(x, 0.05f, z);
                        patch.transform.localScale =
                            new Vector3(s, 0.05f, s);
                        var col = patch.GetComponent<Collider>();
                        if (col != null) Kill(col);
                        patch.GetComponent<Renderer>().sharedMaterial =
                            rumput;
                    }
                    else
                    {
                        Cyl(root, "ScatterSemakHD",
                            new Vector3(x, 0.35f, z),
                            0.55f + (float)rng.NextDouble() * 0.5f,
                            0.7f, rumput);
                    }
                    n++;
                }
            }
            return n;
        }

        int WaterFoam(Transform root)
        {
            int n = 0;
            if (_foam == null) return 0;
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsSortMode.None))
            {
                if (t.name != "LautBarat" && t.name != "SungaiUtara" &&
                    t.name != "SungaiSelatan") continue;
                var r = t.GetComponent<Renderer>();
                if (r == null) continue;
                Bounds bd = r.bounds;
                var plane = GameObject.CreatePrimitive(
                    PrimitiveType.Plane);
                plane.name = "BusaPantaiHD";
                plane.transform.SetParent(root, false);
                plane.transform.position = new Vector3(
                    bd.center.x, bd.max.y + 0.07f, bd.center.z);
                plane.transform.localScale = new Vector3(
                    bd.size.x / 10f, 1f, bd.size.z / 10f);
                var col = plane.GetComponent<Collider>();
                if (col != null) Kill(col);
                var pr = plane.GetComponent<Renderer>();
                pr.sharedMaterial = _foam;
                pr.shadowCastingMode = ShadowCastingMode.Off;
                pr.receiveShadows = false;
                n++;
            }
            return n;
        }

        int ChimneySmoke(Transform root)
        {
            int n = 0;
            foreach (var b in FindObjectsByType<BuildingBase>(
                         FindObjectsSortMode.None))
            {
                string name = (b.buildingName ?? "").ToLowerInvariant();
                if (!name.Contains("lab") && !name.Contains("tekstil") &&
                    !name.Contains("textile") && !name.Contains("pabrik"))
                    continue;
                float top = 6f;
                foreach (var r in b.GetComponentsInChildren<Renderer>())
                    if (r.enabled) top = Mathf.Max(top, r.bounds.max.y);
                var go = new GameObject("AsapCerobongHD");
                go.transform.SetParent(root, false);
                go.transform.position = b.transform.position +
                                        Vector3.up * (top + 0.6f);
                var ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.startLifetime = 3.2f;
                main.startSpeed = 1.6f;
                main.startSize = 0.9f;
                main.startColor = new Color(0.82f, 0.80f, 0.78f, 0.34f);
                main.maxParticles = 42;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                var emission = ps.emission;
                emission.rateOverTime = 7f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 9f;
                shape.radius = 0.32f;
                var size = ps.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f,
                    AnimationCurve.Linear(0f, 0.55f, 1f, 2.6f));
                var color = ps.colorOverLifetime;
                color.enabled = true;
                var grad = new Gradient();
                grad.SetKeys(
                    new[] { new GradientColorKey(Color.white, 0f),
                            new GradientColorKey(Color.white, 1f) },
                    new[] { new GradientAlphaKey(0.34f, 0f),
                            new GradientAlphaKey(0f, 1f) });
                color.color = grad;
                var renderer = ps.GetComponent<ParticleSystemRenderer>();
                renderer.material = new Material(
                    Shader.Find("Universal Render Pipeline/Particles/Unlit"));
                renderer.material.SetColor("_BaseColor",
                    new Color(0.85f, 0.83f, 0.80f, 0.34f));
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                n++;
            }
            return n;
        }
    }
}
