using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace GameTycoon.Core
{
    /// <summary>
    /// Patch14 Tahap B+C (visual-only, tanpa Collider, bukan
    /// BuildingBase, tidak menyentuh Save/Load/ekonomi/
    /// NavMesh/grid): kota NPC lengkap tiap region (Polisi/
    /// Pemadam/Bank/Toko + 4-6 rumah pendamping + papan nama
    /// fiksi Meksiko, model bertekstur Sketchfab CC-BY/HD),
    /// JalanDesaP14 plaza -> jalan raya/spur, markas kartel
    /// rival di 9 region terkunci (i != 4), tiang listrik
    /// merged ~55m, lampu plaza emissive ikut DayNight,
    /// asap cerobong industrial ringan, rapikan Port.
    /// Semua terdaftar PropCullingManager (chunk jarak),
    /// material cache, tanpa Point Light per bangunan.
    /// </summary>
    public class TownAndRivalVisual : MonoBehaviour
    {
        static readonly Vector2[] Centers =
        {
            new Vector2(-390f, 393f), new Vector2(0f, 393f),
            new Vector2(390f, 393f), new Vector2(-450f, 0f),
            new Vector2(-150f, 0f), new Vector2(150f, 0f),
            new Vector2(450f, 0f), new Vector2(-390f, -393f),
            new Vector2(0f, -393f), new Vector2(390f, -393f),
        };
        static readonly Vector2[] Halves =
        {
            new Vector2(157.5f, 157.5f), new Vector2(157.5f, 157.5f),
            new Vector2(157.5f, 157.5f), new Vector2(120f, 150f),
            new Vector2(120f, 150f), new Vector2(120f, 150f),
            new Vector2(120f, 150f), new Vector2(157.5f, 157.5f),
            new Vector2(157.5f, 157.5f), new Vector2(157.5f, 157.5f),
        };
        static readonly string[] BankNames =
        {
            "BANCO DEL VALLE", "BANCO DEL NORTE",
            "BANCO DE LA SIERRA", "BANCO DEL PUERTO",
            "BANCO DEL VALLE", "BANCO DE LOS LLANOS",
            "BANCO DEL DESIERTO", "BANCO DE LA BAHIA",
            "BANCO DEL RIO", "BANCO DEL CANON",
        };
        static readonly string[] ShopNames =
        {
            "MERCADO CENTRAL", "TIENDA LA FRONTERA",
            "FARMACIA DEL PUEBLO", "MERCADO DEL PUERTO",
            "MERCADO CENTRAL", "TIENDA LOS LLANOS",
            "MERCADO LA SIERRA", "TIENDA LA BAHIA",
            "FARMACIA DEL RIO", "TIENDA EL CANON",
        };
        static readonly string[] RivalNames =
        {
            "LOS HALCONES DEL NORTE", "CARTEL DEL RIO BRAVO",
            "LA CORONA DEL DESIERTO", "LOS LOBOS DEL PUERTO",
            "", "LOS BUITRES DE LOS LLANOS",
            "LA MANO DE LA SIERRA", "LOS TIBURONES DEL SUR",
            "CARTEL DEL RIO HONDO", "LOS ESCORPIONES ROJOS",
        };
        static readonly Color[] RivalColors =
        {
            new Color(0.72f, 0.16f, 0.14f),
            new Color(0.42f, 0.20f, 0.58f),
            new Color(0.78f, 0.42f, 0.10f),
            new Color(0.62f, 0.12f, 0.20f),
            Color.white,
            new Color(0.55f, 0.18f, 0.48f),
            new Color(0.80f, 0.30f, 0.10f),
            new Color(0.36f, 0.16f, 0.52f),
            new Color(0.68f, 0.20f, 0.12f),
            new Color(0.74f, 0.36f, 0.08f),
        };

        bool _applied;
        static bool s_applied;
        float _delay = 1.1f;
        float _timer;
        Transform _cull;
        readonly Dictionary<string, Material> _mats =
            new Dictionary<string, Material>();
        readonly List<(int region, GameObject flag,
            GameObject label)> _rivalMarks =
            new List<(int, GameObject, GameObject)>();
        Material _lampGlow;
        Material _lampGround;

        public int TownBuildings { get; private set; }
        public int RivalBases { get; private set; }
        public int Poles { get; private set; }

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded += (s, m) => TryCreate(s);
            TryCreate(SceneManager.GetActiveScene());
        }

        static void TryCreate(Scene scene)
        {
            if (scene.name != "Main") return;
            if (FindFirstObjectByType<TownAndRivalVisual>() != null)
                return;
            new GameObject("TownRivalBootstrap")
                .AddComponent<TownAndRivalVisual>();
        }

        void Update()
        {
            if (!_applied)
            {
                _delay -= Time.unscaledDeltaTime;
                if (_delay <= 0f) Apply();
                return;
            }
            _timer -= Time.unscaledDeltaTime;
            if (_timer <= 0f)
            {
                _timer = 1.0f;
                RefreshRivalMarks();
            }
        }

        // ------------------------------------------------ material
        Material Mat(string name, Color c, float smooth = 0.14f,
                     float alpha = 1f, bool emission = false)
        {
            if (_mats.TryGetValue(name, out var m)) return m;
            m = new Material(Shader.Find(
                "Universal Render Pipeline/Lit")) { name = name };
            var col = c; col.a = alpha;
            m.SetColor("_BaseColor", col);
            m.SetFloat("_Smoothness", smooth);
            m.SetFloat("_Cull", 0f);
            if (alpha < 1f)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend",
                    (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)RenderQueue.Transparent;
            }
            if (emission)
            {
                m.SetColor("_EmissionColor", c);
                m.EnableKeyword("_EMISSION");
            }
            m.enableInstancing = true;
            _mats[name] = m;
            return m;
        }

        Material Hd(string name, Color fallback)
        {
            string key = "HD_" + name;
            if (_mats.TryGetValue(key, out var m)) return m;
            m = Resources.Load<Material>("HD/" + name);
            if (m == null) m = Mat(key, fallback);
            _mats[key] = m;
            return m;
        }

        // --------------------------------------------------- spawn
        GameObject Spawn(string res, string name, float x, float z,
                         float yaw, float scale)
        {
            var prefab = Resources.Load<GameObject>(res);
            if (prefab == null) return null;
            var go = Instantiate(prefab, _cull);
            go.name = name;
            go.transform.position = new Vector3(x,
                Prompt12VisualFinal.Height12(x, z), z);
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            go.transform.localScale = Vector3.one * scale;
            foreach (var c in
                     go.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) Destroy(c);
                else DestroyImmediate(c);
            }
            MuteGarish(go, res);
            TownBuildings++;
            return go;
        }

        /// <summary>Redam warna norak model kota (merah/kuning
        /// jenuh venezuelan, atap putih villa) via clone cache.</summary>
        void MuteGarish(GameObject go, string res = "")
        {
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m == null || !m.HasProperty("_BaseColor"))
                        continue;
                    Color bc = m.GetColor("_BaseColor");
                    float mx = Mathf.Max(bc.r,
                        Mathf.Max(bc.g, bc.b));
                    float mn = Mathf.Min(bc.r,
                        Mathf.Min(bc.g, bc.b));
                    bool garish = mx - mn > 0.34f && mx > 0.55f;
                    bool white = mn > 0.86f;
                    // Venezuelan: warna norak di tekstur, tint
                    // semua material agar merah/kuning meredam.
                    bool ven = res.Contains("venezuelan");
                    bool hd = res.StartsWith("HD/");
                    if (!garish && !white && !ven && !hd) continue;
                    string key = "P14Mute_" + (ven ? "Ven_" : hd ? "Hd_" : "") + m.name;
                    if (!_mats.TryGetValue(key, out var clone))
                    {
                        clone = new Material(m) { name = key };
                        Color t = ven
                            ? new Color(0.68f, 0.64f, 0.58f, bc.a)
                            : hd && !white && !garish
                            ? new Color(0.72f, 0.68f, 0.60f, bc.a)
                            : white
                            ? new Color(0.80f, 0.74f, 0.64f, bc.a)
                            : Color.Lerp(bc, new Color(
                                (bc.r + bc.g + bc.b) / 3f,
                                (bc.r + bc.g + bc.b) / 3f,
                                (bc.r + bc.g + bc.b) / 3f, bc.a),
                                0.48f) * 0.88f;
                        t.a = bc.a;
                        clone.SetColor("_BaseColor", t);
                        if (clone.HasProperty("_Smoothness"))
                            clone.SetFloat("_Smoothness", 0.14f);
                        clone.enableInstancing = true;
                        _mats[key] = clone;
                    }
                    mats[i] = clone;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        GameObject MeshGo(Transform parent, string name, MB mb,
                          Material mat, bool shadow = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mb.ToMesh(name);
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadow
                ? ShadowCastingMode.On : ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }

        // ---------------------------------------------------- apply
        public void Apply()
        {
            if (_applied) return;
            if (s_applied &&
                GameObject.Find("TownRivalP14") != null)
                return;
            _applied = true; s_applied = true;
            var root = new GameObject("TownRivalP14");
            root.transform.SetParent(transform, false);
            var cull = new GameObject("P14Cull");
            cull.transform.SetParent(root.transform, false);
            _cull = cull.transform;

            // Master2: kota cluster padat + 9 markas rival
            // dibangun MasterOverhaulVisual (combine per
            // material). Spawn lama baris lurus offs/hoffs,
            // HD/villa & HD/hacienda, RivalHacienda/Gudang/
            // Menara DIHAPUS total dari file ini agar tidak
            // dobel bertumpuk. Di sini sisa tiang listrik,
            // asap cerobong, dan rapikan dermaga.
            BuildPoles();
            BuildSmoke();
            TidyPort();
            RefreshRivalMarks();

            var culling = FindFirstObjectByType<PropCullingManager>();
            if (culling != null) culling.RegisterRoot(_cull);
            Debug.Log("PATCH14_TOWN kotaBangunan=" + TownBuildings +
                      " markasRival=" + RivalBases +
                      " tiangListrik=" + Poles);
        }

        Vector2 PlazaCenter(int i)
        {
            float bx = Centers[i].x + Halves[i].x - 58f;
            float bz = Centers[i].y + Halves[i].y - 58f;
            return i == 4 ? new Vector2(bx - 2f, bz + 16f)
                          : new Vector2(bx - 16f, bz);
        }

        void RefreshRivalMarks()
        {
            var mgr = FindFirstObjectByType<TerritoryManager>();
            if (mgr == null || mgr.regions == null) return;
            foreach (var (region, flag, label) in _rivalMarks)
            {
                // Cocokkan region by pusat terdekat (urutan
                // scene tidak diasumsikan sama).
                bool unlocked = false;
                float best = float.MaxValue;
                foreach (var r in mgr.regions)
                {
                    if (r == null) continue;
                    float d = Vector2.Distance(r.center,
                        Centers[region]);
                    if (d < best) { best = d; unlocked = r.unlocked; }
                }
                if (flag != null) flag.SetActive(!unlocked);
                if (label != null) label.SetActive(!unlocked);
            }
        }

        // ------------------------------------------- tiang listrik
        void BuildPoles()
        {
            var mb = new MB();
            void Pole(float x, float z, float yaw)
            {
                float gy = Prompt12VisualFinal.Height12(x, z);
                mb.Cyl(new Vector3(x, gy - 0.3f, z),
                    new Vector3(x, gy + 9.2f, z), 0.22f, 6);
                float rad = yaw * Mathf.Deg2Rad;
                Vector3 side = new Vector3(Mathf.Cos(rad), 0f,
                    -Mathf.Sin(rad));
                mb.Box(new Vector3(x, gy + 8.6f, z),
                    new Vector3(3.4f, 0.24f, 0.24f), yaw);
                mb.Box(new Vector3(x, gy + 7.7f, z),
                    new Vector3(2.6f, 0.2f, 0.2f), yaw);
                foreach (float s in new[] { -1.5f, 0f, 1.5f })
                    mb.Cyl(new Vector3(x, gy + 8.6f, z) + side * s,
                        new Vector3(x, gy + 9.05f, z) + side * s,
                        0.11f, 5);
                Poles++;
            }
            for (float z = -578f; z <= 578f; z += 55f)
            {
                float x = ContinuousMapMexico.HighwayNsX(z) +
                          Mathf.Sin(z * 0.011f + 0.6f) * 4.5f + 10.5f;
                if (Mathf.Abs(z - Prompt12VisualFinal
                        .RiverZMeander(true, x)) < 26f) continue;
                if (Mathf.Abs(z - Prompt12VisualFinal
                        .RiverZMeander(false, x)) < 26f) continue;
                if (Mathf.Abs(Mathf.Abs(z) - 174f) < 18f) continue;
                Pole(x, z, 90f);
            }
            foreach (bool north in new[] { true, false })
                for (float x = -578f; x <= 578f; x += 55f)
                {
                    float z = (north
                        ? ContinuousMapMexico.HighwayEwNorthZ(x)
                        : ContinuousMapMexico.HighwayEwSouthZ(x)) +
                        Mathf.Sin(x * 0.011f +
                            (north ? 2.2f : 5f)) * 4.5f + 10.5f;
                    if (Mathf.Abs(x - ContinuousMapMexico
                            .HighwayNsX(z)) < 18f) continue;
                    Pole(x, z, 0f);
                }
            MeshGo(_cull, "TiangListrikP14", mb,
                Hd("Mat_KayuGelap", new Color(0.34f, 0.25f, 0.17f)),
                true);
        }

        // ---------------------------------------------------- asap
        void BuildSmoke()
        {
            // Cerobong bata + partikel tipis di industrial
            // Valle (etalase) + Costa/Rio (detailRot industrial).
            var spots = new List<Vector2>();
            // Master2: cerobong di gudang Puerto Costa +
            // zona industrial kota Llanos & Canon Rojo.
            spots.Add(new Vector2(-520f, -34f));
            spots.Add(new Vector2(252f, 128f));
            spots.Add(new Vector2(517f, -265f));
            var chim = new MB();
            foreach (var s in spots)
            {
                float gy = Prompt12VisualFinal.Height12(s.x, s.y);
                chim.Cyl(new Vector3(s.x, gy, s.y),
                    new Vector3(s.x, gy + 17f, s.y), 1.15f, 8);
                chim.Cyl(new Vector3(s.x, gy + 16.6f, s.y),
                    new Vector3(s.x, gy + 17.6f, s.y), 1.45f, 8);
                var go = new GameObject("AsapCerobongP14");
                go.transform.SetParent(_cull, false);
                go.transform.position =
                    new Vector3(s.x, gy + 17.6f, s.y);
                var ps = go.AddComponent<ParticleSystem>();
                var main = ps.main;
                main.maxParticles = 42;
                main.startLifetime = 3.2f;
                main.startSpeed = 2.6f;
                main.startSize = 2.4f;
                main.startColor = new Color(0.82f, 0.82f, 0.84f,
                    0.20f);
                main.simulationSpace =
                    ParticleSystemSimulationSpace.World;
                var emission = ps.emission;
                emission.rateOverTime = 7f;
                var shape = ps.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.angle = 12f;
                shape.radius = 0.8f;
                var vel = ps.velocityOverLifetime;
                vel.enabled = true;
                vel.y = 2.2f;
                vel.x = 1.1f;
                var size = ps.sizeOverLifetime;
                size.enabled = true;
                size.size = new ParticleSystem.MinMaxCurve(1f,
                    AnimationCurve.Linear(0f, 0.6f, 1f, 2.6f));
                var rend = ps.GetComponent<ParticleSystemRenderer>();
                rend.material = Mat("Mat_P14_Asap",
                    new Color(0.85f, 0.85f, 0.87f), 0.05f, 0.20f);
                rend.shadowCastingMode = ShadowCastingMode.Off;
                ps.Play();
            }
            MeshGo(_cull, "CerobongBataP14", chim,
                Hd("Mat_Bata", new Color(0.55f, 0.34f, 0.24f)),
                true);
        }

        // ---------------------------------------------------- port
        void TidyPort()
        {
            // Kapal duduk di air, tidak menembus dermaga:
            // geser Y agar dasar lambung -1.2, X agar lambung
            // tidak melewati tepi dermaga x=-525.
            foreach (var t in FindObjectsByType<Transform>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                if (t == null) continue;
                if (t.name != "ModelHD_Port" &&
                    t.name != "KapalKargo") continue;
                var rends = t.GetComponentsInChildren<Renderer>(true);
                if (rends.Length == 0) continue;
                var b = rends[0].bounds;
                foreach (var r in rends) b.Encapsulate(r.bounds);
                Vector3 p = t.position;
                p.y += -1.2f - b.min.y;
                if (b.max.x > -525f) p.x -= b.max.x + 525f;
                t.position = p;
            }
            // Slab dermaga putih polos -> beton bertekstur.
            var beton = Hd("Mat_Beton",
                new Color(0.58f, 0.56f, 0.52f));
            foreach (var r in FindObjectsByType<Renderer>(
                         FindObjectsSortMode.None))
            {
                if (r == null) continue;
                Vector3 rp = r.transform.position;
                if (rp.x < -560f || rp.x > -495f ||
                    Mathf.Abs(rp.z) > 60f) continue;
                var m = r.sharedMaterial;
                if (m == null || !m.HasProperty("_BaseColor"))
                    continue;
                Color bc = m.GetColor("_BaseColor");
                bool plain = !m.HasProperty("_BaseMap") ||
                    m.GetTexture("_BaseMap") == null;
                if (plain && bc.r > 0.82f && bc.g > 0.82f &&
                    r.bounds.size.x * r.bounds.size.z > 60f)
                    r.sharedMaterial = beton;
            }
            // Bollard + ban fender rapi di tepi dermaga.
            var mb = new MB();
            for (float z = -44f; z <= 44f; z += 11f)
            {
                mb.Cyl(new Vector3(-528f, 0f, z),
                    new Vector3(-528f, 1.5f, z), 0.42f, 7);
                mb.Box(new Vector3(-530.5f, 0.4f, z + 5f),
                    new Vector3(0.7f, 2.2f, 2.2f), 0f);
            }
            MeshGo(_cull, "BollardPortP14", mb,
                Mat("Mat_P14_Bollard",
                    new Color(0.20f, 0.21f, 0.23f), 0.35f), true);
        }

        // ---------------------------------------------- mesh builder
        class MB
        {
            readonly List<Vector3> _v = new List<Vector3>();
            readonly List<Vector3> _n = new List<Vector3>();
            readonly List<Vector2> _uv = new List<Vector2>();
            readonly List<int> _t = new List<int>();

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh
                {
                    name = name,
                    indexFormat = IndexFormat.UInt32,
                };
                mesh.SetVertices(_v);
                mesh.SetNormals(_n);
                mesh.SetUVs(0, _uv);
                mesh.SetTriangles(_t, 0);
                mesh.RecalculateBounds();
                return mesh;
            }

            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
                      Vector3 normal)
            {
                int s = _v.Count;
                _v.Add(a); _v.Add(b); _v.Add(c); _v.Add(d);
                for (int i = 0; i < 4; i++) _n.Add(normal);
                _uv.Add(Vector2.zero); _uv.Add(Vector2.right);
                _uv.Add(Vector2.one); _uv.Add(Vector2.up);
                _t.Add(s); _t.Add(s + 1); _t.Add(s + 2);
                _t.Add(s); _t.Add(s + 2); _t.Add(s + 3);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c,
                             Vector3 d) =>
                Quad(a, b, c, d, Vector3.forward);

            public void Box(Vector3 center, Vector3 size, float yaw)
            {
                float rad = yaw * Mathf.Deg2Rad;
                Vector3 right = new Vector3(Mathf.Cos(rad), 0f,
                    -Mathf.Sin(rad));
                Vector3 fwd = new Vector3(Mathf.Sin(rad), 0f,
                    Mathf.Cos(rad));
                Vector3 hx = right * (size.x * 0.5f);
                Vector3 hy = Vector3.up * (size.y * 0.5f);
                Vector3 hz = fwd * (size.z * 0.5f);
                Quad(center - hx + hy - hz, center - hx + hy + hz,
                     center + hx + hy + hz, center + hx + hy - hz,
                     Vector3.up);
                Quad(center - hx - hy + hz, center - hx - hy - hz,
                     center + hx - hy - hz, center + hx - hy + hz,
                     Vector3.down);
                Quad(center - hx - hy + hz, center + hx - hy + hz,
                     center + hx + hy + hz, center - hx + hy + hz,
                     fwd);
                Quad(center + hx - hy - hz, center - hx - hy - hz,
                     center - hx + hy - hz, center + hx + hy - hz,
                     -fwd);
                Quad(center + hx - hy + hz, center + hx - hy - hz,
                     center + hx + hy - hz, center + hx + hy + hz,
                     right);
                Quad(center - hx - hy - hz, center - hx - hy + hz,
                     center - hx + hy + hz, center - hx + hy - hz,
                     -right);
            }

            public void Cyl(Vector3 a, Vector3 b, float radius,
                            int seg)
            {
                Vector3 axis = (b - a).normalized;
                Vector3 side = Vector3.Cross(axis, Vector3.up);
                if (side.sqrMagnitude < 0.01f)
                    side = Vector3.Cross(axis, Vector3.right);
                side.Normalize();
                Vector3 side2 = Vector3.Cross(axis, side);
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i / (float)seg * Mathf.PI * 2f;
                    float a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                    Vector3 n0 = side * Mathf.Cos(a0) +
                                 side2 * Mathf.Sin(a0);
                    Vector3 n1 = side * Mathf.Cos(a1) +
                                 side2 * Mathf.Sin(a1);
                    Quad(a + n0 * radius, a + n1 * radius,
                         b + n1 * radius, b + n0 * radius,
                         (n0 + n1).normalized);
                }
            }

            public void Disc(Vector3 center, float radius, int seg)
            {
                for (int i = 0; i < seg; i++)
                {
                    float a0 = i / (float)seg * Mathf.PI * 2f;
                    float a1 = (i + 1) / (float)seg * Mathf.PI * 2f;
                    Vector3 p0 = center + new Vector3(
                        Mathf.Cos(a0) * radius, 0f,
                        Mathf.Sin(a0) * radius);
                    Vector3 p1 = center + new Vector3(
                        Mathf.Cos(a1) * radius, 0f,
                        Mathf.Sin(a1) * radius);
                    int s = _v.Count;
                    _v.Add(center); _v.Add(p1); _v.Add(p0);
                    for (int k = 0; k < 3; k++) _n.Add(Vector3.up);
                    _uv.Add(new Vector2(0.5f, 0.5f));
                    _uv.Add(Vector2.right); _uv.Add(Vector2.up);
                    _t.Add(s); _t.Add(s + 1); _t.Add(s + 2);
                }
            }

            /// <summary>Ribbon welded (vertex bersama antar
            /// segmen, sama fix Patch13) mengikuti terrain.</summary>
            public void Ribbon(List<Vector3> pts, float width,
                               float yLift)
            {
                if (pts == null || pts.Count < 2) return;
                int start = _v.Count;
                float dist = 0f;
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector3 p = pts[i];
                    if (i > 0) dist += Vector3.Distance(pts[i - 1], p);
                    Vector3 prev = i > 0 ? p - pts[i - 1]
                        : pts[i + 1] - p;
                    Vector3 next = i < pts.Count - 1
                        ? pts[i + 1] - p : prev;
                    prev.y = 0f; next.y = 0f;
                    if (prev.sqrMagnitude > 0.0001f) prev.Normalize();
                    if (next.sqrMagnitude > 0.0001f) next.Normalize();
                    Vector3 dir = prev + next;
                    if (dir.sqrMagnitude < 0.0001f) dir = next;
                    dir.Normalize();
                    Vector3 perp = new Vector3(dir.z, 0f, -dir.x);
                    Vector3 l = p - perp * (width * 0.5f);
                    Vector3 r = p + perp * (width * 0.5f);
                    l.y = Prompt12VisualFinal.Height12(l.x, l.z) +
                          yLift;
                    r.y = Prompt12VisualFinal.Height12(r.x, r.z) +
                          yLift;
                    _v.Add(l); _v.Add(r);
                    _n.Add(Vector3.up); _n.Add(Vector3.up);
                    float v = dist * 0.07f;
                    _uv.Add(new Vector2(0f, v));
                    _uv.Add(new Vector2(1f, v));
                    if (i > 0)
                    {
                        int pl = start + (i - 1) * 2;
                        _t.Add(pl); _t.Add(pl + 2); _t.Add(pl + 3);
                        _t.Add(pl); _t.Add(pl + 3); _t.Add(pl + 1);
                    }
                }
            }
        }
    }
}
