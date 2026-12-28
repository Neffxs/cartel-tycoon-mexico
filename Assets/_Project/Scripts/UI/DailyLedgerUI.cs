using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 23: tombol LEDGER di kiri bawah (di atas POS JAGA) +
    /// popup Laporan Keuangan Harian yang bisa diciutkan
    /// (collapsible). Popup muncul otomatis di akhir tiap hari game
    /// (DailyLedgerManager.OnDayEnded) menampilkan ringkasan hari
    /// yang baru ditutup: pendapatan kotor, hasil cuci, suap, gaji,
    /// pengeluaran lain, dan laba bersih. Dibuka manual lewat tombol
    /// LEDGER menampilkan buku hari berjalan yang masih terisi.
    /// HUD lama tidak diubah; UI dibangun dari kode seperti UI
    /// tahap lain.
    /// </summary>
    public class DailyLedgerUI : MonoBehaviour
    {
        public GameObject ToggleRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        /// <summary>Popup sedang diciutkan (hanya judul + laba bersih).</summary>
        public bool IsCollapsed { get; private set; }
        /// <summary>Popup menampilkan hari yang sudah ditutup (akhir hari).</summary>
        public bool ShowingClosedDay { get; private set; }

        DailyLedgerManager _ledger;
        Text _toggleLabel;
        Text _title;
        Text _body;
        Text _collapseLabel;
        RectTransform _panelRect;
        bool _built;
        bool _subscribed;
        float _refreshTimer;

        const float ExpandedHeight = 430f;
        const float CollapsedHeight = 150f;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _ledger = DailyLedgerManager.Instance;
            if (_ledger == null)
            {
                _ledger = FindFirstObjectByType<DailyLedgerManager>();
                if (_ledger != null) _ledger.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "TombolLedger");
            DestroyOld(canvas.transform, "PanelLedger");
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            Subscribe();
            PanelRoot.SetActive(false);
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            if (_ledger == null)
                _ledger = DailyLedgerManager.Instance;
            if (_ledger != null)
            {
                _ledger.OnLedgerChanged += Refresh;
                _ledger.OnDayEnded += HandleDayEnded;
            }
            _subscribed = _ledger != null;
        }

        void OnDestroy()
        {
            if (_ledger == null) return;
            _ledger.OnLedgerChanged -= Refresh;
            _ledger.OnDayEnded -= HandleDayEnded;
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

        void HandleDayEnded(DailyLedgerManager.DayTotals closed)
        {
            // Akhir hari: popup ringkasan muncul otomatis, terbuka penuh.
            ShowingClosedDay = true;
            SetCollapsed(false);
            if (PanelRoot != null)
            {
                PanelRoot.SetActive(true);
                PanelRoot.transform.SetAsLastSibling();
            }
            Refresh();
        }

        // ------------------------------------------------------ interaksi
        public void TogglePanel()
        {
            if (PanelRoot == null) return;
            if (PanelRoot.activeSelf) ClosePanel();
            else OpenPanel();
        }

        /// <summary>Buka manual: tampilkan buku hari berjalan.</summary>
        public void OpenPanel()
        {
            ShowingClosedDay = false;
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

        /// <summary>Ciutkan/bentangkan isi popup (collapsible).</summary>
        public void PressCollapseToggle() => SetCollapsed(!IsCollapsed);

        public void SetCollapsed(bool collapsed)
        {
            IsCollapsed = collapsed;
            if (_panelRect != null)
                _panelRect.sizeDelta = new Vector2(
                    _panelRect.sizeDelta.x,
                    collapsed ? CollapsedHeight : ExpandedHeight);
            if (_body != null) _body.gameObject.SetActive(!collapsed);
            if (_collapseLabel != null)
                _collapseLabel.text = collapsed ? "BENTANGKAN" : "CIUTKAN";
            Refresh();
        }

        // ------------------------------------------------------ refresh
        public void Refresh()
        {
            if (!_built) return;
            if (_ledger == null)
                _ledger = DailyLedgerManager.Instance;
            if (_ledger == null) return;

            var shown = ShowingClosedDay && _ledger.LastDay != null
                ? _ledger.LastDay : _ledger.Current;
            if (_toggleLabel != null)
                _toggleLabel.text = "LEDGER H" + _ledger.CurrentDay +
                    " " + _ledger.PhaseName;
            if (_title != null)
                _title.text = ShowingClosedDay && _ledger.LastDay != null
                    ? "LAPORAN KEUANGAN — HARI " + shown.day + " SELESAI"
                    : "LAPORAN KEUANGAN — HARI " + shown.day +
                      " (" + _ledger.PhaseName + ", tutup " +
                      Mathf.CeilToInt(_ledger.SecondsToDayEnd) + " dtk)";
            if (_body != null)
                _body.text =
                    "Pendapatan kotor      $" +
                        shown.GrossRevenue.ToString("N0") + "\n" +
                    "  Ekspor (DirtyCash)  $" +
                        shown.exportRevenue.ToString("N0") + "\n" +
                    "  Bisnis legal        $" +
                        shown.legalRevenue.ToString("N0") + "\n" +
                    "  Lain-lain           $" +
                        shown.otherIncome.ToString("N0") + "\n" +
                    "Uang dicuci           $" +
                        shown.laundered.ToString("N0") + "\n" +
                    "Suap                  -$" +
                        shown.bribes.ToString("N0") + "\n" +
                    "Gaji letnan/penjaga   -$" +
                        shown.salaries.ToString("N0") + "\n" +
                    "Pengeluaran lain      -$" +
                        shown.otherExpenses.ToString("N0") + "\n" +
                    "LABA BERSIH           " +
                        (shown.NetProfit < 0 ? "-$" : "$") +
                        Mathf.Abs(shown.NetProfit).ToString("N0") +
                    (ShowingClosedDay
                        ? "\nHari " + _ledger.CurrentDay +
                          " dimulai — buku baru kosong."
                        : "\nLaba = dicuci + legal + lain-lain" +
                          " - suap - gaji - lain.");
            if (IsCollapsed && _title != null)
                _title.text += "  |  Laba " +
                    (shown.NetProfit < 0 ? "-$" : "$") +
                    Mathf.Abs(shown.NetProfit).ToString("N0");
        }

        // ------------------------------------------------------ bangun UI
        void BuildToggle(Transform canvas)
        {
            ToggleRoot = new GameObject("TombolLedger",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            Place(ToggleRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(8f, 244f), new Vector2(150f, 52f));
            ToggleRoot.GetComponent<Image>().color =
                new Color(0.42f, 0.32f, 0.10f, 0.95f);
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(TogglePanel);
            _toggleLabel = MakeText(ToggleRoot.transform,
                "LabelLedger", "LEDGER", 17, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelLedger",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            _panelRect = PanelRoot.GetComponent<RectTransform>();
            Place(_panelRect, new Vector2(0.5f, 0f),
                  new Vector2(0.5f, 0f), new Vector2(60f, 190f),
                  new Vector2(640f, ExpandedHeight));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.07f, 0.06f, 0.03f, 0.97f);
            var root = PanelRoot.transform;

            _title = MakeText(root, "JudulLedger",
                "LAPORAN KEUANGAN HARIAN", 21,
                new Color(1f, 0.85f, 0.45f));
            Place(_title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -12f),
                  new Vector2(500f, 62f));

            _body = MakeText(root, "IsiLedger", "", 19, Color.white);
            Place(_body.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -82f),
                  new Vector2(596f, 270f));

            var collapse = MakeButton(root, "TombolCiutLedger",
                "CIUTKAN", new Color(0.45f, 0.34f, 0.12f));
            Place(collapse.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 16f), new Vector2(260f, 52f));
            _collapseLabel = collapse.GetComponentInChildren<Text>();
            collapse.onClick.AddListener(PressCollapseToggle);

            var close = MakeButton(root, "TombolTutupLedger",
                "TUTUP", new Color(0.65f, 0.16f, 0.16f));
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 16f), new Vector2(260f, 52f));
            close.onClick.AddListener(ClosePanel);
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
                                 string label, Color color)
        {
            var go = new GameObject(name,
                typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            var text = MakeText(go.transform, "Label", label, 20,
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
