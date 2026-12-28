using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;
using GameTycoon.Logistics;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 36: tombol LAUT + panel rute penyelundupan laut.
    /// Pemain memilih Hidden Cove Dock, jenis kapal (Speedboat
    /// cepat / Kapal Kargo Malam besar), dan opsi berangkat malam
    /// saja, lalu BUAT RUTE: kapal berlayar ke perairan
    /// internasional dan menjual muatan premium. Panel menampilkan
    /// risiko deteksi patroli laut SEKARANG vs malam hari (jauh
    /// lebih rendah), BBM, kapasitas, rute aktif, dan statistik
    /// pelayaran. HUD lama tidak diubah; UI dari kode seperti
    /// UI tahap lain.
    /// </summary>
    public class SeaSmugglingUI : MonoBehaviour
    {
        public GameObject ToggleRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;

        SeaSmugglingSystem _sea;
        Text _toggleLabel;
        Text _title;
        Text _body;
        Text _dockLabel;
        Text _vesselLabel;
        Text _nightLabel;
        bool _built;
        bool _subscribed;
        float _refreshTimer;

        int _dockIndex;
        SeaVesselKind _vesselKind = SeaVesselKind.Speedboat;
        bool _nightOnly = true;

        public SeaVesselKind SelectedVessel => _vesselKind;
        public bool NightOnly => _nightOnly;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _sea = SeaSmugglingSystem.Instance;
            if (_sea == null)
            {
                _sea = FindFirstObjectByType<SeaSmugglingSystem>();
                if (_sea != null) _sea.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "TombolLaut");
            DestroyOld(canvas.transform, "PanelLaut");
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            Subscribe();
            PanelRoot.SetActive(false);
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            if (_sea == null) _sea = SeaSmugglingSystem.Instance;
            if (_sea != null) _sea.OnSeaChanged += Refresh;
            _subscribed = _sea != null;
        }

        void OnDestroy()
        {
            if (_sea != null) _sea.OnSeaChanged -= Refresh;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Segarkan label berkala (perekam manual).</summary>
        public void Tick(float deltaTime)
        {
            _refreshTimer += deltaTime;
            if (_refreshTimer >= 0.5f)
            {
                _refreshTimer = 0f;
                Refresh();
            }
        }

        // ------------------------------------------------------ interaksi
        public void TogglePanel()
        {
            if (PanelRoot == null) return;
            if (PanelRoot.activeSelf) ClosePanel();
            else OpenPanel();
        }

        public void OpenPanel()
        {
            if (PanelRoot != null)
            {
                PanelRoot.SetActive(true);
                PanelRoot.transform.SetAsLastSibling();
            }
            Refresh();
        }

        public void ClosePanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(false);
            Refresh();
        }

        List<HiddenCoveDock> Docks() =>
            _sea != null ? _sea.AllDocks() : new List<HiddenCoveDock>();

        HiddenCoveDock SelectedDock()
        {
            var docks = Docks();
            if (docks.Count == 0) return null;
            _dockIndex = ((_dockIndex % docks.Count) + docks.Count) %
                         docks.Count;
            return docks[_dockIndex];
        }

        /// <summary>Geser pilihan dermaga (tombol DERMAGA).</summary>
        public void CycleDock()
        {
            _dockIndex++;
            Refresh();
        }

        /// <summary>Ganti Speedboat &lt;-&gt; Kapal Kargo Malam.</summary>
        public void ToggleVessel()
        {
            _vesselKind = _vesselKind == SeaVesselKind.Speedboat
                ? SeaVesselKind.NightCargoVessel
                : SeaVesselKind.Speedboat;
            Refresh();
        }

        /// <summary>Saklar berangkat malam saja.</summary>
        public void ToggleNightOnly()
        {
            _nightOnly = !_nightOnly;
            Refresh();
        }

        /// <summary>Pilih dermaga/kapal langsung (perekam).</summary>
        public void SelectRoute(HiddenCoveDock dock,
                                SeaVesselKind kind, bool nightOnly)
        {
            int d = Docks().IndexOf(dock);
            if (d >= 0) _dockIndex = d;
            _vesselKind = kind;
            _nightOnly = nightOnly;
            Refresh();
        }

        /// <summary>Tombol BUAT RUTE LAUT pilihan pemain.</summary>
        public bool PressCreateRoute()
        {
            if (_sea == null) return false;
            bool ok = _sea.TryAssignRoute(SelectedDock(),
                                          _vesselKind, _nightOnly);
            Refresh();
            return ok;
        }

        /// <summary>Tombol HAPUS: cabut rute dermaga terpilih.</summary>
        public bool PressRemoveRoute()
        {
            if (_sea == null) return false;
            var dock = SelectedDock();
            bool ok = dock != null && _sea.RemoveRoute(dock);
            Refresh();
            return ok;
        }

        // ------------------------------------------------------ refresh
        public void Refresh()
        {
            if (!_built) return;
            if (_sea == null) _sea = SeaSmugglingSystem.Instance;
            if (_sea == null) return;
            var docks = Docks();
            var dock = SelectedDock();
            bool boat = _vesselKind == SeaVesselKind.Speedboat;

            if (_toggleLabel != null)
                _toggleLabel.text = "LAUT " + _sea.Routes.Count +
                    " rute";
            if (_dockLabel != null)
                _dockLabel.text = "DERMAGA: " + (dock != null
                    ? dock.buildingName + " (" +
                      RegionName(dock.transform.position) + ")"
                    : "- belum ada dermaga -");
            if (_vesselLabel != null)
                _vesselLabel.text = "KAPAL: " + (boat
                    ? "SPEEDBOAT (16, cepat)"
                    : "KARGO MALAM (40, besar)");
            if (_nightLabel != null)
                _nightLabel.text = "BERANGKAT: " + (_nightOnly
                    ? "MALAM SAJA (aman)" : "KAPAN SAJA");

            if (_body == null) return;
            var sb = new System.Text.StringBuilder();
            if (docks.Count == 0)
            {
                sb.Append("Bangun Hidden Cove Dock (tombol COVE) di\n" +
                          "garis pantai barat Costa Esmeralda / Bahia\n" +
                          "del Sur / Frontera Oeste dulu. Ghost merah\n" +
                          "= terlalu jauh dari laut.\n");
            }
            else
            {
                int rating = ConcealmentSystem.UnpackedRating;
                float now = _sea.DetectionChance(_vesselKind, rating);
                sb.Append("Risiko deteksi patroli laut sekarang: ")
                  .Append(Mathf.RoundToInt(now * 100f))
                  .Append("% (")
                  .Append(SeaSmugglingSystem.IsNight
                      ? "MALAM, jauh lebih aman"
                      : "siang/senja; malam turun ~70%")
                  .Append("). Muatan tersamar Packaging\n" +
                          "menurunkan risiko lebih jauh.\n");
                sb.Append("Harga jual perairan internasional $")
                  .Append(boat ? 430 : 390)
                  .Append("/unit (Export Dock $300), hasil masuk\n" +
                          "brankas dermaga, dijemput konvoi uang.\n");
                if (_sea.Routes.Count == 0)
                    sb.Append("Belum ada rute laut aktif.\n");
                foreach (var r in _sea.Routes)
                    sb.Append("- ").Append(r.StatusText).Append('\n');
            }
            sb.Append("Pelayaran ").Append(_sea.VoyagesCompleted)
              .Append("x, terjual ").Append(_sea.GoodsShipped)
              .Append(", disita ").Append(_sea.GoodsSeized)
              .Append(", terdeteksi ").Append(_sea.Detections)
              .Append("x, hasil $")
              .Append(_sea.DirtyEarned.ToString("N0"))
              .Append(", BBM $").Append(_sea.FuelSpent.ToString("N0"));
            if (!string.IsNullOrEmpty(_sea.LastMessage))
                sb.Append('\n').Append(_sea.LastMessage);
            _body.text = sb.ToString();
        }

        static string RegionName(Vector3 pos)
        {
            var tm = TerritoryManager.Instance;
            if (tm == null) return "?";
            int i = tm.RegionIndexAt(pos);
            return i >= 0 ? tm.regions[i].regionName : "luar region";
        }

        // ------------------------------------------------------ bangun UI
        void BuildToggle(Transform canvas)
        {
            ToggleRoot = new GameObject("TombolLaut",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            // Kolom kedua kiri, di atas tombol teror Tahap 20;
            // kolom pertama sudah penuh tombol sistem lama.
            Place(ToggleRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(166f, 184f), new Vector2(150f, 52f));
            ToggleRoot.GetComponent<Image>().color =
                new Color(0.05f, 0.36f, 0.52f, 0.95f);
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(TogglePanel);
            _toggleLabel = MakeText(ToggleRoot.transform,
                "LabelLaut", "LAUT", 17, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelLaut",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(60f, 190f), new Vector2(660f, 470f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.02f, 0.10f, 0.16f, 0.97f);
            var root = PanelRoot.transform;

            _title = MakeText(root, "JudulLaut",
                "PENYELUNDUPAN LAUT — DERMAGA RAHASIA", 22,
                new Color(0.55f, 0.90f, 1f));
            Place(_title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -12f),
                  new Vector2(616f, 40f));

            _body = MakeText(root, "IsiLaut", "", 15, Color.white);
            Place(_body.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -56f),
                  new Vector2(616f, 148f));

            var dockBtn = MakeButton(root, "TombolDermagaLaut",
                "DERMAGA: -", new Color(0.08f, 0.40f, 0.52f), 15);
            Place(dockBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 196f), new Vector2(300f, 50f));
            _dockLabel = dockBtn.GetComponentInChildren<Text>();
            dockBtn.onClick.AddListener(CycleDock);

            var vesselBtn = MakeButton(root, "TombolKapalLaut",
                "KAPAL: SPEEDBOAT", new Color(0.10f, 0.46f, 0.40f), 15);
            Place(vesselBtn.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 196f), new Vector2(300f, 50f));
            _vesselLabel = vesselBtn.GetComponentInChildren<Text>();
            vesselBtn.onClick.AddListener(ToggleVessel);

            var nightBtn = MakeButton(root, "TombolMalamLaut",
                "BERANGKAT: MALAM SAJA",
                new Color(0.16f, 0.18f, 0.42f), 15);
            Place(nightBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 136f), new Vector2(300f, 50f));
            _nightLabel = nightBtn.GetComponentInChildren<Text>();
            nightBtn.onClick.AddListener(ToggleNightOnly);

            var createBtn = MakeButton(root, "TombolBuatRuteLaut",
                "BUAT RUTE LAUT", new Color(0.14f, 0.52f, 0.24f), 18);
            Place(createBtn.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 136f), new Vector2(300f, 50f));
            createBtn.onClick.AddListener(() => PressCreateRoute());

            var removeBtn = MakeButton(root, "TombolHapusRuteLaut",
                "HAPUS RUTE", new Color(0.55f, 0.30f, 0.10f), 17);
            Place(removeBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 76f), new Vector2(300f, 50f));
            removeBtn.onClick.AddListener(() => PressRemoveRoute());

            var close = MakeButton(root, "TombolTutupLaut",
                "TUTUP", new Color(0.65f, 0.16f, 0.16f), 19);
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 76f), new Vector2(300f, 50f));
            close.onClick.AddListener(ClosePanel);

            var hint = MakeText(root, "PetunjukLaut",
                "Speedboat cepat & lincah kabur; Kapal Kargo Malam " +
                "muat 40 unit. Berangkat malam = risiko deteksi " +
                "turun ~70%.",
                14, new Color(0.75f, 0.88f, 0.92f));
            Place(hint.rectTransform, new Vector2(0f, 0f),
                  new Vector2(0f, 0f), new Vector2(22f, 14f),
                  new Vector2(616f, 52f));
        }

        // ------------------------------------------------------ util
        static void DestroyOld(Transform canvas, string name)
        {
            var old = canvas.Find(name);
            if (old == null) return;
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }

        static Text MakeText(Transform parent, string name,
                             string content, int fontSize, Color color,
                             TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>(
                "LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = anchor;
            text.color = color;
            text.text = content;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        static Button MakeButton(Transform parent, string name,
                                 string label, Color color,
                                 int fontSize = 20)
        {
            var go = new GameObject(name,
                typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            var text = MakeText(go.transform, "Label", label, fontSize,
                                Color.white, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
            return go.GetComponent<Button>();
        }

        static void Place(RectTransform rect, Vector2 anchor,
                          Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
