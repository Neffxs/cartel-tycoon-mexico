using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// Tap bangunan terpasang (Tahap 11) -> panel upgrade Level 1-3.
    /// Panel dibangun dari kode di atas toolbar bawah; sentuhan di atas
    /// UI diabaikan. Upgrade memotong CleanCash, kapasitas naik, visual
    /// bangunan berubah (cincin emas/bendera/menara di BuildingBase).
    /// Tahap 22: panel ini jadi popup inspector bangunan — baris kedua
    /// berisi toggle Prioritas kurir (RENDAH/NORMAL/TINGGI) dan saklar
    /// AKTIF/PAUSE (Pause menghentikan operasi + mendinginkan Heat).
    /// </summary>
    public class BuildingUpgradeUI : MonoBehaviour
    {
        public BuildingBase Selected { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsOpen => PanelRoot != null && PanelRoot.activeSelf;

        Text _info;
        Button _upgradeButton;
        Text _upgradeLabel;
        Button _lieutenantButton;
        Text _lieutenantLabel;
        Button _guardButton;
        Text _guardLabel;
        // Tahap 22: inspector prioritas + pause.
        readonly Button[] _priorityButtons = new Button[3];
        readonly Text[] _priorityLabels = new Text[3];
        Button _pauseButton;
        Text _pauseLabel;
        // Tahap 26: repair kondisi bangunan + jalan sekitar.
        Button _repairButton;
        Text _repairLabel;
        Button _repairRoadsButton;
        Text _repairRoadsLabel;
        float _refreshTimer;
        bool _built;

        void Awake() => Init(null);

        /// <summary>Bangun panel di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            if (_built) { Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            var oldPanel = canvas.transform.Find("PanelUpgradeBangunan");
            if (oldPanel != null)
            {
                if (Application.isPlaying) Destroy(oldPanel.gameObject);
                else DestroyImmediate(oldPanel.gameObject);
            }
            PanelRoot = new GameObject("PanelUpgradeBangunan",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas.transform, false);
            var rect = PanelRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
            rect.pivot = new Vector2(0.5f, 0f);
            // Di atas toolbar, digeser kiri agar tidak tertutup minimap
            // kanan bawah. Tahap 22: + baris inspector di bawah.
            rect.anchoredPosition = new Vector2(-105f, 150f);
            // Tahap 26: + baris repair kondisi di bawah inspector.
            rect.sizeDelta = new Vector2(1040f, 272f);
            PanelRoot.GetComponent<Image>().color =
                new Color(0.08f, 0.07f, 0.10f, 0.96f);

            _info = MakeText(PanelRoot.transform, "", 20, Color.white);
            Place(_info.rectTransform, new Vector2(18f, -12f),
                  new Vector2(300f, 110f), new Vector2(0f, 1f));

            // Tahap 13: rekrut penjaga keamanan di bangunan terpilih.
            _guardButton = MakeButton(PanelRoot.transform,
                "TombolPenjaga", "PENJAGA",
                new Color(0.10f, 0.22f, 0.50f));
            Place(_guardButton.GetComponent<RectTransform>(),
                  new Vector2(330f, -14f), new Vector2(170f, 98f),
                  new Vector2(0f, 1f));
            _guardLabel = _guardButton.GetComponentInChildren<Text>();
            _guardLabel.fontSize = 21;
            _guardButton.onClick.AddListener(() => HireGuardSelected());

            // Tahap 12: tugaskan/lepas letnan di bangunan terpilih.
            _lieutenantButton = MakeButton(PanelRoot.transform,
                "TombolLetnanBangunan", "LETNAN",
                new Color(0.55f, 0.16f, 0.14f));
            Place(_lieutenantButton.GetComponent<RectTransform>(),
                  new Vector2(512f, -14f), new Vector2(190f, 98f),
                  new Vector2(0f, 1f));
            _lieutenantLabel =
                _lieutenantButton.GetComponentInChildren<Text>();
            _lieutenantLabel.fontSize = 21;
            _lieutenantButton.onClick.AddListener(OpenLieutenants);

            _upgradeButton = MakeButton(PanelRoot.transform, "TombolUpgrade",
                "UPGRADE", new Color(0.85f, 0.55f, 0.10f));
            Place(_upgradeButton.GetComponent<RectTransform>(),
                  new Vector2(714f, -14f), new Vector2(170f, 98f),
                  new Vector2(0f, 1f));
            _upgradeLabel = _upgradeButton.GetComponentInChildren<Text>();
            _upgradeLabel.fontSize = 21;
            _upgradeButton.onClick.AddListener(() => TryUpgradeSelected());

            var close = MakeButton(PanelRoot.transform, "TombolTutupUpgrade",
                "X", new Color(0.65f, 0.16f, 0.16f));
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(896f, -14f), new Vector2(62f, 98f),
                  new Vector2(0f, 1f));
            close.onClick.AddListener(Close);

            // ---- Tahap 22: baris inspector (prioritas + pause) ----
            var priorityTitle = MakeText(PanelRoot.transform,
                "PRIORITAS\nKURIR:", 19, new Color(0.75f, 0.85f, 1f));
            Place(priorityTitle.rectTransform, new Vector2(18f, -128f),
                  new Vector2(150f, 64f), new Vector2(0f, 1f));
            string[] priorityNames = { "RENDAH", "NORMAL", "TINGGI" };
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                _priorityButtons[i] = MakeButton(PanelRoot.transform,
                    "TombolPrioritas" + priorityNames[i],
                    priorityNames[i], new Color(0.16f, 0.20f, 0.28f));
                Place(_priorityButtons[i].GetComponent<RectTransform>(),
                      new Vector2(176f + i * 180f, -128f),
                      new Vector2(168f, 64f), new Vector2(0f, 1f));
                _priorityLabels[i] =
                    _priorityButtons[i].GetComponentInChildren<Text>();
                _priorityLabels[i].fontSize = 22;
                _priorityButtons[i].onClick.AddListener(
                    () => PressPriority(index));
            }
            _pauseButton = MakeButton(PanelRoot.transform,
                "TombolPauseBangunan", "AKTIF",
                new Color(0.12f, 0.48f, 0.22f));
            Place(_pauseButton.GetComponent<RectTransform>(),
                  new Vector2(716f, -128f), new Vector2(306f, 64f),
                  new Vector2(0f, 1f));
            _pauseLabel = _pauseButton.GetComponentInChildren<Text>();
            _pauseLabel.fontSize = 22;
            _pauseButton.onClick.AddListener(() => PressPauseToggle());

            // ---- Tahap 26: baris perawatan & perbaikan ----
            var conditionTitle = MakeText(PanelRoot.transform,
                "KONDISI\nSTRUKTUR:", 19, new Color(1f, 0.80f, 0.55f));
            Place(conditionTitle.rectTransform, new Vector2(18f, -200f),
                  new Vector2(150f, 64f), new Vector2(0f, 1f));
            _repairButton = MakeButton(PanelRoot.transform,
                "TombolRepairBangunan", "REPAIR",
                new Color(0.10f, 0.55f, 0.30f));
            Place(_repairButton.GetComponent<RectTransform>(),
                  new Vector2(176f, -200f), new Vector2(380f, 64f),
                  new Vector2(0f, 1f));
            _repairLabel = _repairButton.GetComponentInChildren<Text>();
            _repairLabel.fontSize = 21;
            _repairButton.onClick.AddListener(() => PressRepair());
            _repairRoadsButton = MakeButton(PanelRoot.transform,
                "TombolRepairJalan", "PERBAIKI JALAN",
                new Color(0.16f, 0.38f, 0.55f));
            Place(_repairRoadsButton.GetComponent<RectTransform>(),
                  new Vector2(572f, -200f), new Vector2(450f, 64f),
                  new Vector2(0f, 1f));
            _repairRoadsLabel =
                _repairRoadsButton.GetComponentInChildren<Text>();
            _repairRoadsLabel.fontSize = 21;
            _repairRoadsButton.onClick.AddListener(
                () => PressRepairRoads());

            PanelRoot.SetActive(false);
        }

        void Update()
        {
            if (!Application.isPlaying) return;
            // Tahap 26: kondisi/efisiensi/biaya repair di popup
            // mengikuti aus yang berjalan.
            if (IsOpen)
            {
                _refreshTimer += Time.deltaTime;
                if (_refreshTimer >= 0.5f)
                {
                    _refreshTimer = 0f;
                    Refresh();
                }
            }
            // Tap sentuh / klik kiri di luar UI memilih bangunan.
            if (Input.touchCount > 0)
            {
                var touch = Input.GetTouch(0);
                if (touch.phase == TouchPhase.Began)
                    TryTap(touch.position, touch.fingerId);
            }
            else if (Input.GetMouseButtonDown(0))
            {
                TryTap(Input.mousePosition, -1);
            }
        }

        /// <summary>Raycast tap ke bangunan terpasang. True bila terpilih.</summary>
        public bool TryTap(Vector2 screenPos, int fingerId)
        {
            var es = EventSystem.current;
            if (es != null && (fingerId >= 0
                    ? es.IsPointerOverGameObject(fingerId)
                    : es.IsPointerOverGameObject()))
                return false; // sentuhan di atas UI
            var cam = UnityEngine.Camera.main;
            if (cam == null) return false;
            Ray ray = cam.ScreenPointToRay(screenPos);
            if (!Physics.Raycast(ray, out RaycastHit hit, 2000f)) return false;
            var building = hit.collider.GetComponentInParent<BuildingBase>();
            if (building == null || !building.IsPlaced || !building.enabled)
                return false;
            SelectBuilding(building);
            return true;
        }

        public void SelectBuilding(BuildingBase building)
        {
            Selected = building;
            if (PanelRoot != null)
            {
                PanelRoot.SetActive(building != null);
                // Popup inspector di depan tombol sisi/minimap agar
                // info kondisi + tombol REPAIR tidak tertutup.
                if (building != null)
                    PanelRoot.transform.SetAsLastSibling();
            }
            Refresh();
        }

        public void Close()
        {
            Selected = null;
            if (PanelRoot != null) PanelRoot.SetActive(false);
        }

        /// <summary>Buka modal letnan dengan target bangunan terpilih.</summary>
        public void OpenLieutenants()
        {
            if (Selected == null) return;
            var ui = FindFirstObjectByType<LieutenantUI>();
            if (ui == null) return;
            ui.Init(PanelRoot != null
                ? PanelRoot.GetComponentInParent<Canvas>() : null);
            ui.OpenForBuilding(Selected);
        }

        /// <summary>Rekrut penjaga keamanan di bangunan terpilih (Tahap 13).</summary>
        public bool HireGuardSelected()
        {
            if (Selected == null || RivalCartelManager.Instance == null)
                return false;
            bool ok = RivalCartelManager.Instance.HireGuard(Selected);
            Refresh();
            return ok;
        }

        /// <summary>
        /// Tahap 22: tekan tombol prioritas inspector
        /// (0=RENDAH, 1=NORMAL, 2=TINGGI) untuk bangunan terpilih.
        /// </summary>
        public bool PressPriority(int index)
        {
            if (Selected == null || index < 0 || index > 2) return false;
            Selected.SetPriority((BuildingPriority)index);
            Refresh();
            return Selected.Priority == (BuildingPriority)index;
        }

        /// <summary>Tahap 22: saklar AKTIF/PAUSE bangunan terpilih.</summary>
        public bool PressPauseToggle()
        {
            if (Selected == null) return false;
            Selected.SetPaused(!Selected.IsPaused);
            Refresh();
            return true;
        }

        /// <summary>
        /// Tahap 26: tombol REPAIR — pulihkan kondisi bangunan
        /// terpilih ke 100% memakai CleanCash.
        /// </summary>
        public bool PressRepair()
        {
            if (Selected == null) return false;
            bool ok = Selected.TryRepair();
            Refresh();
            return ok;
        }

        /// <summary>
        /// Tahap 26: tombol PERBAIKI JALAN — pulihkan tile jalan
        /// rusak di sekitar bangunan terpilih ke 100%.
        /// </summary>
        public bool PressRepairRoads()
        {
            if (Selected == null) return false;
            var roads = FindFirstObjectByType<RoadPlacementSystem>();
            if (roads == null) return false;
            bool ok = roads.RepairRoadsNear(
                Selected.transform.position,
                RoadPlacementSystem.RoadRepairRadius,
                out int tiles, out int cost);
            if (ok)
                Debug.Log("UI_REPAIR_JALAN tiles=" + tiles +
                          " cost=" + cost);
            Refresh();
            return ok;
        }

        /// <summary>Upgrade bangunan terpilih satu level.</summary>
        public bool TryUpgradeSelected()
        {
            if (Selected == null) return false;
            bool ok = Selected.TryUpgrade();
            Refresh();
            return ok;
        }

        public void Refresh()
        {
            if (!_built || Selected == null) return;
            var eco = EconomyAndHeatManager.Instance;
            string capacity = CapacityText(Selected);
            var rival = RivalCartelManager.Instance;
            _info.text = Selected.buildingName + "  Lv" + Selected.Level +
                "/" + BuildingBase.MaxLevel +
                (Selected.IsPaused ? "  [PAUSE]" : "  [AKTIF]") +
                "\n" + capacity +
                "\nIntegritas:" + (rival != null
                    ? Mathf.CeilToInt(rival.IntegrityOf(Selected)) : 100) +
                "% Jaga:" + (rival != null
                    ? rival.GuardsAt(Selected) : 0) + "/" +
                RivalCartelManager.MaxGuardsPerBuilding +
                "\nKondisi:" +
                Mathf.RoundToInt(Selected.StructuralCondition) +
                "% Ef:" +
                Mathf.RoundToInt(Selected.EfficiencyMultiplier * 100f) +
                "%" +
                // Fase B: detail stok/status hanya di Inspector.
                "\n" + Selected.DetailText.Replace("\n", " · ");
            if (_guardLabel != null && rival != null)
            {
                int guards = rival.GuardsAt(Selected);
                if (guards >= RivalCartelManager.MaxGuardsPerBuilding)
                {
                    _guardLabel.text = "PENJAGA " + guards + "/" +
                        RivalCartelManager.MaxGuardsPerBuilding + "\nMAKS";
                    _guardButton.interactable = false;
                }
                else
                {
                    _guardLabel.text = "PENJAGA " + guards + "/" +
                        RivalCartelManager.MaxGuardsPerBuilding +
                        "\nRekrut $" + RivalCartelManager.GuardHireCost;
                    _guardButton.interactable = eco != null &&
                        eco.CleanCash >= RivalCartelManager.GuardHireCost;
                }
            }
            if (_lieutenantLabel != null)
            {
                var sys = LieutenantSystem.Instance;
                int li = sys != null ? sys.LieutenantAt(Selected) : -1;
                _lieutenantLabel.text = li >= 0
                    ? "LETNAN\n" + LieutenantSystem.Definitions[li].name
                    : "LETNAN\n- kosong -";
            }
            // Tahap 22: sorot prioritas terpilih + keadaan pause.
            for (int i = 0; i < 3; i++)
            {
                if (_priorityButtons[i] == null) continue;
                bool active = (int)Selected.Priority == i;
                _priorityButtons[i].GetComponent<Image>().color = active
                    ? new Color(0.10f, 0.62f, 0.30f)
                    : new Color(0.16f, 0.20f, 0.28f);
                _priorityLabels[i].text =
                    (active ? "> " : "") +
                    BuildingBase.PriorityName((BuildingPriority)i);
            }
            if (_pauseButton != null)
            {
                _pauseButton.GetComponent<Image>().color = Selected.IsPaused
                    ? new Color(0.85f, 0.45f, 0.08f)
                    : new Color(0.12f, 0.48f, 0.22f);
                _pauseLabel.text = Selected.IsPaused
                    ? "PAUSE - tap: AKTIFKAN"
                    : "AKTIF - tap: PAUSE";
            }
            // Tahap 26: keadaan tombol repair bangunan + jalan.
            if (_repairButton != null)
            {
                int repairCost = Selected.RepairCost;
                if (repairCost <= 0)
                {
                    _repairLabel.text = "KONDISI BAGUS - TANPA REPAIR";
                    _repairButton.interactable = false;
                    _repairButton.GetComponent<Image>().color =
                        new Color(0.20f, 0.24f, 0.22f);
                }
                else
                {
                    _repairLabel.text = "REPAIR KE 100%  $" +
                        repairCost.ToString("N0");
                    _repairButton.interactable =
                        eco != null && eco.CleanCash >= repairCost;
                    _repairButton.GetComponent<Image>().color =
                        Selected.StructuralCondition < 50f
                            ? new Color(0.80f, 0.32f, 0.10f)
                            : new Color(0.10f, 0.55f, 0.30f);
                }
            }
            if (_repairRoadsButton != null)
            {
                var roads = FindFirstObjectByType<RoadPlacementSystem>();
                int roadTiles = 0, roadCost = 0;
                if (roads != null)
                    roads.RoadRepairQuoteNear(
                        Selected.transform.position,
                        RoadPlacementSystem.RoadRepairRadius,
                        out roadTiles, out roadCost);
                if (roadTiles == 0)
                {
                    _repairRoadsLabel.text =
                        "JALAN SEKITAR 100% - BAGUS";
                    _repairRoadsButton.interactable = false;
                }
                else
                {
                    _repairRoadsLabel.text = "PERBAIKI JALAN (" +
                        roadTiles + " tile)  $" +
                        roadCost.ToString("N0");
                    _repairRoadsButton.interactable =
                        eco != null && eco.CleanCash >= roadCost;
                }
            }
            if (Selected.Level >= BuildingBase.MaxLevel)
            {
                _upgradeLabel.text = "LEVEL MAKS";
                _upgradeButton.interactable = false;
            }
            else
            {
                _upgradeLabel.text = "UPGRADE Lv" + (Selected.Level + 1) +
                    "\n$" + Selected.UpgradeCost.ToString("N0");
                _upgradeButton.interactable =
                    eco != null && eco.CleanCash >= Selected.UpgradeCost;
            }
        }

        static string CapacityText(BuildingBase b)
        {
            switch (b)
            {
                case ProductionBuilding p:
                    return "Kap: " + p.EffectiveMaxCapacity +
                           " Interval: " + p.EffectiveInterval.ToString("F1") + " dtk";
                case WarehouseBuilding w:
                    return "Kap gudang: " + w.EffectiveMaxCapacity + "/jenis";
                case LaunderingBuilding l:
                    return "Cuci: $" + l.EffectiveAmount + "/siklus  Rate: " +
                           Mathf.RoundToInt(l.EffectiveRate * 100f) + "%";
                case GameTycoon.Logistics.ExportDock e:
                    return "Harga ekspor: $" + e.EffectivePrice + "/unit";
                case FrontBusinessBuilding f:
                    return "Legal+$" + f.EffectiveIncome + "/" +
                           f.cycleSeconds.ToString("F0") +
                           "dtk Heat0";
                default:
                    return "Kapasitas x" + b.LevelCapacityMultiplier.ToString("F1");
            }
        }

        static void Place(RectTransform rect, Vector2 pos, Vector2 size,
                          Vector2 anchor)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }

        static Text MakeText(Transform parent, string text, int fontSize,
                             Color color)
        {
            var go = new GameObject("Label", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = text;
            t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.alignment = TextAnchor.UpperLeft;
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
            var text = MakeText(go.transform, label, 28, Color.white);
            text.alignment = TextAnchor.MiddleCenter;
            var tr = text.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            return go.GetComponent<Button>();
        }
    }
}
