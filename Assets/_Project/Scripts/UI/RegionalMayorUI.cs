using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 28: tombol WALI KOTA di kiri (di atas DIPLOMASI,
    /// berubah "PEMILU !" saat ada pemilu di wilayah terbuka) +
    /// panel Wali Kota Wilayah &amp; Pemilu. Pemain memilih wilayah,
    /// melihat wali kota + sifatnya (Korup/Pragmatis/Reformis),
    /// status sekutu, jadwal pemilu, dan mendanai kandidat boneka
    /// dengan CleanCash selama jendela pemilu. HUD lama tidak
    /// diubah; UI dibangun dari kode seperti tahap lain.
    /// </summary>
    public class RegionalMayorUI : MonoBehaviour
    {
        public GameObject ToggleRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;

        RegionalMayorSystem _mayors;
        Text _toggleLabel;
        Text _body;
        Text _regionLabel;
        Text _fundLabel;
        Text _megaLabel;
        bool _built;
        bool _subscribed;
        float _refreshTimer;
        int _regionIndex = -1;

        public int SelectedRegionIndex => _regionIndex;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _mayors = RegionalMayorSystem.Instance;
            if (_mayors == null)
            {
                _mayors = FindFirstObjectByType<RegionalMayorSystem>();
                if (_mayors != null) _mayors.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "TombolWaliKota");
            DestroyOld(canvas.transform, "PanelWaliKota");
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            Subscribe();
            PanelRoot.SetActive(false);
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            if (_mayors == null)
                _mayors = RegionalMayorSystem.Instance;
            if (_mayors != null)
                _mayors.OnMayorChanged += Refresh;
            _subscribed = _mayors != null;
        }

        void OnDestroy()
        {
            if (_mayors != null)
                _mayors.OnMayorChanged -= Refresh;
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

        RegionalMayorSystem.Mayor Selected()
        {
            if (_mayors == null || _mayors.Mayors.Count == 0)
                return null;
            if (_regionIndex < 0)
            {
                _regionIndex = 0;
                foreach (var m in _mayors.Mayors)
                    if (m.RegionUnlocked)
                    {
                        _regionIndex = m.regionIndex;
                        break;
                    }
            }
            _regionIndex = ((_regionIndex % _mayors.Mayors.Count) +
                            _mayors.Mayors.Count) % _mayors.Mayors.Count;
            return _mayors.Mayors[_regionIndex];
        }

        public void CycleRegion()
        {
            _regionIndex++;
            Refresh();
        }

        /// <summary>Pilih wilayah tertentu (dipakai perekam preview).</summary>
        public void SelectRegion(int index)
        {
            _regionIndex = index;
            Refresh();
        }

        public bool PressFund() =>
            _mayors != null && _mayors.TryFundCandidate(
                Selected(), RegionalMayorSystem.FundPackageCost);

        public bool PressFundMega() =>
            _mayors != null && _mayors.TryFundCandidate(
                Selected(), RegionalMayorSystem.FundMegaCost);

        // --------------------------------------------------------- isi
        public void Refresh()
        {
            if (!_built || _mayors == null) return;
            var selected = Selected();
            if (_toggleLabel != null)
                _toggleLabel.text = _mayors.AnyElectionActive
                    ? "PEMILU !" : "WALI KOTA";
            if (_regionLabel != null && selected != null)
                _regionLabel.text = "WILAYAH: " + selected.regionName;
            if (_fundLabel != null)
                _fundLabel.text = "DANAI KAMPANYE $" +
                    RegionalMayorSystem.FundPackageCost.ToString("N0");
            if (_megaLabel != null)
                _megaLabel.text = "DANA MEGA $" +
                    RegionalMayorSystem.FundMegaCost.ToString("N0");
            if (_body == null) return;

            var sb = new System.Text.StringBuilder();
            foreach (var m in _mayors.Mayors)
            {
                sb.Append(m.regionIndex == _regionIndex ? "> " : "  ")
                  .Append(m.regionName).Append(" — ")
                  .Append(m.mayorName).Append(" (").Append(m.TraitText)
                  .Append(')');
                if (m.allied) sb.Append(" ★SEKUTU");
                if (!m.RegionUnlocked) sb.Append(" [TERKUNCI]");
                sb.Append(" | ").Append(m.StatusText).Append('\n');
            }
            if (selected != null && selected.electionActive)
                sb.Append("Kandidat boneka: ").Append(selected.candidateName)
                  .Append(" (").Append(
                      RegionalMayorSystem.TraitName(selected.candidateTrait))
                  .Append("), dana masuk $")
                  .Append(selected.fundedThisElection.ToString("N0"))
                  .Append(" — menang bila dukungan >= ")
                  .Append(RegionalMayorSystem.WinSupport.ToString("F0"))
                  .Append("%.\n");
            sb.Append("Sekutu ").Append(_mayors.AlliedCount).Append('/')
              .Append(_mayors.Mayors.Count)
              .Append(" — pos pemeriksaan -")
              .Append(_mayors.CheckpointReduction)
              .Append(", raid menghindari wilayah sekutu. Pemilu ")
              .Append(_mayors.ElectionsWon).Append('/')
              .Append(_mayors.ElectionsHeld).Append(" dimenangkan, dana $")
              .Append(_mayors.TotalCampaignSpent.ToString("N0"))
              .Append(".\n");
            sb.Append(_mayors.LastMessage);
            _body.text = sb.ToString();
        }

        // ------------------------------------------------------ bangun UI
        void BuildToggle(Transform canvas)
        {
            ToggleRoot = new GameObject("TombolWaliKota",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            Place(ToggleRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(8f, 424f), new Vector2(150f, 52f));
            ToggleRoot.GetComponent<Image>().color =
                new Color(0.16f, 0.34f, 0.52f, 0.95f);
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(TogglePanel);
            _toggleLabel = MakeText(ToggleRoot.transform,
                "LabelWaliKota", "WALI KOTA", 17, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelWaliKota",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(60f, 150f), new Vector2(700f, 530f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.04f, 0.10f, 0.18f, 0.97f);
            var root = PanelRoot.transform;

            var title = MakeText(root, "JudulWaliKota",
                "WALI KOTA WILAYAH & PEMILU", 22,
                new Color(0.65f, 0.85f, 1f));
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -12f),
                  new Vector2(656f, 40f));

            _body = MakeText(root, "IsiWaliKota", "", 15, Color.white);
            Place(_body.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -56f),
                  new Vector2(656f, 280f));

            var regionBtn = MakeButton(root, "TombolWilayahWaliKota",
                "WILAYAH: -", new Color(0.16f, 0.34f, 0.52f), 16);
            Place(regionBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 136f), new Vector2(656f, 50f));
            _regionLabel = regionBtn.GetComponentInChildren<Text>();
            regionBtn.onClick.AddListener(CycleRegion);

            var fundBtn = MakeButton(root, "TombolDanaiKampanye",
                "DANAI KAMPANYE", new Color(0.16f, 0.48f, 0.30f), 17);
            Place(fundBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 76f), new Vector2(320f, 50f));
            _fundLabel = fundBtn.GetComponentInChildren<Text>();
            fundBtn.onClick.AddListener(() => PressFund());

            var megaBtn = MakeButton(root, "TombolDanaMega",
                "DANA MEGA", new Color(0.55f, 0.38f, 0.10f), 17);
            Place(megaBtn.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 76f), new Vector2(320f, 50f));
            _megaLabel = megaBtn.GetComponentInChildren<Text>();
            megaBtn.onClick.AddListener(() => PressFundMega());

            var close = MakeButton(root, "TombolTutupWaliKota",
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
