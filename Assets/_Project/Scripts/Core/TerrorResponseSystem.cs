using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 20: respons negara terhadap bintang Teror Nasional
    /// (EconomyAndHeatManager.TerrorStars), di samping raid lokal lama:
    /// - 1 bintang : 1 mobil patroli polisi lokal berkeliling wilayah
    ///               pemain, lampu sirene merah-biru berkedip.
    /// - 2 bintang : 2 mobil patroli.
    /// - 3 bintang : + 2 van SWAT taktis hitam berjaga dekat bangunan.
    /// - 4 bintang : + 1 helikopter DEA federal melayang di atas jalan
    ///               dekat Export Dock dengan lampu sorot + barikade
    ///               jalan (barrier bergaris + kerucut) di bawahnya.
    /// - 5 bintang : + helikopter DEA kedua (perburuan federal).
    /// Efek nyata: kurir yang melewati zona blokade helikopter
    /// melambat ke 20% kecepatan, dekat van SWAT 55%, dekat mobil
    /// patroli 80% (CourierVehicle membaca BlockadeSpeedFactorAt).
    /// Unit dibangun prosedural dari primitif (tanpa aset eksternal,
    /// aman komersial) dan mengikuti centroid bangunan pemain.
    /// </summary>
    public class TerrorResponseSystem : MonoBehaviour
    {
        public static TerrorResponseSystem Instance { get; private set; }

        public const float BlockadeRadius = 15f;
        public const float BlockadeSpeedFactor = 0.20f;
        public const float SwatSlowRadius = 11f;
        public const float SwatSpeedFactor = 0.55f;
        public const float PatrolSlowRadius = 9f;
        public const float PatrolSpeedFactor = 0.80f;

        enum UnitKind { Patrol, Swat, Helicopter }

        class Unit
        {
            public UnitKind kind;
            public GameObject root;
            public Transform rotor;
            public Renderer lightRed;
            public Renderer lightBlue;
            public float angle;       // posisi orbit mengelilingi anchor
            public float radius;
            public float speed;       // derajat orbit / detik
            public float height;
            public float phase;
        }

        readonly List<Unit> _units = new List<Unit>();
        GameObject _blockadeRoot;
        bool _initialized;
        bool _subscribed;
        float _time;

        /// <summary>Jumlah unit aktif per jenis (untuk HUD/log).</summary>
        public int PatrolCount => CountOf(UnitKind.Patrol);
        public int SwatCount => CountOf(UnitKind.Swat);
        public int HelicopterCount => CountOf(UnitKind.Helicopter);
        /// <summary>Blokade jalan DEA sedang aktif (bintang >= 4).</summary>
        public bool IsBlockadeActive => HelicopterCount > 0;
        /// <summary>Titik barikade jalan di bawah helikopter DEA.</summary>
        public Vector3 BlockadePosition { get; private set; }

        int CountOf(UnitKind kind)
        {
            int n = 0;
            foreach (var u in _units) if (u.kind == kind) n++;
            return n;
        }

        void Awake() => Init();

        /// <summary>Inisialisasi singleton (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            if (_initialized) { Subscribe(); SyncToStars(); return; }
            _initialized = true;
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                return;
            }
            Instance = this;
            Subscribe();
            SyncToStars();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return;
            eco.OnTerrorStarsChanged += HandleStarsChanged;
            _subscribed = true;
        }

        void OnDestroy()
        {
            if (_subscribed && EconomyAndHeatManager.Instance != null)
                EconomyAndHeatManager.Instance.OnTerrorStarsChanged -=
                    HandleStarsChanged;
            if (Instance == this) Instance = null;
        }

        void HandleStarsChanged(int oldStars, int newStars)
        {
            SyncToStars();
            Debug.Log("TEROR_RESPONS bintang=" + newStars +
                      " patroli=" + PatrolCount +
                      " swat=" + SwatCount +
                      " helikopterDEA=" + HelicopterCount +
                      " blokade=" + IsBlockadeActive);
        }

        /// <summary>Komposisi unit yang wajib ada untuk level bintang.</summary>
        public static void DesiredCounts(int stars, out int patrol,
                                         out int swat, out int heli)
        {
            patrol = stars >= 2 ? 2 : stars == 1 ? 1 : 0;
            swat = stars >= 3 ? 2 : 0;
            heli = stars >= 5 ? 2 : stars == 4 ? 1 : 0;
        }

        /// <summary>
        /// Samakan unit di dunia dengan bintang teror sekarang
        /// (spawn unit baru / tarik unit berlebih). Idempoten.
        /// </summary>
        public void SyncToStars()
        {
            var eco = EconomyAndHeatManager.Instance;
            int stars = eco != null ? eco.TerrorStars : 0;
            DesiredCounts(stars, out int patrol, out int swat, out int heli);
            SyncKind(UnitKind.Patrol, patrol);
            SyncKind(UnitKind.Swat, swat);
            SyncKind(UnitKind.Helicopter, heli);
            UpdateBlockadeVisual();
        }

        void SyncKind(UnitKind kind, int desired)
        {
            while (CountOf(kind) < desired) SpawnUnit(kind);
            for (int i = _units.Count - 1; i >= 0 && CountOf(kind) > desired; i--)
            {
                if (_units[i].kind != kind) continue;
                DestroyObj(_units[i].root);
                _units.RemoveAt(i);
            }
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>
        /// Gerakkan unit respons. Di game dipanggil Update; perekam
        /// preview memanggil manual per frame.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            Subscribe();
            _time += deltaTime;
            Vector3 anchor = AnchorPosition();
            BlockadePosition = BlockadePoint(anchor);
            bool sirenPhase = Mathf.Repeat(_time * 2.2f, 1f) < 0.5f;
            foreach (var u in _units)
            {
                u.angle += u.speed * deltaTime;
                float rad = u.angle * Mathf.Deg2Rad;
                Vector3 center = u.kind == UnitKind.Helicopter
                    ? BlockadePosition : anchor;
                float bob = u.kind == UnitKind.Helicopter
                    ? Mathf.Sin(_time * 1.6f + u.phase) * 0.7f : 0f;
                Vector3 pos = center + new Vector3(
                    Mathf.Cos(rad) * u.radius, u.height + bob,
                    Mathf.Sin(rad) * u.radius);
                Vector3 tangent = new Vector3(-Mathf.Sin(rad), 0f,
                                              Mathf.Cos(rad));
                if (u.speed < 0f) tangent = -tangent;
                u.root.transform.position = pos;
                if (tangent.sqrMagnitude > 0.001f)
                    u.root.transform.rotation = Quaternion.LookRotation(
                        tangent, Vector3.up);
                if (u.rotor != null)
                    u.rotor.Rotate(0f, 900f * deltaTime, 0f,
                                   Space.Self);
                if (u.lightRed != null)
                    u.lightRed.sharedMaterial = MatEmissive(sirenPhase
                        ? new Color(1f, 0.12f, 0.10f)
                        : new Color(0.35f, 0.05f, 0.05f));
                if (u.lightBlue != null)
                    u.lightBlue.sharedMaterial = MatEmissive(sirenPhase
                        ? new Color(0.05f, 0.08f, 0.35f)
                        : new Color(0.15f, 0.35f, 1f));
            }
            if (_blockadeRoot != null)
            {
                _blockadeRoot.SetActive(IsBlockadeActive);
                if (IsBlockadeActive)
                    _blockadeRoot.transform.position = BlockadePosition;
            }
        }

        /// <summary>
        /// Pengali kecepatan kurir di posisi ini akibat respons
        /// negara: blokade helikopter DEA paling berat, lalu SWAT,
        /// lalu patroli lokal. 1 = tidak terpengaruh.
        /// </summary>
        public float BlockadeSpeedFactorAt(Vector3 pos)
        {
            float factor = 1f;
            foreach (var u in _units)
            {
                if (u.root == null) continue;
                Vector3 d = u.root.transform.position - pos;
                d.y = 0f;
                float dist = d.magnitude;
                if (u.kind == UnitKind.Helicopter)
                {
                    // Zona blokade berpusat di barikade jalan.
                    Vector3 bd = BlockadePosition - pos;
                    bd.y = 0f;
                    if (bd.magnitude < BlockadeRadius)
                        factor = Mathf.Min(factor, BlockadeSpeedFactor);
                }
                else if (u.kind == UnitKind.Swat &&
                         dist < SwatSlowRadius)
                    factor = Mathf.Min(factor, SwatSpeedFactor);
                else if (u.kind == UnitKind.Patrol &&
                         dist < PatrolSlowRadius)
                    factor = Mathf.Min(factor, PatrolSpeedFactor);
            }
            return factor;
        }

        // ---------------------------------------------------------- anchor
        /// <summary>Centroid bangunan pemain (fallback Valle Inicial).</summary>
        Vector3 AnchorPosition()
        {
            var eco = EconomyAndHeatManager.Instance;
            Vector3 sum = Vector3.zero;
            int n = 0;
            if (eco != null)
                foreach (BuildingBase b in eco.Buildings)
                    if (b != null && b.IsPlaced)
                    {
                        sum += b.transform.position;
                        n++;
                    }
            if (n == 0) return new Vector3(-102f, 0f, 4f);
            Vector3 c = sum / n;
            c.y = 0f;
            return c;
        }

        /// <summary>
        /// Titik blokade: tile jalan pemain terdekat ke Export Dock
        /// (atau anchor bila belum ada jalan/dock), agar helikopter
        /// benar-benar memblokade jalan logistik.
        /// </summary>
        Vector3 BlockadePoint(Vector3 anchor)
        {
            Vector3 near = anchor;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
                foreach (BuildingBase b in eco.Buildings)
                    if (b is ExportDock && b.IsPlaced)
                    {
                        near = b.transform.position;
                        break;
                    }
            Vector3 best = near + new Vector3(10f, 0f, 10f);
            float bestDist = float.MaxValue;
            foreach (var pair in RoadNetwork.AllTiles)
            {
                Vector3 p = new Vector3(pair.Key.x * 2f, 0f,
                                        pair.Key.y * 2f);
                float d = Vector3.Distance(p, near);
                if (d < bestDist) { bestDist = d; best = p; }
            }
            best.y = 0f;
            return best;
        }

        // ---------------------------------------------------------- spawn
        void SpawnUnit(UnitKind kind)
        {
            int index = CountOf(kind);
            var root = new GameObject(
                kind == UnitKind.Patrol ? "PatroliPolisi" + (index + 1) :
                kind == UnitKind.Swat ? "VanSWAT" + (index + 1) :
                                        "HelikopterDEA" + (index + 1));
            root.transform.SetParent(transform, false);
            var unit = new Unit
            {
                kind = kind,
                root = root,
                phase = index * 2.1f,
                angle = index * 150f + (kind == UnitKind.Swat ? 70f :
                        kind == UnitKind.Helicopter ? 20f : 0f),
                radius = kind == UnitKind.Patrol ? 30f + index * 6f :
                         kind == UnitKind.Swat ? 20f + index * 5f :
                                                 9f + index * 7f,
                speed = kind == UnitKind.Patrol ? 7f :
                        kind == UnitKind.Swat ? -4.5f : 16f,
                height = kind == UnitKind.Helicopter ? 15f : 0f,
            };
            if (kind == UnitKind.Helicopter) BuildHelicopter(unit);
            else BuildGroundVehicle(unit, kind == UnitKind.Swat);
            _units.Add(unit);
            Tick(0.001f); // tempatkan langsung, jangan di origin
        }

        void BuildGroundVehicle(Unit unit, bool swat)
        {
            Transform t = unit.root.transform;
            var bodyColor = swat ? new Color(0.07f, 0.08f, 0.10f)
                                 : new Color(0.92f, 0.93f, 0.95f);
            float len = swat ? 5.6f : 4.4f;
            float wid = swat ? 2.3f : 2.0f;
            float hgt = swat ? 2.2f : 1.1f;
            Prim(PrimitiveType.Cube, t, Mat(bodyColor),
                 new Vector3(0f, 0.55f + hgt * 0.5f, 0f),
                 new Vector3(wid, hgt, len));
            // Kabin / kaca depan.
            Prim(PrimitiveType.Cube, t,
                 Mat(new Color(0.10f, 0.16f, 0.24f)),
                 new Vector3(0f, 0.55f + hgt + 0.32f,
                             swat ? len * 0.28f : -0.1f),
                 new Vector3(wid * 0.86f, 0.65f,
                             swat ? 1.3f : 2.0f));
            if (!swat)
            {
                // Garis biru polisi di sisi bodi.
                foreach (float sx in new[] { -1f, 1f })
                    Prim(PrimitiveType.Cube, t,
                         Mat(new Color(0.10f, 0.25f, 0.75f)),
                         new Vector3(sx * (wid * 0.5f + 0.02f), 1.05f, 0f),
                         new Vector3(0.06f, 0.34f, len * 0.92f));
            }
            else
            {
                // Pelat baja + tulisan SWAT di sisi van.
                foreach (float sx in new[] { -1f, 1f })
                    Prim(PrimitiveType.Cube, t,
                         Mat(new Color(0.16f, 0.18f, 0.22f)),
                         new Vector3(sx * (wid * 0.5f + 0.02f), 1.7f, -0.4f),
                         new Vector3(0.06f, 0.9f, len * 0.6f));
            }
            // Roda.
            foreach (float sx in new[] { -1f, 1f })
            foreach (float sz in new[] { -1f, 1f })
            {
                var wheel = Prim(PrimitiveType.Cylinder, t,
                    Mat(new Color(0.05f, 0.05f, 0.06f)),
                    new Vector3(sx * wid * 0.5f, 0.42f,
                                sz * len * 0.34f),
                    new Vector3(0.84f, 0.22f, 0.84f));
                wheel.transform.localRotation =
                    Quaternion.Euler(0f, 0f, 90f);
            }
            // Light bar sirene merah-biru di atap.
            float roofY = 0.55f + hgt + (swat ? 0.72f : 0.72f);
            var red = Prim(PrimitiveType.Cube, t,
                MatEmissive(new Color(1f, 0.12f, 0.10f)),
                new Vector3(-wid * 0.24f, roofY, swat ? len * 0.28f : -0.1f),
                new Vector3(wid * 0.42f, 0.26f, 0.55f));
            var blue = Prim(PrimitiveType.Cube, t,
                MatEmissive(new Color(0.15f, 0.35f, 1f)),
                new Vector3(wid * 0.24f, roofY, swat ? len * 0.28f : -0.1f),
                new Vector3(wid * 0.42f, 0.26f, 0.55f));
            unit.lightRed = red.GetComponent<Renderer>();
            unit.lightBlue = blue.GetComponent<Renderer>();
            MakeLabel(t, swat ? "SWAT" : "POLISI",
                      swat ? new Color(1f, 0.85f, 0.30f) : Color.white,
                      roofY + 1.5f, swat ? 0.85f : 0.7f);
        }

        void BuildHelicopter(Unit unit)
        {
            Transform t = unit.root.transform;
            var hull = new Color(0.10f, 0.13f, 0.18f);
            // Badan + kokpit kaca.
            Prim(PrimitiveType.Sphere, t, Mat(hull),
                 new Vector3(0f, 0f, 0.6f), new Vector3(2.4f, 2.0f, 4.6f));
            Prim(PrimitiveType.Sphere, t,
                 Mat(new Color(0.25f, 0.45f, 0.60f)),
                 new Vector3(0f, 0.25f, 2.1f),
                 new Vector3(1.9f, 1.5f, 1.8f));
            // Garis kuning DEA di sisi badan.
            foreach (float sx in new[] { -1f, 1f })
                Prim(PrimitiveType.Cube, t,
                     MatEmissive(new Color(0.95f, 0.75f, 0.15f)),
                     new Vector3(sx * 1.22f, -0.1f, 0.4f),
                     new Vector3(0.08f, 0.4f, 3.2f));
            // Ekor + sirip + rotor ekor.
            Prim(PrimitiveType.Cube, t, Mat(hull),
                 new Vector3(0f, 0.35f, -3.4f),
                 new Vector3(0.55f, 0.7f, 4.2f));
            Prim(PrimitiveType.Cube, t, Mat(hull),
                 new Vector3(0f, 1.0f, -5.3f),
                 new Vector3(0.18f, 1.5f, 0.9f));
            // Skid pendaratan.
            foreach (float sx in new[] { -1f, 1f })
            {
                Prim(PrimitiveType.Cube, t,
                     Mat(new Color(0.25f, 0.27f, 0.30f)),
                     new Vector3(sx * 1.0f, -1.55f, 0.6f),
                     new Vector3(0.16f, 0.16f, 4.4f));
                Prim(PrimitiveType.Cube, t,
                     Mat(new Color(0.25f, 0.27f, 0.30f)),
                     new Vector3(sx * 1.0f, -1.05f, 0.6f),
                     new Vector3(0.14f, 0.9f, 0.14f));
            }
            // Tiang + rotor utama berputar.
            Prim(PrimitiveType.Cylinder, t,
                 Mat(new Color(0.25f, 0.27f, 0.30f)),
                 new Vector3(0f, 1.25f, 0.3f),
                 new Vector3(0.35f, 0.55f, 0.35f));
            var rotor = new GameObject("RotorDEA");
            rotor.transform.SetParent(t, false);
            rotor.transform.localPosition = new Vector3(0f, 1.6f, 0.3f);
            foreach (float a in new[] { 0f, 90f })
            {
                var blade = Prim(PrimitiveType.Cube, rotor.transform,
                    Mat(new Color(0.08f, 0.09f, 0.11f)),
                    Vector3.zero, new Vector3(11f, 0.08f, 0.55f));
                blade.transform.localRotation =
                    Quaternion.Euler(0f, a, 0f);
            }
            unit.rotor = rotor.transform;
            // Lampu strobo merah-biru di ekor.
            var red = Prim(PrimitiveType.Sphere, t,
                MatEmissive(new Color(1f, 0.12f, 0.10f)),
                new Vector3(-0.45f, 0.35f, -5.4f),
                Vector3.one * 0.45f);
            var blue = Prim(PrimitiveType.Sphere, t,
                MatEmissive(new Color(0.15f, 0.35f, 1f)),
                new Vector3(0.45f, 0.35f, -5.4f),
                Vector3.one * 0.45f);
            unit.lightRed = red.GetComponent<Renderer>();
            unit.lightBlue = blue.GetComponent<Renderer>();
            // Kerucut lampu sorot ke barikade di bawah.
            var cone = Prim(PrimitiveType.Cylinder, t,
                MatTransparent(new Color(1f, 0.92f, 0.55f, 0.13f)),
                new Vector3(0f, -7.6f, 0.8f),
                new Vector3(7.5f, 7.2f, 7.5f));
            cone.GetComponent<Renderer>().shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            MakeLabel(t, "DEA", new Color(1f, 0.85f, 0.30f), 3.1f, 1.0f);
        }

        /// <summary>Barikade jalan: 2 barrier bergaris + kerucut oranye.</summary>
        void UpdateBlockadeVisual()
        {
            if (_blockadeRoot == null)
            {
                _blockadeRoot = new GameObject("BlokadeJalanDEA");
                _blockadeRoot.transform.SetParent(transform, false);
                Transform t = _blockadeRoot.transform;
                foreach (float z in new[] { -2.2f, 2.2f })
                {
                    // Papan barrier putih-merah.
                    for (int i = 0; i < 5; i++)
                        Prim(PrimitiveType.Cube, t,
                            Mat(i % 2 == 0
                                ? new Color(0.92f, 0.92f, 0.92f)
                                : new Color(0.85f, 0.15f, 0.12f)),
                            new Vector3(-3.2f + i * 1.6f, 1.05f, z),
                            new Vector3(1.6f, 0.55f, 0.18f));
                    foreach (float sx in new[] { -3.4f, 3.4f })
                        Prim(PrimitiveType.Cube, t,
                            Mat(new Color(0.30f, 0.30f, 0.33f)),
                            new Vector3(sx, 0.5f, z),
                            new Vector3(0.22f, 1.0f, 0.7f));
                }
                foreach (float x in new[] { -4.6f, -1.6f, 1.6f, 4.6f })
                {
                    Prim(PrimitiveType.Cylinder, t,
                        Mat(new Color(0.95f, 0.45f, 0.10f)),
                        new Vector3(x, 0.45f, 0f),
                        new Vector3(0.55f, 0.45f, 0.55f));
                    Prim(PrimitiveType.Cylinder, t,
                        Mat(Color.white),
                        new Vector3(x, 0.55f, 0f),
                        new Vector3(0.42f, 0.16f, 0.42f));
                }
                MakeLabel(t, "BLOKADE DEA",
                          new Color(1f, 0.45f, 0.35f), 2.6f, 0.8f);
            }
            _blockadeRoot.SetActive(IsBlockadeActive);
            if (IsBlockadeActive)
                _blockadeRoot.transform.position = BlockadePosition;
        }

        static void MakeLabel(Transform parent, string text, Color color,
                              float y, float size)
        {
            var go = new GameObject("Label" + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, y, 0f);
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = size * 0.16f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.fontStyle = FontStyle.Bold;
            tm.color = color;
            // Label selalu menghadap kamera isometrik (yaw 45 bawaan).
            go.transform.localRotation = Quaternion.Euler(38f, 45f, 0f);
        }

        // ---------------------------------------------------------- material
        static readonly Dictionary<string, Material> _matCache =
            new Dictionary<string, Material>();

        static Material Mat(Color color) => CachedMat(color, false, false);
        static Material MatEmissive(Color color) =>
            CachedMat(color, true, false);
        static Material MatTransparent(Color color) =>
            CachedMat(color, false, true);

        static Material CachedMat(Color color, bool emissive,
                                  bool transparent)
        {
            string key = color + "|" + emissive + "|" + transparent;
            if (_matCache.TryGetValue(key, out var m) && m != null)
                return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            if (emissive)
            {
                m.SetColor("_EmissionColor", color * 2.2f);
                m.EnableKeyword("_EMISSION");
            }
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue =
                    (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            _matCache[key] = m;
            return m;
        }

        static GameObject Prim(PrimitiveType type, Transform parent,
                               Material material, Vector3 localPos,
                               Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyObj(col);
            return go;
        }

        static void DestroyObj(Object obj)
        {
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
