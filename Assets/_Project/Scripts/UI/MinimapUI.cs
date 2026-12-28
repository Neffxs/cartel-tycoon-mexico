using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.Core;
using GameTycoon.Logistics;

namespace GameTycoon.UI
{
    /// <summary>
    /// Tahap 15: minimap interaktif ringkas di HUD kanan atas (di bawah
    /// kolom tombol RISET/LETNAN/SUAP/SIMPAN agar tidak menabrak HUD
    /// Tahap 11-14). Peta 1200x1200 dengan 10 wilayah
    /// bernama + highway penghubung (lebih besar dari blueprint
    /// 500x500/8 wilayah), jadi minimap memetakan dunia -600..600.
    /// Isi: rect 10 wilayah (hijau=terbuka, merah=terkunci, kuning=
    /// wilayah kamera saat ini), garis 3 highway utama, laut barat,
    /// titik bangunan (warna per jenis), titik truk kurir, dan kotak
    /// viewport kamera yang berputar mengikuti yaw. Ketuk di mana pun
    /// pada minimap: kamera meluncur halus (animasi smoothstep) ke
    /// titik itu; seret untuk menggeser kamera langsung. Header punya
    /// tombol ciutkan untuk layar HP. UI dibangun dari kode (pola
    /// Tahap 11-14), Tick manual untuk perekam preview.
    /// </summary>
    public class MinimapUI : MonoBehaviour
    {
        public const float WorldHalf = 600f; // peta 1200x1200 (Fase A)
        const float MapSize = 208f;
        const float PanelWidth = 232f;
        const float PanelHeight = 272f;
        const float HeaderHeight = 30f;

        public GameObject PanelRoot { get; private set; }
        public int RegionRectCount { get; private set; }
        public int BuildingDotCount { get; private set; }
        public int TruckDotCount { get; private set; }
        // Tahap 37: lapisan intelijen di minimap.
        public int IntelDotCount { get; private set; }
        public int IntelPathSegmentCount { get; private set; }
        public int IntelThreatCount { get; private set; }
        public int TapCount { get; private set; }
        public int DragCount { get; private set; }
        public Vector3 LastTapWorld { get; private set; }
        public string CurrentRegionName { get; private set; } = "-";
        public bool IsPanning => _panning;
        public bool IsCollapsed { get; private set; }

        RectTransform _panelRect;
        RectTransform _mapRect;
        GameObject _bodyRoot;
        Text _footerText;
        Text _toggleLabel;
        Image _highlight;
        RectTransform _viewportRect;
        readonly List<Image> _regionRects = new List<Image>();
        readonly List<Image> _buildingDots = new List<Image>();
        readonly List<Image> _truckDots = new List<Image>();
        // Tahap 37: titik informan aktif, jalur konvoi ancaman
        // terungkap, titik konvoi, cincin target & teks hitung mundur.
        readonly List<Image> _intelDots = new List<Image>();
        readonly List<Image> _intelSegments = new List<Image>();
        readonly List<Image> _intelConvoyDots = new List<Image>();
        readonly List<RectTransform> _intelTargetRings =
            new List<RectTransform>();
        Text _intelAlertText;
        float _intelPulse;
        // Buffer pakai ulang (RefreshIntel jalan tiap frame):
        // tanpa List/StringBuilder/GetComponentsInChildren baru.
        readonly List<InformantNetworkSystem.Threat> _revealed =
            new List<InformantNetworkSystem.Threat>();
        readonly StringBuilder _alertSb = new StringBuilder();
        readonly List<Image[]> _intelRingImages =
            new List<Image[]>();
        string _lastAlertText;
        string _lastFooterText;

        MobileIsometricCamera _iso;
        TerritoryManager _territory;
        CourierFleet _fleet;
        bool _initialized;
        bool _subscribed;
        float _refreshTimer;

        // Animasi luncur kamera hasil ketukan minimap.
        bool _panning;
        float _panT;
        float _panDuration = 1f;
        Vector3 _panFrom;
        Vector3 _panTo;
        float _panZoomFrom;
        float _panZoomTo;

        static readonly Dictionary<string, string> ShortNames =
            new Dictionary<string, string>
            {
                { "Frontera Oeste", "FRONTERA" },
                { "Paso Fronterizo", "PASO" },
                { "Mesa Alta", "MESA" },
                { "Costa Esmeralda", "COSTA" },
                { "Valle Inicial", "VALLE" },
                { "Llanos del Centro", "LLANOS" },
                { "Sierra Seca", "SIERRA" },
                { "Bahia del Sur", "BAHIA" },
                { "Rio del Sur", "RIO" },
                { "Canon Rojo", "CANON" },
            };

        void Awake() => Init(null);
        void Start() => Init(null);

        /// <summary>Bangun UI (idempoten; perekam memanggil manual).</summary>
        public void Init(Canvas canvas)
        {
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            if (!_initialized)
            {
                _initialized = true;
                BuildUi(canvas.transform);
            }
            EnsureRefs();
            Subscribe();
            RefreshAll();
        }

        void EnsureRefs()
        {
            if (_iso == null && UnityEngine.Camera.main != null)
                _iso = UnityEngine.Camera.main
                    .GetComponent<MobileIsometricCamera>();
            if (_territory == null)
                _territory = TerritoryManager.Instance != null
                    ? TerritoryManager.Instance
                    : FindFirstObjectByType<TerritoryManager>();
            if (_fleet == null)
                _fleet = FindFirstObjectByType<CourierFleet>();
        }

        void Subscribe()
        {
            if (_subscribed || _territory == null) return;
            _territory.OnRegionUnlocked += OnRegionUnlocked;
            _subscribed = true;
        }

        void OnDestroy()
        {
            if (_subscribed && _territory != null)
                _territory.OnRegionUnlocked -= OnRegionUnlocked;
        }

        void OnRegionUnlocked(TerritoryManager.RegionInfo region) =>
            RefreshAll();

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Animasi luncur + refresh berkala (perekam manual).</summary>
        public void Tick(float deltaTime)
        {
            EnsureRefs();
            if (_panning && _iso != null)
            {
                _panT += deltaTime / Mathf.Max(0.01f, _panDuration);
                float f = Mathf.Clamp01(_panT);
                f = f * f * (3f - 2f * f); // smoothstep
                _iso.SetDesired(Vector3.Lerp(_panFrom, _panTo, f),
                                _iso.DesiredYaw,
                                Mathf.Lerp(_panZoomFrom, _panZoomTo, f));
                if (_panT >= 1f) _panning = false;
            }
            _intelPulse += deltaTime;
            _refreshTimer -= deltaTime;
            if (_refreshTimer <= 0f)
            {
                _refreshTimer = 0.15f;
                RefreshAll();
            }
            else
            {
                RefreshViewport();
                RefreshIntel();
            }
        }

        // ---------------------------------------------------- interaksi
        /// <summary>Ketuk minimap (koordinat ternormalisasi 0..1).</summary>
        public void HandleTapNormalized(Vector2 normalized,
                                        float zoomOverride = -1f)
        {
            EnsureRefs();
            if (_iso == null) return;
            Vector3 world = NormalizedToWorld(normalized);
            TapCount++;
            LastTapWorld = world;
            _panFrom = _iso.DesiredTarget;
            _panTo = world;
            _panZoomFrom = _iso.DesiredZoom;
            // Dari vista peta penuh, ketukan sekaligus mendekat ke lokasi.
            _panZoomTo = zoomOverride > 0f
                ? zoomOverride
                : Mathf.Min(_iso.DesiredZoom, 150f);
            float dist = Vector3.Distance(_panFrom, _panTo);
            _panDuration = Mathf.Clamp(dist / 180f, 0.9f, 3f);
            _panT = 0f;
            _panning = true;
            RefreshAll();
        }

        /// <summary>Seret minimap: kamera mengikuti langsung.</summary>
        public void HandleDragNormalized(Vector2 normalized)
        {
            EnsureRefs();
            if (_iso == null) return;
            _panning = false;
            DragCount++;
            _iso.SetDesired(NormalizedToWorld(normalized),
                            _iso.DesiredYaw, _iso.DesiredZoom);
            RefreshAll();
        }

        /// <summary>Jalur sama dengan ketukan fisik (dipakai perekam).</summary>
        public void TapWorld(Vector3 world, float zoomOverride = -1f) =>
            HandleTapNormalized(WorldToNormalized(world), zoomOverride);

        /// <summary>Jalur sama dengan seretan fisik (dipakai perekam).</summary>
        public void DragWorld(Vector3 world) =>
            HandleDragNormalized(WorldToNormalized(world));

        public void ToggleCollapsed()
        {
            IsCollapsed = !IsCollapsed;
            if (_bodyRoot != null) _bodyRoot.SetActive(!IsCollapsed);
            if (_panelRect != null)
                _panelRect.sizeDelta = new Vector2(
                    PanelWidth, IsCollapsed ? HeaderHeight : PanelHeight);
            if (_toggleLabel != null)
                _toggleLabel.text = IsCollapsed ? "+" : "-";
        }

        static Vector3 NormalizedToWorld(Vector2 n) => new Vector3(
            Mathf.Clamp01(n.x) * WorldHalf * 2f - WorldHalf, 0f,
            Mathf.Clamp01(n.y) * WorldHalf * 2f - WorldHalf);

        static Vector2 WorldToNormalized(Vector3 w) => new Vector2(
            Mathf.Clamp01((w.x + WorldHalf) / (WorldHalf * 2f)),
            Mathf.Clamp01((w.z + WorldHalf) / (WorldHalf * 2f)));

        static Vector2 WorldToMapLocal(Vector3 w) => new Vector2(
            w.x / (WorldHalf * 2f) * MapSize,
            w.z / (WorldHalf * 2f) * MapSize);

        // ------------------------------------------------------- refresh
        public void RefreshAll()
        {
            EnsureRefs();
            RefreshRegions();
            RefreshDots();
            RefreshIntel();
            RefreshViewport();
            RefreshFooter();
        }

        void RefreshRegions()
        {
            if (_territory == null || _territory.regions == null) return;
            int current = _iso != null
                ? _territory.RegionIndexAt(_iso.DesiredTarget) : -1;
            for (int i = 0; i < _regionRects.Count &&
                            i < _territory.regions.Length; i++)
            {
                bool unlocked = _territory.regions[i].unlocked;
                _regionRects[i].color = unlocked
                    ? new Color(0.36f, 0.56f, 0.30f, 0.88f)
                    : new Color(0.58f, 0.26f, 0.22f, 0.88f);
            }
            if (_highlight != null)
            {
                _highlight.gameObject.SetActive(current >= 0);
                if (current >= 0)
                {
                    var r = _territory.regions[current];
                    var rect = _highlight.rectTransform;
                    rect.anchoredPosition = WorldToMapLocal(
                        new Vector3(r.center.x, 0f, r.center.y));
                    rect.sizeDelta = new Vector2(
                        r.half.x * 2f / (WorldHalf * 2f) * MapSize + 5f,
                        r.half.y * 2f / (WorldHalf * 2f) * MapSize + 5f);
                }
            }
            CurrentRegionName = current >= 0
                ? _territory.regions[current].regionName
                : "Jalan raya / luar wilayah";
        }

        void RefreshDots()
        {
            int shown = 0;
            var economy = EconomyAndHeatManager.Instance;
            if (economy != null)
                foreach (BuildingBase b in economy.Buildings)
                {
                    if (b == null || !b.IsPlaced ||
                        shown >= _buildingDots.Count) continue;
                    Image dot = _buildingDots[shown++];
                    dot.gameObject.SetActive(true);
                    dot.rectTransform.anchoredPosition =
                        WorldToMapLocal(b.transform.position);
                    dot.color =
                        b is ProductionBuilding p && p.inputKind == GoodsKind.None
                            ? new Color(0.45f, 0.95f, 0.40f)      // Farm
                        : b is ProductionBuilding
                            ? new Color(0.95f, 0.45f, 0.95f)      // Lab
                        : b is WarehouseBuilding
                            ? new Color(1f, 0.70f, 0.25f)         // Gudang
                        : b is LaunderingBuilding
                            ? new Color(0.45f, 0.75f, 1f)         // Cuci uang
                        : b is ExportDock
                            ? new Color(1f, 0.35f, 0.30f)         // Ekspor
                            : new Color(1f, 0.85f, 0.30f);
                }
            BuildingDotCount = shown;
            for (int i = shown; i < _buildingDots.Count; i++)
                _buildingDots[i].gameObject.SetActive(false);

            int trucks = 0;
            if (_fleet != null)
                foreach (CourierVehicle c in _fleet.Couriers)
                {
                    if (c == null || trucks >= _truckDots.Count) continue;
                    Image dot = _truckDots[trucks++];
                    dot.gameObject.SetActive(true);
                    dot.rectTransform.anchoredPosition =
                        WorldToMapLocal(c.transform.position);
                }
            TruckDotCount = trucks;
            for (int i = trucks; i < _truckDots.Count; i++)
                _truckDots[i].gameObject.SetActive(false);
        }

        /// <summary>
        /// Tahap 37: gambar informan aktif (titik hijau), jalur
        /// konvoi ancaman yang terungkap informan (garis merah =
        /// DEA, oranye = rival), posisi konvoi, cincin target, dan
        /// hitung mundur 2 menit. Ancaman tanpa cakupan informan
        /// tidak digambar sama sekali (kejutan).
        /// </summary>
        void RefreshIntel()
        {
            var intel = InformantNetworkSystem.Instance;
            int dots = 0, segments = 0, threats = 0;
            if (intel != null)
            {
                foreach (var site in intel.Sites)
                {
                    if (!site.active || dots >= _intelDots.Count) continue;
                    Image dot = _intelDots[dots++];
                    dot.gameObject.SetActive(true);
                    dot.rectTransform.anchoredPosition =
                        WorldToMapLocal(site.position);
                    float pulse = 8f + Mathf.Sin(_intelPulse * 5f) * 2f;
                    dot.rectTransform.sizeDelta =
                        new Vector2(pulse, pulse);
                }
                intel.RevealedThreats(_revealed);
                var revealed = _revealed;
                threats = revealed.Count;
                const int segmentsPerThreat = 14;
                for (int ti = 0; ti < revealed.Count; ti++)
                {
                    var threat = revealed[ti];
                    bool dea = threat.kind ==
                        IntelThreatKind.DeaConvoyRaid;
                    var color = dea
                        ? new Color(1f, 0.20f, 0.15f, 0.95f)
                        : new Color(1f, 0.55f, 0.15f, 0.95f);
                    if (threat.leaving)
                        color = new Color(0.45f, 1f, 0.60f, 0.9f);
                    Vector3 from = threat.origin;
                    Vector3 to = threat.target != null
                        ? threat.target.transform.position : from;
                    for (int i = 0; i < segmentsPerThreat; i++)
                    {
                        int idx = ti * segmentsPerThreat + i;
                        if (idx >= _intelSegments.Count) break;
                        // Garis putus-putus berkedip searah gerak.
                        bool lit = (i + Mathf.FloorToInt(
                            _intelPulse * 6f)) % 3 != 0;
                        Vector3 a = Vector3.Lerp(from, to,
                            i / (float)segmentsPerThreat);
                        Vector3 b = Vector3.Lerp(from, to,
                            (i + 1) / (float)segmentsPerThreat);
                        Vector2 pa = WorldToMapLocal(a);
                        Vector2 pb = WorldToMapLocal(b);
                        Image seg = _intelSegments[idx];
                        seg.gameObject.SetActive(lit);
                        seg.color = color;
                        seg.rectTransform.anchoredPosition =
                            (pa + pb) * 0.5f;
                        seg.rectTransform.sizeDelta = new Vector2(
                            (pb - pa).magnitude + 1.5f, 3.5f);
                        seg.rectTransform.localRotation =
                            Quaternion.Euler(0f, 0f,
                                Mathf.Atan2(pb.y - pa.y, pb.x - pa.x) *
                                Mathf.Rad2Deg);
                        if (lit) segments++;
                    }
                    if (ti < _intelConvoyDots.Count)
                    {
                        Image convoy = _intelConvoyDots[ti];
                        convoy.gameObject.SetActive(true);
                        convoy.color = color;
                        convoy.rectTransform.anchoredPosition =
                            WorldToMapLocal(threat.ConvoyPosition);
                    }
                    if (ti < _intelTargetRings.Count)
                    {
                        var ring = _intelTargetRings[ti];
                        ring.gameObject.SetActive(true);
                        ring.anchoredPosition = WorldToMapLocal(to);
                        float size = 16f +
                            Mathf.Sin(_intelPulse * 6f) * 3f;
                        ring.sizeDelta = new Vector2(size, size);
                        if (ti < _intelRingImages.Count)
                            foreach (var img in
                                     _intelRingImages[ti])
                                img.color = color;
                    }
                }
            }
            IntelDotCount = dots;
            IntelPathSegmentCount = segments;
            IntelThreatCount = threats;
            for (int i = dots; i < _intelDots.Count; i++)
                _intelDots[i].gameObject.SetActive(false);
            for (int i = threats * 14; i < _intelSegments.Count; i++)
                _intelSegments[i].gameObject.SetActive(false);
            for (int i = threats; i < _intelConvoyDots.Count; i++)
                _intelConvoyDots[i].gameObject.SetActive(false);
            for (int i = threats; i < _intelTargetRings.Count; i++)
                _intelTargetRings[i].gameObject.SetActive(false);
            if (_intelAlertText != null)
            {
                if (intel == null || threats == 0)
                {
                    _intelAlertText.gameObject.SetActive(false);
                }
                else
                {
                    _intelAlertText.gameObject.SetActive(true);
                    var sb = _alertSb;
                    sb.Length = 0;
                    foreach (var t in _revealed)
                    {
                        if (sb.Length > 0) sb.Append("  ");
                        sb.Append(t.kind == IntelThreatKind.DeaConvoyRaid
                                ? "DEA " : "RIVAL ");
                        if (t.leaving) sb.Append("BATAL");
                        else
                        {
                            int sec = Mathf.Max(0,
                                Mathf.CeilToInt(t.secondsLeft));
                            sb.Append(sec / 60).Append(':')
                              .Append((char)('0' + sec % 60 / 10))
                              .Append((char)('0' + sec % 10));
                        }
                    }
                    // Set .text hanya bila isi benar-benar berubah
                    // (hitung mundur berubah 1x/detik, bukan/frame).
                    if (_lastAlertText == null ||
                        _lastAlertText.Length != sb.Length ||
                        !SbEquals(sb, _lastAlertText))
                    {
                        _lastAlertText = sb.ToString();
                        _intelAlertText.text = _lastAlertText;
                    }
                }
            }
        }

        static bool SbEquals(StringBuilder sb, string text)
        {
            for (int i = 0; i < sb.Length; i++)
                if (sb[i] != text[i]) return false;
            return true;
        }

        void RefreshViewport()
        {
            if (_viewportRect == null || _iso == null) return;
            _viewportRect.anchoredPosition =
                WorldToMapLocal(_iso.DesiredTarget);
            float w = Mathf.Clamp(
                _iso.DesiredZoom * 2.0f / (WorldHalf * 2f) * MapSize,
                12f, MapSize);
            float h = Mathf.Clamp(
                _iso.DesiredZoom * 1.25f / (WorldHalf * 2f) * MapSize,
                9f, MapSize);
            _viewportRect.sizeDelta = new Vector2(w, h);
            // Kotak pandang berputar mengikuti yaw kamera (atas = arah
            // pandang di tanah, searah jarum jam dari utara).
            _viewportRect.localRotation =
                Quaternion.Euler(0f, 0f, -_iso.DesiredYaw);
        }

        void RefreshFooter()
        {
            if (_footerText != null)
            {
                bool locked = false;
                if (_territory != null && _iso != null)
                {
                    int i = _territory.RegionIndexAt(_iso.DesiredTarget);
                    locked = i >= 0 && !_territory.regions[i].unlocked;
                }
                string footer = CurrentRegionName +
                    (locked ? "  (TERKUNCI)" : "");
                if (footer != _lastFooterText)
                {
                    _lastFooterText = footer;
                    _footerText.text = footer;
                }
            }
        }

        // --------------------------------------------------------- bangun
        void BuildUi(Transform canvas)
        {
            var old = canvas.Find("PanelMinimap");
            if (old != null)
            {
                if (Application.isPlaying) Destroy(old.gameObject);
                else DestroyImmediate(old.gameObject);
            }

            PanelRoot = new GameObject("PanelMinimap",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            _panelRect = PanelRoot.GetComponent<RectTransform>();
            _panelRect.anchorMin = _panelRect.anchorMax = new Vector2(1f, 1f);
            _panelRect.pivot = new Vector2(1f, 1f);
            // Di bawah tombol SIMPAN/MUAT (pusat y -288, tinggi 58).
            _panelRect.anchoredPosition = new Vector2(-16f, -326f);
            _panelRect.sizeDelta = new Vector2(PanelWidth, PanelHeight);
            PanelRoot.GetComponent<Image>().color =
                new Color(0.05f, 0.04f, 0.03f, 0.92f);
            var root = PanelRoot.transform;

            // Header: judul + tombol ciutkan.
            var title = MainMenuUI.MakeText(root, "JudulMinimap",
                "PETA WILAYAH", 17, Vector2.zero,
                new Vector2(170f, HeaderHeight),
                new Color(0.98f, 0.80f, 0.30f), TextAnchor.MiddleLeft);
            var titleRect = title.rectTransform;
            titleRect.anchorMin = titleRect.anchorMax = new Vector2(0f, 1f);
            titleRect.pivot = new Vector2(0f, 1f);
            titleRect.anchoredPosition = new Vector2(12f, 0f);
            var toggle = MainMenuUI.MakeButton(root, "TombolCiutMinimap",
                "-", Vector2.zero, new Vector2(34f, 24f),
                new Color(0.35f, 0.30f, 0.26f, 1f), ToggleCollapsed);
            var toggleRect = toggle.GetComponent<RectTransform>();
            toggleRect.anchorMin = toggleRect.anchorMax = new Vector2(1f, 1f);
            toggleRect.pivot = new Vector2(1f, 1f);
            toggleRect.anchoredPosition = new Vector2(-6f, -3f);
            _toggleLabel = toggle.GetComponentInChildren<Text>();

            _bodyRoot = new GameObject("IsiMinimap", typeof(RectTransform));
            _bodyRoot.transform.SetParent(root, false);
            var bodyRect = _bodyRoot.GetComponent<RectTransform>();
            bodyRect.anchorMin = Vector2.zero;
            bodyRect.anchorMax = Vector2.one;
            bodyRect.offsetMin = bodyRect.offsetMax = Vector2.zero;
            var body = _bodyRoot.transform;

            // Area peta (permukaan ketuk/seret).
            var mapGo = new GameObject("AreaMinimap",
                typeof(RectTransform), typeof(Image), typeof(RectMask2D),
                typeof(MinimapSurface)); // mask: viewport vista tidak luber
            mapGo.transform.SetParent(body, false);
            _mapRect = mapGo.GetComponent<RectTransform>();
            _mapRect.anchorMin = _mapRect.anchorMax = new Vector2(0.5f, 1f);
            _mapRect.pivot = new Vector2(0.5f, 1f);
            _mapRect.anchoredPosition = new Vector2(0f, -HeaderHeight - 4f);
            _mapRect.sizeDelta = new Vector2(MapSize, MapSize);
            mapGo.GetComponent<Image>().color =
                new Color(0.76f, 0.60f, 0.38f, 1f); // pasir gurun
            mapGo.GetComponent<MinimapSurface>().Owner = this;
            var map = mapGo.transform;

            // Laut di tepi barat.
            AddRect(map, "LautBarat",
                new Vector2(-MapSize * 0.5f + 7f, 0f),
                new Vector2(14f, MapSize),
                new Color(0.20f, 0.45f, 0.65f, 0.95f));

            // Sorotan wilayah kamera saat ini (di belakang rect wilayah).
            _highlight = AddRect(map, "SorotanWilayah", Vector2.zero,
                new Vector2(40f, 40f), new Color(1f, 0.85f, 0.25f, 0.95f));

            // Rect wilayah dari TerritoryManager (10 wilayah Tahap 10).
            EnsureRefs();
            _regionRects.Clear();
            if (_territory != null && _territory.regions != null)
                foreach (var r in _territory.regions)
                {
                    var img = AddRect(map, "Wilayah_" + r.regionName,
                        WorldToMapLocal(new Vector3(r.center.x, 0f, r.center.y)),
                        new Vector2(
                            r.half.x * 2f / (WorldHalf * 2f) * MapSize - 2f,
                            r.half.y * 2f / (WorldHalf * 2f) * MapSize - 2f),
                        new Color(0.58f, 0.26f, 0.22f, 0.88f));
                    _regionRects.Add(img);
                    string shortName = ShortNames.TryGetValue(
                        r.regionName, out string s) ? s : r.regionName;
                    var label = MainMenuUI.MakeText(map,
                        "Label_" + r.regionName, shortName, 11,
                        img.rectTransform.anchoredPosition,
                        new Vector2(img.rectTransform.sizeDelta.x + 6f, 16f),
                        Color.white, TextAnchor.MiddleCenter);
                    label.resizeTextForBestFit = true;
                    label.resizeTextMinSize = 8;
                    label.resizeTextMaxSize = 11;
                    var shadow = label.gameObject.AddComponent<Shadow>();
                    shadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
                    shadow.effectDistance = new Vector2(1f, -1f);
                }
            RegionRectCount = _regionRects.Count;

            DrawHighways(map);

            // Penanda utara.
            var north = MainMenuUI.MakeText(map, "PenandaUtara", "U", 14,
                new Vector2(MapSize * 0.5f - 12f, MapSize * 0.5f - 12f),
                new Vector2(20f, 20f), Color.white, TextAnchor.MiddleCenter);
            var northShadow = north.gameObject.AddComponent<Shadow>();
            northShadow.effectColor = new Color(0f, 0f, 0f, 0.8f);
            northShadow.effectDistance = new Vector2(1f, -1f);

            // Kolam titik bangunan + truk.
            _buildingDots.Clear();
            for (int i = 0; i < 48; i++)
            {
                var dot = AddRect(map, "TitikBangunan", Vector2.zero,
                    new Vector2(7f, 7f), Color.white);
                dot.gameObject.SetActive(false);
                _buildingDots.Add(dot);
            }
            _truckDots.Clear();
            for (int i = 0; i < 16; i++)
            {
                var dot = AddRect(map, "TitikTruk", Vector2.zero,
                    new Vector2(6f, 6f), new Color(0.55f, 0.95f, 1f));
                dot.rectTransform.localRotation =
                    Quaternion.Euler(0f, 0f, 45f);
                dot.gameObject.SetActive(false);
                _truckDots.Add(dot);
            }

            // Tahap 37: kolam lapisan intelijen (di bawah viewport).
            _intelDots.Clear();
            for (int i = 0; i < 20; i++)
            {
                var dot = AddRect(map, "TitikInforman", Vector2.zero,
                    new Vector2(8f, 8f), new Color(0.35f, 1f, 0.50f));
                dot.rectTransform.localRotation =
                    Quaternion.Euler(0f, 0f, 45f);
                dot.gameObject.SetActive(false);
                _intelDots.Add(dot);
            }
            _intelSegments.Clear();
            for (int i = 0; i < 28; i++)
            {
                var seg = AddRect(map, "JalurIntel", Vector2.zero,
                    new Vector2(10f, 3.5f), Color.red);
                seg.gameObject.SetActive(false);
                _intelSegments.Add(seg);
            }
            _intelConvoyDots.Clear();
            _intelTargetRings.Clear();
            _intelRingImages.Clear();
            for (int i = 0; i < 2; i++)
            {
                var convoy = AddRect(map, "TitikKonvoiIntel",
                    Vector2.zero, new Vector2(9f, 9f), Color.red);
                convoy.gameObject.SetActive(false);
                _intelConvoyDots.Add(convoy);
                var ringGo = new GameObject("CincinTargetIntel",
                    typeof(RectTransform));
                ringGo.transform.SetParent(map, false);
                var ringRect = ringGo.GetComponent<RectTransform>();
                ringRect.anchorMin = ringRect.anchorMax =
                    new Vector2(0.5f, 0.5f);
                ringRect.sizeDelta = new Vector2(16f, 16f);
                AddEdge(ringGo.transform, "Atas", new Vector2(0f, 0.5f),
                    new Vector2(1f, 0f), Color.red);
                AddEdge(ringGo.transform, "Bawah", new Vector2(0f, -0.5f),
                    new Vector2(1f, 0f), Color.red);
                AddEdge(ringGo.transform, "Kiri", new Vector2(-0.5f, 0f),
                    new Vector2(0f, 1f), Color.red);
                AddEdge(ringGo.transform, "Kanan", new Vector2(0.5f, 0f),
                    new Vector2(0f, 1f), Color.red);
                ringGo.SetActive(false);
                _intelTargetRings.Add(ringRect);
                _intelRingImages.Add(
                    ringGo.GetComponentsInChildren<Image>());
            }
            // Teks hitung mundur intelijen di atas area peta.
            _intelAlertText = MainMenuUI.MakeText(map, "HitungMundurIntel",
                "", 13, Vector2.zero, new Vector2(MapSize - 8f, 20f),
                new Color(1f, 0.85f, 0.40f), TextAnchor.MiddleCenter);
            _intelAlertText.rectTransform.anchoredPosition =
                new Vector2(0f, MapSize * 0.5f - 11f);
            _intelAlertText.rectTransform.sizeDelta =
                new Vector2(MapSize - 8f, 20f);
            var intelShadow =
                _intelAlertText.gameObject.AddComponent<Shadow>();
            intelShadow.effectColor = new Color(0f, 0f, 0f, 0.9f);
            intelShadow.effectDistance = new Vector2(1f, -1f);
            _intelAlertText.gameObject.SetActive(false);

            // Kotak viewport kamera (4 sisi kuning + titik tengah).
            var viewportGo = new GameObject("ViewportKamera",
                typeof(RectTransform));
            viewportGo.transform.SetParent(map, false);
            _viewportRect = viewportGo.GetComponent<RectTransform>();
            _viewportRect.sizeDelta = new Vector2(30f, 20f);
            var edgeColor = new Color(1f, 0.90f, 0.30f, 0.95f);
            AddEdge(viewportGo.transform, "Atas", new Vector2(0f, 0.5f),
                new Vector2(1f, 0f), edgeColor);
            AddEdge(viewportGo.transform, "Bawah", new Vector2(0f, -0.5f),
                new Vector2(1f, 0f), edgeColor);
            AddEdge(viewportGo.transform, "Kiri", new Vector2(-0.5f, 0f),
                new Vector2(0f, 1f), edgeColor);
            AddEdge(viewportGo.transform, "Kanan", new Vector2(0.5f, 0f),
                new Vector2(0f, 1f), edgeColor);
            AddRect(viewportGo.transform, "TengahKamera", Vector2.zero,
                new Vector2(5f, 5f), edgeColor);

            // Footer: wilayah kamera (teks debug culling dihapus).
            _footerText = MainMenuUI.MakeText(body, "WilayahKamera", "-", 16,
                Vector2.zero, new Vector2(PanelWidth - 16f, 22f),
                Color.white, TextAnchor.MiddleCenter);
            _footerText.resizeTextForBestFit = true;
            _footerText.resizeTextMinSize = 11;
            _footerText.resizeTextMaxSize = 16;
            var footerRect = _footerText.rectTransform;
            footerRect.anchorMin = footerRect.anchorMax = new Vector2(0.5f, 0f);
            footerRect.pivot = new Vector2(0.5f, 0f);
            footerRect.anchoredPosition = new Vector2(0f, 4f);
        }

        static Image AddRect(Transform parent, string name, Vector2 pos,
                             Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false; // ketukan diteruskan ke AreaMinimap
            return img;
        }

        static void AddEdge(Transform parent, string name, Vector2 anchor,
                            Vector2 stretch, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f + anchor.x - stretch.x * 0.5f,
                                         0.5f + anchor.y - stretch.y * 0.5f);
            rect.anchorMax = new Vector2(0.5f + anchor.x + stretch.x * 0.5f,
                                         0.5f + anchor.y + stretch.y * 0.5f);
            rect.offsetMin = new Vector2(stretch.x > 0f ? 0f : -1.5f,
                                         stretch.y > 0f ? 0f : -1.5f);
            rect.offsetMax = new Vector2(stretch.x > 0f ? 0f : 1.5f,
                                         stretch.y > 0f ? 0f : 1.5f);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = false;
        }

        /// <summary>
        /// Garis 3 highway utama; rumus lengkung sama dengan
        /// SetupWorldMap1200 (NS x=24 sin(z*0,0053), EW z=+-174+18 sin).
        /// </summary>
        void DrawHighways(Transform map)
        {
            var color = new Color(0.22f, 0.22f, 0.25f, 0.95f);
            const int segments = 28;
            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= segments; i++) // utara-selatan
            {
                float z = -WorldHalf + i * (WorldHalf * 2f / segments);
                var p = new Vector3(24f * Mathf.Sin(z * 0.0053f), 0f, z);
                if (i > 0) AddSegment(map, prev, p, color);
                prev = p;
            }
            for (int side = 0; side < 2; side++) // timur-barat x2
            {
                float baseZ = side == 0 ? 174f : -174f;
                float phase = side == 0 ? 0f : 1f;
                for (int i = 0; i <= segments; i++)
                {
                    float x = -WorldHalf + i * (WorldHalf * 2f / segments);
                    var p = new Vector3(x, 0f,
                        baseZ + 18f * Mathf.Sin(x * 0.0053f + phase));
                    if (i > 0) AddSegment(map, prev, p, color);
                    prev = p;
                }
            }
        }

        static void AddSegment(Transform map, Vector3 a, Vector3 b,
                               Color color)
        {
            Vector2 pa = WorldToMapLocal(a);
            Vector2 pb = WorldToMapLocal(b);
            Vector2 delta = pb - pa;
            var img = AddRect(map, "Highway", (pa + pb) * 0.5f,
                new Vector2(delta.magnitude + 2f, 3f), color);
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f,
                Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        }
    }
}
