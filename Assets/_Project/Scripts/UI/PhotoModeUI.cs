using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 27: tombol MODE FOTO di menu atas + bar sinematik
    /// bawah layar selama mode foto aktif: AMBIL FOTO (PNG bersih
    /// tanpa UI), SUDUT JALAN (low-angle), PANORAMA, ORBIT otomatis,
    /// MIRING -/+ (tilt), SEMBUNYIKAN UI, dan KELUAR. Saat UI
    /// disembunyikan hanya tombol kecil TAMPILKAN UI di pojok kanan
    /// bawah yang tersisa untuk memulihkan. HUD lama tidak diubah;
    /// UI dibangun dari kode seperti tahap lain.
    /// </summary>
    public class PhotoModeUI : MonoBehaviour
    {
        public GameObject ToggleRoot { get; private set; }
        public GameObject BarRoot { get; private set; }
        public GameObject RestoreRoot { get; private set; }

        PhotoModeSystem _photo;
        Text _info;
        Text _orbitLabel;
        bool _built;
        bool _subscribed;
        float _refreshTimer;

        void Awake() => Init(null);

        public void Init(Canvas canvas)
        {
            _photo = PhotoModeSystem.Instance;
            if (_photo == null)
            {
                _photo = FindFirstObjectByType<PhotoModeSystem>();
                if (_photo != null) _photo.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            // Canvas sendiri jarak plane 1m: canvas HUD utama
            // ScreenSpaceCamera (plane 10m) bisa tertutup tanah/
            // bangunan saat kamera foto rendah & dekat.
            // Bersihkan root lama di canvas HUD utama (setup awal).
            DestroyOld(canvas.transform, "TombolModeFoto");
            DestroyOld(canvas.transform, "BarModeFoto");
            DestroyOld(canvas.transform, "TombolTampilkanUI");
            var own = OwnCanvas();
            DestroyOld(own, "TombolModeFoto");
            DestroyOld(own, "BarModeFoto");
            DestroyOld(own, "TombolTampilkanUI");
            BuildToggle(own);
            BuildBar(own);
            BuildRestore(own);
            Subscribe();
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            if (_photo == null) _photo = PhotoModeSystem.Instance;
            if (_photo != null) _photo.OnPhotoModeChanged += Refresh;
            _subscribed = _photo != null;
        }

        void OnDestroy()
        {
            if (_photo != null) _photo.OnPhotoModeChanged -= Refresh;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        public void Tick(float deltaTime)
        {
            _refreshTimer += deltaTime;
            if (_refreshTimer >= 0.25f)
            {
                _refreshTimer = 0f;
                Refresh();
            }
        }

        // ------------------------------------------------------ interaksi
        /// <summary>Tombol MODE FOTO menu atas (juga dipakai perekam).</summary>
        public bool PressPhotoButton()
        {
            if (_photo == null) return false;
            bool ok = _photo.EnterPhotoMode();
            Refresh();
            return ok;
        }

        public void PressExit()
        {
            if (_photo != null) _photo.ExitPhotoMode();
            Refresh();
        }

        /// <summary>Tombol SEMBUNYIKAN UI di bar mode foto.</summary>
        public void PressHideUi()
        {
            if (_photo != null) _photo.SetUiHidden(true);
            Refresh();
        }

        /// <summary>Tombol TAMPILKAN UI (memulihkan bar).</summary>
        public void PressRestoreUi()
        {
            if (_photo != null) _photo.SetUiHidden(false);
            Refresh();
        }

        public string PressCapture()
        {
            string path = _photo != null ? _photo.CapturePhoto() : "";
            Refresh();
            return path;
        }

        public void PressStreetLevel()
        {
            if (_photo != null) _photo.PresetStreetLevel();
            Refresh();
        }

        public void PressPanorama()
        {
            if (_photo != null) _photo.PresetPanorama();
            Refresh();
        }

        public void PressOrbit()
        {
            if (_photo != null) _photo.SetAutoOrbit(!_photo.AutoOrbit);
            Refresh();
        }

        public void PressTilt(float delta)
        {
            if (_photo != null) _photo.AddTilt(delta);
            Refresh();
        }

        public void Refresh()
        {
            bool active = _photo != null && _photo.IsActive;
            bool hidden = active && _photo.UiHidden;
            if (ToggleRoot != null) ToggleRoot.SetActive(!active);
            if (BarRoot != null) BarRoot.SetActive(active && !hidden);
            if (RestoreRoot != null) RestoreRoot.SetActive(hidden);
            if (active)
            {
                if (BarRoot != null && BarRoot.activeSelf)
                    BarRoot.transform.SetAsLastSibling();
                if (RestoreRoot != null && RestoreRoot.activeSelf)
                    RestoreRoot.transform.SetAsLastSibling();
            }
            if (_orbitLabel != null)
                _orbitLabel.text = "ORBIT: " +
                    (_photo != null && _photo.AutoOrbit ? "ON" : "OFF");
            if (_info != null && _photo != null && _photo.Iso != null)
            {
                var iso = _photo.Iso;
                _info.text =
                    "MODE FOTO — geser 1 jari: orbit • cubit: zoom jalanan" +
                    " • putar 2 jari: tilt\nPitch " +
                    iso.DesiredPitch.ToString("F0") + "°  Zoom " +
                    iso.DesiredZoom.ToString("F0") + "  Tilt " +
                    iso.DesiredRoll.ToString("F0") + "°  Foto diambil: " +
                    _photo.PhotosTaken +
                    (_photo.LastPhotoPath.Length > 0
                        ? "  • tersimpan: " +
                          System.IO.Path.GetFileName(_photo.LastPhotoPath)
                        : "");
            }
        }

        // ------------------------------------------------------ bangun UI
        void BuildToggle(Transform canvas)
        {
            ToggleRoot = new GameObject("TombolModeFoto",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            // Menu atas, kanan dari panel HUD saldo.
            Place(ToggleRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                  new Vector2(320f, -14f), new Vector2(200f, 48f));
            ToggleRoot.GetComponent<Image>().color =
                new Color(0.10f, 0.42f, 0.52f, 0.95f);
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(() => PressPhotoButton());
            var label = MakeText(ToggleRoot.transform, "LabelModeFoto",
                "MODE FOTO", 20, Color.white, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
        }

        void BuildBar(Transform canvas)
        {
            BarRoot = new GameObject("BarModeFoto",
                typeof(RectTransform), typeof(Image));
            BarRoot.transform.SetParent(canvas, false);
            Place(BarRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(0f, 12f), new Vector2(1180f, 118f));
            BarRoot.GetComponent<Image>().color =
                new Color(0.04f, 0.10f, 0.13f, 0.88f);
            var root = BarRoot.transform;

            _info = MakeText(root, "InfoModeFoto", "", 16,
                new Color(0.75f, 0.95f, 1f), TextAnchor.MiddleCenter);
            Place(_info.rectTransform, new Vector2(0.5f, 1f),
                  new Vector2(0.5f, 1f), new Vector2(0f, -4f),
                  new Vector2(1140f, 44f));

            float x = -565f;
            AddBarButton(root, ref x, 170f, "AMBIL FOTO",
                new Color(0.12f, 0.55f, 0.30f), () => PressCapture());
            AddBarButton(root, ref x, 160f, "SUDUT JALAN",
                new Color(0.10f, 0.42f, 0.52f), PressStreetLevel);
            AddBarButton(root, ref x, 140f, "PANORAMA",
                new Color(0.10f, 0.42f, 0.52f), PressPanorama);
            var orbit = AddBarButton(root, ref x, 130f, "ORBIT: OFF",
                new Color(0.35f, 0.30f, 0.55f), PressOrbit);
            _orbitLabel = orbit.GetComponentInChildren<Text>();
            AddBarButton(root, ref x, 105f, "MIRING -",
                new Color(0.45f, 0.35f, 0.12f), () => PressTilt(-6f));
            AddBarButton(root, ref x, 105f, "MIRING +",
                new Color(0.45f, 0.35f, 0.12f), () => PressTilt(6f));
            AddBarButton(root, ref x, 180f, "SEMBUNYIKAN UI",
                new Color(0.30f, 0.30f, 0.34f), PressHideUi);
            AddBarButton(root, ref x, 110f, "KELUAR",
                new Color(0.62f, 0.16f, 0.16f), PressExit);
        }

        Button AddBarButton(Transform root, ref float x, float width,
                            string label, Color color,
                            UnityEngine.Events.UnityAction action)
        {
            var btn = MakeButton(root, "Tombol" + label.Replace(" ", ""),
                label, color, 16);
            Place(btn.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(x + width / 2f, 10f),
                  new Vector2(width, 50f));
            btn.onClick.AddListener(action);
            x += width + 10f;
            return btn;
        }

        void BuildRestore(Transform canvas)
        {
            RestoreRoot = new GameObject("TombolTampilkanUI",
                typeof(RectTransform), typeof(Image), typeof(Button));
            RestoreRoot.transform.SetParent(canvas, false);
            Place(RestoreRoot.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  // Agak ke dalam: canvas ikut miring saat tilt,
                  // tombol pojok ekstrem bisa keluar frame.
                  new Vector2(-110f, 110f), new Vector2(220f, 56f));
            RestoreRoot.GetComponent<Image>().color =
                new Color(0.10f, 0.42f, 0.52f, 0.92f);
            RestoreRoot.GetComponent<Button>().onClick
                .AddListener(PressRestoreUi);
            var label = MakeText(RestoreRoot.transform,
                "LabelTampilkanUI", "TAMPILKAN UI", 19,
                Color.white, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
            RestoreRoot.SetActive(false);
        }

        static Transform OwnCanvas()
        {
            var existing = GameObject.Find("CanvasModeFoto");
            GameObject go = existing != null &&
                existing.GetComponent<Canvas>() != null
                ? existing
                : new GameObject("CanvasModeFoto",
                    typeof(Canvas), typeof(CanvasScaler),
                    typeof(GraphicRaycaster));
            var c = go.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceCamera;
            c.worldCamera = FindFirstObjectByType<UnityEngine.Camera>();
            c.planeDistance = 1f;
            c.sortingOrder = 50;
            if (existing != null) return go.transform;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f);
            scaler.matchWidthOrHeight = 0.5f;
            return go.transform;
        }

        // ------------------------------------------------------ util
        static void DestroyOld(Transform canvas, string name)
        {
            var old = canvas.Find(name);
            if (old == null) return;
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }

        static Text MakeText(Transform parent, string name,
                             string content, int fontSize, Color color,
                             TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>(
                "LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.alignment = anchor;
            text.color = color;
            text.text = content;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        static Button MakeButton(Transform parent, string name,
                                 string label, Color color,
                                 int fontSize = 20)
        {
            var go = new GameObject(name,
                typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            var text = MakeText(go.transform, "Label", label, fontSize,
                                Color.white, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
            return go.GetComponent<Button>();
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
    }
}
