using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// TAHAP 48 UI: tombol CODEX di HUD membuka ensiklopedia
    /// Cartel Codex yang bisa dicari (kolom pencarian +
    /// filter kategori Bangunan / Penyelundupan / Teror /
    /// Letnan, daftar entri bergulir, panel detail), plus
    /// banner aksi merah di atas-tengah yang muncul saat
    /// raid/serangan rival/penyergapan aktif dan bisa
    /// DIKETUK untuk menerbangkan kamera ke lokasi kejadian
    /// (banner lama raid/rival/pos juga bisa diketuk lewat
    /// ActionCameraCodexSystem). Chrome UI mengikuti bahasa
    /// Pengaturan Tahap 45 (Indonesia/English).
    /// </summary>
    public class CartelCodexUI : MonoBehaviour
    {
        public GameObject CodexButtonRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public GameObject AlertBannerRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public bool IsAlertVisible =>
            AlertBannerRoot != null && AlertBannerRoot.activeSelf;
        public string AlertText =>
            _alertLabel != null ? _alertLabel.text : "";
        public string TitleText =>
            _title != null ? _title.text : "";
        public string DetailText =>
            _detail != null ? _detail.text : "";
        public string DetailTitle =>
            _detailTitle != null ? _detailTitle.text : "";
        public int VisibleEntryCount => _filtered.Count;
        public int SelectedCategory { get; private set; } = -1;
        public string SearchText { get; private set; } = "";

        Text _title;
        Text _alertLabel;
        Text _detailTitle;
        Text _detail;
        Text _footer;
        Text _codexButtonLabel;
        InputField _search;
        Transform _listContent;
        readonly List<ActionCameraCodexSystem.CodexEntry>
            _filtered =
                new List<ActionCameraCodexSystem.CodexEntry>();
        readonly Button[] _categoryButtons = new Button[5];
        readonly Text[] _categoryLabels = new Text[5];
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
            var system = ActionCameraCodexSystem.Instance ??
                FindFirstObjectByType<ActionCameraCodexSystem>();
            if (system != null) system.Init();
            if (_built) { Refresh(); return; }
            _built = true;
            DestroyOld(canvas.transform, "TombolCodex");
            DestroyOld(canvas.transform, "PanelCodex");
            DestroyOld(canvas.transform, "BannerAksiKamera");
            BuildCodexButton(canvas.transform);
            BuildAlertBanner(canvas.transform);
            BuildPanel(canvas.transform);
            RebuildList(selectFirst: true);
            Refresh();
        }

        void Update()
        {
            if (Application.isPlaying && _built) Tick(Time.deltaTime);
        }

        /// <summary>Perbarui banner aksi + bahasa (perekam manual).</summary>
        public void Tick(float deltaTime)
        {
            _refreshAccum += deltaTime;
            if (_refreshAccum < 0.25f) return;
            _refreshAccum = 0f;
            Refresh();
        }

        // -------------------------------------------------- tombol
        public void PressCodexButton()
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
                system.NoteCodexOpened();
                // Pulihkan pencarian/kategori terakhir (save).
                if (system.LastSearch != SearchText ||
                    system.LastCategory != SelectedCategory)
                {
                    SearchText = system.LastSearch;
                    SelectedCategory = system.LastCategory;
                    if (_search != null) _search.text = SearchText;
                    RebuildList(selectFirst: true);
                }
            }
            RebuildList(selectFirst: _filtered.Count == 0);
            Refresh();
        }

        public void ClosePanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(false);
            Refresh();
        }

        /// <summary>Filter kategori: -1 semua, 0..3 CodexCategory.</summary>
        public void PressCategory(int category)
        {
            SelectedCategory = Mathf.Clamp(category, -1, 3);
            var system = System();
            if (system != null)
                system.NoteSearch(SearchText, SelectedCategory);
            RebuildList(selectFirst: true);
            Refresh();
        }

        /// <summary>Atur teks pencarian (kolom + filter langsung).</summary>
        public void SetSearchText(string query)
        {
            SearchText = query ?? "";
            if (_search != null && _search.text != SearchText)
                _search.text = SearchText;
            var system = System();
            if (system != null)
                system.NoteSearch(SearchText, SelectedCategory);
            RebuildList(selectFirst: true);
            Refresh();
        }

        /// <summary>Pilih entri ke-i dari daftar terfilter.</summary>
        public bool PressEntry(int index)
        {
            if (index < 0 || index >= _filtered.Count) return false;
            SelectEntry(_filtered[index]);
            return true;
        }

        /// <summary>Ketuk banner aksi: kamera ke lokasi kejadian.</summary>
        public bool PressAlertBanner()
        {
            var system = System();
            bool ok = system != null && system.TapAlert();
            Refresh();
            return ok;
        }

        void SelectEntry(ActionCameraCodexSystem.CodexEntry entry,
                         bool countRead = true)
        {
            if (entry == null) return;
            if (_detailTitle != null) _detailTitle.text = entry.title;
            if (_detail != null) _detail.text = entry.body;
            var system = System();
            if (system != null && countRead)
                system.NoteEntryRead(entry);
            RefreshFooter();
        }

        void RebuildList(bool selectFirst)
        {
            var system = System();
            _filtered.Clear();
            if (system != null)
                _filtered.AddRange(
                    system.Search(SearchText, SelectedCategory));
            if (_listContent != null)
            {
                for (int i = _listContent.childCount - 1; i >= 0; i--)
                {
                    var child = _listContent.GetChild(i).gameObject;
                    if (Application.isPlaying) Destroy(child);
                    else DestroyImmediate(child);
                }
                for (int i = 0; i < _filtered.Count; i++)
                {
                    int captured = i;
                    var entry = _filtered[i];
                    var button = MakeButton(_listContent,
                        "Entri" + i, entry.title, 20,
                        CategoryColor(entry.category));
                    var rect = button.GetComponent<RectTransform>();
                    rect.sizeDelta = new Vector2(392f, 46f);
                    var label = button.GetComponentInChildren<Text>();
                    label.alignment = TextAnchor.MiddleLeft;
                    label.rectTransform.offsetMin =
                        new Vector2(12f, 0f);
                    button.onClick.AddListener(
                        () => PressEntry(captured));
                }
            }
            if (selectFirst && _filtered.Count > 0)
                SelectEntry(_filtered[0], countRead: false);
            else if (_filtered.Count == 0)
            {
                if (_detailTitle != null)
                    _detailTitle.text = English
                        ? "No entries found" : "Tidak ada entri";
                if (_detail != null)
                    _detail.text = English
                        ? "Try another keyword or category."
                        : "Coba kata kunci atau kategori lain.";
            }
            RefreshFooter();
        }

        public void Refresh()
        {
            if (!_built) return;
            bool en = English;
            if (_codexButtonLabel != null)
                _codexButtonLabel.text = en
                    ? "📖 CODEX" : "📖 CODEX";
            if (_title != null)
                _title.text = en
                    ? "CARTEL CODEX — ENCYCLOPEDIA"
                    : "CARTEL CODEX — ENSIKLOPEDIA";
            string[] cats = en
                ? new[] { "ALL", "BUILDINGS", "SMUGGLING",
                          "TERROR", "LIEUTENANTS" }
                : new[] { "SEMUA", "BANGUNAN", "SELUNDUP",
                          "TEROR", "LETNAN" };
            for (int i = 0; i < 5; i++)
            {
                if (_categoryLabels[i] != null)
                    _categoryLabels[i].text = cats[i];
                if (_categoryButtons[i] != null)
                {
                    var img = _categoryButtons[i]
                        .GetComponent<Image>();
                    bool active = SelectedCategory == i - 1;
                    img.color = active
                        ? new Color(0.85f, 0.55f, 0.10f, 1f)
                        : new Color(0.20f, 0.24f, 0.22f, 1f);
                }
            }
            // Banner aksi mengikuti peringatan aktif.
            var system = System();
            var alert = system != null
                ? system.CurrentAlert()
                : new ActionCameraCodexSystem.ActiveAlert();
            if (AlertBannerRoot != null &&
                AlertBannerRoot.activeSelf != alert.valid)
                AlertBannerRoot.SetActive(alert.valid);
            if (alert.valid && _alertLabel != null)
                _alertLabel.text = "⚠ " + alert.title +
                    (en ? "  —  TAP TO FLY THERE"
                        : "  —  KETUK KE LOKASI");
            RefreshFooter();
        }

        void RefreshFooter()
        {
            if (_footer == null) return;
            var system = System();
            if (system == null) return;
            _footer.text = (English
                ? "Entries shown: " : "Entri tampil: ") +
                _filtered.Count + "/" + system.Entries.Count +
                (English ? "  •  Banner taps: "
                         : "  •  Ketuk banner: ") +
                system.BannerTaps +
                (English ? "  •  Camera flights: "
                         : "  •  Terbang kamera: ") +
                system.CameraFlights +
                (English ? "  •  Searches: "
                         : "  •  Pencarian: ") +
                system.CodexSearches;
        }

        static ActionCameraCodexSystem System() =>
            ActionCameraCodexSystem.Instance ??
            FindFirstObjectByType<ActionCameraCodexSystem>();

        static Color CategoryColor(CodexCategory category) =>
            category switch
            {
                CodexCategory.Buildings =>
                    new Color(0.16f, 0.34f, 0.20f, 1f),
                CodexCategory.Smuggling =>
                    new Color(0.14f, 0.30f, 0.42f, 1f),
                CodexCategory.Terror =>
                    new Color(0.45f, 0.16f, 0.12f, 1f),
                _ => new Color(0.38f, 0.26f, 0.48f, 1f),
            };

        // -------------------------------------------------- bangun UI
        void BuildCodexButton(Transform canvas)
        {
            var button = MakeButton(canvas, "TombolCodex",
                "📖 CODEX", 24,
                new Color(0.42f, 0.30f, 0.10f, 0.97f));
            CodexButtonRoot = button.gameObject;
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            rect.anchoredPosition = new Vector2(-24f, 96f);
            rect.sizeDelta = new Vector2(205f, 56f);
            _codexButtonLabel =
                button.GetComponentInChildren<Text>();
            button.onClick.AddListener(PressCodexButton);
        }

        void BuildAlertBanner(Transform canvas)
        {
            var button = MakeButton(canvas, "BannerAksiKamera",
                "", 23, new Color(0.62f, 0.10f, 0.06f, 0.97f));
            AlertBannerRoot = button.gameObject;
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -238f);
            rect.sizeDelta = new Vector2(800f, 54f);
            _alertLabel = button.GetComponentInChildren<Text>();
            button.onClick.AddListener(() => PressAlertBanner());
            AlertBannerRoot.SetActive(false);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelCodex",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            var rect = PanelRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = Vector2.zero;
            rect.sizeDelta = new Vector2(1040f, 630f);
            PanelRoot.GetComponent<Image>().color =
                new Color(0.07f, 0.09f, 0.08f, 0.98f);

            _title = MakeText(PanelRoot.transform, "Judul",
                "CARTEL CODEX — ENSIKLOPEDIA", 30,
                new Color(1f, 0.82f, 0.35f),
                TextAnchor.MiddleLeft);
            Place(_title.rectTransform, new Vector2(28f, -18f),
                  new Vector2(760f, 44f), new Vector2(0f, 1f));

            var close = MakeButton(PanelRoot.transform,
                "TombolTutupCodex", "✕", 26,
                new Color(0.55f, 0.14f, 0.10f, 1f));
            var closeRect = close.GetComponent<RectTransform>();
            closeRect.anchorMin = closeRect.anchorMax =
                new Vector2(1f, 1f);
            closeRect.pivot = new Vector2(1f, 1f);
            closeRect.anchoredPosition = new Vector2(-20f, -16f);
            closeRect.sizeDelta = new Vector2(56f, 48f);
            close.onClick.AddListener(ClosePanel);

            // Kolom pencarian.
            var searchGo = new GameObject("CariCodex",
                typeof(RectTransform), typeof(Image),
                typeof(InputField));
            searchGo.transform.SetParent(PanelRoot.transform, false);
            var searchRect = searchGo.GetComponent<RectTransform>();
            searchRect.anchorMin = searchRect.anchorMax =
                new Vector2(0f, 1f);
            searchRect.pivot = new Vector2(0f, 1f);
            searchRect.anchoredPosition = new Vector2(28f, -72f);
            searchRect.sizeDelta = new Vector2(560f, 50f);
            searchGo.GetComponent<Image>().color =
                new Color(0.92f, 0.90f, 0.82f, 1f);
            var searchText = MakeText(searchGo.transform, "Text",
                "", 23, new Color(0.08f, 0.08f, 0.08f),
                TextAnchor.MiddleLeft);
            Stretch(searchText.rectTransform);
            searchText.rectTransform.offsetMin =
                new Vector2(14f, 0f);
            var placeholder = MakeText(searchGo.transform,
                "Placeholder",
                "Cari: laundromat, sergapan, bintang, hantu…",
                20, new Color(0.45f, 0.43f, 0.38f),
                TextAnchor.MiddleLeft);
            Stretch(placeholder.rectTransform);
            placeholder.rectTransform.offsetMin =
                new Vector2(14f, 0f);
            _search = searchGo.GetComponent<InputField>();
            _search.textComponent = searchText;
            _search.placeholder = placeholder;
            _search.characterLimit = 40;
            _search.onValueChanged.AddListener(value =>
            {
                if (value != SearchText) SetSearchText(value);
            });

            // Tombol kategori.
            for (int i = 0; i < 5; i++)
            {
                int captured = i - 1;
                var button = MakeButton(PanelRoot.transform,
                    "KategoriCodex" + i, "", 19,
                    new Color(0.20f, 0.24f, 0.22f, 1f));
                var brect = button.GetComponent<RectTransform>();
                brect.anchorMin = brect.anchorMax =
                    new Vector2(0f, 1f);
                brect.pivot = new Vector2(0f, 1f);
                brect.anchoredPosition =
                    new Vector2(28f + i * 198f, -134f);
                brect.sizeDelta = new Vector2(188f, 46f);
                _categoryButtons[i] = button;
                _categoryLabels[i] =
                    button.GetComponentInChildren<Text>();
                button.onClick.AddListener(
                    () => PressCategory(captured));
            }

            // Daftar entri bergulir (kiri).
            var scrollGo = new GameObject("DaftarCodex",
                typeof(RectTransform), typeof(Image),
                typeof(ScrollRect));
            scrollGo.transform.SetParent(PanelRoot.transform, false);
            var scrollRect = scrollGo.GetComponent<RectTransform>();
            scrollRect.anchorMin = scrollRect.anchorMax =
                new Vector2(0f, 1f);
            scrollRect.pivot = new Vector2(0f, 1f);
            scrollRect.anchoredPosition = new Vector2(28f, -192f);
            scrollRect.sizeDelta = new Vector2(404f, 372f);
            scrollGo.GetComponent<Image>().color =
                new Color(0.12f, 0.14f, 0.13f, 1f);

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

            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.content = contentRect;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            // Detail entri (kanan).
            _detailTitle = MakeText(PanelRoot.transform,
                "JudulDetail", "", 27,
                new Color(1f, 0.88f, 0.50f),
                TextAnchor.UpperLeft);
            Place(_detailTitle.rectTransform,
                  new Vector2(456f, -192f),
                  new Vector2(556f, 40f), new Vector2(0f, 1f));
            _detail = MakeText(PanelRoot.transform, "IsiDetail",
                "", 22, Color.white, TextAnchor.UpperLeft);
            _detail.horizontalOverflow =
                HorizontalWrapMode.Wrap;
            _detail.verticalOverflow = VerticalWrapMode.Overflow;
            Place(_detail.rectTransform,
                  new Vector2(456f, -240f),
                  new Vector2(556f, 324f), new Vector2(0f, 1f));

            _footer = MakeText(PanelRoot.transform, "KakiCodex",
                "", 19, new Color(0.75f, 0.85f, 0.78f),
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
