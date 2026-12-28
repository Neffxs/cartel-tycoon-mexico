using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// TAHAP 52 UI: tombol SAFE HOUSE di HUD membuka panel
    /// jaringan bawah tanah — keadaan safe house (radius
    /// perlindungan, brankas, stok terselamatkan, statistik
    /// sitaan raid), pembangunan terowongan antar dua
    /// bangunan terpilih + transfer stok tanpa inspeksi
    /// checkpoint, dan agen ganda (rekrut, misi mata-mata,
    /// bocoran timer raid). Chrome mengikuti bahasa Tahap 45.
    /// </summary>
    public class UndergroundUI : MonoBehaviour
    {
        public GameObject UndergroundButtonRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public string TitleText => _title != null ? _title.text : "";
        public string SafeHouseText =>
            _safe != null ? _safe.text : "";
        public string TunnelText =>
            _tunnel != null ? _tunnel.text : "";
        public string AgentText =>
            _agent != null ? _agent.text : "";

        Text _title;
        Text _safe;
        Text _tunnel;
        Text _agent;
        Text _buttonLabel;
        readonly Text[] _endpointLabels = new Text[2];
        Text _buildLabel;
        Text _transferLabel;
        Text _withdrawLabel;
        Text _recruitLabel;
        Text _missionLabel;
        bool _built;
        // Optimasi: Refresh teks status cukup 4x/detik
        // (sebelumnya tiap frame); mulai penuh agar Tick
        // pertama perekam langsung menyegarkan.
        float _refreshAccum = 1f;

        static bool English =>
            GameSettingsManager.Instance != null &&
            GameSettingsManager.Instance.IsEnglish;

        void Awake() => Init(null);
        void Start() => Init(null);

        /// <summary>Bangun UI (idempoten; perekam manual).</summary>
        public void Init(Canvas canvas)
        {
            if (canvas == null)
                canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            var system = System();
            if (system != null) system.Init();
            if (_built) { Refresh(); return; }
            _built = true;
            DestroyOld(canvas.transform, "TombolSafeHouse");
            DestroyOld(canvas.transform, "PanelSafeHouse");
            BuildButton(canvas.transform);
            BuildPanel(canvas.transform);
            Refresh();
        }

        static UndergroundNetworkSystem System() =>
            UndergroundNetworkSystem.Instance ??
            FindFirstObjectByType<UndergroundNetworkSystem>();

        void Update()
        {
            if (Application.isPlaying && _built)
                Tick(Time.deltaTime);
        }

        public void Tick(float deltaTime)
        {
            _refreshAccum += deltaTime;
            if (_refreshAccum < 0.25f) return;
            _refreshAccum = 0f;
            Refresh();
        }

        // -------------------------------------------------- aksi
        public void PressUndergroundButton()
        {
            if (IsPanelOpen) { ClosePanel(); return; }
            OpenPanel();
        }

        public void OpenPanel()
        {
            if (PanelRoot == null) return;
            PanelRoot.SetActive(true);
            PanelRoot.transform.SetAsLastSibling();
            Refresh();
        }

        public void ClosePanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(false);
            Refresh();
        }

        /// <summary>Geser ujung terowongan 0=A / 1=B.</summary>
        public void PressCycleEndpoint(int which)
        {
            var system = System();
            if (system == null) return;
            system.CycleEndpoint(which);
            Refresh();
        }

        public void PressBuildTunnel()
        {
            var system = System();
            if (system == null) return;
            system.BuildSelectedTunnel();
            Refresh();
        }

        public void PressTransfer()
        {
            var system = System();
            if (system == null) return;
            system.TransferViaTunnel(5);
            Refresh();
        }

        public void PressWithdraw()
        {
            var system = System();
            if (system == null) return;
            system.WithdrawRescuedStock();
            Refresh();
        }

        public void PressRecruit()
        {
            var system = System();
            if (system == null) return;
            system.RecruitAgent();
            Refresh();
        }

        public void PressMission()
        {
            var system = System();
            if (system == null) return;
            system.RunEspionageMission();
            Refresh();
        }

        public void Refresh()
        {
            var system = System();
            bool en = English;
            if (_buttonLabel != null)
                _buttonLabel.text =
                    system != null && system.IntelActive
                        ? (en ? "⚠ RAID INTEL " : "⚠ INTEL RAID ") +
                          Mathf.CeilToInt(
                              system.IntelSecondsLeft) + "s"
                        : (en ? "🏠 SAFE HOUSE"
                              : "🏠 SAFE HOUSE");
            if (system == null) return;
            if (_title != null)
                _title.text = en
                    ? "SAFE HOUSES & TUNNELS"
                    : "SAFE HOUSE & TEROWONGAN";

            var houses = system.SafeHouses();
            int vaultCash = 0, rescuedStock = 0;
            foreach (var sh in houses)
            {
                vaultCash += sh.StoredCash;
                rescuedStock += sh.RescuedStock;
            }
            if (_safe != null)
                _safe.text =
                    (en ? "🏠 Safe houses: " : "🏠 Safe house: ") +
                    houses.Count +
                    (en ? " (build via SAFE toolbar, protects " +
                          "radius 65: rescues 50% of a raid " +
                          "seizure)"
                        : " (bangun via toolbar SAFE, radius " +
                          "perlindungan 65: selamatkan 50% " +
                          "sitaan raid)") +
                    "\n" + (en ? "Vaults $" : "Brankas $") +
                    vaultCash.ToString("N0") +
                    (en ? "  rescued stock " : "  stok selamat ") +
                    rescuedStock +
                    (en ? "  raids " : "  raid ") +
                    system.RaidsSeen +
                    (en ? "x, seized $" : "x, disita $") +
                    system.TotalSeizedCash.ToString("N0") +
                    "+" + system.TotalSeizedStock +
                    (en ? " stock, rescued $" : " stok, selamat $") +
                    system.TotalRescuedCash.ToString("N0") +
                    "+" + system.TotalRescuedStock +
                    (en ? " stock" : " stok") +
                    (system.LastRaidText.Length > 0
                        ? "\n" + system.LastRaidText : "");

            string nameA = system.EndpointA != null
                ? system.EndpointA.buildingName : "-";
            string nameB = system.EndpointB != null
                ? system.EndpointB.buildingName : "-";
            if (_endpointLabels[0] != null)
                _endpointLabels[0].text =
                    (en ? "Tunnel A: " : "Terowongan A: ") + nameA +
                    "  ▶";
            if (_endpointLabels[1] != null)
                _endpointLabels[1].text =
                    (en ? "Tunnel B: " : "Terowongan B: ") + nameB +
                    "  ▶";
            int cost = system.TunnelCost(system.EndpointA,
                                         system.EndpointB);
            bool exists = system.TunnelExists(system.EndpointA,
                                              system.EndpointB);
            if (_buildLabel != null)
                _buildLabel.text = exists
                    ? (en ? "⛏ Tunnel exists"
                          : "⛏ Terowongan sudah ada")
                    : (en ? "⛏ Dig tunnel $"
                          : "⛏ Gali terowongan $") +
                      Mathf.Max(0, cost).ToString("N0");
            if (_transferLabel != null)
                _transferLabel.text = en
                    ? "📦 Send 5 via tunnel"
                    : "📦 Kirim 5 via terowongan";
            if (_withdrawLabel != null)
                _withdrawLabel.text = en
                    ? "🏠 Withdraw rescued stock"
                    : "🏠 Ambil stok selamat";

            if (_tunnel != null)
            {
                string lines = "";
                foreach (var t in system.Tunnels)
                    lines += (lines.Length > 0 ? "  •  " : "") +
                        t.A.buildingName + " ↔ " +
                        t.B.buildingName + " (" +
                        t.Transfers + "x, " + t.UnitsMoved +
                        (en ? " units)" : " unit)");
                _tunnel.text =
                    (en ? "⛏ Tunnels " : "⛏ Terowongan ") +
                    system.Tunnels.Count + "/" +
                    UndergroundNetworkSystem.MaxTunnels +
                    (en ? " — under border walls/roadblocks, " +
                          "no checkpoint inspection. "
                        : " — di bawah tembok perbatasan/" +
                          "roadblock, tanpa inspeksi " +
                          "checkpoint. ") +
                    (lines.Length > 0 ? lines
                        : en ? "None yet."
                             : "Belum ada.");
            }

            int recruitCost = system.AgentRecruitCost;
            if (_recruitLabel != null)
                _recruitLabel.text = recruitCost < 0
                    ? (en ? "🕵 Double agent MAX Lv"
                          : "🕵 Agen ganda MAKS Lv") +
                      UndergroundNetworkSystem.MaxAgentLevel
                    : (en ? "🕵 Recruit/upgrade agent Lv"
                          : "🕵 Rekrut/naikkan agen Lv") +
                      (system.AgentLevel + 1) + " $" +
                      recruitCost.ToString("N0");
            if (_missionLabel != null)
                _missionLabel.text =
                    system.MissionCooldownLeft > 0f
                        ? (en ? "📡 Agent hiding "
                              : "📡 Agen bersembunyi ") +
                          Mathf.CeilToInt(
                              system.MissionCooldownLeft) + "s"
                        : (en ? "📡 Espionage mission $"
                              : "📡 Misi mata-mata $") +
                          UndergroundNetworkSystem.MissionCost
                              .ToString("N0");

            if (_agent != null)
                _agent.text =
                    (en ? "🕵 Double agent Lv" : "🕵 Agen ganda Lv") +
                    system.AgentLevel + "/" +
                    UndergroundNetworkSystem.MaxAgentLevel +
                    (system.AgentLevel > 0
                        ? (en ? "  success " : "  peluang ") +
                          Mathf.RoundToInt(
                              system.MissionSuccessChance * 100f) +
                          "%"
                        : en ? "  (not recruited)"
                             : "  (belum direkrut)") +
                    (en ? "  missions " : "  misi ") +
                    system.MissionsSucceeded + "/" +
                    system.MissionsRun +
                    "\n" + (system.IntelActive
                        ? (en ? "⚠ LEAKED INTEL (" +
                                Mathf.CeilToInt(
                                    system.IntelSecondsLeft) +
                                "s): "
                              : "⚠ BOCORAN INTEL (" +
                                Mathf.CeilToInt(
                                    system.IntelSecondsLeft) +
                                " dtk): ") +
                          system.RaidTimerText(en) +
                          (en ? ", likely target "
                              : ", target kemungkinan ") +
                          system.PredictedTargetName +
                          (en ? " — raid closure halved."
                              : " — penutupan raid separuh.")
                        : en ? "No active intel. A successful " +
                               "mission leaks the police raid " +
                               "timer."
                             : "Belum ada intel aktif. Misi " +
                               "sukses membocorkan timer raid " +
                               "polisi.") +
                    "\n" + system.LastMessage;
        }

        // -------------------------------------------------- bangun UI
        void BuildButton(Transform canvas)
        {
            var button = MakeButton(canvas, "TombolSafeHouse",
                "🏠 SAFE HOUSE", 21,
                new Color(0.36f, 0.22f, 0.42f, 0.97f));
            UndergroundButtonRoot = button.gameObject;
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 0f);
            rect.pivot = new Vector2(1f, 0f);
            // Di atas tombol EKSPOR GLOBAL Tahap 51 (294+56+10).
            rect.anchoredPosition = new Vector2(-24f, 360f);
            rect.sizeDelta = new Vector2(205f, 56f);
            _buttonLabel = button.GetComponentInChildren<Text>();
            button.onClick.AddListener(PressUndergroundButton);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelSafeHouse",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            var rect = PanelRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax =
                new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 70f);
            rect.sizeDelta = new Vector2(1020f, 560f);
            PanelRoot.GetComponent<Image>().color =
                new Color(0.13f, 0.10f, 0.18f, 0.97f);

            _title = MakeText(PanelRoot.transform, "Judul", "",
                32, new Color(1f, 0.85f, 0.45f),
                TextAnchor.MiddleLeft);
            Place(_title.rectTransform, new Vector2(28f, -16f),
                  new Vector2(880f, 50f), new Vector2(0f, 1f));

            var close = MakeButton(PanelRoot.transform, "Tutup",
                "✕", 28, new Color(0.55f, 0.20f, 0.16f, 0.98f));
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(-20f, -14f), new Vector2(64f, 52f),
                  new Vector2(1f, 1f));
            close.onClick.AddListener(ClosePanel);

            _safe = MakeText(PanelRoot.transform, "SafeHouse", "",
                21, new Color(0.92f, 0.88f, 1f),
                TextAnchor.UpperLeft);
            _safe.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(_safe.rectTransform, new Vector2(28f, -74f),
                  new Vector2(964f, 92f), new Vector2(0f, 1f));

            for (int i = 0; i < 2; i++)
            {
                int which = i;
                var button = MakeButton(PanelRoot.transform,
                    "UjungTerowongan" + i, "", 21,
                    new Color(0.30f, 0.24f, 0.42f, 0.97f));
                Place(button.GetComponent<RectTransform>(),
                      new Vector2(28f + i * 488f, -172f),
                      new Vector2(476f, 56f), new Vector2(0f, 1f));
                _endpointLabels[i] =
                    button.GetComponentInChildren<Text>();
                button.onClick.AddListener(
                    () => PressCycleEndpoint(which));
            }

            var build = MakeButton(PanelRoot.transform,
                "GaliTerowongan", "", 20,
                new Color(0.55f, 0.36f, 0.12f, 0.98f));
            Place(build.GetComponent<RectTransform>(),
                  new Vector2(28f, -238f),
                  new Vector2(312f, 60f), new Vector2(0f, 1f));
            _buildLabel = build.GetComponentInChildren<Text>();
            build.onClick.AddListener(PressBuildTunnel);

            var transfer = MakeButton(PanelRoot.transform,
                "KirimTerowongan", "", 20,
                new Color(0.16f, 0.42f, 0.30f, 0.98f));
            Place(transfer.GetComponent<RectTransform>(),
                  new Vector2(356f, -238f),
                  new Vector2(312f, 60f), new Vector2(0f, 1f));
            _transferLabel =
                transfer.GetComponentInChildren<Text>();
            transfer.onClick.AddListener(PressTransfer);

            var withdraw = MakeButton(PanelRoot.transform,
                "AmbilStokSelamat", "", 20,
                new Color(0.36f, 0.22f, 0.42f, 0.98f));
            Place(withdraw.GetComponent<RectTransform>(),
                  new Vector2(684f, -238f),
                  new Vector2(308f, 60f), new Vector2(0f, 1f));
            _withdrawLabel =
                withdraw.GetComponentInChildren<Text>();
            withdraw.onClick.AddListener(PressWithdraw);

            _tunnel = MakeText(PanelRoot.transform, "Terowongan",
                "", 21, new Color(1f, 0.90f, 0.70f),
                TextAnchor.UpperLeft);
            _tunnel.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(_tunnel.rectTransform, new Vector2(28f, -308f),
                  new Vector2(964f, 58f), new Vector2(0f, 1f));

            var recruit = MakeButton(PanelRoot.transform,
                "RekrutAgen", "", 20,
                new Color(0.42f, 0.18f, 0.30f, 0.98f));
            Place(recruit.GetComponent<RectTransform>(),
                  new Vector2(28f, -374f),
                  new Vector2(476f, 60f), new Vector2(0f, 1f));
            _recruitLabel = recruit.GetComponentInChildren<Text>();
            recruit.onClick.AddListener(PressRecruit);

            var mission = MakeButton(PanelRoot.transform,
                "MisiMataMata", "", 20,
                new Color(0.16f, 0.30f, 0.50f, 0.98f));
            Place(mission.GetComponent<RectTransform>(),
                  new Vector2(516f, -374f),
                  new Vector2(476f, 60f), new Vector2(0f, 1f));
            _missionLabel = mission.GetComponentInChildren<Text>();
            mission.onClick.AddListener(PressMission);

            _agent = MakeText(PanelRoot.transform, "AgenGanda", "",
                21, new Color(0.82f, 0.97f, 0.82f),
                TextAnchor.UpperLeft);
            _agent.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(_agent.rectTransform, new Vector2(28f, -444f),
                  new Vector2(964f, 108f), new Vector2(0f, 1f));

            PanelRoot.SetActive(false);
        }

        // -------------------------------------------------- util
        static void DestroyOld(Transform canvas, string name)
        {
            var old = canvas.Find(name);
            if (old == null) return;
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }

        static void Place(RectTransform rect, Vector2 pos,
                          Vector2 size, Vector2 anchor)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = anchor;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }

        static Text MakeText(Transform parent, string name,
                             string text, int fontSize, Color color,
                             TextAnchor alignment)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Text));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<Text>();
            t.text = text;
            t.font = Resources.GetBuiltinResource<Font>(
                "LegacyRuntime.ttf");
            t.fontSize = fontSize;
            t.fontStyle = FontStyle.Bold;
            t.alignment = alignment;
            t.color = color;
            t.horizontalOverflow = HorizontalWrapMode.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static Button MakeButton(Transform parent, string name,
                                 string label, int fontSize,
                                 Color color)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            var text = MakeText(go.transform, "Label", label,
                                fontSize, Color.white,
                                TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
            return go.GetComponent<Button>();
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }
    }
}
