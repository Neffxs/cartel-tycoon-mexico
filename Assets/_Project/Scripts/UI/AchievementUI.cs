using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 35: chip pencapaian, toast popup saat pencapaian
    /// terbuka, dan panel daftar 20 pencapaian + pasang/lepas
    /// skin kendaraan &amp; markas, dibangun dari kode seperti
    /// tahap lain. Chip di kiri atas di bawah chip cuaca
    /// Tahap 33. Toast antre satu per satu di tengah atas agar
    /// beberapa pencapaian sekaligus tetap terbaca. Baris panel
    /// menunjukkan nama, syarat, progres nyata/target, hadiah,
    /// dan status TERBUKA/terkunci; tombol skin terkunci
    /// menampilkan pencapaian pembukanya.
    /// </summary>
    public class AchievementUI : MonoBehaviour
    {
        public GameObject ChipRoot { get; private set; }
        public GameObject ToastRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public bool IsToastVisible =>
            ToastRoot != null && ToastRoot.activeSelf;
        public string ToastText =>
            _toastBody != null ? _toastBody.text : "";
        public int QueuedToasts => _toastQueue.Count;

        AchievementManager _system;
        Text _chipLabel;
        Text _toastTitle;
        Text _toastBody;
        Text _panelSummary;
        readonly List<Text> _rowTexts = new List<Text>();
        readonly List<Image> _rowImages = new List<Image>();
        readonly List<Button> _skinButtons = new List<Button>();
        readonly List<Text> _skinLabels = new List<Text>();
        readonly Queue<AchievementManager.Definition> _toastQueue =
            new Queue<AchievementManager.Definition>();
        float _toastSecondsLeft;
        bool _built;
        bool _subscribed;
        float _refreshTimer;

        void Awake() => Init(null);

        public void Init(Canvas canvas)
        {
            _system = AchievementManager.Instance;
            if (_system == null)
            {
                _system = FindFirstObjectByType<AchievementManager>();
                if (_system != null) _system.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "ChipPencapaian");
            DestroyOld(canvas.transform, "ToastPencapaian");
            DestroyOld(canvas.transform, "PanelPencapaian");
            BuildChip(canvas.transform);
            BuildToast(canvas.transform);
            BuildPanel(canvas.transform);
            Subscribe();
            ToastRoot.SetActive(false);
            PanelRoot.SetActive(false);
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed || _system == null) return;
            _system.OnAchievementUnlocked += HandleUnlocked;
            _system.OnAchievementsChanged += Refresh;
            _subscribed = true;
        }

        void OnDestroy()
        {
            if (_system == null) return;
            _system.OnAchievementUnlocked -= HandleUnlocked;
            _system.OnAchievementsChanged -= Refresh;
        }

        void Update()
        {
            if (Application.isPlaying)
                Tick(Time.unscaledDeltaTime);
        }

        /// <summary>Antre toast + segarkan berkala (perekam manual).</summary>
        public void Tick(float deltaTime)
        {
            if (ToastRoot != null && ToastRoot.activeSelf)
            {
                _toastSecondsLeft -= deltaTime;
                if (_toastSecondsLeft <= 0f)
                {
                    ToastRoot.SetActive(false);
                    ShowNextToast();
                }
            }
            else ShowNextToast();

            _refreshTimer += deltaTime;
            if (_refreshTimer >= 0.5f)
            {
                _refreshTimer = 0f;
                Refresh();
            }
        }

        void HandleUnlocked(AchievementManager.Definition def)
        {
            _toastQueue.Enqueue(def);
            ShowNextToast();
            Refresh();
        }

        void ShowNextToast()
        {
            if (ToastRoot == null || ToastRoot.activeSelf ||
                _toastQueue.Count == 0 || _system == null) return;
            var def = _toastQueue.Dequeue();
            _toastTitle.text = "PENCAPAIAN TERBUKA!";
            string skin = def.unlockSkin != SkinKind.None
                ? "  •  Skin baru: " +
                  _system.SkinName(def.unlockSkin, def.skinForVehicle)
                : "";
            _toastBody.text = def.name + " — " + def.description +
                              "\nHadiah +$" +
                              def.cashReward.ToString("N0") +
                              " CleanCash" + skin;
            _toastSecondsLeft = 3.2f;
            ToastRoot.SetActive(true);
            ToastRoot.transform.SetAsLastSibling();
        }

        /// <summary>Tutup toast sekarang (antrean lanjut).</summary>
        public void CloseToast()
        {
            if (ToastRoot != null) ToastRoot.SetActive(false);
            _toastSecondsLeft = 0f;
            ShowNextToast();
        }

        public void TogglePanel()
        {
            if (PanelRoot == null) return;
            if (PanelRoot.activeSelf) ClosePanel();
            else OpenPanel();
        }

        public void OpenPanel()
        {
            if (PanelRoot != null)
            {
                PanelRoot.SetActive(true);
                PanelRoot.transform.SetAsLastSibling();
                if (ToastRoot != null && ToastRoot.activeSelf)
                    ToastRoot.transform.SetAsLastSibling();
            }
            Refresh();
        }

        public void ClosePanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(false);
            Refresh();
        }

        static string ShortSkin(SkinKind kind) =>
            kind == SkinKind.Golden ? "Emas"
            : kind == SkinKind.Tactical ? "Taktis" : "Standar";

        // --------------------------------------------------------- isi
        public void Refresh()
        {
            if (!_built || _system == null) return;
            if (ChipRoot != null) ChipRoot.SetActive(true);
            if (_chipLabel != null)
                _chipLabel.text = "PENCAPAIAN " +
                    _system.UnlockedCount + "/" + _system.TotalCount +
                    "  •  Skin " +
                    ShortSkin(_system.VehicleSkin) + "/" +
                    ShortSkin(_system.HeadquartersSkin);
            if (_panelSummary != null)
                _panelSummary.text =
                    "Terbuka " + _system.UnlockedCount + " dari " +
                    _system.TotalCount +
                    " pencapaian  •  Total hadiah diterima $" +
                    _system.TotalRewardCash.ToString("N0") +
                    "  •  Raid dilewati " + _system.RaidsSurvived +
                    "x (bintang 5: " +
                    _system.FiveStarRaidsSurvived + "x)";

            for (int i = 0; i < _rowTexts.Count &&
                            i < AchievementManager.Definitions.Length;
                 i++)
            {
                var def = AchievementManager.Definitions[i];
                bool open = _system.IsUnlocked(i);
                int progress = _system.ProgressOf(i);
                int target = _system.TargetOf(i);
                string skin = def.unlockSkin != SkinKind.None
                    ? "  •  Buka skin " +
                      _system.SkinName(def.unlockSkin,
                                       def.skinForVehicle)
                    : "";
                _rowTexts[i].text =
                    (open ? "[TERBUKA] " : "[ ] ") + def.name +
                    " — " + def.description +
                    "   (" + progress.ToString("N0") + "/" +
                    target.ToString("N0") + ")" +
                    "\n      Hadiah +$" +
                    def.cashReward.ToString("N0") + skin;
                _rowTexts[i].color = open
                    ? new Color(1f, 0.88f, 0.45f)
                    : new Color(0.88f, 0.90f, 0.94f);
                _rowImages[i].color = open
                    ? new Color(0.38f, 0.28f, 0.06f, 0.97f)
                    : new Color(0.13f, 0.16f, 0.20f, 0.97f);
            }

            // Tombol skin: 0-2 kendaraan, 3-5 markas.
            var kinds = new[]
            {
                SkinKind.None, SkinKind.Golden, SkinKind.Tactical,
            };
            for (int s = 0; s < _skinButtons.Count && s < 6; s++)
            {
                bool forVehicle = s < 3;
                var kind = kinds[s % 3];
                bool unlocked = _system.IsSkinUnlocked(kind, forVehicle);
                bool active = forVehicle
                    ? _system.VehicleSkin == kind
                    : _system.HeadquartersSkin == kind;
                _skinButtons[s].interactable = unlocked;
                _skinButtons[s].GetComponent<Image>().color = active
                    ? new Color(0.72f, 0.50f, 0.08f, 0.98f)
                    : unlocked
                        ? new Color(0.20f, 0.34f, 0.42f, 0.98f)
                        : new Color(0.16f, 0.16f, 0.18f, 0.9f);
                _skinLabels[s].text =
                    (forVehicle ? "Kendaraan: " : "Markas: ") +
                    _system.SkinName(kind, forVehicle)
                        .Replace("Kendaraan ", "")
                        .Replace("Markas ", "") +
                    (active ? " [AKTIF]"
                            : unlocked ? "" : " [TERKUNCI]");
            }
        }

        // ------------------------------------------------------ bangun UI
        void BuildChip(Transform canvas)
        {
            ChipRoot = new GameObject("ChipPencapaian",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ChipRoot.transform.SetParent(canvas, false);
            // Kiri atas, di bawah chip cuaca Tahap 33 (y -132).
            Place(ChipRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(16f, -186f), new Vector2(430f, 46f));
            ChipRoot.GetComponent<Image>().color =
                new Color(0.42f, 0.30f, 0.06f, 0.94f);
            _chipLabel = MakeText(ChipRoot.transform,
                "LabelChipPencapaian", "", 15, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_chipLabel.rectTransform);
            ChipRoot.GetComponent<Button>().onClick
                .AddListener(TogglePanel);
        }

        void BuildToast(Transform canvas)
        {
            ToastRoot = new GameObject("ToastPencapaian",
                typeof(RectTransform), typeof(Image));
            ToastRoot.transform.SetParent(canvas, false);
            Place(ToastRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                  new Vector2(0f, -240f), new Vector2(820f, 92f));
            ToastRoot.GetComponent<Image>().color =
                new Color(0.48f, 0.34f, 0.05f, 0.98f);
            _toastTitle = MakeText(ToastRoot.transform,
                "JudulToastPencapaian", "", 24,
                new Color(1f, 0.90f, 0.45f), TextAnchor.MiddleCenter);
            Place(_toastTitle.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(16f, -6f),
                  new Vector2(788f, 34f));
            _toastBody = MakeText(ToastRoot.transform,
                "IsiToastPencapaian", "", 18, Color.white,
                TextAnchor.MiddleCenter);
            Place(_toastBody.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(16f, -42f),
                  new Vector2(788f, 48f));
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelPencapaian",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                  new Vector2(0f, -6f), new Vector2(940f, 560f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.07f, 0.09f, 0.12f, 0.98f);
            var root = PanelRoot.transform;

            var title = MakeText(root, "JudulPanelPencapaian",
                "PENCAPAIAN & SKIN", 26, new Color(1f, 0.85f, 0.40f));
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -12f),
                  new Vector2(700f, 38f));
            _panelSummary = MakeText(root, "RingkasanPencapaian", "",
                16, new Color(0.85f, 0.90f, 0.95f));
            Place(_panelSummary.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -52f),
                  new Vector2(896f, 30f));

            // Tombol skin kendaraan (baris 1) & markas (baris 2).
            var kinds = new[]
            {
                SkinKind.None, SkinKind.Golden, SkinKind.Tactical,
            };
            for (int s = 0; s < 6; s++)
            {
                bool forVehicle = s < 3;
                var kind = kinds[s % 3];
                var button = MakeButton(root,
                    "TombolSkin" + s, "", new Color(0.2f, 0.3f, 0.4f),
                    16);
                Place(button.GetComponent<RectTransform>(),
                      new Vector2(0f, 1f), new Vector2(0f, 1f),
                      new Vector2(22f + (s % 3) * 304f,
                                  forVehicle ? -88f : -136f),
                      new Vector2(292f, 42f));
                bool vehicle = forVehicle;
                var captured = kind;
                button.onClick.AddListener(() =>
                {
                    if (_system == null) return;
                    if (vehicle) _system.TrySetVehicleSkin(captured);
                    else _system.TrySetHeadquartersSkin(captured);
                    Refresh();
                });
                _skinButtons.Add(button);
                _skinLabels.Add(
                    button.GetComponentInChildren<Text>());
            }

            // Daftar 20 pencapaian yang bisa digeser.
            var scrollGo = new GameObject("GeserPencapaian",
                typeof(RectTransform), typeof(Image),
                typeof(ScrollRect));
            scrollGo.transform.SetParent(root, false);
            Place(scrollGo.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(22f, -188f), new Vector2(896f, 300f));
            scrollGo.GetComponent<Image>().color =
                new Color(0.05f, 0.06f, 0.08f, 0.95f);
            var viewport = new GameObject("ViewportPencapaian",
                typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(scrollGo.transform, false);
            Stretch(viewport.GetComponent<RectTransform>());
            viewport.GetComponent<Image>().color = Color.white;
            viewport.GetComponent<Mask>().showMaskGraphic = false;
            var content = new GameObject("IsiPencapaian",
                typeof(RectTransform));
            content.transform.SetParent(viewport.transform, false);
            var contentRect = content.GetComponent<RectTransform>();
            contentRect.anchorMin = new Vector2(0f, 1f);
            contentRect.anchorMax = new Vector2(1f, 1f);
            contentRect.pivot = new Vector2(0.5f, 1f);
            contentRect.anchoredPosition = Vector2.zero;
            int rows = AchievementManager.Definitions.Length;
            contentRect.sizeDelta = new Vector2(0f, rows * 58f + 8f);
            for (int i = 0; i < rows; i++)
            {
                var row = new GameObject("BarisPencapaian" + i,
                    typeof(RectTransform), typeof(Image));
                row.transform.SetParent(content.transform, false);
                Place(row.GetComponent<RectTransform>(),
                      new Vector2(0f, 1f), new Vector2(0f, 1f),
                      new Vector2(6f, -6f - i * 58f),
                      new Vector2(884f, 52f));
                _rowImages.Add(row.GetComponent<Image>());
                var text = MakeText(row.transform,
                    "TeksPencapaian" + i, "", 16, Color.white);
                Place(text.rectTransform, new Vector2(0f, 1f),
                      new Vector2(0f, 1f), new Vector2(12f, -4f),
                      new Vector2(860f, 46f));
                _rowTexts.Add(text);
            }
            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.viewport = viewport.GetComponent<RectTransform>();
            scroll.content = contentRect;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            var close = MakeButton(root, "TombolTutupPencapaian",
                "TUTUP", new Color(0.35f, 0.35f, 0.38f), 17);
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(0f, 12f), new Vector2(300f, 42f));
            close.onClick.AddListener(ClosePanel);
        }

        /// <summary>Geser daftar panel (0 = atas, perekam preview).</summary>
        public void SetScroll(float normalized)
        {
            var scroll = PanelRoot != null
                ? PanelRoot.GetComponentInChildren<ScrollRect>() : null;
            if (scroll != null)
                scroll.verticalNormalizedPosition =
                    1f - Mathf.Clamp01(normalized);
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
