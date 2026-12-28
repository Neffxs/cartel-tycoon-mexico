using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace GameTycoon.Core
{
    /// <summary>
    /// Lokalisasi terpusat Cartel Tycoon Mexico (ID &lt;-&gt; EN),
    /// real-time tanpa restart dan tanpa mengubah script UI yang
    /// sudah ada.
    ///
    /// Cara kerja:
    /// - Bootstrap otomatis setelah scene pertama dimuat
    ///   (RuntimeInitializeOnLoadMethod AfterSceneLoad),
    ///   DontDestroyOnLoad, jadi tidak perlu dipasang manual di
    ///   scene MainMenu maupun Main.
    /// - Mengait ke GameSettingsManager: Instance bisa masih null
    ///   di awal, jadi di-poll tiap frame sampai ada (dan dikait
    ///   ulang bila instance berganti), lalu berlangganan
    ///   OnSettingsChanged. SetLanguage langsung memicu
    ///   ForceRefresh, bahasa berganti seketika.
    /// - Scan berkala 0,25 detik semua UnityEngine.UI.Text dan
    ///   TextMesh (termasuk yang inactive) di scene aktif.
    ///   Teks asli tiap komponen disimpan; bila teks komponen
    ///   berubah dari hasil terjemahan terakhir, perubahan itu
    ///   dianggap teks asli baru (mis. HUD memperbarui angka,
    ///   toast baru, label modal diganti game).
    /// - Mode EN: teks asli diterjemahkan ID -&gt; EN.
    ///   Mode ID: teks asli dikembalikan; bila teks asli ternyata
    ///   berbahasa Inggris (mis. hasil GameSettingsManager.T /
    ///   Localize yang terpasang saat mode EN), diterjemahkan
    ///   balik EN -&gt; ID dari kamus pasangan yang sama.
    /// - Komponen yang punya LocalizedText di GameObject yang
    ///   sama dilewati (komponen itu mengatur teksnya sendiri),
    ///   begitu juga textComponent milik InputField (isi ketikan
    ///   pemain, mis. kode simpanan / nama kartel, tidak boleh
    ///   diterjemahkan; placeholder-nya tetap diterjemahkan).
    ///
    /// Kamus ada di LocalizationDictionary (frasa persis +
    /// kata per kata). Tidak ada dependensi TextMeshPro.
    /// </summary>
    public class LocalizationManager : MonoBehaviour
    {
        public static LocalizationManager Instance { get; private set; }

        /// <summary>Bahasa aktif: true = English, false = Indonesia.</summary>
        public bool IsEnglish => _english;

        /// <summary>Jumlah komponen teks yang terdaftar &amp; dikelola.</summary>
        public int LocalizedCount => _entries.Count;

        /// <summary>Jumlah entri kamus (frasa + kata).</summary>
        public int DictionaryEntryCount =>
            LocalizationDictionary.EntryCount;

        /// <summary>Dipicu tiap bahasa aktif berganti (LocalizedText).</summary>
        public event Action OnLanguageChanged;

        const float ScanIntervalSeconds = 0.25f;

        sealed class Entry
        {
            public Component Component;
            public bool IsTextMesh;
            public string Original = string.Empty;
            public string LastApplied = string.Empty;
        }

        readonly Dictionary<int, Entry> _entries =
            new Dictionary<int, Entry>();

        GameSettingsManager _settings;
        bool _english;
        bool _languageKnown;
        bool _loggedReady;
        float _scanTimer;

        // -------------------------------------------------- bootstrap
        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("[LocalizationManager]");
            DontDestroyOnLoad(go);
            go.AddComponent<LocalizationManager>();
        }

        void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void Start()
        {
            HookSettings();
            Scan(force: true);
            LogReadyOnce();
        }

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            UnhookSettings();
            if (Instance == this) Instance = null;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // Scene baru: teks scene lama dibersihkan saat scan,
            // teks scene baru langsung diterjemahkan bahasa aktif.
            _scanTimer = ScanIntervalSeconds;
            Scan(force: true);
        }

        void Update()
        {
            // Instance GameSettingsManager bisa null di awal atau
            // berganti antar-scene: poll murah tiap frame.
            if (GameSettingsManager.Instance != _settings)
                HookSettings();

            _scanTimer += Time.unscaledDeltaTime;
            if (_scanTimer >= ScanIntervalSeconds)
            {
                _scanTimer = 0f;
                Scan(force: false);
            }
        }

        // ---------------------------------------------------- settings
        void HookSettings()
        {
            UnhookSettings();
            _settings = GameSettingsManager.Instance;
            if (_settings == null) return;
            _settings.OnSettingsChanged += OnSettingsChanged;
            ApplyLanguageFromSettings(forceRefresh: true);
        }

        void UnhookSettings()
        {
            if (_settings != null)
                _settings.OnSettingsChanged -= OnSettingsChanged;
            _settings = null;
        }

        void OnSettingsChanged() =>
            ApplyLanguageFromSettings(forceRefresh: true);

        void ApplyLanguageFromSettings(bool forceRefresh)
        {
            if (_settings == null) return;
            bool english = _settings.IsEnglish;
            bool changed = !_languageKnown || english != _english;
            _english = english;
            _languageKnown = true;
            if (forceRefresh) Scan(force: true);
            if (changed) OnLanguageChanged?.Invoke();
        }

        // --------------------------------------------------------- API
        /// <summary>
        /// Terjemahkan string lewat kamus terpusat.
        /// english=true: ID -&gt; EN; english=false: EN -&gt; ID.
        /// </summary>
        public string Translate(string text, bool english) =>
            LocalizationDictionary.Translate(text, english);

        /// <summary>Versi statis Translate (tanpa perlu Instance).</summary>
        public static string TranslateText(string text, bool english) =>
            LocalizationDictionary.Translate(text, english);

        /// <summary>
        /// Pindai ulang semua teks sekarang juga dan terapkan
        /// bahasa aktif dari teks asli yang tersimpan.
        /// </summary>
        public void ForceRefresh()
        {
            if (GameSettingsManager.Instance != _settings)
                HookSettings();
            else if (_settings != null)
                ApplyLanguageFromSettings(forceRefresh: false);
            Scan(force: true);
            LogReadyOnce();
        }

        void LogReadyOnce()
        {
            if (_loggedReady) return;
            _loggedReady = true;
            Debug.Log("LOKALISASI siap entri=" + DictionaryEntryCount +
                      " komponen=" + LocalizedCount);
        }

        // -------------------------------------------------------- scan
        void Scan(bool force)
        {
            PruneDestroyed();

            var activeScene = SceneManager.GetActiveScene();

            var texts = FindObjectsByType<Text>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < texts.Length; i++)
                RegisterOrApply(texts[i], isTextMesh: false,
                    activeScene, force);

            var meshes = FindObjectsByType<TextMesh>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < meshes.Length; i++)
                RegisterOrApply(meshes[i], isTextMesh: true,
                    activeScene, force);
        }

        void RegisterOrApply(Component component, bool isTextMesh,
            Scene activeScene, bool force)
        {
            if (component == null) return;

            var scene = component.gameObject.scene;
            if (scene != activeScene &&
                scene.name != "DontDestroyOnLoad")
                return;

            int id = component.GetInstanceID();

            if (ShouldSkip(component))
            {
                _entries.Remove(id);
                return;
            }

            Entry entry;
            if (!_entries.TryGetValue(id, out entry))
            {
                entry = new Entry
                {
                    Component = component,
                    IsTextMesh = isTextMesh,
                    Original = GetText(component, isTextMesh),
                    LastApplied = null,
                };
                _entries[id] = entry;
                ApplyEntry(entry);
                return;
            }

            entry.Component = component;
            entry.IsTextMesh = isTextMesh;
            string current = GetText(component, isTextMesh);
            if (!force && current == entry.LastApplied) return;
            if (current != entry.LastApplied)
            {
                // Game mengganti teks: itu teks asli baru.
                entry.Original = current;
            }
            ApplyEntry(entry);
        }

        void ApplyEntry(Entry entry)
        {
            string original = entry.Original ?? string.Empty;
            // Mode EN: ID -> EN. Mode ID: kembalikan asli, dan
            // bila asli berbahasa Inggris terjemahkan balik.
            string applied = LocalizationDictionary.Translate(
                original, _english);
            entry.LastApplied = applied;
            if (GetText(entry.Component, entry.IsTextMesh) != applied)
                SetText(entry.Component, entry.IsTextMesh, applied);
        }

        void PruneDestroyed()
        {
            if (_entries.Count == 0) return;
            List<int> dead = null;
            foreach (var pair in _entries)
            {
                if (pair.Value.Component == null)
                {
                    if (dead == null) dead = new List<int>();
                    dead.Add(pair.Key);
                }
            }
            if (dead == null) return;
            for (int i = 0; i < dead.Count; i++)
                _entries.Remove(dead[i]);
        }

        static bool ShouldSkip(Component component)
        {
            // LocalizedText mengatur teksnya sendiri.
            if (component.GetComponent<LocalizedText>() != null)
                return true;

            // Isi ketikan pemain di InputField jangan diterjemahkan
            // (placeholder adalah Text terpisah, tetap diterjemahkan).
            var text = component as Text;
            if (text != null)
            {
                var input = text.GetComponentInParent<InputField>(true);
                if (input != null && input.textComponent == text)
                    return true;
            }
            return false;
        }

        static string GetText(Component component, bool isTextMesh)
        {
            if (component == null) return string.Empty;
            string value = isTextMesh
                ? ((TextMesh)component).text
                : ((Text)component).text;
            return value ?? string.Empty;
        }

        static void SetText(Component component, bool isTextMesh,
            string value)
        {
            if (component == null) return;
            if (isTextMesh) ((TextMesh)component).text = value;
            else ((Text)component).text = value;
        }
    }
}
