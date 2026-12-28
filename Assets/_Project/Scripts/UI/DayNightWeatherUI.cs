using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 33: chip jam &amp; cuaca + banner badai pasir +
    /// panel detail, dibangun dari kode seperti tahap lain.
    /// Chip di kiri atas (di bawah bar HUD, tidak menimpa chip
    /// peristiwa Tahap 32 di tengah) selalu menampilkan jam game,
    /// fase hari (PAGI/SIANG PANAS/SENJA/MALAM), dan cuaca;
    /// diketuk membuka panel siklus siang-malam &amp; badai pasir.
    /// Banner peringatan muncul di tengah saat badai pasir mulai
    /// (di bawah banner peristiwa Tahap 32). Refresh memakai
    /// waktu tak berskala agar jam tetap terbaca saat pause.
    /// </summary>
    public class DayNightWeatherUI : MonoBehaviour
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

        DayNightCycleManager _system;
        Text _bannerBody;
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
            _system = DayNightCycleManager.Instance;
            if (_system == null)
            {
                _system = FindFirstObjectByType<DayNightCycleManager>();
                if (_system != null) _system.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "BannerBadaiPasir");
            DestroyOld(canvas.transform, "ChipJamCuaca");
            DestroyOld(canvas.transform, "PanelSiangMalam");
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
                _system = DayNightCycleManager.Instance;
            if (_system == null) return;
            _system.OnSandstormStarted += HandleStarted;
            _system.OnWeatherChanged += Refresh;
            _subscribed = true;
        }

        void OnDestroy()
        {
            if (_system == null) return;
            _system.OnSandstormStarted -= HandleStarted;
            _system.OnWeatherChanged -= Refresh;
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
            if (_refreshTimer >= 0.25f)
            {
                _refreshTimer = 0f;
                Refresh();
            }
        }

        // ------------------------------------------------------ interaksi
        void HandleStarted()
        {
            ShowBanner();
            Refresh();
        }

        /// <summary>Tampilkan banner peringatan badai pasir.</summary>
        public void ShowBanner()
        {
            if (BannerRoot == null || _system == null ||
                !_system.SandstormActive) return;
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

        static Color ChipColorOf(DayNightCycleManager system) =>
            system.SandstormActive
                ? new Color(0.62f, 0.38f, 0.12f, 0.97f) :
            system.Phase == DayPhase.Morning
                ? new Color(0.16f, 0.42f, 0.55f, 0.92f) :
            system.Phase == DayPhase.HotAfternoon
                ? new Color(0.72f, 0.45f, 0.10f, 0.92f) :
            system.Phase == DayPhase.Dusk
                ? new Color(0.62f, 0.28f, 0.30f, 0.92f)
                : new Color(0.10f, 0.14f, 0.32f, 0.94f);

        // --------------------------------------------------------- isi
        public void Refresh()
        {
            if (!_built || _system == null) return;
            bool storm = _system.SandstormActive;

            if (_bannerBody != null)
                _bannerBody.text = storm
                    ? "Kendaraan -30%, deteksi polisi -45%. " +
                      "Berlaku " +
                      _system.SandstormDaysLeft.ToString("F1") +
                      " hari lagi."
                    : "";
            if (!storm && BannerRoot != null)
                BannerRoot.SetActive(false);

            if (ChipRoot != null) ChipRoot.SetActive(true);
            if (_chipImage != null)
                _chipImage.color = ChipColorOf(_system);
            if (_chipLabel != null)
                _chipLabel.text = _system.ClockText + "  " +
                    _system.PhaseName + "  •  " +
                    _system.WeatherName;

            if (_panelBody != null)
            {
                var sb = new System.Text.StringBuilder();
                sb.Append("Jam game ").Append(_system.ClockText)
                  .Append(" — ").Append(_system.PhaseName)
                  .Append(", cuaca ").Append(_system.WeatherName)
                  .Append(".\nMatahari: elevasi ")
                  .Append(_system.SunPitch.ToString("F0"))
                  .Append("°, azimut ")
                  .Append(_system.SunYaw.ToString("F0"))
                  .Append("°, terang ")
                  .Append((_system.SunFactor * 100f).ToString("F0"))
                  .Append("%.\nSiklus halus: PAGI -> SIANG PANAS " +
                          "-> SENJA -> MALAM mengikuti jam hari " +
                          "(1 hari = 60 detik game).\n");
                if (storm)
                {
                    sb.Append("BADAI PASIR aktif (intensitas ")
                      .Append((_system.SandstormIntensity * 100f)
                                  .ToString("F0"))
                      .Append("%, sisa ")
                      .Append(_system.SandstormDaysLeft
                                  .ToString("F1"))
                      .Append(" hari): kendaraan x")
                      .Append(_system.VehicleSpeedMultiplier
                                  .ToString("F2"))
                      .Append(", deteksi polisi x")
                      .Append(_system.PoliceDetectionMultiplier
                                  .ToString("F2"))
                      .Append(".\n");
                }
                else
                {
                    sb.Append("Tidak ada badai. Badai pasir muncul " +
                              "tak terjadwal tiap ")
                      .Append(DayNightCycleManager
                                  .MinDaysBetweenSandstorms)
                      .Append("-")
                      .Append(DayNightCycleManager
                                  .MaxDaysBetweenSandstorms)
                      .Append(" hari, berlangsung ")
                      .Append(DayNightCycleManager
                                  .SandstormDurationDays
                                  .ToString("F1"))
                      .Append(" hari: kendaraan -30%, deteksi " +
                              "polisi -45%.\n");
                }
                sb.Append("Sudah terjadi: ")
                  .Append(_system.TotalSandstorms)
                  .Append("x badai pasir.");
                _panelBody.text = sb.ToString();
            }
        }

        // ------------------------------------------------------ bangun UI
        void BuildBanner(Transform canvas)
        {
            BannerRoot = new GameObject("BannerBadaiPasir",
                typeof(RectTransform), typeof(Image));
            BannerRoot.transform.SetParent(canvas, false);
            // Di bawah banner/chip peristiwa Tahap 32 (y -132).
            Place(BannerRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                  new Vector2(0f, -232f), new Vector2(920f, 88f));
            BannerRoot.GetComponent<Image>().color =
                new Color(0.62f, 0.38f, 0.12f, 0.97f);

            var title = MakeText(BannerRoot.transform,
                "JudulBannerBadai", "PERINGATAN CUACA: BADAI PASIR",
                26, Color.white);
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -8f),
                  new Vector2(740f, 36f));

            _bannerBody = MakeText(BannerRoot.transform,
                "IsiBannerBadai", "", 19,
                new Color(1f, 0.95f, 0.85f));
            Place(_bannerBody.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -46f),
                  new Vector2(740f, 40f));

            var ok = MakeButton(BannerRoot.transform,
                "TombolMengertiBadai", "MENGERTI",
                new Color(0.10f, 0.10f, 0.12f, 0.95f), 19);
            Place(ok.GetComponent<RectTransform>(),
                  new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                  new Vector2(-16f, 0f), new Vector2(150f, 54f));
            ok.onClick.AddListener(CloseBanner);
        }

        void BuildChip(Transform canvas)
        {
            ChipRoot = new GameObject("ChipJamCuaca",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ChipRoot.transform.SetParent(canvas, false);
            // Kiri atas di bawah bar HUD; chip Tahap 32 di tengah
            // (x mulai ±260 pada 1280) tidak ditimpa.
            Place(ChipRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(16f, -132f), new Vector2(300f, 46f));
            _chipImage = ChipRoot.GetComponent<Image>();
            _chipLabel = MakeText(ChipRoot.transform,
                "LabelChipJamCuaca", "", 15, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_chipLabel.rectTransform);
            ChipRoot.GetComponent<Button>().onClick
                .AddListener(TogglePanel);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelSiangMalam",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(70f, 46f), new Vector2(720f, 330f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.07f, 0.10f, 0.14f, 0.97f);
            var root = PanelRoot.transform;

            var title = MakeText(root, "JudulPanelSiangMalam",
                "SIKLUS SIANG-MALAM & CUACA GURUN", 23,
                new Color(1f, 0.85f, 0.40f));
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -12f),
                  new Vector2(676f, 38f));

            _panelBody = MakeText(root, "IsiPanelSiangMalam", "", 18,
                                  Color.white);
            _panelBody.alignment = TextAnchor.UpperLeft;
            Place(_panelBody.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -58f),
                  new Vector2(676f, 210f));

            var close = MakeButton(root, "TombolTutupSiangMalam",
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
