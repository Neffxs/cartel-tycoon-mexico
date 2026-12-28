using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 39: layar Custom Scenario — input Map Seed
    /// alfanumerik + slider CleanCash awal, multiplier agresi
    /// polisi, dan jumlah kartel rival. Di menu utama tombolnya
    /// "SKENARIO KUSTOM" dan aksinya memulai sesi Career baru
    /// dengan konfigurasi itu; di dalam game tombol SKENARIO
    /// membuka panel yang sama untuk regenerasi peta seed +
    /// panen node resource / dagang situs kota terdekat bangunan.
    /// Menu New Game lama tidak diubah; UI dari kode.
    /// </summary>
    public class CustomScenarioUI : MonoBehaviour
    {
        public GameObject ToggleRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public bool MenuMode { get; private set; }
        public InputField SeedInput { get; private set; }
        public Slider CleanSlider { get; private set; }
        public Slider PoliceSlider { get; private set; }
        public Slider RivalSlider { get; private set; }

        CustomScenarioSystem _scenario;
        Text _toggleLabel;
        Text _body;
        Text _cleanValue;
        Text _policeValue;
        Text _rivalValue;
        Text _applyLabel;
        bool _built;
        bool _subscribed;
        float _refreshTimer;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _scenario = CustomScenarioSystem.Instance;
            if (_scenario == null)
            {
                _scenario =
                    FindFirstObjectByType<CustomScenarioSystem>();
                if (_scenario != null) _scenario.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;
            MenuMode = FindFirstObjectByType<MainMenuUI>() != null;

            DestroyOld(canvas.transform, "TombolSkenario");
            DestroyOld(canvas.transform, "PanelSkenario");
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            Subscribe();
            PanelRoot.SetActive(false);
            SyncFromSystem();
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            if (_scenario == null)
                _scenario = CustomScenarioSystem.Instance;
            if (_scenario != null)
                _scenario.OnScenarioChanged += Refresh;
            _subscribed = _scenario != null;
        }

        void OnDestroy()
        {
            if (_scenario != null)
                _scenario.OnScenarioChanged -= Refresh;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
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
            SyncFromSystem();
            Refresh();
        }

        public void ClosePanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(false);
            Refresh();
        }

        /// <summary>Isi kontrol dari konfigurasi sistem aktif.</summary>
        public void SyncFromSystem()
        {
            if (_scenario == null || SeedInput == null) return;
            SeedInput.text = _scenario.Seed;
            CleanSlider.value = _scenario.StartingCleanCash;
            PoliceSlider.value = _scenario.PoliceAggression;
            RivalSlider.value = _scenario.RivalCount;
            RefreshValues();
        }

        /// <summary>Set kontrol manual (perekam / preset).</summary>
        public void SetValues(string seed, int startingCleanCash,
                              float policeAggression, int rivalCount)
        {
            if (SeedInput == null) return;
            SeedInput.text = CustomScenarioSystem.SanitizeSeed(seed);
            CleanSlider.value = startingCleanCash;
            PoliceSlider.value = policeAggression;
            RivalSlider.value = rivalCount;
            RefreshValues();
        }

        public string CurrentSeed =>
            CustomScenarioSystem.SanitizeSeed(
                SeedInput != null ? SeedInput.text : "");
        public int CurrentCleanCash =>
            Mathf.RoundToInt(CleanSlider.value / 500f) * 500;
        public float CurrentPolice =>
            Mathf.Round(PoliceSlider.value * 10f) / 10f;
        public int CurrentRivals => Mathf.RoundToInt(RivalSlider.value);

        /// <summary>Tombol ACAK: seed alfanumerik baru.</summary>
        public string PressRandomSeed()
        {
            string seed = CustomScenarioSystem.RandomSeed();
            if (SeedInput != null) SeedInput.text = seed;
            Refresh();
            return seed;
        }

        /// <summary>
        /// Terapkan di dalam game: regenerasi node/kota dari seed +
        /// multiplier baru, kas berjalan tidak direset.
        /// </summary>
        public bool PressApply()
        {
            if (_scenario == null) return false;
            _scenario.ApplyScenario(CurrentSeed, CurrentCleanCash,
                                    CurrentPolice, CurrentRivals,
                                    false);
            SyncFromSystem();
            Refresh();
            return true;
        }

        /// <summary>
        /// Mulai sesi baru dengan skenario ini (jalur menu utama):
        /// konfigurasi dibawa GameSession, SaveLoadManager
        /// menerapkannya termasuk CleanCash awal saat NewGame.
        /// Di perekam (tidak playing) diterapkan langsung.
        /// </summary>
        public bool PressStartWithScenario()
        {
            GameSession.HasCustomScenario = true;
            GameSession.ScenarioSeed = CurrentSeed;
            GameSession.ScenarioStartingCleanCash = CurrentCleanCash;
            GameSession.ScenarioPoliceAggression = CurrentPolice;
            GameSession.ScenarioRivalCount = CurrentRivals;
            GameSession.Mode = GameMode.Career;
            GameSession.PendingAction = GameSession.Pending.NewGame;
            Debug.Log("TAHAP39_MENU seed=" + CurrentSeed +
                      " clean=$" + CurrentCleanCash +
                      " polisi=x" + CurrentPolice.ToString("F1") +
                      " rival=" + CurrentRivals);
            if (Application.isPlaying)
                MainMenuUI.LoadSceneAsyncSafe(this, "Main");
            else if (_scenario != null)
                _scenario.ApplyScenario(CurrentSeed, CurrentCleanCash,
                                        CurrentPolice, CurrentRivals,
                                        true);
            SyncFromSystem();
            Refresh();
            return true;
        }

        public bool PressHarvest()
        {
            bool ok = _scenario != null && _scenario.PressHarvest();
            Refresh();
            return ok;
        }

        public bool PressTrade()
        {
            bool ok = _scenario != null && _scenario.PressTrade();
            Refresh();
            return ok;
        }

        // ------------------------------------------------------ refresh
        void RefreshValues()
        {
            if (_cleanValue != null)
                _cleanValue.text =
                    "$" + CurrentCleanCash.ToString("N0");
            if (_policeValue != null)
                _policeValue.text =
                    "x" + CurrentPolice.ToString("F1");
            if (_rivalValue != null)
                _rivalValue.text = CurrentRivals + " kartel";
        }

        public void Refresh()
        {
            if (!_built) return;
            if (_scenario == null)
                _scenario = CustomScenarioSystem.Instance;
            if (_scenario == null) return;
            RefreshValues();

            if (_toggleLabel != null)
                _toggleLabel.text = MenuMode
                    ? "SKENARIO KUSTOM"
                    : "SKENARIO " + _scenario.Seed;
            if (_applyLabel != null)
                _applyLabel.text = MenuMode
                    ? "MULAI DENGAN SKENARIO INI"
                    : "TERAPKAN SEED & MULTIPLIER";
            if (_body == null) return;

            var body = new System.Text.StringBuilder();
            body.Append("Seed aktif ").Append(_scenario.Seed)
                .Append(": ").Append(_scenario.ResourceCount)
                .Append(" node resource + ")
                .Append(_scenario.TownCount)
                .Append(" situs kota (seed sama = peta sama persis).\n");
            var node = _scenario.ReadyResourceNode();
            var town = _scenario.ReadyTownSite();
            body.Append(node != null
                ? "Node siap panen: " + node.kind + " x" +
                  node.richness + " (+$" +
                  (300 * node.richness).ToString("N0") +
                  " DirtyCash).\n"
                : "Node siap panen: belum ada dekat bangunan " +
                  "(bangun di dekat kristal berwarna).\n");
            body.Append(town != null
                ? "Kota siap dagang: " + town.kind + " x" +
                  town.richness + " (+$" +
                  (200 * town.richness).ToString("N0") +
                  " CleanCash legal).\n"
                : "Kota siap dagang: belum ada dekat bangunan.\n");
            body.Append("Statistik: panen ")
                .Append(_scenario.Harvests).Append("x ($")
                .Append(_scenario.TotalHarvestDirty.ToString("N0"))
                .Append(" Dirty), dagang ")
                .Append(_scenario.Trades).Append("x ($")
                .Append(_scenario.TotalTradeClean.ToString("N0"))
                .Append(" Clean).");
            if (!string.IsNullOrEmpty(_scenario.LastMessage))
                body.Append("\n").Append(_scenario.LastMessage);
            _body.text = body.ToString();
        }

        // ------------------------------------------------------ bangun UI
        void BuildToggle(Transform canvas)
        {
            ToggleRoot = new GameObject("TombolSkenario",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            if (MenuMode)
                // Kanan atas menu utama, di bawah SETTINGS
                // (dulu menumpuk tombol LEGACY di titik sama).
                Place(ToggleRoot.GetComponent<RectTransform>(),
                      new Vector2(1f, 1f), new Vector2(1f, 1f),
                      new Vector2(-24f, -240f), new Vector2(240f, 60f));
            else
                // Kolom kedua kiri, di atas tombol KRIPTO Tahap 38.
                Place(ToggleRoot.GetComponent<RectTransform>(),
                      new Vector2(0f, 0f), new Vector2(0f, 0f),
                      new Vector2(166f, 364f), new Vector2(150f, 52f));
            UiTheme.StyleButton(
                ToggleRoot.GetComponent<Button>(),
                UiTheme.Slate, UiTheme.GoldSoft, pill: true);
            UiTheme.AccentBar(ToggleRoot, UiTheme.Emerald);
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(TogglePanel);
            _toggleLabel = MakeText(ToggleRoot.transform,
                "LabelSkenario", "SKENARIO", 16, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelSkenario",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            if (MenuMode)
                Place(PanelRoot.GetComponent<RectTransform>(),
                      new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                      new Vector2(190f, 0f), new Vector2(700f, 580f));
            else
                Place(PanelRoot.GetComponent<RectTransform>(),
                      new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                      new Vector2(60f, 190f), new Vector2(700f, 520f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.03f, 0.10f, 0.09f, 0.97f);
            var root = PanelRoot.transform;

            var title = MakeText(root, "JudulSkenario",
                "SKENARIO KUSTOM — MAP SEED", 22,
                new Color(0.45f, 0.95f, 0.85f));
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -12f),
                  new Vector2(656f, 36f));

            // Baris seed: label + input alfanumerik + tombol ACAK.
            var seedLabel = MakeText(root, "LabelSeed", "Kode Peta:",
                                     17, Color.white);
            Place(seedLabel.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -58f),
                  new Vector2(120f, 44f));
            SeedInput = MakeInput(root, "InputSeed");
            Place(SeedInput.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(146f, -58f), new Vector2(360f, 44f));
            SeedInput.onValueChanged.AddListener(_ => Refresh());
            var randomBtn = MakeButton(root, "TombolAcakSeed",
                "ACAK SEED", new Color(0.16f, 0.48f, 0.44f), 17);
            Place(randomBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(518f, -58f), new Vector2(160f, 44f));
            randomBtn.onClick.AddListener(() => PressRandomSeed());

            // Tiga slider kustomisasi.
            CleanSlider = MakeSliderRow(root, "CleanCash awal",
                -118f, 500f, 50000f,
                CustomScenarioSystem.DefaultStartingCleanCash, false,
                out _cleanValue);
            PoliceSlider = MakeSliderRow(root, "Agresi polisi",
                -172f, 0.5f, 3f,
                CustomScenarioSystem.DefaultPoliceAggression, false,
                out _policeValue);
            RivalSlider = MakeSliderRow(root, "Kartel rival",
                -226f, 0f, 6f,
                CustomScenarioSystem.DefaultRivalCount, true,
                out _rivalValue);

            _body = MakeText(root, "IsiSkenario", "", 14, Color.white);
            Place(_body.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -282f),
                  new Vector2(656f, 108f));

            var applyBtn = MakeButton(root, "TombolTerapkanSkenario",
                "TERAPKAN", new Color(0.14f, 0.55f, 0.34f), 18);
            Place(applyBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 76f), new Vector2(320f, 52f));
            _applyLabel = applyBtn.GetComponentInChildren<Text>();
            applyBtn.onClick.AddListener(() =>
            {
                if (MenuMode) PressStartWithScenario();
                else PressApply();
            });

            var close = MakeButton(root, "TombolTutupSkenario",
                "TUTUP", new Color(0.65f, 0.16f, 0.16f), 19);
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 76f), new Vector2(320f, 52f));
            close.onClick.AddListener(ClosePanel);

            var harvestBtn = MakeButton(root, "TombolPanenNode",
                "PANEN NODE", new Color(0.45f, 0.38f, 0.08f), 17);
            Place(harvestBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 14f), new Vector2(320f, 50f));
            harvestBtn.onClick.AddListener(() => PressHarvest());

            var tradeBtn = MakeButton(root, "TombolDagangKota",
                "DAGANG KOTA", new Color(0.55f, 0.30f, 0.10f), 17);
            Place(tradeBtn.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 14f), new Vector2(320f, 50f));
            tradeBtn.onClick.AddListener(() => PressTrade());
        }

        Slider MakeSliderRow(Transform root, string label, float y,
                             float min, float max, float value,
                             bool whole, out Text valueText)
        {
            var name = MakeText(root, "Label" + label, label, 17,
                                Color.white);
            Place(name.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, y),
                  new Vector2(170f, 40f));
            var slider = MakeSlider(root, "Slider" + label, min, max,
                                    value, whole);
            Place(slider.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(196f, y), new Vector2(340f, 40f));
            slider.onValueChanged.AddListener(_ => Refresh());
            valueText = MakeText(root, "Nilai" + label, "", 18,
                                 new Color(1f, 0.88f, 0.45f));
            Place(valueText.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(548f, y),
                  new Vector2(130f, 40f));
            return slider;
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

        static InputField MakeInput(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Image), typeof(InputField));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color =
                new Color(0.92f, 0.90f, 0.82f, 1f);
            var text = MakeText(go.transform, "Text", "", 24,
                                new Color(0.08f, 0.08f, 0.08f),
                                TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
            text.raycastTarget = true;
            var placeholder = MakeText(go.transform, "Placeholder",
                "MIS. SINALOA77", 20,
                new Color(0.45f, 0.43f, 0.38f),
                TextAnchor.MiddleCenter);
            Stretch(placeholder.rectTransform);
            var input = go.GetComponent<InputField>();
            input.textComponent = text;
            input.placeholder = placeholder;
            input.characterLimit = 16;
            input.contentType = InputField.ContentType.Alphanumeric;
            return input;
        }

        static Slider MakeSlider(Transform parent, string name,
                                 float min, float max, float value,
                                 bool whole)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Slider));
            go.transform.SetParent(parent, false);

            var bg = new GameObject("Background",
                typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(go.transform, false);
            var bgRect = bg.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0f, 0.3f);
            bgRect.anchorMax = new Vector2(1f, 0.7f);
            bgRect.offsetMin = bgRect.offsetMax = Vector2.zero;
            bg.GetComponent<Image>().color =
                new Color(0.25f, 0.28f, 0.26f, 1f);

            var fillArea = new GameObject("Fill Area",
                typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            var faRect = fillArea.GetComponent<RectTransform>();
            faRect.anchorMin = new Vector2(0f, 0.3f);
            faRect.anchorMax = new Vector2(1f, 0.7f);
            faRect.offsetMin = new Vector2(4f, 0f);
            faRect.offsetMax = new Vector2(-14f, 0f);
            var fill = new GameObject("Fill", typeof(RectTransform),
                                      typeof(Image));
            fill.transform.SetParent(fillArea.transform, false);
            var fillRect = fill.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            fill.GetComponent<Image>().color =
                new Color(0.25f, 0.85f, 0.70f, 1f);

            var handleArea = new GameObject("Handle Slide Area",
                typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            var haRect = handleArea.GetComponent<RectTransform>();
            haRect.anchorMin = Vector2.zero;
            haRect.anchorMax = Vector2.one;
            haRect.offsetMin = new Vector2(10f, 0f);
            haRect.offsetMax = new Vector2(-10f, 0f);
            var handle = new GameObject("Handle",
                typeof(RectTransform), typeof(Image));
            handle.transform.SetParent(handleArea.transform, false);
            handle.GetComponent<RectTransform>().sizeDelta =
                new Vector2(26f, 26f);
            handle.GetComponent<Image>().color = Color.white;

            var slider = go.GetComponent<Slider>();
            slider.fillRect = fillRect;
            slider.handleRect =
                handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = min;
            slider.maxValue = max;
            slider.wholeNumbers = whole;
            slider.value = value;
            return slider;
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
