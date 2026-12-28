using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 23: efek visual dunia hidup (tanpa mengubah visual lama):
    /// - Lampu kendaraan menyala saat senja/malam mengikuti jam hari
    ///   DailyLedgerManager (CourierVehicle membaca HeadlightsOn);
    ///   matahari diredupkan lembut saat senja/malam agar lampu
    ///   terbaca, lalu kembali penuh di siang hari. Siklus
    ///   siang-malam penuh + cuaca tetap urusan Tahap 33.
    /// - Kepulan asap partikel halus dari cerobong/vent Lab dan
    ///   Laundromat yang sedang beroperasi; berhenti saat bangunan
    ///   di-Pause (Tahap 22) atau ditutup raid.
    /// - Lampu sirene merah-biru berkedip bergantian (kubah emissive
    ///   + PointLight) di atas bangunan yang sedang kena raid polisi,
    ///   selama timer raid EconomyAndHeatManager berjalan.
    /// Semua dibangun prosedural dari primitif/partikel bawaan
    /// (tanpa aset eksternal, aman komersial).
    /// </summary>
    public class WorldAmbienceSystem : MonoBehaviour
    {
        public static WorldAmbienceSystem Instance { get; private set; }

        /// <summary>Fraksi hari mulai senja (lampu kendaraan menyala).</summary>
        public const float DuskStartFraction = 0.72f;
        /// <summary>Fraksi hari fajar selesai (lampu kendaraan mati).</summary>
        public const float DawnEndFraction = 0.10f;

        /// <summary>Jam hari sekarang 0..1 (dari DailyLedgerManager).</summary>
        public float DayFraction => DailyLedgerManager.Instance != null
            ? DailyLedgerManager.Instance.DayFraction
            : DailyLedgerManager.StartDayFraction;
        public string PhaseName => DailyLedgerManager.Instance != null
            ? DailyLedgerManager.Instance.PhaseName : "Siang";
        /// <summary>True saat senja/malam: lampu kendaraan wajib menyala.</summary>
        public bool HeadlightsOn =>
            DayFraction >= DuskStartFraction ||
            DayFraction < DawnEndFraction;
        /// <summary>Faktor terang matahari 0..1 hasil peredupan senja/malam.</summary>
        public float SunFactor { get; private set; } = 1f;
        /// <summary>Jumlah kepulan asap aktif (Lab + Laundromat beroperasi).</summary>
        public int SmokeEmitterCount { get; private set; }
        /// <summary>Total partikel asap hidup sekarang (bukti visual jalan).</summary>
        public int SmokeParticleCount { get; private set; }
        /// <summary>Sirene raid sedang berkedip di bangunan kena raid.</summary>
        public bool IsRaidSirenActive =>
            _sirenRoot != null && _sirenRoot.activeSelf;
        public BuildingBase RaidSirenBuilding { get; private set; }
        /// <summary>Fase kedip sirene: true = merah menyala, false = biru.</summary>
        public bool SirenRedPhase { get; private set; }

        class SmokePlume
        {
            public BuildingBase building;
            public ParticleSystem particles;
        }

        readonly List<SmokePlume> _plumes = new List<SmokePlume>();
        readonly List<GameObject> _headlightGlows =
            new List<GameObject>();
        Light _sun;
        float _sunBaseIntensity = 1f;
        Color _sunBaseColor = Color.white;
        bool _sunCaptured;
        GameObject _sirenRoot;
        Renderer _sirenRedDome;
        Renderer _sirenBlueDome;
        Light _sirenRedLight;
        Light _sirenBlueLight;
        float _time;
        float _scanTimer;
        bool _initialized;
        bool _subscribed;

        static readonly Dictionary<string, Material> _matCache =
            new Dictionary<string, Material>();

        void Awake() => Init();

        /// <summary>Inisialisasi singleton (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            if (_initialized) { Instance = this; Subscribe(); return; }
            _initialized = true;
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                return;
            }
            Instance = this;
            Subscribe();
            CaptureSun();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return;
            eco.OnPoliceRaid += HandlePoliceRaid;
            _subscribed = true;
        }

        void OnDestroy()
        {
            if (_subscribed && EconomyAndHeatManager.Instance != null)
                EconomyAndHeatManager.Instance.OnPoliceRaid -=
                    HandlePoliceRaid;
            if (Instance == this) Instance = null;
        }

        void HandlePoliceRaid(BuildingBase target)
        {
            if (target != null) RaidSirenBuilding = target;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>
        /// Majukan suasana dunia. Di game dipanggil Update; perekam
        /// preview memanggil manual per frame (partikel disimulasikan
        /// manual karena editor tidak dalam Play Mode).
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            Subscribe();
            _time += deltaTime;
            ApplySun();
            _scanTimer += deltaTime;
            if (_scanTimer >= 0.5f || _plumes.Count == 0)
            {
                _scanTimer = 0f;
                ScanSmokeBuildings();
                ScanHeadlightGlows();
            }
            TickSmoke(deltaTime);
            foreach (var glow in _headlightGlows)
                if (glow != null && glow.activeSelf != HeadlightsOn)
                    glow.SetActive(HeadlightsOn);
            TickSiren();
        }

        // ---------------------------------------------------------- matahari
        void CaptureSun()
        {
            if (_sunCaptured) return;
            foreach (var light in FindObjectsByType<Light>(
                         FindObjectsSortMode.None))
            {
                if (light.type != LightType.Directional) continue;
                _sun = light;
                _sunBaseIntensity = light.intensity;
                _sunBaseColor = light.color;
                _sunCaptured = true;
                return;
            }
        }

        /// <summary>
        /// Peredupan lembut: siang penuh, senja hangat redup, malam
        /// biru gelap. Hanya intensitas/warna matahari yang disentuh.
        /// </summary>
        void ApplySun()
        {
            // Tahap 33: siklus siang-malam penuh mengambil alih
            // matahari/sky/ambient/fog; ambience tetap urus asap,
            // sirene, dan lampu kendaraan.
            if (DayNightCycleManager.Instance != null)
            {
                SunFactor = DayNightCycleManager.Instance.SunFactor;
                return;
            }
            CaptureSun();
            float f = DayFraction;
            // Keyframe faktor terang sepanjang hari.
            float factor;
            if (f < 0.08f) factor = 0.20f;                       // malam
            else if (f < 0.20f) factor = Mathf.Lerp(0.20f, 1f,
                                         (f - 0.08f) / 0.12f);   // fajar
            else if (f < 0.68f) factor = 1f;                     // siang
            else if (f < 0.86f) factor = Mathf.Lerp(1f, 0.22f,
                                         (f - 0.68f) / 0.18f);   // senja
            else factor = 0.20f;                                 // malam
            SunFactor = factor;
            if (_sun == null) return;
            _sun.intensity = _sunBaseIntensity * factor;
            Color tint = f >= 0.68f && f < 0.90f
                ? new Color(1f, 0.62f, 0.38f)        // senja oranye
                : factor < 0.5f
                ? new Color(0.55f, 0.65f, 0.95f)     // malam biru
                : Color.white;
            _sun.color = _sunBaseColor * tint;
        }

        // ---------------------------------------------------------- asap
        static bool IsSmokeBuilding(BuildingBase b) =>
            b != null && (b.buildingName == "Lab" ||
                          b.buildingName == "Laundromat");

        void ScanSmokeBuildings()
        {
            // Buang kepulan bangunan yang sudah hilang/dihancurkan.
            for (int i = _plumes.Count - 1; i >= 0; i--)
                if (_plumes[i].building == null ||
                    _plumes[i].particles == null)
                    _plumes.RemoveAt(i);

            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return;
            foreach (BuildingBase b in eco.Buildings)
            {
                if (!IsSmokeBuilding(b) || !b.IsPlaced) continue;
                bool exists = false;
                foreach (var p in _plumes)
                    if (p.building == b) { exists = true; break; }
                if (!exists) _plumes.Add(CreatePlume(b));
            }
        }

        SmokePlume CreatePlume(BuildingBase building)
        {
            var root = new GameObject("AsapCerobong");
            root.transform.SetParent(building.transform, false);
            root.transform.localPosition = SmokeOrigin(building);

            var ps = root.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // fix v2 anti error duration
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.85f, 1.35f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.82f, 0.84f, 0.88f, 0.42f),
                new Color(0.62f, 0.64f, 0.70f, 0.30f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;
            // Asap membesar + memudar sambil naik dan hanyut angin.
            var sizeOverLifetime = ps.sizeOverLifetime;
            sizeOverLifetime.enabled = true;
            sizeOverLifetime.size = new ParticleSystem.MinMaxCurve(
                1f, new AnimationCurve(
                    new Keyframe(0f, 0.55f), new Keyframe(1f, 2.3f)));
            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0.85f, 0f),
                    new GradientAlphaKey(0.45f, 0.6f),
                    new GradientAlphaKey(0f, 1f),
                });
            colorOverLifetime.color =
                new ParticleSystem.MinMaxGradient(gradient);
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0.55f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.35f);
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 9f;
            shape.radius = 0.35f;
            var emission = ps.emission;
            emission.rateOverTime = 11f;

            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.material = SmokeMaterial();
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (Application.isPlaying) ps.Play();
            return new SmokePlume { building = building, particles = ps };
        }

        /// <summary>Titik keluar asap: vent/cerobong tertinggi, else atap.</summary>
        static Vector3 SmokeOrigin(BuildingBase building)
        {
            Transform best = null;
            foreach (Transform child in
                     building.GetComponentsInChildren<Transform>())
            {
                string n = child.name.ToLowerInvariant();
                if (!n.Contains("vent") && !n.Contains("cerobong") &&
                    !n.Contains("chimney")) continue;
                if (n.Contains("tutup") || n.Contains("bib")) continue;
                if (best == null ||
                    child.position.y > best.position.y)
                    best = child;
            }
            if (best != null)
                return building.transform.InverseTransformPoint(
                    best.position + Vector3.up * 0.8f);
            // Laundromat tanpa cerobong bernama: vent atap belakang.
            return new Vector3(2.6f,
                               Mathf.Max(5.5f, building.labelHeight - 3.2f),
                               -2.4f);
        }

        void TickSmoke(float deltaTime)
        {
            int active = 0;
            int particles = 0;
            foreach (var plume in _plumes)
            {
                if (plume.building == null || plume.particles == null)
                    continue;
                bool operating = plume.building.IsOperational;
                var emission = plume.particles.emission;
                emission.enabled = operating;
                if (operating)
                {
                    active++;
                    if (Application.isPlaying)
                    {
                        if (!plume.particles.isPlaying)
                            plume.particles.Play();
                    }
                    else
                    {
                        // Preview editor: majukan partikel manual.
                        plume.particles.Simulate(deltaTime, true, false);
                    }
                }
                else if (!Application.isPlaying)
                {
                    // Partikel lama tetap naik & memudar saat Pause/raid.
                    plume.particles.Simulate(deltaTime, true, false);
                }
                particles += plume.particles.particleCount;
            }
            SmokeEmitterCount = active;
            SmokeParticleCount = particles;
        }

        static Material SmokeMaterial()
        {
            if (_matCache.TryGetValue("asap", out var cached) &&
                cached != null)
                return cached;
            var shader = Shader.Find(
                "Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            var material = new Material(shader);
            material.SetColor("_BaseColor", Color.white);
            material.SetColor("_Color", Color.white);
            // Tekstur lingkaran lembut prosedural agar kepulan asap
            // tidak tampil sebagai kotak putih kaku.
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32,
                                        false);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float dx = (x - 31.5f) / 31.5f;
                float dy = (y - 31.5f) / 31.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - d);
                alpha *= alpha;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
            texture.Apply();
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_MainTex", texture);
            _matCache["asap"] = material;
            return material;
        }

        // ---------------------------------------------------------- glow lampu
        /// <summary>
        /// Bola glow hangat di tiap lampu sorot kendaraan agar
        /// headlight senja/malam terbaca dari kamera isometrik jauh
        /// (Light sorotnya sendiri tetap menyinari jalan).
        /// </summary>
        void ScanHeadlightGlows()
        {
            for (int i = _headlightGlows.Count - 1; i >= 0; i--)
                if (_headlightGlows[i] == null)
                    _headlightGlows.RemoveAt(i);
            foreach (var vehicle in FindObjectsByType<CourierVehicle>(
                         FindObjectsSortMode.None))
            {
                if (vehicle.headlights == null) continue;
                foreach (var light in vehicle.headlights)
                {
                    if (light == null) continue;
                    if (light.transform.Find("GlowLampuDepan") != null)
                        continue;
                    var glow = Prim(PrimitiveType.Sphere,
                        light.transform,
                        EmissiveMat(new Color(1f, 0.88f, 0.55f)),
                        new Vector3(0f, 0f, 0.25f),
                        Vector3.one * 0.42f);
                    glow.name = "GlowLampuDepan";
                    _headlightGlows.Add(glow);
                }
            }
            foreach (var glow in _headlightGlows)
                if (glow != null) glow.SetActive(HeadlightsOn);
        }

        // ---------------------------------------------------------- sirene raid
        void TickSiren()
        {
            var eco = EconomyAndHeatManager.Instance;
            bool raidActive = eco != null &&
                              eco.RaidSecondsRemaining > 0f &&
                              RaidSirenBuilding != null;
            if (!raidActive)
            {
                if (_sirenRoot != null) _sirenRoot.SetActive(false);
                if (eco != null && eco.RaidSecondsRemaining <= 0f)
                    RaidSirenBuilding = null;
                return;
            }
            EnsureSirenRig();
            _sirenRoot.SetActive(true);
            Vector3 pos = RaidSirenBuilding.transform.position;
            _sirenRoot.transform.position = new Vector3(
                pos.x, RaidSirenBuilding.labelHeight + 1.6f, pos.z);
            // Kedip bergantian merah/biru ±2,6 Hz seperti sirene polisi.
            SirenRedPhase = Mathf.Repeat(_time * 2.6f, 1f) < 0.5f;
            _sirenRedDome.sharedMaterial = EmissiveMat(SirenRedPhase
                ? new Color(1f, 0.10f, 0.08f)
                : new Color(0.30f, 0.04f, 0.04f));
            _sirenBlueDome.sharedMaterial = EmissiveMat(SirenRedPhase
                ? new Color(0.04f, 0.06f, 0.30f)
                : new Color(0.12f, 0.32f, 1f));
            _sirenRedLight.enabled = SirenRedPhase;
            _sirenBlueLight.enabled = !SirenRedPhase;
            _sirenRedLight.intensity = SirenRedPhase ? 55f : 0f;
            _sirenBlueLight.intensity = SirenRedPhase ? 0f : 55f;
        }

        void EnsureSirenRig()
        {
            if (_sirenRoot != null) return;
            _sirenRoot = new GameObject("SireneRaidPolisi");
            _sirenRoot.transform.SetParent(transform, false);
            // Palang lampu di atas bangunan yang ditutup raid.
            Prim(PrimitiveType.Cube, _sirenRoot.transform,
                 Mat(new Color(0.08f, 0.08f, 0.10f)),
                 Vector3.zero, new Vector3(4.6f, 0.35f, 0.9f));
            var red = Prim(PrimitiveType.Sphere, _sirenRoot.transform,
                EmissiveMat(new Color(1f, 0.10f, 0.08f)),
                new Vector3(-1.25f, 0.55f, 0f),
                new Vector3(1.7f, 1.1f, 1.1f));
            var blue = Prim(PrimitiveType.Sphere, _sirenRoot.transform,
                EmissiveMat(new Color(0.12f, 0.32f, 1f)),
                new Vector3(1.25f, 0.55f, 0f),
                new Vector3(1.7f, 1.1f, 1.1f));
            _sirenRedDome = red.GetComponent<Renderer>();
            _sirenBlueDome = blue.GetComponent<Renderer>();
            _sirenRedLight = MakeSirenLight(
                new Vector3(-1.25f, 0.8f, 0f),
                new Color(1f, 0.15f, 0.10f));
            _sirenBlueLight = MakeSirenLight(
                new Vector3(1.25f, 0.8f, 0f),
                new Color(0.15f, 0.35f, 1f));
            var label = new GameObject("LabelRaid");
            label.transform.SetParent(_sirenRoot.transform, false);
            label.transform.localPosition = new Vector3(0f, 2.0f, 0f);
            label.transform.localRotation =
                Quaternion.Euler(38f, 45f, 0f);
            var tm = label.AddComponent<TextMesh>();
            tm.text = "RAID POLISI!";
            tm.fontSize = 64;
            tm.characterSize = 0.16f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = new Color(1f, 0.45f, 0.35f);
            _sirenRoot.SetActive(false);
        }

        Light MakeSirenLight(Vector3 localPos, Color color)
        {
            var go = new GameObject("LampuSirene");
            go.transform.SetParent(_sirenRoot.transform, false);
            go.transform.localPosition = localPos;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = 26f;
            light.intensity = 0f;
            light.shadows = LightShadows.None;
            return light;
        }

        // ---------------------------------------------------------- material
        static Material Mat(Color color) => CachedMat(color, false);
        static Material EmissiveMat(Color color) => CachedMat(color, true);

        static Material CachedMat(Color color, bool emissive)
        {
            string key = color + "|" + emissive;
            if (_matCache.TryGetValue(key, out var m) && m != null)
                return m;
            m = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            if (emissive)
            {
                m.SetColor("_EmissionColor", color * 2.4f);
                m.EnableKeyword("_EMISSION");
            }
            _matCache[key] = m;
            return m;
        }

        static GameObject Prim(PrimitiveType type, Transform parent,
                               Material material, Vector3 localPos,
                               Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            return go;
        }
    }
}
