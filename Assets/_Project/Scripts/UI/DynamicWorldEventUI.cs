using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 32: banner peringatan peristiwa dunia + chip status
    /// + panel detail, dibangun dari kode seperti tahap lain.
    /// Banner besar muncul di tengah atas (di bawah bar kontrol
    /// waktu Tahap 31, HUD lama tidak digeser) setiap peristiwa
    /// mulai, dengan warna per jenis krisis dan tombol MENGERTI.
    /// Sesudah banner ditutup, chip status tetap tampil selama
    /// peristiwa aktif (efek + sisa hari) dan bisa diketuk untuk
    /// membuka panel detail: efek berlaku, sisa waktu, statistik
    /// peristiwa, dan penjelasan jadwal acak berikutnya. Refresh
    /// memakai waktu tak berskala agar tetap hidup saat pause.
    /// </summary>
    public class DynamicWorldEventUI : MonoBehaviour
    {
        public GameObject BannerRoot { get; private set; }
        public GameObject ChipRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsBannerVisible =>
            BannerRoot != null && BannerRoot.activeSelf;
        public bool IsChipVisible =>
            ChipRoot != null && ChipRoot.activeSelf;
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;

        DynamicWorldEventManager _system;
        Text _bannerTitle;
        Text _bannerBody;
        Image _bannerImage;
        Text _chipLabel;
        Image _chipImage;
        Text _panelBody;
        bool _built;
        bool _subscribed;
        float _refreshTimer;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _system = DynamicWorldEventManager.Instance;
            if (_system == null)
            {
                _system = FindFirstObjectByType
                    <DynamicWorldEventManager>();
                if (_system != null) _system.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "BannerPeristiwaDunia");
            DestroyOld(canvas.transform, "ChipPeristiwaDunia");
            DestroyOld(canvas.transform, "PanelPeristiwaDunia");
            BuildChip(canvas.transform);
            BuildBanner(canvas.transform);
            BuildPanel(canvas.transform);
            Subscribe();
            BannerRoot.SetActive(false);
            PanelRoot.SetActive(false);
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            if (_system == null)
                _system = DynamicWorldEventManager.Instance;
            if (_system == null) return;
            _system.OnWorldEventStarted += HandleStarted;
            _system.OnWorldEventChanged += Refresh;
            _subscribed = true;
        }

        void OnDestroy()
        {
            if (_system == null) return;
            _system.OnWorldEventStarted -= HandleStarted;
            _system.OnWorldEventChanged -= Refresh;
        }

        void Update()
        {
            if (Application.isPlaying)
                Tick(Time.unscaledDeltaTime);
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
        void HandleStarted(WorldEventKind kind)
        {
            ShowBanner();
            Refresh();
        }

        /// <summary>Tampilkan banner peringatan peristiwa aktif.</summary>
        public void ShowBanner()
        {
            if (BannerRoot == null || _system == null ||
                !_system.IsEventActive) return;
            BannerRoot.SetActive(true);
            BannerRoot.transform.SetAsLastSibling();
            Refresh();
        }

        public void CloseBanner()
        {
            if (BannerRoot != null) BannerRoot.SetActive(false);
            Refresh();
        }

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
                if (BannerRoot != null && BannerRoot.activeSelf)
                    BannerRoot.transform.SetAsLastSibling();
            }
            Refresh();
        }

        public void ClosePanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(false);
            Refresh();
        }

        static Color ColorOf(WorldEventKind kind) =>
            kind == WorldEventKind.BorderCrackdown
                ? new Color(0.62f, 0.14f, 0.10f, 0.97f) :
            kind == WorldEventKind.BlackMarketBoom
                ? new Color(0.10f, 0.45f, 0.18f, 0.97f) :
            kind == WorldEventKind.CorruptionScandal
                ? new Color(0.45f, 0.16f, 0.55f, 0.97f)
                : new Color(0.16f, 0.22f, 0.28f, 0.95f);

        // --------------------------------------------------------- isi
        public void Refresh()
        {
            if (!_built || _system == null) return;
            var kind = _system.ActiveEvent;
            bool active = _system.IsEventActive;
            string daysLeft = Mathf.CeilToInt(
                _system.EventDaysLeft).ToString();

            if (_bannerImage != null)
                _bannerImage.color = ColorOf(kind);
            if (_bannerTitle != null)
                _bannerTitle.text = active
                    ? "PERISTIWA DUNIA: " +
                      DynamicWorldEventManager.TitleOf(kind)
                    : "";
            if (_bannerBody != null)
                _bannerBody.text = active
                    ? DynamicWorldEventManager.SubtitleOf(kind) +
                      " — " +
                      DynamicWorldEventManager.EffectOf(kind) +
                      ". Berlaku " + daysLeft + " hari lagi."
                    : "";
            if (!active && BannerRoot != null)
                BannerRoot.SetActive(false);

            if (ChipRoot != null)
                ChipRoot.SetActive(active);
            if (_chipImage != null)
                _chipImage.color = ColorOf(kind);
            if (_chipLabel != null)
                _chipLabel.text = active
                    ? DynamicWorldEventManager.TitleOf(kind) +
                      " — " +
                      DynamicWorldEventManager.EffectOf(kind) +
                      " (" + daysLeft + " hari lagi)  [detail]"
                    : "";

            if (_panelBody != null)
            {
                var sb = new System.Text.StringBuilder();
                if (active)
                {
                    sb.Append(DynamicWorldEventManager.TitleOf(kind))
                      .Append(" (")
                      .Append(DynamicWorldEventManager
                                  .SubtitleOf(kind))
                      .Append(")\nEfek berlaku: ")
                      .Append(DynamicWorldEventManager.EffectOf(kind))
                      .Append(".\nSisa waktu: ")
                      .Append(_system.EventDaysLeft.ToString("F1"))
                      .Append(" hari game.\n");
                }
                else
                {
                    sb.Append("Tidak ada peristiwa aktif. Dunia ")
                      .Append("tenang.\n");
                }
                sb.Append("Peristiwa muncul tak terjadwal tiap ")
                  .Append(DynamicWorldEventManager
                              .MinDaysBetweenEvents)
                  .Append("-")
                  .Append(DynamicWorldEventManager
                              .MaxDaysBetweenEvents)
                  .Append(" hari, berlangsung ")
                  .Append(DynamicWorldEventManager
                              .EventDurationDays.ToString("F0"))
                  .Append(" hari, jenis sama tidak beruntun.\n");
                sb.Append("Sudah terjadi: ")
                  .Append(_system.TotalEventsTriggered)
                  .Append("x (crackdown ")
                  .Append(_system.CrackdownCount)
                  .Append("x, boom ")
                  .Append(_system.BoomCount)
                  .Append("x, skandal ")
                  .Append(_system.ScandalCount)
                  .Append("x).");
                _panelBody.text = sb.ToString();
            }
        }

        // ------------------------------------------------------ bangun UI
        void BuildBanner(Transform canvas)
        {
            BannerRoot = new GameObject("BannerPeristiwaDunia",
                typeof(RectTransform), typeof(Image));
            BannerRoot.transform.SetParent(canvas, false);
            // Di bawah bar kontrol waktu Tahap 31 (y -68, tinggi 56).
            Place(BannerRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                  new Vector2(0f, -132f), new Vector2(920f, 88f));
            _bannerImage = BannerRoot.GetComponent<Image>();

            _bannerTitle = MakeText(BannerRoot.transform,
                "JudulBannerPeristiwa", "", 26, Color.white);
            Place(_bannerTitle.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -8f),
                  new Vector2(740f, 36f));

            _bannerBody = MakeText(BannerRoot.transform,
                "IsiBannerPeristiwa", "", 19,
                new Color(1f, 0.95f, 0.85f));
            Place(_bannerBody.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -46f),
                  new Vector2(740f, 40f));

            var ok = MakeButton(BannerRoot.transform,
                "TombolMengertiPeristiwa", "MENGERTI",
                new Color(0.10f, 0.10f, 0.12f, 0.95f), 19);
            Place(ok.GetComponent<RectTransform>(),
                  new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                  new Vector2(-16f, 0f), new Vector2(150f, 54f));
            ok.onClick.AddListener(CloseBanner);
        }

        void BuildChip(Transform canvas)
        {
            ChipRoot = new GameObject("ChipPeristiwaDunia",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ChipRoot.transform.SetParent(canvas, false);
            Place(ChipRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                  new Vector2(0f, -132f), new Vector2(760f, 46f));
            _chipImage = ChipRoot.GetComponent<Image>();
            _chipLabel = MakeText(ChipRoot.transform,
                "LabelChipPeristiwa", "", 17, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_chipLabel.rectTransform);
            ChipRoot.GetComponent<Button>().onClick
                .AddListener(TogglePanel);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelPeristiwaDunia",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(70f, 46f), new Vector2(720f, 330f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.07f, 0.10f, 0.14f, 0.97f);
            var root = PanelRoot.transform;

            var title = MakeText(root, "JudulPanelPeristiwa",
                "PERISTIWA DUNIA & KRISIS DINAMIS", 23,
                new Color(1f, 0.85f, 0.40f));
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -12f),
                  new Vector2(676f, 38f));

            _panelBody = MakeText(root, "IsiPanelPeristiwa", "", 18,
                                  Color.white);
            _panelBody.alignment = TextAnchor.UpperLeft;
            Place(_panelBody.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -58f),
                  new Vector2(676f, 210f));

            var close = MakeButton(root, "TombolTutupPeristiwa",
                "TUTUP", new Color(0.35f, 0.35f, 0.38f), 17);
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(0f, 10f), new Vector2(300f, 42f));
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
