using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// Tahap 41: Legacy Ledger — buku sejarah dinasti Capo.
    /// Di scene Main: tombol LEGACY di atas tombol TUTORIAL
    /// membuka panel berisi pemerintahan yang sedang berjalan +
    /// semua Capo yang pernah jatuh (terbaru di atas). Di scene
    /// MainMenu tombol yang sama tampil di kanan atas (akses
    /// dari menu utama sesuai blueprint), membaca file legacy
    /// permanen walau belum ada save game.
    /// </summary>
    public class HallOfFameUI : MonoBehaviour
    {
        public GameObject PanelRoot { get; private set; }
        public GameObject ToggleRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public string BodyText => _body != null ? _body.text : "";

        Text _title;
        Text _body;
        Text _toggleLabel;
        bool _initialized;
        bool _inMainMenu;

        void Awake() => Init(null);

        void Start() => Init(null);

        /// <summary>Bangun UI (idempoten; perekam memanggil manual).</summary>
        public void Init(Canvas canvas)
        {
            if (canvas == null)
                canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            var hall = CartelHallOfFame.Instance;
            if (hall == null)
                hall = FindFirstObjectByType<CartelHallOfFame>();
            if (hall != null)
            {
                hall.Init();
                hall.OnLegacyChanged -= Refresh;
                hall.OnLegacyChanged += Refresh;
            }
            if (_initialized) { Refresh(); return; }
            _initialized = true;
            _inMainMenu =
                FindFirstObjectByType<MainMenuUI>() != null;
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            PanelRoot.SetActive(false);
            Refresh();
        }

        void OnDestroy()
        {
            var hall = CartelHallOfFame.Instance;
            if (hall != null) hall.OnLegacyChanged -= Refresh;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Segarkan isi panel (perekam memanggil manual).</summary>
        public void Tick(float deltaTime)
        {
            if (IsPanelOpen) Refresh();
        }

        public void PressToggle()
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

        /// <summary>Tulis ulang isi Legacy Ledger dari data nyata.</summary>
        public void Refresh()
        {
            if (_body == null) return;
            var hall = CartelHallOfFame.Instance;
            if (hall == null)
                hall = FindFirstObjectByType<CartelHallOfFame>();

            // Di Main Menu instance mungkin belum ada: baca file
            // legacy permanen langsung.
            var entries = hall != null
                ? new System.Collections.Generic.List<
                      CartelHallOfFame.LegacyEntry>(hall.Entries)
                : (CartelHallOfFame.PeekLegacy()?.entries ??
                   new System.Collections.Generic.List<
                       CartelHallOfFame.LegacyEntry>());

            if (_toggleLabel != null)
                _toggleLabel.text = entries.Count > 0
                    ? "LEGACY (" + entries.Count + ")" : "LEGACY";
            if (_title != null)
                _title.text = "HALL OF FAME — BUKU SEJARAH DINASTI";

            var sb = new System.Text.StringBuilder();
            if (hall != null && !_inMainMenu)
            {
                sb.AppendLine("CAPO BERKUASA: " +
                              hall.ReignCapoName);
                sb.AppendLine("  Hari ke-" + hall.CurrentReignDays +
                              " pemerintahannya  •  dicuci $" +
                              hall.CurrentReignLaundered
                                  .ToString("N0") +
                              "  •  " +
                              hall.CurrentRegionsConquered +
                              " wilayah dikuasai");
                sb.AppendLine();
            }
            if (entries.Count == 0)
            {
                sb.AppendLine("Belum ada Capo yang jatuh.");
                sb.AppendLine("Sejarah dinasti dimulai dari " +
                              "pemerintahanmu, Capo.");
            }
            else
            {
                int totalDays = 0, totalLaundered = 0;
                foreach (var e in entries)
                {
                    totalDays += e.daysSurvived;
                    totalLaundered += e.cleanLaundered;
                }
                sb.AppendLine(entries.Count +
                              " Capo telah jatuh  •  total " +
                              totalDays + " hari berkuasa  •  $" +
                              totalLaundered.ToString("N0") +
                              " CleanCash dicuci sepanjang sejarah");
                sb.AppendLine();
                int shown = 0;
                for (int i = entries.Count - 1;
                     i >= 0 && shown < 6; i--, shown++)
                {
                    var e = entries[i];
                    sb.AppendLine((i + 1) + ". " + e.capoName +
                                  "  (" + e.mode + ")");
                    sb.AppendLine("   " + e.daysSurvived +
                                  " hari  •  dicuci $" +
                                  e.cleanLaundered.ToString("N0") +
                                  "  •  " + e.regionsConquered +
                                  " wilayah");
                    sb.AppendLine("   Jatuh: " +
                                  e.causeOfDownfall);
                }
                if (entries.Count > 6)
                    sb.AppendLine("... dan " +
                                  (entries.Count - 6) +
                                  " Capo terdahulu lainnya.");
            }
            _body.text = sb.ToString();
        }

        // ------------------------------------------------------ UI
        void BuildToggle(Transform canvas)
        {
            var old = canvas.Find("TombolLegacy");
            if (old != null) DestroyImmediate(old.gameObject);
            ToggleRoot = new GameObject("TombolLegacy",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            if (_inMainMenu)
                // Kanan atas menu utama, di luar panel mode.
                Place(ToggleRoot.GetComponent<RectTransform>(),
                      new Vector2(1f, 1f), new Vector2(1f, 1f),
                      new Vector2(-24f, -24f),
                      new Vector2(240f, 60f));
            else
                // Kolom kedua kiri, di atas tombol TUTORIAL.
                Place(ToggleRoot.GetComponent<RectTransform>(),
                      new Vector2(0f, 0f), new Vector2(0f, 0f),
                      new Vector2(166f, 484f),
                      new Vector2(150f, 52f));
            UiTheme.StyleButton(
                ToggleRoot.GetComponent<Button>(),
                UiTheme.Slate, UiTheme.GoldSoft, pill: true);
            UiTheme.AccentBar(ToggleRoot, UiTheme.Gold);
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(PressToggle);
            _toggleLabel = MakeText(ToggleRoot.transform,
                "LabelLegacy", "LEGACY", 16, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            var old = canvas.Find("PanelLegacyLedger");
            if (old != null) DestroyImmediate(old.gameObject);
            PanelRoot = new GameObject("PanelLegacyLedger",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                  new Vector2(90f, 10f), new Vector2(780f, 560f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.08f, 0.06f, 0.03f, 0.96f);
            var root = PanelRoot.transform;

            _title = MakeText(root, "JudulLegacy", "", 24,
                new Color(0.98f, 0.80f, 0.30f),
                TextAnchor.MiddleLeft);
            Place(_title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(24f, -16f),
                  new Vector2(640f, 36f));

            _body = MakeText(root, "IsiLegacy", "", 18,
                new Color(0.94f, 0.91f, 0.84f),
                TextAnchor.UpperLeft);
            _body.fontStyle = FontStyle.Normal;
            Place(_body.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(24f, -62f),
                  new Vector2(732f, 430f));

            var close = new GameObject("TombolTutupLegacy",
                typeof(RectTransform), typeof(Image), typeof(Button));
            close.transform.SetParent(root, false);
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-24f, 20f), new Vector2(180f, 52f));
            close.GetComponent<Image>().color =
                new Color(0.52f, 0.13f, 0.13f, 1f);
            close.GetComponent<Button>().onClick
                .AddListener(ClosePanel);
            var closeLabel = MakeText(close.transform,
                "LabelTutupLegacy", "TUTUP", 17, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(closeLabel.rectTransform);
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

        static Text MakeText(Transform parent, string name,
                             string content, int fontSize,
                             Color color, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>(
                "LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = anchor;
            text.text = content;
            text.raycastTarget = false;
            return text;
        }
    }
}
