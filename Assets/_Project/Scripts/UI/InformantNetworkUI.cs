using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 37: tombol INTEL + panel jaringan informan +
    /// banner peringatan dini. Pemain memilih jenis lokasi
    /// (Kantor Polisi / Kota Rival) dan region, lalu menempatkan
    /// informan dengan retainer CleanCash mingguan. Panel
    /// menampilkan cakupan aktif, ancaman yang terungkap informan
    /// (jalur + hitung mundur juga di Minimap), dan statistik.
    /// Ancaman tanpa cakupan informan TIDAK ditampilkan (kejutan).
    /// HUD lama tidak diubah; UI dari kode seperti UI tahap lain.
    /// </summary>
    public class InformantNetworkUI : MonoBehaviour
    {
        public GameObject ToggleRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public GameObject BannerRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public bool IsBannerVisible =>
            BannerRoot != null && BannerRoot.activeSelf;

        InformantNetworkSystem _intel;
        Text _toggleLabel;
        Text _body;
        Text _kindLabel;
        Text _regionLabel;
        Text _actionLabel;
        Text _bannerText;
        bool _built;
        bool _subscribed;
        float _refreshTimer;

        InformantSiteKind _kind = InformantSiteKind.PolicePrecinct;
        int _regionIndex;

        public InformantSiteKind SelectedKind => _kind;
        public int SelectedRegionIndex => _regionIndex;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _intel = InformantNetworkSystem.Instance;
            if (_intel == null)
            {
                _intel = FindFirstObjectByType<InformantNetworkSystem>();
                if (_intel != null) _intel.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "TombolIntel");
            DestroyOld(canvas.transform, "PanelIntel");
            DestroyOld(canvas.transform, "BannerIntel");
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            BuildBanner(canvas.transform);
            Subscribe();
            PanelRoot.SetActive(false);
            BannerRoot.SetActive(false);
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            if (_intel == null) _intel = InformantNetworkSystem.Instance;
            if (_intel != null) _intel.OnIntelChanged += Refresh;
            _subscribed = _intel != null;
        }

        void OnDestroy()
        {
            if (_intel != null) _intel.OnIntelChanged -= Refresh;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Segarkan label + banner berkala (perekam manual).</summary>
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

        int RegionCount =>
            _intel != null ? _intel.Sites.Count / 2 : 0;

        InformantNetworkSystem.Site SelectedSite() =>
            _intel != null ? _intel.SiteAt(_kind, _regionIndex) : null;

        /// <summary>Ganti Kantor Polisi &lt;-&gt; Kota Rival.</summary>
        public void ToggleKind()
        {
            _kind = _kind == InformantSiteKind.PolicePrecinct
                ? InformantSiteKind.RivalTown
                : InformantSiteKind.PolicePrecinct;
            Refresh();
        }

        /// <summary>Geser region lokasi terpilih.</summary>
        public void CycleRegion()
        {
            int count = RegionCount;
            if (count > 0) _regionIndex = (_regionIndex + 1) % count;
            Refresh();
        }

        /// <summary>Pilih lokasi langsung (perekam).</summary>
        public void SelectSite(InformantSiteKind kind, int regionIndex)
        {
            _kind = kind;
            _regionIndex = regionIndex;
            Refresh();
        }

        /// <summary>Tombol TEMPATKAN informan lokasi terpilih.</summary>
        public bool PressHire()
        {
            bool ok = _intel != null &&
                      _intel.TryHireInformant(SelectedSite());
            Refresh();
            return ok;
        }

        /// <summary>Tombol TARIK informan lokasi terpilih.</summary>
        public bool PressFire()
        {
            bool ok = _intel != null &&
                      _intel.FireInformant(SelectedSite());
            Refresh();
            return ok;
        }

        /// <summary>Tombol aksi gabungan: tempatkan / tarik.</summary>
        public bool PressAction()
        {
            var site = SelectedSite();
            return site != null && site.active ? PressFire() : PressHire();
        }

        // ------------------------------------------------------ refresh
        public void Refresh()
        {
            if (!_built) return;
            if (_intel == null) _intel = InformantNetworkSystem.Instance;
            if (_intel == null) return;
            var site = SelectedSite();
            var revealed = _intel.RevealedThreats();

            if (_toggleLabel != null)
                _toggleLabel.text = revealed.Count > 0
                    ? "INTEL ! " + revealed[0].CountdownText
                    : "INTEL " + _intel.ActiveInformants + " agen";
            if (_kindLabel != null)
                _kindLabel.text = "LOKASI: " +
                    (_kind == InformantSiteKind.PolicePrecinct
                        ? "KANTOR POLISI" : "KOTA RIVAL");
            if (_regionLabel != null)
                _regionLabel.text = "REGION: " +
                    (site != null ? site.regionName.ToUpperInvariant() : "-");
            if (_actionLabel != null)
                _actionLabel.text = site == null ? "-"
                    : site.active
                        ? "TARIK INFORMAN"
                        : "TEMPATKAN — $" +
                          site.Retainer.ToString("N0") + "/MINGGU";

            // Banner peringatan dini (hanya ancaman terungkap).
            if (BannerRoot != null)
            {
                bool show = revealed.Count > 0;
                if (BannerRoot.activeSelf != show)
                    BannerRoot.SetActive(show);
                if (show)
                {
                    BannerRoot.transform.SetAsLastSibling();
                    var sb = new System.Text.StringBuilder();
                    foreach (var t in revealed)
                    {
                        if (sb.Length > 0) sb.Append("   |   ");
                        sb.Append(t.leaving
                            ? t.DisplayName + " DIBATALKAN — putar balik"
                            : "PERINGATAN INTEL: " + t.DisplayName +
                              " -> " + t.target.buildingName +
                              " tiba " + t.CountdownText);
                    }
                    _bannerText.text = sb.ToString();
                }
            }

            if (_body == null) return;
            var body = new System.Text.StringBuilder();
            body.Append("Retainer CleanCash mingguan (7 hari game). " +
                        "Informan mengungkap operasi musuh 2 menit " +
                        "sebelumnya: jalur + hitung mundur di minimap.\n");
            if (site != null)
            {
                body.Append(site.DisplayName).Append(": ");
                if (site.active)
                {
                    int days = Mathf.CeilToInt(
                        site.paidSecondsLeft /
                        DailyLedgerManager.DayLengthSeconds);
                    body.Append("INFORMAN AKTIF, retainer lunas ")
                        .Append(days).Append(" hari lagi (minggu ke-")
                        .Append(site.weeksPaid).Append(").\n");
                }
                else
                {
                    body.Append("belum ada informan — retainer $")
                        .Append(site.Retainer.ToString("N0"))
                        .Append("/minggu (auto-perpanjang, risiko " +
                                "terbongkar 8%/minggu).\n");
                }
            }
            body.Append("Cakupan aktif: ").Append(_intel.ActiveInformants)
                .Append(" informan, total retainer $")
                .Append(_intel.WeeklyRetainerTotal.ToString("N0"))
                .Append("/minggu.\n");
            if (revealed.Count == 0)
                body.Append("Tidak ada ancaman terungkap saat ini.\n");
            foreach (var t in revealed)
                body.Append("- ").Append(t.DisplayName).Append(" dari ")
                    .Append(t.originName).Append(" -> ")
                    .Append(t.target.buildingName)
                    .Append(t.leaving
                        ? " (DIBATALKAN, putar balik)\n"
                        : " tiba dalam " + t.CountdownText + "\n");
            body.Append("Peringatan terungkap ")
                .Append(_intel.WarningsRevealed)
                .Append("x, operasi tiba ").Append(_intel.ThreatsArrived)
                .Append("x, dibatalkan ").Append(_intel.ThreatsCalledOff)
                .Append("x, terbongkar ").Append(_intel.InformantsBurned)
                .Append(", gelap ").Append(_intel.InformantsLostNoPay)
                .Append(", retainer terbayar $")
                .Append(_intel.TotalRetainersPaid.ToString("N0"));
            if (!string.IsNullOrEmpty(_intel.LastMessage))
                body.Append('\n').Append(_intel.LastMessage);
            _body.text = body.ToString();
        }

        // ------------------------------------------------------ bangun UI
        void BuildToggle(Transform canvas)
        {
            ToggleRoot = new GameObject("TombolIntel",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            // Kolom kedua kiri, di atas tombol LAUT Tahap 36.
            Place(ToggleRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(166f, 244f), new Vector2(150f, 52f));
            ToggleRoot.GetComponent<Image>().color =
                new Color(0.10f, 0.42f, 0.22f, 0.95f);
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(TogglePanel);
            _toggleLabel = MakeText(ToggleRoot.transform,
                "LabelIntel", "INTEL", 17, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildBanner(Transform canvas)
        {
            BannerRoot = new GameObject("BannerIntel",
                typeof(RectTransform), typeof(Image));
            BannerRoot.transform.SetParent(canvas, false);
            Place(BannerRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                  new Vector2(0f, -66f), new Vector2(820f, 52f));
            BannerRoot.GetComponent<Image>().color =
                new Color(0.55f, 0.08f, 0.06f, 0.96f);
            _bannerText = MakeText(BannerRoot.transform, "IsiBannerIntel",
                "", 18, Color.white, TextAnchor.MiddleCenter);
            Stretch(_bannerText.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelIntel",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(60f, 190f), new Vector2(660f, 470f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.03f, 0.12f, 0.07f, 0.97f);
            var root = PanelRoot.transform;

            var title = MakeText(root, "JudulIntel",
                "JARINGAN INFORMAN — SADAP RADAR POLISI", 22,
                new Color(0.55f, 1f, 0.70f));
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -12f),
                  new Vector2(616f, 40f));

            _body = MakeText(root, "IsiIntel", "", 15, Color.white);
            Place(_body.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -56f),
                  new Vector2(616f, 168f));

            var kindBtn = MakeButton(root, "TombolJenisIntel",
                "LOKASI: KANTOR POLISI", new Color(0.10f, 0.32f, 0.55f), 15);
            Place(kindBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 196f), new Vector2(300f, 50f));
            _kindLabel = kindBtn.GetComponentInChildren<Text>();
            kindBtn.onClick.AddListener(ToggleKind);

            var regionBtn = MakeButton(root, "TombolRegionIntel",
                "REGION: -", new Color(0.16f, 0.42f, 0.26f), 15);
            Place(regionBtn.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 196f), new Vector2(300f, 50f));
            _regionLabel = regionBtn.GetComponentInChildren<Text>();
            regionBtn.onClick.AddListener(CycleRegion);

            var actionBtn = MakeButton(root, "TombolAksiIntel",
                "TEMPATKAN INFORMAN", new Color(0.14f, 0.52f, 0.24f), 17);
            Place(actionBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 136f), new Vector2(300f, 50f));
            _actionLabel = actionBtn.GetComponentInChildren<Text>();
            actionBtn.onClick.AddListener(() => PressAction());

            var close = MakeButton(root, "TombolTutupIntel",
                "TUTUP", new Color(0.65f, 0.16f, 0.16f), 19);
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 136f), new Vector2(300f, 50f));
            close.onClick.AddListener(ClosePanel);

            var hint = MakeText(root, "PetunjukIntel",
                "Peringatan 2 menit memberi waktu menyuap pejabat " +
                "(Heat < 55 membatalkan raid DEA), merekrut penjaga, " +
                "atau menyiapkan tebusan rival.",
                14, new Color(0.80f, 0.95f, 0.85f));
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
