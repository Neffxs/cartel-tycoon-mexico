using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// TAHAP 49 UI: tombol KORAN di HUD membuka tab log
    /// riwayat kejadian bergaya surat kabar ("EL DIARIO
    /// DEL CARTEL"): headline kejadian terbaru, tab filter
    /// Transaksi / Raid / Pertempuran / Dunia, daftar
    /// kronologis (terbaru di atas) berisi hari, judul,
    /// isi berita, dan nominal. Kaki panel menampilkan
    /// statistik ObjectPoolManager (dibuat vs dipakai
    /// ulang = lonjakan GC yang dihindari). Chrome UI
    /// mengikuti bahasa Pengaturan Tahap 45.
    /// </summary>
    public class EventHistoryUI : MonoBehaviour
    {
        public GameObject NewspaperButtonRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public string TitleText =>
            _title != null ? _title.text : "";
        public string HeadlineText =>
            _headline != null ? _headline.text : "";
        public string FooterText =>
            _footer != null ? _footer.text : "";
        public int VisibleEntryCount => _visible.Count;
        public int SelectedCategory { get; private set; } = -1;

        Text _title;
        Text _headline;
        Text _footer;
        Text _buttonLabel;
        Transform _listContent;
        readonly List<EventHistorySystem.HistoryEntry> _visible =
            new List<EventHistorySystem.HistoryEntry>();
        readonly Button[] _tabButtons = new Button[5];
        readonly Text[] _tabLabels = new Text[5];
        int _lastSeenCount = -1;
        bool _built;
        // Optimasi: Refresh teks status cukup 4x/detik
        // (sebelumnya tiap frame); mulai penuh agar Tick
        // pertama perekam langsung menyegarkan.
        float _refreshAccum = 1f;

        static bool English =>
            GameSettingsManager.Instance != null &&
            GameSettingsManager.Instance.IsEnglish;

        void Awake() => Init(null);
        void Start() => Init(null);

        /// <summary>Bangun UI (idempoten; perekam manual).</summary>
        public void Init(Canvas canvas)
        {
            if (canvas == null)
                canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            var system = System();
            if (system != null) system.Init();
            var pool = ObjectPoolManager.Instance ??
                FindFirstObjectByType<ObjectPoolManager>();
            if (pool != null) pool.Init();
            if (_built) { Refresh(); return; }
            _built = true;
            DestroyOld(canvas.transform, "TombolKoran");
            DestroyOld(canvas.transform, "PanelKoran");
            BuildButton(canvas.transform);
            BuildPanel(canvas.transform);
            RebuildList();
            Refresh();
        }

        void Update()
        {
            if (Application.isPlaying && _built) Tick(Time.deltaTime);
        }

        /// <summary>Segarkan daftar bila ada berita baru.</summary>
        public void Tick(float deltaTime)
        {
            var system = System();
            if (system != null &&
                system.TotalRecorded != _lastSeenCount)
            {
                _lastSeenCount = system.TotalRecorded;
                RebuildList();
            }
            _refreshAccum += deltaTime;
            if (_refreshAccum < 0.25f) return;
            _refreshAccum = 0f;
            Refresh();
        }

        // -------------------------------------------------- tombol
        public void PressNewspaperButton()
        {
            if (IsPanelOpen) { ClosePanel(); return; }
            OpenPanel();
        }

        public void OpenPanel()
        {
            if (PanelRoot == null) return;
            PanelRoot.SetActive(true);
            PanelRoot.transform.SetAsLastSibling();
            var system = System();
            if (system != null)
            {
                system.NoteNewspaperOpened();
                SelectedCategory = system.LastCategoryFilter;
                _lastSeenCount = system.TotalRecorded;
            }
            RebuildList();
            Refresh();
        }

        public void ClosePanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(false);
            Refresh();
        }

        /// <summary>Filter tab: -1 semua, 0..3 kategori berita.</summary>
        public void PressCategory(int category)
        {
            SelectedCategory = Mathf.Clamp(category, -1, 3);
            var system = System();
            if (system != null)
                system.NoteCategoryFilter(SelectedCategory);
            RebuildList();
            Refresh();
        }

        void RebuildList()
        {
            var system = System();
            _visible.Clear();
            if (system != null)
            {
                var filtered = system.Filter(SelectedCategory);
                // Terbaru di atas (log tetap kronologis).
                for (int i = filtered.Count - 1; i >= 0; i--)
                    _visible.Add(filtered[i]);
            }
            if (_headline != null)
            {
                _headline.text = _visible.Count > 0
                    ? _visible[0].title.ToUpperInvariant()
                    : (English
                        ? "NO NEWS YET — THE CARTEL STAYS QUIET"
                        : "BELUM ADA BERITA — KARTEL MASIH TENANG");
            }
            if (_listContent == null) return;
            for (int i = _listContent.childCount - 1; i >= 0; i--)
            {
                var child = _listContent.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
            if (_visible.Count == 0)
            {
                var empty = MakeText(_listContent, "Kosong",
                    English
                        ? "Major transactions, raids and battles " +
                          "will be printed here."
                        : "Transaksi besar, raid, dan pertempuran " +
                          "akan dicetak di sini.",
                    21, new Color(0.30f, 0.27f, 0.22f),
                    TextAnchor.UpperLeft);
                empty.rectTransform.sizeDelta =
                    new Vector2(920f, 60f);
                return;
            }
            for (int i = 0; i < _visible.Count; i++)
            {
                var entry = _visible[i];
                var row = new GameObject("Berita" + i,
                    typeof(RectTransform), typeof(Image));
                row.transform.SetParent(_listContent, false);
                row.GetComponent<RectTransform>().sizeDelta =
                    new Vector2(920f, 86f);
                row.GetComponent<Image>().color =
                    CategoryColor(entry.category);
                string amount = entry.amount != 0
                    ? "   [" + (entry.amount > 0 ? "+" : "") +
                      EventHistorySystem.Money(entry.amount) + "]"
                    : "";
                var text = MakeText(row.transform, "Isi",
                    (English ? "Day " : "Hari ") + entry.day +
                    " • " + CategoryName(entry.category) +
                    " — " + entry.title + amount + "\n" +
                    entry.detail,
                    20, new Color(0.13f, 0.11f, 0.08f),
                    TextAnchor.UpperLeft);
                Stretch(text.rectTransform);
                text.rectTransform.offsetMin =
                    new Vector2(14f, 6f);
                text.rectTransform.offsetMax =
                    new Vector2(-14f, -6f);
                text.horizontalOverflow =
                    HorizontalWrapMode.Wrap;
            }
        }

        public void Refresh()
        {
            if (!_built) return;
            bool en = English;
            if (_buttonLabel != null)
                _buttonLabel.text = en ? "📰 NEWS" : "📰 KORAN";
            if (_title != null)
                _title.text = en
                    ? "EL DIARIO DEL CARTEL — EVENT HISTORY"
                    : "EL DIARIO DEL CARTEL — RIWAYAT KEJADIAN";
            string[] tabs = en
                ? new[] { "ALL", "TRANSACTIONS", "RAIDS",
                          "BATTLES", "WORLD" }
                : new[] { "SEMUA", "TRANSAKSI", "RAID",
                          "PERTEMPURAN", "DUNIA" };
            for (int i = 0; i < 5; i++)
            {
                if (_tabLabels[i] != null)
                    _tabLabels[i].text = tabs[i];
                if (_tabButtons[i] != null)
                {
                    var img = _tabButtons[i].GetComponent<Image>();
                    bool active = SelectedCategory == i - 1;
                    img.color = active
                        ? new Color(0.55f, 0.16f, 0.10f, 1f)
                        : new Color(0.35f, 0.31f, 0.25f, 1f);
                }
            }
            RefreshFooter();
        }

        void RefreshFooter()
        {
            if (_footer == null) return;
            var system = System();
            var pool = ObjectPoolManager.Instance ??
                FindFirstObjectByType<ObjectPoolManager>();
            bool en = English;
            _footer.text =
                (en ? "Stories: " : "Berita: ") +
                _visible.Count + "/" +
                (system != null ? system.Entries.Count : 0) +
                (en ? "  •  Pool created: " : "  •  Pool dibuat: ") +
                (pool != null ? pool.TotalCreated : 0) +
                (en ? "  •  Reused (zero-GC): "
                    : "  •  Dipakai ulang (zero-GC): ") +
                (pool != null ? pool.TotalReused : 0) +
                (en ? "  •  Active now: " : "  •  Aktif kini: ") +
                (pool != null ? pool.TotalActive : 0);
        }

        static EventHistorySystem System() =>
            EventHistorySystem.Instance ??
            FindFirstObjectByType<EventHistorySystem>();

        static string CategoryName(int category) =>
            category switch
            {
                0 => English ? "TRANSACTION" : "TRANSAKSI",
                1 => "RAID",
                2 => English ? "BATTLE" : "PERTEMPURAN",
                _ => English ? "WORLD" : "DUNIA",
            };

        static Color CategoryColor(int category) =>
            category switch
            {
                0 => new Color(0.86f, 0.92f, 0.82f, 1f),
                1 => new Color(0.95f, 0.84f, 0.80f, 1f),
                2 => new Color(0.96f, 0.88f, 0.74f, 1f),
                _ => new Color(0.84f, 0.88f, 0.95f, 1f),
            };

        // -------------------------------------------------- bangun UI
        void BuildButton(Transform canvas)
        {
            var button = MakeButton(canvas, "TombolKoran",
                "📰 KORAN", 24,
                new Color(0.48f, 0.42f, 0.30f, 0.97f));
            NewspaperButtonRoot = button.gameObject;
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-24f, 162f);
            rect.sizeDelta = new Vector2(205f, 56f);
            _buttonLabel = button.GetComponentInChildren<Text>();
            button.onClick.AddListener(PressNewspaperButton);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelKoran",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            var rect = PanelRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax =
                new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(1040f, 630f);
            // Kertas koran krem.
            PanelRoot.GetComponent<Image>().color =
                new Color(0.94f, 0.91f, 0.83f, 0.99f);

            _title = MakeText(PanelRoot.transform, "Judul",
                "EL DIARIO DEL CARTEL — RIWAYAT KEJADIAN", 29,
                new Color(0.12f, 0.10f, 0.08f),
                TextAnchor.MiddleLeft);
            Place(_title.rectTransform, new Vector2(28f, -16f),
                  new Vector2(900f, 42f), new Vector2(0f, 1f));

            var close = MakeButton(PanelRoot.transform,
                "TombolTutupKoran", "✕", 26,
                new Color(0.55f, 0.14f, 0.10f, 1f));
            var closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = closeRect.anchorMax =
                new Vector2(1f, 1f);
            closeRect.pivot = new Vector2(1f, 1f);
            closeRect.anchoredPosition = new Vector2(-20f, -16f);
            closeRect.sizeDelta = new Vector2(56f, 48f);
            close.onClick.AddListener(ClosePanel);

            _headline = MakeText(PanelRoot.transform, "Headline",
                "", 27, new Color(0.55f, 0.12f, 0.08f),
                TextAnchor.MiddleLeft);
            Place(_headline.rectTransform,
                  new Vector2(28f, -62f),
                  new Vector2(984f, 40f), new Vector2(0f, 1f));

            for (int i = 0; i < 5; i++)
            {
                int captured = i - 1;
                var button = MakeButton(PanelRoot.transform,
                    "TabKoran" + i, "", 19,
                    new Color(0.35f, 0.31f, 0.25f, 1f));
                var brect = button.GetComponent<RectTransform>();
                brect.anchorMin = brect.anchorMax =
                    new Vector2(0f, 1f);
                brect.pivot = new Vector2(0f, 1f);
                brect.anchoredPosition =
                    new Vector2(28f + i * 198f, -110f);
                brect.sizeDelta = new Vector2(188f, 46f);
                _tabButtons[i] = button;
                _tabLabels[i] =
                    button.GetComponentInChildren<Text>();
                button.onClick.AddListener(
                    () => PressCategory(captured));
            }

            var scrollGo = new GameObject("DaftarKoran",
                typeof(RectTransform), typeof(Image),
                typeof(ScrollRect));
            scrollGo.transform.SetParent(PanelRoot.transform, false);
            var scrollRect = scrollGo.GetComponent<RectTransform>();
            scrollRect.anchorMin = scrollRect.anchorMax =
                new Vector2(0f, 1f);
            scrollRect.pivot = new Vector2(0f, 1f);
            scrollRect.anchoredPosition = new Vector2(28f, -168f);
            scrollRect.sizeDelta = new Vector2(984f, 392f);
            scrollGo.GetComponent<Image>().color =
                new Color(0.89f, 0.86f, 0.77f, 1f);

            var viewport = new GameObject("Viewport",
                typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(scrollGo.transform, false);
            Stretch(viewport.GetComponent<RectTransform>());
            viewport.GetComponent<Image>().color = Color.white;
            viewport.GetComponent<Mask>().showMaskGraphic = false;

            var content = new GameObject("Content",
                typeof(RectTransform),
                typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            var contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            contentRect.sizeDelta = Vector2.zero;
            var layout = content.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 6f;
            layout.padding = new RectOffset(6, 6, 6, 6);
            layout.childControlWidth = true;
            layout.childControlHeight = false;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>()
                .verticalFit =
                ContentSizeFitter.FitMode.PreferredSize;
            _listContent = content.transform;

            _footer = MakeText(PanelRoot.transform, "KakiKoran",
                "", 19, new Color(0.25f, 0.22f, 0.17f),
                TextAnchor.MiddleLeft);
            Place(_footer.rectTransform, new Vector2(28f, 16f),
                  new Vector2(984f, 36f), new Vector2(0f, 0f));

            PanelRoot.SetActive(false);
        }

        // -------------------------------------------------- util
        static void DestroyOld(Transform canvas, string name)
        {
            var old = canvas.Find(name);
            if (old == null) return;
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }

        static void Place(RectTransform rect, Vector2 pos,
                          Vector2 size, Vector2 anchor)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static Text MakeText(Transform parent, string name,
                             string text, int fontSize, Color color,
                             TextAnchor alignment)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = text;
            t.font = Resources.GetBuiltinResource<Font>(
                "LegacyRuntime.ttf");
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.alignment = alignment;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static Button MakeButton(Transform parent, string name,
                                 string label, int fontSize,
                                 Color color)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            var text = MakeText(go.transform, "Label", label,
                                fontSize, Color.white,
                                TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
            return go.GetComponent<Button>();
        }
    }
}
