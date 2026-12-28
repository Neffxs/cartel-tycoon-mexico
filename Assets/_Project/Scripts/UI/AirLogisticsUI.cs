using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;
using GameTycoon.Logistics;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 24: tombol UDARA di kiri bawah (di atas LEDGER) +
    /// panel penetapan rute udara. Pemain memilih pangkalan asal,
    /// pangkalan tujuan, dan jenis muatan (barang bernilai tinggi /
    /// tas uang), lalu BUAT RUTE: pesawat kargo (dari bandara) atau
    /// helikopter (dari helipad) terbang bolak-balik melewati pos
    /// pemeriksaan, sungai, dan pegunungan dengan biaya BBM per leg.
    /// Panel menampilkan daftar pangkalan, rute aktif + statusnya,
    /// estimasi BBM, dan statistik penerbangan. HUD lama tidak
    /// diubah; UI dibangun dari kode seperti UI tahap lain.
    /// </summary>
    public class AirLogisticsUI : MonoBehaviour
    {
        public GameObject ToggleRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;

        AirLogisticsSystem _air;
        Text _toggleLabel;
        Text _title;
        Text _body;
        Text _homeLabel;
        Text _destLabel;
        Text _cargoLabel;
        bool _built;
        bool _subscribed;
        float _refreshTimer;

        int _homeIndex;
        int _destIndex = 1;
        AirCargoKind _cargoKind = AirCargoKind.ProcessedGoods;

        public AirCargoKind SelectedCargo => _cargoKind;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _air = AirLogisticsSystem.Instance;
            if (_air == null)
            {
                _air = FindFirstObjectByType<AirLogisticsSystem>();
                if (_air != null) _air.Init();
            }
            if (_built) { Subscribe(); Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "TombolUdara");
            DestroyOld(canvas.transform, "PanelUdara");
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            Subscribe();
            PanelRoot.SetActive(false);
            Refresh();
        }

        void Subscribe()
        {
            if (_subscribed) return;
            if (_air == null) _air = AirLogisticsSystem.Instance;
            if (_air != null) _air.OnAirChanged += Refresh;
            _subscribed = _air != null;
        }

        void OnDestroy()
        {
            if (_air != null) _air.OnAirChanged -= Refresh;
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

        List<AirBaseBuilding> Bases() =>
            _air != null ? _air.AllBases() : new List<AirBaseBuilding>();

        AirBaseBuilding SelectedHome()
        {
            var bases = Bases();
            if (bases.Count == 0) return null;
            _homeIndex = ((_homeIndex % bases.Count) + bases.Count) %
                         bases.Count;
            return bases[_homeIndex];
        }

        AirBaseBuilding SelectedDest()
        {
            var bases = Bases();
            if (bases.Count == 0) return null;
            _destIndex = ((_destIndex % bases.Count) + bases.Count) %
                         bases.Count;
            return bases[_destIndex];
        }

        /// <summary>Geser pilihan pangkalan asal (tombol ASAL).</summary>
        public void CycleHome()
        {
            _homeIndex++;
            Refresh();
        }

        /// <summary>Geser pilihan pangkalan tujuan (tombol TUJUAN).</summary>
        public void CycleDest()
        {
            _destIndex++;
            Refresh();
        }

        /// <summary>Ganti muatan barang &lt;-&gt; tas uang.</summary>
        public void ToggleCargo()
        {
            _cargoKind = _cargoKind == AirCargoKind.ProcessedGoods
                ? AirCargoKind.CashBags
                : AirCargoKind.ProcessedGoods;
            Refresh();
        }

        /// <summary>Pilih asal/tujuan/muatan langsung (perekam).</summary>
        public void SelectRoute(AirBaseBuilding home,
                                AirBaseBuilding dest,
                                AirCargoKind cargo)
        {
            var bases = Bases();
            int h = bases.IndexOf(home);
            int d = bases.IndexOf(dest);
            if (h >= 0) _homeIndex = h;
            if (d >= 0) _destIndex = d;
            _cargoKind = cargo;
            Refresh();
        }

        /// <summary>Tombol BUAT RUTE: tetapkan rute pilihan pemain.</summary>
        public bool PressCreateRoute()
        {
            if (_air == null) return false;
            bool ok = _air.TryAssignRoute(SelectedHome(),
                                          SelectedDest(), _cargoKind);
            Refresh();
            return ok;
        }

        /// <summary>Tombol HAPUS: cabut rute pangkalan asal terpilih.</summary>
        public bool PressRemoveRoute()
        {
            if (_air == null) return false;
            var home = SelectedHome();
            bool ok = home != null && _air.RemoveRoute(home);
            Refresh();
            return ok;
        }

        // ------------------------------------------------------ refresh
        public void Refresh()
        {
            if (!_built) return;
            if (_air == null) _air = AirLogisticsSystem.Instance;
            if (_air == null) return;
            var bases = Bases();
            var home = SelectedHome();
            var dest = SelectedDest();

            if (_toggleLabel != null)
                _toggleLabel.text = "UDARA " + _air.Routes.Count +
                    " rute";
            if (_homeLabel != null)
                _homeLabel.text = "ASAL: " + (home != null
                    ? home.buildingName + " (" +
                      RegionName(home.transform.position) + ")"
                    : "- belum ada pangkalan -");
            if (_destLabel != null)
                _destLabel.text = "TUJUAN: " + (dest != null
                    ? dest.buildingName + " (" +
                      RegionName(dest.transform.position) + ")"
                    : "-");
            if (_cargoLabel != null)
                _cargoLabel.text = "MUATAN: " +
                    (_cargoKind == AirCargoKind.ProcessedGoods
                        ? "BARANG BERHARGA" : "TAS UANG");

            if (_body == null) return;
            var sb = new System.Text.StringBuilder();
            if (bases.Count == 0)
            {
                sb.Append("Bangun Smuggling Airstrip (BANDARA) atau\n" +
                          "Logistics Helipad (HELIPAD) dulu, minimal\n" +
                          "dua pangkalan untuk satu rute udara.\n");
            }
            else
            {
                sb.Append("Pangkalan: ");
                for (int i = 0; i < bases.Count; i++)
                {
                    if (i > 0) sb.Append(", ");
                    sb.Append(bases[i].IsAirstrip ? "Bandara"
                                                  : "Helipad")
                      .Append(" [")
                      .Append(RegionName(bases[i].transform.position))
                      .Append(']');
                }
                sb.Append('\n');
                if (home != null && dest != null && home != dest)
                {
                    float dist = Vector3.Distance(home.PadPoint,
                                                  dest.PadPoint);
                    int fuel = FuelEstimate(home, dist);
                    sb.Append("Jarak ").Append(dist.ToString("F0"))
                      .Append(" unit, BBM $").Append(fuel)
                      .Append("/leg, kapasitas ")
                      .Append(_cargoKind ==
                              AirCargoKind.ProcessedGoods
                          ? (home.IsAirstrip ? "12 barang"
                                             : "6 barang")
                          : (home.IsAirstrip ? "$6.000" : "$3.000"))
                      .Append(". Terbang melewati pos pemeriksaan,\n" +
                              "sungai & pegunungan tanpa inspeksi.\n");
                }
                if (_air.Routes.Count == 0)
                    sb.Append("Belum ada rute udara aktif.\n");
                foreach (var r in _air.Routes)
                    sb.Append("- ").Append(r.home.buildingName)
                      .Append(" -> ").Append(r.dest.buildingName)
                      .Append(": ").Append(r.StatusText).Append('\n');
            }
            sb.Append("Terbang ").Append(_air.FlightsCompleted)
              .Append("x, barang ").Append(_air.GoodsFlown)
              .Append(", uang $").Append(_air.CashFlown.ToString("N0"))
              .Append(", BBM $").Append(_air.FuelSpent.ToString("N0"));
            if (!string.IsNullOrEmpty(_air.LastMessage))
                sb.Append('\n').Append(_air.LastMessage);
            _body.text = sb.ToString();
        }

        static int FuelEstimate(AirBaseBuilding home, float distance) =>
            home.IsAirstrip
                ? Mathf.RoundToInt(140f + 1.4f * distance)
                : Mathf.RoundToInt(80f + 0.9f * distance);

        static string RegionName(Vector3 pos)
        {
            var tm = TerritoryManager.Instance;
            if (tm == null) return "?";
            int i = tm.RegionIndexAt(pos);
            return i >= 0 ? tm.regions[i].regionName : "luar region";
        }

        // ------------------------------------------------------ bangun UI
        void BuildToggle(Transform canvas)
        {
            ToggleRoot = new GameObject("TombolUdara",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            Place(ToggleRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(8f, 304f), new Vector2(150f, 52f));
            ToggleRoot.GetComponent<Image>().color =
                new Color(0.08f, 0.38f, 0.48f, 0.95f);
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(TogglePanel);
            _toggleLabel = MakeText(ToggleRoot.transform,
                "LabelUdara", "UDARA", 17, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelUdara",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(60f, 190f), new Vector2(660f, 470f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.03f, 0.10f, 0.14f, 0.97f);
            var root = PanelRoot.transform;

            _title = MakeText(root, "JudulUdara",
                "RUTE UDARA — BANDARA & HELIPAD", 22,
                new Color(0.55f, 0.90f, 1f));
            Place(_title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -12f),
                  new Vector2(616f, 40f));

            _body = MakeText(root, "IsiUdara", "", 15, Color.white);
            Place(_body.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(22f, -56f),
                  new Vector2(616f, 148f));

            var homeBtn = MakeButton(root, "TombolAsalUdara",
                "ASAL: -", new Color(0.10f, 0.42f, 0.52f), 16);
            Place(homeBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 196f), new Vector2(300f, 50f));
            _homeLabel = homeBtn.GetComponentInChildren<Text>();
            homeBtn.onClick.AddListener(CycleHome);

            var destBtn = MakeButton(root, "TombolTujuanUdara",
                "TUJUAN: -", new Color(0.10f, 0.42f, 0.52f), 16);
            Place(destBtn.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 196f), new Vector2(300f, 50f));
            _destLabel = destBtn.GetComponentInChildren<Text>();
            destBtn.onClick.AddListener(CycleDest);

            var cargoBtn = MakeButton(root, "TombolMuatanUdara",
                "MUATAN: BARANG BERHARGA",
                new Color(0.45f, 0.34f, 0.12f), 16);
            Place(cargoBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 136f), new Vector2(300f, 50f));
            _cargoLabel = cargoBtn.GetComponentInChildren<Text>();
            cargoBtn.onClick.AddListener(ToggleCargo);

            var createBtn = MakeButton(root, "TombolBuatRuteUdara",
                "BUAT RUTE", new Color(0.14f, 0.52f, 0.24f), 19);
            Place(createBtn.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 136f), new Vector2(300f, 50f));
            createBtn.onClick.AddListener(() => PressCreateRoute());

            var removeBtn = MakeButton(root, "TombolHapusRuteUdara",
                "HAPUS RUTE ASAL", new Color(0.55f, 0.30f, 0.10f), 17);
            Place(removeBtn.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(22f, 76f), new Vector2(300f, 50f));
            removeBtn.onClick.AddListener(() => PressRemoveRoute());

            var close = MakeButton(root, "TombolTutupUdara",
                "TUTUP", new Color(0.65f, 0.16f, 0.16f), 19);
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-22f, 76f), new Vector2(300f, 50f));
            close.onClick.AddListener(ClosePanel);

            var hint = MakeText(root, "PetunjukUdara",
                "Pesawat hanya mendarat di bandara; helikopter bisa " +
                "ke helipad/bandara. BBM dibayar CleanCash tiap leg.",
                14, new Color(0.75f, 0.85f, 0.90f));
            Place(hint.rectTransform, new Vector2(0f, 0f),
                  new Vector2(0f, 0f), new Vector2(22f, 14f),
                  new Vector2(616f, 52f));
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
