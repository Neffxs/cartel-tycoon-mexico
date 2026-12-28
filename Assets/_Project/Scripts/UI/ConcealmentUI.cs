using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 17: tombol SAMARAN di kiri bawah + panel penyamaran
    /// komoditas legal. Pemain memilih cover aktif (peti alpukat /
    /// kaleng kopi / suku cadang) yang dipakai semua bangunan
    /// Packaging; panel menampilkan rating, biaya kemas per unit,
    /// premium harga ekspor, statistik checkpoint (lolos/disita),
    /// dan hasil inspeksi terakhir. Semua keadaan dibaca dari
    /// ConcealmentSystem; UI dibangun dari kode seperti UI tahap lain.
    /// </summary>
    public class ConcealmentUI : MonoBehaviour
    {
        public GameObject ToggleRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;

        ConcealmentSystem _system;
        Text _toggleLabel;
        Text _statsText;
        Text _lastEventText;
        readonly Button[] _coverButtons = new Button[3];
        readonly Image[] _coverImages = new Image[3];
        readonly Text[] _coverLabels = new Text[3];
        bool _built;
        float _refreshTimer;

        static readonly Color[] CoverColors =
        {
            new Color(0.16f, 0.48f, 0.20f, 0.97f), // alpukat hijau
            new Color(0.42f, 0.26f, 0.14f, 0.97f), // kopi cokelat
            new Color(0.20f, 0.32f, 0.48f, 0.97f), // suku cadang baja
        };

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _system = ConcealmentSystem.Instance;
            if (_system == null)
            {
                _system = FindFirstObjectByType<ConcealmentSystem>();
                if (_system != null) _system.Init();
            }
            if (_built) { Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "TombolSamaran");
            DestroyOld(canvas.transform, "PanelSamaran");
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            if (_system != null) _system.OnChanged += Refresh;
            PanelRoot.SetActive(false);
            Refresh();
        }

        void OnDestroy()
        {
            if (_system != null) _system.OnChanged -= Refresh;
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
            PanelRoot.SetActive(!PanelRoot.activeSelf);
            Refresh();
        }

        public void OpenPanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(true);
            Refresh();
        }

        public void ClosePanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(false);
            Refresh();
        }

        /// <summary>Pilih cover aktif (indeks 0-2 tombol panel).</summary>
        public void PressCover(int index)
        {
            if (_system == null || index < 0 ||
                index >= ConcealmentSystem.Definitions.Length) return;
            _system.SetSelectedCover(
                ConcealmentSystem.Definitions[index].kind);
            Refresh();
        }

        // ------------------------------------------------------ refresh
        public void Refresh()
        {
            if (!_built) return;
            if (_system == null)
            {
                _system = ConcealmentSystem.Instance;
                if (_system == null) return;
                _system.OnChanged += Refresh;
            }
            var selected =
                ConcealmentSystem.DefinitionOf(_system.SelectedCover);
            int rating = ConcealmentSystem.RatingFor(
                _system.SelectedCover, BestPackerLevel());
            if (_toggleLabel != null)
                _toggleLabel.text = "SAMARAN " + rating + "%";
            for (int i = 0; i < _coverButtons.Length; i++)
            {
                var def = ConcealmentSystem.Definitions[i];
                bool active = def.kind == _system.SelectedCover;
                _coverImages[i].color = active
                    ? Color.Lerp(CoverColors[i], Color.white, 0.28f)
                    : CoverColors[i];
                _coverLabels[i].text =
                    (active ? "> " : "") + def.name.ToUpperInvariant() +
                    "  rating " +
                    ConcealmentSystem.RatingFor(def.kind,
                                                BestPackerLevel()) +
                    "%  biaya $" + def.costPerUnit + "/unit  harga x" +
                    def.priceMultiplier.ToString("F2");
            }
            if (_statsText != null)
            {
                int packers = CountPackers();
                _statsText.text =
                    "Cover aktif: " + selected.name + " (rating " +
                    rating + "%)  Packaging: " + packers +
                    (packers == 0 ? " — bangun PACKING!" : "") + "\n" +
                    "Checkpoint: lolos " + _system.ShipmentsPassed +
                    "x, disita " + _system.ShipmentsFailed + "x (" +
                    _system.GoodsSeized + " unit hilang)\n" +
                    "Tanpa samaran rating hanya " +
                    ConcealmentSystem.UnpackedRating + "%";
            }
            if (_lastEventText != null)
                _lastEventText.text = _system.LastEventText;
        }

        int CountPackers()
        {
            int n = 0;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
                foreach (var b in eco.Buildings)
                    if (b is PackagingAndConcealment && b.IsPlaced) n++;
            return n;
        }

        int BestPackerLevel()
        {
            int best = 1;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
                foreach (var b in eco.Buildings)
                    if (b is PackagingAndConcealment && b.IsPlaced)
                        best = Mathf.Max(best, b.Level);
            return best;
        }

        // ------------------------------------------------------ bangun UI
        void BuildToggle(Transform canvas)
        {
            ToggleRoot = new GameObject("TombolSamaran",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            Place(ToggleRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(8f, 124f), new Vector2(120f, 52f));
            ToggleRoot.GetComponent<Image>().color =
                new Color(0.16f, 0.40f, 0.22f, 0.95f);
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(TogglePanel);
            _toggleLabel = MakeText(ToggleRoot.transform, "LabelSamaran",
                "SAMARAN", 17, Color.white, TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelSamaran",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(16f, 178f), new Vector2(430f, 344f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.07f, 0.09f, 0.06f, 0.95f);
            var root = PanelRoot.transform;

            var title = MakeText(root, "JudulSamaran",
                "PENYAMARAN KOMODITAS LEGAL", 21,
                new Color(0.65f, 0.95f, 0.55f));
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(16f, -10f),
                  new Vector2(398f, 30f));

            var hint = MakeText(root, "PetunjukSamaran",
                "ProcessedGoods dikemas di PACKING sebelum checkpoint " +
                "Export Dock. Rating = peluang lolos inspeksi.", 16,
                new Color(0.85f, 0.85f, 0.80f));
            Place(hint.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(16f, -40f),
                  new Vector2(398f, 42f));

            for (int i = 0; i < 3; i++)
            {
                int index = i;
                var go = new GameObject("TombolCover" + i,
                    typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(root, false);
                Place(go.GetComponent<RectTransform>(),
                      new Vector2(0f, 1f), new Vector2(0f, 1f),
                      new Vector2(16f, -86f - i * 48f),
                      new Vector2(398f, 44f));
                _coverImages[i] = go.GetComponent<Image>();
                _coverImages[i].color = CoverColors[i];
                _coverButtons[i] = go.GetComponent<Button>();
                _coverButtons[i].onClick.AddListener(
                    () => PressCover(index));
                _coverLabels[i] = MakeText(go.transform, "LabelCover",
                    "", 17, Color.white, TextAnchor.MiddleLeft);
                Place(_coverLabels[i].rectTransform, new Vector2(0f, 0.5f),
                      new Vector2(0f, 0.5f), new Vector2(12f, 0f),
                      new Vector2(380f, 40f));
            }

            _statsText = MakeText(root, "StatistikSamaran", "", 15,
                new Color(0.90f, 0.95f, 0.85f));
            Place(_statsText.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(16f, -234f),
                  new Vector2(398f, 54f));

            _lastEventText = MakeText(root, "InspeksiTerakhir", "", 15,
                new Color(1f, 0.85f, 0.45f));
            Place(_lastEventText.rectTransform, new Vector2(0f, 0f),
                  new Vector2(0f, 0f), new Vector2(16f, 6f),
                  new Vector2(398f, 40f));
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
            text.color = color;
            text.alignment = anchor;
            text.text = content;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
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
