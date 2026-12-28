using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 40: overlay tutorial terpandu yang tidak
    /// menghalangi permainan (non-intrusive) — kartu tooltip
    /// singkat di atas-tengah, bingkai kuning berdenyut +
    /// panah beranimasi menunjuk tombol HUD langkah aktif
    /// (FARM / JALAN / EXPORT / LAUNDRY / SUAP PEJABAT),
    /// tombol SKIP TUTORIAL, dan tombol TUTORIAL di kolom kiri
    /// untuk menyembunyikan/menampilkan kartu atau mengulang
    /// tutorial setelah selesai/dilewati. Semua elemen overlay
    /// raycastTarget=false kecuali tombolnya, jadi sentuhan
    /// game tetap tembus. UI dibangun dari kode seperti tahap
    /// sebelumnya; HUD lama tidak diubah.
    /// </summary>
    public class GuidedTutorialUI : MonoBehaviour
    {
        public GameObject ToggleRoot { get; private set; }
        public GameObject CardRoot { get; private set; }
        public GameObject HighlightRoot { get; private set; }
        public GameObject ArrowRoot { get; private set; }
        public bool IsCardVisible =>
            CardRoot != null && CardRoot.activeSelf;
        public bool IsHighlightVisible =>
            HighlightRoot != null && HighlightRoot.activeSelf;
        /// <summary>Nama tombol HUD yang sedang disorot.</summary>
        public string HighlightedTarget { get; private set; } = "";

        GuidedTutorialManager _tutorial;
        Canvas _canvas;
        Text _toggleLabel;
        Text _title;
        Text _body;
        Text _progress;
        Button _skipButton;
        Text _skipLabel;
        Image[] _frameBars;
        Image _arrowShaft;
        Image _arrowHead;
        bool _built;
        bool _subscribed;
        bool _cardHidden;
        float _animTime;
        float _refreshTimer;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _tutorial = GuidedTutorialManager.Instance;
            if (_tutorial == null)
            {
                _tutorial =
                    FindFirstObjectByType<GuidedTutorialManager>();
                if (_tutorial != null) _tutorial.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;
            _canvas = canvas;

            DestroyOld(canvas.transform, "TombolTutorial");
            DestroyOld(canvas.transform, "KartuTutorial");
            DestroyOld(canvas.transform, "SorotTutorial");
            DestroyOld(canvas.transform, "PanahTutorial");
            BuildToggle(canvas.transform);
            BuildCard(canvas.transform);
            BuildHighlight(canvas.transform);
            BuildArrow(canvas.transform);
            Subscribe();
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            if (_tutorial == null)
                _tutorial = GuidedTutorialManager.Instance;
            if (_tutorial != null)
                _tutorial.OnTutorialChanged += Refresh;
            _subscribed = _tutorial != null;
        }

        void OnDestroy()
        {
            if (_tutorial != null)
                _tutorial.OnTutorialChanged -= Refresh;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Animasi panah/bingkai + segarkan berkala.</summary>
        public void Tick(float deltaTime)
        {
            if (!_built) return;
            _animTime += deltaTime;
            _refreshTimer += deltaTime;
            if (_refreshTimer >= 0.25f)
            {
                _refreshTimer = 0f;
                Refresh();
            }
            AnimateHighlight();
        }

        // ------------------------------------------------------ interaksi
        /// <summary>Tombol TUTORIAL: tampil/sembunyi kartu, atau
        /// ulangi tutorial bila sudah selesai/dilewati.</summary>
        public void PressToggle()
        {
            if (_tutorial == null) return;
            if (_tutorial.IsActive) _cardHidden = !_cardHidden;
            else
            {
                _cardHidden = false;
                _tutorial.StartTutorial();
            }
            Refresh();
        }

        /// <summary>Tombol SKIP TUTORIAL pada kartu tooltip.</summary>
        public bool PressSkip()
        {
            if (_tutorial == null)
                _tutorial = GuidedTutorialManager.Instance ??
                    FindFirstObjectByType<GuidedTutorialManager>();
            bool ok = _tutorial != null && _tutorial.SkipTutorial();
            if (ok)
            {
                _cardHidden = false;
                // Drawer yang dibuka tutorial ditutup lagi agar
                // layar bersih sesudah skip.
                if (HudOverhaul.Instance != null)
                    HudOverhaul.Instance.CloseDrawers();
            }
            Refresh();
            return ok;
        }

        /// <summary>Tampilkan kartu lagi (perekam / langkah baru).</summary>
        public void ShowCard()
        {
            _cardHidden = false;
            Refresh();
        }

        // ------------------------------------------------------ refresh
        public void Refresh()
        {
            if (!_built) return;
            if (_tutorial == null)
                _tutorial = GuidedTutorialManager.Instance;
            if (_tutorial == null) return;

            bool active = _tutorial.IsActive;
            // HUD Overhaul: modal Capo/Skill/Letnan tampil
            // sendirian; tutorial menunggu sampai modal ditutup.
            if (HudOverhaul.ModalGateOpen)
            {
                if (CardRoot != null) CardRoot.SetActive(false);
                if (HighlightRoot != null)
                    HighlightRoot.SetActive(false);
                if (ArrowRoot != null) ArrowRoot.SetActive(false);
                HighlightedTarget = "";
                return;
            }
            if (_toggleLabel != null)
                _toggleLabel.text = active
                    ? "TUTORIAL " + ((int)_tutorial.CurrentStep + 1) +
                      "/" + GuidedTutorialManager.StepCount
                    : "TUTORIAL ?";

            bool showCard = active && !_cardHidden;
            if (CardRoot != null) CardRoot.SetActive(showCard);
            if (showCard)
            {
                CardRoot.transform.SetAsLastSibling();
                _title.text = "TUTORIAL — " +
                    GuidedTutorialManager.StepTitle(
                        _tutorial.CurrentStep);
                _body.text = GuidedTutorialManager.StepTooltip(
                    _tutorial.CurrentStep);
                _progress.text = Dots() + "  " +
                                 _tutorial.ProgressText();
                if (_skipLabel != null)
                    _skipLabel.text = "SKIP TUTORIAL";
                // Skip selalu bisa ditekan selama kartu tampil
                // (kartu di depan drawer; latar kartu tembus tap,
                // tombolnya tidak).
                if (_skipButton != null)
                    _skipButton.interactable = true;
            }

            HighlightedTarget = active
                ? GuidedTutorialManager.StepTargetName(
                      _tutorial.CurrentStep)
                : "";
            PositionHighlight();
        }

        string Dots()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < GuidedTutorialManager.StepCount; i++)
            {
                if (i > 0) sb.Append(' ');
                sb.Append(i < _tutorial.StepsCompleted ? "[x]"
                        : i == (int)_tutorial.CurrentStep ? "[>]"
                        : "[ ]");
            }
            return sb.ToString();
        }

        /// <summary>
        /// Letakkan bingkai + panah tepat di tombol HUD target
        /// (koordinat lokal canvas dari sudut dunia tombol).
        /// </summary>
        void PositionHighlight()
        {
            bool show = _tutorial != null && _tutorial.IsActive &&
                        !_cardHidden &&
                        !string.IsNullOrEmpty(HighlightedTarget);
            RectTransform target = null;
            if (show && _canvas != null)
            {
                // HUD Overhaul: tombol target kini di dalam drawer,
                // cari rekursif dan buka drawer-nya bila tertutup.
                var found = HudOverhaul.FindRecursive(
                    _canvas.transform, HighlightedTarget);
                if (found != null)
                {
                    target = found.GetComponent<RectTransform>();
                    if (!found.gameObject.activeInHierarchy &&
                        HudOverhaul.Instance != null)
                    {
                        // Pertama: buka drawer/tab terkait +
                        // geser dock agar target terlihat.
                        HudOverhaul.Instance.OpenDrawerFor(found);
                        if (found.gameObject.activeInHierarchy)
                            HudOverhaul.Instance
                                .ScrollToTarget(found);
                        else
                        {
                            // Pemain menutup drawer: jangan paksa
                            // buka lagi, sorot tombol drawer-nya.
                            var drawerBtn = HudOverhaul.Instance
                                .DrawerButtonFor(found);
                            if (drawerBtn != null)
                                target = drawerBtn
                                    .GetComponent<RectTransform>();
                        }
                    }
                }
            }
            show = show && target != null &&
                   target.gameObject.activeInHierarchy;
            if (HighlightRoot != null)
                HighlightRoot.SetActive(show);
            if (ArrowRoot != null) ArrowRoot.SetActive(show);
            if (!show) return;

            var canvasRect = _canvas.GetComponent<RectTransform>();
            var corners = new Vector3[4];
            target.GetWorldCorners(corners);
            Vector3 min = canvasRect.InverseTransformPoint(corners[0]);
            Vector3 max = canvasRect.InverseTransformPoint(corners[2]);
            Vector2 center = new Vector2((min.x + max.x) * 0.5f,
                                         (min.y + max.y) * 0.5f);
            Vector2 size = new Vector2(Mathf.Abs(max.x - min.x) + 16f,
                                       Mathf.Abs(max.y - min.y) + 16f);

            var frame = HighlightRoot.GetComponent<RectTransform>();
            frame.anchoredPosition = center;
            frame.sizeDelta = size;
            LayoutFrameBars(size);
            HighlightRoot.transform.SetAsLastSibling();

            var arrow = ArrowRoot.GetComponent<RectTransform>();
            arrow.anchoredPosition = new Vector2(
                center.x, center.y + size.y * 0.5f + 34f);
            ArrowRoot.transform.SetAsLastSibling();
            if (CardRoot != null && CardRoot.activeSelf)
                CardRoot.transform.SetAsLastSibling();
        }

        void LayoutFrameBars(Vector2 size)
        {
            const float thick = 5f;
            // 0 atas, 1 bawah, 2 kiri, 3 kanan.
            PlaceBar(_frameBars[0], new Vector2(0f, size.y * 0.5f),
                     new Vector2(size.x, thick));
            PlaceBar(_frameBars[1], new Vector2(0f, -size.y * 0.5f),
                     new Vector2(size.x, thick));
            PlaceBar(_frameBars[2], new Vector2(-size.x * 0.5f, 0f),
                     new Vector2(thick, size.y));
            PlaceBar(_frameBars[3], new Vector2(size.x * 0.5f, 0f),
                     new Vector2(thick, size.y));
        }

        static void PlaceBar(Image bar, Vector2 pos, Vector2 size)
        {
            var rect = bar.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }

        void AnimateHighlight()
        {
            if (HighlightRoot == null ||
                !HighlightRoot.activeSelf) return;
            float pulse = 0.65f + 0.35f *
                          Mathf.Sin(_animTime * 5f);
            var frameColor = new Color(1f, 0.85f, 0.15f, pulse);
            if (_frameBars != null)
                foreach (var bar in _frameBars)
                    if (bar != null) bar.color = frameColor;
            if (ArrowRoot != null && ArrowRoot.activeSelf)
            {
                var arrow = ArrowRoot.GetComponent<RectTransform>();
                // Panah memantul turun-naik menunjuk tombol.
                float bounce = Mathf.Abs(Mathf.Sin(_animTime * 3.2f)) *
                               14f;
                var pos = arrow.anchoredPosition;
                // Basis disimpan di tag posisi bingkai: hitung dari
                // bingkai agar tidak melayang saat target pindah.
                var frame = HighlightRoot
                    .GetComponent<RectTransform>();
                pos.x = frame.anchoredPosition.x;
                pos.y = frame.anchoredPosition.y +
                        frame.sizeDelta.y * 0.5f + 40f - bounce;
                arrow.anchoredPosition = pos;
                float scale = 1f + 0.12f * Mathf.Sin(_animTime * 5f);
                arrow.localScale = new Vector3(scale, scale, 1f);
            }
            var arrowColor = new Color(1f, 0.80f, 0.10f, 1f);
            if (_arrowShaft != null) _arrowShaft.color = arrowColor;
            if (_arrowHead != null) _arrowHead.color = arrowColor;
        }

        // ------------------------------------------------------ bangun UI
        void BuildToggle(Transform canvas)
        {
            ToggleRoot = new GameObject("TombolTutorial",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            // Kolom kedua kiri, di atas tombol SKENARIO Tahap 39.
            Place(ToggleRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(166f, 424f), new Vector2(150f, 52f));
            ToggleRoot.GetComponent<Image>().color =
                new Color(0.55f, 0.38f, 0.05f, 0.95f); // emas tutorial
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(PressToggle);
            _toggleLabel = MakeText(ToggleRoot.transform,
                "LabelTutorial", "TUTORIAL", 16, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildCard(Transform canvas)
        {
            CardRoot = new GameObject("KartuTutorial",
                typeof(RectTransform), typeof(Image));
            CardRoot.transform.SetParent(canvas, false);
            Place(CardRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                  new Vector2(0f, -176f), new Vector2(680f, 128f));
            var cardImage = CardRoot.GetComponent<Image>();
            cardImage.color = new Color(0.10f, 0.08f, 0.02f, 0.94f);
            cardImage.raycastTarget = false; // sentuhan tembus
            var root = CardRoot.transform;

            _title = MakeText(root, "JudulTutorial", "", 21,
                              new Color(1f, 0.85f, 0.30f));
            Place(_title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(18f, -8f),
                  new Vector2(470f, 32f));

            _body = MakeText(root, "IsiTutorial", "", 16, Color.white);
            Place(_body.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(18f, -42f),
                  new Vector2(470f, 52f));

            _progress = MakeText(root, "KemajuanTutorial", "", 15,
                                 new Color(0.65f, 0.95f, 0.70f));
            Place(_progress.rectTransform, new Vector2(0f, 0f),
                  new Vector2(0f, 0f), new Vector2(18f, 8f),
                  new Vector2(470f, 28f));

            _skipButton = MakeButton(root, "TombolSkipTutorial",
                "SKIP TUTORIAL", new Color(0.65f, 0.16f, 0.16f), 17);
            Place(_skipButton.GetComponent<RectTransform>(),
                  new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                  new Vector2(-16f, 0f), new Vector2(164f, 56f));
            _skipLabel = _skipButton.GetComponentInChildren<Text>();
            _skipButton.onClick.AddListener(() => PressSkip());
        }

        void BuildHighlight(Transform canvas)
        {
            HighlightRoot = new GameObject("SorotTutorial",
                typeof(RectTransform));
            HighlightRoot.transform.SetParent(canvas, false);
            var rect = HighlightRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            _frameBars = new Image[4];
            for (int i = 0; i < 4; i++)
            {
                var bar = new GameObject("Bingkai" + i,
                    typeof(RectTransform), typeof(Image));
                bar.transform.SetParent(HighlightRoot.transform, false);
                var image = bar.GetComponent<Image>();
                image.color = new Color(1f, 0.85f, 0.15f, 1f);
                image.raycastTarget = false;
                _frameBars[i] = image;
            }
            HighlightRoot.SetActive(false);
        }

        void BuildArrow(Transform canvas)
        {
            ArrowRoot = new GameObject("PanahTutorial",
                typeof(RectTransform));
            ArrowRoot.transform.SetParent(canvas, false);
            var rect = ArrowRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(44f, 56f);

            var shaft = new GameObject("BatangPanah",
                typeof(RectTransform), typeof(Image));
            shaft.transform.SetParent(ArrowRoot.transform, false);
            _arrowShaft = shaft.GetComponent<Image>();
            _arrowShaft.color = new Color(1f, 0.80f, 0.10f, 1f);
            _arrowShaft.raycastTarget = false;
            PlaceBar(_arrowShaft, new Vector2(0f, 14f),
                     new Vector2(14f, 30f));

            var head = new GameObject("KepalaPanah",
                typeof(RectTransform), typeof(Image));
            head.transform.SetParent(ArrowRoot.transform, false);
            _arrowHead = head.GetComponent<Image>();
            _arrowHead.color = new Color(1f, 0.80f, 0.10f, 1f);
            _arrowHead.raycastTarget = false;
            PlaceBar(_arrowHead, new Vector2(0f, -8f),
                     new Vector2(30f, 30f));
            // Persegi diputar 45 derajat = ujung panah ke bawah.
            head.GetComponent<RectTransform>().localRotation =
                Quaternion.Euler(0f, 0f, 45f);
            ArrowRoot.SetActive(false);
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
