using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 30: tombol BANK di kiri (di atas KOTA) + panel
    /// Pinjaman Bank Darurat &amp; Aset Mewah. Pemain meminjam
    /// CleanCash ($5.000/$15.000/$40.000, cicilan otomatis harian
    /// bunga 3% + pokok 10%), melunasi lebih awal, dan membeli
    /// Private Hacienda / Exclusive Nightclub / Cartel Monument
    /// yang menaikkan reputasi + slot letnan aktif. HUD lama tidak
    /// diubah; UI dibangun dari kode seperti tahap lain.
    /// </summary>
    public class BankLuxuryUI : MonoBehaviour
    {
        public GameObject ToggleRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;

        BankLoanLuxurySystem _bank;
        Text _body;
        readonly Text[] _loanLabels = new Text[3];
        readonly Text[] _luxuryLabels = new Text[3];
        bool _built;
        bool _subscribed;
        float _refreshTimer;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _bank = BankLoanLuxurySystem.Instance;
            if (_bank == null)
            {
                _bank = FindFirstObjectByType<BankLoanLuxurySystem>();
                if (_bank != null) _bank.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "TombolBank");
            DestroyOld(canvas.transform, "PanelBank");
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            Subscribe();
            PanelRoot.SetActive(false);
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            if (_bank == null)
                _bank = BankLoanLuxurySystem.Instance;
            if (_bank != null)
                _bank.OnBankChanged += Refresh;
            _subscribed = _bank != null;
        }

        void OnDestroy()
        {
            if (_bank != null)
                _bank.OnBankChanged -= Refresh;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Segarkan label berkala (perekam manual).</summary>
        public void Tick(float deltaTime)
        {
            _refreshTimer += deltaTime;
            if (_refreshTimer >= 0.5f)
            {
                _refreshTimer = 0f;
                Refresh();
            }
        }

        // ------------------------------------------------------ interaksi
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
            }
            Refresh();
        }

        public void ClosePanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(false);
            Refresh();
        }

        public bool PressBorrow(int tierIndex) =>
            _bank != null && tierIndex >= 0 &&
            tierIndex < BankLoanLuxurySystem.LoanTiers.Length &&
            _bank.TryBorrow(BankLoanLuxurySystem.LoanTiers[tierIndex]);

        public bool PressRepayEarly() =>
            _bank != null && _bank.TryRepayEarly();

        public bool PressBuyLuxury(LuxuryKind kind) =>
            _bank != null && _bank.TryBuyLuxury(kind);

        // --------------------------------------------------------- isi
        public void Refresh()
        {
            if (!_built || _bank == null) return;
            for (int i = 0; i < 3; i++)
            {
                if (_loanLabels[i] != null)
                    _loanLabels[i].text = "PINJAM $" +
                        BankLoanLuxurySystem.LoanTiers[i]
                            .ToString("N0");
                if (_luxuryLabels[i] != null)
                {
                    var def = BankLoanLuxurySystem.Definitions[i];
                    _luxuryLabels[i].text = _bank.IsOwned(def.kind)
                        ? def.name.ToUpperInvariant() + " ✓"
                        : "BELI " + def.name.ToUpperInvariant() +
                          " $" + def.price.ToString("N0");
                }
            }
            if (_body == null) return;

            var eco = EconomyAndHeatManager.Instance;
            var lieutenants = LieutenantSystem.Instance;
            var sb = new System.Text.StringBuilder();
            if (_bank.HasActiveLoan)
                sb.Append("Pinjaman aktif: sisa pokok $")
                  .Append(_bank.LoanOutstanding.ToString("N0"))
                  .Append(" dari $")
                  .Append(_bank.LoanOriginal.ToString("N0"))
                  .Append(" — cicilan besok $")
                  .Append(_bank.NextPaymentDue.ToString("N0"))
                  .Append(" (bunga $")
                  .Append(_bank.NextInterest.ToString("N0"))
                  .Append(" + pokok $")
                  .Append(_bank.NextPrincipal.ToString("N0"))
                  .Append("), ").Append(_bank.SecondsToNextPayment
                      .ToString("F0")).Append(" dtk lagi.\n");
            else
                sb.Append("Tidak ada pinjaman aktif. Bunga 3%/hari + " +
                          "cicilan pokok 10%/hari, dipotong " +
                          "otomatis tiap hari game (60 dtk).\n");
            sb.Append("Total dipinjam $")
              .Append(_bank.TotalBorrowed.ToString("N0"))
              .Append(", terbayar $")
              .Append(_bank.TotalRepaid.ToString("N0"))
              .Append(" (bunga $")
              .Append(_bank.TotalInterestPaid.ToString("N0"))
              .Append("), cicilan gagal ")
              .Append(_bank.MissedPayments).Append("x.\n");
            foreach (var def in BankLoanLuxurySystem.Definitions)
                sb.Append(_bank.IsOwned(def.kind) ? "✓ " : "  ")
                  .Append(def.name).Append(" $")
                  .Append(def.price.ToString("N0"))
                  .Append(" — reputasi +").Append(def.reputationBonus)
                  .Append(", slot letnan +")
                  .Append(def.lieutenantSlots)
                  .Append(_bank.IsOwned(def.kind)
                      ? " [DIMILIKI]" : " [DIJUAL di Valle]")
                  .Append('\n');
            sb.Append("Reputasi kartel ")
              .Append(eco != null ? eco.Reputation : 0)
              .Append(" — letnan aktif ")
              .Append(lieutenants != null
                  ? lieutenants.HiredCount : 0)
              .Append("/").Append(_bank.MaxLieutenants)
              .Append(" (dasar ")
              .Append(BankLoanLuxurySystem.BaseMaxLieutenants)
              .Append(" + aset mewah ")
              .Append(_bank.LuxuryLieutenantSlots)
              .Append("). CleanCash $")
              .Append(eco != null
                  ? eco.CleanCash.ToString("N0") : "-")
              .Append(".\n");
            sb.Append(_bank.LastMessage);
            _body.text = sb.ToString();
        }

        // ------------------------------------------------------ bangun UI
        void BuildToggle(Transform canvas)
        {
            ToggleRoot = new GameObject("TombolBank",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            Place(ToggleRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(8f, 544f), new Vector2(150f, 52f));
            ToggleRoot.GetComponent<Image>().color =
                new Color(0.55f, 0.42f, 0.10f, 0.95f);
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(TogglePanel);
            var label = MakeText(ToggleRoot.transform,
                "LabelBank", "BANK", 17, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelBank",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(60f, 120f), new Vector2(700f, 560f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.13f, 0.10f, 0.03f, 0.97f);
            var root = PanelRoot.transform;

            var title = MakeText(root, "JudulBank",
                "PINJAMAN BANK DARURAT & ASET MEWAH", 22,
                new Color(1f, 0.85f, 0.40f));
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -12f),
                  new Vector2(656f, 40f));

            _body = MakeText(root, "IsiBank", "", 15, Color.white);
            Place(_body.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -56f),
                  new Vector2(656f, 250f));

            var loanColors = new[]
            {
                new Color(0.35f, 0.45f, 0.20f),
                new Color(0.45f, 0.50f, 0.15f),
                new Color(0.60f, 0.45f, 0.10f),
            };
            for (int i = 0; i < 3; i++)
            {
                int tier = i;
                var btn = MakeButton(root, "TombolPinjam" + i,
                    "PINJAM", loanColors[i], 15);
                Place(btn.GetComponent<RectTransform>(),
                      new Vector2(0f, 0f), new Vector2(0f, 0f),
                      new Vector2(22f + i * 224f, 196f),
                      new Vector2(208f, 50f));
                _loanLabels[i] = btn.GetComponentInChildren<Text>();
                btn.onClick.AddListener(() => PressBorrow(tier));
            }

            var repay = MakeButton(root, "TombolLunasi",
                "LUNASI PINJAMAN SEKARANG",
                new Color(0.20f, 0.40f, 0.55f), 16);
            Place(repay.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 138f), new Vector2(656f, 50f));
            repay.onClick.AddListener(() => PressRepayEarly());

            var luxuryColors = new[]
            {
                new Color(0.65f, 0.38f, 0.16f),
                new Color(0.55f, 0.16f, 0.50f),
                new Color(0.55f, 0.48f, 0.14f),
            };
            for (int i = 0; i < 3; i++)
            {
                var kind = BankLoanLuxurySystem.Definitions[i].kind;
                var btn = MakeButton(root, "TombolBeli" + kind,
                    "BELI", luxuryColors[i], 13);
                Place(btn.GetComponent<RectTransform>(),
                      new Vector2(0f, 0f), new Vector2(0f, 0f),
                      new Vector2(22f + i * 224f, 76f),
                      new Vector2(208f, 50f));
                _luxuryLabels[i] = btn.GetComponentInChildren<Text>();
                btn.onClick.AddListener(() => PressBuyLuxury(kind));
            }

            var close = MakeButton(root, "TombolTutupBank",
                "TUTUP", new Color(0.35f, 0.35f, 0.38f), 17);
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(0f, 14f), new Vector2(320f, 50f));
            close.onClick.AddListener(ClosePanel);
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
