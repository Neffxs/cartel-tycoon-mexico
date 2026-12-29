using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace GameTycoon.Camera
{
    /// <summary>
    /// Kamera isometrik untuk Android (sentuh) dan PC/editor.
    /// - Geser (pan) di bidang XZ : 1 jari drag, WASD, atau klik kanan drag.
    /// - Zoom halus 6..45        : pinch 2 jari atau scroll wheel.
    /// - Rotasi sumbu Y           : putar 2 jari atau tombol Q/E.
    /// Sentuhan/klik di atas elemen UI diabaikan.
    /// </summary>
    [RequireComponent(typeof(UnityEngine.Camera))]
    public class MobileIsometricCamera : MonoBehaviour
    {
        [Header("Target & Sudut")]
        [Tooltip("Titik di tanah (bidang XZ) yang dilihat kamera.")]
        public Vector3 target = Vector3.zero;
        [Tooltip("Sudut miring kamera (derajat). 50 = rasa isometrik.")]
        public float pitch = 50f;
        [Tooltip("Rotasi awal mengelilingi sumbu Y (derajat).")]
        public float yaw = 45f;

        [Header("Zoom")]
        public float zoom = 28f;
        public float minZoom = 6f;
        public float maxZoom = 1275f; // vista peta 1200 (Fase A)
        public float pinchZoomSpeed = 0.08f;
        [Tooltip("Scroll wheel: sumbu scroll ~0,1 per takik, jadi pengali besar.")]
        public float scrollZoomSpeed = 20f;

        [Header("Geser & Rotasi")]
        public float keyboardPanSpeed = 18f;
        public float rotateKeySpeed = 90f;
        [Tooltip("Batas area geser dari tengah peta 1200x1200 (Fase A).")]
        public float panLimit = 840f;
        [Tooltip("Kehalusan gerakan kamera (makin besar makin cepat menyusul).")]
        public float smoothing = 10f;

        /// <summary>
        /// Di-set true oleh BuildingPlacementSystem saat user menyeret
        /// preview bangunan, supaya kamera tidak ikut bergeser.
        /// </summary>
        public bool SuppressPan { get; set; }

        // ---- Tahap 45: sensitivitas sentuh dari Pengaturan ----
        [Header("Sensitivitas Pengaturan (Tahap 45)")]
        [Tooltip("Pengali geser 1 jari / klik kanan (0,3..2).")]
        public float panSensitivity = 1f;
        [Tooltip("Pengali pinch zoom & scroll (0,3..2).")]
        public float zoomSensitivity = 1f;

        // ---- Tahap 27: mode foto sinematik bebas ----
        [Header("Mode Foto (Tahap 27)")]
        [Tooltip("Zoom terdekat mode foto: sudut rendah setinggi jalan.")]
        public float photoMinZoom = 3f;
        public float photoMaxZoom = 90f;
        public float minPitch = 8f;
        public float maxPitch = 80f;
        [Tooltip("Kemiringan (tilt/roll) maksimum mode foto, derajat.")]
        public float maxRoll = 25f;
        /// <summary>True selama Mode Foto: orbit/tilt/low-angle bebas.</summary>
        public bool IsPhotoMode { get; private set; }
        float EffectiveMinZoom => IsPhotoMode ? photoMinZoom : minZoom;
        float EffectiveMaxZoom => IsPhotoMode ? photoMaxZoom : maxZoom;

        // Nilai tujuan (desired) vs nilai tampil (current) untuk gerakan halus.
        Vector3 _desiredTarget;
        float _desiredYaw;
        float _desiredZoom;

        Vector3 _curTarget;
        float _curYaw;
        float _curZoom;
        float _desiredPitch, _curPitch;
        bool _pitchInit;
        float _desiredRoll, _curRoll;

        // Keadaan sentuhan frame sebelumnya (untuk pinch & rotasi 2 jari).
        float _prevPinchDistance;
        float _prevTwistAngle;
        bool _wasTwoFinger;

        // Jari yang MULAI menyentuh di atas UI (drawer/tombol/
        // banner/minimap): seluruh gestur jari itu tidak boleh
        // menggeser kamera, walau jari kemudian meluncur keluar
        // UI. Tanpa ini tap drawer yang diseret = pan kamera.
        readonly HashSet<int> _uiBlockedFingers =
            new HashSet<int>();
        bool _rightDragBlocked;

        void Awake()
        {
            // Patch14 kamera pembuka: Gameplay/Career mulai
            // fokus dekat Valle Inicial (wilayah pemain penuh
            // di layar), bukan zoom out 10 region. Hanya bila
            // target/zoom masih default scene.
            if (target == Vector3.zero)
                target = new Vector3(-150f, 0f, 10f);
            if (zoom < 60f) zoom = 165f;
            _desiredTarget = _curTarget = ClampTarget(target);
            _desiredYaw = _curYaw = yaw;
            _desiredZoom = _curZoom = Mathf.Clamp(zoom, minZoom, maxZoom);
            _desiredPitch = _curPitch = pitch > 1f ? pitch : 50f;
            _desiredRoll = _curRoll = 0f;
            _pitchInit = true;
            ApplyTransform();
        }

        void Update()
        {
            // Tahap 31: kamera memakai waktu tak berskala agar
            // pause tidak membekukan geser/zoom dan 3x tidak
            // mempercepat kamera.
            HandleTouch();
            HandleMouseAndKeyboard();
            StepSmoothing(Time.unscaledDeltaTime);
        }

        // ---------------------------------------------------------- input sentuh
        void HandleTouch()
        {
            // Catat jari yang mulai di atas UI; lepas saat berakhir.
            for (int i = 0; i < Input.touchCount; i++)
            {
                Touch t = Input.GetTouch(i);
                if (t.phase == TouchPhase.Began &&
                    IsOverUI(t.fingerId))
                    _uiBlockedFingers.Add(t.fingerId);
                else if (t.phase == TouchPhase.Ended ||
                         t.phase == TouchPhase.Canceled)
                    _uiBlockedFingers.Remove(t.fingerId);
            }
            if (Input.touchCount == 0) _uiBlockedFingers.Clear();

            if (Input.touchCount == 1)
            {
                _wasTwoFinger = false;
                Touch touch = Input.GetTouch(0);
                if (SuppressPan) return;
                if (_uiBlockedFingers.Contains(touch.fingerId))
                    return;
                if (IsOverUI(touch.fingerId)) return;
                if (touch.phase == TouchPhase.Moved)
                {
                    // Mode foto: 1 jari = orbit halus + atur pitch.
                    if (IsPhotoMode)
                        AddOrbit(touch.deltaPosition.x * 0.25f,
                                 -touch.deltaPosition.y * 0.15f);
                    else
                        PanByScreenDelta(touch.deltaPosition);
                }
            }
            else if (Input.touchCount >= 2)
            {
                Touch a = Input.GetTouch(0);
                Touch b = Input.GetTouch(1);
                // Satu jari saja mulai di UI = bukan gestur kamera.
                if (_uiBlockedFingers.Contains(a.fingerId) ||
                    _uiBlockedFingers.Contains(b.fingerId) ||
                    IsOverUI(a.fingerId) || IsOverUI(b.fingerId))
                {
                    _wasTwoFinger = false;
                    return;
                }

                float distance = Vector2.Distance(a.position, b.position);
                float angle = Mathf.Atan2(b.position.y - a.position.y,
                                          b.position.x - a.position.x) * Mathf.Rad2Deg;

                if (_wasTwoFinger)
                {
                    // Pinch: jari menjauh = zoom in (jarak kamera mengecil).
                    float pinchDelta = distance - _prevPinchDistance;
                    _desiredZoom = Mathf.Clamp(_desiredZoom - pinchDelta * pinchZoomSpeed * zoomSensitivity,
                                               EffectiveMinZoom, EffectiveMaxZoom);
                    // Putar 2 jari = rotasi Y; mode foto = tilt (roll).
                    float twistDelta = Mathf.DeltaAngle(_prevTwistAngle, angle);
                    if (IsPhotoMode) AddTilt(twistDelta);
                    else _desiredYaw -= twistDelta;
                }

                _prevPinchDistance = distance;
                _prevTwistAngle = angle;
                _wasTwoFinger = true;
            }
            else
            {
                _wasTwoFinger = false;
            }
        }

        // ------------------------------------------------------- input PC/editor
        void HandleMouseAndKeyboard()
        {
            // WASD: geser relatif arah pandang kamera di bidang XZ.
            Vector3 forward = YawForward();
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 move = Vector3.zero;
            if (Input.GetKey(KeyCode.W)) move += forward;
            if (Input.GetKey(KeyCode.S)) move -= forward;
            if (Input.GetKey(KeyCode.D)) move += right;
            if (Input.GetKey(KeyCode.A)) move -= right;
            if (move.sqrMagnitude > 0f)
            {
                float speed = keyboardPanSpeed * (_desiredZoom / 28f);
                _desiredTarget = ClampTarget(_desiredTarget +
                    move.normalized * speed * Time.unscaledDeltaTime);
            }

            // Q/E: rotasi sumbu Y.
            if (Input.GetKey(KeyCode.Q)) _desiredYaw -= rotateKeySpeed * Time.unscaledDeltaTime;
            if (Input.GetKey(KeyCode.E)) _desiredYaw += rotateKeySpeed * Time.unscaledDeltaTime;

            // Tahap 27 mode foto: klik kiri drag = orbit+pitch,
            // R/F = pitch naik/turun, Z/X = tilt kiri/kanan.
            if (IsPhotoMode)
            {
                if (Input.GetMouseButton(0) && !IsOverUI(-1))
                {
                    var d = new Vector2(Input.GetAxis("Mouse X"),
                                        Input.GetAxis("Mouse Y"));
                    AddOrbit(d.x * 4f, -d.y * 3f);
                }
                if (Input.GetKey(KeyCode.R)) AddOrbit(0f, -45f * Time.unscaledDeltaTime);
                if (Input.GetKey(KeyCode.F)) AddOrbit(0f, 45f * Time.unscaledDeltaTime);
                if (Input.GetKey(KeyCode.Z)) AddTilt(-30f * Time.unscaledDeltaTime);
                if (Input.GetKey(KeyCode.X)) AddTilt(30f * Time.unscaledDeltaTime);
            }

            // Klik kanan drag: geser. Mulai di atas UI = gestur
            // itu diblokir sampai tombol dilepas.
            if (Input.GetMouseButtonDown(1))
                _rightDragBlocked = IsOverUI(-1);
            if (!Input.GetMouseButton(1)) _rightDragBlocked = false;
            if (!SuppressPan && Input.GetMouseButton(1) &&
                !_rightDragBlocked && !IsOverUI(-1))
            {
                var delta = new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
                // Mouse X/Y dalam satuan kasar; skalakan ke piksel semu.
                PanByScreenDelta(delta * 18f);
            }

            // Scroll wheel: zoom halus, diabaikan di atas UI.
            float scroll = Input.GetAxis("Mouse ScrollWheel");
            if (Mathf.Abs(scroll) > 0.0001f && !IsOverUI(-1))
            {
                _desiredZoom = Mathf.Clamp(_desiredZoom - scroll * scrollZoomSpeed * zoomSensitivity,
                                           EffectiveMinZoom, EffectiveMaxZoom);
            }
        }

        // ----------------------------------------------------------------- bantu
        /// <summary>Geser target mengikuti gerakan jari/mouse di
        /// layar (sensitivitas Tahap 45; perekam memanggil manual).</summary>
        public void PanByScreenDelta(Vector2 screenDelta)
        {
            // Skala geser mengikuti zoom: makin jauh kamera, makin jauh gesernya.
            float worldPerPixel = _desiredZoom * 1.6f / Mathf.Max(1, Screen.height);
            Vector3 forward = YawForward();
            Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
            Vector3 delta = (-right * screenDelta.x - forward * screenDelta.y) * worldPerPixel * panSensitivity;
            _desiredTarget = ClampTarget(_desiredTarget + delta);
        }

        Vector3 YawForward()
        {
            float rad = _desiredYaw * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad)).normalized;
        }

        /// <summary>Setengah peta 1200x1200: target pan tidak
        /// pernah keluar peta, apa pun panLimit serialisasi.</summary>
        public const float MapHalf = 600f;

        Vector3 ClampTarget(Vector3 p)
        {
            float limit = Mathf.Min(Mathf.Abs(panLimit), MapHalf);
            p.x = Mathf.Clamp(p.x, -limit, limit);
            p.z = Mathf.Clamp(p.z, -limit, limit);
            p.y = 0f;
            return p;
        }

        static bool IsOverUI(int fingerId)
        {
            if (EventSystem.current == null) return false;
            return fingerId >= 0
                ? EventSystem.current.IsPointerOverGameObject(fingerId)
                : EventSystem.current.IsPointerOverGameObject();
        }

        void ApplyTransform()
        {
            Quaternion rot = Quaternion.Euler(_curPitch, _curYaw, _curRoll);
            transform.position = _curTarget + rot * new Vector3(0f, 0f, -_curZoom);
            transform.rotation = rot;
            target = _curTarget;
            yaw = _curYaw;
            zoom = _curZoom;
            pitch = _curPitch;
        }

        // ------------------------------------------- API untuk sistem lain/video
        /// <summary>Titik tanah di tengah pandangan kamera (untuk spawn preview).</summary>
        public Vector3 CenterGroundPoint => _desiredTarget;

        public Vector3 DesiredTarget => _desiredTarget;
        public float DesiredYaw => _desiredYaw;
        public float DesiredZoom => _desiredZoom;

        /// <summary>Atur tujuan kamera; gerakan menyusul dengan halus.</summary>
        public void SetDesired(Vector3 newTarget, float newYaw, float newZoom)
        {
            EnsurePitchInit();
            _desiredTarget = ClampTarget(newTarget);
            _desiredYaw = newYaw;
            _desiredZoom = Mathf.Clamp(newZoom, EffectiveMinZoom,
                                       EffectiveMaxZoom);
        }

        // Awake tidak jalan di edit-mode perekam: inisialisasi pitch
        // dari field serialisasi pada pemakaian pertama.
        void EnsurePitchInit()
        {
            if (_pitchInit) return;
            _pitchInit = true;
            _desiredPitch = _curPitch = pitch > 1f ? pitch : 50f;
            _desiredRoll = _curRoll = 0f;
        }

        // ---- API Tahap 27: mode foto sinematik ----
        public float DesiredPitch => _desiredPitch;
        public float DesiredRoll => _desiredRoll;
        public float CurrentPitch => _curPitch;
        public float CurrentRoll => _curRoll;

        /// <summary>Masuk/keluar mode foto. Keluar: pitch kembali
        /// isometrik 50, tilt nol, zoom kembali rentang normal.</summary>
        public void SetPhotoMode(bool on)
        {
            IsPhotoMode = on;
            if (!on)
            {
                _desiredPitch = 50f;
                _desiredRoll = 0f;
                _desiredZoom = Mathf.Clamp(_desiredZoom, minZoom, maxZoom);
            }
        }

        /// <summary>Atur pitch (sudut rendah..atas) + tilt tujuan.</summary>
        public void SetCinematic(float newPitch, float newRoll)
        {
            EnsurePitchInit();
            _desiredPitch = Mathf.Clamp(newPitch, minPitch, maxPitch);
            _desiredRoll = Mathf.Clamp(newRoll, -maxRoll, maxRoll);
        }

        /// <summary>Orbit halus: yaw + pitch relatif (derajat).</summary>
        public void AddOrbit(float yawDelta, float pitchDelta)
        {
            _desiredYaw += yawDelta;
            _desiredPitch = Mathf.Clamp(_desiredPitch + pitchDelta,
                                        minPitch, maxPitch);
        }

        /// <summary>Tilt (roll) relatif, dibatasi ±maxRoll.</summary>
        public void AddTilt(float rollDelta)
        {
            _desiredRoll = Mathf.Clamp(_desiredRoll + rollDelta,
                                       -maxRoll, maxRoll);
        }

        /// <summary>Lompat langsung ke tujuan tanpa animasi halus.</summary>
        public void SnapToDesired()
        {
            _curTarget = _desiredTarget;
            _curYaw = _desiredYaw;
            _curZoom = _desiredZoom;
            _curPitch = _desiredPitch;
            _curRoll = _desiredRoll;
            ApplyTransform();
        }

        /// <summary>Majukan penghalusan manual (dipakai perekam preview).</summary>
        public void StepSmoothing(float deltaTime)
        {
            EnsurePitchInit();
            float t = 1f - Mathf.Exp(-smoothing * deltaTime);
            _curTarget = Vector3.Lerp(_curTarget, _desiredTarget, t);
            _curYaw = Mathf.LerpAngle(_curYaw, _desiredYaw, t);
            _curZoom = Mathf.Lerp(_curZoom, _desiredZoom, t);
            _curPitch = Mathf.Lerp(_curPitch, _desiredPitch, t);
            _curRoll = Mathf.Lerp(_curRoll, _desiredRoll, t);
            ApplyTransform();
        }
    }
}
