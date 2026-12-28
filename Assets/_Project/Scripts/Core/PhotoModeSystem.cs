using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using GameTycoon.Camera;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 27: Mode Foto &amp; kamera sinematik bebas.
    /// Masuk mode foto menyembunyikan semua elemen HUD di semua
    /// canvas (keadaan aktif tiap elemen diingat persis lalu
    /// dipulihkan saat keluar), membuka kamera bebas
    /// MobileIsometricCamera (sudut rendah setinggi jalan, orbit
    /// halus manual/otomatis, tilt), dan tombol AMBIL FOTO
    /// merender frame bersih tanpa UI apa pun ke PNG di
    /// persistentDataPath/Photos (di Android: folder data aplikasi,
    /// siap dibagikan). Jumlah foto tersimpan di save JSON.
    /// Kamera &amp; HUD lama tidak diubah perilakunya di luar mode ini.
    /// </summary>
    public class PhotoModeSystem : MonoBehaviour
    {
        public static PhotoModeSystem Instance { get; private set; }

        /// <summary>Nama root UI mode foto yang tidak ikut disembunyikan.</summary>
        public static readonly string[] PhotoRootNames =
            { "TombolModeFoto", "BarModeFoto", "TombolTampilkanUI" };

        public bool IsActive { get; private set; }
        /// <summary>UI mode foto sendiri sedang disembunyikan.</summary>
        public bool UiHidden { get; private set; }
        /// <summary>Orbit otomatis sinematik sedang berjalan.</summary>
        public bool AutoOrbit { get; private set; }
        /// <summary>Total foto yang pernah diambil (save JSON).</summary>
        public int PhotosTaken { get; private set; }
        public string LastPhotoPath { get; private set; } = "";
        public MobileIsometricCamera Iso { get; private set; }

        public event Action OnPhotoModeChanged;

        // Elemen HUD yang disembunyikan + keadaan aktif aslinya.
        readonly List<GameObject> _hiddenHud = new List<GameObject>();
        bool _initialized;

        void Awake() => Init();

        public void Init()
        {
            if (_initialized) { Instance = this; return; }
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }
            Instance = this;
            _initialized = true;
            Iso = FindFirstObjectByType<MobileIsometricCamera>();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Orbit otomatis halus (perekam memanggil manual).</summary>
        public void Tick(float deltaTime)
        {
            if (!IsActive || !AutoOrbit || Iso == null) return;
            Iso.AddOrbit(8f * deltaTime, 0f);
        }

        // ------------------------------------------------------ masuk/keluar
        public bool EnterPhotoMode()
        {
            if (IsActive) return true;
            if (Iso == null)
                Iso = FindFirstObjectByType<MobileIsometricCamera>();
            if (Iso == null) return false;
            IsActive = true;
            UiHidden = false;
            AutoOrbit = false;
            HideAllHud();
            Iso.SetPhotoMode(true);
            OnPhotoModeChanged?.Invoke();
            return true;
        }

        public void ExitPhotoMode()
        {
            if (!IsActive) return;
            IsActive = false;
            UiHidden = false;
            AutoOrbit = false;
            if (Iso != null) Iso.SetPhotoMode(false);
            RestoreHud();
            OnPhotoModeChanged?.Invoke();
        }

        public void TogglePhotoMode()
        {
            if (IsActive) ExitPhotoMode();
            else EnterPhotoMode();
        }

        /// <summary>Sembunyikan/tampilkan bar UI mode foto sendiri
        /// (tombol TAMPILKAN UI kecil tetap ada untuk memulihkan).</summary>
        public void SetUiHidden(bool hidden)
        {
            UiHidden = hidden;
            OnPhotoModeChanged?.Invoke();
        }

        public void SetAutoOrbit(bool on)
        {
            AutoOrbit = on;
            OnPhotoModeChanged?.Invoke();
        }

        // ------------------------------------------------------ preset kamera
        /// <summary>Preset sudut rendah setinggi jalan di target kini.</summary>
        public void PresetStreetLevel()
        {
            if (Iso == null) return;
            Iso.SetCinematic(14f, Iso.DesiredRoll);
            Iso.SetDesired(Iso.DesiredTarget, Iso.DesiredYaw, 12f);
            OnPhotoModeChanged?.Invoke();
        }

        /// <summary>Preset panorama isometrik lebar.</summary>
        public void PresetPanorama()
        {
            if (Iso == null) return;
            Iso.SetCinematic(38f, 0f);
            Iso.SetDesired(Iso.DesiredTarget, Iso.DesiredYaw, 55f);
            OnPhotoModeChanged?.Invoke();
        }

        public void AddTilt(float delta)
        {
            if (Iso == null) return;
            Iso.AddTilt(delta);
            OnPhotoModeChanged?.Invoke();
        }

        // ------------------------------------------------------ ambil foto
        /// <summary>
        /// Render satu frame bersih (semua canvas dimatikan sesaat,
        /// termasuk bar mode foto) ke PNG 1920x1080 di
        /// persistentDataPath/Photos. Mengembalikan path, "" bila gagal.
        /// </summary>
        public string CapturePhoto()
        {
            var cam = Iso != null
                ? Iso.GetComponent<UnityEngine.Camera>()
                : UnityEngine.Camera.main;
            if (cam == null) return "";

            var canvases = FindObjectsByType<Canvas>(
                FindObjectsSortMode.None);
            var wasEnabled = new bool[canvases.Length];
            for (int i = 0; i < canvases.Length; i++)
            {
                wasEnabled[i] = canvases[i].enabled;
                canvases[i].enabled = false;
            }

            var rt = new RenderTexture(1920, 1080, 24,
                                       RenderTextureFormat.ARGB32);
            var prevTarget = cam.targetTexture;
            float prevAspect = cam.aspect;
            string path = "";
            try
            {
                cam.targetTexture = rt;
                cam.aspect = 1920f / 1080f;
                cam.Render();
                RenderTexture.active = rt;
                var tex = new Texture2D(1920, 1080,
                                        TextureFormat.RGB24, false);
                tex.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
                tex.Apply();
                string dir = Path.Combine(
                    Application.persistentDataPath, "Photos");
                Directory.CreateDirectory(dir);
                path = Path.Combine(dir,
                    "cartel_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") +
                    "_" + (PhotosTaken + 1) + ".png");
                File.WriteAllBytes(path, tex.EncodeToPNG());
                if (Application.isPlaying) Destroy(tex);
                else DestroyImmediate(tex);
            }
            catch (Exception e)
            {
                Debug.LogWarning("PHOTO_CAPTURE_GAGAL " + e.Message);
                path = "";
            }
            finally
            {
                RenderTexture.active = null;
                cam.targetTexture = prevTarget;
                cam.aspect = prevAspect;
                if (Application.isPlaying) Destroy(rt);
                else DestroyImmediate(rt);
                for (int i = 0; i < canvases.Length; i++)
                    if (canvases[i] != null)
                        canvases[i].enabled = wasEnabled[i];
            }

            if (path.Length > 0)
            {
                PhotosTaken++;
                LastPhotoPath = path;
                OnPhotoModeChanged?.Invoke();
            }
            return path;
        }

        // ------------------------------------------------------ HUD
        /// <summary>Jumlah elemen HUD yang sedang disembunyikan.</summary>
        public int HiddenHudCount => _hiddenHud.Count;

        void HideAllHud()
        {
            _hiddenHud.Clear();
            foreach (var canvas in FindObjectsByType<Canvas>(
                         FindObjectsSortMode.None))
            {
                var root = canvas.transform;
                for (int i = 0; i < root.childCount; i++)
                {
                    var child = root.GetChild(i).gameObject;
                    if (IsPhotoRoot(child.name)) continue;
                    if (!child.activeSelf) continue;
                    _hiddenHud.Add(child);
                    child.SetActive(false);
                }
            }
        }

        void RestoreHud()
        {
            foreach (var go in _hiddenHud)
                if (go != null) go.SetActive(true);
            _hiddenHud.Clear();
        }

        static bool IsPhotoRoot(string name)
        {
            foreach (var n in PhotoRootNames)
                if (name == n) return true;
            return false;
        }

        // ------------------------------------------------------ save
        public void ResetPhotoMode()
        {
            if (IsActive) ExitPhotoMode();
            PhotosTaken = 0;
            LastPhotoPath = "";
        }

        /// <summary>Tahap 27: pulihkan statistik foto dari save JSON.</summary>
        public void RestoreState(int photosTaken)
        {
            PhotosTaken = Mathf.Max(0, photosTaken);
        }
    }
}
