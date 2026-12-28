using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 38: tombol KRIPTO + panel Crypto Exchange &amp;
    /// Offshore Shell Office + banner audit siber. Panel menampilkan
    /// throughput konversi digital gabungan (tanpa tas fisik/konvoi),
    /// DirtyCash yang bisa disapu, hitung mundur audit berikutnya,
    /// dan statistik total; tombol SAPU DIGITAL menjalankan satu
    /// siklus konversi sekarang. HUD lama tidak diubah; UI dari kode
    /// seperti UI tahap lain.
    /// </summary>
    public class CryptoOffshoreUI : MonoBehaviour
    {
        public GameObject ToggleRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public GameObject BannerRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public bool IsBannerVisible =>
            BannerRoot != null && BannerRoot.activeSelf;

        CryptoOffshoreSystem _crypto;
        Text _toggleLabel;
        Text _body;
        Text _actionLabel;
        Text _bannerText;
        bool _built;
        bool _subscribed;
        float _refreshTimer;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _crypto = CryptoOffshoreSystem.Instance;
            if (_crypto == null)
            {
                _crypto = FindFirstObjectByType<CryptoOffshoreSystem>();
                if (_crypto != null) _crypto.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "TombolKripto");
            DestroyOld(canvas.transform, "PanelKripto");
            DestroyOld(canvas.transform, "BannerKripto");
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
            if (_crypto == null) _crypto = CryptoOffshoreSystem.Instance;
            if (_crypto != null) _crypto.OnCryptoChanged += Refresh;
            _subscribed = _crypto != null;
        }

        void OnDestroy()
        {
            if (_crypto != null) _crypto.OnCryptoChanged -= Refresh;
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

        /// <summary>Tombol SAPU DIGITAL: satu siklus konversi kini.</summary>
        public bool PressConvertNow()
        {
            bool ok = _crypto != null && _crypto.PressConvertNow();
            Refresh();
            return ok;
        }

        // ------------------------------------------------------ refresh
        public void Refresh()
        {
            if (!_built) return;
            if (_crypto == null) _crypto = CryptoOffshoreSystem.Instance;
            if (_crypto == null) return;
            var offices = _crypto.Offices();

            if (_toggleLabel != null)
                _toggleLabel.text = _crypto.AnyAuditActive
                    ? "KRIPTO AUDIT!"
                    : "KRIPTO " + offices.Count + " kantor";

            // Banner audit siber (lonjakan Heat + beku konversi).
            if (BannerRoot != null)
            {
                bool show = _crypto.BannerSecondsLeft > 0f &&
                            !string.IsNullOrEmpty(_crypto.LastMessage);
                if (BannerRoot.activeSelf != show)
                    BannerRoot.SetActive(show);
                if (show)
                {
                    BannerRoot.transform.SetAsLastSibling();
                    _bannerText.text = _crypto.LastMessage;
                }
            }

            if (_actionLabel != null)
            {
                var ready = _crypto.FirstReadyOffice();
                _actionLabel.text = offices.Count == 0
                    ? "BELUM ADA KANTOR KRIPTO"
                    : _crypto.AnyAuditActive && ready == null
                        ? "BEKU — AUDIT SIBER"
                        : "SAPU DIGITAL SEKARANG";
            }

            if (_body == null) return;
            var body = new System.Text.StringBuilder();
            body.Append("Konversi DirtyCash -> CleanCash DIGITAL " +
                        "volume besar, tanpa tas fisik & tanpa " +
                        "konvoi. Biaya setup $")
                .Append(CryptoOffshoreSystem.SetupCost.ToString("N0"))
                .Append("/kantor (tombol KRIPTO di toolbar).\n");
            if (offices.Count == 0)
                body.Append("Belum ada kantor kripto terpasang.\n");
            foreach (var office in offices)
            {
                body.Append("- ").Append(office.buildingName)
                    .Append(" Lv").Append(office.Level)
                    .Append(": $")
                    .Append(office.EffectiveAmount.ToString("N0"))
                    .Append("/")
                    .Append(office.convertInterval.ToString("F0"))
                    .Append(" dtk @ ")
                    .Append(Mathf.RoundToInt(
                        office.EffectiveRate * 100f))
                    .Append("%");
                if (office.AuditActive)
                    body.Append(" [AUDIT BEKU ")
                        .Append(Mathf.CeilToInt(
                            office.AuditSecondsLeft))
                        .Append(" dtk]");
                else if (!office.IsOperational)
                    body.Append(" [PAUSE/tutup]");
                body.Append(", total $")
                    .Append(office.TotalConvertedDirty.ToString("N0"))
                    .Append(" -> $")
                    .Append(office.TotalCleanReceived.ToString("N0"))
                    .Append(", audit ").Append(office.Audits)
                    .Append("x\n");
            }
            body.Append("Throughput gabungan: $")
                .Append(_crypto.ThroughputPerMinute.ToString("N0"))
                .Append("/menit. DirtyCash bisa disapu: $")
                .Append(_crypto.AvailableDirty.ToString("N0"))
                .Append(" (global + semua brankas).\n");
            float next = _crypto.NextAuditIn;
            body.Append(next >= 0f
                ? "Audit siber berikutnya: " +
                  Mathf.CeilToInt(next) + " dtk (Heat +12, beku 15 dtk).\n"
                : "Audit siber berkala: Heat +12, beku 15 dtk.\n");
            body.Append("Total sistem: $")
                .Append(_crypto.TotalDirtyConverted.ToString("N0"))
                .Append(" -> $")
                .Append(_crypto.TotalCleanReceived.ToString("N0"))
                .Append(" CleanCash, audit ")
                .Append(_crypto.TotalAudits)
                .Append("x (Heat audit total +")
                .Append(_crypto.TotalAuditHeat.ToString("F0"))
                .Append("). Laundromat lama tetap jalan.");
            _body.text = body.ToString();
        }

        // ------------------------------------------------------ bangun UI
        void BuildToggle(Transform canvas)
        {
            ToggleRoot = new GameObject("TombolKripto",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            // Kolom kedua kiri, di atas tombol INTEL Tahap 37.
            Place(ToggleRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(166f, 304f), new Vector2(150f, 52f));
            ToggleRoot.GetComponent<Image>().color =
                new Color(0.45f, 0.28f, 0.02f, 0.95f); // emas kripto
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(TogglePanel);
            _toggleLabel = MakeText(ToggleRoot.transform,
                "LabelKripto", "KRIPTO", 17, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildBanner(Transform canvas)
        {
            BannerRoot = new GameObject("BannerKripto",
                typeof(RectTransform), typeof(Image));
            BannerRoot.transform.SetParent(canvas, false);
            Place(BannerRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                  new Vector2(0f, -66f), new Vector2(900f, 52f));
            BannerRoot.GetComponent<Image>().color =
                new Color(0.55f, 0.30f, 0.02f, 0.96f);
            _bannerText = MakeText(BannerRoot.transform,
                "IsiBannerKripto", "", 17, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_bannerText.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelKripto",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(60f, 190f), new Vector2(680f, 470f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.10f, 0.07f, 0.02f, 0.97f);
            var root = PanelRoot.transform;

            var title = MakeText(root, "JudulKripto",
                "CRYPTO EXCHANGE & OFFSHORE SHELL OFFICE", 21,
                new Color(1f, 0.80f, 0.30f));
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -12f),
                  new Vector2(636f, 40f));

            _body = MakeText(root, "IsiKripto", "", 15, Color.white);
            Place(_body.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -56f),
                  new Vector2(636f, 190f));

            var actionBtn = MakeButton(root, "TombolSapuKripto",
                "SAPU DIGITAL SEKARANG",
                new Color(0.62f, 0.42f, 0.05f), 17);
            Place(actionBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 136f), new Vector2(310f, 50f));
            _actionLabel = actionBtn.GetComponentInChildren<Text>();
            actionBtn.onClick.AddListener(() => PressConvertNow());

            var close = MakeButton(root, "TombolTutupKripto",
                "TUTUP", new Color(0.65f, 0.16f, 0.16f), 19);
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 136f), new Vector2(310f, 50f));
            close.onClick.AddListener(ClosePanel);

            var hint = MakeText(root, "PetunjukKripto",
                "Endgame: sapuan digital melewati bottleneck tas " +
                "fisik & konvoi, tapi audit siber berkala " +
                "melonjakkan Heat dan membekukan konversi. " +
                "Pause kantor saat Heat tinggi.",
                14, new Color(1f, 0.90f, 0.70f));
            Place(hint.rectTransform, new Vector2(0f, 0f),
                  new Vector2(0f, 0f), new Vector2(22f, 14f),
                  new Vector2(636f, 52f));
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
