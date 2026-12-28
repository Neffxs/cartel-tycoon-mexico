using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 11: tombol RISET di HUD atas + modal pohon riset
    /// scrollable (12 upgrade, 3 cabang). UI dibangun dari kode agar
    /// HUD/toolbar lama tidak diubah; modal sembunyi sampai dibuka.
    /// </summary>
    public class ResearchTreeUI : MonoBehaviour
    {
        public GameObject ModalRoot { get; private set; }
        public bool IsOpen => ModalRoot != null && ModalRoot.activeSelf;

        ResearchTreeManager _research;
        RectTransform _content;
        Text _title;
        readonly Button[] _rowButtons = new Button[ResearchTreeManager.Definitions.Length];
        readonly Text[] _rowTexts = new Text[ResearchTreeManager.Definitions.Length];
        bool _built;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _research = ResearchTreeManager.Instance;
            if (_research == null)
            {
                _research = FindFirstObjectByType<ResearchTreeManager>();
                if (_research != null) _research.Init();
            }
            if (_built) { Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            // UI hasil setup editor tidak menyimpan listener runtime:
            // bangun ulang agar tombol baris/modal selalu terhubung.
            DestroyOld(canvas.transform, "TombolRiset");
            DestroyOld(canvas.transform, "ModalRiset");
            BuildOpenButton(canvas.transform);
            BuildModal(canvas.transform);
            if (_research != null) _research.OnResearchChanged += Refresh;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null) eco.OnEconomyChanged += Refresh;
            ModalRoot.SetActive(false);
            Refresh();
        }

        void OnDestroy()
        {
            if (_research != null) _research.OnResearchChanged -= Refresh;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null) eco.OnEconomyChanged -= Refresh;
        }

        public void OpenModal()
        {
            if (ModalRoot != null) ModalRoot.SetActive(true);
            Refresh();
        }

        public void CloseModal()
        {
            if (ModalRoot != null) ModalRoot.SetActive(false);
        }

        /// <summary>Geser daftar riset (0 = atas, 1 = bawah).</summary>
        public void SetScroll(float normalized)
        {
            var scroll = ModalRoot != null
                ? ModalRoot.GetComponentInChildren<ScrollRect>() : null;
            if (scroll != null) scroll.verticalNormalizedPosition = 1f - normalized;
        }

        // ------------------------------------------------------------ bangun UI
        static void DestroyOld(Transform canvas, string name)
        {
            var old = canvas.Find(name);
            if (old == null) return;
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }

        void BuildOpenButton(Transform canvas)
        {
            var go = new GameObject("TombolRiset",
                typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(canvas, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-24f, -84f); // di bawah bar HUD atas
            rect.sizeDelta = new Vector2(210f, 58f);
            go.GetComponent<Image>().color = new Color(0.45f, 0.25f, 0.65f, 0.95f);
            MakeText(go.transform, "RISET", 30, Color.white, TextAnchor.MiddleCenter);
            go.GetComponent<Button>().onClick.AddListener(OpenModal);
        }

        void BuildModal(Transform canvas)
        {
            ModalRoot = new GameObject("ModalRiset",
                typeof(RectTransform), typeof(Image));
            ModalRoot.transform.SetParent(canvas, false);
            var rect = ModalRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 18f);
            rect.sizeDelta = new Vector2(1120f, 560f);
            ModalRoot.GetComponent<Image>().color =
                new Color(0.08f, 0.07f, 0.10f, 0.97f);

            _title = MakeText(ModalRoot.transform, "POHON RISET", 36,
                new Color(1f, 0.82f, 0.35f), TextAnchor.MiddleLeft);
            Place(_title.rectTransform, new Vector2(28f, -16f),
                  new Vector2(900f, 52f), new Vector2(0f, 1f));

            var close = MakeButton(ModalRoot.transform, "TombolTutupRiset",
                "TUTUP", new Color(0.65f, 0.16f, 0.16f));
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(-28f, -16f), new Vector2(170f, 52f),
                  new Vector2(1f, 1f));
            close.onClick.AddListener(CloseModal);

            // ScrollRect + viewport + content.
            var scrollGo = new GameObject("ScrollRiset",
                typeof(RectTransform), typeof(ScrollRect));
            scrollGo.transform.SetParent(ModalRoot.transform, false);
            var scrollRect = scrollGo.GetComponent<RectTransform>();
            scrollRect.anchorMin = new Vector2(0f, 0f);
            scrollRect.anchorMax = new Vector2(1f, 1f);
            scrollRect.offsetMin = new Vector2(24f, 24f);
            scrollRect.offsetMax = new Vector2(-24f, -84f);

            var viewport = new GameObject("Viewport",
                typeof(RectTransform), typeof(Image), typeof(Mask));
            viewport.transform.SetParent(scrollGo.transform, false);
            var vpRect = viewport.GetComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = vpRect.offsetMax = Vector2.zero;
            viewport.GetComponent<Image>().color = new Color(1f, 1f, 1f, 0.04f);
            viewport.GetComponent<Mask>().showMaskGraphic = false;

            var contentGo = new GameObject("Content", typeof(RectTransform));
            contentGo.transform.SetParent(viewport.transform, false);
            _content = contentGo.GetComponent<RectTransform>();
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.anchoredPosition = Vector2.zero;

            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.viewport = vpRect;
            scroll.content = _content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            BuildRows();
        }

        void BuildRows()
        {
            string[] branchNames =
            {
                "PRODUCTION & PURITY", "LOGISTICS & FLEET",
                "CORRUPTION & LAUNDERING",
            };
            float y = -8f;
            int lastBranch = -1;
            for (int i = 0; i < ResearchTreeManager.Definitions.Length; i++)
            {
                var def = ResearchTreeManager.Definitions[i];
                if ((int)def.branch != lastBranch)
                {
                    lastBranch = (int)def.branch;
                    var header = MakeText(_content, branchNames[lastBranch], 30,
                        new Color(0.55f, 0.85f, 1f), TextAnchor.MiddleLeft);
                    Place(header.rectTransform, new Vector2(12f, y),
                          new Vector2(1000f, 44f), new Vector2(0f, 1f));
                    y -= 50f;
                }
                int index = i;
                var btn = MakeButton(_content, "Riset_" + def.id, "",
                    new Color(0.16f, 0.15f, 0.20f));
                Place(btn.GetComponent<RectTransform>(),
                      new Vector2(12f, y), new Vector2(1032f, 74f),
                      new Vector2(0f, 1f));
                var label = btn.GetComponentInChildren<Text>();
                label.alignment = TextAnchor.MiddleLeft;
                label.fontSize = 23;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                var labelRect = label.rectTransform;
                labelRect.offsetMin = new Vector2(18f, 4f);
                labelRect.offsetMax = new Vector2(-18f, -4f);
                btn.onClick.AddListener(() =>
                {
                    if (_research != null) _research.TryBuy(index);
                    Refresh();
                });
                _rowButtons[i] = btn;
                _rowTexts[i] = label;
                y -= 84f;
            }
            _content.sizeDelta = new Vector2(0f, -y + 16f);
        }

        /// <summary>Perbarui status tiap baris (dimiliki/bisa beli/terkunci).</summary>
        public void Refresh()
        {
            if (!_built || _research == null) return;
            var eco = EconomyAndHeatManager.Instance;
            if (_title != null)
                _title.text = "POHON RISET  " + _research.UnlockedCount + "/" +
                    ResearchTreeManager.Definitions.Length +
                    "   Clean: $" + (eco != null ? eco.CleanCash.ToString("N0") : "0");
            for (int i = 0; i < ResearchTreeManager.Definitions.Length; i++)
            {
                if (_rowTexts[i] == null) continue;
                var def = ResearchTreeManager.Definitions[i];
                bool owned = _research.IsUnlocked(i);
                bool canBuy = _research.CanBuy(i, out string reason);
                string status = owned ? "DIMILIKI" :
                    canBuy ? "BELI $" + def.cost.ToString("N0") :
                    "$" + def.cost.ToString("N0") + " (" + reason + ")";
                _rowTexts[i].text =
                    "T" + def.tier + "  " + def.name + " — " + def.description +
                    "    [" + status + "]";
                _rowButtons[i].interactable = canBuy;
                _rowButtons[i].GetComponent<Image>().color = owned
                    ? new Color(0.14f, 0.42f, 0.20f)
                    : canBuy ? new Color(0.30f, 0.22f, 0.48f)
                             : new Color(0.16f, 0.15f, 0.20f);
            }
        }

        // ------------------------------------------------------------ util
        static void Place(RectTransform rect, Vector2 pos, Vector2 size,
                          Vector2 anchor)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }

        static Text MakeText(Transform parent, string text, int fontSize,
                             Color color, TextAnchor align)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = text;
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.alignment = align;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            return t;
        }

        static Button MakeButton(Transform parent, string name, string label,
                                 Color color)
        {
            var go = new GameObject(name,
                typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            var text = MakeText(go.transform, label, 28, Color.white,
                TextAnchor.MiddleCenter);
            var tr = text.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            return go.GetComponent<Button>();
        }
    }
}
