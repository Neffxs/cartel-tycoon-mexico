using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 29: tombol KOTA di kiri (di atas WALI KOTA) +
    /// panel Kemakmuran Kota Netral &amp; Opini Penduduk. Pemain
    /// memilih kota, melihat kemakmuran/opini/permintaan barang,
    /// dan memasok Kopi/Alpukat/Bahan Bakar dengan CleanCash.
    /// Panel juga menampilkan efek nyata: pengali cap pencucian
    /// uang dan peluang laporan warga ke polisi. HUD lama tidak
    /// diubah; UI dibangun dari kode seperti tahap lain.
    /// </summary>
    public class TownProsperityUI : MonoBehaviour
    {
        public GameObject ToggleRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;

        TownProsperityManager _towns;
        Text _body;
        Text _townLabel;
        readonly Text[] _supplyLabels = new Text[3];
        bool _built;
        bool _subscribed;
        float _refreshTimer;
        int _townIndex = -1;

        public int SelectedTownIndex => _townIndex;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _towns = TownProsperityManager.Instance;
            if (_towns == null)
            {
                _towns = FindFirstObjectByType<TownProsperityManager>();
                if (_towns != null) _towns.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "TombolKota");
            DestroyOld(canvas.transform, "PanelKota");
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            Subscribe();
            PanelRoot.SetActive(false);
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            if (_towns == null)
                _towns = TownProsperityManager.Instance;
            if (_towns != null)
                _towns.OnTownChanged += Refresh;
            _subscribed = _towns != null;
        }

        void OnDestroy()
        {
            if (_towns != null)
                _towns.OnTownChanged -= Refresh;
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

        TownProsperityManager.Town Selected()
        {
            if (_towns == null || _towns.Towns.Count == 0) return null;
            if (_townIndex < 0)
            {
                _townIndex = 0;
                for (int i = 0; i < _towns.Towns.Count; i++)
                    if (_towns.Towns[i].RegionUnlocked)
                    {
                        _townIndex = i;
                        break;
                    }
            }
            _townIndex = ((_townIndex % _towns.Towns.Count) +
                          _towns.Towns.Count) % _towns.Towns.Count;
            return _towns.Towns[_townIndex];
        }

        public void CycleTown()
        {
            _townIndex++;
            Refresh();
        }

        /// <summary>Pilih kota tertentu (dipakai perekam preview).</summary>
        public void SelectTown(string regionName)
        {
            if (_towns == null) return;
            for (int i = 0; i < _towns.Towns.Count; i++)
                if (_towns.Towns[i].regionName == regionName)
                    _townIndex = i;
            Refresh();
        }

        public bool PressSupply(LegalGood good) =>
            _towns != null && _towns.TrySupply(Selected(), good);

        /// <summary>Pasok barang yang sedang diminta kota terpilih.</summary>
        public bool PressSupplyDemanded()
        {
            var town = Selected();
            return town != null && PressSupply(town.demandedGood);
        }

        // --------------------------------------------------------- isi
        public void Refresh()
        {
            if (!_built || _towns == null) return;
            var selected = Selected();
            if (_townLabel != null && selected != null)
                _townLabel.text = "KOTA: " + selected.regionName;
            for (int i = 0; i < 3; i++)
            {
                if (_supplyLabels[i] == null) continue;
                var good = (LegalGood)i;
                bool demanded = selected != null &&
                                selected.demandedGood == good;
                _supplyLabels[i].text =
                    TownProsperityManager.GoodName(good).ToUpperInvariant() +
                    " $" + TownProsperityManager.GoodCost(good)
                        .ToString("N0") + (demanded ? " ★" : "");
            }
            if (_body == null) return;

            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < _towns.Towns.Count; i++)
            {
                var t = _towns.Towns[i];
                sb.Append(i == _townIndex ? "> " : "  ")
                  .Append(t.regionName).Append(" (").Append(t.TierText)
                  .Append(") — kemakmuran ")
                  .Append(t.prosperity.ToString("F0"))
                  .Append("%, opini ").Append(t.opinion.ToString("F0"))
                  .Append("%, butuh ").Append(t.DemandText)
                  .Append(", pasokan ").Append(t.deliveries);
                if (!t.RegionUnlocked) sb.Append(" [TERKUNCI]");
                sb.Append('\n');
            }
            sb.Append("Cap cuci uang x")
              .Append(_towns.LaunderCapMultiplier.ToString("F2"))
              .Append(" (kemakmuran terbaik ")
              .Append(_towns.BestProsperityUnlocked.ToString("F0"))
              .Append("%) — peluang laporan warga ")
              .Append((_towns.CivilianTipChance * 100f).ToString("F0"))
              .Append("% (opini rata-rata ")
              .Append(_towns.AverageOpinionUnlocked.ToString("F0"))
              .Append("%).\n");
            sb.Append("Pasokan ").Append(_towns.TotalSupplies)
              .Append(" ($").Append(_towns.TotalSupplySpent.ToString("N0"))
              .Append("), laporan warga ").Append(_towns.TipsFired)
              .Append(" terjadi / ").Append(_towns.TipsSuppressed)
              .Append(" ditekan, baku tembak di kota ")
              .Append(_towns.GunfightsInTowns).Append(".\n");
            sb.Append("★ = barang yang diminta kota (bonus x1,5). ")
              .Append(_towns.LastMessage);
            _body.text = sb.ToString();
        }

        // ------------------------------------------------------ bangun UI
        void BuildToggle(Transform canvas)
        {
            ToggleRoot = new GameObject("TombolKota",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            Place(ToggleRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(8f, 484f), new Vector2(150f, 52f));
            ToggleRoot.GetComponent<Image>().color =
                new Color(0.16f, 0.48f, 0.30f, 0.95f);
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(TogglePanel);
            var label = MakeText(ToggleRoot.transform,
                "LabelKota", "KOTA", 17, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelKota",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(60f, 150f), new Vector2(700f, 530f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.04f, 0.14f, 0.08f, 0.97f);
            var root = PanelRoot.transform;

            var title = MakeText(root, "JudulKota",
                "KEMAKMURAN KOTA NETRAL & OPINI PENDUDUK", 22,
                new Color(0.65f, 1f, 0.75f));
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -12f),
                  new Vector2(656f, 40f));

            _body = MakeText(root, "IsiKota", "", 15, Color.white);
            Place(_body.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -56f),
                  new Vector2(656f, 280f));

            var townBtn = MakeButton(root, "TombolPilihKota",
                "KOTA: -", new Color(0.16f, 0.48f, 0.30f), 16);
            Place(townBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 136f), new Vector2(656f, 50f));
            _townLabel = townBtn.GetComponentInChildren<Text>();
            townBtn.onClick.AddListener(CycleTown);

            var colors = new[]
            {
                new Color(0.45f, 0.28f, 0.14f),
                new Color(0.30f, 0.55f, 0.22f),
                new Color(0.70f, 0.45f, 0.12f),
            };
            for (int i = 0; i < 3; i++)
            {
                var good = (LegalGood)i;
                var btn = MakeButton(root, "TombolPasok" + good,
                    TownProsperityManager.GoodName(good), colors[i], 16);
                Place(btn.GetComponent<RectTransform>(),
                      new Vector2(0f, 0f), new Vector2(0f, 0f),
                      new Vector2(22f + i * 224f, 76f),
                      new Vector2(208f, 50f));
                _supplyLabels[i] = btn.GetComponentInChildren<Text>();
                btn.onClick.AddListener(() => PressSupply(good));
            }

            var close = MakeButton(root, "TombolTutupKota",
                "TUTUP", new Color(0.35f, 0.35f, 0.38f), 17);
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(0f, 14f), new Vector2(320f, 50f));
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
