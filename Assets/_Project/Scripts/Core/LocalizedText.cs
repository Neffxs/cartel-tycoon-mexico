using System.Collections;
using UnityEngine;
using UnityEngine.UI;

namespace GameTycoon.Core
{
    /// <summary>
    /// Komponen lokalisasi opsional untuk teks yang ingin ditulis
    /// eksplisit dua bahasa (mis. label khusus yang tidak cukup
    /// diterjemahkan kamus LocalizationDictionary).
    ///
    /// Pasang di GameObject yang sama dengan UnityEngine.UI.Text
    /// atau TextMesh, isi field indonesian / english. Teks
    /// diterapkan saat OnEnable dan tiap bahasa berganti lewat
    /// GameSettingsManager.SetLanguage (real-time, tanpa restart).
    /// Bila salah satu field kosong, field lain diterjemahkan
    /// lewat kamus terpusat sebagai cadangan.
    ///
    /// LocalizationManager melewati komponen teks yang punya
    /// LocalizedText, jadi keduanya tidak saling menimpa.
    /// </summary>
    [DisallowMultipleComponent]
    public class LocalizedText : MonoBehaviour
    {
        [TextArea(1, 4)]
        [Tooltip("Teks Bahasa Indonesia.")]
        public string indonesian;

        [TextArea(1, 4)]
        [Tooltip("English text.")]
        public string english;

        Text _text;
        TextMesh _textMesh;
        LocalizationManager _manager;
        Coroutine _waitForManager;

        void Awake() => CacheComponents();

        void OnEnable()
        {
            CacheComponents();
            Apply();
            Subscribe();
        }

        void OnDisable()
        {
            Unsubscribe();
            if (_waitForManager != null)
            {
                StopCoroutine(_waitForManager);
                _waitForManager = null;
            }
        }

        /// <summary>Terapkan teks sesuai bahasa aktif sekarang.</summary>
        public void Apply()
        {
            CacheComponents();
            bool useEnglish = IsEnglishActive();
            string value;
            if (useEnglish)
            {
                value = !string.IsNullOrEmpty(english)
                    ? english
                    : LocalizationDictionary.Translate(
                        indonesian ?? string.Empty, english: true);
            }
            else
            {
                value = !string.IsNullOrEmpty(indonesian)
                    ? indonesian
                    : LocalizationDictionary.Translate(
                        english ?? string.Empty, english: false);
            }

            if (_text != null) _text.text = value;
            if (_textMesh != null) _textMesh.text = value;
        }

        static bool IsEnglishActive()
        {
            // Sumber kebenaran utama GameSettingsManager; manager
            // lokalisasi mengikuti dari sana.
            var settings = GameSettingsManager.Instance;
            if (settings != null) return settings.IsEnglish;
            var manager = LocalizationManager.Instance;
            return manager != null && manager.IsEnglish;
        }

        void CacheComponents()
        {
            if (_text == null) _text = GetComponent<Text>();
            if (_textMesh == null) _textMesh = GetComponent<TextMesh>();
            if (_text == null && _textMesh == null)
            {
                _text = GetComponentInChildren<Text>(true);
                if (_text == null)
                    _textMesh = GetComponentInChildren<TextMesh>(true);
            }
        }

        void Subscribe()
        {
            if (_manager != null) return;
            _manager = LocalizationManager.Instance;
            if (_manager != null)
            {
                _manager.OnLanguageChanged += Apply;
                Apply();
                return;
            }
            // Manager bootstrap setelah scene dimuat; tunggu sebentar.
            if (_waitForManager == null && isActiveAndEnabled)
                _waitForManager = StartCoroutine(WaitForManager());
        }

        IEnumerator WaitForManager()
        {
            while (LocalizationManager.Instance == null)
                yield return null;
            _waitForManager = null;
            if (!isActiveAndEnabled) yield break;
            Subscribe();
        }

        void Unsubscribe()
        {
            if (_manager == null) return;
            _manager.OnLanguageChanged -= Apply;
            _manager = null;
        }
    }
}
