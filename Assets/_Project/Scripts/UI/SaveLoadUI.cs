using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// Tahap 14: tombol SIMPAN/MUAT di HUD kanan (di bawah SUAP) membuka
    /// panel: mode aktif, status auto-save 30 detik, tombol SIMPAN,
    /// MUAT, MENU UTAMA, dan slider volume Musik/SFX. Toast status
    /// save/load + layar Hardcore permadeath juga di sini.
    /// UI dibangun dari kode (pola Tahap 11-13).
    /// </summary>
    public class SaveLoadUI : MonoBehaviour
    {
        public GameObject ButtonRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsOpen => PanelRoot != null && PanelRoot.activeSelf;
        public Text StatusText { get; private set; }
        public Text ToastText { get; private set; }

        Slider _musicSlider, _sfxSlider;
        GameObject _gameOverRoot;
        float _toastTimer;
        bool _initialized;
        bool _subscribed;

        void Awake() => Init(null);
        void Start() => Init(null);

        /// <summary>Bangun UI (idempoten; perekam memanggil manual).</summary>
        public void Init(Canvas canvas)
        {
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            if (!_initialized)
            {
                _initialized = true;
                BuildUi(canvas.transform);
            }
            Subscribe();
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            var manager = SaveLoadManager.Instance;
            if (manager == null) return;
            manager.OnStatusMessage += ShowToast;
            manager.OnHardcoreGameOver += ShowGameOver;
            _subscribed = true;
        }

        void OnDestroy()
        {
            var manager = SaveLoadManager.Instance;
            if (_subscribed && manager != null)
            {
                manager.OnStatusMessage -= ShowToast;
                manager.OnHardcoreGameOver -= ShowGameOver;
            }
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Timer toast + refresh panel (perekam manual).</summary>
        public void Tick(float deltaTime)
        {
            if (_toastTimer > 0f)
            {
                _toastTimer -= deltaTime;
                if (_toastTimer <= 0f && ToastText != null)
                    ToastText.gameObject.SetActive(false);
            }
            if (IsOpen) Refresh();
        }

        public void TogglePanel()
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

        public void ShowToast(string message)
        {
            if (ToastText == null) return;
            ToastText.text = message;
            ToastText.gameObject.SetActive(true);
            _toastTimer = 3.5f;
        }

        void ShowGameOver()
        {
            if (_gameOverRoot != null) _gameOverRoot.SetActive(true);
        }

        public void Refresh()
        {
            var manager = SaveLoadManager.Instance;
            if (StatusText == null || manager == null) return;
            StatusText.text =
                "Mode: " + GameSession.ModeName(manager.Mode) + "\n" +
                "Auto-save berikutnya: " +
                Mathf.CeilToInt(manager.SecondsToAutoSave) + " detik\n" +
                "Save terakhir: " + manager.LastSaveInfo + "\n" +
                (SaveLoadManager.SaveExists
                    ? "File save: ada (JSON)"
                    : "File save: belum ada");
            if (_musicSlider != null)
                _musicSlider.SetValueWithoutNotify(
                    GameAudioManager.MusicVolume);
            if (_sfxSlider != null)
                _sfxSlider.SetValueWithoutNotify(
                    GameAudioManager.SfxVolume);
        }

        void BuildUi(Transform canvas)
        {
            foreach (string name in new[]
                     { "TombolSimpanMuat", "PanelSimpanMuat", "ToastSimpan",
                       "PanelHardcoreTamat" })
            {
                var old = canvas.Find(name);
                if (old != null)
                {
                    if (Application.isPlaying) Destroy(old.gameObject);
                    else DestroyImmediate(old.gameObject);
                }
            }

            // Tombol HUD kanan di bawah SUAP (y -220): SIMPAN/MUAT.
            var button = MainMenuUI.MakeButton(canvas, "TombolSimpanMuat",
                "SIMPAN/MUAT", Vector2.zero, new Vector2(210f, 58f),
                new Color(0.13f, 0.32f, 0.48f, 0.95f), TogglePanel);
            var brect = button.GetComponent<RectTransform>();
            brect.anchorMin = brect.anchorMax = new Vector2(1f, 1f);
            brect.pivot = new Vector2(1f, 0.5f);
            brect.anchoredPosition = new Vector2(-24f, -288f);
            ButtonRoot = button.gameObject;

            // Panel tengah.
            PanelRoot = new GameObject("PanelSimpanMuat",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            var rect = PanelRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 10f);
            rect.sizeDelta = new Vector2(640f, 560f);
            PanelRoot.GetComponent<Image>().color =
                new Color(0.05f, 0.04f, 0.03f, 0.94f);
            var root = PanelRoot.transform;

            MainMenuUI.MakeText(root, "JudulPanel", "SIMPAN / MUAT", 34,
                new Vector2(0f, 238f), new Vector2(560f, 44f),
                new Color(0.98f, 0.80f, 0.30f), TextAnchor.MiddleCenter);
            StatusText = MainMenuUI.MakeText(root, "StatusSave", "", 21,
                new Vector2(0f, 150f), new Vector2(560f, 120f),
                Color.white, TextAnchor.MiddleCenter);

            var manager = SaveLoadManager.Instance;
            MainMenuUI.MakeButton(root, "TombolSimpan", "SIMPAN SEKARANG",
                new Vector2(-145f, 52f), new Vector2(270f, 64f),
                new Color(0.16f, 0.42f, 0.20f, 1f),
                () => { if (manager != null) manager.SaveGame("manual"); Refresh(); });
            MainMenuUI.MakeButton(root, "TombolMuat", "MUAT SAVE",
                new Vector2(145f, 52f), new Vector2(270f, 64f),
                new Color(0.55f, 0.38f, 0.10f, 1f),
                () => { if (manager != null && manager.LoadGame()) ClosePanel(); Refresh(); });
            MainMenuUI.MakeButton(root, "TombolMenuUtama", "MENU UTAMA",
                new Vector2(-145f, -28f), new Vector2(270f, 64f),
                new Color(0.35f, 0.30f, 0.26f, 1f),
                () => { if (manager != null) manager.SaveAndReturnToMenu(); });
            MainMenuUI.MakeButton(root, "TombolTutupSimpan", "TUTUP",
                new Vector2(145f, -28f), new Vector2(270f, 64f),
                new Color(0.52f, 0.13f, 0.13f, 1f), ClosePanel);

            MainMenuUI.MakeText(root, "LabelMusik", "Musik", 20,
                new Vector2(-225f, -112f), new Vector2(110f, 30f),
                Color.white, TextAnchor.MiddleRight);
            _musicSlider = MainMenuUI.MakeSlider(root, "SliderMusikGame",
                new Vector2(55f, -112f), new Vector2(380f, 28f),
                GameAudioManager.MusicVolume);
            MainMenuUI.MakeText(root, "LabelSfx", "SFX", 20,
                new Vector2(-225f, -158f), new Vector2(110f, 30f),
                Color.white, TextAnchor.MiddleRight);
            _sfxSlider = MainMenuUI.MakeSlider(root, "SliderSfxGame",
                new Vector2(55f, -158f), new Vector2(380f, 28f),
                GameAudioManager.SfxVolume);
            _musicSlider.onValueChanged.AddListener(v =>
                GameAudioManager.SetVolumes(v, GameAudioManager.SfxVolume));
            _sfxSlider.onValueChanged.AddListener(v =>
                GameAudioManager.SetVolumes(GameAudioManager.MusicVolume, v));

            MainMenuUI.MakeText(root, "Catatan",
                "Save JSON: ekonomi, heat, wilayah, riset, bangunan,\n" +
                "jalan, truk, letnan & Capo. Auto-save tiap 30 detik.",
                18, new Vector2(0f, -228f), new Vector2(580f, 52f),
                new Color(0.78f, 0.75f, 0.68f), TextAnchor.MiddleCenter);
            PanelRoot.SetActive(false);

            // Toast status di bawah HUD atas.
            ToastText = MainMenuUI.MakeText(canvas, "ToastSimpan", "", 24,
                Vector2.zero, new Vector2(900f, 40f),
                new Color(0.98f, 0.85f, 0.40f), TextAnchor.MiddleCenter);
            var trect = ToastText.GetComponent<RectTransform>();
            trect.anchorMin = trect.anchorMax = new Vector2(0.5f, 1f);
            trect.anchoredPosition = new Vector2(0f, -170f);
            var shadow = ToastText.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(2f, -2f);
            ToastText.gameObject.SetActive(false);

            // Layar Hardcore permadeath.
            _gameOverRoot = new GameObject("PanelHardcoreTamat",
                typeof(RectTransform), typeof(Image));
            _gameOverRoot.transform.SetParent(canvas, false);
            var grect = _gameOverRoot.GetComponent<RectTransform>();
            grect.anchorMin = Vector2.zero;
            grect.anchorMax = Vector2.one;
            grect.offsetMin = grect.offsetMax = Vector2.zero;
            _gameOverRoot.GetComponent<Image>().color =
                new Color(0.10f, 0.02f, 0.02f, 0.92f);
            MainMenuUI.MakeText(_gameOverRoot.transform, "JudulTamat",
                "KERAJAAN RUNTUH", 56, new Vector2(0f, 120f),
                new Vector2(1000f, 72f),
                new Color(0.95f, 0.30f, 0.25f), TextAnchor.MiddleCenter);
            MainMenuUI.MakeText(_gameOverRoot.transform, "IsiTamat",
                "Hardcore Survival: Capo jatuh dan tidak ada letnan\n" +
                "tersisa untuk suksesi. Save dihapus (permadeath).",
                26, new Vector2(0f, 30f), new Vector2(1000f, 80f),
                Color.white, TextAnchor.MiddleCenter);
            MainMenuUI.MakeButton(_gameOverRoot.transform,
                "TombolTamatKeMenu", "KEMBALI KE MENU UTAMA",
                new Vector2(0f, -80f), new Vector2(440f, 70f),
                new Color(0.52f, 0.13f, 0.13f, 1f),
                () => { if (manager != null) manager.SaveAndReturnToMenu(); });
            _gameOverRoot.SetActive(false);
        }
    }
}
