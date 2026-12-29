using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Camera;

namespace GameTycoon.Core
{
    /// <summary>
    /// Culling prop berbasis jarak untuk peta 1200x1200 (target Android 60 FPS):
    /// renderer prop kecil (scatter, detail landmark) dimatikan bila jauh dari
    /// titik pandang kamera. Radius terlihat mengikuti zoom kamera sehingga
    /// vista peta penuh tetap menampilkan landmark, sedangkan saat bermain
    /// dekat hanya prop sekitar yang digambar. Tahap 15: radius diperketat
    /// (min 90, faktor zoom 2,2) + hysteresis 8% agar prop di tepi radius
    /// tidak berkedip saat kamera bergerak; statistiknya ditampilkan di
    /// footer minimap. Material prop memakai GPU Instancing (diaktifkan
    /// SetupTahap14, diverifikasi ulang SetupTahap15).
    /// </summary>
    public class PropCullingManager : MonoBehaviour
    {
        [Tooltip("Root yang renderer anaknya di-cull (scatter/detail).")]
        public Transform[] cullRoots;
        [Tooltip("Jarak minimum prop selalu tampil dari target kamera.")]
        public float minVisibleRadius = 135f; // 90 x 1,5 (Fase A)
        [Tooltip("Radius tampil = max(minVisibleRadius, zoom kamera x faktor ini).")]
        public float zoomRadiusFactor = 2.2f;
        public float checkInterval = 0.35f;

        public int TotalProps { get; private set; }
        public int VisibleProps { get; private set; }
        public int CulledProps => TotalProps - VisibleProps;
        public float VisibleRadius { get; private set; }

        readonly List<Renderer> _renderers = new List<Renderer>();
        readonly List<Vector3> _centers = new List<Vector3>();
        // Master2 E: bounds per renderer, jarak dihitung ke
        // titik terdekat AABB (mesh combine besar tidak
        // hilang hanya karena pusatnya jauh).
        readonly List<Bounds> _bounds = new List<Bounds>();
        readonly List<bool> _shown = new List<bool>();
        MobileIsometricCamera _iso;
        UnityEngine.Camera _cam;
        float _timer;
        bool _initDone;
        // Refresh terakhir: kamera diam + radius sama = hasil
        // culling pasti sama, loop ribuan renderer dilewati.
        Vector3 _lastFocus;
        float _lastRadius = -1f;

        void Awake() => Init();

        public void Init()
        {
          // Fix crash Android v2: culling gagal != crash fatal.
          try
          {
            _initDone = true;
            _renderers.Clear();
            _centers.Clear();
            _bounds.Clear();
            _shown.Clear();
            if (cullRoots != null)
                foreach (Transform root in cullRoots)
                {
                    if (root == null) continue;
                    foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.GetComponent<TextMesh>() != null) continue;
                        _renderers.Add(r);
                        _centers.Add(r.bounds.center);
                        _bounds.Add(r.bounds);
                        _shown.Add(r.enabled);
                    }
                }
            TotalProps = _renderers.Count;
            VisibleProps = TotalProps;
            _cam = UnityEngine.Camera.main;
            if (_cam != null)
                _iso = _cam.GetComponent<MobileIsometricCamera>();
            _lastRadius = -1f; // paksa evaluasi pertama
            // Fix crash Android v3: culling dievaluasi SEBELUM
            // frame pertama (sebelumnya menunggu Update 0,35 dtk
            // sehingga semua renderer aktif digambar sekaligus)
            // dan radius Android diperketat.
            if (Application.platform == RuntimePlatform.Android)
            {
                minVisibleRadius = Mathf.Min(minVisibleRadius, 55f);
                zoomRadiusFactor = Mathf.Min(zoomRadiusFactor, 1.4f);
            }
            Refresh();
          }
          catch (Exception ex)
          {
              Debug.LogError("FIXV2 PropCullingManager.Init gagal: " + ex);
          }
        }

        void Update()
        {
            // Waktu tak berskala: pause (timeScale 0) tidak
            // membekukan culling, speed 3x tidak membuatnya
            // refresh 3x lebih sering secara wall-clock.
            _timer -= Time.unscaledDeltaTime;
            if (_timer <= 0f)
            {
                _timer = checkInterval;
                Refresh();
            }
        }

        /// <summary>Daftarkan root prop runtime (VisualHD) ke
        /// culling jarak yang sama; renderer duplikat dilewati.</summary>
        public void RegisterRoot(Transform root)
        {
            if (root == null) return;
            if (!_initDone) Init();
            int added = 0;
            foreach (Renderer r in
                     root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.GetComponent<TextMesh>() != null) continue;
                if (_renderers.Contains(r)) continue;
                _renderers.Add(r);
                _centers.Add(r.bounds.center);
                _bounds.Add(r.bounds);
                _shown.Add(r.enabled);
                added++;
            }
            TotalProps = _renderers.Count;
            _lastRadius = -1f;
            Refresh();
            Debug.Log("CULL_REGISTER root=" + root.name +
                      " ditambah=" + added +
                      " total=" + TotalProps);
        }

        /// <summary>Evaluasi culling sekarang (juga dipanggil perekam preview).</summary>
        public void Refresh()
        {
          try
          {
            if (_renderers.Count == 0 && !_initDone) Init();
            if (_iso == null)
            {
                // Kamera mungkin belum ada saat Init (scene
                // berganti); cari lagi hanya selama belum ketemu.
                if (_cam == null) _cam = UnityEngine.Camera.main;
                if (_cam != null)
                    _iso = _cam.GetComponent<MobileIsometricCamera>();
            }
            Vector3 focus = _iso != null ? _iso.DesiredTarget
                : (_cam != null
                    ? _cam.transform.position : Vector3.zero);
            float zoom = _iso != null ? _iso.DesiredZoom : 60f;
            float radius = Mathf.Max(minVisibleRadius, zoom * zoomRadiusFactor);
            VisibleRadius = radius;
            // Tanpa alokasi per refresh; dan bila fokus/radius
            // praktis tidak berubah sejak refresh lalu, keadaan
            // tampil semua prop juga tidak berubah.
            if (_lastRadius > 0f &&
                Mathf.Abs(radius - _lastRadius) < 0.01f &&
                (focus - _lastFocus).sqrMagnitude < 0.01f)
                return;
            _lastFocus = focus;
            _lastRadius = radius;
            int visible = 0;
            for (int i = 0; i < _renderers.Count; i++)
            {
                Renderer r = _renderers[i];
                if (r == null) continue;
                // Jarak fokus ke titik terdekat bounds (XZ).
                Bounds b = i < _bounds.Count ? _bounds[i]
                    : new Bounds(_centers[i], Vector3.zero);
                float dx = Mathf.Max(0f,
                    Mathf.Abs(focus.x - b.center.x) - b.extents.x);
                float dz = Mathf.Max(0f,
                    Mathf.Abs(focus.z - b.center.z) - b.extents.z);
                float distSq = dx * dx + dz * dz;
                // Hysteresis: prop tampil bertahan sampai 1,08x radius,
                // prop tersembunyi baru muncul di dalam 0,96x radius.
                float limit = radius * (_shown[i] ? 1.08f : 0.96f);
                bool show = distSq <= limit * limit;
                _shown[i] = show;
                if (r.enabled != show) r.enabled = show;
                if (show) visible++;
            }
            VisibleProps = visible;
          }
          catch (Exception ex)
          {
              Debug.LogError("FIXV2 PropCullingManager.Refresh gagal: " + ex);
          }
        }
    }
}
