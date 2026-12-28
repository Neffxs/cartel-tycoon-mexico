using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// Tahap 14: Main Menu di scene MainMenu — kamera 3D menyapu pelan
    /// compound gurun Meksiko di belakang panel, tiga mode permainan
    /// (Career/Campaign, Hardcore Survival permadeath, Sandbox CleanCash
    /// tanpa batas), tombol Lanjutkan bila ada save JSON, dan slider
    /// volume Musik/SFX. UI dibangun dari kode (pola Tahap 11-13).
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        public UnityEngine.Camera viewCamera;
        public Vector3 orbitCenter = new Vector3(0f, 2f, 0f);
        public float orbitRadius = 46f;
        public float orbitHeight = 26f;
        public float orbitSpeedDeg = 4.5f;

        public GameObject PanelRoot { get; private set; }
        public Button ContinueButton { get; private set; }
        public Text ContinueLabel { get; private set; }
        public Slider MusicSlider { get; private set; }
        public Slider SfxSlider { get; private set; }

        float _angle = 35f;
        bool _loading;
        GameObject _signFront, _signBack;
        TextMesh[] _buildingSigns;
        float _nextSignSearch; // throttle FindObjectsByType
        bool _initialized;
        // Tahap 45: label yang mengikuti bahasa Pengaturan.
        Text _tagline, _careerLabel, _hardcoreLabel, _sandboxLabel;
        Text _musicLabel, _sfxLabel, _footer;

        void Awake() => Init(null);

        void Start()
        {
            Init(null);
            var audio = FindFirstObjectByType<GameAudioManager>();
            if (audio != null) audio.Init();
            RefreshContinue();
        }

        /// <summary>Bangun UI menu (idempoten; perekam memanggil manual).</summary>
        public void Init(Canvas canvas)
        {
            if (_initialized) return;
            _initialized = true;
            if (viewCamera == null) viewCamera = UnityEngine.Camera.main;
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            BuildUi(canvas.transform);
            // Tahap 45: bahasa + slider mengikuti Pengaturan.
            var settings = FindFirstObjectByType<GameSettingsManager>();
            if (settings != null)
            {
                settings.Init();
                settings.OnSettingsChanged -= RefreshLanguage;
                settings.OnSettingsChanged += RefreshLanguage;
            }
            RefreshLanguage();
            RefreshContinue();
            ApplyMenuLighting();
            ApplyCamera();
            UpdateSignFace();
            UpdateBuildingSigns();
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            // Back Android di menu utama: keluar aplikasi
            // (kecuali sedang memuat scene Main).
            if (Input.GetKeyDown(KeyCode.Escape) && !_loading)
                Application.Quit();
            Tick(Time.deltaTime);
        }

        /// <summary>Sapuan kamera menu (perekam memanggil manual).</summary>
        public void Tick(float deltaTime)
        {
            _angle += orbitSpeedDeg * deltaTime;
            ApplyCamera();
            UpdateSignFace();
            UpdateBuildingSigns();
        }

        /// <summary>
        /// Fix v2 papan menu dua sisi: material font TextMesh
        /// (ZTest Always) membuat teks sisi jauh tembus papan
        /// sebagai bayangan cermin. Tampilkan hanya muka yang
        /// menghadap kamera (papan di z=19; kamera z&gt;19 =
        /// muka utara, selain itu muka selatan).
        /// </summary>
        void UpdateSignFace()
        {
            if (_signFront == null && _signBack == null)
            {
                // Papan belum ketemu: jangan FindObjectsByType
                // (alokasi array seluruh scene) tiap frame;
                // coba lagi paling cepat 1x/detik.
                if (Time.unscaledTime < _nextSignSearch) return;
                _nextSignSearch = Time.unscaledTime + 1f;
                foreach (var go in FindObjectsByType<GameObject>(
                             FindObjectsInactive.Include,
                             FindObjectsSortMode.None))
                {
                    if (go.name == "Teks_CARTEL TYCOON MEXICO")
                        _signFront = go;
                    else if (go.name ==
                             "TeksBelakang_CARTEL TYCOON MEXICO")
                        _signBack = go;
                }
                if (_signFront == null && _signBack == null)
                    return;
                // Fase B: kunci orientasi teks papan agar terbaca
                // normal (tidak cermin) dari muka masing-masing.
                if (_signFront != null)
                    _signFront.transform.localRotation =
                        Quaternion.identity;
                if (_signBack != null)
                    _signBack.transform.localRotation =
                        Quaternion.Euler(0f, 180f, 0f);
            }
            if (viewCamera == null) return;
            bool north = viewCamera.transform.position.z > 19f;
            if (_signBack != null &&
                _signBack.activeSelf != north)
                _signBack.SetActive(north);
            if (_signFront != null &&
                _signFront.activeSelf == north)
                _signFront.SetActive(!north);
        }

        /// <summary>
        /// Papan kecil gedung (LAVANDERIA, RANCHO, WAREHOUSE,
        /// dll dari prefab): material font TextMesh ZTest
        /// Always membuat sisi belakang tembus terbaca terbalik
        /// (cermin). Tampilkan hanya papan yang mukanya
        /// menghadap kamera orbit; papan utama CARTEL TYCOON
        /// MEXICO diatur UpdateSignFace sendiri.
        /// </summary>
        void UpdateBuildingSigns()
        {
            if (viewCamera == null) return;
            if (_buildingSigns == null)
                _buildingSigns = FindObjectsByType<TextMesh>(
                    FindObjectsInactive.Include,
                    FindObjectsSortMode.None);
            Vector3 camPos = viewCamera.transform.position;
            foreach (var sign in _buildingSigns)
            {
                if (sign == null) continue;
                string n = sign.gameObject.name;
                if (n.Contains("CARTEL TYCOON MEXICO")) continue;
                var renderer = sign.GetComponent<Renderer>();
                if (renderer == null) continue;
                Vector3 toCam = camPos - sign.transform.position;
                // Muka TextMesh terbaca benar dari -Z lokal:
                // kamera harus di sisi -forward papan.
                bool facing = Vector3.Dot(toCam,
                    sign.transform.forward) < 0f;
                if (renderer.enabled != facing)
                    renderer.enabled = facing;
            }
        }

        /// <summary>
        /// Pencahayaan menu: matahari sore scene terlalu rendah
        /// (pitch ~8 derajat) sehingga compound tertutup
        /// bayangan mesa dan dunia 3D nyaris hitam. Naikkan
        /// matahari + ambient hangat agar latar editorial
        /// terbaca; scene tidak diubah.
        /// </summary>
        static void ApplyMenuLighting()
        {
            foreach (var light in FindObjectsByType<Light>(
                         FindObjectsSortMode.None))
            {
                if (light.type != LightType.Directional) continue;
                // Matahari sore Sinaloa lebih tinggi + kuat;
                // bayangan dilembutkan agar compound tidak
                // tertutup bayangan mesa jadi hitam gelap.
                light.transform.rotation =
                    Quaternion.Euler(52f, -32f, 0f);
                light.intensity = 1.9f;
                light.color = new Color(1f, 0.92f, 0.78f);
                light.shadowStrength = 0.40f;
            }
            RenderSettings.ambientMode =
                UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight =
                new Color(0.72f, 0.66f, 0.58f);
            RenderSettings.ambientIntensity = 0.9f;
            RenderSettings.reflectionIntensity = 1f;
            // Kabut debu hangat tipis, jauh: latar cerah,
            // bangunan tidak tertelan gelap.
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor =
                new Color(0.92f, 0.78f, 0.58f);
            RenderSettings.fogStartDistance = 90f;
            RenderSettings.fogEndDistance = 300f;
        }

        void ApplyCamera()
        {
            if (viewCamera == null) viewCamera = UnityEngine.Camera.main;
            if (viewCamera == null) return;
            float rad = _angle * Mathf.Deg2Rad;
            viewCamera.transform.position = orbitCenter + new Vector3(
                Mathf.Sin(rad) * orbitRadius, orbitHeight,
                Mathf.Cos(rad) * orbitRadius);
            viewCamera.transform.LookAt(orbitCenter);
        }

        // ------------------------------------------------------ aksi menu
        public void StartCareer() => StartMode(GameMode.Career);
        public void StartHardcore() => StartMode(GameMode.Hardcore);
        public void StartSandbox() => StartMode(GameMode.Sandbox);

        public void StartMode(GameMode mode)
        {
            // Tahap 39: mode biasa = tanpa skenario kustom.
            GameSession.HasCustomScenario = false;
            GameSession.Mode = mode;
            GameSession.PendingAction = GameSession.Pending.NewGame;
            Debug.Log("TAHAP14_MENU mode=" + mode + " aksi=NewGame");
            LoadMainAsync();
        }

        public void ContinueGame()
        {
            var peek = SaveLoadManager.PeekSave();
            if (peek == null) { RefreshContinue(); return; }
            GameSession.Mode = (GameMode)Mathf.Clamp(peek.mode, 0, 2);
            GameSession.PendingAction = GameSession.Pending.Continue;
            Debug.Log("TAHAP14_MENU aksi=Continue mode=" + GameSession.Mode);
            LoadMainAsync();
        }

        /// <summary>
        /// Fix crash Android v2: muat scene Main secara async
        /// (scene besar 800x800) agar main thread tidak terkunci
        /// satu LoadScene sinkron (risiko ANR/watchdog di HP),
        /// dengan overlay MEMUAT + guard anti tap ganda.
        /// </summary>
        public void LoadMainAsync()
        {
            if (!Application.isPlaying || _loading) return;
            _loading = true;
            ShowLoadingOverlay();
            StartCoroutine(LoadSceneRoutine("Main"));
        }

        /// <summary>Async load generik untuk UI lain (skenario
        /// kustom / kembali ke menu), fallback sinkron bila gagal.</summary>
        public static void LoadSceneAsyncSafe(MonoBehaviour host,
                                              string scene)
        {
            if (!Application.isPlaying) return;
            if (host == null) { SceneManager.LoadScene(scene); return; }
            host.StartCoroutine(LoadSceneRoutine(scene));
        }

        static IEnumerator LoadSceneRoutine(string scene)
        {
            // Fix crash Android v3: aktivasi ditahan sampai
            // load 90% (deserialisasi selesai di background),
            // milestone dicatat ke crash log, GC sebelum
            // aktivasi agar puncak memori menu+Main lebih rendah.
            CrashLogger.Mark("LOAD_MULAI " + scene);
            AsyncOperation op = null;
            try { op = SceneManager.LoadSceneAsync(scene); }
            catch (Exception ex)
            {
                Debug.LogError("FIXV2 LoadSceneAsync " + scene +
                               " gagal, fallback sinkron: " + ex);
            }
            if (op == null)
            {
                CrashLogger.Mark("LOAD_FALLBACK_SINKRON " + scene);
                SceneManager.LoadScene(scene);
                yield break;
            }
            op.priority = 0;
            op.allowSceneActivation = false;
            bool marked50 = false;
            while (op.progress < 0.9f)
            {
                if (!marked50 && op.progress >= 0.5f)
                {
                    marked50 = true;
                    CrashLogger.Mark("LOAD_50 " + scene);
                }
                yield return null;
            }
            CrashLogger.Mark("LOAD_90 " + scene +
                             " siap aktivasi");
            yield return null;
            yield return null;
            System.GC.Collect();
            CrashLogger.Mark("LOAD_AKTIVASI " + scene);
            op.allowSceneActivation = true;
            while (!op.isDone) yield return null;
            CrashLogger.Mark("LOAD_SELESAI " + scene);
        }

        void ShowLoadingOverlay()
        {
            try
            {
                var canvas = FindFirstObjectByType<Canvas>();
                if (canvas == null ||
                    canvas.transform.Find("OverlayMemuat") != null)
                    return;
                var go = new GameObject("OverlayMemuat",
                    typeof(RectTransform), typeof(Image));
                go.transform.SetParent(canvas.transform, false);
                var rect = go.GetComponent<RectTransform>();
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                go.GetComponent<Image>().color =
                    new Color(UiTheme.Obsidian.r, UiTheme.Obsidian.g,
                              UiTheme.Obsidian.b, 0.94f);
                MakeText(go.transform, "TeksMemuat",
                    "MEMUAT...\nMenyiapkan kerajaanmu di Meksiko",
                    40, Vector2.zero, new Vector2(900f, 160f),
                    UiTheme.Gold,
                    TextAnchor.MiddleCenter);
                go.transform.SetAsLastSibling();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("FIXV2 overlay memuat gagal: " +
                                 ex.Message);
            }
        }

        public void RefreshContinue()
        {
            if (ContinueButton == null) return;
            var peek = SaveLoadManager.PeekSave();
            ContinueButton.interactable = peek != null;
            if (ContinueLabel != null)
            {
                var settings = GameSettingsManager.Instance;
                string cont = settings != null
                    ? settings.Localize("continue") : "LANJUTKAN";
                string noSave = settings != null
                    ? settings.Localize("no_save") : "belum ada save";
                ContinueLabel.text = peek == null
                    ? cont + " (" + noSave + ")"
                    : cont + " — " +
                      GameSession.ModeName((GameMode)Mathf.Clamp(peek.mode, 0, 2)) +
                      "  Clean $" + peek.cleanCash.ToString("N0") +
                      "  " + peek.buildings.Count + " " +
                      (settings != null && settings.IsEnglish
                          ? "buildings" : "bangunan");
            }
        }

        /// <summary>Tahap 45: teks menu mengikuti bahasa
        /// Pengaturan seketika + slider volume tersinkron.</summary>
        public void RefreshLanguage()
        {
            var settings = GameSettingsManager.Instance;
            if (settings == null) return;
            if (_tagline != null)
                _tagline.text = settings.Localize("tagline");
            if (_careerLabel != null)
                _careerLabel.text = settings.Localize("career");
            if (_hardcoreLabel != null)
                _hardcoreLabel.text = settings.Localize("hardcore");
            if (_sandboxLabel != null)
                _sandboxLabel.text = settings.Localize("sandbox");
            if (_musicLabel != null)
                _musicLabel.text = settings.Localize("music");
            if (_sfxLabel != null)
                _sfxLabel.text = settings.Localize("sfx");
            if (_footer != null)
                _footer.text = settings.Localize("footer");
            if (MusicSlider != null)
                MusicSlider.SetValueWithoutNotify(settings.MusicVolume);
            if (SfxSlider != null)
                SfxSlider.SetValueWithoutNotify(settings.SfxVolume);
            RefreshContinue();
        }

        // ------------------------------------------------------ bangun UI
        void BuildUi(Transform canvas)
        {
            var old = canvas.Find("PanelMainMenu");
            if (old != null)
            {
                if (Application.isPlaying) Destroy(old.gameObject);
                else DestroyImmediate(old.gameObject);
            }
            // Panel kiri editorial: gradasi obsidian pekat di kiri
            // memudar mulus ke dunia 3D di kanan, tanpa bingkai
            // kotak kasar. Tinggi penuh agar menyatu dengan layar.
            PanelRoot = MakePanel(canvas, "PanelMainMenu",
                new Vector2(0f, 0.5f), Vector2.zero,
                new Vector2(640f, 720f), UiTheme.Obsidian);
            var panelRt = PanelRoot.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0f, 0f);
            panelRt.anchorMax = new Vector2(0f, 1f);
            panelRt.pivot = new Vector2(0f, 0.5f);
            panelRt.anchoredPosition = Vector2.zero;
            panelRt.sizeDelta = new Vector2(640f, 0f);
            var panelImg = PanelRoot.GetComponent<Image>();
            panelImg.sprite = UiTheme.GradientLeft;
            panelImg.type = Image.Type.Simple;
            panelImg.color = new Color(UiTheme.Obsidian.r,
                UiTheme.Obsidian.g, UiTheme.Obsidian.b, 0.96f);
            panelImg.raycastTarget = false;
            var root = PanelRoot.transform;

            // Garis emas editorial vertikal di tepi kiri konten.
            var edge = new GameObject("GarisEmasMenu",
                typeof(RectTransform), typeof(Image));
            edge.transform.SetParent(root, false);
            var edgeRt = edge.GetComponent<RectTransform>();
            edgeRt.anchorMin = new Vector2(0f, 0f);
            edgeRt.anchorMax = new Vector2(0f, 1f);
            edgeRt.pivot = new Vector2(0f, 0.5f);
            edgeRt.anchoredPosition = new Vector2(34f, 0f);
            edgeRt.sizeDelta = new Vector2(3f, -120f);
            edge.GetComponent<Image>().color = UiTheme.GoldSoft;
            edge.GetComponent<Image>().raycastTarget = false;

            MakeText(root, "Judul", "CARTEL TYCOON", 47,
                     new Vector2(-6f, 288f), new Vector2(560f, 64f),
                     UiTheme.Ink, TextAnchor.MiddleLeft);
            // Sub-badge MEXICO: pill terakota berbingkai emas.
            UiTheme.AddPill(root, "BadgeMexico", "M E X I C O",
                new Color(UiTheme.Crimson.r, UiTheme.Crimson.g,
                          UiTheme.Crimson.b, 0.92f),
                UiTheme.Gold, Color.white, 24,
                new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(-286f, 232f), new Vector2(220f, 42f));
            _tagline = MakeText(root, "Tagline",
                     "Bangun kerajaanmu di gurun Meksiko", 20,
                     new Vector2(-26f, 192f), new Vector2(520f, 30f),
                     UiTheme.InkMuted, TextAnchor.MiddleLeft);

            // Daftar mode sleek gelap konsisten; identitas mode
            // hanya garis aksen tipis sisi kiri.
            ContinueButton = MakeButton(root, "TombolLanjutkan", "",
                new Vector2(-40f, 138f), new Vector2(492f, 64f),
                UiTheme.Slate, ContinueGame);
            UiTheme.AccentBar(ContinueButton.gameObject,
                              UiTheme.Emerald);
            ContinueLabel = ContinueButton.GetComponentInChildren<Text>();

            _careerLabel = MakeButton(root, "TombolCareer",
                "CAREER / CAMPAIGN\nBangun kerajaan dari Valle Inicial",
                new Vector2(-40f, 58f), new Vector2(492f, 80f),
                UiTheme.Slate, StartCareer).GetComponentInChildren<Text>();
            UiTheme.AccentBar(
                _careerLabel.transform.parent.gameObject,
                UiTheme.Gold);
            _hardcoreLabel = MakeButton(root, "TombolHardcore",
                "HARDCORE SURVIVAL\nPermadeath: Capo jatuh tanpa letnan = tamat",
                new Vector2(-40f, -32f), new Vector2(492f, 80f),
                UiTheme.Slate, StartHardcore).GetComponentInChildren<Text>();
            UiTheme.AccentBar(
                _hardcoreLabel.transform.parent.gameObject,
                UiTheme.Crimson);
            _sandboxLabel = MakeButton(root, "TombolSandbox",
                "SANDBOX\nCleanCash tanpa batas, bebas bereksperimen",
                new Vector2(-40f, -122f), new Vector2(492f, 80f),
                UiTheme.Slate, StartSandbox).GetComponentInChildren<Text>();
            UiTheme.AccentBar(
                _sandboxLabel.transform.parent.gameObject,
                new Color(0.35f, 0.55f, 0.72f, 1f));

            _musicLabel = MakeText(root, "LabelMusik", "Musik", 20,
                     new Vector2(-226f, -192f), new Vector2(110f, 30f),
                     UiTheme.Ink, TextAnchor.MiddleRight);
            MusicSlider = MakeSlider(root, "SliderMusik",
                new Vector2(35f, -192f), new Vector2(330f, 34f),
                GameAudioManager.MusicVolume);
            _sfxLabel = MakeText(root, "LabelSfx", "SFX", 20,
                     new Vector2(-226f, -236f), new Vector2(110f, 30f),
                     UiTheme.Ink, TextAnchor.MiddleRight);
            SfxSlider = MakeSlider(root, "SliderSfx",
                new Vector2(35f, -236f), new Vector2(330f, 34f),
                GameAudioManager.SfxVolume);
            MusicSlider.onValueChanged.AddListener(v =>
                GameAudioManager.SetVolumes(v, GameAudioManager.SfxVolume));
            SfxSlider.onValueChanged.AddListener(v =>
                GameAudioManager.SetVolumes(GameAudioManager.MusicVolume, v));

            _footer = MakeText(root, "Kaki",
                     "Auto-save tiap 30 detik  \u2022  Landscape  \u2022  60 FPS", 17,
                     new Vector2(-26f, -300f), new Vector2(520f, 30f),
                     UiTheme.InkMuted, TextAnchor.MiddleLeft);
        }

        // ------------------------------------------------------ helper UI
        static GameObject MakePanel(Transform parent, string name,
            Vector2 anchor, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Image));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = new Vector2(0f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            return go;
        }

        public static Text MakeText(Transform parent, string name, string content,
            int fontSize, Vector2 pos, Vector2 size, Color color,
            TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Text));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = anchor;
            text.text = content;
            text.raycastTarget = false;
            return text;
        }

        public static Button MakeButton(Transform parent, string name, string label,
            Vector2 pos, Vector2 size, Color color,
            UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            var button = go.GetComponent<Button>();
            UiTheme.StyleButton(button, color, UiTheme.GoldSoft);
            button.onClick.AddListener(onClick);
            var text = MakeText(go.transform, "Label", label, 21,
                                new Vector2(14f, 0f),
                                size - new Vector2(44f, 8f),
                                UiTheme.Ink, TextAnchor.MiddleLeft);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 14;
            text.resizeTextMaxSize = 23;
            return button;
        }

        public static Slider MakeSlider(Transform parent, string name, Vector2 pos,
                                 Vector2 size, float value)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Slider));
            go.transform.SetParent(parent, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var bg = new GameObject("Background", typeof(RectTransform),
                                    typeof(Image));
            bg.transform.SetParent(go.transform, false);
            var bgRect = bg.GetComponent<RectTransform>();
            bgRect.anchorMin = new Vector2(0f, 0.25f);
            bgRect.anchorMax = new Vector2(1f, 0.75f);
            bgRect.offsetMin = bgRect.offsetMax = Vector2.zero;
            bg.GetComponent<Image>().color =
                new Color(0.16f, 0.18f, 0.22f, 1f);
            bg.GetComponent<Image>().sprite = UiTheme.Track;
            bg.GetComponent<Image>().type = Image.Type.Sliced;

            var fillArea = new GameObject("Fill Area",
                typeof(RectTransform));
            fillArea.transform.SetParent(go.transform, false);
            var faRect = fillArea.GetComponent<RectTransform>();
            faRect.anchorMin = new Vector2(0f, 0.25f);
            faRect.anchorMax = new Vector2(1f, 0.75f);
            faRect.offsetMin = new Vector2(4f, 0f);
            faRect.offsetMax = new Vector2(-14f, 0f);
            var fill = new GameObject("Fill", typeof(RectTransform),
                                      typeof(Image));
            fill.transform.SetParent(fillArea.transform, false);
            var fillRect = fill.GetComponent<RectTransform>();
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(0f, 1f);
            fillRect.offsetMin = fillRect.offsetMax = Vector2.zero;
            fill.GetComponent<Image>().color = UiTheme.Gold;
            fill.GetComponent<Image>().sprite = UiTheme.Track;
            fill.GetComponent<Image>().type = Image.Type.Sliced;

            var handleArea = new GameObject("Handle Slide Area",
                typeof(RectTransform));
            handleArea.transform.SetParent(go.transform, false);
            var haRect = handleArea.GetComponent<RectTransform>();
            haRect.anchorMin = Vector2.zero;
            haRect.anchorMax = Vector2.one;
            haRect.offsetMin = new Vector2(10f, 0f);
            haRect.offsetMax = new Vector2(-10f, 0f);
            var handle = new GameObject("Handle", typeof(RectTransform),
                                        typeof(Image));
            handle.transform.SetParent(handleArea.transform, false);
            var hRect = handle.GetComponent<RectTransform>();
            hRect.sizeDelta = new Vector2(30f, 30f);
            handle.GetComponent<Image>().color = UiTheme.Ink;
            handle.GetComponent<Image>().sprite = UiTheme.Circle;
            handle.GetComponent<Image>().preserveAspect = true;

            var slider = go.GetComponent<Slider>();
            slider.fillRect = fillRect;
            slider.handleRect = hRect;
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = value;
            return slider;
        }
    }
}
