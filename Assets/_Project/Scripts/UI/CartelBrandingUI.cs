using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// Tahap 42: popup kustomisasi branding kartel. Pemain
    /// mengetik nama kartel, memilih 1 dari 12 emblem, dan
    /// memilih warna primer + sekunder tim; setiap pilihan
    /// langsung diterapkan (banner markas, truk, pesawat, kapal
    /// berubah warna saat itu juga) dan tersimpan. Tombol BRAND
    /// di atas tombol LEGACY di HUD; di Main Menu tombol yang
    /// sama tampil di bawah LEGACY kanan atas agar branding bisa
    /// diatur sebelum game mulai.
    /// </summary>
    public class CartelBrandingUI : MonoBehaviour
    {
        public GameObject PanelRoot { get; private set; }
        public GameObject ToggleRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public InputField NameInput { get; private set; }
        public string PreviewName => _previewName != null
            ? _previewName.text : "";

        static readonly string[] RandomPrefixes =
        {
            "Kartel", "Los", "La Familia", "Sindicato", "Clan",
        };
        static readonly string[] RandomSuffixes =
        {
            "El Faro", "del Desierto", "La Serpiente", "El Toro",
            "de la Luna", "El Cuervo", "del Rio", "La Corona",
            "El Halcon", "de Oro", "El Veneno", "del Valle",
        };

        Text _previewName;
        Text _previewInfo;
        Text _info;
        Text _toggleLabel;
        Image _previewStrip;
        Image _previewEmblem;
        Image _toggleImage;
        readonly Image[] _emblemButtons =
            new Image[CartelBrandingSystem.EmblemCount];
        readonly Image[] _primarySwatches =
            new Image[CartelBrandingSystem.Palette.Length];
        readonly Image[] _secondarySwatches =
            new Image[CartelBrandingSystem.Palette.Length];
        bool _initialized;
        bool _inMainMenu;

        void Awake() => Init(null);

        void Start() => Init(null);

        /// <summary>Bangun UI (idempoten; perekam memanggil manual).</summary>
        public void Init(Canvas canvas)
        {
            if (canvas == null)
                canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            var branding = CartelBrandingSystem.Instance;
            if (branding == null)
                branding =
                    FindFirstObjectByType<CartelBrandingSystem>();
            if (branding != null)
            {
                branding.Init();
                branding.OnBrandingChanged -= Refresh;
                branding.OnBrandingChanged += Refresh;
            }
            if (_initialized) { Refresh(); return; }
            _initialized = true;
            _inMainMenu =
                FindFirstObjectByType<MainMenuUI>() != null;
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            PanelRoot.SetActive(false);
            Refresh();
        }

        void OnDestroy()
        {
            var branding = CartelBrandingSystem.Instance;
            if (branding != null)
                branding.OnBrandingChanged -= Refresh;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Segarkan panel (perekam memanggil manual).</summary>
        public void Tick(float deltaTime)
        {
            if (IsPanelOpen) Refresh();
        }

        public void PressToggle()
        {
            if (PanelRoot == null) return;
            PanelRoot.SetActive(!PanelRoot.activeSelf);
            Refresh();
        }

        public void OpenPanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(true);
            Refresh();
        }

        public void ClosePanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(false);
        }

        // ---------------------------------------------- aksi pemain
        /// <summary>Terapkan nama dari kolom ketik.</summary>
        public void ApplyNameInput()
        {
            var branding = Branding();
            if (branding == null || NameInput == null) return;
            if (!branding.SetName(NameInput.text))
                NameInput.text = branding.CartelName;
            Refresh();
        }

        public void PressEmblem(int index)
        {
            var branding = Branding();
            if (branding != null) branding.SetEmblem(index);
            Refresh();
        }

        public void PressPrimary(int index)
        {
            var branding = Branding();
            if (branding != null) branding.SetPrimaryColor(index);
            Refresh();
        }

        public void PressSecondary(int index)
        {
            var branding = Branding();
            if (branding != null) branding.SetSecondaryColor(index);
            Refresh();
        }

        public void PressSwapColors()
        {
            var branding = Branding();
            if (branding != null) branding.SwapColors();
            Refresh();
        }

        public void PressRandomName()
        {
            var branding = Branding();
            if (branding == null) return;
            string name =
                RandomPrefixes[Random.Range(
                    0, RandomPrefixes.Length)] + " " +
                RandomSuffixes[Random.Range(
                    0, RandomSuffixes.Length)];
            branding.SetName(name);
            if (NameInput != null) NameInput.text = name;
            Refresh();
        }

        static CartelBrandingSystem Branding()
        {
            var branding = CartelBrandingSystem.Instance;
            if (branding == null)
                branding =
                    FindFirstObjectByType<CartelBrandingSystem>();
            if (branding != null) branding.Init();
            return branding;
        }

        /// <summary>Tulis ulang popup dari data branding nyata.</summary>
        public void Refresh()
        {
            var branding = Branding();
            if (branding == null) return;
            if (_toggleImage != null)
                _toggleImage.color = UiTheme.Slate;
            if (ToggleRoot != null)
                UiTheme.AccentBar(ToggleRoot,
                    UiTheme.MutedAccent(branding.PrimaryColor));
            if (_toggleLabel != null)
            {
                _toggleLabel.text = "BRAND";
                _toggleLabel.color = branding.SecondaryColor;
            }
            if (_previewStrip != null)
                _previewStrip.color = branding.PrimaryColor;
            if (_previewEmblem != null)
            {
                _previewEmblem.sprite =
                    CartelBrandingSystem.EmblemSprite(
                        branding.EmblemIndex);
                _previewEmblem.color = branding.SecondaryColor;
            }
            if (_previewName != null)
            {
                _previewName.text =
                    branding.CartelName.ToUpperInvariant();
                _previewName.color = branding.SecondaryColor;
            }
            if (_previewInfo != null)
            {
                _previewInfo.color = branding.SecondaryColor;
                _previewInfo.text = "Emblem " + branding.EmblemName +
                    "  •  utama " +
                    CartelBrandingSystem.ColorNames[
                        branding.PrimaryIndex] +
                    "  •  sekunder " +
                    CartelBrandingSystem.ColorNames[
                        branding.SecondaryIndex];
            }
            if (NameInput != null && !NameInput.isFocused &&
                NameInput.text != branding.CartelName)
                NameInput.text = branding.CartelName;
            for (int i = 0; i < _emblemButtons.Length; i++)
                if (_emblemButtons[i] != null)
                    _emblemButtons[i].color =
                        i == branding.EmblemIndex
                            ? new Color(0.95f, 0.72f, 0.16f, 1f)
                            : new Color(0.16f, 0.14f, 0.12f, 1f);
            for (int i = 0; i < _primarySwatches.Length; i++)
                if (_primarySwatches[i] != null)
                    _primarySwatches[i].color =
                        i == branding.PrimaryIndex
                            ? Color.white
                            : new Color(0.16f, 0.14f, 0.12f, 1f);
            for (int i = 0; i < _secondarySwatches.Length; i++)
                if (_secondarySwatches[i] != null)
                    _secondarySwatches[i].color =
                        i == branding.SecondaryIndex
                            ? Color.white
                            : new Color(0.16f, 0.14f, 0.12f, 1f);
            if (_info != null)
                _info.text = _inMainMenu
                    ? "Branding tersimpan dan langsung dipakai " +
                      "saat game dimulai."
                    : "Terwarnai sekarang: banner markas " +
                      (branding.BannerVisible
                          ? "(" + branding.HeadquartersName + ")"
                          : "(belum ada bangunan)") +
                      "  •  truk/van " +
                      branding.TintedTruckRenderers +
                      " bagian  •  pesawat " +
                      branding.TintedAircraftRenderers +
                      " bagian  •  kapal " +
                      branding.TintedBoatRenderers + " bagian";
        }

        // ------------------------------------------------------ UI
        void BuildToggle(Transform canvas)
        {
            var old = canvas.Find("TombolBranding");
            if (old != null) DestroyImmediate(old.gameObject);
            ToggleRoot = new GameObject("TombolBranding",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            if (_inMainMenu)
                // Kanan atas menu utama, di bawah tombol LEGACY.
                Place(ToggleRoot.GetComponent<RectTransform>(),
                      new Vector2(1f, 1f), new Vector2(1f, 1f),
                      new Vector2(-24f, -96f),
                      new Vector2(240f, 60f));
            else
                // Kolom kedua kiri, di atas tombol LEGACY.
                Place(ToggleRoot.GetComponent<RectTransform>(),
                      new Vector2(0f, 0f), new Vector2(0f, 0f),
                      new Vector2(166f, 544f),
                      new Vector2(150f, 52f));
            _toggleImage = ToggleRoot.GetComponent<Image>();
            UiTheme.StyleButton(
                ToggleRoot.GetComponent<Button>(),
                UiTheme.Slate, UiTheme.GoldSoft, pill: true);
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(PressToggle);
            _toggleLabel = MakeText(ToggleRoot.transform,
                "LabelBranding", "BRAND", 16, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            var old = canvas.Find("PanelBrandingKartel");
            if (old != null) DestroyImmediate(old.gameObject);
            PanelRoot = new GameObject("PanelBrandingKartel",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                  new Vector2(90f, 10f), new Vector2(860f, 640f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.07f, 0.06f, 0.08f, 0.97f);
            var root = PanelRoot.transform;

            var title = MakeText(root, "JudulBranding",
                "BRANDING KARTEL — NAMA, EMBLEM & WARNA ARMADA",
                23, new Color(0.98f, 0.80f, 0.30f),
                TextAnchor.MiddleLeft);
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(24f, -14f),
                  new Vector2(812f, 34f));

            // Strip pratinjau: persis banner markas di dunia.
            var strip = new GameObject("PratinjauBanner",
                typeof(RectTransform), typeof(Image));
            strip.transform.SetParent(root, false);
            Place(strip.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(24f, -56f), new Vector2(812f, 76f));
            _previewStrip = strip.GetComponent<Image>();
            var emblemGo = new GameObject("EmblemPratinjau",
                typeof(RectTransform), typeof(Image));
            emblemGo.transform.SetParent(strip.transform, false);
            Place(emblemGo.GetComponent<RectTransform>(),
                  new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                  new Vector2(16f, 0f), new Vector2(62f, 62f));
            _previewEmblem = emblemGo.GetComponent<Image>();
            _previewEmblem.preserveAspect = true;
            _previewEmblem.raycastTarget = false;
            _previewName = MakeText(strip.transform,
                "NamaPratinjau", "", 30, Color.white,
                TextAnchor.MiddleLeft);
            Place(_previewName.rectTransform, new Vector2(0f, 0.5f),
                  new Vector2(0f, 0.5f), new Vector2(92f, 8f),
                  new Vector2(700f, 40f));
            _previewInfo = MakeText(strip.transform,
                "InfoPratinjau", "", 15, Color.white,
                TextAnchor.MiddleLeft);
            _previewInfo.fontStyle = FontStyle.Normal;
            Place(_previewInfo.rectTransform, new Vector2(0f, 0.5f),
                  new Vector2(0f, 0.5f), new Vector2(92f, -24f),
                  new Vector2(700f, 24f));

            // Kolom ketik nama + nama acak.
            var nameLabel = MakeText(root, "LabelNamaKartel",
                "Nama kartel:", 17,
                new Color(0.94f, 0.91f, 0.84f),
                TextAnchor.MiddleLeft);
            Place(nameLabel.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(24f, -146f),
                  new Vector2(140f, 34f));
            BuildNameInput(root);
            MakeButton(root, "TombolNamaAcak", "NAMA ACAK",
                new Vector2(596f, -146f), new Vector2(150f, 44f),
                new Color(0.20f, 0.35f, 0.55f, 1f),
                PressRandomName);
            MakeButton(root, "TombolTukarWarna", "TUKAR WARNA",
                new Vector2(758f, -146f), new Vector2(150f, 44f),
                new Color(0.35f, 0.20f, 0.50f, 1f),
                PressSwapColors);

            // Grid 12 emblem (6 x 2).
            var emblemLabel = MakeText(root, "LabelEmblem",
                "Pilih emblem (12):", 17,
                new Color(0.94f, 0.91f, 0.84f),
                TextAnchor.MiddleLeft);
            Place(emblemLabel.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(24f, -202f),
                  new Vector2(300f, 30f));
            for (int i = 0; i < CartelBrandingSystem.EmblemCount; i++)
            {
                int index = i;
                int col = i % 6, row = i / 6;
                var cell = new GameObject("Emblem" + i,
                    typeof(RectTransform), typeof(Image),
                    typeof(Button));
                cell.transform.SetParent(root, false);
                Place(cell.GetComponent<RectTransform>(),
                      new Vector2(0f, 1f), new Vector2(0f, 1f),
                      new Vector2(24f + col * 137f,
                                  -236f - row * 82f),
                      new Vector2(128f, 78f));
                _emblemButtons[i] = cell.GetComponent<Image>();
                cell.GetComponent<Button>().onClick
                    .AddListener(() => PressEmblem(index));
                var icon = new GameObject("IkonEmblem" + i,
                    typeof(RectTransform), typeof(Image));
                icon.transform.SetParent(cell.transform, false);
                Place(icon.GetComponent<RectTransform>(),
                      new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                      new Vector2(0f, -4f), new Vector2(46f, 46f));
                var iconImage = icon.GetComponent<Image>();
                iconImage.sprite =
                    CartelBrandingSystem.EmblemSprite(i);
                iconImage.color = Color.white;
                iconImage.preserveAspect = true;
                iconImage.raycastTarget = false;
                var caption = MakeText(cell.transform,
                    "NamaEmblem" + i,
                    CartelBrandingSystem.EmblemNames[i], 13,
                    Color.white, TextAnchor.MiddleCenter);
                Place(caption.rectTransform, new Vector2(0.5f, 0f),
                      new Vector2(0.5f, 0f), new Vector2(0f, 2f),
                      new Vector2(124f, 22f));
            }

            // Dua baris swatch warna (primer + sekunder).
            BuildSwatchRow(root, "Warna utama armada & banner:",
                -402f, _primarySwatches, PressPrimary);
            BuildSwatchRow(root, "Warna sekunder aksen & emblem:",
                -474f, _secondarySwatches, PressSecondary);

            _info = MakeText(root, "InfoBranding", "", 15,
                new Color(0.80f, 0.86f, 0.92f),
                TextAnchor.MiddleLeft);
            _info.fontStyle = FontStyle.Normal;
            Place(_info.rectTransform, new Vector2(0f, 0f),
                  new Vector2(0f, 0f), new Vector2(24f, 18f),
                  new Vector2(620f, 44f));

            MakeButton(root, "TombolTutupBranding", "TUTUP",
                new Vector2(836f, -572f), new Vector2(150f, 52f),
                new Color(0.52f, 0.13f, 0.13f, 1f), ClosePanel);
        }

        void BuildNameInput(Transform root)
        {
            var go = new GameObject("InputNamaKartel",
                typeof(RectTransform), typeof(Image),
                typeof(InputField));
            go.transform.SetParent(root, false);
            Place(go.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(168f, -140f), new Vector2(414f, 48f));
            go.GetComponent<Image>().color =
                new Color(0.92f, 0.90f, 0.84f, 1f);
            NameInput = go.GetComponent<InputField>();
            NameInput.characterLimit =
                CartelBrandingSystem.MaxNameLength;

            var placeholder = MakeText(go.transform,
                "PlaceholderNama", "Ketik nama kartelmu...", 18,
                new Color(0.45f, 0.42f, 0.38f),
                TextAnchor.MiddleLeft);
            placeholder.fontStyle = FontStyle.Italic;
            Stretch(placeholder.rectTransform);
            placeholder.rectTransform.offsetMin =
                new Vector2(12f, 0f);

            var text = MakeText(go.transform, "TeksNama", "", 20,
                new Color(0.08f, 0.07f, 0.06f),
                TextAnchor.MiddleLeft);
            Stretch(text.rectTransform);
            text.rectTransform.offsetMin = new Vector2(12f, 0f);
            text.rectTransform.offsetMax = new Vector2(-12f, 0f);

            NameInput.textComponent = text;
            NameInput.placeholder = placeholder;
            NameInput.onEndEdit.AddListener(_ => ApplyNameInput());
        }

        void BuildSwatchRow(Transform root, string label, float y,
                            Image[] frames,
                            System.Action<int> onPress)
        {
            var text = MakeText(root, "Label" + label, label, 16,
                new Color(0.94f, 0.91f, 0.84f),
                TextAnchor.MiddleLeft);
            Place(text.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(24f, y),
                  new Vector2(420f, 26f));
            for (int i = 0; i < CartelBrandingSystem.Palette.Length;
                 i++)
            {
                int index = i;
                var frame = new GameObject("Swatch" + label + i,
                    typeof(RectTransform), typeof(Image),
                    typeof(Button));
                frame.transform.SetParent(root, false);
                Place(frame.GetComponent<RectTransform>(),
                      new Vector2(0f, 1f), new Vector2(0f, 1f),
                      new Vector2(24f + i * 68f, y - 30f),
                      new Vector2(60f, 40f));
                frames[i] = frame.GetComponent<Image>();
                frame.GetComponent<Button>().onClick
                    .AddListener(() => onPress(index));
                var chip = new GameObject("ChipWarna" + i,
                    typeof(RectTransform), typeof(Image));
                chip.transform.SetParent(frame.transform, false);
                var chipRect = chip.GetComponent<RectTransform>();
                Stretch(chipRect);
                chipRect.offsetMin = new Vector2(4f, 4f);
                chipRect.offsetMax = new Vector2(-4f, -4f);
                var chipImage = chip.GetComponent<Image>();
                chipImage.color = CartelBrandingSystem.Palette[i];
                chipImage.raycastTarget = false;
            }
        }

        void MakeButton(Transform root, string name, string label,
                        Vector2 posFromTopLeft, Vector2 size,
                        Color color,
                        UnityEngine.Events.UnityAction action)
        {
            // posFromTopLeft.x = tepi kanan tombol dari kiri panel.
            var go = new GameObject(name, typeof(RectTransform),
                typeof(Image), typeof(Button));
            go.transform.SetParent(root, false);
            Place(go.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(1f, 1f),
                  new Vector2(posFromTopLeft.x, posFromTopLeft.y),
                  size);
            go.GetComponent<Image>().color = color;
            go.GetComponent<Button>().onClick.AddListener(action);
            var text = MakeText(go.transform, "Label" + name, label,
                15, Color.white, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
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

        static Text MakeText(Transform parent, string name,
                             string content, int fontSize,
                             Color color, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>(
                "LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = anchor;
            text.text = content;
            text.raycastTarget = false;
            return text;
        }
    }
}
