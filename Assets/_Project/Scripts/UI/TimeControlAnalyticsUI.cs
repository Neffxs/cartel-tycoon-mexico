using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 31: bar Kontrol Waktu di HUD atas (di bawah bar
    /// saldo Clean/Dirty/Heat lama, yang tidak diubah) berisi
    /// tombol sentuh besar PAUSE / 1x / 2x / 3x + tab ANALITIK.
    /// Panel Analitik Keuangan menampilkan grafik batang
    /// pendapatan kotor harian, grafik garis efisiensi pencucian
    /// (7 hari terakhir dari buku harian Tahap 23), statistik
    /// pencuci, dan bar bangunan teratas. UI dibangun dari kode
    /// seperti tahap lain; refresh memakai waktu tak berskala
    /// agar panel tetap hidup saat game di-pause.
    /// </summary>
    public class TimeControlAnalyticsUI : MonoBehaviour
    {
        public GameObject BarRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;

        const int MaxBars = 7;
        const int MaxTopRows = 5;
        // Area grafik di dalam panel (koordinat lokal panel).
        const float ChartLeft = 64f;
        const float ChartBottom = 232f; // dari bawah panel
        const float ChartWidth = 592f;
        const float ChartHeight = 130f;

        TimeControlAnalyticsSystem _system;
        Text _summary;
        Text _chartInfo;
        readonly Image[] _speedImages = new Image[4];
        readonly Text[] _speedLabels = new Text[4];
        readonly Image[] _bars = new Image[MaxBars];
        readonly Text[] _barLabels = new Text[MaxBars];
        readonly Text[] _barValues = new Text[MaxBars];
        readonly Image[] _dots = new Image[MaxBars];
        readonly Image[] _segments = new Image[MaxBars - 1];
        readonly Text[] _topNames = new Text[MaxTopRows];
        readonly Image[] _topFills = new Image[MaxTopRows];
        readonly Text[] _topValues = new Text[MaxTopRows];
        bool _built;
        bool _subscribed;
        float _refreshTimer;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _system = TimeControlAnalyticsSystem.Instance;
            if (_system == null)
            {
                _system = FindFirstObjectByType
                    <TimeControlAnalyticsSystem>();
                if (_system != null) _system.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "BarKontrolWaktu");
            DestroyOld(canvas.transform, "PanelAnalitik");
            BuildBar(canvas.transform);
            BuildPanel(canvas.transform);
            Subscribe();
            PanelRoot.SetActive(false);
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            if (_system == null)
                _system = TimeControlAnalyticsSystem.Instance;
            if (_system != null)
                _system.OnTimeAnalyticsChanged += Refresh;
            _subscribed = _system != null;
        }

        void OnDestroy()
        {
            if (_system != null)
                _system.OnTimeAnalyticsChanged -= Refresh;
        }

        void Update()
        {
            // Tak berskala: panel & tombol tetap segar saat pause.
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
        /// <summary>Tekan tombol kecepatan 0/1/2/3 (sentuh & perekam).</summary>
        public bool PressSpeed(int speed) =>
            _system != null && _system.SetSpeed(speed);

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
                if (BarRoot != null)
                    BarRoot.transform.SetAsLastSibling();
            }
            Refresh();
        }

        public void ClosePanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(false);
            Refresh();
        }

        // --------------------------------------------------------- isi
        public void Refresh()
        {
            if (!_built || _system == null) return;

            string[] names = { "PAUSE", "1x", "2x", "3x" };
            for (int i = 0; i < 4; i++)
            {
                bool selected = _system.SelectedSpeed == i;
                if (_speedImages[i] != null)
                    _speedImages[i].color = selected
                        ? (i == 0 ? UiTheme.Crimson : UiTheme.Gold)
                        : UiTheme.Slate;
                if (_speedLabels[i] != null)
                    _speedLabels[i].text = selected
                        ? "[" + names[i] + "]" : names[i];
            }

            var ledger = DailyLedgerManager.Instance;
            var days = _system.ChartDays();
            var today = ledger != null ? ledger.Current : null;

            if (_summary != null)
            {
                var sb = new System.Text.StringBuilder();
                sb.Append("Kecepatan ")
                  .Append(_system.IsForcedPaused
                      ? "PAUSE (modal)"
                      : _system.SelectedSpeed == 0
                          ? "PAUSE" : _system.SelectedSpeed + "x")
                  .Append(" — Hari ")
                  .Append(ledger != null ? ledger.CurrentDay : 1)
                  .Append(" (")
                  .Append(ledger != null ? ledger.PhaseName : "-")
                  .Append(") — rata-rata pendapatan kotor $")
                  .Append(_system.AverageGrossIncome.ToString("N0"))
                  .Append("/hari.\n");
                sb.Append("Hari ini: kotor $")
                  .Append(today != null
                      ? today.GrossRevenue.ToString("N0") : "0")
                  .Append(", laba bersih $")
                  .Append(today != null
                      ? today.NetProfit.ToString("N0") : "0")
                  .Append(", efisiensi cuci ")
                  .Append(TimeControlAnalyticsSystem
                      .LaunderingEfficiencyPercent(today)
                      .ToString("F0"))
                  .Append("%.\n");
                sb.Append("Pencuci: ")
                  .Append(_system.LaunderingBuildingCount)
                  .Append(" gedung, rate rata-rata ")
                  .Append((_system.AverageLaunderingRate * 100f)
                      .ToString("F0"))
                  .Append("%, kapasitas $")
                  .Append(_system.LaunderingCapacityPerDay
                      .ToString("N0"))
                  .Append(" DirtyCash/hari.");
                _summary.text = sb.ToString();
            }

            RefreshChart(days);
            RefreshTopBuildings();
        }

        void RefreshChart(List<DailyLedgerManager.DayTotals> days)
        {
            int maxIncome = 1;
            foreach (var d in days)
                maxIncome = Mathf.Max(maxIncome, d.GrossRevenue);

            float slot = ChartWidth / MaxBars;
            var points = new Vector2[MaxBars];
            for (int i = 0; i < MaxBars; i++)
            {
                bool has = i < days.Count;
                var day = has ? days[i] : null;
                float barH = has
                    ? Mathf.Max(3f, ChartHeight *
                        day.GrossRevenue / (float)maxIncome)
                    : 0f;
                if (_bars[i] != null)
                {
                    _bars[i].gameObject.SetActive(has);
                    Place(_bars[i].rectTransform,
                          new Vector2(0f, 0f), new Vector2(0f, 0f),
                          new Vector2(ChartLeft + i * slot + 10f,
                                      ChartBottom),
                          new Vector2(slot - 20f, barH));
                    _bars[i].color = has &&
                        day.day == (DailyLedgerManager.Instance != null
                            ? DailyLedgerManager.Instance.CurrentDay : -1)
                        ? new Color(0.95f, 0.75f, 0.25f)
                        : new Color(0.25f, 0.75f, 0.40f);
                }
                if (_barLabels[i] != null)
                {
                    _barLabels[i].gameObject.SetActive(has);
                    _barLabels[i].text = has ? "H" + day.day : "";
                }
                if (_barValues[i] != null)
                {
                    _barValues[i].gameObject.SetActive(has);
                    _barValues[i].text = has
                        ? "$" + Compact(day.GrossRevenue) : "";
                    Place(_barValues[i].rectTransform,
                          new Vector2(0f, 0f), new Vector2(0.5f, 0f),
                          new Vector2(ChartLeft + i * slot + slot / 2f,
                                      ChartBottom + barH + 4f),
                          new Vector2(slot + 16f, 24f));
                }
                float eff = has
                    ? Mathf.Clamp01(TimeControlAnalyticsSystem
                        .LaunderingEfficiencyPercent(day) / 100f)
                    : 0f;
                points[i] = new Vector2(
                    ChartLeft + i * slot + slot / 2f,
                    ChartBottom + eff * ChartHeight);
                if (_dots[i] != null)
                {
                    _dots[i].gameObject.SetActive(has);
                    Place(_dots[i].rectTransform,
                          new Vector2(0f, 0f), new Vector2(0.5f, 0.5f),
                          points[i], new Vector2(13f, 13f));
                }
            }
            for (int i = 0; i < MaxBars - 1; i++)
            {
                bool has = i + 1 < days.Count;
                if (_segments[i] == null) continue;
                _segments[i].gameObject.SetActive(has);
                if (!has) continue;
                Vector2 delta = points[i + 1] - points[i];
                var rect = _segments[i].rectTransform;
                Place(rect, new Vector2(0f, 0f),
                      new Vector2(0f, 0.5f), points[i],
                      new Vector2(delta.magnitude, 4f));
                rect.localRotation = Quaternion.Euler(0f, 0f,
                    Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
            }
            if (_chartInfo != null)
                _chartInfo.text = days.Count <= 1
                    ? "Grafik terisi seiring hari berjalan — " +
                      "batang emas = hari ini."
                    : "Batang: pendapatan kotor/hari (emas = hari " +
                      "ini). Garis kuning: efisiensi pencucian " +
                      "(maks 100% di grafik).";
        }

        void RefreshTopBuildings()
        {
            var rows = _system.TopBuildings(MaxTopRows);
            int maxValue = 1;
            foreach (var r in rows)
                maxValue = Mathf.Max(maxValue, r.value);
            for (int i = 0; i < MaxTopRows; i++)
            {
                bool has = i < rows.Count;
                if (_topNames[i] != null)
                {
                    _topNames[i].gameObject.SetActive(has);
                    _topNames[i].text = has
                        ? (i + 1) + ". " + rows[i].name +
                          " Lv" + rows[i].level
                        : "";
                }
                if (_topFills[i] != null)
                {
                    _topFills[i].gameObject.SetActive(has);
                    float w = has
                        ? Mathf.Max(4f, 250f * rows[i].value /
                            (float)maxValue)
                        : 0f;
                    var rect = _topFills[i].rectTransform;
                    rect.sizeDelta = new Vector2(w, rect.sizeDelta.y);
                }
                if (_topValues[i] != null)
                {
                    _topValues[i].gameObject.SetActive(has);
                    _topValues[i].text = has ? rows[i].metric : "";
                }
            }
        }

        static string Compact(int value)
        {
            if (value >= 1000000)
                return (value / 1000000f).ToString("F1") + "jt";
            if (value >= 1000)
                return (value / 1000f).ToString("F1") + "rb";
            return value.ToString("N0");
        }

        // ------------------------------------------------------ bangun UI
        void BuildBar(Transform canvas)
        {
            BarRoot = new GameObject("BarKontrolWaktu",
                typeof(RectTransform), typeof(Image));
            BarRoot.transform.SetParent(canvas, false);
            // Tepat di bawah bar HUD saldo atas, agak ke kiri dari
            // tombol MODE FOTO; HUD lama tidak digeser/diubah.
            Place(BarRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                  new Vector2(-70f, -68f), new Vector2(492f, 56f));
            BarRoot.GetComponent<Image>().color =
                new Color(0.08f, 0.10f, 0.12f, 0.88f);
            var root = BarRoot.transform;

            string[] names = { "PAUSE", "1x", "2x", "3x" };
            float[] widths = { 104f, 72f, 72f, 72f };
            float x = 6f;
            for (int i = 0; i < 4; i++)
            {
                int speed = i;
                var btn = MakeButton(root, "TombolKecepatan" + i,
                    names[i], new Color(0.16f, 0.22f, 0.28f), 19);
                Place(btn.GetComponent<RectTransform>(),
                      new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                      new Vector2(x, 0f), new Vector2(widths[i], 48f));
                _speedImages[i] = btn.GetComponent<Image>();
                _speedLabels[i] = btn.GetComponentInChildren<Text>();
                btn.onClick.AddListener(() => PressSpeed(speed));
                x += widths[i] + 6f;
            }
            var analytics = MakeButton(root, "TombolAnalitik",
                "ANALITIK", new Color(0.14f, 0.45f, 0.55f), 17);
            Place(analytics.GetComponent<RectTransform>(),
                  new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                  new Vector2(x, 0f), new Vector2(126f, 48f));
            analytics.onClick.AddListener(TogglePanel);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelAnalitik",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(70f, 46f), new Vector2(720f, 520f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.05f, 0.11f, 0.13f, 0.97f);
            var root = PanelRoot.transform;

            var title = MakeText(root, "JudulAnalitik",
                "ANALITIK KEUANGAN", 23,
                new Color(0.55f, 0.90f, 1f));
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -10f),
                  new Vector2(676f, 38f));

            _summary = MakeText(root, "RingkasanAnalitik", "", 14,
                                Color.white);
            Place(_summary.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -44f),
                  new Vector2(676f, 52f));

            var chartTitle = MakeText(root, "JudulGrafik",
                "PENDAPATAN HARIAN & EFISIENSI PENCUCIAN (7 HARI)",
                16, new Color(1f, 0.85f, 0.40f));
            Place(chartTitle.rectTransform, new Vector2(0f, 0f),
                  new Vector2(0f, 0f),
                  new Vector2(22f, ChartBottom + ChartHeight + 34f),
                  new Vector2(676f, 28f));

            // Sumbu grafik.
            MakeLine(root, "SumbuKiri",
                     new Vector2(ChartLeft, ChartBottom),
                     new Vector2(3f, ChartHeight));
            MakeLine(root, "SumbuBawah",
                     new Vector2(ChartLeft, ChartBottom),
                     new Vector2(ChartWidth, 3f));
            var axisTop = MakeText(root, "LabelSumbuAtas", "100%",
                                   13, new Color(1f, 0.85f, 0.40f));
            Place(axisTop.rectTransform, new Vector2(0f, 0f),
                  new Vector2(1f, 0.5f),
                  new Vector2(ChartLeft - 6f,
                              ChartBottom + ChartHeight),
                  new Vector2(56f, 24f));
            var axisBottom = MakeText(root, "LabelSumbuBawah", "0%",
                                      13, new Color(1f, 0.85f, 0.40f));
            Place(axisBottom.rectTransform, new Vector2(0f, 0f),
                  new Vector2(1f, 0.5f),
                  new Vector2(ChartLeft - 6f, ChartBottom),
                  new Vector2(56f, 24f));

            float slot = ChartWidth / MaxBars;
            for (int i = 0; i < MaxBars; i++)
            {
                _bars[i] = MakeImage(root, "BatangHari" + i,
                    new Color(0.25f, 0.75f, 0.40f));
                _barLabels[i] = MakeText(root, "LabelHari" + i, "",
                    14, Color.white, TextAnchor.MiddleCenter);
                Place(_barLabels[i].rectTransform,
                      new Vector2(0f, 0f), new Vector2(0.5f, 1f),
                      new Vector2(ChartLeft + i * slot + slot / 2f,
                                  ChartBottom - 4f),
                      new Vector2(slot + 10f, 24f));
                _barValues[i] = MakeText(root, "NilaiHari" + i, "",
                    13, new Color(0.75f, 1f, 0.80f),
                    TextAnchor.MiddleCenter);
            }
            for (int i = 0; i < MaxBars - 1; i++)
                _segments[i] = MakeImage(root, "GarisEfisiensi" + i,
                    new Color(1f, 0.80f, 0.20f));
            for (int i = 0; i < MaxBars; i++)
                _dots[i] = MakeImage(root, "TitikEfisiensi" + i,
                    new Color(1f, 0.85f, 0.25f));

            _chartInfo = MakeText(root, "InfoGrafik", "", 13,
                new Color(0.80f, 0.90f, 0.95f));
            Place(_chartInfo.rectTransform, new Vector2(0f, 0f),
                  new Vector2(0f, 0f),
                  new Vector2(22f, ChartBottom - 54f),
                  new Vector2(676f, 26f));

            var topTitle = MakeText(root, "JudulBangunanTeratas",
                "BANGUNAN TERATAS (TOTAL UANG TERCATAT)", 16,
                new Color(1f, 0.85f, 0.40f));
            Place(topTitle.rectTransform, new Vector2(0f, 0f),
                  new Vector2(0f, 0f), new Vector2(22f, 150f),
                  new Vector2(676f, 28f));

            for (int i = 0; i < MaxTopRows; i++)
            {
                float y = 134f - i * 22f;
                _topNames[i] = MakeText(root, "NamaTeratas" + i, "",
                                        14, Color.white);
                Place(_topNames[i].rectTransform,
                      new Vector2(0f, 0f), new Vector2(0f, 0.5f),
                      new Vector2(22f, y), new Vector2(190f, 26f));
                var track = MakeImage(root, "RelTeratas" + i,
                    new Color(0.16f, 0.22f, 0.26f));
                Place(track.rectTransform, new Vector2(0f, 0f),
                      new Vector2(0f, 0.5f), new Vector2(216f, y),
                      new Vector2(250f, 18f));
                _topFills[i] = MakeImage(root, "IsiTeratas" + i,
                    new Color(0.20f, 0.65f, 0.85f));
                Place(_topFills[i].rectTransform,
                      new Vector2(0f, 0f), new Vector2(0f, 0.5f),
                      new Vector2(216f, y), new Vector2(4f, 18f));
                _topValues[i] = MakeText(root, "NilaiTeratas" + i,
                                         "", 13,
                                         new Color(0.85f, 0.95f, 1f));
                Place(_topValues[i].rectTransform,
                      new Vector2(0f, 0f), new Vector2(0f, 0.5f),
                      new Vector2(474f, y), new Vector2(228f, 26f));
            }

            var close = MakeButton(root, "TombolTutupAnalitik",
                "TUTUP", new Color(0.35f, 0.35f, 0.38f), 17);
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(0f, 2f), new Vector2(300f, 34f));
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

        static Image MakeImage(Transform parent, string name,
                               Color color)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        static void MakeLine(Transform parent, string name,
                             Vector2 pos, Vector2 size)
        {
            var line = MakeImage(parent, name,
                new Color(0.65f, 0.75f, 0.80f));
            Place(line.rectTransform, new Vector2(0f, 0f),
                  new Vector2(0f, 0f), pos, size);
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
