using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// TAHAP 13 UI: tombol SUAP PEJABAT di HUD kanan (di bawah RISET &
    /// LETNAN, menampilkan biaya skala kerajaan, Heat -35, dan cooldown),
    /// banner merah SERANGAN GENG RIVAL di atas-tengah dengan integritas
    /// bangunan target + tombol TEBUSAN, dan toast pesan kejadian.
    /// Dibangun dari kode seperti UI tahap sebelumnya.
    /// </summary>
    public class RivalThreatUI : MonoBehaviour
    {
        public GameObject BribeButtonRoot { get; private set; }
        public GameObject BannerRoot { get; private set; }
        public bool BannerVisible => BannerRoot != null && BannerRoot.activeSelf;

        Button _bribeButton;
        Text _bribeLabel;
        Image _bribeImage;
        Text _bannerText;
        Button _ransomButton;
        Text _ransomLabel;
        Text _toast;
        bool _built;
        // Optimasi: Refresh teks status cukup 4x/detik
        // (sebelumnya tiap frame); mulai penuh agar Tick
        // pertama perekam langsung menyegarkan.
        float _refreshAccum = 1f;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            if (_built) { Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;
            DestroyOld(canvas.transform, "TombolSuap");
            DestroyOld(canvas.transform, "BannerRival");
            DestroyOld(canvas.transform, "ToastAncaman");
            BuildBribeButton(canvas.transform);
            BuildBanner(canvas.transform);
            BuildToast(canvas.transform);
            Refresh();
        }

        void Update()
        {
            if (!Application.isPlaying || !_built) return;
            _refreshAccum += Time.deltaTime;
            if (_refreshAccum < 0.25f) return;
            _refreshAccum = 0f;
            Refresh();
        }

        void BuildBribeButton(Transform canvas)
        {
            var go = new GameObject("TombolSuap",
                typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(canvas, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-24f, -220f); // di bawah LETNAN
            rect.sizeDelta = new Vector2(210f, 64f);
            _bribeImage = go.GetComponent<Image>();
            _bribeImage.color = UiTheme.Slate;
            _bribeButton = go.GetComponent<Button>();
            _bribeButton.onClick.AddListener(() =>
            {
                if (RivalCartelManager.Instance != null)
                    RivalCartelManager.Instance.TryBribe();
                Refresh();
            });
            _bribeLabel = MakeText(go.transform, "SUAP", 23, Color.white,
                                   TextAnchor.MiddleCenter);
            Stretch(_bribeLabel.rectTransform);
            BribeButtonRoot = go;
        }

        void BuildBanner(Transform canvas)
        {
            BannerRoot = new GameObject("BannerRival",
                typeof(RectTransform), typeof(Image));
            BannerRoot.transform.SetParent(canvas, false);
            var rect = BannerRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -84f); // di bawah bar HUD
            rect.sizeDelta = new Vector2(760f, 64f);
            BannerRoot.GetComponent<Image>().color =
                new Color(0.45f, 0.07f, 0.07f, 0.96f);

            _bannerText = MakeText(BannerRoot.transform, "", 24, Color.white,
                                   TextAnchor.MiddleLeft);
            Place(_bannerText.rectTransform, new Vector2(18f, 0f),
                  new Vector2(500f, 64f), new Vector2(0f, 0.5f));

            var go = new GameObject("TombolTebusan",
                typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(BannerRoot.transform, false);
            var brect = go.GetComponent<RectTransform>();
            brect.anchorMin = brect.anchorMax = new Vector2(1f, 0.5f);
            brect.pivot = new Vector2(1f, 0.5f);
            brect.anchoredPosition = new Vector2(-12f, 0f);
            brect.sizeDelta = new Vector2(222f, 48f);
            go.GetComponent<Image>().color = new Color(0.85f, 0.55f, 0.10f);
            _ransomButton = go.GetComponent<Button>();
            _ransomButton.onClick.AddListener(() =>
            {
                if (RivalCartelManager.Instance != null)
                    RivalCartelManager.Instance.PayRansom();
                Refresh();
            });
            _ransomLabel = MakeText(go.transform, "TEBUSAN", 23, Color.white,
                                    TextAnchor.MiddleCenter);
            Stretch(_ransomLabel.rectTransform);
            BannerRoot.SetActive(false);
        }

        void BuildToast(Transform canvas)
        {
            _toast = MakeText(canvas, "", 24, new Color(1f, 0.88f, 0.45f),
                              TextAnchor.MiddleCenter);
            _toast.gameObject.name = "ToastAncaman";
            var rect = _toast.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -156f);
            rect.sizeDelta = new Vector2(720f, 40f);
            var shadow = _toast.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }

        public void Refresh()
        {
            if (!_built) return;
            var mgr = RivalCartelManager.Instance;
            var eco = EconomyAndHeatManager.Instance;
            if (mgr == null) return;

            // Tombol suap: biaya / cooldown / alasan nonaktif.
            if (_bribeLabel != null)
            {
                if (mgr.BribeCooldownRemaining > 0f)
                    _bribeLabel.text = "SUAP PEJABAT\ncd " +
                        Mathf.CeilToInt(mgr.BribeCooldownRemaining) + " dtk";
                else
                    _bribeLabel.text = "SUAP $" + mgr.BribeCost.ToString("N0") +
                        "\nHeat -" + (int)RivalCartelManager.BribeHeatReduction;
                bool can = mgr.CanBribe(out _);
                _bribeButton.interactable = can;
                _bribeImage.color = can
                    ? UiTheme.SlateLight : UiTheme.Slate;
                if (BribeButtonRoot != null)
                    UiTheme.AccentBar(BribeButtonRoot,
                        can ? UiTheme.Emerald
                            : new Color(0.4f, 0.4f, 0.4f));
            }

            // Banner serangan + tebusan.
            bool attack = mgr.AttackActive && mgr.AttackTarget != null;
            if (BannerRoot != null && BannerRoot.activeSelf != attack)
                BannerRoot.SetActive(attack);
            if (attack)
            {
                var target = mgr.AttackTarget;
                _bannerText.text = "SERANGAN RIVAL! " + target.buildingName +
                    "\nIntegritas " +
                    Mathf.CeilToInt(mgr.IntegrityOf(target)) + "%  Penjaga " +
                    mgr.GuardsAt(target) + "  SUV HP " +
                    Mathf.CeilToInt(mgr.ActiveSuvHp);
                _bannerText.fontSize = 22;
                _ransomLabel.text = "TEBUSAN $" + mgr.RansomCost.ToString("N0");
                _ransomButton.interactable =
                    eco != null && eco.CleanCash >= mgr.RansomCost;
            }

            // Toast pesan kejadian terakhir.
            if (_toast != null)
            {
                bool show = mgr.MessageSecondsLeft > 0f &&
                            mgr.LastMessage.Length > 0;
                if (_toast.gameObject.activeSelf != show)
                    _toast.gameObject.SetActive(show);
                if (show) _toast.text = mgr.LastMessage;
            }
        }

        static void DestroyOld(Transform canvas, string name)
        {
            var old = canvas.Find(name);
            if (old == null) return;
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }

        static void Place(RectTransform rect, Vector2 pos, Vector2 size,
                          Vector2 anchor)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static Text MakeText(Transform parent, string text, int fontSize,
                             Color color, TextAnchor alignment)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = text;
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.alignment = alignment;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }
    }
}
