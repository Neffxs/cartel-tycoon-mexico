using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using GameTycoon.Building;
using GameTycoon.Logistics;

namespace GameTycoon.Core
{
    /// <summary>
    /// Fase B visual overhaul (runtime, idempoten): aksen identitas
    /// tiap tipe bangunan pemain di atas komposit prefab yang sudah
    /// ada, cincin sinyal taktis transparan (pengganti bola magenta)
    /// untuk Media/Crypto/SafeHouse/Radar informan, glow headlight
    /// kendaraan, dan perbaikan renderer bermaterial hilang/magenta
    /// menjadi URP Lit. Tanpa collider baru (tap/grid/NavMesh utuh),
    /// tanpa mengubah HUD/onClick/fitur Tahap 1-54.
    /// </summary>
    public class VisualFaseB : MonoBehaviour
    {
        static readonly Dictionary<string, Material> Mats =
            new Dictionary<string, Material>();
        readonly List<Transform> _rings = new List<Transform>();
        float _scanTimer;
        float _time;

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            // Scene awal MainMenu; Main dimuat belakangan.
            SceneManager.sceneLoaded += OnSceneLoaded;
            TryCreate(SceneManager.GetActiveScene());
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode) =>
            TryCreate(scene);

        static void TryCreate(Scene scene)
        {
            if (scene.name != "Main") return;
            if (FindFirstObjectByType<VisualFaseB>() != null) return;
            new GameObject("VisualFaseBBootstrap")
                .AddComponent<VisualFaseB>();
        }

        void Start() { Debug.Log("VISUAL_FASEB bootstrap"); Scan(); }

        void Update()
        {
            _time += Time.deltaTime;
            // Cincin sinyal mengembang + memudar berulang.
            for (int i = _rings.Count - 1; i >= 0; i--)
            {
                var ring = _rings[i];
                if (ring == null) { _rings.RemoveAt(i); continue; }
                float phase = (_time * 0.35f + i * 0.33f) % 1f;
                float s = 2f + phase * 9f;
                ring.localScale = new Vector3(s, 0.12f, s);
                var r = ring.GetComponent<Renderer>();
                if (r != null)
                {
                    var c = r.material.GetColor("_BaseColor");
                    // Alpha rendah: gelombang halus, bukan cakram.
                    c.a = 0.32f * (1f - phase);
                    r.material.SetColor("_BaseColor", c);
                }
            }
            _scanTimer -= Time.deltaTime;
            if (_scanTimer <= 0f) { _scanTimer = 1.5f; Scan(); }
        }

        void Scan()
        {
            foreach (var b in FindObjectsByType<BuildingBase>(
                         FindObjectsSortMode.None))
            {
                if (b == null || !b.gameObject.activeInHierarchy) continue;
                if (b.transform.Find("VisualFaseB") == null)
                    BuildIdentity(b);
                FixMagenta(b.transform);
            }
            foreach (var v in FindObjectsByType<CourierVehicle>(
                         FindObjectsSortMode.None))
            {
                if (v == null) continue;
                if (v.transform.Find("VisualFaseB") == null)
                    BuildHeadlights(v.transform);
                FixMagenta(v.transform);
            }
        }

        // --------------------------------------------- material
        static Material Mat(string key, Color color, float emission = 0f,
                            bool transparent = false)
        {
            if (Mats.TryGetValue(key, out var m) && m != null) return m;
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            m = new Material(shader);
            m.enableInstancing = true; // GPU Instancing
            // Transparan wajib alpha rendah sejak awal; alpha 1
            // membuat cincin tampil sebagai cakram solid.
            if (transparent && color.a > 0.40f) color.a = 0.40f;
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", 0.45f);
            if (emission > 0f)
            {
                m.EnableKeyword("_EMISSION");
                // Transparan: emission moderat (maks 0.5), jangan
                // pekat menutupi alpha cincin gelombang.
                float e = transparent
                    ? Mathf.Min(emission, 0.5f) : emission;
                m.SetColor("_EmissionColor", new Color(
                    color.r * e, color.g * e, color.b * e, 1f));
            }
            if (transparent)
            {
                m.SetFloat("_Surface", 1f); // Transparent
                m.SetFloat("_Blend", 0f);   // Alpha blend
                // WAJIB eksplisit: default URP Lit hasil
                // new Material adalah _SrcBlend=One/_DstBlend=Zero
                // (opaque), dan menyetel _Surface/_Blend dari
                // script tidak menjalankan logika ShaderGUI yang
                // mengubahnya. Tanpa dua baris ini alpha diabaikan
                // dan cincin jadi cakram solid.
                m.SetFloat("_SrcBlend", (float)UnityEngine
                    .Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)UnityEngine
                    .Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f); // depth write off
                m.SetFloat("_Cull", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue =
                    (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            Mats[key] = m;
            return m;
        }

        /// <summary>
        /// Bola magenta = material hilang/shader tak ter-include/
        /// warna magenta polos. Ganti URP Lit taktis, jangan biarkan
        /// pink polos tampil di bangunan/kendaraan pemain.
        /// </summary>
        static void FixMagenta(Transform root)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mat = r.sharedMaterial;
                bool bad = mat == null || mat.shader == null ||
                    mat.shader.name.Contains("Hidden/InternalError");
                if (!bad && mat.HasProperty("_BaseColor"))
                {
                    var c = mat.GetColor("_BaseColor");
                    bad = c.r > 0.85f && c.g < 0.25f && c.b > 0.85f;
                }
                if (bad)
                    r.sharedMaterial = Mat("PerbaikanMagenta",
                        new Color(0.16f, 0.35f, 0.38f), 0.6f);
            }
        }

        static GameObject Prim(Transform parent, string name,
                               PrimitiveType type, Vector3 pos,
                               Vector3 scale, Material mat,
                               Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation = Quaternion.Euler(euler);
            var rend = go.GetComponent<Renderer>();
            rend.sharedMaterial = mat;
            rend.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col); // jangan ganggu tap/grid
            return go;
        }

        void SignalRings(Transform root, float y, Color color)
        {
            var ringColor =
                new Color(color.r, color.g, color.b, 0.32f);
            for (int i = 0; i < 3; i++)
            {
                // Material per cincin agar alpha bisa berdenyut.
                // Kunci cache per warna: kunci tunggal membuat
                // Crypto/SafeHouse mengklon warna bangunan pertama
                // yang discan (mis. cyan Media untuk semua).
                var mat = new Material(Mat(
                    "SinyalBasis" +
                        ColorUtility.ToHtmlStringRGBA(ringColor),
                    ringColor, 0.4f, true));
                var ring = Prim(root, "CincinSinyalFaseB",
                    PrimitiveType.Cylinder, new Vector3(0f, y, 0f),
                    new Vector3(3f, 0.12f, 3f), mat);
                _rings.Add(ring.transform);
            }
            // Sinar vertikal tipis penanda sinyal.
            var beamColor =
                new Color(color.r, color.g, color.b, 0.22f);
            Prim(root, "SinarSinyalFaseB", PrimitiveType.Cylinder,
                 new Vector3(0f, y + 2.5f, 0f),
                 new Vector3(0.35f, 5f, 0.35f),
                 Mat("SinarSinyal" +
                         ColorUtility.ToHtmlStringRGBA(beamColor),
                     beamColor, 0.5f, true));
        }

        // --------------------------------------------- identitas
        void BuildIdentity(BuildingBase b)
        {
            var root = new GameObject("VisualFaseB");
            root.transform.SetParent(b.transform, false);
            string n = b.buildingName ?? "";
            float hx = b.footprint.x * 0.5f, hz = b.footprint.y * 0.5f;
            var gold = Mat("EmasFaseB", new Color(0.83f, 0.69f, 0.22f),
                           0.7f);
            var steel = Mat("BajaFaseB", new Color(0.45f, 0.50f, 0.55f));
            var cyan = new Color(0.20f, 0.85f, 0.90f);

            if (n.Contains("Media"))
            {   // Antena tinggi + papan TV + cincin siaran.
                Prim(root.transform, "AntenaMedia",
                     PrimitiveType.Cylinder,
                     new Vector3(hx - 1f, 8f, hz - 1f),
                     new Vector3(0.18f, 8f, 0.18f), steel);
                Prim(root.transform, "LampuAntena",
                     PrimitiveType.Sphere,
                     new Vector3(hx - 1f, 16.2f, hz - 1f),
                     Vector3.one * 0.55f,
                     Mat("BeaconMerahFaseB",
                         new Color(1f, 0.2f, 0.15f), 2.2f));
                SignalRings(root.transform, 12f, cyan);
            }
            else if (n.Contains("Crypto"))
            {   // Kaca biru menyala + parabola + cincin data.
                Prim(root.transform, "ParabolaCrypto",
                     PrimitiveType.Sphere,
                     new Vector3(-hx + 1.2f, 7.5f, hz - 1f),
                     new Vector3(2.4f, 2.4f, 0.8f),
                     Mat("KacaBiruFaseB",
                         new Color(0.15f, 0.45f, 0.95f), 1.4f),
                     new Vector3(-35f, 30f, 0f));
                SignalRings(root.transform, 9f,
                            new Color(0.35f, 0.65f, 1f));
            }
            else if (n.Contains("Safe House") || n.Contains("Suaka"))
            {   // Perisai suaka emas, bukan bola magenta.
                SignalRings(root.transform, 8f,
                            new Color(0.95f, 0.78f, 0.30f));
            }
            else if (n.Contains("Lab"))
            {   // Tangki kimia + cerobong ventilasi berdenyut asap.
                Prim(root.transform, "TangkiKimiaFaseB",
                     PrimitiveType.Cylinder,
                     new Vector3(hx - 1.4f, 2.6f, -hz + 1.4f),
                     new Vector3(2.2f, 5.2f, 2.2f),
                     Mat("TangkiKimia", new Color(0.30f, 0.75f, 0.45f),
                         0.5f));
                Prim(root.transform, "VentilasiLab",
                     PrimitiveType.Cylinder,
                     new Vector3(-hx + 1.2f, 6.5f, hz - 1.2f),
                     new Vector3(0.9f, 5f, 0.9f), steel);
            }
            else if (n.Contains("Fire"))
            {   // Lis merah pemadam + beacon.
                Prim(root.transform, "LisPemadam",
                     PrimitiveType.Cube, new Vector3(0f, 5.6f, -hz),
                     new Vector3(b.footprint.x, 0.7f, 0.3f),
                     Mat("MerahPemadam", new Color(0.80f, 0.14f, 0.12f),
                         0.8f));
            }
            else if (n.Contains("Water"))
            {   // Pita biru tangki tinggi.
                Prim(root.transform, "PitaTangkiAir",
                     PrimitiveType.Cylinder, new Vector3(0f, 9f, 0f),
                     new Vector3(4.6f, 0.8f, 4.6f),
                     Mat("BiruAir", new Color(0.15f, 0.55f, 0.85f),
                         0.7f));
            }
            else if (n.Contains("Nightclub") || n.Contains("Laundromat")
                     || n.Contains("Lavanderia"))
            {   // Neon tepi atap (cyan/emas taktis, bukan pink polos).
                Prim(root.transform, "NeonAtap",
                     PrimitiveType.Cube, new Vector3(0f, 6.2f, -hz),
                     new Vector3(b.footprint.x * 0.9f, 0.35f, 0.35f),
                     Mat("NeonCyanFaseB", cyan, 2.4f));
                Prim(root.transform, "NeonAtapSamping",
                     PrimitiveType.Cube, new Vector3(-hx, 6.2f, 0f),
                     new Vector3(0.35f, 0.35f, b.footprint.y * 0.9f),
                     Mat("NeonEmasFaseB",
                         new Color(1f, 0.72f, 0.25f), 2.2f));
            }
            else if (n.Contains("Farm") || n.Contains("Avocado"))
            {   // Pita irigasi biru di tepi lahan.
                Prim(root.transform, "PipaIrigasi",
                     PrimitiveType.Cylinder,
                     new Vector3(0f, 0.5f, -hz + 0.6f),
                     new Vector3(0.35f, b.footprint.x * 0.5f, 0.35f),
                     Mat("BiruAir", new Color(0.15f, 0.55f, 0.85f),
                         0.5f), new Vector3(0f, 0f, 90f));
            }
            else if (n.Contains("Helipad") || n.Contains("Drone")
                     || n.Contains("Airstrip") || n.Contains("Air"))
            {   // Marka landasan menyala di sudut pad.
                foreach (float sx in new[] { -1f, 1f })
                foreach (float sz in new[] { -1f, 1f })
                    Prim(root.transform, "LampuLandasanFaseB",
                         PrimitiveType.Sphere,
                         new Vector3(sx * (hx - 0.5f), 0.45f,
                                     sz * (hz - 0.5f)),
                         Vector3.one * 0.5f,
                         Mat("LampuLandasan",
                             new Color(1f, 0.80f, 0.35f), 2.4f));
            }
            else
            {   // Semua tipe lain: lis emas Sinaloa di muka depan
                // sebagai aksen identitas seragam yang terbaca.
                Prim(root.transform, "LisEmasFaseB",
                     PrimitiveType.Cube, new Vector3(0f, 0.35f, -hz),
                     new Vector3(b.footprint.x * 0.92f, 0.5f, 0.3f),
                     gold);
            }
            Debug.Log("VISUAL_FASEB identitas=" + n);
        }

        void BuildHeadlights(Transform vehicle)
        {
            var root = new GameObject("VisualFaseB");
            root.transform.SetParent(vehicle, false);
            var glow = Mat("HeadlightFaseB",
                           new Color(1f, 0.88f, 0.55f), 2.6f);
            foreach (float sx in new[] { -0.8f, 0.8f })
                Prim(root.transform, "HeadlightGlow",
                     PrimitiveType.Sphere,
                     new Vector3(sx, 0.9f, 2.6f),
                     Vector3.one * 0.42f, glow);
            // Strobo kecil di atap (terbaca malam, tanpa Light mahal).
            Prim(root.transform, "StroboAtap",
                 PrimitiveType.Sphere, new Vector3(0f, 2.5f, 0f),
                 Vector3.one * 0.35f,
                 Mat("StroboAmber", new Color(1f, 0.55f, 0.12f),
                     2.4f));
        }
    }
}
