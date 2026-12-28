using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 16: tracker objektif cerita di kiri atas HUD (ketuk:
    /// buka dialog tertunda / daftar bab), popup dialog karakter di
    /// bawah layar (potret prosedural, nama + jabatan, teks
    /// typewriter, tombol LANJUT, tombol pilihan bercabang), dan
    /// modal daftar 5 bab / 15 misi beserta status + pilihan yang
    /// pernah diambil. UI dibangun dari kode seperti UI tahap lain;
    /// semua keadaan dibaca dari StoryCampaignManager.
    /// </summary>
    public class StoryDialogueUI : MonoBehaviour
    {
        const float TypewriterCharsPerSecond = 65f;

        public GameObject TrackerRoot { get; private set; }
        public GameObject DialogueRoot { get; private set; }
        public GameObject ModalRoot { get; private set; }
        public bool IsDialogueVisible =>
            DialogueRoot != null && DialogueRoot.activeSelf;
        public bool IsModalOpen =>
            ModalRoot != null && ModalRoot.activeSelf;
        public string DisplayedText =>
            _bodyText != null ? _bodyText.text : "";
        public bool IsTyping => _fullText != null &&
                                _shownChars < _fullText.Length;

        StoryCampaignManager _story;
        Text _trackerTitle, _trackerObjective, _trackerProgress;
        Text _dialogueHeader, _speakerName, _speakerRole, _bodyText;
        Image _portrait;
        Button _nextButton;
        readonly Button[] _choiceButtons = new Button[2];
        readonly Text[] _choiceTexts = new Text[2];
        Text _modalBody;
        bool _built;
        bool _hiddenByPlayer;
        string _fullText = "";
        float _shownChars;
        StoryCampaignManager.DialogueLine _shownLine;
        int _shownMission = -1;
        StoryCampaignManager.Stage _shownStage;
        float _refreshTimer;

        static readonly Dictionary<string, Sprite> Portraits =
            new Dictionary<string, Sprite>();

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _story = StoryCampaignManager.Instance;
            if (_story == null)
            {
                _story = FindFirstObjectByType<StoryCampaignManager>();
                if (_story != null) _story.Init();
            }
            if (_built) { Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "TrackerCerita");
            DestroyOld(canvas.transform, "DialogCerita");
            DestroyOld(canvas.transform, "ModalCerita");
            BuildTracker(canvas.transform);
            BuildDialogue(canvas.transform);
            BuildModal(canvas.transform);
            if (_story != null) _story.OnStoryChanged += Refresh;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null) eco.OnEconomyChanged += RefreshTracker;
            ModalRoot.SetActive(false);
            Refresh();
        }

        void OnDestroy()
        {
            if (_story != null) _story.OnStoryChanged -= Refresh;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null) eco.OnEconomyChanged -= RefreshTracker;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Typewriter + segarkan tracker (perekam manual).</summary>
        public void Tick(float deltaTime)
        {
            if (IsTyping && IsDialogueVisible)
            {
                _shownChars += TypewriterCharsPerSecond * deltaTime;
                ApplyTypewriter();
            }
            _refreshTimer += deltaTime;
            if (_refreshTimer >= 0.5f)
            {
                _refreshTimer = 0f;
                RefreshTracker();
            }
        }

        // ------------------------------------------------------ interaksi
        public void ShowDialogue()
        {
            _hiddenByPlayer = false;
            Refresh();
        }

        public void HideDialogue()
        {
            _hiddenByPlayer = true;
            if (DialogueRoot != null) DialogueRoot.SetActive(false);
            RefreshTracker();
        }

        /// <summary>Ketuk LANJUT: lengkapi typewriter / baris berikut.</summary>
        public void PressNext()
        {
            if (_story == null) return;
            if (IsTyping)
            {
                _shownChars = _fullText.Length;
                ApplyTypewriter();
                return;
            }
            _story.AdvanceDialogue();
            Refresh();
        }

        public void PressChoice(int optionIndex)
        {
            if (_story == null) return;
            if (_story.ChooseOption(optionIndex)) Refresh();
        }

        public void OpenChapterModal()
        {
            RefreshModal();
            if (ModalRoot != null) ModalRoot.SetActive(true);
        }

        public void CloseChapterModal()
        {
            if (ModalRoot != null) ModalRoot.SetActive(false);
        }

        void OnTrackerClicked()
        {
            if (_story != null && _story.HasPendingDialogue &&
                !IsDialogueVisible)
                ShowDialogue();
            else OpenChapterModal();
        }

        // ------------------------------------------------------ refresh
        public void Refresh()
        {
            if (!_built || _story == null) return;
            RefreshTracker();
            bool pending = _story.HasPendingDialogue;
            if (!pending) _hiddenByPlayer = false;
            DialogueRoot.SetActive(pending && !_hiddenByPlayer);
            if (pending) RefreshDialogue();
            if (IsModalOpen) RefreshModal();
        }

        void RefreshTracker()
        {
            if (!_built || _story == null) return;
            var m = _story.CurrentMission;
            if (m == null)
            {
                _trackerTitle.text = "CERITA SELESAI — IMPERIO BERDIRI";
                _trackerObjective.text =
                    "Semua 15 misi kampanye tuntas. Ketuk untuk daftar bab.";
                _trackerProgress.text = _story.LastEventText;
                return;
            }
            _trackerTitle.text =
                "BAB " + (m.chapter + 1) + "  •  MISI " +
                (_story.MissionIndex + 1) + "/15: " + m.title;
            _trackerObjective.text = m.objectiveText;
            string progress = "Progres " + _story.ObjectiveProgress +
                              "/" + _story.ObjectiveTarget +
                              "  •  Hadiah $" +
                              m.rewardClean.ToString("N0");
            if (_story.HasPendingDialogue && !IsDialogueVisible)
                progress += "  •  [!] Ketuk: dialog cerita";
            else if (_story.TruceSecondsLeft > 0f)
                progress += "  •  Gencatan " +
                            Mathf.CeilToInt(_story.TruceSecondsLeft) + " dtk";
            _trackerProgress.text = progress;
        }

        void RefreshDialogue()
        {
            var m = _story.CurrentMission;
            _dialogueHeader.text = m != null
                ? StoryCampaignManager.ChapterTitles[m.chapter] +
                  "  •  Misi " + (_story.MissionIndex + 1) + "/15: " +
                  m.title
                : "Cerita";
            bool choice = _story.IsShowingChoice;
            _speakerName.gameObject.SetActive(!choice);
            _speakerRole.gameObject.SetActive(!choice);
            Place(_bodyText.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f),
                  choice ? new Vector2(190f, -38f)
                         : new Vector2(190f, -96f),
                  choice ? new Vector2(820f, 52f)
                         : new Vector2(640f, 84f));
            _nextButton.gameObject.SetActive(!choice);
            for (int i = 0; i < 2; i++)
                _choiceButtons[i].gameObject.SetActive(choice);
            if (choice && m != null && m.choices != null)
            {
                var lastSpeaker = m.outro != null && m.outro.Length > 0
                    ? StoryCampaignManager.GetCharacter(
                          m.outro[m.outro.Length - 1].speakerId)
                    : StoryCampaignManager.Characters[0];
                SetSpeaker(lastSpeaker);
                SetFullText(m.choicePrompt);
                for (int i = 0; i < 2; i++)
                {
                    var option = m.choices[i];
                    _choiceTexts[i].text = option.label + "  —  " +
                                           option.effectText;
                    _choiceButtons[i].interactable =
                        _story.CanAfford(option);
                }
                return;
            }
            var line = _story.CurrentLine;
            if (line == null) return;
            SetSpeaker(StoryCampaignManager.GetCharacter(line.speakerId));
            if (!ReferenceEquals(line, _shownLine) ||
                _shownMission != _story.MissionIndex ||
                _shownStage != _story.CurrentStage)
            {
                _shownLine = line;
                _shownMission = _story.MissionIndex;
                _shownStage = _story.CurrentStage;
                SetFullText(line.text);
            }
        }

        void SetSpeaker(StoryCampaignManager.Character character)
        {
            _speakerName.text = character.name;
            _speakerRole.text = character.role;
            _portrait.sprite = PortraitFor(character);
            _portrait.color = Color.white;
        }

        void SetFullText(string text)
        {
            if (_fullText == text && _shownChars > 0f) return;
            _fullText = text ?? "";
            _shownChars = 0f;
            ApplyTypewriter();
        }

        void ApplyTypewriter()
        {
            int n = Mathf.Clamp(Mathf.FloorToInt(_shownChars), 0,
                                _fullText.Length);
            _bodyText.text = _fullText.Substring(0, n);
        }

        void RefreshModal()
        {
            if (_modalBody == null || _story == null) return;
            var sb = new System.Text.StringBuilder();
            for (int c = 0; c < StoryCampaignManager.ChapterTitles.Length;
                 c++)
            {
                sb.AppendLine(StoryCampaignManager.ChapterTitles[c]);
                for (int i = 0;
                     i < StoryCampaignManager.Missions.Length; i++)
                {
                    var m = StoryCampaignManager.Missions[i];
                    if (m.chapter != c) continue;
                    string status =
                        _story.IsCampaignComplete ||
                        i < _story.MissionIndex ||
                        (i == _story.MissionIndex &&
                         _story.CurrentStage ==
                             StoryCampaignManager.Stage.Outro)
                            ? "[SELESAI]"
                            : i == _story.MissionIndex ? "[AKTIF  ]"
                                                       : "[TERKUNCI]";
                    sb.Append("   ").Append(status).Append(' ')
                      .Append(i + 1).Append(". ").Append(m.title)
                      .Append(" — ").Append(m.objectiveText)
                      .Append("  • $")
                      .Append(m.rewardClean.ToString("N0"));
                    int choice = _story.ChoiceForMission(i);
                    if (choice >= 0 && m.choices != null)
                        sb.Append("  • Pilihan: ")
                          .Append(m.choices[choice].label);
                    sb.AppendLine();
                }
            }
            _modalBody.text = sb.ToString();
        }

        // ------------------------------------------------------ bangun UI
        static void DestroyOld(Transform canvas, string name)
        {
            var old = canvas.Find(name);
            if (old == null) return;
            if (Application.isPlaying) Destroy(old.gameObject);
            else DestroyImmediate(old.gameObject);
        }

        static Text MakeText(Transform parent, string name, string content,
                             int fontSize, Color color,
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
            text.color = color;
            text.alignment = anchor;
            text.text = content;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            return text;
        }

        static void Place(RectTransform rect, Vector2 anchor,
                          Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }

        static Button MakeButton(Transform parent, string name,
                                 string label, Color color, int fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            go.GetComponent<Image>().color = color;
            var text = MakeText(go.transform, "Label", label, fontSize,
                                Color.white, TextAnchor.MiddleCenter);
            Place(text.rectTransform, new Vector2(0.5f, 0.5f),
                  new Vector2(0.5f, 0.5f), Vector2.zero,
                  new Vector2(760f, 60f));
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 15;
            text.resizeTextMaxSize = fontSize;
            return go.GetComponent<Button>();
        }

        void BuildTracker(Transform canvas)
        {
            TrackerRoot = new GameObject("TrackerCerita",
                typeof(RectTransform), typeof(Image), typeof(Button));
            TrackerRoot.transform.SetParent(canvas, false);
            Place(TrackerRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(16f, -84f), new Vector2(452f, 112f));
            TrackerRoot.GetComponent<Image>().color =
                new Color(0.10f, 0.07f, 0.04f, 0.92f);
            TrackerRoot.GetComponent<Button>().onClick
                .AddListener(OnTrackerClicked);

            _trackerTitle = MakeText(TrackerRoot.transform, "JudulCerita",
                "", 17, new Color(1f, 0.82f, 0.35f));
            Place(_trackerTitle.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(14f, -6f),
                  new Vector2(424f, 30f));
            _trackerObjective = MakeText(TrackerRoot.transform,
                "ObjektifCerita", "", 18, Color.white);
            Place(_trackerObjective.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(14f, -34f),
                  new Vector2(424f, 42f));
            _trackerProgress = MakeText(TrackerRoot.transform,
                "ProgresCerita", "", 18, new Color(0.75f, 0.95f, 0.75f));
            Place(_trackerProgress.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(14f, -78f),
                  new Vector2(424f, 30f));
        }

        void BuildDialogue(Transform canvas)
        {
            DialogueRoot = new GameObject("DialogCerita",
                typeof(RectTransform), typeof(Image));
            DialogueRoot.transform.SetParent(canvas, false);
            Place(DialogueRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(0f, 116f), new Vector2(1040f, 208f));
            DialogueRoot.GetComponent<Image>().color =
                new Color(0.07f, 0.05f, 0.04f, 0.96f);
            var root = DialogueRoot.transform;

            var frame = new GameObject("BingkaiPotret",
                typeof(RectTransform), typeof(Image));
            frame.transform.SetParent(root, false);
            Place(frame.GetComponent<RectTransform>(),
                  new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                  new Vector2(16f, 0f), new Vector2(140f, 172f));
            frame.GetComponent<Image>().color =
                new Color(0.85f, 0.62f, 0.20f, 1f);
            frame.GetComponent<Image>().raycastTarget = false;

            var portraitGo = new GameObject("PotretKarakter",
                typeof(RectTransform), typeof(Image));
            portraitGo.transform.SetParent(root, false);
            Place(portraitGo.GetComponent<RectTransform>(),
                  new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                  new Vector2(21f, 0f), new Vector2(130f, 162f));
            _portrait = portraitGo.GetComponent<Image>();
            _portrait.raycastTarget = false;
            _portrait.preserveAspect = true;

            _dialogueHeader = MakeText(root, "KepalaDialog", "", 17,
                new Color(1f, 0.82f, 0.35f));
            Place(_dialogueHeader.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(190f, -8f),
                  new Vector2(700f, 26f));

            var hide = MakeButton(root, "TombolNanti", "NANTI",
                new Color(0.35f, 0.30f, 0.26f), 19);
            Place(hide.GetComponent<RectTransform>(),
                  new Vector2(1f, 1f), new Vector2(1f, 1f),
                  new Vector2(-14f, -8f), new Vector2(116f, 40f));
            hide.onClick.AddListener(HideDialogue);

            _speakerName = MakeText(root, "NamaKarakter", "", 27,
                Color.white);
            Place(_speakerName.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(190f, -34f),
                  new Vector2(700f, 36f));
            _speakerRole = MakeText(root, "JabatanKarakter", "", 18,
                new Color(0.85f, 0.75f, 0.55f));
            Place(_speakerRole.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(190f, -68f),
                  new Vector2(700f, 28f));
            _bodyText = MakeText(root, "IsiDialog", "", 22,
                new Color(0.96f, 0.93f, 0.86f),
                TextAnchor.UpperLeft);
            Place(_bodyText.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(190f, -98f),
                  new Vector2(820f, 72f));

            _nextButton = MakeButton(root, "TombolLanjut", "LANJUT >",
                new Color(0.62f, 0.38f, 0.10f), 23);
            Place(_nextButton.GetComponent<RectTransform>(),
                  new Vector2(1f, 0f), new Vector2(1f, 0f),
                  new Vector2(-14f, 12f), new Vector2(196f, 52f));
            _nextButton.onClick.AddListener(PressNext);

            for (int i = 0; i < 2; i++)
            {
                int option = i;
                _choiceButtons[i] = MakeButton(root,
                    "TombolPilihan" + i, "",
                    i == 0 ? new Color(0.16f, 0.42f, 0.22f)
                           : new Color(0.55f, 0.20f, 0.16f), 21);
                Place(_choiceButtons[i].GetComponent<RectTransform>(),
                      new Vector2(0f, 0f), new Vector2(0f, 0f),
                      new Vector2(190f, 10f + (1 - i) * 56f),
                      new Vector2(820f, 50f));
                _choiceTexts[i] = _choiceButtons[i]
                    .GetComponentInChildren<Text>();
                _choiceButtons[i].onClick
                    .AddListener(() => PressChoice(option));
                _choiceButtons[i].gameObject.SetActive(false);
            }
        }

        void BuildModal(Transform canvas)
        {
            ModalRoot = new GameObject("ModalCerita",
                typeof(RectTransform), typeof(Image));
            ModalRoot.transform.SetParent(canvas, false);
            Place(ModalRoot.GetComponent<RectTransform>(),
                  new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                  new Vector2(0f, 10f), new Vector2(1040f, 596f));
            ModalRoot.GetComponent<Image>().color =
                new Color(0.08f, 0.06f, 0.04f, 0.99f);
            var root = ModalRoot.transform;

            var title = MakeText(root, "JudulModalCerita",
                "KAMPANYE CERITA — 5 BAB, 15 MISI", 32,
                new Color(1f, 0.82f, 0.35f));
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(28f, -14f),
                  new Vector2(760f, 44f));
            var close = MakeButton(root, "TombolTutupCerita", "TUTUP",
                new Color(0.65f, 0.16f, 0.16f), 22);
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(1f, 1f), new Vector2(1f, 1f),
                  new Vector2(-24f, -14f), new Vector2(160f, 48f));
            close.onClick.AddListener(CloseChapterModal);

            _modalBody = MakeText(root, "IsiModalCerita", "", 16,
                new Color(0.94f, 0.91f, 0.84f), TextAnchor.UpperLeft);
            Place(_modalBody.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(28f, -66f),
                  new Vector2(984f, 516f));
            _modalBody.lineSpacing = 1.0f;
        }

        // ------------------------------------------------------ potret
        static Sprite PortraitFor(StoryCampaignManager.Character c)
        {
            if (Portraits.TryGetValue(c.id, out var cached)) return cached;
            // Potret .png asli (Capo & 8 letnan) dari database;
            // karakter lain tetap potret prosedural di bawah.
            if (CharacterPortraitDatabase.TryGetPngPortrait(
                    c.id, out var png))
            {
                Portraits[c.id] = png;
                return png;
            }
            const int S = 128;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                float dx = x - S * 0.5f;
                Color col = Color.Lerp(c.portraitColor * 0.5f,
                                       c.portraitColor, y / (float)S);
                // Bahu/jas di bawah.
                if (y < 34 && Mathf.Abs(dx) < 44 - (34 - y) * 0.35f)
                    col = c.suitColor;
                // Kemeja segitiga.
                if (y < 34 && y > 12 && Mathf.Abs(dx) < (34 - y) * 0.45f)
                    col = new Color(0.92f, 0.90f, 0.86f);
                // Kepala.
                float headDy = y - 72f;
                if (dx * dx / (24f * 24f) + headDy * headDy / (30f * 30f)
                    < 1f)
                    col = c.skinColor;
                // Rambut / topi menurut gaya.
                int style = c.portraitStyle % 8;
                if ((style == 0 || style == 3 || style == 4) &&
                    y >= 92 && y <= 102 && Mathf.Abs(dx) < 34)
                    col = new Color(0.16f, 0.10f, 0.06f); // topi lebar
                else if (y > 92 && Mathf.Abs(dx) < 23 &&
                         dx * dx / (24f * 24f) +
                         headDy * headDy / (30f * 30f) < 1.15f)
                    col = new Color(0.12f, 0.09f, 0.07f); // rambut
                // Kacamata hitam.
                if ((style == 0 || style == 5) && y >= 74 && y <= 82 &&
                    Mathf.Abs(dx) < 21)
                    col = new Color(0.04f, 0.04f, 0.05f);
                // Jenggot.
                if ((style == 2 || style == 6) && y >= 44 && y < 58 &&
                    Mathf.Abs(dx) < 17)
                    col = new Color(0.20f, 0.16f, 0.13f);
                tex.SetPixel(x, y, col);
            }
            tex.Apply();
            var sprite = Sprite.Create(tex, new Rect(0, 0, S, S),
                                       new Vector2(0.5f, 0.5f));
            Portraits[c.id] = sprite;
            return sprite;
        }
    }
}
