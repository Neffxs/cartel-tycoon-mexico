using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 20: panel bintang Teror Nasional di kiri atas (di
    /// bawah tracker cerita: 5 berlian bintang, skor, nama respons
    /// negara, reputasi), banner saat bintang naik, tombol KONTRAK
    /// di kiri bawah (sebelah SAMARAN) + panel kontrak ekspor
    /// dinamis (tawaran pembeli, terima/tolak, progres peti, sisa
    /// waktu, bonus). Semua keadaan dibaca dari
    /// EconomyAndHeatManager + DynamicContractManager; UI dibangun
    /// dari kode seperti UI tahap lain, HUD lama tidak diubah.
    /// </summary>
    public class TerrorContractUI : MonoBehaviour
    {
        public GameObject StarsRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public GameObject BannerRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public bool IsBannerVisible =>
            BannerRoot != null && BannerRoot.activeSelf;

        DynamicContractManager _contracts;
        Text _starsTitle;
        Text _starsDetail;
        readonly Image[] _starDiamonds = new Image[5];
        Image _scoreFill;
        Text _toggleLabel;
        Text _panelTitle;
        Text _panelBody;
        Text _panelEvent;
        Button _acceptButton;
        Text _acceptLabel;
        Button _declineButton;
        Text _bannerText;
        bool _built;
        bool _subscribed;
        float _refreshTimer;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _contracts = DynamicContractManager.Instance;
            if (_contracts == null)
            {
                _contracts = FindFirstObjectByType<DynamicContractManager>();
                if (_contracts != null) _contracts.Init();
            }
            var response = TerrorResponseSystem.Instance;
            if (response == null)
            {
                response = FindFirstObjectByType<TerrorResponseSystem>();
                if (response != null) response.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "PanelBintangTeror");
            DestroyOld(canvas.transform, "TombolKontrak");
            DestroyOld(canvas.transform, "PanelKontrak");
            DestroyOld(canvas.transform, "BannerTerorNasional");
            BuildStarsPanel(canvas.transform);
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            BuildBanner(canvas.transform);
            Subscribe();
            StarsRoot.transform.SetAsLastSibling();
            PanelRoot.SetActive(false);
            BannerRoot.SetActive(false);
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
            {
                eco.OnEconomyChanged += Refresh;
                eco.OnTerrorStarsChanged += HandleStarsChanged;
            }
            if (_contracts != null)
                _contracts.OnContractChanged += Refresh;
            _subscribed = eco != null || _contracts != null;
        }

        void OnDestroy()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
            {
                eco.OnEconomyChanged -= Refresh;
                eco.OnTerrorStarsChanged -= HandleStarsChanged;
            }
            if (_contracts != null)
                _contracts.OnContractChanged -= Refresh;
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

        void HandleStarsChanged(int oldStars, int newStars)
        {
            Refresh();
            if (newStars <= oldStars || BannerRoot == null) return;
            var eco = EconomyAndHeatManager.Instance;
            _bannerText.text = "TEROR NASIONAL NAIK KE " + newStars +
                " BINTANG! " +
                (eco != null ? eco.TerrorResponseName : "") +
                (newStars >= 4
                    ? " — kurir melambat di zona blokade!"
                    : newStars == 3
                        ? " — van SWAT berjaga di wilayahmu!"
                        : " — patroli polisi berkeliling!");
            BannerRoot.SetActive(true);
            BannerRoot.transform.SetAsLastSibling();
        }

        public void CloseBanner()
        {
            if (BannerRoot != null) BannerRoot.SetActive(false);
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

        public void PressAccept()
        {
            if (_contracts != null) _contracts.AcceptOffer();
            Refresh();
        }

        public void PressDecline()
        {
            if (_contracts != null) _contracts.DeclineOffer();
            Refresh();
        }

        // ------------------------------------------------------ refresh
        public void Refresh()
        {
            if (!_built) return;
            if (_contracts == null)
                _contracts = DynamicContractManager.Instance;
            var eco = EconomyAndHeatManager.Instance;
            var response = TerrorResponseSystem.Instance;
            int stars = eco != null ? eco.TerrorStars : 0;
            float score = eco != null ? eco.TerrorScore : 0f;

            if (_starsTitle != null)
                _starsTitle.text = "TEROR NASIONAL " + stars + "/5  Skor " +
                    score.ToString("F0") + "  Rep " +
                    (eco != null ? eco.Reputation : 0);
            for (int i = 0; i < _starDiamonds.Length; i++)
                if (_starDiamonds[i] != null)
                    _starDiamonds[i].color = i < stars
                        ? new Color(0.95f, 0.20f, 0.15f)
                        : new Color(0.30f, 0.30f, 0.34f);
            if (_scoreFill != null)
            {
                _scoreFill.rectTransform.sizeDelta =
                    new Vector2(300f * score / 100f, 12f);
                _scoreFill.color = Color.Lerp(
                    new Color(0.95f, 0.75f, 0.20f),
                    new Color(0.92f, 0.15f, 0.12f), score / 100f);
            }
            if (_starsDetail != null)
                _starsDetail.text =
                    (eco != null ? eco.TerrorResponseName : "Aman") +
                    (response != null
                        ? "  |  Patroli " + response.PatrolCount +
                          "  SWAT " + response.SwatCount +
                          "  DEA " + response.HelicopterCount
                        : "");

            if (_toggleLabel != null)
                _toggleLabel.text = _contracts == null ? "KONTRAK" :
                    _contracts.State ==
                        DynamicContractManager.ContractState.Offered
                        ? "KONTRAK !"
                    : _contracts.State ==
                        DynamicContractManager.ContractState.Active
                        ? "KONTRAK " + _contracts.CratesDelivered +
                          "/" + _contracts.CratesRequired
                        : "KONTRAK";

            if (_panelTitle != null && _contracts != null)
                _panelTitle.text =
                    _contracts.State ==
                        DynamicContractManager.ContractState.Offered
                        ? "TAWARAN KONTRAK EKSPOR"
                    : _contracts.State ==
                        DynamicContractManager.ContractState.Active
                        ? "KONTRAK EKSPOR AKTIF"
                        : "KONTRAK EKSPOR DINAMIS";
            if (_panelBody != null && _contracts != null)
            {
                if (_contracts.State ==
                    DynamicContractManager.ContractState.None)
                    _panelBody.text =
                        "Pembeli menawarkan kontrak berwaktu secara " +
                        "berkala: antar peti lewat Export Dock " +
                        "sebelum batas waktu untuk bonus CleanCash " +
                        "+ reputasi.\nTawaran berikutnya ±" +
                        Mathf.CeilToInt(
                            _contracts.SecondsToNextOffer) +
                        " detik lagi.\nSelesai " +
                        _contracts.ContractsCompleted + "x, gagal " +
                        _contracts.ContractsFailed + "x, bonus total $" +
                        _contracts.TotalBonusEarned.ToString("N0") + ".";
                else
                    _panelBody.text =
                        _contracts.BuyerName + "\nKirim " +
                        _contracts.CratesRequired + " peti dalam " +
                        Mathf.RoundToInt(
                            _contracts.TimeLimitSeconds / 60f) +
                        " menit lewat Export Dock.\nProgres: " +
                        _contracts.CratesDelivered + "/" +
                        _contracts.CratesRequired + " peti" +
                        "   Sisa waktu: " +
                        FormatTime(_contracts.SecondsLeft) +
                        "\nBonus: $" +
                        _contracts.BonusCleanCash.ToString("N0") +
                        " CleanCash + reputasi +" +
                        _contracts.BonusReputation;
            }
            if (_panelEvent != null && _contracts != null)
                _panelEvent.text = _contracts.LastEventText;
            bool offered = _contracts != null &&
                _contracts.State ==
                    DynamicContractManager.ContractState.Offered;
            if (_acceptButton != null)
            {
                _acceptButton.interactable = offered;
                _acceptButton.GetComponent<Image>().color = offered
                    ? new Color(0.16f, 0.55f, 0.22f, 0.97f)
                    : new Color(0.25f, 0.28f, 0.25f, 0.97f);
                _acceptLabel.text = offered ? "TERIMA KONTRAK" :
                    _contracts != null &&
                    _contracts.State ==
                        DynamicContractManager.ContractState.Active
                        ? "SEDANG BERJALAN" : "MENUNGGU TAWARAN";
            }
            if (_declineButton != null)
                _declineButton.interactable = offered;
        }

        static string FormatTime(float seconds)
        {
            int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        // ------------------------------------------------------ bangun UI
        void BuildStarsPanel(Transform canvas)
        {
            StarsRoot = new GameObject("PanelBintangTeror",
                typeof(RectTransform), typeof(Image));
            StarsRoot.transform.SetParent(canvas, false);
            Place(StarsRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(16f, -202f), new Vector2(452f, 86f));
            StarsRoot.GetComponent<Image>().color =
                new Color(0.08f, 0.05f, 0.06f, 0.92f);
            var root = StarsRoot.transform;

            _starsTitle = MakeText(root, "JudulTeror", "", 18,
                new Color(1f, 0.55f, 0.45f));
            Place(_starsTitle.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(14f, -4f),
                  new Vector2(424f, 28f));

            for (int i = 0; i < 5; i++)
            {
                var go = new GameObject("BintangTeror" + (i + 1),
                    typeof(RectTransform), typeof(Image));
                go.transform.SetParent(root, false);
                var rect = go.GetComponent<RectTransform>();
                Place(rect, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f),
                      new Vector2(28f + i * 34f, -44f),
                      new Vector2(20f, 20f));
                rect.localRotation = Quaternion.Euler(0f, 0f, 45f);
                _starDiamonds[i] = go.GetComponent<Image>();
            }
            // Bar skor teror di samping berlian bintang.
            var barBg = new GameObject("BarSkorTerorBg",
                typeof(RectTransform), typeof(Image));
            barBg.transform.SetParent(root, false);
            Place(barBg.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(0f, 0.5f),
                  new Vector2(190f, -44f), new Vector2(300f, 12f));
            barBg.GetComponent<Image>().color =
                new Color(0.10f, 0.10f, 0.12f);
            var fill = new GameObject("BarSkorTeror",
                typeof(RectTransform), typeof(Image));
            fill.transform.SetParent(barBg.transform, false);
            Place(fill.GetComponent<RectTransform>(),
                  new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                  Vector2.zero, new Vector2(0f, 12f));
            _scoreFill = fill.GetComponent<Image>();

            _starsDetail = MakeText(root, "DetailTeror", "", 16,
                new Color(0.92f, 0.88f, 0.82f));
            Place(_starsDetail.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(14f, -58f),
                  new Vector2(424f, 24f));
        }

        void BuildToggle(Transform canvas)
        {
            var go = new GameObject("TombolKontrak",
                typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(canvas, false);
            Place(go.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(136f, 124f), new Vector2(150f, 52f));
            go.GetComponent<Image>().color =
                new Color(0.55f, 0.38f, 0.08f, 0.95f);
            go.GetComponent<Button>().onClick.AddListener(TogglePanel);
            _toggleLabel = MakeText(go.transform, "LabelKontrak",
                "KONTRAK", 19, Color.white, TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelKontrak",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(-60f, 190f), new Vector2(600f, 300f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.09f, 0.07f, 0.04f, 0.97f);
            var root = PanelRoot.transform;

            _panelTitle = MakeText(root, "JudulKontrak", "", 24,
                new Color(1f, 0.82f, 0.35f));
            Place(_panelTitle.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -12f),
                  new Vector2(440f, 34f));
            var close = MakeButton(root, "TombolTutupKontrak", "TUTUP",
                new Color(0.65f, 0.16f, 0.16f));
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(1f, 1f), new Vector2(1f, 1f),
                  new Vector2(-18f, -12f), new Vector2(110f, 44f));
            close.onClick.AddListener(ClosePanel);

            _panelBody = MakeText(root, "IsiKontrak", "", 20,
                Color.white);
            Place(_panelBody.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -54f),
                  new Vector2(556f, 118f));

            _acceptButton = MakeButton(root, "TombolTerimaKontrak",
                "TERIMA KONTRAK", new Color(0.16f, 0.55f, 0.22f));
            Place(_acceptButton.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 62f), new Vector2(268f, 56f));
            _acceptLabel =
                _acceptButton.GetComponentInChildren<Text>();
            _acceptButton.onClick.AddListener(PressAccept);

            _declineButton = MakeButton(root, "TombolTolakKontrak",
                "TOLAK", new Color(0.45f, 0.18f, 0.16f));
            Place(_declineButton.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 62f), new Vector2(268f, 56f));
            _declineButton.onClick.AddListener(PressDecline);

            _panelEvent = MakeText(root, "PeristiwaKontrak", "", 17,
                new Color(1f, 0.88f, 0.55f));
            Place(_panelEvent.rectTransform, new Vector2(0f, 0f),
                  new Vector2(0f, 0f), new Vector2(22f, 8f),
                  new Vector2(556f, 48f));
        }

        void BuildBanner(Transform canvas)
        {
            BannerRoot = new GameObject("BannerTerorNasional",
                typeof(RectTransform), typeof(Image));
            BannerRoot.transform.SetParent(canvas, false);
            Place(BannerRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                  new Vector2(0f, -156f), new Vector2(880f, 72f));
            BannerRoot.GetComponent<Image>().color =
                new Color(0.48f, 0.06f, 0.06f, 0.97f);
            _bannerText = MakeText(BannerRoot.transform,
                "TeksBannerTeror", "", 23, Color.white,
                TextAnchor.MiddleLeft);
            Place(_bannerText.rectTransform, new Vector2(0f, 0.5f),
                  new Vector2(0f, 0.5f), new Vector2(20f, 0f),
                  new Vector2(700f, 66f));
            var ok = MakeButton(BannerRoot.transform,
                "TombolMengertiTeror", "MENGERTI",
                new Color(0.70f, 0.18f, 0.14f));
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
            var text = MakeText(go.transform, "Label", label, 22,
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
