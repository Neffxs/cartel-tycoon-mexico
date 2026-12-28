using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// Tahap 44: panel Misi Harian &amp; Hadiah Login
    /// Beruntun. Tombol MISI HARIAN di kolom ketiga
    /// (label menunjukkan jumlah hadiah siap klaim).
    /// Panel menampilkan tanggal, streak login + 7 hadiah
    /// siklusnya, 3 misi hari ini dengan progres dan
    /// tombol KLAIM per misi, serta tombol klaim hadiah
    /// login. Semua hadiah nyata lewat DailyQuestManager
    /// (CleanCash / XP letnan).
    /// </summary>
    public class DailyQuestUI : MonoBehaviour
    {
        public GameObject PanelRoot { get; private set; }
        public GameObject ToggleRoot { get; private set; }
        public bool IsPanelOpen =>
            PanelRoot != null && PanelRoot.activeSelf;
        public string TitleText => _title != null ? _title.text : "";
        public string BodyText => _body != null ? _body.text : "";

        Text _title;
        Text _body;
        Text _toggleLabel;
        Text _loginLabel;
        Image _loginImage;
        readonly Text[] _questLabels = new Text[3];
        readonly Image[] _questImages = new Image[3];
        bool _initialized;

        void Awake() => Init(null);

        void Start() => Init(null);

        /// <summary>Bangun UI (idempoten; perekam manual).</summary>
        public void Init(Canvas canvas)
        {
            if (canvas == null)
                canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            var manager = DailyQuestManager.Instance;
            if (manager == null)
                manager = FindFirstObjectByType<DailyQuestManager>();
            if (manager != null)
            {
                manager.Init();
                manager.OnDailyChanged -= Refresh;
                manager.OnDailyChanged += Refresh;
            }
            if (_initialized) { Refresh(); return; }
            _initialized = true;
            BuildToggle(canvas.transform);
            BuildPanel(canvas.transform);
            PanelRoot.SetActive(false);
            Refresh();
        }

        void OnDestroy()
        {
            var manager = DailyQuestManager.Instance;
            if (manager != null)
                manager.OnDailyChanged -= Refresh;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        public void Tick(float deltaTime)
        {
            if (IsPanelOpen) Refresh();
        }

        public void PressToggle()
        {
            if (PanelRoot == null) return;
            PanelRoot.SetActive(!PanelRoot.activeSelf);
            Refresh();
        }

        public void OpenPanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(true);
            Refresh();
        }

        public void ClosePanel()
        {
            if (PanelRoot != null) PanelRoot.SetActive(false);
        }

        /// <summary>Tombol KLAIM misi ke-index.</summary>
        public string PressClaimQuest(int index)
        {
            var manager = DailyQuestManager.Instance;
            if (manager == null) return "";
            string granted = manager.ClaimQuest(index);
            Refresh();
            return granted;
        }

        /// <summary>Tombol KLAIM hadiah login beruntun.</summary>
        public int PressClaimLogin()
        {
            var manager = DailyQuestManager.Instance;
            if (manager == null) return 0;
            int amount = manager.ClaimLoginReward();
            Refresh();
            return amount;
        }

        public void Refresh()
        {
            var manager = DailyQuestManager.Instance;
            if (_toggleLabel != null)
                _toggleLabel.text = manager != null &&
                                    manager.ClaimableCount > 0
                    ? "MISI (" + manager.ClaimableCount + ")"
                    : "MISI HARIAN";
            if (_title == null || _body == null) return;
            if (manager == null)
            {
                _title.text = "MISI HARIAN";
                _body.text = "Sistem misi harian belum siap.";
                return;
            }
            _title.text = "MISI HARIAN — " + manager.QuestDate;
            string cycle = "";
            for (int i = 0; i < DailyQuestManager.LoginRewards.Length; i++)
            {
                bool today = manager.LoginStreak > 0 &&
                    (manager.LoginStreak - 1) %
                    DailyQuestManager.LoginRewards.Length == i;
                cycle += (today ? "[" : "") + "H" + (i + 1) + " $" +
                         DailyQuestManager.LoginRewards[i]
                             .ToString("N0") +
                         (today ? "]" : "") +
                         (i < 6 ? "  " : "");
            }
            string quests = "";
            for (int i = 0; i < manager.Quests.Count; i++)
            {
                var q = manager.Quests[i];
                string status = q.claimed ? "SUDAH DIKLAIM" :
                                q.CanClaim ? "SELESAI — siap klaim!" :
                                "berjalan";
                quests += (i + 1) + ". " +
                          DailyQuestManager.TitleOf(q) + "\n" +
                          "    Progres " +
                          q.progress.ToString("N0") + "/" +
                          q.target.ToString("N0") + "  •  Hadiah " +
                          DailyQuestManager.RewardText(q) +
                          "  •  " + status + "\n";
            }
            _body.text =
                "Login beruntun: hari ke-" + manager.LoginStreak +
                " (terbaik " + manager.BestStreak + " hari)\n" +
                cycle + "\n" +
                (manager.CanClaimLogin
                    ? "Hadiah login hari ini $" +
                      manager.LoginRewardToday.ToString("N0") +
                      " menunggu klaim!"
                    : "Hadiah login hari ini sudah diklaim. " +
                      "Kembali besok untuk streak berikutnya!") +
                "\n\n3 MISI HARI INI (reset tengah malam):\n" +
                quests +
                "\nTotal diklaim: " + manager.TotalQuestsClaimed +
                " misi, " + manager.TotalLoginRewardsClaimed +
                " hadiah login ($" +
                manager.TotalRewardCash.ToString("N0") + " + " +
                manager.TotalRewardXp + " XP)" +
                (string.IsNullOrEmpty(manager.LastMessage)
                    ? "" : "\n" + manager.LastMessage);
            if (_loginLabel != null)
                _loginLabel.text = manager.CanClaimLogin
                    ? "KLAIM LOGIN $" +
                      manager.LoginRewardToday.ToString("N0")
                    : "LOGIN SUDAH DIKLAIM";
            if (_loginImage != null)
                _loginImage.color = manager.CanClaimLogin
                    ? new Color(0.55f, 0.38f, 0.05f, 1f)
                    : new Color(0.30f, 0.30f, 0.32f, 1f);
            for (int i = 0; i < _questLabels.Length; i++)
            {
                bool can = i < manager.Quests.Count &&
                           manager.Quests[i].CanClaim;
                bool claimed = i < manager.Quests.Count &&
                               manager.Quests[i].claimed;
                if (_questLabels[i] != null)
                    _questLabels[i].text = claimed ? "DIKLAIM" :
                                           can ? "KLAIM" :
                                                 "BELUM SELESAI";
                if (_questImages[i] != null)
                    _questImages[i].color = can
                        ? new Color(0.10f, 0.48f, 0.22f, 1f)
                        : new Color(0.30f, 0.30f, 0.32f, 1f);
            }
        }

        // ------------------------------------------------------ UI
        void BuildToggle(Transform canvas)
        {
            var old = canvas.Find("TombolMisiHarian");
            if (old != null) DestroyImmediate(old.gameObject);
            ToggleRoot = new GameObject("TombolMisiHarian",
                typeof(RectTransform), typeof(Image), typeof(Button));
            ToggleRoot.transform.SetParent(canvas, false);
            // Kolom ketiga baris HALL (baris atas dipakai
            // tombol kecepatan waktu Tahap 31).
            Place(ToggleRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(324f, 484f),
                  new Vector2(150f, 52f));
            ToggleRoot.GetComponent<Image>().color =
                new Color(0.45f, 0.28f, 0.06f, 0.95f); // emas misi
            ToggleRoot.GetComponent<Button>().onClick
                .AddListener(PressToggle);
            _toggleLabel = MakeText(ToggleRoot.transform,
                "LabelMisiHarian", "MISI HARIAN", 13, Color.white,
                TextAnchor.MiddleCenter);
            Stretch(_toggleLabel.rectTransform);
        }

        void BuildPanel(Transform canvas)
        {
            var old = canvas.Find("PanelMisiHarian");
            if (old != null) DestroyImmediate(old.gameObject);
            PanelRoot = new GameObject("PanelMisiHarian",
                typeof(RectTransform), typeof(Image));
            PanelRoot.transform.SetParent(canvas, false);
            Place(PanelRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                  new Vector2(90f, 10f), new Vector2(800f, 580f));
            PanelRoot.GetComponent<Image>().color =
                new Color(0.09f, 0.07f, 0.03f, 0.97f);
            var root = PanelRoot.transform;

            _title = MakeText(root, "JudulMisiHarian",
                "MISI HARIAN", 26,
                new Color(0.98f, 0.80f, 0.35f),
                TextAnchor.MiddleLeft);
            Place(_title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(28f, -22f),
                  new Vector2(744f, 40f));

            _body = MakeText(root, "IsiMisiHarian", "", 18,
                new Color(0.96f, 0.94f, 0.88f),
                TextAnchor.UpperLeft);
            _body.fontStyle = FontStyle.Normal;
            Place(_body.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(28f, -76f),
                  new Vector2(744f, 360f));

            // Tombol klaim login + 3 tombol klaim misi + tutup.
            var login = MakeButton(root, "TombolKlaimLogin",
                new Vector2(-225f, 96f), new Vector2(330f, 56f),
                () => PressClaimLogin(), out _loginLabel,
                out _loginImage);
            login.SetActive(true);
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                MakeButton(root, "TombolKlaimMisi" + (i + 1),
                    new Vector2(-260f + i * 260f, 28f),
                    new Vector2(240f, 56f),
                    () => PressClaimQuest(index),
                    out _questLabels[i], out _questImages[i]);
            }
            var close = MakeButton(root, "TombolTutupMisi",
                new Vector2(225f, 96f), new Vector2(330f, 56f),
                ClosePanel, out Text closeLabel, out Image closeImage);
            closeLabel.text = "TUTUP";
            closeImage.color = new Color(0.42f, 0.16f, 0.13f, 1f);
        }

        GameObject MakeButton(Transform root, string name,
                              Vector2 pos, Vector2 size,
                              UnityEngine.Events.UnityAction action,
                              out Text label, out Image image)
        {
            var go = new GameObject(name, typeof(RectTransform),
                typeof(Image), typeof(Button));
            go.transform.SetParent(root, false);
            Place(go.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  pos, size);
            image = go.GetComponent<Image>();
            go.GetComponent<Button>().onClick.AddListener(action);
            label = MakeText(go.transform, "Label" + name, "",
                18, Color.white, TextAnchor.MiddleCenter);
            Stretch(label.rectTransform);
            return go;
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

        static Text MakeText(Transform parent, string name,
                             string content, int fontSize,
                             Color color, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>(
                "LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.alignment = anchor;
            text.text = content;
            text.raycastTarget = false;
            return text;
        }
    }
}
