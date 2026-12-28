using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using GameTycoon.Camera;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 45: Menu Pengaturan Lengkap &amp; Pilihan Bahasa
    /// (ID / EN). Satu sumber kebenaran pengaturan perangkat:
    /// - Volume Master (AudioListener.volume, memengaruhi SEMUA
    ///   suara) + Musik/SFX (delegasi GameAudioManager Tahap 14,
    ///   kunci PlayerPrefs lama tetap dipakai).
    /// - Sensitivitas geser (pan) &amp; zoom sentuh: diterapkan ke
    ///   MobileIsometricCamera (drag 1 jari, pinch, scroll).
    /// - Preset Grafis URP Rendah/Sedang/Tinggi: QualitySettings
    ///   level (Low/Medium/High) + renderScale, shadowDistance,
    ///   dan MSAA pada UniversalRenderPipelineAsset aktif.
    /// - Bahasa Bahasa Indonesia / English: kamus teks kunci UI
    ///   + event perubahan, diterapkan seketika tanpa restart
    ///   (modal Pengaturan, Menu Jeda, Menu Utama).
    /// Tersimpan di PlayerPrefs (pengaturan perangkat, tersedia
    /// dari Menu Utama sebelum ada save) dan ikut save JSON
    /// SaveLoadManager seperti volume Musik/SFX sejak Tahap 14.
    /// </summary>
    public class GameSettingsManager : MonoBehaviour
    {
        public static GameSettingsManager Instance { get; private set; }

        public enum GameLanguage { Indonesian = 0, English = 1 }
        public enum GraphicsPreset { Low = 0, Medium = 1, High = 2 }

        public const float MinSensitivity = 0.3f;
        public const float MaxSensitivity = 2.0f;

        const string MasterKey = "set_master";
        const string PanKey = "set_pan_sens";
        const string ZoomKey = "set_zoom_sens";
        const string QualityKey = "set_quality";
        const string LanguageKey = "set_language";

        public float MasterVolume { get; private set; } = 1f;
        public float MusicVolume => GameAudioManager.MusicVolume;
        public float SfxVolume => GameAudioManager.SfxVolume;
        public float PanSensitivity { get; private set; } = 1f;
        public float ZoomSensitivity { get; private set; } = 1f;
        public GraphicsPreset Quality { get; private set; } =
            GraphicsPreset.Medium;
        public GameLanguage Language { get; private set; } =
            GameLanguage.Indonesian;
        public bool IsEnglish => Language == GameLanguage.English;

        /// <summary>Preset grafis terakhir yang benar-benar
        /// diterapkan ke QualitySettings + aset URP (untuk UI/log).</summary>
        public string AppliedQualityName { get; private set; } = "-";
        public float AppliedRenderScale { get; private set; } = -1f;
        public float AppliedShadowDistance { get; private set; } = -1f;
        public int AppliedMsaa { get; private set; } = -1;
        public int AppliedShadowCascades { get; private set; } = -1;

        /// <summary>Dipicu tiap pengaturan berubah (UI segar).</summary>
        public event Action OnSettingsChanged;

        bool _initialized;

        void Awake() => Init();

        /// <summary>Muat PlayerPrefs + terapkan (perekam manual).</summary>
        public void Init()
        {
            Instance = this;
            if (_initialized) { ApplyAll(); return; }
            _initialized = true;
            MasterVolume = Mathf.Clamp01(
                PlayerPrefs.GetFloat(MasterKey, 1f));
            PanSensitivity = Mathf.Clamp(
                PlayerPrefs.GetFloat(PanKey, 1f),
                MinSensitivity, MaxSensitivity);
            ZoomSensitivity = Mathf.Clamp(
                PlayerPrefs.GetFloat(ZoomKey, 1f),
                MinSensitivity, MaxSensitivity);
            Quality = (GraphicsPreset)Mathf.Clamp(
                PlayerPrefs.GetInt(QualityKey, (int)GraphicsPreset.Medium),
                0, 2);
            Language = (GameLanguage)Mathf.Clamp(
                PlayerPrefs.GetInt(LanguageKey, 0), 0, 1);
            ApplyAll();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void ApplyAll()
        {
            AudioListener.volume = MasterVolume;
            ApplyCameraSensitivity();
            // Grafis hanya diterapkan saat bermain: di edit-mode
            // (setup batchmode) mengubah aset URP/QualitySettings
            // akan mengotori file proyek. Perekam preview memaksa
            // lewat ApplyGraphics(force: true) lalu memulihkan.
            if (Application.isPlaying) ApplyGraphics();
        }

        // ------------------------------------------------------ volume
        public void SetMasterVolume(float value)
        {
            MasterVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(MasterKey, MasterVolume);
            PlayerPrefs.Save();
            AudioListener.volume = MasterVolume;
            Changed("master=" + MasterVolume.ToString("F2"));
        }

        public void SetMusicVolume(float value)
        {
            GameAudioManager.SetVolumes(value, SfxVolume);
            Changed("musik=" + MusicVolume.ToString("F2"));
        }

        public void SetSfxVolume(float value)
        {
            GameAudioManager.SetVolumes(MusicVolume, value);
            Changed("sfx=" + SfxVolume.ToString("F2"));
        }

        // ------------------------------------------------- sensitivitas
        public void SetPanSensitivity(float value)
        {
            PanSensitivity = Mathf.Clamp(value,
                MinSensitivity, MaxSensitivity);
            PlayerPrefs.SetFloat(PanKey, PanSensitivity);
            PlayerPrefs.Save();
            ApplyCameraSensitivity();
            Changed("pan=" + PanSensitivity.ToString("F2"));
        }

        public void SetZoomSensitivity(float value)
        {
            ZoomSensitivity = Mathf.Clamp(value,
                MinSensitivity, MaxSensitivity);
            PlayerPrefs.SetFloat(ZoomKey, ZoomSensitivity);
            PlayerPrefs.Save();
            ApplyCameraSensitivity();
            Changed("zoom=" + ZoomSensitivity.ToString("F2"));
        }

        /// <summary>Tulis sensitivitas ke kamera isometrik scene.</summary>
        public void ApplyCameraSensitivity()
        {
            var iso = FindFirstObjectByType<MobileIsometricCamera>();
            if (iso == null) return;
            iso.panSensitivity = PanSensitivity;
            iso.zoomSensitivity = ZoomSensitivity;
        }

        // ------------------------------------------------------- grafis
        public void SetQuality(GraphicsPreset preset)
        {
            Quality = preset;
            PlayerPrefs.SetInt(QualityKey, (int)Quality);
            PlayerPrefs.Save();
            if (Application.isPlaying) ApplyGraphics();
            Changed("grafis=" + Quality);
        }

        /// <summary>
        /// Terapkan preset ke QualitySettings (level bernama
        /// Low/Medium/High) dan UniversalRenderPipelineAsset
        /// aktif: renderScale, shadowDistance, MSAA.
        /// force=true hanya perekam preview edit-mode.
        /// </summary>
        public void ApplyGraphics(bool force = false)
        {
            if (!Application.isPlaying && !force) return;
            string levelName = Quality == GraphicsPreset.Low ? "Low" :
                               Quality == GraphicsPreset.High ? "High" :
                               "Medium";
            int index = Array.IndexOf(QualitySettings.names, levelName);
            if (index >= 0)
                QualitySettings.SetQualityLevel(index, true);
            AppliedQualityName =
                QualitySettings.names[QualitySettings.GetQualityLevel()];

            var urp = GraphicsSettings.currentRenderPipeline
                as UniversalRenderPipelineAsset;
            if (urp != null)
            {
                // Upgrade HD: ketajaman dinaikkan seimbang untuk
                // S10 Lite (Adreno 640). Dulu Android diringankan
                // habis-habisan (post/SMAA/MSAA mati, renderScale
                // Medium 0.75) saat akar crash belum ketemu;
                // crash ternyata serialisasi scene biner, bukan
                // post. Sekarang: Tinggi renderScale 1.0, Sedang
                // 0.95, MSAA 2x Android (4x desktop), shadow
                // 2048 soft, ACES+Bloom lewat VisualHD (Sedang
                // bloom tipis, Rendah post mati total). Staging
                // AndroidSceneStager tetap menahan post di frame
                // pertama; VisualHD menyalakannya sesudahnya.
                bool android = Application.platform ==
                               RuntimePlatform.Android;
                urp.supportsHDR = !android ||
                                  Quality == GraphicsPreset.High;
                QualitySettings.anisotropicFiltering =
                    AnisotropicFiltering.Enable; // PerTexture
                switch (Quality)
                {
                    case GraphicsPreset.Low:
                        urp.renderScale = android ? 0.70f : 0.80f;
                        urp.shadowDistance = android ? 70f : 100f;
                        urp.msaaSampleCount = 1;
                        urp.mainLightShadowmapResolution = 1024;
                        urp.shadowCascadeCount = 1;
                        break;
                    case GraphicsPreset.High:
                        urp.renderScale = 1.00f;
                        urp.shadowDistance = android ? 160f : 240f;
                        urp.msaaSampleCount = android ? 2 : 4;
                        urp.mainLightShadowmapResolution = 2048;
                        urp.shadowCascadeCount = 2;
                        break;
                    default:
                        urp.renderScale = android ? 0.95f : 1.00f;
                        urp.shadowDistance = android ? 120f : 180f;
                        urp.msaaSampleCount = android ? 2 : 4;
                        urp.mainLightShadowmapResolution = 2048;
                        urp.shadowCascadeCount = android ? 1 : 2;
                        break;
                }
                if (VisualHD.Instance != null)
                    VisualHD.Instance.ApplyPost((int)Quality);
                AppliedRenderScale = urp.renderScale;
                AppliedShadowDistance = urp.shadowDistance;
                AppliedMsaa = urp.msaaSampleCount;
                AppliedShadowCascades = urp.shadowCascadeCount;
            }
            Debug.Log("TAHAP45_GRAFIS preset=" + Quality +
                      " level=" + AppliedQualityName +
                      " renderScale=" +
                      AppliedRenderScale.ToString("F2") +
                      " shadow=" +
                      AppliedShadowDistance.ToString("F0") +
                      " msaa=" + AppliedMsaa +
                      " cascade=" + AppliedShadowCascades);
        }

        // ------------------------------------------------------- bahasa
        public void SetLanguage(GameLanguage language)
        {
            Language = language;
            PlayerPrefs.SetInt(LanguageKey, (int)Language);
            PlayerPrefs.Save();
            Changed("bahasa=" + Language);
        }

        /// <summary>Pilih teks sesuai bahasa aktif (seketika).</summary>
        public string T(string indonesian, string english) =>
            IsEnglish ? english : indonesian;

        static readonly Dictionary<string, string[]> Texts =
            new Dictionary<string, string[]>
        {
            { "settings", new[] { "PENGATURAN", "SETTINGS" } },
            { "pause", new[] { "JEDA", "PAUSE" } },
            { "paused", new[] { "JEDA — permainan berhenti",
                                "PAUSED — game stopped" } },
            { "resume", new[] { "LANJUTKAN", "RESUME" } },
            { "main_menu", new[] { "MENU UTAMA", "MAIN MENU" } },
            { "close", new[] { "TUTUP", "CLOSE" } },
            { "master", new[] { "Volume Master", "Master Volume" } },
            { "music", new[] { "Musik", "Music" } },
            { "sfx", new[] { "Efek Suara (SFX)", "Sound Effects (SFX)" } },
            { "pan_sens", new[] { "Sensitivitas Geser",
                                  "Pan Sensitivity" } },
            { "zoom_sens", new[] { "Sensitivitas Zoom",
                                   "Zoom Sensitivity" } },
            { "graphics", new[] { "Kualitas Grafis (URP)",
                                  "Graphics Quality (URP)" } },
            { "low", new[] { "Rendah", "Low" } },
            { "medium", new[] { "Sedang", "Medium" } },
            { "high", new[] { "Tinggi", "High" } },
            { "language", new[] { "Bahasa / Language",
                                  "Language / Bahasa" } },
            { "reset", new[] { "ATUR ULANG BAWAAN", "RESET DEFAULTS" } },
            { "save_code", new[] { "Kode Simpanan (cadangan / pindah HP)",
                                   "Save Code (backup / transfer)" } },
            { "export_code", new[] { "EKSPOR KODE", "EXPORT CODE" } },
            { "import_code", new[] { "IMPOR KODE", "IMPORT CODE" } },
            { "continue", new[] { "LANJUTKAN", "CONTINUE" } },
            { "no_save", new[] { "belum ada save", "no save yet" } },
            { "tagline", new[] {
                "Bangun kerajaanmu di gurun Meksiko",
                "Build your empire in the Mexican desert" } },
            { "career", new[] {
                "CAREER / CAMPAIGN\nBangun kerajaan dari Valle Inicial",
                "CAREER / CAMPAIGN\nBuild an empire from Valle Inicial" } },
            { "hardcore", new[] {
                "HARDCORE SURVIVAL\nPermadeath: Capo jatuh tanpa letnan = tamat",
                "HARDCORE SURVIVAL\nPermadeath: fall with no lieutenant = over" } },
            { "sandbox", new[] {
                "SANDBOX\nCleanCash tanpa batas, bebas bereksperimen",
                "SANDBOX\nUnlimited CleanCash, experiment freely" } },
            { "footer", new[] {
                "Auto-save tiap 30 detik  •  Landscape  •  60 FPS",
                "Auto-save every 30 seconds  •  Landscape  •  60 FPS" } },
        };

        /// <summary>Teks UI kunci menurut bahasa aktif.</summary>
        public string Localize(string key)
        {
            if (Texts.TryGetValue(key, out var pair))
                return IsEnglish ? pair[1] : pair[0];
            return key;
        }

        // ------------------------------------------------- simpan/pulih
        /// <summary>Kembalikan semua pengaturan ke bawaan.</summary>
        public void ResetDefaults()
        {
            SetMasterVolume(1f);
            GameAudioManager.SetVolumes(0.7f, 0.9f);
            SetPanSensitivity(1f);
            SetZoomSensitivity(1f);
            SetQuality(GraphicsPreset.Medium);
            SetLanguage(GameLanguage.Indonesian);
            Debug.Log("TAHAP45_RESET_BAWAAN");
            OnSettingsChanged?.Invoke();
        }

        /// <summary>Pulihkan dari save JSON (SaveLoadManager).</summary>
        public void RestoreState(float master, float pan, float zoom,
                                 int quality, int language)
        {
            MasterVolume = Mathf.Clamp01(master);
            PanSensitivity = Mathf.Clamp(pan,
                MinSensitivity, MaxSensitivity);
            ZoomSensitivity = Mathf.Clamp(zoom,
                MinSensitivity, MaxSensitivity);
            Quality = (GraphicsPreset)Mathf.Clamp(quality, 0, 2);
            Language = (GameLanguage)Mathf.Clamp(language, 0, 1);
            PlayerPrefs.SetFloat(MasterKey, MasterVolume);
            PlayerPrefs.SetFloat(PanKey, PanSensitivity);
            PlayerPrefs.SetFloat(ZoomKey, ZoomSensitivity);
            PlayerPrefs.SetInt(QualityKey, (int)Quality);
            PlayerPrefs.SetInt(LanguageKey, (int)Language);
            PlayerPrefs.Save();
            ApplyAll();
            Debug.Log("TAHAP45_PULIH master=" +
                      MasterVolume.ToString("F2") +
                      " pan=" + PanSensitivity.ToString("F2") +
                      " zoom=" + ZoomSensitivity.ToString("F2") +
                      " grafis=" + Quality + " bahasa=" + Language);
            OnSettingsChanged?.Invoke();
        }

        void Changed(string detail)
        {
            Debug.Log("TAHAP45_PENGATURAN " + detail);
            OnSettingsChanged?.Invoke();
        }
    }
}
