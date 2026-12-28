using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 21: tombol POS JAGA di kiri bawah (sebelah
    /// SAMARAN &amp; KONTRAK) + panel pos pemeriksaan jalan raya:
    /// jumlah pos aktif (muncul di bintang teror 2+), status suap
    /// petugas + tombol SUAP PETUGAS, penjelasan rating
    /// penyamaran, statistik pemeriksaan/sita/penyergapan, dan
    /// banner saat pos didirikan atau kurir disita/diserang.
    /// Keadaan dibaca dari PoliceCheckpointSystem; HUD lama tidak
    /// diubah, UI dibangun dari kode seperti UI tahap lain.
    /// </summary>
    public class CheckpointUI : MonoBehaviour
    {
        public GameObject ToggleRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public GameObject BannerRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public bool IsBannerVisible =>
            BannerRoot != null && BannerRoot.activeSelf;

        PoliceCheckpointSystem _system;
        Text _toggleLabel;
        Text _panelBody;
        Text _panelEvent;
        Button _bribeButton;
        Text _bribeLabel;
        Text _bannerText;
        bool _built;
        bool _subscribed;
        float _refreshTimer;
        float _bannerTimer;
        int _lastCount = -1;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _system = PoliceCheckpointSystem.Instance;
            if (_system == null)
            {
                _system = FindFirstObjectByType<PoliceCheckpointSystem>();
                if (_system != null) _system.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "TombolPosJaga");
            DestroyOld(canvas.transform, "PanelPosJaga");
            DestroyOld(canvas.transform, "BannerPosJaga");
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            BuildBanner(canvas.transform);
            Subscribe();
            PanelRoot.SetActive(false);
            BannerRoot.SetActive(false);
            _lastCount = _system != null ? _system.CheckpointCount : 0;
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            if (_system == null)
                _system = PoliceCheckpointSystem.Instance;
            if (_system != null)
            {
                _system.OnChanged += HandleChanged;
                _system.OnInspection += HandleInspection;
            }
            _subscribed = _system != null;
        }

        void OnDestroy()
        {
            if (_system == null) return;
            _system.OnChanged -= HandleChanged;
            _system.OnInspection -= HandleInspection;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Segarkan label + timer banner (perekam manual).</summary>
        public void Tick(float deltaTime)
        {
            if (_bannerTimer > 0f)
            {
                _bannerTimer -= deltaTime;
                if (_bannerTimer <= 0f) CloseBanner();
            }
            _refreshTimer += deltaTime;
            if (_refreshTimer >= 0.5f)
            {
                _refreshTimer = 0f;
                Refresh();
            }
        }

        void HandleChanged()
        {
            if (_system != null &&
                _system.CheckpointCount > _lastCount &&
                _lastCount >= 0)
                ShowBanner("POS PEMERIKSAAN didirikan di jalan raya! " +
                           "Kurir bermuatan akan diperiksa (" +
                           _system.CheckpointCount + " pos aktif).");
            if (_system != null)
                _lastCount = _system.CheckpointCount;
            Refresh();
        }

        void HandleInspection(
            PoliceCheckpointSystem.InspectionResult result)
        {
            if (result.ambushed)
                ShowBanner("PENYERGAPAN di pos pemeriksaan! Seluruh " +
                           "muatan disita + denda $" +
                           result.fine.ToString("N0") + "!");
            else if (!result.passed)
                ShowBanner("Muatan DISITA di pos pemeriksaan: " +
                           result.seized + " " + result.kind +
                           " (rating " + result.rating + "%).");
            Refresh();
        }

        void ShowBanner(string text)
        {
            if (BannerRoot == null) return;
            _bannerText.text = text;
            BannerRoot.SetActive(true);
            BannerRoot.transform.SetAsLastSibling();
            _bannerTimer = 4.5f;
        }

        public void CloseBanner()
        {
            if (BannerRoot != null) BannerRoot.SetActive(false);
            _bannerTimer = 0f;
        }

        // ------------------------------------------------------ interaksi
        public void TogglePanel()
        {
            if (PanelRoot == null) return;
            PanelRoot.SetActive(!PanelRoot.activeSelf);
            if (PanelRoot.activeSelf)
                PanelRoot.transform.SetAsLastSibling();
            Refresh();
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

        public void PressBribe()
        {
            if (_system != null) _system.TryBribeOfficers();
            Refresh();
        }

        // ------------------------------------------------------ refresh
        public void Refresh()
        {
            if (!_built) return;
            if (_system == null)
                _system = PoliceCheckpointSystem.Instance;
            var eco = EconomyAndHeatManager.Instance;
            int stars = eco != null ? eco.TerrorStars : 0;
            int count = _system != null ? _system.CheckpointCount : 0;
            bool bribed = _system != null && _system.OfficersBribed;

            if (_toggleLabel != null)
                _toggleLabel.text = bribed
                    ? "POS JAGA " + Mathf.CeilToInt(
                          _system.BribeSecondsLeft) + "s"
                    : count > 0 ? "POS JAGA " + count + "!"
                    : "POS JAGA";
            if (ToggleRoot != null)
                ToggleRoot.GetComponent<Image>().color = bribed
                    ? new Color(0.14f, 0.42f, 0.20f, 0.95f)
                    : count > 0
                    ? new Color(0.62f, 0.16f, 0.12f, 0.95f)
                    : new Color(0.20f, 0.28f, 0.45f, 0.95f);

            if (_panelBody != null && _system != null)
                _panelBody.text =
                    "Bintang teror " + stars + "/5 — pos aktif: " +
                    count + " (2 bintang+, pindah tiap " +
                    (int)PoliceCheckpointSystem.RelocateSeconds +
                    " dtk).\n" +
                    (bribed
                        ? "Petugas DISUAP: kurir diloloskan " +
                          Mathf.CeilToInt(_system.BribeSecondsLeft) +
                          " detik lagi."
                        : "Kurir bermuatan diperiksa: lolos " +
                          "ditentukan rating penyamaran (tanpa " +
                          "samaran " +
                          ConcealmentSystem.UnpackedRating +
                          "%). Gagal = disita; gagal telak = " +
                          "PENYERGAPAN (sita semua + denda $" +
                          PoliceCheckpointSystem.AmbushFine + ").") +
                    "\nPemeriksaan " + _system.InspectionsTotal +
                    "x: lolos " + _system.InspectionsPassed +
                    ", disita " + _system.InspectionsFailed +
                    " (" + _system.CargoSeizedUnits + " unit + $" +
                    _system.CashSeized.ToString("N0") +
                    " tas uang), penyergapan " +
                    _system.AmbushCount + "x.";
            if (_panelEvent != null && _system != null)
                _panelEvent.text = _system.LastEventText;
            if (_bribeButton != null && _system != null)
            {
                bool afford = eco != null &&
                              eco.CleanCash >= _system.BribeCost;
                // Tahap 32: skandal korupsi menonaktifkan suap.
                bool scandal =
                    DynamicWorldEventManager.CurrentBribesDisabled;
                _bribeButton.interactable = afford && !scandal;
                _bribeButton.GetComponent<Image>().color =
                    afford && !scandal
                    ? new Color(0.16f, 0.55f, 0.22f, 0.97f)
                    : new Color(0.25f, 0.28f, 0.25f, 0.97f);
                _bribeLabel.text = scandal
                    ? "SUAP NONAKTIF (SKANDAL KORUPSI)"
                    : "SUAP PETUGAS $" +
                      _system.BribeCost.ToString("N0") + " (" +
                      (int)PoliceCheckpointSystem
                          .BribeDurationSeconds + " dtk)";
            }
        }

        // ------------------------------------------------------ bangun UI
        void BuildToggle(Transform canvas)
        {
            ToggleRoot = new GameObject("TombolPosJaga",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            Place(ToggleRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(8f, 184f), new Vector2(150f, 52f));
            ToggleRoot.GetComponent<Image>().color =
                new Color(0.20f, 0.28f, 0.45f, 0.95f);
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(TogglePanel);
            _toggleLabel = MakeText(ToggleRoot.transform,
                "LabelPosJaga", "POS JAGA", 19, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelPosJaga",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(60f, 190f), new Vector2(620f, 340f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.05f, 0.07f, 0.12f, 0.97f);
            var root = PanelRoot.transform;

            var title = MakeText(root, "JudulPosJaga",
                "POS PEMERIKSAAN JALAN RAYA", 22,
                new Color(0.55f, 0.75f, 1f));
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -12f),
                  new Vector2(430f, 34f));
            var close = MakeButton(root, "TombolTutupPosJaga",
                "TUTUP", new Color(0.65f, 0.16f, 0.16f));
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(1f, 1f), new Vector2(1f, 1f),
                  new Vector2(-18f, -12f), new Vector2(110f, 44f));
            close.onClick.AddListener(ClosePanel);

            _panelBody = MakeText(root, "IsiPosJaga", "", 18,
                                  Color.white);
            Place(_panelBody.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -58f),
                  new Vector2(576f, 140f));
            _panelEvent = MakeText(root, "PeristiwaPosJaga", "", 18,
                new Color(1f, 0.85f, 0.45f));
            Place(_panelEvent.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -206f),
                  new Vector2(576f, 52f));

            _bribeButton = MakeButton(root, "TombolSuapPetugas",
                "SUAP PETUGAS", new Color(0.16f, 0.55f, 0.22f));
            Place(_bribeButton.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(0f, 16f), new Vector2(420f, 52f));
            _bribeLabel = _bribeButton.GetComponentInChildren<Text>();
            _bribeButton.onClick.AddListener(PressBribe);
        }

        void BuildBanner(Transform canvas)
        {
            BannerRoot = new GameObject("BannerPosJaga",
                typeof(RectTransform), typeof(Image));
            BannerRoot.transform.SetParent(canvas, false);
            Place(BannerRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                  new Vector2(0f, -84f), new Vector2(880f, 66f));
            BannerRoot.GetComponent<Image>().color =
                new Color(0.10f, 0.16f, 0.42f, 0.97f);
            _bannerText = MakeText(BannerRoot.transform,
                "TeksBannerPosJaga", "", 21, Color.white,
                TextAnchor.MiddleLeft);
            Place(_bannerText.rectTransform, new Vector2(0f, 0.5f),
                  new Vector2(0f, 0.5f), new Vector2(20f, 0f),
                  new Vector2(700f, 60f));
            var ok = MakeButton(BannerRoot.transform,
                "TombolMengertiPosJaga", "MENGERTI",
                new Color(0.16f, 0.30f, 0.70f));
            Place(ok.GetComponent<RectTransform>(),
                  new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                  new Vector2(-14f, 0f), new Vector2(140f, 48f));
            ok.GetComponentInChildren<Text>().fontSize = 20;
            ok.onClick.AddListener(CloseBanner);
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
