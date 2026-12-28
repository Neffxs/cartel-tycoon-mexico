using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// TAHAP 54 UI: tombol DRONE & MEDIA di HUD membuka panel
    /// endgame: drone kargo, kapal selam narco, kampanye
    /// propaganda media, perjanjian suaka anti-ekstradisi,
    /// distribusi sudut jalan, dan kurs inflasi Peso/USD.
    /// </summary>
    public class EndgameUI : MonoBehaviour
    {
        public GameObject EndgameButtonRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public string TitleText => _title != null ? _title.text : "";
        public string SmuggleText =>
            _smuggle != null ? _smuggle.text : "";
        public string MediaAsylumText =>
            _mediaAsylum != null ? _mediaAsylum.text : "";
        public string StreetRateText =>
            _streetRate != null ? _streetRate.text : "";

        Text _title, _smuggle, _mediaAsylum, _streetRate;
        Text _buttonLabel, _droneLabel, _subLabel, _mediaLabel;
        Text _asylumLabel, _streetLabel;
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

        public void Init(Canvas canvas)
        {
            if (canvas == null)
                canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            var system = System();
            if (system != null) system.Init();
            if (_built) { Refresh(); return; }
            _built = true;
            DestroyOld(canvas.transform, "TombolDroneMedia");
            DestroyOld(canvas.transform, "PanelDroneMedia");
            BuildButton(canvas.transform);
            BuildPanel(canvas.transform);
            Refresh();
        }

        static EndgameSmugglingSystem System() =>
            EndgameSmugglingSystem.Instance ??
            FindFirstObjectByType<EndgameSmugglingSystem>();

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

        public void PressEndgameButton()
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

        public void PressDrone() { System()?.LaunchDrone(); Refresh(); }
        public void PressSub() { System()?.LaunchSubmarine(); Refresh(); }
        public void PressMedia() { System()?.LaunchMediaCampaign(); Refresh(); }
        public void PressAsylum() { System()?.SignAsylumTreaty(); Refresh(); }
        public void PressStreet() { System()?.ProcessStreetSales(); Refresh(); }

        public void Refresh()
        {
            var system = System();
            bool en = English;
            var eco = EconomyAndHeatManager.Instance;
            if (_buttonLabel != null)
                _buttonLabel.text =
                    system != null && system.AsylumImmune
                        ? (en ? "🕊 ASYLUM IMMUNE " : "🕊 SUAKA AKTIF ") +
                          Mathf.CeilToInt(system.AsylumImmunityLeft) + "s"
                        : eco != null && eco.TerrorStars >= 5
                        ? (en ? "🚨 5-STAR MANHUNT!" : "🚨 PERBURUAN 5 BINTANG!")
                        : system != null && system.DroneActive
                        ? (en ? "🛸 DRONE FLYING " : "🛸 DRONE TERBANG ") +
                          Mathf.RoundToInt(system.DroneProgress * 100f) + "%"
                        : system != null && system.SubActive
                        ? (en ? "🌊 SUB AT SEA " : "🌊 KAPAL SELAM ") +
                          Mathf.RoundToInt(system.SubProgress * 100f) + "%"
                        : (en ? "🛸 DRONE & MEDIA" : "🛸 DRONE & MEDIA");
            if (system == null) return;
            if (_title != null)
                _title.text = en
                    ? "ENDGAME: DRONES, SUBS & MEDIA"
                    : "ENDGAME: DRONE, SELAM & MEDIA";

            if (_smuggle != null)
                _smuggle.text =
                    (en ? "🛸 Drone pads: " : "🛸 Drone Pad: ") +
                    system.DronePadCount +
                    (en ? " (4 goods/flight)  •  🌊 Hidden coves: "
                        : " (4 barang/terbang)  •  🌊 Cove: ") +
                    system.CoveCount +
                    (en ? " (20 goods/sub voyage)" : " (20 barang/kapal selam)") +
                    "\n" +
                    (en ? "Flights " : "Penerbangan ") +
                    system.DroneFlights + "x ($" +
                    system.DroneRevenue.ToString("N0") +
                    (en ? "), sub voyages " : "), kapal selam ") +
                    system.SubVoyages + "x ($" +
                    system.SubRevenue.ToString("N0") + ")" +
                    (system.DroneActive
                        ? (en ? " — drone en route " : " — drone jalan ") +
                          Mathf.RoundToInt(system.DroneProgress * 100f) + "%"
                        : "") +
                    (system.SubActive
                        ? (en ? " — sub en route " : " — selam jalan ") +
                          Mathf.RoundToInt(system.SubProgress * 100f) + "%"
                        : "");

            if (_droneLabel != null)
                _droneLabel.text = system.DroneActive
                    ? (en ? "🛸 Drone en route " : "🛸 Drone terbang ") +
                      Mathf.RoundToInt(system.DroneProgress * 100f) + "%"
                    : (en ? "🛸 Drone: 4 → $" : "🛸 Drone: 4 barang → $") +
                      Mathf.RoundToInt(EndgameSmugglingSystem.DroneUnits *
                          EndgameSmugglingSystem.DronePayoutPerUnit *
                          system.InflationFactor).ToString("N0");
            if (_subLabel != null)
                _subLabel.text = system.SubActive
                    ? (en ? "🌊 Sub en route " : "🌊 Selam berlayar ") +
                      Mathf.RoundToInt(system.SubProgress * 100f) + "%"
                    : (en ? "🌊 Sub: 20 → $" : "🌊 Selam: 20 barang → $") +
                      Mathf.RoundToInt(EndgameSmugglingSystem.SubUnits *
                          EndgameSmugglingSystem.SubPayoutPerUnit *
                          system.InflationFactor).ToString("N0");
            if (_mediaLabel != null)
                _mediaLabel.text = system.MediaCooldownLeft > 0f
                    ? (en ? "📡 Media cooldown " : "📡 Media cooldown ") +
                      Mathf.CeilToInt(system.MediaCooldownLeft) + "s"
                    : (en ? "📡 Propaganda $" : "📡 Propaganda $") +
                      EndgameSmugglingSystem.MediaCampaignCost.ToString("N0") +
                      (en ? " (Terror -25)" : " (Terror -25)");

            if (_mediaAsylum != null)
                _mediaAsylum.text =
                    (en ? "📡 Media stations: " : "📡 Stasiun media: ") +
                    system.MediaStationCount +
                    (en ? ", campaigns " : ", kampanye ") +
                    system.MediaCampaigns + "x" +
                    (en ? "  •  Terror " : "  •  Terror ") +
                    (eco != null ? eco.TerrorStars : 0) + "★" +
                    "\n" +
                    (system.AsylumImmune
                        ? (en ? "🕊 ASYLUM IMMUNITY " : "🕊 KEKEBALAN SUAKA ") +
                          Mathf.CeilToInt(system.AsylumImmunityLeft) + "s"
                        : system.AsylumTreatySigned
                        ? (en ? "🕊 Asylum treaty SIGNED — blocks extradition at 5★"
                              : "🕊 Perjanjian suaka DITANDATANGANI — blokir ekstradisi di 5★")
                        : (en ? "🕊 No asylum treaty — 5★ means federal manhunt!"
                              : "🕊 Belum ada suaka — 5★ berarti perburuan federal!")) +
                    (en ? "  Activations " : "  Aktivasi ") +
                    system.AsylumActivations + "x.";

            if (_asylumLabel != null)
                _asylumLabel.text = system.AsylumTreatySigned
                    ? (en ? "🕊 Treaty signed ✓" : "🕊 Suaka ditandatangani ✓")
                    : (en ? "🕊 Sign asylum $" : "🕊 Tandatangan suaka $") +
                      EndgameSmugglingSystem.AsylumTreatyCost.ToString("N0");
            if (_streetLabel != null)
                _streetLabel.text =
                    (en ? "🌮 Sell on street now (" : "🌮 Jual jalanan sekarang (") +
                    system.StreetCornerCount +
                    (en ? " corners)" : " sudut)");

            if (_streetRate != null)
                _streetRate.text =
                    (en ? "🌮 Street corners: " : "🌮 Sudut jalan: ") +
                    system.StreetCornerCount +
                    (en ? ", sold " : ", terjual ") +
                    system.StreetUnitsSold +
                    (en ? " units ($" : " unit ($") +
                    system.StreetRevenue.ToString("N0") + ")" +
                    "\n" +
                    (en ? "💱 Peso/USD rate " : "💱 Kurs Peso/USD ") +
                    system.PesoRate.ToString("F2") +
                    (system.PesoRate > system.PreviousPesoRate ? " ▲"
                     : system.PesoRate < system.PreviousPesoRate ? " ▼" : " =") +
                    (en ? " — payout factor x" : " — faktor pembayaran x") +
                    system.InflationFactor.ToString("F2") +
                    (en ? ", shifts " : ", pergeseran ") +
                    system.RateShifts + "x." +
                    "\n" + system.LastMessage;
        }

        void BuildButton(Transform canvas)
        {
            var button = MakeButton(canvas, "TombolDroneMedia",
                "🛸 DRONE & MEDIA", 20,
                new Color(0.14f, 0.34f, 0.44f, 0.97f));
            EndgameButtonRoot = button.gameObject;
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            // Di bawah tombol BENCANA & VASSAL (kanan-atas,
            // kiri kolom RISET), tidak menimpa tombol lama.
            rect.anchoredPosition = new Vector2(-250f, -146f);
            rect.sizeDelta = new Vector2(205f, 56f);
            _buttonLabel = button.GetComponentInChildren<Text>();
            button.onClick.AddListener(PressEndgameButton);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelDroneMedia",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            var rect = PanelRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 70f);
            rect.sizeDelta = new Vector2(1020f, 560f);
            PanelRoot.GetComponent<Image>().color =
                new Color(0.07f, 0.14f, 0.19f, 0.97f);

            _title = MakeText(PanelRoot.transform, "Judul", "",
                30, new Color(0.55f, 0.92f, 1f),
                TextAnchor.MiddleLeft);
            Place(_title.rectTransform, new Vector2(28f, -16f),
                  new Vector2(880f, 50f), new Vector2(0f, 1f));

            var close = MakeButton(PanelRoot.transform, "Tutup",
                "✕", 28, new Color(0.55f, 0.20f, 0.16f, 0.98f));
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(-20f, -14f), new Vector2(64f, 52f),
                  new Vector2(1f, 1f));
            close.onClick.AddListener(ClosePanel);

            _smuggle = MakeText(PanelRoot.transform, "Selundup", "",
                21, new Color(0.85f, 0.97f, 1f),
                TextAnchor.UpperLeft);
            _smuggle.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(_smuggle.rectTransform, new Vector2(28f, -74f),
                  new Vector2(964f, 66f), new Vector2(0f, 1f));

            var drone = MakeButton(PanelRoot.transform,
                "LuncurkanDrone", "", 17,
                new Color(0.72f, 0.38f, 0.08f, 0.98f));
            Place(drone.GetComponent<RectTransform>(),
                  new Vector2(28f, -146f),
                  new Vector2(312f, 60f), new Vector2(0f, 1f));
            _droneLabel = drone.GetComponentInChildren<Text>();
            drone.onClick.AddListener(PressDrone);

            var sub = MakeButton(PanelRoot.transform,
                "LuncurkanSelam", "", 17,
                new Color(0.08f, 0.32f, 0.44f, 0.98f));
            Place(sub.GetComponent<RectTransform>(),
                  new Vector2(356f, -146f),
                  new Vector2(312f, 60f), new Vector2(0f, 1f));
            _subLabel = sub.GetComponentInChildren<Text>();
            sub.onClick.AddListener(PressSub);

            var media = MakeButton(PanelRoot.transform,
                "KampanyeMedia", "", 17,
                new Color(0.58f, 0.16f, 0.46f, 0.98f));
            Place(media.GetComponent<RectTransform>(),
                  new Vector2(684f, -146f),
                  new Vector2(308f, 60f), new Vector2(0f, 1f));
            _mediaLabel = media.GetComponentInChildren<Text>();
            media.onClick.AddListener(PressMedia);

            _mediaAsylum = MakeText(PanelRoot.transform,
                "MediaSuaka", "", 21,
                new Color(1f, 0.88f, 0.95f), TextAnchor.UpperLeft);
            _mediaAsylum.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(_mediaAsylum.rectTransform,
                  new Vector2(28f, -218f),
                  new Vector2(964f, 66f), new Vector2(0f, 1f));

            var asylum = MakeButton(PanelRoot.transform,
                "TandaSuaka", "", 19,
                new Color(0.30f, 0.44f, 0.22f, 0.98f));
            Place(asylum.GetComponent<RectTransform>(),
                  new Vector2(28f, -290f),
                  new Vector2(476f, 60f), new Vector2(0f, 1f));
            _asylumLabel = asylum.GetComponentInChildren<Text>();
            asylum.onClick.AddListener(PressAsylum);

            var street = MakeButton(PanelRoot.transform,
                "JualJalanan", "", 19,
                new Color(0.62f, 0.42f, 0.10f, 0.98f));
            Place(street.GetComponent<RectTransform>(),
                  new Vector2(516f, -290f),
                  new Vector2(476f, 60f), new Vector2(0f, 1f));
            _streetLabel = street.GetComponentInChildren<Text>();
            street.onClick.AddListener(PressStreet);

            _streetRate = MakeText(PanelRoot.transform,
                "JalananKurs", "", 21,
                new Color(0.92f, 1f, 0.85f), TextAnchor.UpperLeft);
            _streetRate.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(_streetRate.rectTransform,
                  new Vector2(28f, -364f),
                  new Vector2(964f, 180f), new Vector2(0f, 1f));

            PanelRoot.SetActive(false);
        }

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
