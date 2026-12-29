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
                RefreshLamps();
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

        void Sign(float x, float z, float yaw, string text,
                  Color board)
        {
            float gy = Prompt12VisualFinal.Height12(x, z);
            var holder = new GameObject("PapanP14_" + text);
            holder.transform.SetParent(_cull, false);
            holder.transform.position = new Vector3(x, gy, z);
            holder.transform.rotation =
                Quaternion.Euler(0f, yaw, 0f);
            var mb = new MB();
            mb.Box(new Vector3(-2.6f, 1.5f, 0f),
                new Vector3(0.28f, 3f, 0.28f), 0f);
            mb.Box(new Vector3(2.6f, 1.5f, 0f),
                new Vector3(0.28f, 3f, 0.28f), 0f);
            mb.Box(new Vector3(0f, 3.6f, 0f),
                new Vector3(8.6f, 1.9f, 0.24f), 0f);
            MeshGo(holder.transform, "PapanBadan", mb,
                Mat("Mat_P14_Papan" + text.GetHashCode(), board,
                    0.18f), true);
            var tgo = new GameObject("PapanTeks");
            tgo.transform.SetParent(holder.transform, false);
            tgo.transform.localPosition = new Vector3(0f, 3.6f, -0.16f);
            tgo.transform.localRotation = Quaternion.identity;
            var tm = tgo.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 56;
            tm.characterSize = text.Length > 18 ? 0.115f : 0.145f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = Color.white;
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
            if (_applied || s_applied) return;
            _applied = true; s_applied = true;
            var root = new GameObject("TownRivalP14");
            root.transform.SetParent(transform, false);
            var cull = new GameObject("P14Cull");
            cull.transform.SetParent(root.transform, false);
            _cull = cull.transform;

            for (int i = 0; i < Centers.Length; i++)
            {
                BuildTown(i);
                BuildVillageRoad(i);
                if (i != 4) BuildRivalBase(i);
            }
            BuildPoles();
            BuildSmoke();
            TidyPort();
            RefreshRivalMarks();
            RefreshLamps();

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

        // ----------------------------------------------------- kota
        void BuildTown(int i)
        {
            var pc = PlazaCenter(i);
            var rng = new System.Random(1400 + i * 37);
            float jitter = (i % 3 - 1) * 7f;
            // Fasilitas publik: urutan digeser per region agar
            // komposisi kota tidak kembar identik.
            var fac = new[]
            {
                ("Sketchfab/colonial", "POLICIA MUNICIPAL",
                    new Color(0.14f, 0.24f, 0.44f), 0.95f),
                ("HD/villa", "BOMBEROS",
                    new Color(0.62f, 0.16f, 0.12f), 1.05f),
                ("Sketchfab/colonial", BankNames[i],
                    new Color(0.16f, 0.38f, 0.30f), 1.12f),
                ("HD/hacienda", ShopNames[i],
                    new Color(0.66f, 0.42f, 0.14f), 0.92f),
            };
            float[] offs = { -42f, -14f, 14f, 42f };
            for (int k = 0; k < 4; k++)
            {
                var f = fac[(k + i) % 4];
                float x = pc.x + offs[k] + jitter * 0.4f;
                float z = pc.y - 38f + (k % 2) * 3f;
                float yaw = 180f + jitter + (k - 1.5f) * 4f;
                var go = Spawn(f.Item1,
                    "KotaP14_" + i + "_" + f.Item2, x, z, yaw,
                    f.Item4);
                if (f.Item1 == "Sketchfab/venezuelan" && go != null)
                    foreach (var r in go
                        .GetComponentsInChildren<Renderer>(true))
                        if (r.gameObject.name.StartsWith("acera") ||
                            r.gameObject.name.StartsWith("asfalto") ||
                            r.gameObject.name.StartsWith("limites"))
                        {
                            if (Application.isPlaying) Destroy(r);
                            else DestroyImmediate(r);
                        }
                Sign(x, z - 11.5f, jitter, f.Item2, f.Item3);
            }
            // Kendaraan dinas parkir depan fasilitas.
            if (i % 2 == 0)
                Spawn("Sketchfab/veh_police", "KotaP14_PolisiMobil_" + i,
                    pc.x - 42f + jitter * 0.4f, pc.y - 26f, 96f, 1f);
            else
                Spawn("Sketchfab/veh_fire", "KotaP14_PemadamMobil_" + i,
                    pc.x + 14f, pc.y - 25f, 84f, 1f);
            // 4-6 rumah pendamping mengelilingi plaza (selatan).
            int houses = 4 + (i % 3);
            float[] hoffs = { -48f, -24f, 0f, 24f, 48f, 62f };
            for (int h = 0; h < houses; h++)
            {
                float x = pc.x + hoffs[h] - jitter * 0.3f;
                float z = pc.y - 64f + (h % 2) * 4f;
                // Hindari BalaiKota lama di center+(28,34).
                float bx = Centers[i].x + 28f;
                float bz = Centers[i].y + 34f;
                if (Mathf.Abs(x - bx) < 24f &&
                    Mathf.Abs(z - bz) < 24f) x -= 26f;
                Spawn(h % 2 == 0 ? "HD/hacienda" : "HD/villa",
                    "KotaP14_Rumah_" + i + "_" + h, x, z,
                    180f + (float)(rng.NextDouble() * 24 - 12),
                    0.88f + (float)rng.NextDouble() * 0.2f);
            }
            BuildPlazaLamps(i, pc);
        }

        void BuildPlazaLamps(int i, Vector2 pc)
        {
            _lampGlow ??= Mat("Mat_P14_LampuGlow",
                new Color(1f, 0.72f, 0.34f), 0.1f, 0.85f, true);
            _lampGround ??= Mat("Mat_P14_LampuTanah",
                new Color(1f, 0.66f, 0.30f), 0.05f, 0.16f, true);
            var poles = new MB();
            var glow = new MB();
            var ground = new MB();
            foreach (var o in new[]
            {
                new Vector2(-30f, -8f), new Vector2(30f, -8f),
                new Vector2(-30f, 8f), new Vector2(30f, 8f),
            })
            {
                float x = pc.x + o.x, z = pc.y + o.y;
                float gy = Prompt12VisualFinal.Height12(x, z);
                poles.Cyl(new Vector3(x, gy, z),
                    new Vector3(x, gy + 6.4f, z), 0.16f, 6);
                glow.Disc(new Vector3(x, gy + 6.55f, z), 1.5f, 10);
                ground.Disc(new Vector3(x, gy + 0.16f, z), 6.5f, 12);
            }
            MeshGo(_cull, "LampuPlazaTiangP14_" + i, poles,
                Mat("Mat_P14_TiangLampu",
                    new Color(0.22f, 0.23f, 0.25f), 0.3f), true);
            MeshGo(_cull, "LampuPlazaGlowP14_" + i, glow, _lampGlow);
            MeshGo(_cull, "LampuPlazaTanahP14_" + i, ground,
                _lampGround);
        }

        void RefreshLamps()
        {
            if (_lampGlow == null) return;
            var dn = DayNightCycleManager.Instance;
            float sun = dn != null ? dn.SunFactor : 1f;
            // Sore/malam: glow naik; siang: hampir padam.
            float night = Mathf.Clamp01(1f - sun * 1.35f);
            var gc = _lampGlow.GetColor("_BaseColor");
            gc.a = 0.10f + night * 0.75f;
            _lampGlow.SetColor("_BaseColor", gc);
            _lampGlow.SetColor("_EmissionColor",
                new Color(1f, 0.70f, 0.32f) * (0.12f + night * 2.4f));
            var c = _lampGround.GetColor("_BaseColor");
            c.a = 0.03f + night * 0.30f;
            _lampGround.SetColor("_BaseColor", c);
            _lampGround.SetColor("_EmissionColor",
                new Color(1f, 0.62f, 0.28f) * night * 0.8f);
        }

        // ---------------------------------------------- jalan desa
        void BuildVillageRoad(int i)
        {
            var pc = PlazaCenter(i);
            var c = Centers[i];
            float var = (i % 3 - 1) * 4f;
            var pts = new List<Vector3>();
            if (Mathf.Abs(c.y) < 10f)
            {
                // Baris tengah: lurus ke utara menyatu EW utara.
                float x = c.x + Halves[i].x - 4f + var;
                pts.Add(new Vector3(pc.x + 34f, 0f, pc.y));
                pts.Add(new Vector3(x, 0f, pc.y + 6f));
                pts.Add(new Vector3(x + var * 0.5f, 0f,
                    (pc.y + 174f) * 0.5f));
                pts.Add(new Vector3(x, 0f,
                    ContinuousMapMexico.HighwayEwNorthZ(x) + 2f));
            }
            else if (c.y > 0f)
            {
                // Utara: tepi timur -> selatan -> barat -> spur
                // lama di x=center (jembatan sungai sudah ada).
                float x = c.x + Halves[i].x - 15f + var;
                pts.Add(new Vector3(pc.x + 40f, 0f, pc.y));
                pts.Add(new Vector3(x, 0f, pc.y));
                pts.Add(new Vector3(x, 0f, c.y - 120f));
                pts.Add(new Vector3(c.x, 0f, c.y - 120f));
                pts.Add(new Vector3(c.x, 0f, c.y - Halves[i].y - 4f));
            }
            else
            {
                float x = c.x + Halves[i].x - 15f + var;
                pts.Add(new Vector3(pc.x + 40f, 0f, pc.y));
                pts.Add(new Vector3(x, 0f, pc.y));
                pts.Add(new Vector3(x, 0f, c.y + 132f));
                pts.Add(new Vector3(c.x, 0f, c.y + 132f));
                pts.Add(new Vector3(c.x, 0f, c.y + Halves[i].y + 4f));
            }
            // Densify agar ribbon mengikuti terrain.
            var dense = new List<Vector3>();
            for (int k = 0; k < pts.Count - 1; k++)
            {
                float len = Vector3.Distance(pts[k], pts[k + 1]);
                int steps = Mathf.Max(1, Mathf.CeilToInt(len / 14f));
                for (int sIdx = 0; sIdx < steps; sIdx++)
                    dense.Add(Vector3.Lerp(pts[k], pts[k + 1],
                        sIdx / (float)steps));
            }
            dense.Add(pts[pts.Count - 1]);
            var mb = new MB();
            mb.Ribbon(dense, 7.5f, 0.03f);
            var dirt = Resources.Load<Material>(
                "Prompt12/Mat_P12_DirtRoad");
            MeshGo(_cull, "JalanDesaP14_" + i, mb,
                dirt != null ? dirt : Mat("Mat_P14_JalanTanah",
                    new Color(0.62f, 0.52f, 0.38f), 0.06f));
        }

        // -------------------------------------------- markas rival
        void BuildRivalBase(int i)
        {
            float hx = Centers[i].x - Halves[i].x + 54f;
            float hz = Centers[i].y + Halves[i].y - 54f;
            if (hx < BiomeMexico.CoastX(hz) + 48f)
                hx = BiomeMexico.CoastX(hz) + 48f;
            float gy = Prompt12VisualFinal.Height12(hx, hz);
            var holder = new GameObject("MarkasRivalP14_" + i);
            holder.transform.SetParent(_cull, false);
            holder.transform.position = new Vector3(hx, gy, hz);
            holder.transform.rotation =
                Quaternion.Euler(0f, (i % 3 - 1) * 10f, 0f);
            var keepCull = _cull;
            _cull = holder.transform;
            Spawn("HD/hacienda", "RivalHacienda_" + i,
                hx - 10f, hz + 8f, 168f + i * 6f, 1.3f);
            _cull = keepCull;
            TownBuildings--; // dihitung sebagai markas, bukan kota

            // Gudang berpagar: badan bata bertekstur + atap seng.
            var gudang = new MB();
            gudang.Box(new Vector3(18f, 3.4f, 10f),
                new Vector3(20f, 6.8f, 12f), 0f);
            MeshGo(holder.transform, "RivalGudang", gudang,
                Hd("Mat_Bata", new Color(0.55f, 0.34f, 0.24f)),
                true);
            var roof = new MB();
            roof.Box(new Vector3(18f, 7.3f, 10f),
                new Vector3(21.5f, 0.9f, 13.5f), 0f);
            MeshGo(holder.transform, "RivalGudangAtap", roof,
                Hd("Mat_Seng", new Color(0.48f, 0.50f, 0.52f)),
                true);
            // Pagar rendah keliling kompleks + gerbang selatan.
            var fence = new MB();
            for (float fx = -30f; fx <= 34f; fx += 4f)
            {
                if (Mathf.Abs(fx - 2f) > 5f)
                    fence.Box(new Vector3(fx, 0.9f, -20f),
                        new Vector3(0.32f, 1.8f, 0.32f), 0f);
                fence.Box(new Vector3(fx, 0.9f, 24f),
                    new Vector3(0.32f, 1.8f, 0.32f), 0f);
            }
            for (float fz = -20f; fz <= 24f; fz += 4f)
            {
                fence.Box(new Vector3(-30f, 0.9f, fz),
                    new Vector3(0.32f, 1.8f, 0.32f), 0f);
                fence.Box(new Vector3(34f, 0.9f, fz),
                    new Vector3(0.32f, 1.8f, 0.32f), 0f);
            }
            fence.Box(new Vector3(2f, 1.55f, -20f),
                new Vector3(64f, 0.18f, 0.18f), 0f);
            fence.Box(new Vector3(2f, 1.55f, 24f),
                new Vector3(64f, 0.18f, 0.18f), 0f);
            fence.Box(new Vector3(-30f, 1.55f, 2f),
                new Vector3(0.18f, 0.18f, 44f), 0f);
            fence.Box(new Vector3(34f, 1.55f, 2f),
                new Vector3(0.18f, 0.18f, 44f), 0f);
            MeshGo(holder.transform, "RivalPagar", fence,
                Hd("Mat_KayuGelap", new Color(0.36f, 0.26f, 0.17f)),
                true);
            // Menara jaga kecil.
            var tower = new MB();
            foreach (var o in new[]
            {
                new Vector2(-1.6f, -1.6f), new Vector2(1.6f, -1.6f),
                new Vector2(-1.6f, 1.6f), new Vector2(1.6f, 1.6f),
            })
                tower.Box(new Vector3(28f + o.x, 4.5f, -14f + o.y),
                    new Vector3(0.4f, 9f, 0.4f), 0f);
            tower.Box(new Vector3(28f, 9.4f, -14f),
                new Vector3(5.2f, 0.5f, 5.2f), 0f);
            tower.Box(new Vector3(28f, 11.6f, -14f),
                new Vector3(6f, 0.5f, 6f), 0f);
            foreach (var o in new[]
            {
                new Vector2(-2.4f, -2.4f), new Vector2(2.4f, -2.4f),
                new Vector2(-2.4f, 2.4f), new Vector2(2.4f, 2.4f),
            })
                tower.Box(new Vector3(28f + o.x, 10.5f, -14f + o.y),
                    new Vector3(0.3f, 2.2f, 0.3f), 0f);
            MeshGo(holder.transform, "RivalMenara", tower,
                Hd("Mat_Kayu", new Color(0.50f, 0.38f, 0.24f)),
                true);
            // Bendera faksi (disembunyikan saat region unlock).
            var flagHolder = new GameObject("RivalBendera_" + i);
            flagHolder.transform.SetParent(holder.transform, false);
            var pole = new MB();
            pole.Cyl(new Vector3(-24f, 0f, -14f),
                new Vector3(-24f, 13f, -14f), 0.18f, 6);
            MeshGo(flagHolder.transform, "TiangBendera", pole,
                Mat("Mat_P14_TiangBendera",
                    new Color(0.30f, 0.30f, 0.32f), 0.3f), true);
            var flag = new MB();
            flag.Quad(new Vector3(-24f, 12.8f, -14f),
                new Vector3(-17.5f, 12.2f, -13.2f),
                new Vector3(-17.5f, 9.9f, -13.2f),
                new Vector3(-24f, 10.2f, -14f));
            MeshGo(flagHolder.transform, "KainBendera", flag,
                Mat("Mat_P14_Bendera" + i, RivalColors[i],
                    0.2f, 1f, false));
            // Papan SEKTOR RIVAL + nama faksi.
            var labelHolder = new GameObject("RivalLabel_" + i);
            labelHolder.transform.SetParent(holder.transform, false);
            var board = new MB();
            board.Box(new Vector3(-3f, 1.6f, -23f),
                new Vector3(0.3f, 3.2f, 0.3f), 0f);
            board.Box(new Vector3(7f, 1.6f, -23f),
                new Vector3(0.3f, 3.2f, 0.3f), 0f);
            board.Box(new Vector3(2f, 3.9f, -23f),
                new Vector3(11f, 2.2f, 0.26f), 0f);
            MeshGo(labelHolder.transform, "PapanRival", board,
                Mat("Mat_P14_PapanRival" + i, RivalColors[i] * 0.55f,
                    0.18f), true);
            var tgo = new GameObject("TeksRival");
            tgo.transform.SetParent(labelHolder.transform, false);
            tgo.transform.localPosition =
                new Vector3(2f, 4.35f, -23.18f);
            tgo.transform.localRotation = Quaternion.identity;
            var tm = tgo.AddComponent<TextMesh>();
            tm.text = "SEKTOR RIVAL";
            tm.fontSize = 64;
            tm.characterSize = 0.13f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = Color.white;
            var tgo2 = new GameObject("TeksFaksi");
            tgo2.transform.SetParent(labelHolder.transform, false);
            tgo2.transform.localPosition =
                new Vector3(2f, 3.35f, -23.18f);
            tgo2.transform.localRotation = Quaternion.identity;
            var tm2 = tgo2.AddComponent<TextMesh>();
            tm2.text = RivalNames[i];
            tm2.fontSize = 48;
            tm2.characterSize = 0.075f;
            tm2.anchor = TextAnchor.MiddleCenter;
            tm2.alignment = TextAlignment.Center;
            tm2.fontStyle = FontStyle.Bold;
            tm2.color = new Color(1f, 0.85f, 0.55f);
            // SUV rival terparkir di dalam pagar.
            _cull = holder.transform;
            var suv = Spawn("Sketchfab/veh_suv", "RivalSuv_" + i,
                hx + 4f, hz - 8f, 24f + i * 17f, 1f);
            if (i % 3 == 0)
                Spawn("Sketchfab/veh_suv", "RivalSuvB_" + i,
                    hx + 13f, hz - 9f, 18f + i * 13f, 1f);
            _cull = keepCull;
            TownBuildings -= i % 3 == 0 ? 2 : 1;
            _ = suv;
            _rivalMarks.Add((i, flagHolder, labelHolder));
            RivalBases++;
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
            var pc4 = PlazaCenter(4);
            spots.Add(new Vector2(pc4.x + 28f, pc4.y + 30f));
            foreach (int i in new[] { 3, 8 })
            {
                float bx = Centers[i].x + Halves[i].x - 58f;
                float bz = Centers[i].y + Halves[i].y - 58f;
                spots.Add(new Vector2(bx + 6f, bz + 12f));
            }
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
