using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameTycoon.Core
{
    /// <summary>
    /// Pool generik TAHAP 49: objek dibuat SEKALI saat
    /// prewarm, lalu dipakai ulang (Get/Release) tanpa
    /// Instantiate/Destroy di tengah permainan, sehingga
    /// tidak ada lonjakan garbage collection (GC spike)
    /// di Android. Pool hanya membesar (Expansion) bila
    /// semua objek sedang aktif; statistik Created vs
    /// Reused membuktikan berapa Instantiate yang dihemat.
    /// </summary>
    public class ObjectPool<T> where T : Component
    {
        readonly Func<T> _factory;
        readonly Stack<T> _idle = new Stack<T>();
        readonly List<T> _active = new List<T>();

        public int Created { get; private set; }
        public int Reused { get; private set; }
        public int Spawned { get; private set; }
        public int Expansions { get; private set; }
        public int PeakActive { get; private set; }
        public int ActiveCount => _active.Count;
        public int IdleCount => _idle.Count;
        public IReadOnlyList<T> Active => _active;

        public ObjectPool(Func<T> factory) => _factory = factory;

        /// <summary>Buat n objek di awal (nonaktif, siap pakai).</summary>
        public void Prewarm(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var item = _factory();
                Created++;
                item.gameObject.SetActive(false);
                _idle.Push(item);
            }
        }

        /// <summary>Ambil objek: pakai ulang yang idle bila ada.</summary>
        public T Get()
        {
            T item;
            if (_idle.Count > 0)
            {
                item = _idle.Pop();
                Reused++;
            }
            else
            {
                item = _factory();
                Created++;
                Expansions++;
            }
            Spawned++;
            _active.Add(item);
            if (_active.Count > PeakActive)
                PeakActive = _active.Count;
            item.gameObject.SetActive(true);
            return item;
        }

        /// <summary>Kembalikan objek ke pool (nonaktif).</summary>
        public void Release(T item)
        {
            if (item == null || !_active.Remove(item)) return;
            item.gameObject.SetActive(false);
            _idle.Push(item);
        }

        /// <summary>Kembalikan semua objek aktif ke pool.</summary>
        public void ReleaseAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                _active[i].gameObject.SetActive(false);
                _idle.Push(_active[i]);
            }
            _active.Clear();
        }

        /// <summary>Nolkan statistik (objek tetap di pool).</summary>
        public void ResetStats()
        {
            Reused = 0;
            Spawned = 0;
            Expansions = 0;
            PeakActive = _active.Count;
        }

        /// <summary>Pulihkan statistik dari save JSON.</summary>
        public void RestoreStats(int reused, int spawned,
                                 int expansions)
        {
            Reused = Mathf.Max(0, reused);
            Spawned = Mathf.Max(0, spawned);
            Expansions = Mathf.Max(0, expansions);
        }
    }

    /// <summary>Proyektil tracer ter-pool (peluru tembak-menembak).</summary>
    public class PooledProjectile : MonoBehaviour
    {
        public Vector3 velocity;
        public float life;
        public Renderer body;
    }

    /// <summary>Ledakan partikel ter-pool (burst sekali main).</summary>
    public class PooledExplosion : MonoBehaviour
    {
        public ParticleSystem particles;
        public float life;
    }

    /// <summary>Prop tas uang ter-pool (berputar &amp; melayang).</summary>
    public class PooledCashBag : MonoBehaviour
    {
        public float life;
        public float baseY;
        public float phase;
    }

    /// <summary>Teks melayang dunia ter-pool (mis. "+$5.000").</summary>
    public class PooledFloatingText : MonoBehaviour
    {
        public TextMesh label;
        public float life;
        public float maxLife;
        public Color color;
    }

    /// <summary>Garis tracer instan ter-pool (tembakan rival/
    /// penjaga/turf war; sebelumnya CreatePrimitive+Destroy
    /// tiap tembakan).</summary>
    public class PooledTracer : MonoBehaviour
    {
        public Renderer body;
        public float life;
        public float growth;
    }

    /// <summary>Percikan/ledakan bola ter-pool (naik + membesar
    /// lalu kembali ke pool).</summary>
    public class PooledSpark : MonoBehaviour
    {
        public Renderer body;
        public float life;
        public float growth;
        public Vector3 rise;
    }

    /// <summary>
    /// TAHAP 49: ObjectPoolManager generik (Zero-GC) untuk
    /// proyektil, partikel ledakan, prop tas uang, dan teks
    /// melayang dunia. Semua di-prewarm saat Init; spawn
    /// berikutnya memakai ulang objek idle sehingga tidak
    /// ada Instantiate/Destroy (dan lonjakan GC) saat
    /// pertempuran ramai di Android. Efek nyata terpasang
    /// lewat EventHistorySystem: raid polisi &amp; serangan
    /// rival memunculkan ledakan + proyektil + teks
    /// melayang dari pool ini. Statistik pool ikut save
    /// JSON SaveLoadManager.
    /// </summary>
    public class ObjectPoolManager : MonoBehaviour
    {
        public static ObjectPoolManager Instance
        { get; private set; }

        public const int PrewarmProjectiles = 24;
        public const int PrewarmExplosions = 8;
        public const int PrewarmCashBags = 16;
        public const int PrewarmFloatingTexts = 16;
        public const int PrewarmTracers = 24;
        public const int PrewarmSparks = 16;

        public ObjectPool<PooledProjectile> Projectiles
        { get; private set; }
        public ObjectPool<PooledExplosion> Explosions
        { get; private set; }
        public ObjectPool<PooledCashBag> CashBags
        { get; private set; }
        public ObjectPool<PooledFloatingText> FloatingTexts
        { get; private set; }
        public ObjectPool<PooledTracer> Tracers
        { get; private set; }
        public ObjectPool<PooledSpark> Sparks
        { get; private set; }

        public int TotalCreated => Projectiles == null ? 0 :
            Projectiles.Created + Explosions.Created +
            CashBags.Created + FloatingTexts.Created +
            Tracers.Created + Sparks.Created;
        public int TotalReused => Projectiles == null ? 0 :
            Projectiles.Reused + Explosions.Reused +
            CashBags.Reused + FloatingTexts.Reused +
            Tracers.Reused + Sparks.Reused;
        public int TotalSpawned => Projectiles == null ? 0 :
            Projectiles.Spawned + Explosions.Spawned +
            CashBags.Spawned + FloatingTexts.Spawned +
            Tracers.Spawned + Sparks.Spawned;
        public int TotalActive => Projectiles == null ? 0 :
            Projectiles.ActiveCount + Explosions.ActiveCount +
            CashBags.ActiveCount + FloatingTexts.ActiveCount +
            Tracers.ActiveCount + Sparks.ActiveCount;
        public int TotalExpansions => Projectiles == null ? 0 :
            Projectiles.Expansions + Explosions.Expansions +
            CashBags.Expansions + FloatingTexts.Expansions +
            Tracers.Expansions + Sparks.Expansions;
        /// <summary>Instantiate yang dihemat = spawn pakai ulang.</summary>
        public int GcSpikesAvoided => TotalReused;

        public event Action OnPoolChanged;

        Transform _root;
        bool _initialized;
        float _time;

        static Material _tracerMat;
        static Material _bagMat;
        static Material _bagKnotMat;
        static Material _particleMat;
        // Material emissive per warna tracer/percikan (warna
        // yang dipakai sedikit & tetap: merah rival, kuning
        // penjaga, oranye percikan) — dibuat sekali per warna.
        static readonly Dictionary<Color, Material> _emissiveMats =
            new Dictionary<Color, Material>();

        void Awake() => Init();
        void Start() => Init();

        /// <summary>Prewarm semua pool (idempoten; perekam manual).</summary>
        public void Init()
        {
            Instance = this;
            if (_initialized) return;
            _initialized = true;
            // Bersihkan sisa pool yang tersimpan di scene
            // oleh setup editor; pool runtime tidak disimpan.
            var stale = transform.Find("PoolTahap49");
            if (stale != null) DestroyImmediate(stale.gameObject);
            _root = new GameObject("PoolTahap49").transform;
            _root.SetParent(transform, false);
            _root.gameObject.hideFlags =
                HideFlags.DontSaveInEditor |
                HideFlags.DontSaveInBuild;

            Projectiles = new ObjectPool<PooledProjectile>(
                CreateProjectile);
            Explosions = new ObjectPool<PooledExplosion>(
                CreateExplosion);
            CashBags = new ObjectPool<PooledCashBag>(
                CreateCashBag);
            FloatingTexts = new ObjectPool<PooledFloatingText>(
                CreateFloatingText);
            Tracers = new ObjectPool<PooledTracer>(CreateTracer);
            Sparks = new ObjectPool<PooledSpark>(CreateSpark);

            Projectiles.Prewarm(PrewarmProjectiles);
            Explosions.Prewarm(PrewarmExplosions);
            CashBags.Prewarm(PrewarmCashBags);
            FloatingTexts.Prewarm(PrewarmFloatingTexts);
            Tracers.Prewarm(PrewarmTracers);
            Sparks.Prewarm(PrewarmSparks);
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Majukan semua objek aktif (perekam manual).</summary>
        public void Tick(float deltaTime)
        {
            if (!_initialized) Init();
            if (deltaTime <= 0f) return;
            _time += deltaTime;

            var projectiles = Projectiles.Active;
            for (int i = projectiles.Count - 1; i >= 0; i--)
            {
                var p = projectiles[i];
                p.transform.position += p.velocity * deltaTime;
                p.life -= deltaTime;
                if (p.life <= 0f) Projectiles.Release(p);
            }

            var explosions = Explosions.Active;
            for (int i = explosions.Count - 1; i >= 0; i--)
            {
                var e = explosions[i];
                e.life -= deltaTime;
                if (e.life <= 0f) Explosions.Release(e);
            }

            var bags = CashBags.Active;
            for (int i = bags.Count - 1; i >= 0; i--)
            {
                var bag = bags[i];
                bag.life -= deltaTime;
                var pos = bag.transform.position;
                pos.y = bag.baseY +
                    Mathf.Sin(_time * 2.4f + bag.phase) * 0.35f;
                bag.transform.position = pos;
                bag.transform.Rotate(0f, 90f * deltaTime, 0f);
                if (bag.life <= 0f) CashBags.Release(bag);
            }

            var texts = FloatingTexts.Active;
            var cam = UnityEngine.Camera.main;
            for (int i = texts.Count - 1; i >= 0; i--)
            {
                var ft = texts[i];
                ft.life -= deltaTime;
                ft.transform.position +=
                    Vector3.up * (2.6f * deltaTime);
                if (cam != null)
                    ft.transform.rotation = cam.transform.rotation;
                float a = Mathf.Clamp01(ft.life / ft.maxLife);
                var c = ft.color;
                c.a = a;
                ft.label.color = c;
                if (ft.life <= 0f) FloatingTexts.Release(ft);
            }

            var tracers = Tracers.Active;
            for (int i = tracers.Count - 1; i >= 0; i--)
            {
                var tr = tracers[i];
                tr.life -= deltaTime;
                // Sama seperti FX lama: membesar selama hidup.
                tr.transform.localScale *= 1f + deltaTime * tr.growth;
                if (tr.life <= 0f) Tracers.Release(tr);
            }

            var sparks = Sparks.Active;
            for (int i = sparks.Count - 1; i >= 0; i--)
            {
                var sp = sparks[i];
                sp.life -= deltaTime;
                sp.transform.position += sp.rise * deltaTime;
                sp.transform.localScale *= 1f + deltaTime * sp.growth;
                if (sp.life <= 0f) Sparks.Release(sp);
            }
        }

        // -------------------------------------------------- spawn
        /// <summary>Tembakkan proyektil tracer dari pool.</summary>
        public PooledProjectile SpawnProjectile(Vector3 from,
            Vector3 to, float speed = 55f)
        {
            if (!_initialized) Init();
            var p = Projectiles.Get();
            p.transform.position = from;
            Vector3 dir = to - from;
            float dist = dir.magnitude;
            dir = dist > 0.01f ? dir / dist : Vector3.forward;
            p.velocity = dir * speed;
            p.life = dist > 0.01f
                ? Mathf.Clamp(dist / speed, 0.08f, 1.6f)
                : 0.3f;
            p.transform.rotation =
                Quaternion.LookRotation(dir) *
                Quaternion.Euler(90f, 0f, 0f);
            OnPoolChanged?.Invoke();
            return p;
        }

        /// <summary>Ledakan partikel dari pool di posisi dunia.</summary>
        public PooledExplosion SpawnExplosion(Vector3 position,
                                              float scale = 1f)
        {
            if (!_initialized) Init();
            var e = Explosions.Get();
            e.transform.position = position;
            e.transform.localScale = Vector3.one * scale;
            e.life = 1.1f;
            e.particles.Clear();
            e.particles.Play();
            OnPoolChanged?.Invoke();
            return e;
        }

        /// <summary>Prop tas uang melayang dari pool.</summary>
        public PooledCashBag SpawnCashBag(Vector3 position,
                                          float lifeSeconds = 6f)
        {
            if (!_initialized) Init();
            var bag = CashBags.Get();
            bag.transform.position = position;
            bag.baseY = position.y;
            bag.phase = (CashBags.Spawned % 16) * 0.7f;
            bag.life = lifeSeconds;
            OnPoolChanged?.Invoke();
            return bag;
        }

        /// <summary>Teks melayang dunia dari pool.</summary>
        public PooledFloatingText SpawnFloatingText(
            Vector3 position, string text, Color color,
            float lifeSeconds = 2.2f)
        {
            if (!_initialized) Init();
            var ft = FloatingTexts.Get();
            ft.transform.position = position;
            ft.label.text = text;
            ft.color = color;
            ft.label.color = color;
            ft.life = lifeSeconds;
            ft.maxLife = lifeSeconds;
            var cam = UnityEngine.Camera.main;
            if (cam != null)
                ft.transform.rotation = cam.transform.rotation;
            OnPoolChanged?.Invoke();
            return ft;
        }

        /// <summary>Garis tracer instan dari pool (pengganti
        /// CreatePrimitive+Destroy tiap tembakan rival/turf).</summary>
        public PooledTracer SpawnTracer(Vector3 from, Vector3 to,
            Color color, float thickness = 0.07f,
            float lifeSeconds = 0.08f, float growth = 6f)
        {
            if (!_initialized) Init();
            var tr = Tracers.Get();
            float len = Vector3.Distance(from, to);
            tr.transform.position = (from + to) * 0.5f;
            tr.transform.localScale =
                new Vector3(thickness, thickness, len);
            tr.transform.LookAt(to);
            tr.body.sharedMaterial = EmissiveMaterial(color);
            tr.life = lifeSeconds;
            tr.growth = growth;
            OnPoolChanged?.Invoke();
            return tr;
        }

        /// <summary>Percikan/ledakan bola dari pool.</summary>
        public PooledSpark SpawnSpark(Vector3 at, Color color,
            float size = 0.55f, float lifeSeconds = 0.13f,
            float riseSpeed = 1.5f, float growth = 6f)
        {
            if (!_initialized) Init();
            var sp = Sparks.Get();
            sp.transform.position = at;
            sp.transform.localScale = Vector3.one * size;
            sp.transform.rotation = Quaternion.identity;
            sp.body.sharedMaterial = EmissiveMaterial(color);
            sp.life = lifeSeconds;
            sp.growth = growth;
            sp.rise = Vector3.up * riseSpeed;
            OnPoolChanged?.Invoke();
            return sp;
        }

        /// <summary>Kembalikan semua objek aktif ke pool.</summary>
        public void DespawnAll()
        {
            if (!_initialized) Init();
            Projectiles.ReleaseAll();
            Explosions.ReleaseAll();
            CashBags.ReleaseAll();
            FloatingTexts.ReleaseAll();
            Tracers.ReleaseAll();
            Sparks.ReleaseAll();
            OnPoolChanged?.Invoke();
        }

        /// <summary>Game baru: kosongkan aktif + nolkan statistik.</summary>
        public void ResetPools()
        {
            DespawnAll();
            Projectiles.ResetStats();
            Explosions.ResetStats();
            CashBags.ResetStats();
            FloatingTexts.ResetStats();
            Tracers.ResetStats();
            Sparks.ResetStats();
            OnPoolChanged?.Invoke();
        }

        /// <summary>Pulihkan statistik pool dari save JSON.</summary>
        public void RestoreState(int reused, int spawned,
                                 int expansions)
        {
            if (!_initialized) Init();
            // Statistik total disimpan sebagai satu angka;
            // taruh di pool proyektil sebagai pembawa total
            // agar Total* tetap sama persis setelah load.
            Projectiles.RestoreStats(reused, spawned, expansions);
            Explosions.RestoreStats(0, 0, 0);
            CashBags.RestoreStats(0, 0, 0);
            FloatingTexts.RestoreStats(0, 0, 0);
            Tracers.RestoreStats(0, 0, 0);
            Sparks.RestoreStats(0, 0, 0);
            OnPoolChanged?.Invoke();
        }

        // -------------------------------------------------- pabrik
        PooledProjectile CreateProjectile()
        {
            var go = GameObject.CreatePrimitive(
                PrimitiveType.Capsule);
            go.name = "ProyektilPool";
            go.transform.SetParent(_root, false);
            go.transform.localScale =
                new Vector3(0.22f, 0.85f, 0.22f);
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = TracerMaterial();
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            var p = go.AddComponent<PooledProjectile>();
            p.body = renderer;
            return p;
        }

        PooledExplosion CreateExplosion()
        {
            var go = new GameObject("LedakanPool");
            go.transform.SetParent(_root, false);
            var ps = go.AddComponent<ParticleSystem>();
            // Fix v2: hentikan dulu (playOnAwake bawaan menyala)
            // agar set duration tidak error merah.
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.7f;
            main.startLifetime =
                new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startSpeed =
                new ParticleSystem.MinMaxCurve(7f, 15f);
            main.startSize =
                new ParticleSystem.MinMaxCurve(0.7f, 1.6f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 0.72f, 0.20f, 1f),
                new Color(0.95f, 0.30f, 0.08f, 1f));
            main.simulationSpace =
                ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;
            main.gravityModifier = 0.35f;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, (short)55),
            });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.8f;
            var colorOverLifetime = ps.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(
                        new Color(0.45f, 0.42f, 0.40f), 1f),
                },
                new[]
                {
                    new GradientAlphaKey(1f, 0f),
                    new GradientAlphaKey(0f, 1f),
                });
            colorOverLifetime.color =
                new ParticleSystem.MinMaxGradient(gradient);
            var renderer = ps.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode =
                ParticleSystemRenderMode.Billboard;
            renderer.material = ParticleMaterial();
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var e = go.AddComponent<PooledExplosion>();
            e.particles = ps;
            return e;
        }

        PooledCashBag CreateCashBag()
        {
            var go = new GameObject("TasUangPool");
            go.transform.SetParent(_root, false);
            var sack = GameObject.CreatePrimitive(
                PrimitiveType.Sphere);
            sack.name = "Karung";
            sack.transform.SetParent(go.transform, false);
            sack.transform.localScale =
                new Vector3(1.5f, 1.25f, 1.5f);
            var col = sack.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);
            var sackRenderer = sack.GetComponent<Renderer>();
            sackRenderer.sharedMaterial = BagMaterial();
            var knot = GameObject.CreatePrimitive(
                PrimitiveType.Cylinder);
            knot.name = "Ikatan";
            knot.transform.SetParent(go.transform, false);
            knot.transform.localPosition =
                new Vector3(0f, 0.85f, 0f);
            knot.transform.localScale =
                new Vector3(0.55f, 0.35f, 0.55f);
            var knotCol = knot.GetComponent<Collider>();
            if (knotCol != null) DestroyImmediate(knotCol);
            knot.GetComponent<Renderer>().sharedMaterial =
                BagKnotMaterial();
            var sign = new GameObject("TandaDolar");
            sign.transform.SetParent(go.transform, false);
            sign.transform.localPosition =
                new Vector3(0f, 0f, -0.78f);
            var signText = sign.AddComponent<TextMesh>();
            signText.text = "$";
            signText.fontSize = 64;
            signText.characterSize = 0.55f;
            signText.anchor = TextAnchor.MiddleCenter;
            signText.alignment = TextAlignment.Center;
            signText.color = new Color(0.10f, 0.35f, 0.14f);
            return go.AddComponent<PooledCashBag>();
        }

        PooledFloatingText CreateFloatingText()
        {
            var go = new GameObject("TeksMelayangPool");
            go.transform.SetParent(_root, false);
            var label = go.AddComponent<TextMesh>();
            label.fontSize = 72;
            label.characterSize = 0.42f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontStyle = FontStyle.Bold;
            var ft = go.AddComponent<PooledFloatingText>();
            ft.label = label;
            return ft;
        }

        PooledTracer CreateTracer()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "TracerPool";
            go.transform.SetParent(_root, false);
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);
            var renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var tr = go.AddComponent<PooledTracer>();
            tr.body = renderer;
            return tr;
        }

        PooledSpark CreateSpark()
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "PercikanPool";
            go.transform.SetParent(_root, false);
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyImmediate(col);
            var renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            var sp = go.AddComponent<PooledSpark>();
            sp.body = renderer;
            return sp;
        }

        // -------------------------------------------------- material
        static Material LitMaterial(Color color, Color emission)
        {
            var shader = Shader.Find(
                "Universal Render Pipeline/Lit") ??
                Shader.Find("Standard");
            var mat = new Material(shader);
            mat.color = color;
            if (mat.HasProperty("_BaseColor"))
                mat.SetColor("_BaseColor", color);
            if (emission.maxColorComponent > 0f &&
                mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission);
            }
            return mat;
        }

        static Material TracerMaterial() =>
            _tracerMat ??= LitMaterial(
                new Color(1f, 0.80f, 0.25f),
                new Color(1.6f, 1.0f, 0.25f));

        static Material BagMaterial() =>
            _bagMat ??= LitMaterial(
                new Color(0.24f, 0.62f, 0.30f), Color.black);

        static Material BagKnotMaterial() =>
            _bagKnotMat ??= LitMaterial(
                new Color(0.16f, 0.44f, 0.20f), Color.black);

        static Material EmissiveMaterial(Color color)
        {
            if (_emissiveMats.TryGetValue(color, out var mat) &&
                mat != null)
                return mat;
            // Emisi 2,2x warna: sama seperti MatEmissive lama
            // di RivalCartelManager/DiplomacyTurfWarSystem.
            mat = LitMaterial(color, color * 2.2f);
            _emissiveMats[color] = mat;
            return mat;
        }

        static Material ParticleMaterial()
        {
            if (_particleMat != null) return _particleMat;
            var shader = Shader.Find(
                "Universal Render Pipeline/Particles/Unlit") ??
                Shader.Find("Particles/Standard Unlit") ??
                Shader.Find("Sprites/Default");
            _particleMat = new Material(shader);
            return _particleMat;
        }
    }
}
