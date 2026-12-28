using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// Tahap 43: laporan Welcome Back pendapatan offline.
    /// Muncul otomatis saat game dibuka lagi dan ada laporan
    /// tertunda dari OfflineEarningsManager (pergi >= 60 detik,
    /// dihitung maks 8 jam pada efisiensi 20%): rincian bisnis
    /// legal + laundering otomatis, total CleanCash, tombol
    /// KLAIM untuk benar-benar menerima uangnya, atau NANTI
    /// untuk menutup (laporan tetap tersimpan dan bisa dibuka
    /// lagi lewat tombol OFFLINE di atas tombol BRAND; label
    /// tombol menunjukkan jumlah yang menunggu).
    /// </summary>
    public class OfflineEarningsUI : MonoBehaviour
    {
        public GameObject PanelRoot { get; private set; }
        public GameObject ToggleRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public string TitleText => _title != null ? _title.text : "";
        public string BodyText => _body != null ? _body.text : "";
        public string ClaimLabel =>
            _claimLabel != null ? _claimLabel.text : "";

        Text _title;
        Text _body;
        Text _toggleLabel;
        Text _claimLabel;
        Image _claimImage;
        bool _initialized;

        void Awake() => Init(null);

        void Start() => Init(null);

        /// <summary>Bangun UI (idempoten; perekam memanggil manual).</summary>
        public void Init(Canvas canvas)
        {
            if (canvas == null)
                canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            var manager = OfflineEarningsManager.Instance;
            if (manager == null)
                manager =
                    FindFirstObjectByType<OfflineEarningsManager>();
            if (manager != null)
            {
                manager.Init();
                manager.OnReportReady -= OpenPanel;
                manager.OnReportReady += OpenPanel;
                manager.OnOfflineChanged -= Refresh;
                manager.OnOfflineChanged += Refresh;
            }
            if (_initialized) { Refresh(); return; }
            _initialized = true;
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            PanelRoot.SetActive(false);
            Refresh();
        }

        void OnDestroy()
        {
            var manager = OfflineEarningsManager.Instance;
            if (manager != null)
            {
                manager.OnReportReady -= OpenPanel;
                manager.OnOfflineChanged -= Refresh;
            }
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Segarkan panel (perekam memanggil manual).</summary>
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

        /// <summary>Tombol KLAIM: terima CleanCash tertunda.</summary>
        public int PressClaim()
        {
            var manager = OfflineEarningsManager.Instance;
            if (manager == null) return 0;
            int claimed = manager.ClaimPending();
            Refresh();
            return claimed;
        }

        public void Refresh()
        {
            var manager = OfflineEarningsManager.Instance;
            if (_toggleLabel != null)
                _toggleLabel.text = manager != null &&
                                    manager.HasPending
                    ? "OFFLINE $" +
                      manager.PendingTotal.ToString("N0")
                    : "OFFLINE";
            if (_title == null || _body == null) return;
            if (manager == null)
            {
                _title.text = "PENDAPATAN OFFLINE";
                _body.text = "Sistem offline belum siap.";
                return;
            }
            if (manager.HasPending)
            {
                _title.text = "SELAMAT DATANG KEMBALI, CAPO!";
                string capNote = manager.PendingWasCapped
                    ? " (dibatasi maks 8 jam)"
                    : "";
                _body.text =
                    "Kartelmu tetap bekerja selama kamu pergi " +
                    OfflineEarningsManager.FormatDuration(
                        manager.PendingRawSeconds) + capNote + ".\n" +
                    "Dihitung " +
                    OfflineEarningsManager.FormatDuration(
                        manager.PendingSeconds) +
                    " pada efisiensi offline 20%, tanpa Heat.\n\n" +
                    "Bisnis legal (" + manager.PendingFrontCount +
                    " beroperasi):  +$" +
                    manager.PendingFrontCash.ToString("N0") + "\n" +
                    "Laundering otomatis (" +
                    manager.PendingLaunderCount +
                    " beroperasi, DirtyCash dicuci $" +
                    manager.PendingDirtyConsumed.ToString("N0") +
                    "):  +$" +
                    manager.PendingLaunderCash.ToString("N0") +
                    "\n\nTOTAL MENUNGGU KLAIM:  $" +
                    manager.PendingTotal.ToString("N0") +
                    " CleanCash";
            }
            else
            {
                _title.text = "PENDAPATAN OFFLINE (IDLE RETURN)";
                _body.text =
                    "Tidak ada laporan menunggu.\n\n" +
                    "Saat game ditutup, bisnis legal yang " +
                    "beroperasi dan laundering otomatis tetap " +
                    "bekerja: pendapatan dihitung dari timestamp " +
                    "UTC save saat kamu kembali, dibatasi maks " +
                    "8 jam pada efisiensi 20%, tanpa Heat. " +
                    "Laundering hanya mencuci DirtyCash yang " +
                    "sudah ada di brankas/saldo.\n\n" +
                    "Total offline pernah diklaim: $" +
                    manager.TotalOfflineEarned.ToString("N0") +
                    " (" + manager.TotalOfflineClaims + " klaim)" +
                    (manager.TotalOfflineClaims > 0
                        ? "\nKlaim terakhir: $" +
                          manager.LastClaimEarned.ToString("N0") +
                          " untuk " +
                          OfflineEarningsManager.FormatDuration(
                              manager.LastClaimSeconds) +
                          " offline (" + manager.LastClaimUtc +
                          " UTC)"
                        : "");
            }
            if (_claimLabel != null)
                _claimLabel.text = manager.HasPending
                    ? "KLAIM $" + manager.PendingTotal.ToString("N0")
                    : "BELUM ADA KLAIM";
            if (_claimImage != null)
                _claimImage.color = manager.HasPending
                    ? new Color(0.10f, 0.48f, 0.22f, 1f)
                    : new Color(0.30f, 0.30f, 0.32f, 1f);
        }

        // ------------------------------------------------------ UI
        void BuildToggle(Transform canvas)
        {
            var old = canvas.Find("TombolOffline");
            if (old != null) DestroyImmediate(old.gameObject);
            ToggleRoot = new GameObject("TombolOffline",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            // Kolom kedua kiri, di atas tombol BRAND.
            Place(ToggleRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(166f, 604f),
                  new Vector2(150f, 52f));
            ToggleRoot.GetComponent<Image>().color =
                new Color(0.08f, 0.38f, 0.30f, 0.95f); // teal uang
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(PressToggle);
            _toggleLabel = MakeText(ToggleRoot.transform,
                "LabelOffline", "OFFLINE", 13, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            var old = canvas.Find("PanelWelcomeBackOffline");
            if (old != null) DestroyImmediate(old.gameObject);
            PanelRoot = new GameObject("PanelWelcomeBackOffline",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                  new Vector2(90f, 10f), new Vector2(780f, 560f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.04f, 0.09f, 0.07f, 0.97f);
            var root = PanelRoot.transform;

            _title = MakeText(root, "JudulWelcomeBack",
                "SELAMAT DATANG KEMBALI, CAPO!", 26,
                new Color(0.45f, 0.95f, 0.60f),
                TextAnchor.MiddleLeft);
            Place(_title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(28f, -22f),
                  new Vector2(724f, 40f));

            _body = MakeText(root, "IsiWelcomeBack", "", 19,
                new Color(0.94f, 0.96f, 0.92f),
                TextAnchor.UpperLeft);
            _body.fontStyle = FontStyle.Normal;
            Place(_body.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(28f, -84f),
                  new Vector2(724f, 340f));

            // Tombol KLAIM besar + NANTI.
            var claim = new GameObject("TombolKlaimOffline",
                typeof(RectTransform), typeof(Image),
                typeof(Button));
            claim.transform.SetParent(root, false);
            Place(claim.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(-110f, 28f), new Vector2(380f, 68f));
            _claimImage = claim.GetComponent<Image>();
            claim.GetComponent<Button>().onClick
                .AddListener(() => PressClaim());
            _claimLabel = MakeText(claim.transform,
                "LabelKlaimOffline", "KLAIM", 22, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_claimLabel.rectTransform);

            var later = new GameObject("TombolNantiOffline",
                typeof(RectTransform), typeof(Image),
                typeof(Button));
            later.transform.SetParent(root, false);
            Place(later.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(200f, 28f), new Vector2(200f, 68f));
            later.GetComponent<Image>().color =
                new Color(0.42f, 0.16f, 0.13f, 1f);
            later.GetComponent<Button>().onClick
                .AddListener(ClosePanel);
            var laterLabel = MakeText(later.transform,
                "LabelNantiOffline", "NANTI", 20, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(laterLabel.rectTransform);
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
