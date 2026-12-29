using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Unity.AI.Navigation;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GameTycoon.Camera;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>
    /// Jaringan jalan pemain (Tahap 9): registry tile jalan tanah/aspal
    /// snap grid 2x2. Kurir memprioritaskan jalan (biaya A* rendah +
    /// NavMesh area cost rendah) dan 2x lebih cepat di aspal dibanding
    /// off-road gurun.
    /// </summary>
    public static class RoadNetwork
    {
        public enum RoadKind { None, Dirt, Asphalt }

        public const int DirtArea = 3;    // area NavMesh "JalanTanah"
        public const int AsphaltArea = 4; // area NavMesh "JalanAspal"

        static readonly Dictionary<Vector2Int, RoadKind> Tiles =
            new Dictionary<Vector2Int, RoadKind>();

        // Tahap 26: kondisi struktural tiap tile jalan 0..100%
        // (tile tanpa entri = 100% utuh). Aus oleh lalu lintas
        // kurir dan baku tembak di dekatnya; di bawah 50% kurir
        // melambat di tile itu dan visual retak/lubang muncul.
        static readonly Dictionary<Vector2Int, float> Conditions =
            new Dictionary<Vector2Int, float>();

        // Jalan bawaan peta 1200 (3 highway aspal + konektor tanah
        // pusat region -> highway) yang di-seed runtime dari rumus
        // SetupWorldMap1200/MinimapUI. Visualnya sudah ada sebagai
        // ribbon di scene; tile seeded HANYA untuk rute kurir:
        // tidak disimpan ke save, tidak aus/rusak, dan tidak
        // dibangunkan visual tile pemain. Tile pemain yang
        // menimpa seeded (ganti jenis / pulih dari save) lepas
        // dari set ini dan menjadi tile pemain biasa.
        static readonly HashSet<Vector2Int> Seeded =
            new HashSet<Vector2Int>();
        static bool _seeded;

        /// <summary>True bila tile adalah jalan bawaan hasil seed.</summary>
        public static bool IsSeeded(Vector2Int cell) =>
            Seeded.Contains(cell);
        public static int SeededTileCount => Seeded.Count;
        /// <summary>Tile jalan milik pemain (yang ikut save).</summary>
        public static int PlayerTileCount => Tiles.Count - Seeded.Count;

        // Pusat 10 region peta 1200 (sama SetupWorldMap1200.Regions).
        static readonly Vector2[] RegionCenters =
        {
            new Vector2(-390f, 393f), new Vector2(0f, 393f),
            new Vector2(390f, 393f), new Vector2(-450f, 0f),
            new Vector2(-150f, 0f), new Vector2(150f, 0f),
            new Vector2(450f, 0f), new Vector2(-390f, -393f),
            new Vector2(0f, -393f), new Vector2(390f, -393f),
        };
        static readonly Vector2[] RegionHalves =
        {
            new Vector2(157.5f, 157.5f), new Vector2(157.5f, 157.5f),
            new Vector2(157.5f, 157.5f), new Vector2(120f, 150f),
            new Vector2(120f, 150f), new Vector2(120f, 150f),
            new Vector2(120f, 150f), new Vector2(157.5f, 157.5f),
            new Vector2(157.5f, 157.5f), new Vector2(157.5f, 157.5f),
        };

        static float HighwayNsX(float z) => 24f * Mathf.Sin(z * 0.0053f);
        static float HighwayEwNorthZ(float x) =>
            174f + 18f * Mathf.Sin(x * 0.0053f);
        static float HighwayEwSouthZ(float x) =>
            -174f + 18f * Mathf.Sin(x * 0.0053f + 1f);

        /// <summary>
        /// Seed highway + konektor bawaan ke jaringan jalan agar
        /// kurir bisa menyeberang celah antar-zona bangun
        /// (60-85,5 unit tanpa tile) mengikuti jalan visual yang
        /// sudah ada. Sampel tiap 2 unit sepanjang kurva; sel
        /// antara dua sampel diisi agar rantai tile selalu
        /// tersambung 8-arah. Idempoten; tile pemain yang sudah
        /// ada tidak ditimpa. Dipanggil Init RoadPlacementSystem,
        /// sesudah ClearAllRoads, dan sesudah load save.
        /// </summary>
        public static void SeedPrebuiltHighways()
        {
            if (_seeded) return;
            _seeded = true;
            int before = Seeded.Count;
            // Highway utara-selatan (aspal).
            SeedCurve(RoadKind.Asphalt, 1200f, t =>
            {
                float z = -600f + t;
                return new Vector3(HighwayNsX(z), 0f, z);
            });
            // Highway timur-barat utara & selatan (aspal).
            SeedCurve(RoadKind.Asphalt, 1200f, t =>
            {
                float x = -600f + t;
                return new Vector3(x, 0f, HighwayEwNorthZ(x));
            });
            SeedCurve(RoadKind.Asphalt, 1200f, t =>
            {
                float x = -600f + t;
                return new Vector3(x, 0f, HighwayEwSouthZ(x));
            });
            // Spur aspal gerbang region -> highway terdekat
            // (peta kontinu): HANYA potongan di luar zona bangun
            // yang di-seed. Lahan produksi pemain tetap kosong
            // tanpa jalan cabang; pemain membangun jalan tanah/
            // aspal sendiri dari bangunannya ke gerbang/jalan
            // utama. Kurir tetap bisa melintas antar-region
            // lewat highway + spur, region terkunci digate
            // TerritoryManager.IsLockedAt.
            for (int r = 0; r < RegionCenters.Length; r++)
            {
                Vector2 c = RegionCenters[r];
                Vector3 from = new Vector3(c.x, 0f, c.y);
                Vector3 to = Mathf.Abs(c.y) < 10f
                    ? new Vector3(HighwayNsX(c.y), 0f, c.y)
                    : new Vector3(c.x, 0f, c.y > 0
                        ? HighwayEwNorthZ(c.x)
                        : HighwayEwSouthZ(c.x));
                var pts = new List<Vector3>();
                for (int i = 0; i <= 40; i++)
                {
                    float f = i / 40f;
                    Vector3 p = Vector3.Lerp(from, to, f);
                    p.x += Mathf.Sin(f * 8f * 1.1f + c.x) * 3f *
                           Mathf.Sin(f * Mathf.PI);
                    pts.Add(p);
                }
                for (int i = 1; i < pts.Count; i++)
                {
                    Vector3 mid = (pts[i - 1] + pts[i]) * 0.5f;
                    bool inside = false;
                    for (int z = 0; z < RegionCenters.Length; z++)
                        if (Mathf.Abs(mid.x - RegionCenters[z].x) <=
                                RegionHalves[z].x + 5f &&
                            Mathf.Abs(mid.z - RegionCenters[z].y) <=
                                RegionHalves[z].y + 5f)
                            inside = true;
                    if (!inside)
                        SeedSegment(pts[i - 1], pts[i],
                                    RoadKind.Asphalt);
                }
            }
            NavMesh.SetAreaCost(DirtArea, 0.45f);
            NavMesh.SetAreaCost(AsphaltArea, 0.25f);
            Debug.Log("ROAD_SEED highway+konektor seeded=" +
                      Seeded.Count + " baru=" +
                      (Seeded.Count - before) +
                      " totalTile=" + Tiles.Count);
        }

        /// <summary>Sampel kurva parametrik tiap 2 unit busur.</summary>
        static void SeedCurve(RoadKind kind, float length,
                              System.Func<float, Vector3> pointAt)
        {
            Vector3 prev = pointAt(0f);
            SeedCell(CellOf(prev), kind);
            for (float t = 2f; t <= length; t += 2f)
            {
                Vector3 p = pointAt(t);
                SeedSegment(prev, p, kind);
                prev = p;
            }
        }

        /// <summary>
        /// Sampel segmen lurus tiap 2 unit dan isi sel di antara
        /// dua sel sampel (lerp sel) agar tidak ada lompatan
        /// 2 sel yang memutus rantai tile.
        /// </summary>
        static void SeedSegment(Vector3 a, Vector3 b, RoadKind kind)
        {
            float dist = Vector3.Distance(a, b);
            int steps = Mathf.Max(1, Mathf.CeilToInt(dist / 2f));
            Vector2Int prev = CellOf(a);
            SeedCell(prev, kind);
            for (int i = 1; i <= steps; i++)
            {
                Vector2Int cell = CellOf(Vector3.Lerp(a, b, i / (float)steps));
                int fill = Mathf.Max(Mathf.Abs(cell.x - prev.x),
                                     Mathf.Abs(cell.y - prev.y));
                for (int j = 1; j <= fill; j++)
                    SeedCell(new Vector2Int(
                        Mathf.RoundToInt(Mathf.Lerp(prev.x, cell.x,
                                                    j / (float)fill)),
                        Mathf.RoundToInt(Mathf.Lerp(prev.y, cell.y,
                                                    j / (float)fill))),
                        kind);
                prev = cell;
            }
        }

        static void SeedCell(Vector2Int cell, RoadKind kind)
        {
            // Tile yang sudah ada (pemain / seeded aspal) menang:
            // konektor tanah tidak menimpa highway aspal.
            if (Tiles.ContainsKey(cell)) return;
            Tiles[cell] = kind;
            Seeded.Add(cell);
        }

        /// <summary>
        /// Lepas tanda seeded: tile menjadi milik pemain
        /// (ikut save, bisa aus, visual tile dibangun).
        /// </summary>
        public static void UnmarkSeeded(Vector2Int cell) =>
            Seeded.Remove(cell);

        /// <summary>
        /// Band kondisi tile berubah (utuh/retak/rusak/berat):
        /// RoadPlacementSystem membangun ulang visual tile itu.
        /// </summary>
        public static event System.Action<Vector2Int> ConditionBandChanged;

        public static int TileCount => Tiles.Count;
        public static IReadOnlyDictionary<Vector2Int, RoadKind> AllTiles => Tiles;

        /// <summary>Kondisi struktural tile (100 = utuh).</summary>
        public static float ConditionOf(Vector2Int cell) =>
            Conditions.TryGetValue(cell, out float v) ? v : 100f;

        /// <summary>Band visual: 0 utuh, 1 retak, 2 rusak, 3 berat.</summary>
        public static int ConditionBand(float condition) =>
            condition >= 70f ? 0 : condition >= 50f ? 1 :
            condition >= 25f ? 2 : 3;

        /// <summary>Atur kondisi tile (aus, kerusakan, repair, save).</summary>
        public static void SetCondition(Vector2Int cell, float condition)
        {
            // Jalan bawaan seeded selalu utuh 100%.
            if (!Tiles.ContainsKey(cell) || Seeded.Contains(cell)) return;
            int oldBand = ConditionBand(ConditionOf(cell));
            float clamped = Mathf.Clamp(condition, 0f, 100f);
            if (clamped >= 99.95f) Conditions.Remove(cell);
            else Conditions[cell] = clamped;
            if (ConditionBand(clamped) != oldBand)
                ConditionBandChanged?.Invoke(cell);
        }

        /// <summary>
        /// Aus lalu lintas: kurir yang melintasi tile mengauskannya
        /// sebanding jarak tempuh di tile itu.
        /// </summary>
        public static void WearAt(Vector3 pos, float amount)
        {
            Vector2Int cell = CellOf(pos);
            if (!Tiles.ContainsKey(cell) || Seeded.Contains(cell) ||
                amount <= 0f) return;
            SetCondition(cell, ConditionOf(cell) - amount);
        }

        /// <summary>
        /// Kerusakan baku tembak/raid: semua tile dalam radius
        /// ikut rusak. Mengembalikan jumlah tile terdampak.
        /// </summary>
        public static int DamageNear(Vector3 center, float radius,
                                     float amount)
        {
            int hit = 0;
            var cells = new List<Vector2Int>(Tiles.Keys);
            foreach (Vector2Int cell in cells)
            {
                if (Seeded.Contains(cell)) continue;
                var p = new Vector3(cell.x * 2f, 0f, cell.y * 2f);
                if (Vector3.Distance(center, p) > radius) continue;
                SetCondition(cell, ConditionOf(cell) - amount);
                hit++;
            }
            return hit;
        }

        /// <summary>
        /// Faktor kecepatan dari kondisi: 1,0 di atas 50%, turun
        /// linear ke 0,45 pada kondisi 0% (jalan hancur tetap
        /// sedikit lebih cepat dari off-road gurun).
        /// </summary>
        public static float ConditionSpeedFactor(float condition) =>
            condition >= 50f ? 1f : 0.45f + 0.55f * (condition / 50f);

        public static Vector2Int CellOf(Vector3 pos) => new Vector2Int(
            Mathf.RoundToInt(pos.x / 2f), Mathf.RoundToInt(pos.z / 2f));

        public static RoadKind KindAt(Vector3 pos) =>
            Tiles.TryGetValue(CellOf(pos), out RoadKind k) ? k : RoadKind.None;

        public static bool Has(Vector2Int cell) => Tiles.ContainsKey(cell);
        public static RoadKind KindOf(Vector2Int cell) =>
            Tiles.TryGetValue(cell, out RoadKind k) ? k : RoadKind.None;

        public static void Set(Vector2Int cell, RoadKind kind)
        {
            Tiles[cell] = kind;
            // NavMesh area cost: jalan jauh lebih murah dari gurun (1).
            NavMesh.SetAreaCost(DirtArea, 0.45f);
            NavMesh.SetAreaCost(AsphaltArea, 0.25f);
        }

        public static void Clear()
        {
            Tiles.Clear();
            Conditions.Clear();
            Seeded.Clear();
            _seeded = false;
        }

        /// <summary>
        /// Pengali kecepatan kurir: aspal 2x off-road, dikurangi
        /// faktor kondisi Tahap 26 bila tile rusak di bawah 50%.
        /// </summary>
        public static float SpeedMultiplierAt(Vector3 pos)
        {
            float factor = ConditionSpeedFactor(ConditionOf(CellOf(pos)));
            switch (KindAt(pos))
            {
                case RoadKind.Asphalt: return 2.0f * factor;
                case RoadKind.Dirt: return 1.4f * factor;
                case RoadKind.None:
                default: return 0.65f;
            }
        }

        /// <summary>
        /// Biaya lintasan A*: jalan diprioritaskan; jalan rusak
        /// makin dihindari perencana jalur kurir.
        /// </summary>
        public static float CostMultiplierAt(Vector3 pos)
        {
            float factor = ConditionSpeedFactor(ConditionOf(CellOf(pos)));
            switch (KindAt(pos))
            {
                case RoadKind.Asphalt: return 0.18f / factor;
                case RoadKind.Dirt: return 0.45f / factor;
                case RoadKind.None:
                default: return 4.5f;
            }
        }
    }

    /// <summary>
    /// Drag-build jalan tanah ($40/tile) / aspal ($100/tile) snap 2x2
    /// dari tombol Build Road di toolbar bawah. Potongan jalan otomatis
    /// berganti lurus / sudut / T / 4-arah mengikuti tetangga, tanpa
    /// z-fighting (tile di atas pad, marka di atas tile).
    /// </summary>
    public class RoadPlacementSystem : MonoBehaviour
    {
        [Header("Referensi")]
        public MobileIsometricCamera isoCamera;
        public UnityEngine.Camera viewCamera;
        public BuildingPlacementSystem placement;
        public Button dirtRoadButton;
        public Button asphaltRoadButton;

        [Header("Biaya")]
        public int dirtCost = 40;
        public int asphaltCost = 100;
        public float gridSize = 2f;

        public bool RoadModeActive { get; private set; }
        /// <summary>Tile jalan menunggu PASANG/BATAL.</summary>
        public int PendingCount => _pending.Count;
        public RoadNetwork.RoadKind ActiveKind { get; private set; }
        public int TilesBuilt { get; private set; }

        Transform _root;
        readonly Dictionary<Vector2Int, GameObject> _tileObjects =
            new Dictionary<Vector2Int, GameObject>();
        Material _dirtMat, _asphaltMat, _markingMat, _edgeMat, _trackMat;
        Material _crackMat, _coneMat; // Tahap 26: retak + kerucut rusak
        Material _detailMat; // Patch15 1C: marka/tepi vertex-color
        bool _dragging;
        Vector2Int _lastCell;
        bool _hasLastCell;

        void Awake() => Init();

        bool _initialized;
        public void Init()
        {
            if (_initialized) return;
            _initialized = true;
            if (viewCamera == null) viewCamera = UnityEngine.Camera.main;
            if (isoCamera == null && viewCamera != null)
                isoCamera = viewCamera.GetComponent<MobileIsometricCamera>();
            if (placement == null)
                placement = FindFirstObjectByType<BuildingPlacementSystem>();
            // Prompt12: jalan tanah/kerikil krem CC0 menyatu
            // terrain + aspal abu kusam berdebu (fallback warna).
            _dirtMat = Resources.Load<Material>(
                "Prompt12/Mat_P12_DirtRoad") ??
                MakeMat(new Color(0.72f, 0.62f, 0.45f), 0.08f);
            _asphaltMat = Resources.Load<Material>(
                "Prompt12/Mat_P12_Asphalt") ??
                MakeMat(new Color(0.34f, 0.34f, 0.35f), 0.12f);
            _markingMat = MakeMat(new Color(0.95f, 0.78f, 0.20f), 0.4f);
            _edgeMat = MakeMat(new Color(0.85f, 0.83f, 0.78f), 0.3f);
            NavMesh.SetAreaCost(RoadNetwork.DirtArea, 0.45f);
            NavMesh.SetAreaCost(RoadNetwork.AsphaltArea, 0.25f);
            // Highway/konektor bawaan masuk jaringan rute kurir
            // (tanpa visual tile; ribbon scene sudah menggambarnya).
            RoadNetwork.SeedPrebuiltHighways();
            // Tahap 26: visual tile mengikuti band kondisinya.
            RoadNetwork.ConditionBandChanged += OnRoadConditionBandChanged;
        }

        void OnDestroy() =>
            RoadNetwork.ConditionBandChanged -= OnRoadConditionBandChanged;

        void OnRoadConditionBandChanged(Vector2Int cell)
        {
            if (RoadNetwork.IsSeeded(cell)) return;
            if (_tileObjects.ContainsKey(cell)) RebuildTile(cell);
        }

        static Material MakeMat(Color c, float smoothness)
        {
            var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Cull", 0f); // quad tile dua sisi
            return m;
        }

        // ---------------------------------------------------------- mode jalan
        public void ToggleDirtRoad() =>
            SetRoadMode(RoadNetwork.RoadKind.Dirt,
                        !(RoadModeActive && ActiveKind == RoadNetwork.RoadKind.Dirt));
        public void ToggleAsphaltRoad() =>
            SetRoadMode(RoadNetwork.RoadKind.Asphalt,
                        !(RoadModeActive && ActiveKind == RoadNetwork.RoadKind.Asphalt));

        public void SetRoadMode(RoadNetwork.RoadKind kind, bool active)
        {
            Init();
            ActiveKind = kind;
            RoadModeActive = active;
            _dragging = false;
            _hasLastCell = false;
            ClearPending();
            // Selama mode jalan, 1 jari = gambar jalan; kamera
            // tidak ikut bergeser (pinch 2 jari tetap bisa).
            if (isoCamera != null) isoCamera.SuppressPan = active;
            if (placement != null) placement.SetGridVisible(active);
            RefreshButtonColors();
        }

        void RefreshButtonColors()
        {
            SetButtonTint(dirtRoadButton,
                RoadModeActive && ActiveKind == RoadNetwork.RoadKind.Dirt);
            SetButtonTint(asphaltRoadButton,
                RoadModeActive && ActiveKind == RoadNetwork.RoadKind.Asphalt);
        }

        static void SetButtonTint(Button b, bool active)
        {
            if (b == null) return;
            var img = b.GetComponent<Image>();
            if (img != null)
                img.color = active ? new Color(0.95f, 0.75f, 0.15f)
                                   : new Color(0.30f, 0.30f, 0.34f);
        }

        void Update()
        {
            if (!RoadModeActive) return;
            bool down, held, up;
            Vector2 pos;
            int fingerId = -1;
            if (Input.touchCount == 1)
            {
                Touch t = Input.GetTouch(0);
                fingerId = t.fingerId;
                pos = t.position;
                down = t.phase == TouchPhase.Began;
                held = t.phase == TouchPhase.Moved ||
                       t.phase == TouchPhase.Stationary;
                up = t.phase == TouchPhase.Ended ||
                     t.phase == TouchPhase.Canceled;
            }
            else if (Input.touchCount == 0)
            {
                pos = Input.mousePosition;
                down = Input.GetMouseButtonDown(0);
                held = Input.GetMouseButton(0);
                up = Input.GetMouseButtonUp(0);
            }
            else
            {
                // 2+ jari = pinch kamera; akhiri goresan, jangan
                // jatuh ke input mouse.
                _dragging = false;
                _hasLastCell = false;
                return;
            }
            if (down && !IsOverUI(fingerId) && TryGround(pos, out Vector3 g))
            {
                _dragging = true;
                Queue(g);
            }
            // Jari meluncur ke atas UI/drawer: berhenti antre
            // tile di bawah UI; garis menyambung lagi sesudahnya
            // lewat Bresenham Queue.
            else if (_dragging && held && !IsOverUI(fingerId) &&
                     TryGround(pos, out Vector3 g2))
                Queue(g2);
            if (up)
            {
                _dragging = false;
                _hasLastCell = false;
                // SuppressPan tetap selama mode jalan aktif;
                // dilepas SetRoadMode(false).
            }
        }

        // ---------------------------------------------------------- preview jalan
        readonly Dictionary<Vector2Int, GameObject> _pending =
            new Dictionary<Vector2Int, GameObject>();
        Button _pasang, _batal;

        void Queue(Vector3 point)
        {
            Vector2Int cell = RoadNetwork.CellOf(point);
            Vector2Int from = _hasLastCell ? _lastCell : cell;
            int steps = Mathf.Max(Mathf.Abs(cell.x - from.x), Mathf.Abs(cell.y - from.y));
            Vector2Int prev = from;
            for (int i = 0; i <= steps; i++)
            {
                float t = steps == 0 ? 0f : i / (float)steps;
                var c = new Vector2Int(
                    Mathf.RoundToInt(Mathf.Lerp(from.x, cell.x, t)),
                    Mathf.RoundToInt(Mathf.Lerp(from.y, cell.y, t)));
                // Langkah diagonal diberi sel sudut agar jalan tidak putus.
                if (c.x != prev.x && c.y != prev.y) AddPending(new Vector2Int(c.x, prev.y));
                AddPending(c);
                prev = c;
            }
            _lastCell = cell;
            _hasLastCell = true;
            RefreshConfirm();
        }

        void AddPending(Vector2Int c)
        {
            if (_pending.ContainsKey(c) || RoadNetwork.KindOf(c) == ActiveKind) return;
            var p = new Vector3(c.x * gridSize, 0.34f, c.y * gridSize);
            if (!InsideBuildable(p) || OverlapsBuilding(p)) return;
            var ghost = new GameObject("PreviewJalan");
            ghost.transform.position = p;
            AddQuad(ghost.transform, "Ghost", Vector3.zero,
                    new Vector3(gridSize * 0.7f, gridSize * 0.7f, 1f), _markingMat);
            _pending[c] = ghost;
        }

        public void ConfirmPending()
        {
            var economy = EconomyAndHeatManager.Instance;
            int price = ActiveKind == RoadNetwork.RoadKind.Asphalt ? asphaltCost : dirtCost;
            // Uang harus cukup untuk semua tile, agar jalan tidak terpotong.
            if (economy != null && !economy.TrySpendCleanCash(price * _pending.Count))
            {
                if (_pasang != null) SetLabel(_pasang, "UANG KURANG");
                return;
            }
            foreach (var c in _pending.Keys) PlaceTile(c, ActiveKind, false);
            ClearPending();
        }

        public void ClearPending()
        {
            foreach (var g in _pending.Values)
                if (g != null)
                {
                    if (Application.isPlaying) Destroy(g);
                    else DestroyImmediate(g);
                }
            _pending.Clear();
            _hasLastCell = false;
            RefreshConfirm();
        }

        void RefreshConfirm()
        {
            if (dirtRoadButton == null) return;
            if (_pasang == null)
            {
                _pasang = CloneButton("PASANG", -120f, GameTycoon.UI.UiTheme.Emerald, ConfirmPending);
                _batal = CloneButton("BATAL", 120f, GameTycoon.UI.UiTheme.Crimson, ClearPending);
            }
            bool show = _pending.Count > 0;
            _pasang.gameObject.SetActive(show);
            _batal.gameObject.SetActive(show);
            int price = ActiveKind == RoadNetwork.RoadKind.Asphalt ? asphaltCost : dirtCost;
            if (show) SetLabel(_pasang, "PASANG ($" + price * _pending.Count + ")");
        }

        Button CloneButton(string label, float x, Color color, UnityEngine.Events.UnityAction action)
        {
            // Melayang di atas dock bawah (bukan kartu di dalam
            // drawer): parent canvas root, pill emerald/crimson.
            var canvas = dirtRoadButton.GetComponentInParent<Canvas>();
            Transform parent = canvas != null
                ? canvas.transform : dirtRoadButton.transform.parent;
            Button b = Instantiate(dirtRoadButton, parent);
            b.name = "TombolJalan" + label;
            b.onClick = new Button.ButtonClickedEvent();
            b.onClick.AddListener(action);
            var layout = b.GetComponent<LayoutElement>();
            if (layout != null) layout.ignoreLayout = true;
            var rt = b.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(x, 96f);
            rt.sizeDelta = new Vector2(210f, 60f);
            rt.localScale = Vector3.one;
            GameTycoon.UI.UiTheme.StyleButton(b,
                new Color(color.r, color.g, color.b, 0.94f),
                GameTycoon.UI.UiTheme.GoldSoft, pill: true);
            SetLabel(b, label);
            b.transform.SetAsLastSibling();
            return b;
        }

        static void SetLabel(Button b, string s)
        {
            var t = b.GetComponentInChildren<Text>();
            if (t != null) t.text = s;
        }

        bool TryGround(Vector2 screen, out Vector3 point)
        {
            point = Vector3.zero;
            if (viewCamera == null) return false;
            Ray ray = viewCamera.ScreenPointToRay(screen);
            var plane = new Plane(Vector3.up, Vector3.zero);
            if (!plane.Raycast(ray, out float d)) return false;
            point = ray.GetPoint(d);
            return true;
        }

        static bool IsOverUI(int fingerId)
        {
            if (EventSystem.current == null) return false;
            return fingerId >= 0
                ? EventSystem.current.IsPointerOverGameObject(fingerId)
                : EventSystem.current.IsPointerOverGameObject();
        }

        /// <summary>Mulai goresan drag baru (tanpa menyambung garis lama).</summary>
        public void BeginStroke() => _hasLastCell = false;

        /// <summary>Seret: isi tile sepanjang garis dari sel terakhir.</summary>
        public void DragTo(Vector3 groundPoint)
        {
            Vector2Int cell = RoadNetwork.CellOf(groundPoint);
            if (!_hasLastCell)
            {
                PlaceTile(cell, ActiveKind);
                _lastCell = cell;
                _hasLastCell = true;
                return;
            }
            // Bresenham agar drag cepat tidak meninggalkan lubang.
            int steps = Mathf.Max(Mathf.Abs(cell.x - _lastCell.x),
                                  Mathf.Abs(cell.y - _lastCell.y));
            for (int i = 1; i <= steps; i++)
            {
                var c = new Vector2Int(
                    Mathf.RoundToInt(Mathf.Lerp(_lastCell.x, cell.x, i / (float)steps)),
                    Mathf.RoundToInt(Mathf.Lerp(_lastCell.y, cell.y, i / (float)steps)));
                PlaceTile(c, ActiveKind);
            }
            _lastCell = cell;
        }

        /// <summary>Bangun satu tile (API drag & perekam preview).</summary>
        public bool PlaceTileAt(Vector3 groundPoint, RoadNetwork.RoadKind kind) =>
            PlaceTile(RoadNetwork.CellOf(groundPoint), kind);

        /// <summary>Tahap 14: hapus semua tile jalan (sebelum load save).</summary>
        public void ClearAllRoads()
        {
            Init();
            foreach (var pair in _tileObjects)
                if (pair.Value != null)
                {
                    if (Application.isPlaying) Destroy(pair.Value);
                    else DestroyImmediate(pair.Value);
                }
            _tileObjects.Clear();
            RoadNetwork.Clear();
            TilesBuilt = 0;
            // Jalan bawaan selalu ada lagi sesudah clear/load.
            RoadNetwork.SeedPrebuiltHighways();
        }

        public bool PlaceTile(Vector2Int cell, RoadNetwork.RoadKind kind,
                              bool charge = true, bool force = false)
        {
            Init();
            if (kind == RoadNetwork.RoadKind.None) return false;
            // Tile seeded sejenis sudah berupa jalan: pemain tidak
            // ditagih dan visual ribbon tidak diduplikasi. Saat
            // load (force) tile itu dipulihkan jadi milik pemain.
            if (RoadNetwork.KindOf(cell) == kind &&
                !(force && RoadNetwork.IsSeeded(cell))) return false;
            Vector3 center = new Vector3(cell.x * gridSize, 0f, cell.y * gridSize);
            // force = pulihkan dari save: tile dulu sah, jangan ditolak ulang.
            if (!force && !InsideBuildable(center)) return false;
            if (!force && OverlapsBuilding(center)) return false;

            int cost = kind == RoadNetwork.RoadKind.Asphalt ? asphaltCost : dirtCost;
            var economy = EconomyAndHeatManager.Instance;
            if (charge && economy != null && !economy.TrySpendCleanCash(cost))
            {
                Debug.Log("JALAN_GAGAL biaya=" + cost + " CleanCash kurang");
                return false;
            }
            RoadNetwork.Set(cell, kind);
            // Menimpa jalan bawaan = tile jadi milik pemain
            // (ikut save, bisa aus, visual tile dibangun).
            RoadNetwork.UnmarkSeeded(cell);
            // Tile baru (atau ganti jenis jalan) mulai utuh 100%;
            // load save menimpa kondisi sesudah ini.
            RoadNetwork.SetCondition(cell, 100f);
            TilesBuilt++;
            RebuildTile(cell);
            foreach (Vector2Int n in Neighbors(cell))
                // Tetangga seeded tidak dibangunkan visual tile.
                if (RoadNetwork.Has(n) && !RoadNetwork.IsSeeded(n))
                    RebuildTile(n);
            return true;
        }

        // -------------------------------- Tahap 26: perbaikan jalan
        /// <summary>Radius perbaikan jalan dari popup bangunan.</summary>
        public const float RoadRepairRadius = 26f;

        /// <summary>
        /// Kutipan perbaikan tile rusak dalam radius: jumlah tile
        /// dan total biaya CleanCash (aspal lebih mahal dari tanah,
        /// sebanding persen kerusakan).
        /// </summary>
        public void RoadRepairQuoteNear(Vector3 center, float radius,
                                        out int tiles, out int cost)
        {
            tiles = 0;
            cost = 0;
            foreach (var pair in RoadNetwork.AllTiles)
            {
                if (RoadNetwork.IsSeeded(pair.Key)) continue;
                float condition = RoadNetwork.ConditionOf(pair.Key);
                if (condition >= 99.5f) continue;
                var p = new Vector3(pair.Key.x * gridSize, 0f,
                                    pair.Key.y * gridSize);
                if (Vector3.Distance(center, p) > radius) continue;
                tiles++;
                float perPercent = pair.Value ==
                    RoadNetwork.RoadKind.Asphalt ? 1.2f : 0.6f;
                cost += Mathf.Max(5, Mathf.RoundToInt(
                    (100f - condition) * perPercent));
            }
        }

        /// <summary>
        /// Perbaiki semua tile rusak dalam radius ke 100% memakai
        /// CleanCash (tombol PERBAIKI JALAN popup inspector).
        /// False bila tidak ada tile rusak / saldo kurang.
        /// </summary>
        public bool RepairRoadsNear(Vector3 center, float radius,
                                    out int tiles, out int cost)
        {
            RoadRepairQuoteNear(center, radius, out tiles, out cost);
            if (tiles == 0) return false;
            var economy = EconomyAndHeatManager.Instance;
            if (economy == null || !economy.TrySpendCleanCash(cost))
                return false;
            var cells = new List<Vector2Int>(RoadNetwork.AllTiles.Keys);
            foreach (Vector2Int cell in cells)
            {
                if (RoadNetwork.IsSeeded(cell)) continue;
                if (RoadNetwork.ConditionOf(cell) >= 99.5f) continue;
                var p = new Vector3(cell.x * gridSize, 0f,
                                    cell.y * gridSize);
                if (Vector3.Distance(center, p) > radius) continue;
                RoadNetwork.SetCondition(cell, 100f);
                // Band bisa sama (mis. 65% -> 100% tetap band retak
                // ke utuh berubah; 95% -> 100% tidak): paksa rebuild
                // agar retak kecil ikut hilang.
                if (_tileObjects.ContainsKey(cell)) RebuildTile(cell);
            }
            if (MaintenanceSystem.Instance != null)
                MaintenanceSystem.Instance.RegisterRoadRepair(tiles, cost);
            Debug.Log("ROAD_REPAIR_OK tiles=" + tiles + " cost=" + cost);
            return true;
        }

        bool InsideBuildable(Vector3 p)
        {
            if (placement == null || placement.buildableZones == null ||
                placement.buildableZones.Length == 0)
                return Mathf.Abs(p.x) <= 390f && Mathf.Abs(p.z) <= 390f;
            foreach (Vector4 zn in placement.buildableZones)
                if (Mathf.Abs(p.x - zn.x) <= zn.z - 1f &&
                    Mathf.Abs(p.z - zn.y) <= zn.w - 1f)
                    // Tahap 10: dilarang bangun jalan di region terkunci.
                    return TerritoryManager.Instance == null ||
                           TerritoryManager.Instance.IsUnlockedAt(p);
            return false;
        }

        bool OverlapsBuilding(Vector3 p)
        {
            var economy = EconomyAndHeatManager.Instance;
            if (economy == null) return false;
            foreach (BuildingBase b in economy.Buildings)
            {
                if (b == null || !b.IsPlaced) continue;
                Vector3 c = b.transform.position;
                if (Mathf.Abs(p.x - c.x) < b.footprint.x * 0.5f + 0.9f &&
                    Mathf.Abs(p.z - c.z) < b.footprint.y * 0.5f + 0.9f)
                    return true;
            }
            return false;
        }

        static IEnumerable<Vector2Int> Neighbors(Vector2Int c)
        {
            yield return c + Vector2Int.up;
            yield return c + Vector2Int.down;
            yield return c + Vector2Int.left;
            yield return c + Vector2Int.right;
        }

        // ---------------------------------------------------------- visual tile
        /// <summary>
        /// Bangun ulang visual tile mengikuti tetangga: lurus, sudut, T,
        /// atau 4-arah. Marka tengah hanya ke arah yang tersambung.
        /// </summary>
        void RebuildTile(Vector2Int cell)
        {
            if (_root == null)
            {
                var existing = GameObject.Find("JalanPemain");
                _root = existing != null ? existing.transform
                                         : new GameObject("JalanPemain").transform;
            }
            if (_tileObjects.TryGetValue(cell, out GameObject old) && old != null)
            {
                var oldMf = old.GetComponent<MeshFilter>();
                if (oldMf != null && oldMf.sharedMesh != null)
                {
                    if (Application.isPlaying) Destroy(oldMf.sharedMesh);
                    else DestroyImmediate(oldMf.sharedMesh);
                }
                if (Application.isPlaying) Destroy(old);
                else DestroyImmediate(old);
            }
            RoadNetwork.RoadKind kind = RoadNetwork.KindOf(cell);
            bool asphalt = kind == RoadNetwork.RoadKind.Asphalt;
            float y = asphalt ? 0.30f : 0.26f; // di atas pad, tanpa z-fight
            var tile = new GameObject("Jalan_" + cell.x + "_" + cell.y);
            tile.transform.SetParent(_root, false);
            tile.transform.position = new Vector3(cell.x * gridSize, y,
                                                  cell.y * gridSize);
            _tileObjects[cell] = tile;

            // Patch15 1C: Permukaan + Marka + Tepi/Jejak digabung
            // jadi 1 mesh per tile, maks 2 submesh (0 permukaan
            // bertekstur, 1 detail vertex-color) = 1-2 draw call
            // per tile. Ghost/retak/lubang/kerucut tetap terpisah
            // (hanya preview / tile rusak).
            var surfV = new List<Vector3>();
            var surfUv = new List<Vector2>();
            var detV = new List<Vector3>();
            var detUv = new List<Vector2>();
            var detC = new List<Color>();
            void QuadXZ(List<Vector3> vs, List<Vector2> uvs,
                        Vector3 c, float sx, float sz)
            {
                float hx = sx * 0.5f, hz = sz * 0.5f;
                var a = new Vector3(c.x - hx, c.y, c.z - hz);
                var b = new Vector3(c.x - hx, c.y, c.z + hz);
                var d = new Vector3(c.x + hx, c.y, c.z + hz);
                var e = new Vector3(c.x + hx, c.y, c.z - hz);
                vs.Add(a); vs.Add(b); vs.Add(d);
                vs.Add(a); vs.Add(d); vs.Add(e);
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(0f, 1f));
                uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(0f, 0f));
                uvs.Add(new Vector2(1f, 1f));
                uvs.Add(new Vector2(1f, 0f));
            }
            void Detail(Vector3 c, float sx, float sz, Color col)
            {
                QuadXZ(detV, detUv, c, sx, sz);
                for (int i = 0; i < 6; i++) detC.Add(col);
            }
            QuadXZ(surfV, surfUv, Vector3.zero, gridSize, gridSize);

            bool n = RoadNetwork.Has(cell + Vector2Int.up);
            bool s = RoadNetwork.Has(cell + Vector2Int.down);
            bool w = RoadNetwork.Has(cell + Vector2Int.left);
            bool e = RoadNetwork.Has(cell + Vector2Int.right);
            int links = (n ? 1 : 0) + (s ? 1 : 0) + (w ? 1 : 0) + (e ? 1 : 0);
            tile.name += links >= 4 ? "_4Arah" : links == 3 ? "_T" :
                         links == 2 && ((n && s) || (e && w)) ? "_Lurus" :
                         links == 2 ? "_Sudut" : "_Ujung";

            var markaCol = new Color(0.95f, 0.78f, 0.20f);
            var tepiCol = new Color(0.85f, 0.83f, 0.78f);
            if (asphalt)
            {
                // Quad pusat + lengan marka overlap agar sudut
                // belokan tersambung tanpa garis hitam/z-fighting.
                Detail(new Vector3(0f, 0.035f, 0f), 0.16f, 0.16f,
                       markaCol);
                if (n) Detail(new Vector3(0f, 0.036f, 0.5f),
                              0.16f, 1.16f, markaCol);
                if (s) Detail(new Vector3(0f, 0.036f, -0.5f),
                              0.16f, 1.16f, markaCol);
                if (e) Detail(new Vector3(0.5f, 0.036f, 0f),
                              1.16f, 0.16f, markaCol);
                if (w) Detail(new Vector3(-0.5f, 0.036f, 0f),
                              1.16f, 0.16f, markaCol);
                if (!n) Detail(new Vector3(0f, 0.03f, 0.92f),
                               gridSize, 0.12f, tepiCol);
                if (!s) Detail(new Vector3(0f, 0.03f, -0.92f),
                               gridSize, 0.12f, tepiCol);
                if (!e) Detail(new Vector3(0.92f, 0.03f, 0f),
                               0.12f, gridSize, tepiCol);
                if (!w) Detail(new Vector3(-0.92f, 0.03f, 0f),
                               0.12f, gridSize, tepiCol);
            }
            else
            {
                // Jejak roda dari pusat ke arah tersambung saja.
                var trackCol = new Color(0.78f, 0.68f, 0.52f);
                float h = gridSize * 0.5f;
                foreach (float o in new[] { -0.4f, 0.4f })
                {
                    if (n) Detail(new Vector3(o, 0.03f, h * 0.5f),
                                  0.08f, h, trackCol);
                    if (s) Detail(new Vector3(o, 0.03f, -h * 0.5f),
                                  0.08f, h, trackCol);
                    if (e) Detail(new Vector3(h * 0.5f, 0.032f, o),
                                  h, 0.08f, trackCol);
                    if (w) Detail(new Vector3(-h * 0.5f, 0.032f, o),
                                  h, 0.08f, trackCol);
                }
            }

            var verts = new List<Vector3>(surfV);
            verts.AddRange(detV);
            var allUv = new List<Vector2>(surfUv);
            allUv.AddRange(detUv);
            var colors = new List<Color>();
            for (int i = 0; i < surfV.Count; i++)
                colors.Add(Color.white);
            colors.AddRange(detC);
            var tileMesh = new Mesh
                { name = "TileGabungan_" + cell.x + "_" + cell.y };
            tileMesh.SetVertices(verts);
            tileMesh.SetUVs(0, allUv);
            tileMesh.SetColors(colors);
            tileMesh.subMeshCount = detV.Count > 0 ? 2 : 1;
            var tris0 = new int[surfV.Count];
            for (int i = 0; i < tris0.Length; i++) tris0[i] = i;
            tileMesh.SetTriangles(tris0, 0);
            if (detV.Count > 0)
            {
                var tris1 = new int[detV.Count];
                for (int i = 0; i < tris1.Length; i++)
                    tris1[i] = surfV.Count + i;
                tileMesh.SetTriangles(tris1, 1);
            }
            tileMesh.RecalculateNormals();
            tileMesh.RecalculateBounds();
            tile.AddComponent<MeshFilter>().sharedMesh = tileMesh;
            var tileRend = tile.AddComponent<MeshRenderer>();
            tileRend.sharedMaterials = detV.Count > 0
                ? new[] { asphalt ? _asphaltMat : _dirtMat,
                          DetailMat() }
                : new[] { asphalt ? _asphaltMat : _dirtMat };
            tileRend.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            tileRend.receiveShadows = true;

            // Tahap 26: retak/lubang mengikuti kondisi tile.
            float condition = RoadNetwork.ConditionOf(cell);
            int band = RoadNetwork.ConditionBand(condition);
            if (band > 0)
            {
                if (_crackMat == null)
                    _crackMat = MakeMat(new Color(0.05f, 0.04f, 0.04f),
                                        0.05f);
                var rng = new System.Random(cell.x * 73856093 ^
                                            cell.y * 19349663);
                int cracks = band == 1 ? 2 : band == 2 ? 4 : 6;
                for (int i = 0; i < cracks; i++)
                {
                    float ox = ((float)rng.NextDouble() * 2f - 1f) * 0.55f;
                    float oz = ((float)rng.NextDouble() * 2f - 1f) * 0.55f;
                    var crack = AddQuad(tile.transform, "RetakJalan",
                        new Vector3(ox, 0.045f, oz),
                        new Vector3(0.9f + (float)rng.NextDouble() * 0.9f,
                                    0.13f, 1f),
                        _crackMat);
                    crack.transform.localRotation = Quaternion.Euler(
                        90f, 0f, (float)rng.NextDouble() * 180f);
                }
                if (band >= 2)
                {
                    // Lubang jalan gelap besar di tengah tile.
                    float hole = band == 3 ? 1.15f : 0.8f;
                    AddQuad(tile.transform, "LubangJalan",
                        new Vector3(0.15f, 0.048f, -0.1f),
                        new Vector3(hole, hole * 0.8f, 1f), _crackMat);
                }
                if (band == 3)
                {
                    // Kerucut peringatan oranye di tile rusak berat.
                    if (_coneMat == null)
                        _coneMat = MakeMat(new Color(0.95f, 0.45f, 0.08f),
                                           0.3f);
                    var cone = new GameObject("KerucutRusak");
                    cone.transform.SetParent(tile.transform, false);
                    cone.transform.localPosition =
                        new Vector3(-0.65f, 0.35f, 0.65f);
                    cone.transform.localScale =
                        new Vector3(0.42f, 0.35f, 0.42f);
                    cone.AddComponent<MeshFilter>().sharedMesh =
                        CachedCylinder();
                    cone.AddComponent<MeshRenderer>()
                        .sharedMaterial = _coneMat;
                }
            }

            // Area NavMesh jalan untuk bake berikutnya (cost rendah).
            var volume = tile.AddComponent<NavMeshModifierVolume>();
            volume.area = asphalt ? RoadNetwork.AsphaltArea : RoadNetwork.DirtArea;
            volume.size = new Vector3(gridSize, 2f, gridSize);
            volume.center = new Vector3(0f, 0.8f, 0f);
        }

        /// Material detail tile: vertex color marka/tepi/jejak.
        Material DetailMat()
        {
            if (_detailMat != null) return _detailMat;
            var shader = Shader.Find(
                    "Universal Render Pipeline/Particles/Unlit") ??
                Shader.Find("Universal Render Pipeline/Unlit") ??
                Shader.Find("Universal Render Pipeline/Lit");
            _detailMat = new Material(shader)
                { name = "Mat_DetailTileVertexColor" };
            _detailMat.SetColor("_BaseColor", Color.white);
            _detailMat.SetFloat("_Cull", 0f);
            return _detailMat;
        }

        static Mesh _cachedQuad;

        /// Quad bersama dibuat sekali (4 vertex, 2 tri, UV 0..1);
        /// tanpa CreatePrimitive/collider per pemanggilan.
        static Mesh CachedQuad()
        {
            if (_cachedQuad != null) return _cachedQuad;
            _cachedQuad = new Mesh { name = "QuadBersamaJalan" };
            _cachedQuad.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
            };
            _cachedQuad.uv = new[]
            {
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(1f, 1f), new Vector2(0f, 1f),
            };
            _cachedQuad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            _cachedQuad.RecalculateNormals();
            _cachedQuad.RecalculateBounds();
            return _cachedQuad;
        }

        static Mesh _cachedCylinder;

        static Mesh CachedCylinder()
        {
            if (_cachedCylinder != null) return _cachedCylinder;
            var tmp = GameObject.CreatePrimitive(
                PrimitiveType.Cylinder);
            _cachedCylinder =
                tmp.GetComponent<MeshFilter>().sharedMesh;
            if (Application.isPlaying) Object.Destroy(tmp);
            else Object.DestroyImmediate(tmp);
            return _cachedCylinder;
        }

        static GameObject AddQuad(Transform parent, string name,
                                  Vector3 localPos,
                                  Vector3 scale, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            go.transform.localScale = scale;
            go.AddComponent<MeshFilter>().sharedMesh = CachedQuad();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = true;
            return go;
        }
    }
}
