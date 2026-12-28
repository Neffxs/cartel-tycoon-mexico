using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// TAHAP 53 UI: tombol BENCANA &amp; VASSAL di HUD membuka
    /// panel bencana alam (kebakaran/kekeringan + pos pemadam
    /// &amp; menara air), moral pekerja (gaji, bonus, risiko
    /// mogok), kontrak kereta barang, dan geng vassal
    /// (rekrut + tagih upeti mingguan). Chrome mengikuti
    /// bahasa Tahap 45.
    /// </summary>
    public class DisasterMoraleUI : MonoBehaviour
    {
        public GameObject DisasterButtonRoot { get; private set; }
        public GameObject PanelRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public string TitleText => _title != null ? _title.text : "";
        public string DisasterText =>
            _disaster != null ? _disaster.text : "";
        public string MoraleText =>
            _morale != null ? _morale.text : "";
        public string TrainVassalText =>
            _trainVassal != null ? _trainVassal.text : "";

        Text _title;
        Text _disaster;
        Text _morale;
        Text _trainVassal;
        Text _buttonLabel;
        Text _wageLabel;
        Text _bonusLabel;
        Text _trainLabel;
        Text _vassalLabel;
        Text _tributeLabel;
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
            DestroyOld(canvas.transform, "TombolBencanaVassal");
            DestroyOld(canvas.transform, "PanelBencanaVassal");
            BuildButton(canvas.transform);
            BuildPanel(canvas.transform);
            Refresh();
        }

        static DisasterMoraleVassalSystem System() =>
            DisasterMoraleVassalSystem.Instance ??
            FindFirstObjectByType<DisasterMoraleVassalSystem>();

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
        public void PressDisasterButton()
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

        public void PressPayWages()
        {
            var system = System();
            if (system == null) return;
            system.PayWagesNow();
            Refresh();
        }

        public void PressBonus()
        {
            var system = System();
            if (system == null) return;
            system.PayBonus();
            Refresh();
        }

        public void PressTrainContract()
        {
            var system = System();
            if (system == null) return;
            system.SignTrainContract();
            Refresh();
        }

        public void PressRecruitVassal()
        {
            var system = System();
            if (system == null) return;
            system.RecruitVassal();
            Refresh();
        }

        public void PressCollectTribute()
        {
            var system = System();
            if (system == null) return;
            system.CollectTribute();
            Refresh();
        }

        public void Refresh()
        {
            var system = System();
            bool en = English;
            if (_buttonLabel != null)
                _buttonLabel.text =
                    system != null && system.StrikeActive
                        ? (en ? "✊ STRIKE! MORALE "
                              : "✊ MOGOK! MORAL ") +
                          Mathf.RoundToInt(system.Morale)
                        : system != null && system.FireActive
                        ? (en ? "🔥 FIRE: " : "🔥 KEBAKARAN: ") +
                          system.FireTargetName
                        : system != null && system.DroughtActive
                        ? (en ? "☀ DROUGHT " : "☀ KEKERINGAN ") +
                          Mathf.CeilToInt(
                              system.DroughtSecondsLeft) + "s"
                        : system != null && system.TributeDue
                        ? (en ? "👑 TRIBUTE DUE $"
                              : "👑 UPETI JATUH TEMPO $") +
                          system.TributeAmount.ToString("N0")
                        : (en ? "🚒 DISASTER & VASSAL"
                              : "🚒 BENCANA & VASSAL");
            if (system == null) return;
            if (_title != null)
                _title.text = en
                    ? "DISASTERS, MORALE & VASSALS"
                    : "BENCANA, MORAL & VASSAL";

            if (_disaster != null)
                _disaster.text =
                    (en ? "🚒 Fire stations: "
                        : "🚒 Pos pemadam: ") +
                    system.FireStationCount +
                    (en ? " (radius 70 contains factory fires)"
                        : " (radius 70 memadamkan kebakaran " +
                          "pabrik)") +
                    "  •  " +
                    (en ? "💧 Water towers: "
                        : "💧 Menara air: ") +
                    system.WaterTowerCount +
                    (en ? " (radius 70 irrigates farms in drought)"
                        : " (radius 70 mengairi farm saat " +
                          "kekeringan)") +
                    "\n" +
                    (system.FireActive
                        ? (en ? "🔥 FIRE at " : "🔥 KEBAKARAN di ") +
                          system.FireTargetName +
                          (system.FireContained
                              ? en ? " — firefighters containing it!"
                                   : " — sedang dipadamkan!"
                              : en ? " — NO fire station in range!"
                                   : " — TIDAK ada pos pemadam!")
                        : system.DroughtActive
                        ? (en ? "☀ DROUGHT " : "☀ KEKERINGAN ") +
                          Mathf.CeilToInt(
                              system.DroughtSecondsLeft) +
                          (en ? "s — unprotected farms at 35% speed."
                              : " dtk — farm tanpa menara air " +
                                "kecepatan 35%.")
                        : en ? "No active disaster. Fires & " +
                               "droughts strike periodically."
                             : "Tidak ada bencana aktif. Kebakaran " +
                               "& kekeringan datang berkala.") +
                    (en ? "  Fires " : "  Kebakaran ") +
                    system.FiresContained + "/" + system.FiresSeen +
                    (en ? " contained, droughts "
                        : " tertangani, kekeringan ") +
                    system.DroughtsSeen + "x.";

            if (_wageLabel != null)
                _wageLabel.text = system.WageArrears > 0
                    ? (en ? "💵 Pay overdue wages $"
                          : "💵 Bayar gaji tertunda $") +
                      system.WageArrears.ToString("N0")
                    : (en ? "💵 Pay wages now $"
                          : "💵 Bayar gaji sekarang $") +
                      system.DailyWageBill.ToString("N0");
            if (_bonusLabel != null)
                _bonusLabel.text = en
                    ? "🎁 Worker bonus $" +
                      DisasterMoraleVassalSystem.BonusCost
                          .ToString("N0") + " (morale +12)"
                    : "🎁 Bonus pekerja $" +
                      DisasterMoraleVassalSystem.BonusCost
                          .ToString("N0") + " (moral +12)";

            if (_morale != null)
                _morale.text =
                    (en ? "👷 Workforce morale "
                        : "👷 Moral pekerja ") +
                    Mathf.RoundToInt(system.Morale) + "/100" +
                    (system.StrikeActive
                        ? en ? " — ✊ ON STRIKE, production halted!"
                             : " — ✊ MOGOK, produksi berhenti!"
                        : system.Morale >= 80f
                        ? en ? " — production +15%"
                             : " — produksi +15%"
                        : system.Morale < 55f
                        ? en ? " — production -15%, strike risk!"
                             : " — produksi -15%, risiko mogok!"
                        : en ? " — production normal"
                             : " — produksi normal") +
                    "\n" + system.WorkerCount +
                    (en ? " workers, daily wages $"
                        : " pekerja, gaji harian $") +
                    system.DailyWageBill.ToString("N0") +
                    (en ? " due in " : " jatuh tempo ") +
                    Mathf.CeilToInt(system.WageSecondsLeft) +
                    (en ? "s, delayed " : " dtk, tertunda ") +
                    system.WagesDelayed + "x" +
                    (system.WageArrears > 0
                        ? (en ? ", arrears $" : ", tunggakan $") +
                          system.WageArrears.ToString("N0")
                        : "") +
                    (en ? ", strikes " : ", mogok ") +
                    system.StrikesSeen + "x.";

            if (_trainLabel != null)
                _trainLabel.text = system.TrainActive
                    ? (en ? "🚂 Train en route " : "🚂 Kereta jalan ") +
                      Mathf.RoundToInt(
                          system.TrainProgress * 100f) + "%"
                    : (en ? "🚂 Freight: " +
                           DisasterMoraleVassalSystem.TrainUnits +
                           " → $"
                          : "🚂 Kereta: " +
                           DisasterMoraleVassalSystem.TrainUnits +
                           " barang → $") +
                      (DisasterMoraleVassalSystem.TrainUnits *
                       DisasterMoraleVassalSystem
                           .TrainPayoutPerUnit).ToString("N0");
            int vassalCost = system.VassalRecruitCost;
            if (_vassalLabel != null)
                _vassalLabel.text = vassalCost < 0
                    ? (en ? "👑 Vassals MAX" : "👑 Vassal MAKS")
                    : (en ? "👑 Recruit vassal gang $"
                          : "👑 Rekrut geng vassal $") +
                      vassalCost.ToString("N0");
            if (_tributeLabel != null)
                _tributeLabel.text = system.TributeDue
                    ? (en ? "👑 Collect tribute $"
                          : "👑 Tagih upeti $") +
                      system.TributeAmount.ToString("N0")
                    : (en ? "👑 Tribute in " : "👑 Upeti ") +
                      (system.VassalCount > 0
                          ? Mathf.CeilToInt(
                                system.TributeSecondsLeft) +
                            (en ? "s" : " dtk lagi")
                          : en ? "— no vassals" : "— belum ada");

            if (_trainVassal != null)
            {
                string vassals = "";
                foreach (int r in system.VassalRegions)
                    vassals += (vassals.Length > 0 ? ", " : "") +
                               system.VassalRegionName(r);
                _trainVassal.text =
                    (en ? "🚂 Freight stations: "
                        : "🚂 Stasiun kereta: ") +
                    system.FreightStationCount +
                    (en ? ", contracts " : ", kontrak ") +
                    system.TrainContracts + "x (" +
                    system.TrainUnitsShipped +
                    (en ? " units, $" : " unit, $") +
                    system.TrainRevenue.ToString("N0") + ")" +
                    "\n" +
                    (en ? "👑 Vassal gangs " : "👑 Geng vassal ") +
                    system.VassalCount + "/" +
                    DisasterMoraleVassalSystem.MaxVassals +
                    (vassals.Length > 0 ? ": " + vassals : "") +
                    (en ? " — weekly tribute $"
                        : " — upeti mingguan $") +
                    system.TributeAmount.ToString("N0") +
                    (en ? ", collected $" : ", terkumpul $") +
                    system.TotalTributeCollected.ToString("N0") +
                    " (" + system.TributesCollected + "x)" +
                    "\n" + system.LastMessage;
            }
        }

        // -------------------------------------------------- bangun UI
        void BuildButton(Transform canvas)
        {
            var button = MakeButton(canvas, "TombolBencanaVassal",
                "🚒 BENCANA & VASSAL", 20,
                new Color(0.58f, 0.26f, 0.10f, 0.97f));
            DisasterButtonRoot = button.gameObject;
            var rect = button.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            // Kolom kanan sudah penuh (RISET..SAFE HOUSE);
            // tombol ini di area bebas kanan-atas, kiri RISET
            // dan di bawah MODE FOTO, agar tidak menimpa
            // tombol SUAP/SIMPAN yang sudah jalan.
            rect.anchoredPosition = new Vector2(-250f, -84f);
            rect.sizeDelta = new Vector2(205f, 56f);
            _buttonLabel = button.GetComponentInChildren<Text>();
            button.onClick.AddListener(PressDisasterButton);
        }

        void BuildPanel(Transform canvas)
        {
            PanelRoot = new GameObject("PanelBencanaVassal",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            var rect = PanelRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax =
                new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 70f);
            rect.sizeDelta = new Vector2(1020f, 560f);
            PanelRoot.GetComponent<Image>().color =
                new Color(0.16f, 0.11f, 0.08f, 0.97f);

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

            _disaster = MakeText(PanelRoot.transform, "Bencana", "",
                21, new Color(1f, 0.90f, 0.78f),
                TextAnchor.UpperLeft);
            _disaster.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(_disaster.rectTransform, new Vector2(28f, -74f),
                  new Vector2(964f, 92f), new Vector2(0f, 1f));

            var wage = MakeButton(PanelRoot.transform,
                "BayarGaji", "", 20,
                new Color(0.16f, 0.42f, 0.30f, 0.98f));
            Place(wage.GetComponent<RectTransform>(),
                  new Vector2(28f, -172f),
                  new Vector2(476f, 56f), new Vector2(0f, 1f));
            _wageLabel = wage.GetComponentInChildren<Text>();
            wage.onClick.AddListener(PressPayWages);

            var bonus = MakeButton(PanelRoot.transform,
                "BonusPekerja", "", 20,
                new Color(0.55f, 0.36f, 0.12f, 0.98f));
            Place(bonus.GetComponent<RectTransform>(),
                  new Vector2(516f, -172f),
                  new Vector2(476f, 56f), new Vector2(0f, 1f));
            _bonusLabel = bonus.GetComponentInChildren<Text>();
            bonus.onClick.AddListener(PressBonus);

            _morale = MakeText(PanelRoot.transform, "Moral", "",
                21, new Color(0.82f, 0.97f, 0.82f),
                TextAnchor.UpperLeft);
            _morale.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(_morale.rectTransform, new Vector2(28f, -238f),
                  new Vector2(964f, 66f), new Vector2(0f, 1f));

            var train = MakeButton(PanelRoot.transform,
                "KontrakKereta", "", 19,
                new Color(0.14f, 0.30f, 0.52f, 0.98f));
            Place(train.GetComponent<RectTransform>(),
                  new Vector2(28f, -312f),
                  new Vector2(312f, 60f), new Vector2(0f, 1f));
            _trainLabel = train.GetComponentInChildren<Text>();
            train.onClick.AddListener(PressTrainContract);

            var vassal = MakeButton(PanelRoot.transform,
                "RekrutVassal", "", 19,
                new Color(0.42f, 0.18f, 0.30f, 0.98f));
            Place(vassal.GetComponent<RectTransform>(),
                  new Vector2(356f, -312f),
                  new Vector2(312f, 60f), new Vector2(0f, 1f));
            _vassalLabel = vassal.GetComponentInChildren<Text>();
            vassal.onClick.AddListener(PressRecruitVassal);

            var tribute = MakeButton(PanelRoot.transform,
                "TagihUpeti", "", 19,
                new Color(0.36f, 0.22f, 0.42f, 0.98f));
            Place(tribute.GetComponent<RectTransform>(),
                  new Vector2(684f, -312f),
                  new Vector2(308f, 60f), new Vector2(0f, 1f));
            _tributeLabel = tribute.GetComponentInChildren<Text>();
            tribute.onClick.AddListener(PressCollectTribute);

            _trainVassal = MakeText(PanelRoot.transform,
                "KeretaVassal", "", 21,
                new Color(0.92f, 0.88f, 1f), TextAnchor.UpperLeft);
            _trainVassal.horizontalOverflow =
                HorizontalWrapMode.Wrap;
            Place(_trainVassal.rectTransform,
                  new Vector2(28f, -384f),
                  new Vector2(964f, 168f), new Vector2(0f, 1f));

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
