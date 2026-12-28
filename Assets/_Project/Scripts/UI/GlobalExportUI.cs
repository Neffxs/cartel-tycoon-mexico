using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// TAHAP 51 UI: tombol EKSPOR GLOBAL di HUD membuka panel
    /// 3 pasar global (Amerika Utara / Eropa / Asia: pengali
    /// harga, demand berfluktuasi, sisa kuota bulan ini),
    /// garasi armada (Lapis Baja / Mesin Cepat / Kompartemen
    /// Rahasia, maks Lv3), dan kalender tahunan (bulan/tahun,
    /// panen boom Sep-Okt, audit pajak Apr &amp; Des atas
    /// Front Business). Chrome mengikuti bahasa Tahap 45.
    /// </summary>
    public class GlobalExportUI : MonoBehaviour
    {
        public GameObject GlobalButtonRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public string TitleText => _title != null ? _title.text : "";
        public string MarketText =>
            _market != null ? _market.text : "";
        public string GarageText =>
            _garage != null ? _garage.text : "";
        public string CalendarText =>
            _calendar != null ? _calendar.text : "";

        Text _title;
        Text _market;
        Text _garage;
        Text _calendar;
        Text _buttonLabel;
        readonly Button[] _destButtons = new Button[3];
        readonly Text[] _destLabels = new Text[3];
        readonly Button[] _upgradeButtons = new Button[3];
        readonly Text[] _upgradeLabels = new Text[3];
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
            if (_built) { Refresh(); return; }
            _built = true;
            DestroyOld(canvas.transform, "TombolEksporGlobal");
            DestroyOld(canvas.transform, "PanelEksporGlobal");
            BuildButton(canvas.transform);
            BuildPanel(canvas.transform);
            Refresh();
        }

        static GlobalTradeSystem System() =>
            GlobalTradeSystem.Instance ??
            FindFirstObjectByType<GlobalTradeSystem>();

        void Update()
        {
            if (Application.isPlaying && _built)
                Tick(Time.deltaTime);
        }

        public void Tick(float deltaTime)
        {
            _refreshAccum += deltaTime;
            if (_refreshAccum < 0.25f) return;
            _refreshAccum = 0f;
            Refresh();
        }

        // -------------------------------------------------- aksi
        public void PressGlobalButton()
        {
            if (IsPanelOpen) { ClosePanel(); return; }
            OpenPanel();
        }

        public void OpenPanel()
        {
            if (PanelRoot == null) return;
            PanelRoot.SetActive(true);
            PanelRoot.transform.SetAsLastSibling();
            Refresh();
        }

        public void ClosePanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(false);
            Refresh();
        }

        /// <summary>Pilih pasar 0..2 (AmUtara/Eropa/Asia).</summary>
        public void PressDestination(int dest)
        {
            var system = System();
            if (system == null) return;
            system.SelectDestination(dest);
            Refresh();
        }

        /// <summary>Beli upgrade garasi 0..2 (baja/cepat/rahasia).</summary>
        public void PressUpgrade(int kind)
        {
            var system = System();
            if (system == null) return;
            system.BuyUpgrade(kind);
            Refresh();
        }

        public void Refresh()
        {
            var system = System();
            bool en = English;
            if (_buttonLabel != null)
                _buttonLabel.text = en
                    ? "🌐 GLOBAL EXPORT" : "🌐 EKSPOR GLOBAL";
            if (system == null) return;
            if (_title != null)
                _title.text = (en ? "GLOBAL EXPORT — "
                                  : "EKSPOR GLOBAL — ") +
                    GlobalTradeSystem.DestinationName(
                        (int)system.Selected, en);
            for (int i = 0; i < 3; i++)
            {
                bool active = (int)system.Selected == i;
                if (_destLabels[i] != null)
                    _destLabels[i].text =
                        (active ? "▶ " : "") +
                        GlobalTradeSystem.DestinationName(i, en) +
                        "\nx" + system.PriceMultiplierOf(i)
                            .ToString("F2") +
                        "  demand x" + system.DemandOf(i)
                            .ToString("F2") +
                        "\n" + (en ? "quota " : "kuota ") +
                        system.QuotaRemainingOf(i) + "/" +
                        system.QuotaTotalOf(i);
                if (_destButtons[i] != null)
                    _destButtons[i].GetComponent<Image>().color =
                        active
                            ? new Color(0.85f, 0.55f, 0.15f, 0.98f)
                            : new Color(0.20f, 0.34f, 0.42f, 0.97f);
            }
            if (_market != null)
            {
                int d = (int)system.Selected;
                _market.text =
                    (en ? "Route: Export Dock → " : "Jalur: Export Dock → ") +
                    GlobalTradeSystem.DestinationName(d, en) +
                    (en ? "  premium quota " : "  kuota premium ") +
                    system.QuotaRemainingOf(d) + "/" +
                    system.QuotaTotalOf(d) +
                    (en ? " units (over-quota still sells at local price)"
                        : " unit (di atas kuota tetap terjual harga lokal)") +
                    "\n" + (en ? "Customs: concealment rating -"
                              : "Bea cukai: rating samaran -") +
                    system.CustomsPenaltyOf(d) +
                    (en ? "   shipped " : "   terkirim ") +
                    system.ShippedOf(d) +
                    (en ? " units, revenue $" : " unit, hasil $") +
                    system.RevenueOf(d).ToString("N0") +
                    (en ? "   market cycles " : "   siklus pasar ") +
                    system.MarketCycles;
            }
            for (int i = 0; i < 3; i++)
            {
                int cost = system.UpgradeCost(i);
                if (_upgradeLabels[i] != null)
                    _upgradeLabels[i].text =
                        GlobalTradeSystem.UpgradeName(i, en) +
                        " Lv" + system.LevelOf(i) + "/" +
                        GlobalTradeSystem.MaxUpgradeLevel +
                        "\n" + (cost < 0
                            ? (en ? "MAX" : "MAKS")
                            : (en ? "Buy $" : "Beli $") + cost);
                if (_upgradeButtons[i] != null)
                    _upgradeButtons[i].GetComponent<Image>().color =
                        cost < 0
                            ? new Color(0.30f, 0.30f, 0.30f, 0.97f)
                            : new Color(0.42f, 0.30f, 0.16f, 0.98f);
            }
            if (_garage != null)
                _garage.text =
                    (en ? "FLEET GARAGE — " : "GARASI ARMADA — ") +
                    system.UpgradeEffectText(0, en) + "  •  " +
                    system.UpgradeEffectText(1, en) + "  •  " +
                    system.UpgradeEffectText(2, en);
            if (_calendar != null)
                _calendar.text =
                    (en ? "ANNUAL CALENDAR: " : "KALENDER TAHUNAN: ") +
                    system.CalendarText(en) +
                    (system.HarvestBoomActive
                        ? (en ? "  🌾 HARVEST BOOM Farm x1.5"
                              : "  🌾 PANEN BOOM Farm x1,5")
                        : "") +
                    (system.AuditMonth
                        ? (en ? "  🧾 TAX AUDIT MONTH"
                              : "  🧾 BULAN AUDIT PAJAK")
                        : "") +
                    "\n" + (en
                        ? "Harvest boom Sep-Oct • tax audit Apr & Dec " +
                          "(10% of legal income) • next: "
                        : "Panen boom Sep-Okt • audit pajak Apr & Des " +
                          "(10% pendapatan legal) • berikutnya: ") +
                    system.NextEventText(en) +
                    (en ? "   audits " : "   audit ") +
                    system.AuditsDone +
                    (en ? "x, tax paid $" : "x, pajak terbayar $") +
                    system.TotalTaxPaid.ToString("N0") +
                    "\n" + system.LastMessage;
        }

        // -------------------------------------------------- bangun UI
        void BuildButton(Transform canvas)
        {
            var button = MakeButton(canvas, "TombolEksporGlobal",
                "🌐 EKSPOR GLOBAL", 21,
                new Color(0.14f, 0.34f, 0.50f, 0.97f));
            GlobalButtonRoot = button.gameObject;
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            // Di atas tombol PETA TAKTIS Tahap 50 (228+56+10).
            rect.anchoredPosition = new Vector2(-24f, 294f);
            rect.sizeDelta = new Vector2(205f, 56f);
            _buttonLabel = button.GetComponentInChildren<Text>();
            button.onClick.AddListener(PressGlobalButton);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelEksporGlobal",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            var rect = PanelRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax =
                new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 70f);
            rect.sizeDelta = new Vector2(1020f, 560f);
            PanelRoot.GetComponent<Image>().color =
                new Color(0.09f, 0.13f, 0.19f, 0.97f);

            _title = MakeText(PanelRoot.transform, "Judul", "",
                34, new Color(1f, 0.85f, 0.45f),
                TextAnchor.MiddleLeft);
            Place(_title.rectTransform, new Vector2(28f, -18f),
                  new Vector2(840f, 52f), new Vector2(0f, 1f));

            var close = MakeButton(PanelRoot.transform, "Tutup",
                "✕", 28, new Color(0.55f, 0.20f, 0.16f, 0.98f));
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(-20f, -16f), new Vector2(64f, 52f),
                  new Vector2(1f, 1f));
            close.onClick.AddListener(ClosePanel);

            for (int i = 0; i < 3; i++)
            {
                int dest = i;
                var button = MakeButton(PanelRoot.transform,
                    "PasarGlobal" + i, "", 23,
                    new Color(0.20f, 0.34f, 0.42f, 0.97f));
                Place(button.GetComponent<RectTransform>(),
                      new Vector2(28f + i * 328f, -92f),
                      new Vector2(312f, 96f), new Vector2(0f, 1f));
                _destButtons[i] = button;
                _destLabels[i] =
                    button.GetComponentInChildren<Text>();
                button.onClick.AddListener(
                    () => PressDestination(dest));
            }

            _market = MakeText(PanelRoot.transform, "Pasar", "",
                22, new Color(0.80f, 0.93f, 0.98f),
                TextAnchor.UpperLeft);
            _market.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(_market.rectTransform, new Vector2(28f, -200f),
                  new Vector2(964f, 76f), new Vector2(0f, 1f));

            _garage = MakeText(PanelRoot.transform, "Garasi", "",
                22, new Color(1f, 0.90f, 0.70f),
                TextAnchor.UpperLeft);
            _garage.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(_garage.rectTransform, new Vector2(28f, -276f),
                  new Vector2(964f, 64f), new Vector2(0f, 1f));

            for (int i = 0; i < 3; i++)
            {
                int kind = i;
                var button = MakeButton(PanelRoot.transform,
                    "UpgradeArmada" + i, "", 21,
                    new Color(0.42f, 0.30f, 0.16f, 0.98f));
                Place(button.GetComponent<RectTransform>(),
                      new Vector2(28f + i * 328f, -340f),
                      new Vector2(312f, 76f), new Vector2(0f, 1f));
                _upgradeButtons[i] = button;
                _upgradeLabels[i] =
                    button.GetComponentInChildren<Text>();
                button.onClick.AddListener(
                    () => PressUpgrade(kind));
            }

            _calendar = MakeText(PanelRoot.transform, "Kalender",
                "", 22, new Color(0.82f, 0.97f, 0.82f),
                TextAnchor.UpperLeft);
            _calendar.horizontalOverflow =
                HorizontalWrapMode.Wrap;
            Place(_calendar.rectTransform, new Vector2(28f, -424f),
                  new Vector2(964f, 124f), new Vector2(0f, 1f));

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
