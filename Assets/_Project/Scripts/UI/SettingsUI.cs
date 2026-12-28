using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// Tahap 45: modal Pengaturan Lengkap + Menu Jeda.
    /// - Scene Main: tombol JEDA di kolom keempat baris HALL
    ///   membuka Menu Jeda (waktu berhenti lewat
    ///   TimeControlAnalyticsSystem.SetMenuPause, pilihan
    ///   kecepatan pemain tidak hilang): LANJUTKAN /
    ///   PENGATURAN / MENU UTAMA.
    /// - Scene MainMenu: tombol PENGATURAN kanan atas di bawah
    ///   BRAND membuka modal yang sama sebelum game mulai.
    /// Modal: slider Volume Master/Musik/SFX, slider
    /// sensitivitas geser &amp; zoom sentuh, preset Grafis URP
    /// Rendah/Sedang/Tinggi, pilihan bahasa Bahasa Indonesia /
    /// English yang langsung mengganti teks modal, Menu Jeda,
    /// tombol JEDA/PENGATURAN, dan Menu Utama seketika.
    /// Semua pilihan nyata lewat GameSettingsManager dan
    /// tersimpan (PlayerPrefs + save JSON).
    /// Tahap 46: baris Kode Simpanan di modal yang sama —
    /// EKSPOR KODE menyalin kode Base64 (GZip JSON save) ke
    /// clipboard, IMPOR KODE memvalidasi lalu memuat kode dari
    /// kolom teks / clipboard (SaveLoadManager).
    /// </summary>
    public class SettingsUI : MonoBehaviour
    {
        public GameObject PanelRoot { get; private set; }
        public GameObject PauseRoot { get; private set; }
        public GameObject ToggleRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public bool IsPauseOpen =>
            PauseRoot != null && PauseRoot.activeSelf;
        public bool InMainMenu => _inMainMenu;
        public string TitleText => _title != null ? _title.text : "";
        public string InfoText => _info != null ? _info.text : "";
        public Slider MasterSlider { get; private set; }
        public Slider MusicSlider { get; private set; }
        public Slider SfxSlider { get; private set; }
        public Slider PanSlider { get; private set; }
        public Slider ZoomSlider { get; private set; }
        // Tahap 46: kode simpanan Base64.
        public InputField CodeInput { get; private set; }
        public string LastExportedCode { get; private set; } = "";
        public string CodeStatusText => _codeStatusText;

        Text _title;
        Text _info;
        Text _toggleLabel;
        Text _pauseTitle;
        Text _resumeLabel;
        Text _pauseSettingsLabel;
        Text _pauseMenuLabel;
        Text _closeLabel;
        Text _resetLabel;
        Text _codeLabel;
        Text _exportLabel;
        Text _importLabel;
        Text _codeStatus;
        string _codeStatusText = "";
        readonly Text[] _rowLabels = new Text[7];
        readonly Text[] _qualityLabels = new Text[3];
        readonly Image[] _qualityImages = new Image[3];
        readonly Image[] _languageImages = new Image[2];
        bool _initialized;
        bool _inMainMenu;

        GameSettingsManager Settings =>
            GameSettingsManager.Instance != null
                ? GameSettingsManager.Instance
                : FindFirstObjectByType<GameSettingsManager>();

        void Awake() => Init(null);

        void Start() => Init(null);

        /// <summary>Bangun UI (idempoten; perekam manual).</summary>
        public void Init(Canvas canvas)
        {
            if (canvas == null)
                canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            var settings = Settings;
            if (settings != null)
            {
                settings.Init();
                settings.OnSettingsChanged -= Refresh;
                settings.OnSettingsChanged += Refresh;
            }
            if (_initialized) { Refresh(); return; }
            _initialized = true;
            _inMainMenu =
                FindFirstObjectByType<MainMenuUI>() != null;
            EnsureSaveLoadManager();
            BuildToggle(canvas.transform);
            if (!_inMainMenu) BuildPause(canvas.transform);
            BuildPanel(canvas.transform);
            if (PauseRoot != null) PauseRoot.SetActive(false);
            PanelRoot.SetActive(false);
            Refresh();
        }

        static SaveLoadManager EnsureSaveLoadManager()
        {
            var manager = SaveLoadManager.Instance != null
                ? SaveLoadManager.Instance
                : FindFirstObjectByType<SaveLoadManager>();
            if (manager == null)
            {
                // Menu utama: manager hanya untuk ekspor/impor
                // file save; ekspor tidak menimpa save (guard
                // scene Main di SaveLoadManager Tahap 46).
                var go = new GameObject("Tahap46SaveLoad");
                manager = go.AddComponent<SaveLoadManager>();
            }
            manager.Init();
            return manager;
        }

        void OnDestroy()
        {
            var settings = GameSettingsManager.Instance;
            if (settings != null)
                settings.OnSettingsChanged -= Refresh;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        public void Tick(float deltaTime)
        {
            // Teks mengikuti bahasa aktif; Refresh murah dan
            // hanya saat modal/jeda terbuka.
            if (IsPanelOpen || IsPauseOpen) Refresh();
        }

        // --------------------------------------------------- aksi jeda
        /// <summary>Tombol JEDA (Main) / PENGATURAN (MainMenu).</summary>
        public void PressToggle()
        {
            if (_inMainMenu)
            {
                PanelRoot.SetActive(!PanelRoot.activeSelf);
                if (PanelRoot.activeSelf) UpdateCodeStatusDefault();
                Refresh();
                return;
            }
            if (IsPauseOpen || IsPanelOpen) PressResume();
            else OpenPause();
        }

        public void OpenPause()
        {
            if (PauseRoot != null) PauseRoot.SetActive(true);
            if (PanelRoot != null) PanelRoot.SetActive(false);
            SetMenuPaused(true);
            Refresh();
        }

        /// <summary>LANJUTKAN: tutup jeda+modal, waktu jalan lagi
        /// sesuai pilihan kecepatan pemain Tahap 31.</summary>
        public void PressResume()
        {
            if (PauseRoot != null) PauseRoot.SetActive(false);
            if (PanelRoot != null) PanelRoot.SetActive(false);
            SetMenuPaused(false);
            Refresh();
        }

        /// <summary>PENGATURAN dari Menu Jeda (jeda tetap berlaku).</summary>
        public void PressOpenSettings()
        {
            if (PauseRoot != null) PauseRoot.SetActive(false);
            PanelRoot.SetActive(true);
            UpdateCodeStatusDefault();
            Refresh();
        }

        /// <summary>TUTUP modal: di Main kembali ke Menu Jeda.</summary>
        public void PressCloseSettings()
        {
            PanelRoot.SetActive(false);
            if (!_inMainMenu && PauseRoot != null)
                PauseRoot.SetActive(true);
            Refresh();
        }

        public void PressMainMenu()
        {
            SetMenuPaused(false);
            var time = TimeControlAnalyticsSystem.Instance;
            if (time != null) time.ResetSpeedForMenu();
            Debug.Log("TAHAP45_MENU_UTAMA dari jeda");
            if (Application.isPlaying)
                MainMenuUI.LoadSceneAsyncSafe(this, "MainMenu");
        }

        static void SetMenuPaused(bool paused)
        {
            var time = TimeControlAnalyticsSystem.Instance;
            if (time != null) time.SetMenuPause(paused);
        }

        // --------------------------------------------- aksi pengaturan
        // Menggerakkan slider sungguhan (callback yang sama
        // dengan sentuhan pemain).
        public void SetMasterSlider(float v) => MasterSlider.value = v;
        public void SetMusicSlider(float v) => MusicSlider.value = v;
        public void SetSfxSlider(float v) => SfxSlider.value = v;
        public void SetPanSlider(float v) => PanSlider.value = v;
        public void SetZoomSlider(float v) => ZoomSlider.value = v;

        public void PressQuality(int index)
        {
            var settings = Settings;
            if (settings != null)
                settings.SetQuality(
                    (GameSettingsManager.GraphicsPreset)
                    Mathf.Clamp(index, 0, 2));
            Refresh();
        }

        public void PressLanguage(int index)
        {
            var settings = Settings;
            if (settings != null)
                settings.SetLanguage(
                    (GameSettingsManager.GameLanguage)
                    Mathf.Clamp(index, 0, 1));
            Refresh();
        }

        public void PressReset()
        {
            var settings = Settings;
            if (settings != null) settings.ResetDefaults();
            Refresh();
        }

        // --------------------------------------- Tahap 46 kode simpanan
        /// <summary>EKSPOR KODE: kode Base64 tersalin ke clipboard
        /// dan tampil di kolom teks untuk disalin manual.</summary>
        public void PressExportCode()
        {
            var manager = EnsureSaveLoadManager();
            string code = manager.ExportSaveCode();
            var settings = Settings;
            if (code != null)
            {
                LastExportedCode = code;
                if (CodeInput != null) CodeInput.text = code;
                _codeStatusText = settings != null
                    ? settings.T(
                        "Kode tersalin ke clipboard (" + code.Length +
                        " karakter). Tempel di HP lain untuk memindah progres.",
                        "Code copied to clipboard (" + code.Length +
                        " chars). Paste it on another device to transfer progress.")
                    : manager.LastSaveCodeMessage;
            }
            else
                _codeStatusText = settings != null
                    ? settings.T("Belum ada save untuk diekspor.",
                                 "No save to export yet.")
                    : manager.LastSaveCodeMessage;
            Refresh();
        }

        /// <summary>IMPOR KODE: dari kolom teks; bila kosong,
        /// langsung dari clipboard. Kode rusak ditolak tanpa
        /// mengubah save lokal.</summary>
        public void PressImportCode()
        {
            var manager = EnsureSaveLoadManager();
            string code = CodeInput != null ? CodeInput.text : "";
            if (string.IsNullOrWhiteSpace(code))
                code = GUIUtility.systemCopyBuffer;
            bool ok = manager.ImportSaveCode(code, out string message);
            var settings = Settings;
            _codeStatusText = ok
                ? (settings != null
                    ? settings.T("Impor berhasil — progres dimuat. ",
                                 "Import successful — progress loaded. ")
                      + message
                    : message)
                : (settings != null
                    ? settings.T("Impor gagal: ", "Import failed: ")
                      + message
                    : message);
            Refresh();
        }

        /// <summary>Isi kolom kode dari clipboard (tempel manual).</summary>
        public void PressPasteCode()
        {
            if (CodeInput != null)
                CodeInput.text = GUIUtility.systemCopyBuffer ?? "";
            Refresh();
        }

        void UpdateCodeStatusDefault()
        {
            var settings = Settings;
            if (settings == null) return;
            var peek = SaveLoadManager.PeekSave();
            _codeStatusText = peek != null
                ? settings.T(
                    "Save lokal: " + peek.savedAtUtc + " UTC • CleanCash $" +
                    peek.cleanCash.ToString("N0") + " • " +
                    peek.buildings.Count + " bangunan",
                    "Local save: " + peek.savedAtUtc + " UTC • CleanCash $" +
                    peek.cleanCash.ToString("N0") + " • " +
                    peek.buildings.Count + " buildings")
                : settings.T("Belum ada save lokal.",
                             "No local save yet.");
        }

        // ------------------------------------------------------ segar
        public void Refresh()
        {
            var settings = Settings;
            if (settings == null) return;
            string L(string key) => settings.Localize(key);

            if (_toggleLabel != null)
                _toggleLabel.text = _inMainMenu
                    ? L("settings") : "❚❚ " + L("pause");
            if (_pauseTitle != null) _pauseTitle.text = L("paused");
            if (_resumeLabel != null) _resumeLabel.text = L("resume");
            if (_pauseSettingsLabel != null)
                _pauseSettingsLabel.text = L("settings");
            if (_pauseMenuLabel != null)
                _pauseMenuLabel.text = L("main_menu");
            if (_title != null) _title.text = L("settings");
            if (_closeLabel != null) _closeLabel.text = L("close");
            if (_resetLabel != null) _resetLabel.text = L("reset");
            if (_codeLabel != null) _codeLabel.text = L("save_code");
            if (_exportLabel != null) _exportLabel.text = L("export_code");
            if (_importLabel != null) _importLabel.text = L("import_code");
            if (_codeStatus != null) _codeStatus.text = _codeStatusText;

            string[] rows =
            {
                L("master"), L("music"), L("sfx"),
                L("pan_sens"), L("zoom_sens"),
                L("graphics"), L("language"),
            };
            for (int i = 0; i < _rowLabels.Length; i++)
                if (_rowLabels[i] != null)
                    _rowLabels[i].text = rows[i] +
                        (i < 5 ? "  " + RowValue(settings, i) : "");

            if (MasterSlider != null)
                MasterSlider.SetValueWithoutNotify(
                    settings.MasterVolume);
            if (MusicSlider != null)
                MusicSlider.SetValueWithoutNotify(
                    settings.MusicVolume);
            if (SfxSlider != null)
                SfxSlider.SetValueWithoutNotify(settings.SfxVolume);
            if (PanSlider != null)
                PanSlider.SetValueWithoutNotify(
                    settings.PanSensitivity);
            if (ZoomSlider != null)
                ZoomSlider.SetValueWithoutNotify(
                    settings.ZoomSensitivity);

            string[] qualityNames = { L("low"), L("medium"), L("high") };
            for (int i = 0; i < 3; i++)
            {
                bool active = (int)settings.Quality == i;
                if (_qualityLabels[i] != null)
                    _qualityLabels[i].text =
                        (active ? "● " : "") + qualityNames[i];
                if (_qualityImages[i] != null)
                    _qualityImages[i].color = active
                        ? new Color(0.10f, 0.48f, 0.22f, 1f)
                        : new Color(0.30f, 0.30f, 0.32f, 1f);
            }
            for (int i = 0; i < 2; i++)
                if (_languageImages[i] != null)
                    _languageImages[i].color =
                        (int)settings.Language == i
                            ? new Color(0.10f, 0.48f, 0.22f, 1f)
                            : new Color(0.30f, 0.30f, 0.32f, 1f);

            if (_info != null)
                _info.text = settings.T(
                    "Tersimpan otomatis • Grafis: ",
                    "Saved automatically • Graphics: ") +
                    qualityNames[(int)settings.Quality] +
                    (settings.AppliedRenderScale > 0f
                        ? " • renderScale " +
                          settings.AppliedRenderScale.ToString("F2") +
                          " • shadow " +
                          settings.AppliedShadowDistance
                              .ToString("F0") +
                          " • MSAA " + settings.AppliedMsaa + "x"
                        : settings.T(" (diterapkan saat bermain)",
                                     " (applied in game)")) +
                    " • " + (settings.IsEnglish
                        ? "English" : "Bahasa Indonesia");
        }

        static string RowValue(GameSettingsManager s, int row)
        {
            switch (row)
            {
                case 0: return Mathf.RoundToInt(
                    s.MasterVolume * 100f) + "%";
                case 1: return Mathf.RoundToInt(
                    s.MusicVolume * 100f) + "%";
                case 2: return Mathf.RoundToInt(
                    s.SfxVolume * 100f) + "%";
                case 3: return s.PanSensitivity.ToString("F2") + "x";
                default: return s.ZoomSensitivity.ToString("F2") + "x";
            }
        }

        // -------------------------------------------------------- UI
        void BuildToggle(Transform canvas)
        {
            var old = canvas.Find("TombolPengaturan");
            if (old != null) DestroyImmediate(old.gameObject);
            ToggleRoot = new GameObject("TombolPengaturan",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            if (_inMainMenu)
                // Kanan atas menu utama, di bawah tombol BRAND.
                Place(ToggleRoot.GetComponent<RectTransform>(),
                      new Vector2(1f, 1f), new Vector2(1f, 1f),
                      new Vector2(-24f, -168f),
                      new Vector2(240f, 60f));
            else
                // Kolom keempat baris HALL/MISI HARIAN.
                Place(ToggleRoot.GetComponent<RectTransform>(),
                      new Vector2(0f, 0f), new Vector2(0f, 0f),
                      new Vector2(482f, 484f),
                      new Vector2(150f, 52f));
            UiTheme.StyleButton(
                ToggleRoot.GetComponent<Button>(),
                UiTheme.Slate, UiTheme.GoldSoft, pill: true);
            UiTheme.AccentBar(ToggleRoot,
                new Color(0.35f, 0.55f, 0.72f, 1f));
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(PressToggle);
            _toggleLabel = MakeText(ToggleRoot.transform,
                "LabelPengaturan", "JEDA", 16, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildPause(Transform canvas)
        {
            var old = canvas.Find("PanelJeda");
            if (old != null) DestroyImmediate(old.gameObject);
            PauseRoot = new GameObject("PanelJeda",
                typeof(RectTransform), typeof(Image));
            PauseRoot.transform.SetParent(canvas, false);
            Place(PauseRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                  new Vector2(90f, 10f), new Vector2(540f, 460f));
            PauseRoot.GetComponent<Image>().color =
                new Color(0.05f, 0.07f, 0.10f, 0.97f);
            var root = PauseRoot.transform;

            _pauseTitle = MakeText(root, "JudulJeda", "JEDA", 30,
                new Color(0.98f, 0.80f, 0.35f),
                TextAnchor.MiddleCenter);
            Place(_pauseTitle.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(24f, -28f),
                  new Vector2(492f, 44f));

            MakePauseButton(root, "TombolLanjutJeda", -110f,
                new Color(0.10f, 0.48f, 0.22f, 1f),
                PressResume, out _resumeLabel);
            MakePauseButton(root, "TombolPengaturanJeda", -196f,
                new Color(0.16f, 0.30f, 0.42f, 1f),
                PressOpenSettings, out _pauseSettingsLabel);
            MakePauseButton(root, "TombolMenuUtamaJeda", -282f,
                new Color(0.42f, 0.16f, 0.13f, 1f),
                PressMainMenu, out _pauseMenuLabel);
        }

        void MakePauseButton(Transform root, string name, float y,
                             Color color,
                             UnityEngine.Events.UnityAction action,
                             out Text label)
        {
            var go = new GameObject(name, typeof(RectTransform),
                typeof(Image), typeof(Button));
            go.transform.SetParent(root, false);
            Place(go.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(60f, y), new Vector2(420f, 68f));
            go.GetComponent<Image>().color = color;
            go.GetComponent<Button>().onClick.AddListener(action);
            label = MakeText(go.transform, "Label" + name, "", 22,
                Color.white, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            var old = canvas.Find("PanelPengaturan");
            if (old != null) DestroyImmediate(old.gameObject);
            PanelRoot = new GameObject("PanelPengaturan",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                  new Vector2(90f, 10f), new Vector2(880f, 660f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.05f, 0.07f, 0.10f, 0.97f);
            var root = PanelRoot.transform;
            var settings = Settings;

            _title = MakeText(root, "JudulPengaturan", "PENGATURAN",
                28, new Color(0.98f, 0.80f, 0.35f),
                TextAnchor.MiddleLeft);
            Place(_title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(28f, -16f),
                  new Vector2(824f, 38f));

            MasterSlider = MakeRow(root, 0, "SliderMaster", -64f,
                0f, 1f, v => settings.SetMasterVolume(v));
            MusicSlider = MakeRow(root, 1, "SliderMusik45", -106f,
                0f, 1f, v => settings.SetMusicVolume(v));
            SfxSlider = MakeRow(root, 2, "SliderSfx45", -148f,
                0f, 1f, v => settings.SetSfxVolume(v));
            PanSlider = MakeRow(root, 3, "SliderGeser", -190f,
                GameSettingsManager.MinSensitivity,
                GameSettingsManager.MaxSensitivity,
                v => settings.SetPanSensitivity(v));
            ZoomSlider = MakeRow(root, 4, "SliderZoom", -232f,
                GameSettingsManager.MinSensitivity,
                GameSettingsManager.MaxSensitivity,
                v => settings.SetZoomSensitivity(v));

            // Baris preset grafis.
            _rowLabels[5] = MakeText(root, "LabelGrafis", "", 19,
                Color.white, TextAnchor.MiddleLeft);
            Place(_rowLabels[5].rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(28f, -282f),
                  new Vector2(300f, 34f));
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                MakeChoiceButton(root, "TombolGrafis" + i,
                    new Vector2(340f + i * 176f, -276f),
                    new Vector2(164f, 44f),
                    () => PressQuality(index),
                    out _qualityLabels[i], out _qualityImages[i]);
            }

            // Baris bahasa.
            _rowLabels[6] = MakeText(root, "LabelBahasa", "", 19,
                Color.white, TextAnchor.MiddleLeft);
            Place(_rowLabels[6].rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(28f, -332f),
                  new Vector2(300f, 34f));
            string[] languages = { "Bahasa Indonesia", "English" };
            for (int i = 0; i < 2; i++)
            {
                int index = i;
                MakeChoiceButton(root, "TombolBahasa" + i,
                    new Vector2(340f + i * 264f, -326f),
                    new Vector2(252f, 44f),
                    () => PressLanguage(index),
                    out Text langLabel, out _languageImages[i]);
                langLabel.text = languages[i];
            }

            // Tahap 46: baris kode simpanan Base64.
            _codeLabel = MakeText(root, "LabelKodeSimpanan", "", 19,
                new Color(0.98f, 0.80f, 0.35f),
                TextAnchor.MiddleLeft);
            Place(_codeLabel.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(28f, -382f),
                  new Vector2(824f, 32f));
            CodeInput = MakeCodeInput(root);
            MakeChoiceButton(root, "TombolEksporKode",
                new Vector2(552f, -416f), new Vector2(148f, 46f),
                PressExportCode, out _exportLabel,
                out Image exportImage);
            exportImage.color = new Color(0.10f, 0.48f, 0.22f, 1f);
            MakeChoiceButton(root, "TombolImporKode",
                new Vector2(708f, -416f), new Vector2(144f, 46f),
                PressImportCode, out _importLabel,
                out Image importImage);
            importImage.color = new Color(0.16f, 0.30f, 0.42f, 1f);
            _codeStatus = MakeText(root, "StatusKodeSimpanan", "",
                16, new Color(0.75f, 0.95f, 0.80f),
                TextAnchor.MiddleLeft);
            _codeStatus.fontStyle = FontStyle.Normal;
            Place(_codeStatus.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(28f, -468f),
                  new Vector2(824f, 30f));

            _info = MakeText(root, "InfoPengaturan", "", 17,
                new Color(0.85f, 0.88f, 0.90f),
                TextAnchor.MiddleLeft);
            _info.fontStyle = FontStyle.Normal;
            Place(_info.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(28f, -502f),
                  new Vector2(824f, 30f));

            MakeChoiceButton(root, "TombolResetPengaturan",
                new Vector2(28f, -540f), new Vector2(400f, 52f),
                PressReset, out _resetLabel, out Image resetImage);
            resetImage.color = new Color(0.45f, 0.32f, 0.08f, 1f);
            MakeChoiceButton(root, "TombolTutupPengaturan",
                new Vector2(452f, -540f), new Vector2(400f, 52f),
                PressCloseSettings, out _closeLabel,
                out Image closeImage);
            closeImage.color = new Color(0.42f, 0.16f, 0.13f, 1f);
        }

        InputField MakeCodeInput(Transform root)
        {
            var go = new GameObject("KolomKodeSimpanan",
                typeof(RectTransform), typeof(Image),
                typeof(InputField));
            go.transform.SetParent(root, false);
            Place(go.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(28f, -416f), new Vector2(512f, 46f));
            go.GetComponent<Image>().color =
                new Color(0.92f, 0.93f, 0.94f, 1f);
            var text = MakeText(go.transform, "TeksKodeSimpanan",
                "", 15, new Color(0.08f, 0.10f, 0.12f),
                TextAnchor.MiddleLeft);
            text.fontStyle = FontStyle.Normal;
            text.rectTransform.anchorMin = Vector2.zero;
            text.rectTransform.anchorMax = Vector2.one;
            text.rectTransform.offsetMin = new Vector2(10f, 2f);
            text.rectTransform.offsetMax = new Vector2(-10f, -2f);
            var placeholder = MakeText(go.transform,
                "PlaceholderKode", "CTM1....", 15,
                new Color(0.45f, 0.48f, 0.50f),
                TextAnchor.MiddleLeft);
            placeholder.fontStyle = FontStyle.Italic;
            placeholder.rectTransform.anchorMin = Vector2.zero;
            placeholder.rectTransform.anchorMax = Vector2.one;
            placeholder.rectTransform.offsetMin =
                new Vector2(10f, 2f);
            placeholder.rectTransform.offsetMax =
                new Vector2(-10f, -2f);
            var input = go.GetComponent<InputField>();
            input.textComponent = text;
            input.placeholder = placeholder;
            input.lineType = InputField.LineType.SingleLine;
            input.characterLimit = 0;
            return input;
        }

        Slider MakeRow(Transform root, int row, string name, float y,
                       float min, float max,
                       UnityEngine.Events.UnityAction<float> onChanged)
        {
            _rowLabels[row] = MakeText(root, "Label" + name, "", 19,
                Color.white, TextAnchor.MiddleLeft);
            Place(_rowLabels[row].rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(28f, y),
                  new Vector2(300f, 34f));
            var slider = MainMenuUI.MakeSlider(root, name,
                Vector2.zero, new Vector2(500f, 32f), 0.5f);
            Place(slider.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(340f, y), new Vector2(500f, 32f));
            slider.minValue = min;
            slider.maxValue = max;
            slider.onValueChanged.AddListener(onChanged);
            return slider;
        }

        void MakeChoiceButton(Transform root, string name,
                              Vector2 pos, Vector2 size,
                              UnityEngine.Events.UnityAction action,
                              out Text label, out Image image)
        {
            var go = new GameObject(name, typeof(RectTransform),
                typeof(Image), typeof(Button));
            go.transform.SetParent(root, false);
            Place(go.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(0f, 1f), pos, size);
            image = go.GetComponent<Image>();
            go.GetComponent<Button>().onClick.AddListener(action);
            label = MakeText(go.transform, "Label" + name, "", 18,
                Color.white, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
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
