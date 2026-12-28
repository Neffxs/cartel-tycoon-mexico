using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// TAHAP 50 UI: tombol PETA TAKTIS di HUD membuka panel
    /// pilihan tampilan heatmap (Normal / Heat Polisi / Arus
    /// Logistik / Kemakmuran Kota) + legenda warna + info
    /// GameBalanceConfig.json (sumber file, biaya contoh,
    /// harga suap) dengan tombol MUAT ULANG JSON yang
    /// menerapkan editan file langsung tanpa restart.
    /// Chrome mengikuti bahasa Pengaturan Tahap 45.
    /// </summary>
    public class TacticalMapUI : MonoBehaviour
    {
        public GameObject TacticalButtonRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public string TitleText =>
            _title != null ? _title.text : "";
        public string LegendText =>
            _legend != null ? _legend.text : "";
        public string BalanceText =>
            _balance != null ? _balance.text : "";

        Text _title;
        Text _legend;
        Text _balance;
        Text _buttonLabel;
        readonly Button[] _modeButtons = new Button[4];
        readonly Text[] _modeLabels = new Text[4];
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
            GameBalanceConfig.Load();
            if (_built) { Refresh(); return; }
            _built = true;
            DestroyOld(canvas.transform, "TombolPetaTaktis");
            DestroyOld(canvas.transform, "PanelPetaTaktis");
            BuildButton(canvas.transform);
            BuildPanel(canvas.transform);
            Refresh();
        }

        static TacticalMapOverlaySystem System() =>
            TacticalMapOverlaySystem.Instance ??
            FindFirstObjectByType<TacticalMapOverlaySystem>();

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
        public void PressTacticalButton()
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

        /// <summary>Pilih mode 0..3 (Normal/Heat/Logistik/Makmur).</summary>
        public void PressMode(int mode)
        {
            var system = System();
            if (system == null) return;
            system.SetMode((TacticalMapMode)Mathf.Clamp(mode, 0, 3));
            Refresh();
        }

        /// <summary>Muat ulang GameBalanceConfig.json + terapkan.</summary>
        public void PressReloadBalance()
        {
            GameBalanceConfig.ReloadAndApply(
                forceApply: !Application.isPlaying);
            Refresh();
        }

        public void Refresh()
        {
            var system = System();
            var mode = system != null
                ? system.Mode : TacticalMapMode.Normal;
            if (_buttonLabel != null)
                _buttonLabel.text = English
                    ? "🗺 TACTICAL MAP" : "🗺 PETA TAKTIS";
            if (_title != null)
                _title.text = (English
                    ? "TACTICAL MAP — " : "PETA TAKTIS — ") +
                    TacticalMapOverlaySystem.ModeName(mode, English);
            string[] labels = English
                ? new[] { "NORMAL", "POLICE HEAT",
                          "LOGISTICS", "PROSPERITY" }
                : new[] { "NORMAL", "HEAT POLISI",
                          "LOGISTIK", "KEMAKMURAN" };
            for (int i = 0; i < 4; i++)
            {
                if (_modeLabels[i] != null)
                    _modeLabels[i].text =
                        (int)mode == i ? "▶ " + labels[i]
                                       : labels[i];
                if (_modeButtons[i] != null)
                    _modeButtons[i].GetComponent<Image>().color =
                        (int)mode == i
                            ? new Color(0.85f, 0.55f, 0.15f, 0.98f)
                            : new Color(0.22f, 0.30f, 0.38f, 0.97f);
            }
            if (_legend != null)
                _legend.text = mode switch
                {
                    TacticalMapMode.PoliceHeat => English
                        ? "■ green safe   ■ yellow watched   " +
                          "■ red hot — global Heat + hot " +
                          "buildings + checkpoints per region"
                        : "■ hijau aman   ■ kuning diawasi   " +
                          "■ merah panas — Heat global + " +
                          "gedung panas + pos per wilayah",
                    TacticalMapMode.LogisticsFlow => English
                        ? "■ blue quiet   ■ teal moving   " +
                          "■ orange busy — couriers/cash vans " +
                          "+ stored goods per region"
                        : "■ biru sepi   ■ tosca bergerak   " +
                          "■ oranye ramai — kurir/van uang + " +
                          "stok barang per wilayah",
                    TacticalMapMode.TownProsperity => English
                        ? "■ brown quiet   ■ gold growing   " +
                          "■ green prosperous — neutral-town " +
                          "prosperity & opinion"
                        : "■ cokelat sepi   ■ emas berkembang   " +
                          "■ hijau makmur — kemakmuran & " +
                          "opini kota netral",
                    _ => English
                        ? "Normal map, no overlay. Pick a " +
                          "heatmap above."
                        : "Peta biasa tanpa overlay. Pilih " +
                          "heatmap di atas.",
                };
            if (_balance != null)
            {
                var cfg = GameBalanceConfig.Current;
                var farm = cfg.EntryFor("Farm");
                var lab = cfg.EntryFor("Lab");
                var launder = cfg.EntryFor("Laundromat");
                _balance.text =
                    "GameBalanceConfig.json — " +
                    GameBalanceConfig.Source + "\n" +
                    (English ? "Farm $" : "Farm $") +
                    (farm != null ? farm.buildCost : 0) +
                    " / " + (farm != null
                        ? farm.productionIntervalSeconds : 0f)
                        .ToString("F1") + "s   Lab $" +
                    (lab != null ? lab.buildCost : 0) +
                    " / " + (lab != null
                        ? lab.productionIntervalSeconds : 0f)
                        .ToString("F1") + "s   Laundromat $" +
                    (launder != null ? launder.buildCost : 0) +
                    "\n" + (English
                        ? "Official bribe base $"
                        : "Suap pejabat dasar $") +
                    cfg.bribe.officialBaseCost +
                    (English ? "  checkpoint bribe $"
                             : "  suap pos $") +
                    cfg.bribe.checkpointBaseCost +
                    " + $" + cfg.bribe.checkpointPerStar +
                    (English ? "/star   reloads "
                             : "/bintang   muat ulang ") +
                    GameBalanceConfig.ReloadCount + "x";
            }
        }

        // -------------------------------------------------- bangun UI
        void BuildButton(Transform canvas)
        {
            var button = MakeButton(canvas, "TombolPetaTaktis",
                "🗺 PETA TAKTIS", 22,
                new Color(0.16f, 0.38f, 0.42f, 0.97f));
            TacticalButtonRoot = button.gameObject;
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            // Di atas tombol KORAN Tahap 49 (y 162 + 56 + 10).
            rect.anchoredPosition = new Vector2(-24f, 228f);
            rect.sizeDelta = new Vector2(205f, 56f);
            _buttonLabel = button.GetComponentInChildren<Text>();
            button.onClick.AddListener(PressTacticalButton);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelPetaTaktis",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            var rect = PanelRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax =
                new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 40f);
            rect.sizeDelta = new Vector2(980f, 470f);
            PanelRoot.GetComponent<Image>().color =
                new Color(0.10f, 0.14f, 0.18f, 0.97f);

            _title = MakeText(PanelRoot.transform, "Judul", "",
                34, new Color(1f, 0.85f, 0.45f),
                TextAnchor.MiddleLeft);
            Place(_title.rectTransform, new Vector2(28f, -18f),
                  new Vector2(800f, 52f), new Vector2(0f, 1f));

            var close = MakeButton(PanelRoot.transform, "Tutup",
                "✕", 28, new Color(0.55f, 0.20f, 0.16f, 0.98f));
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(-20f, -16f), new Vector2(64f, 52f),
                  new Vector2(1f, 1f));
            close.onClick.AddListener(ClosePanel);

            for (int i = 0; i < 4; i++)
            {
                int mode = i;
                var button = MakeButton(PanelRoot.transform,
                    "ModeTaktis" + i, "", 24,
                    new Color(0.22f, 0.30f, 0.38f, 0.97f));
                Place(button.GetComponent<RectTransform>(),
                      new Vector2(28f + i * 238f, -92f),
                      new Vector2(224f, 64f), new Vector2(0f, 1f));
                _modeButtons[i] = button;
                _modeLabels[i] =
                    button.GetComponentInChildren<Text>();
                button.onClick.AddListener(
                    () => PressMode(mode));
            }

            _legend = MakeText(PanelRoot.transform, "Legenda", "",
                23, new Color(0.92f, 0.95f, 0.97f),
                TextAnchor.UpperLeft);
            _legend.horizontalOverflow =
                HorizontalWrapMode.Wrap;
            Place(_legend.rectTransform, new Vector2(28f, -178f),
                  new Vector2(924f, 84f), new Vector2(0f, 1f));

            _balance = MakeText(PanelRoot.transform, "Balancing",
                "", 22, new Color(0.75f, 0.92f, 0.80f),
                TextAnchor.UpperLeft);
            _balance.horizontalOverflow =
                HorizontalWrapMode.Wrap;
            Place(_balance.rectTransform, new Vector2(28f, -272f),
                  new Vector2(924f, 104f), new Vector2(0f, 1f));

            var reload = MakeButton(PanelRoot.transform,
                "MuatUlangJson", "↻ MUAT ULANG JSON", 24,
                new Color(0.18f, 0.48f, 0.30f, 0.98f));
            Place(reload.GetComponent<RectTransform>(),
                  new Vector2(28f, -392f), new Vector2(360f, 58f),
                  new Vector2(0f, 1f));
            reload.onClick.AddListener(PressReloadBalance);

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
