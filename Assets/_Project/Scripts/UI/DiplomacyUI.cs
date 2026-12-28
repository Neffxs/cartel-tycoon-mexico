using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 25: tombol DIPLOMASI di kiri bawah (di atas UDARA) +
    /// panel Diplomasi &amp; Turf War. Pemain memilih kartel rival dan
    /// letnan pemimpin regu, lalu: GENCATAN SENJATA berbayar, PAKTA
    /// penyelundupan bersama (bagi hasil berkala), SABOTASE markas,
    /// atau SERBU MARKAS untuk merebut compound rival (jarahan +
    /// upeti). Panel menampilkan hubungan, kekuatan, HP garnisun,
    /// harga tiap aksi, kekuatan regu letnan terpilih, dan statistik.
    /// HUD lama tidak diubah; UI dibangun dari kode seperti tahap lain.
    /// </summary>
    public class DiplomacyUI : MonoBehaviour
    {
        public GameObject ToggleRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;

        DiplomacyTurfWarSystem _diplomacy;
        Text _toggleLabel;
        Text _body;
        Text _rivalLabel;
        Text _lieutenantLabel;
        Text _truceLabel;
        Text _pactLabel;
        Text _sabotageLabel;
        Text _assaultLabel;
        bool _built;
        bool _subscribed;
        float _refreshTimer;
        int _rivalIndex;
        int _lieutenantCursor; // posisi di daftar letnan direkrut

        public int SelectedRivalIndex => _rivalIndex;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _diplomacy = DiplomacyTurfWarSystem.Instance;
            if (_diplomacy == null)
            {
                _diplomacy = FindFirstObjectByType<DiplomacyTurfWarSystem>();
                if (_diplomacy != null) _diplomacy.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "TombolDiplomasi");
            DestroyOld(canvas.transform, "PanelDiplomasi");
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            Subscribe();
            PanelRoot.SetActive(false);
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            if (_diplomacy == null)
                _diplomacy = DiplomacyTurfWarSystem.Instance;
            if (_diplomacy != null)
                _diplomacy.OnDiplomacyChanged += Refresh;
            _subscribed = _diplomacy != null;
        }

        void OnDestroy()
        {
            if (_diplomacy != null)
                _diplomacy.OnDiplomacyChanged -= Refresh;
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

        DiplomacyTurfWarSystem.RivalCartel SelectedRival()
        {
            if (_diplomacy == null || _diplomacy.Rivals.Count == 0)
                return null;
            _rivalIndex = ((_rivalIndex % _diplomacy.Rivals.Count) +
                           _diplomacy.Rivals.Count) %
                          _diplomacy.Rivals.Count;
            return _diplomacy.Rivals[_rivalIndex];
        }

        List<int> HiredLieutenants()
        {
            var lt = LieutenantSystem.Instance;
            return lt != null ? lt.HiredIndices : new List<int>();
        }

        /// <summary>Indeks letnan terpilih (-1 = belum ada yang direkrut).</summary>
        public int SelectedLieutenantIndex
        {
            get
            {
                var hired = HiredLieutenants();
                if (hired.Count == 0) return -1;
                _lieutenantCursor =
                    ((_lieutenantCursor % hired.Count) + hired.Count) %
                    hired.Count;
                return hired[_lieutenantCursor];
            }
        }

        public void CycleRival()
        {
            _rivalIndex++;
            Refresh();
        }

        /// <summary>Pilih rival tertentu (dipakai perekam preview).</summary>
        public void SelectRival(int index)
        {
            _rivalIndex = index;
            Refresh();
        }

        public void CycleLieutenant()
        {
            _lieutenantCursor++;
            Refresh();
        }

        public bool PressTruce() =>
            _diplomacy != null && _diplomacy.TrySignTruce(SelectedRival());

        public bool PressPact() =>
            _diplomacy != null && _diplomacy.TrySignPact(SelectedRival());

        public bool PressSabotage() =>
            _diplomacy != null && _diplomacy.TryDispatchStrike(
                SelectedRival(), SelectedLieutenantIndex,
                StrikeMissionKind.Sabotage);

        public bool PressAssault() =>
            _diplomacy != null && _diplomacy.TryDispatchStrike(
                SelectedRival(), SelectedLieutenantIndex,
                StrikeMissionKind.Assault);

        // --------------------------------------------------------- isi
        public void Refresh()
        {
            if (!_built || _diplomacy == null) return;
            var rival = SelectedRival();
            int ltIndex = SelectedLieutenantIndex;
            if (_toggleLabel != null)
                _toggleLabel.text = _diplomacy.MissionActive
                    ? "DIPLOMASI !" : "DIPLOMASI";
            if (_rivalLabel != null && rival != null)
                _rivalLabel.text = "RIVAL: " + rival.cartelName;
            if (_lieutenantLabel != null)
                _lieutenantLabel.text = ltIndex >= 0
                    ? "REGU: " +
                      LieutenantSystem.Definitions[ltIndex].name +
                      " (kuat " +
                      _diplomacy.SquadPower(ltIndex).ToString("F0") + ")"
                    : "REGU: belum ada letnan";
            if (rival != null)
            {
                if (_truceLabel != null)
                    _truceLabel.text = "GENCATAN $" +
                        _diplomacy.TruceCost(rival).ToString("N0");
                if (_pactLabel != null)
                    _pactLabel.text = "PAKTA $" +
                        _diplomacy.PactCost(rival).ToString("N0");
                if (_sabotageLabel != null)
                    _sabotageLabel.text = "SABOTASE $" +
                        DiplomacyTurfWarSystem.SabotageCost;
                if (_assaultLabel != null)
                    _assaultLabel.text = "SERBU MARKAS $" +
                        DiplomacyTurfWarSystem.AssaultCost;
            }
            if (_body == null) return;

            var sb = new System.Text.StringBuilder();
            foreach (var r in _diplomacy.Rivals)
            {
                sb.Append(r.index == _rivalIndex ? "> " : "  ")
                  .Append(r.cartelName).Append(" (").Append(r.bossName)
                  .Append(") — ").Append(r.regionName).Append('\n')
                  .Append("   ").Append(r.StateText)
                  .Append("  hubungan ").Append(r.relation.ToString("F0"))
                  .Append("  kuat ").Append(r.strength)
                  .Append("  garnisun HP ")
                  .Append(Mathf.CeilToInt(Mathf.Max(0f, r.garrisonHp)))
                  .Append('\n');
            }
            sb.Append("Misi: ").Append(_diplomacy.MissionStatusText)
              .Append("  |  Serangan SUV rival: ")
              .Append(_diplomacy.AllPacified
                  ? "BERHENTI (semua damai)" : "masih bisa datang")
              .Append('\n');
            sb.Append("Gencatan ").Append(_diplomacy.TrucesSigned)
              .Append("x, pakta ").Append(_diplomacy.PactsSigned)
              .Append("x, serbu ").Append(_diplomacy.AssaultsLaunched)
              .Append("x, sabotase ").Append(_diplomacy.SabotagesDone)
              .Append("x, markas direbut ")
              .Append(_diplomacy.CompoundsCaptured)
              .Append("/").Append(_diplomacy.Rivals.Count)
              .Append(", jarahan $")
              .Append(_diplomacy.TotalLootDirtyCash.ToString("N0"))
              .Append(", bagi hasil $")
              .Append(_diplomacy.TotalPactIncome.ToString("N0"))
              .Append(", upeti $")
              .Append(_diplomacy.TotalTribute.ToString("N0"));
            if (!string.IsNullOrEmpty(_diplomacy.LastMessage))
                sb.Append('\n').Append(_diplomacy.LastMessage);
            _body.text = sb.ToString();
        }

        // ------------------------------------------------------ bangun UI
        void BuildToggle(Transform canvas)
        {
            ToggleRoot = new GameObject("TombolDiplomasi",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            Place(ToggleRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(8f, 364f), new Vector2(150f, 52f));
            ToggleRoot.GetComponent<Image>().color =
                new Color(0.48f, 0.16f, 0.14f, 0.95f);
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(TogglePanel);
            _toggleLabel = MakeText(ToggleRoot.transform,
                "LabelDiplomasi", "DIPLOMASI", 17, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelDiplomasi",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(60f, 190f), new Vector2(660f, 470f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.14f, 0.05f, 0.05f, 0.97f);
            var root = PanelRoot.transform;

            var title = MakeText(root, "JudulDiplomasi",
                "DIPLOMASI & TURF WAR — KARTEL RIVAL", 22,
                new Color(1f, 0.72f, 0.55f));
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -12f),
                  new Vector2(616f, 40f));

            _body = MakeText(root, "IsiDiplomasi", "", 15, Color.white);
            Place(_body.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -56f),
                  new Vector2(616f, 170f));

            var rivalBtn = MakeButton(root, "TombolRivalDiplomasi",
                "RIVAL: -", new Color(0.52f, 0.22f, 0.14f), 16);
            Place(rivalBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 196f), new Vector2(300f, 50f));
            _rivalLabel = rivalBtn.GetComponentInChildren<Text>();
            rivalBtn.onClick.AddListener(CycleRival);

            var ltBtn = MakeButton(root, "TombolReguDiplomasi",
                "REGU: -", new Color(0.14f, 0.42f, 0.44f), 15);
            Place(ltBtn.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 196f), new Vector2(300f, 50f));
            _lieutenantLabel = ltBtn.GetComponentInChildren<Text>();
            ltBtn.onClick.AddListener(CycleLieutenant);

            var truceBtn = MakeButton(root, "TombolGencatan",
                "GENCATAN", new Color(0.16f, 0.48f, 0.30f), 17);
            Place(truceBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 136f), new Vector2(300f, 50f));
            _truceLabel = truceBtn.GetComponentInChildren<Text>();
            truceBtn.onClick.AddListener(() => PressTruce());

            var pactBtn = MakeButton(root, "TombolPakta",
                "PAKTA", new Color(0.42f, 0.32f, 0.10f), 17);
            Place(pactBtn.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 136f), new Vector2(300f, 50f));
            _pactLabel = pactBtn.GetComponentInChildren<Text>();
            pactBtn.onClick.AddListener(() => PressPact());

            var sabotageBtn = MakeButton(root, "TombolSabotase",
                "SABOTASE", new Color(0.55f, 0.30f, 0.10f), 17);
            Place(sabotageBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 76f), new Vector2(300f, 50f));
            _sabotageLabel = sabotageBtn.GetComponentInChildren<Text>();
            sabotageBtn.onClick.AddListener(() => PressSabotage());

            var assaultBtn = MakeButton(root, "TombolSerbu",
                "SERBU MARKAS", new Color(0.68f, 0.14f, 0.14f), 18);
            Place(assaultBtn.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 76f), new Vector2(300f, 50f));
            _assaultLabel = assaultBtn.GetComponentInChildren<Text>();
            assaultBtn.onClick.AddListener(() => PressAssault());

            var close = MakeButton(root, "TombolTutupDiplomasi",
                "TUTUP", new Color(0.35f, 0.35f, 0.38f), 17);
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(0f, 14f), new Vector2(300f, 50f));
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
