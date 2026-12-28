using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// UI Tahap 12 + 19 + 34: tombol LETNAN di HUD atas + modal
    /// 8 letnan (bar loyalitas, level/XP/poin skill, gaji harian
    /// sesudah diskon Negotiator, status istirahat/zona heat/gaji
    /// telat, banner PENGKHIANATAN, tombol SKILL per baris yang
    /// membuka pohon skill 3 cabang Smuggler/Enforcer/Negotiator
    /// x 3 tier + respec + toast naik level)
    /// (potret prosedural unik, nama, pangkat, biaya rekrut, gaji,
    /// trait) untuk rekrut / tugaskan / lepas, plus layar dramatis
    /// Suksesi Capo yang mem-pause game sampai letnan aktif
    /// dipromosikan. UI dibangun dari kode; HUD lama tidak diubah.
    /// </summary>
    public class LieutenantUI : MonoBehaviour
    {
        public GameObject ModalRoot { get; private set; }
        public GameObject SuccessionRoot { get; private set; }
        public bool IsOpen => ModalRoot != null && ModalRoot.activeSelf;
        public bool IsSuccessionVisible =>
            SuccessionRoot != null && SuccessionRoot.activeSelf;
        public BuildingBase TargetBuilding { get; private set; }
        public GameObject BetrayalRoot { get; private set; }
        public bool IsBetrayalVisible =>
            BetrayalRoot != null && BetrayalRoot.activeSelf;
        /// <summary>Tahap 34: panel pohon skill letnan terpilih.</summary>
        public GameObject SkillRoot { get; private set; }
        public bool IsSkillTreeOpen =>
            SkillRoot != null && SkillRoot.activeSelf;
        public int SelectedSkillIndex { get; private set; } = -1;
        public GameObject LevelUpRoot { get; private set; }
        public bool IsLevelUpVisible =>
            LevelUpRoot != null && LevelUpRoot.activeSelf;

        LieutenantSystem _system;
        Text _title;
        Text _subtitle;
        readonly Button[] _rowButtons =
            new Button[LieutenantSystem.Definitions.Length];
        readonly Text[] _rowTexts =
            new Text[LieutenantSystem.Definitions.Length];
        readonly Text[] _rowButtonLabels =
            new Text[LieutenantSystem.Definitions.Length];
        readonly Image[] _loyaltyFills =
            new Image[LieutenantSystem.Definitions.Length];
        readonly Button[] _skillButtons =
            new Button[LieutenantSystem.Definitions.Length];
        readonly Text[] _skillButtonLabels =
            new Text[LieutenantSystem.Definitions.Length];
        readonly Image[] _xpFills =
            new Image[LieutenantSystem.Definitions.Length];
        // Tahap 34: panel pohon skill.
        Text _skillTitle, _skillSubtitle, _skillEffects;
        Image _skillXpFill;
        readonly Button[,] _skillNodes = new Button[3, 3];
        readonly Text[,] _skillNodeLabels = new Text[3, 3];
        Text _respecLabel;
        Text _levelUpText;
        float _levelUpTimer;
        Text _betrayalText;
        Transform _successionList;
        Text _successionReason;
        bool _built;

        void Awake() => Init(null);

        /// <summary>Bangun UI di bawah canvas (juga dipanggil perekam).</summary>
        public void Init(Canvas canvas)
        {
            _system = LieutenantSystem.Instance;
            if (_system == null)
            {
                _system = FindFirstObjectByType<LieutenantSystem>();
                if (_system != null) _system.Init();
            }
            if (_built) { Refresh(); return; }
            if (canvas == null) canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            _built = true;

            DestroyOld(canvas.transform, "TombolLetnan");
            DestroyOld(canvas.transform, "ModalLetnan");
            DestroyOld(canvas.transform, "LayarSuksesiCapo");
            DestroyOld(canvas.transform, "BannerPengkhianatan");
            DestroyOld(canvas.transform, "PanelSkillLetnan");
            DestroyOld(canvas.transform, "ToastNaikLevel");
            BuildOpenButton(canvas.transform);
            BuildModal(canvas.transform);
            BuildSuccession(canvas.transform);
            BuildBetrayalBanner(canvas.transform);
            BuildSkillPanel(canvas.transform);
            BuildLevelUpToast(canvas.transform);
            if (_system != null)
            {
                _system.OnLieutenantsChanged += Refresh;
                _system.OnSuccessionRequired += ShowSuccession;
                _system.OnBetrayal += ShowBetrayal;
                _system.OnLevelUp += ShowLevelUp;
            }
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null) eco.OnEconomyChanged += Refresh;
            ModalRoot.SetActive(false);
            SuccessionRoot.SetActive(false);
            BetrayalRoot.SetActive(false);
            SkillRoot.SetActive(false);
            LevelUpRoot.SetActive(false);
            if (_system != null && _system.IsSuccessionOpen) ShowSuccession();
            Refresh();
        }

        void OnDestroy()
        {
            if (_system != null)
            {
                _system.OnLieutenantsChanged -= Refresh;
                _system.OnSuccessionRequired -= ShowSuccession;
                _system.OnBetrayal -= ShowBetrayal;
                _system.OnLevelUp -= ShowLevelUp;
            }
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null) eco.OnEconomyChanged -= Refresh;
        }

        /// <summary>Buka modal tanpa target (rekrut / lihat roster).</summary>
        public void OpenModal()
        {
            TargetBuilding = null;
            CloseSkillTree();
            if (ModalRoot != null)
            { ModalRoot.SetActive(true); ModalRoot.transform.SetAsLastSibling(); }
            Refresh();
        }

        /// <summary>Buka modal untuk menugaskan letnan ke bangunan ini.</summary>
        public void OpenForBuilding(BuildingBase building)
        {
            TargetBuilding = building;
            CloseSkillTree();
            if (ModalRoot != null)
            { ModalRoot.SetActive(true); ModalRoot.transform.SetAsLastSibling(); }
            Refresh();
        }

        public void CloseModal()
        {
            CloseSkillTree();
            if (ModalRoot != null) ModalRoot.SetActive(false);
        }

        void Update() => Tick(Time.deltaTime);

        /// <summary>Timer toast naik level (juga dipanggil perekam).</summary>
        public void Tick(float deltaTime)
        {
            if (_levelUpTimer <= 0f) return;
            _levelUpTimer -= deltaTime;
            if (_levelUpTimer <= 0f && LevelUpRoot != null)
                LevelUpRoot.SetActive(false);
        }

        /// <summary>Geser daftar letnan (0 = atas, 1 = bawah).</summary>
        public void SetScroll(float normalized)
        {
            var scroll = ModalRoot != null
                ? ModalRoot.GetComponentInChildren<ScrollRect>() : null;
            if (scroll != null) scroll.verticalNormalizedPosition = 1f - normalized;
        }

        // ------------------------------------------------- banner pengkhianatan
        /// <summary>Tahap 19: tampilkan banner pengkhianatan letnan.</summary>
        public void ShowBetrayal(int index, BetrayalKind kind, int amount)
        {
            if (BetrayalRoot == null || _system == null) return;
            _betrayalText.text = _system.LastBetrayalMessage +
                "\nLoyalitas 0% = kabur. Bayar gaji harian & " +
                "istirahatkan letnan di zona heat tinggi!";
            BetrayalRoot.SetActive(true);
            BetrayalRoot.transform.SetAsLastSibling();
            Refresh();
        }

        public void CloseBetrayalBanner()
        {
            if (BetrayalRoot != null) BetrayalRoot.SetActive(false);
        }

        void BuildBetrayalBanner(Transform canvas)
        {
            BetrayalRoot = new GameObject("BannerPengkhianatan",
                typeof(RectTransform), typeof(Image));
            BetrayalRoot.transform.SetParent(canvas, false);
            var rect = BetrayalRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -86f);
            rect.sizeDelta = new Vector2(980f, 168f);
            BetrayalRoot.GetComponent<Image>().color =
                new Color(0.42f, 0.05f, 0.06f, 0.97f);
            var title = MakeText(BetrayalRoot.transform,
                "PENGKHIANATAN!", 40, new Color(1f, 0.45f, 0.35f),
                TextAnchor.MiddleCenter);
            Place(title.rectTransform, new Vector2(0f, -8f),
                  new Vector2(940f, 50f), new Vector2(0.5f, 1f));
            _betrayalText = MakeText(BetrayalRoot.transform, "", 23,
                Color.white, TextAnchor.MiddleCenter);
            _betrayalText.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(_betrayalText.rectTransform, new Vector2(0f, -58f),
                  new Vector2(940f, 66f), new Vector2(0.5f, 1f));
            var ok = MakeButton(BetrayalRoot.transform,
                "TombolMengertiPengkhianatan", "MENGERTI",
                new Color(0.65f, 0.16f, 0.16f));
            Place(ok.GetComponent<RectTransform>(),
                  new Vector2(0f, 8f), new Vector2(240f, 40f),
                  new Vector2(0.5f, 0f));
            ok.GetComponentInChildren<Text>().fontSize = 22;
            ok.onClick.AddListener(CloseBetrayalBanner);
        }

        // --------------------------------------- Tahap 34: pohon skill
        static Color BranchColor(LieutenantSkillBranch branch) =>
            branch == LieutenantSkillBranch.Smuggler
                ? new Color(0.42f, 0.20f, 0.58f) :
            branch == LieutenantSkillBranch.Enforcer
                ? new Color(0.62f, 0.18f, 0.14f)
                : new Color(0.16f, 0.48f, 0.30f);

        static string BranchEffectText(LieutenantSkillBranch branch) =>
            branch == LieutenantSkillBranch.Smuggler
                ? "Sembunyi muatan di pos" :
            branch == LieutenantSkillBranch.Enforcer
                ? "Kekuatan pertahanan sampai +30%"
                : "Biaya suap & upkeep sampai -35%";

        /// <summary>Buka pohon skill letnan ini dari roster.</summary>
        public void OpenSkillTree(int index)
        {
            if (SkillRoot == null || _system == null) return;
            SelectedSkillIndex = index;
            if (ModalRoot != null)
            { ModalRoot.SetActive(true); }
            SkillRoot.SetActive(true);
            SkillRoot.transform.SetAsLastSibling();
            RefreshSkillPanel();
        }

        public void CloseSkillTree()
        {
            if (SkillRoot != null) SkillRoot.SetActive(false);
        }

        /// <summary>Toast naik level + poin skill baru.</summary>
        public void ShowLevelUp(int index, int level)
        {
            if (LevelUpRoot == null || _system == null ||
                index < 0 ||
                index >= LieutenantSystem.Definitions.Length) return;
            _levelUpText.text = "NAIK LEVEL! " +
                LieutenantSystem.Definitions[index].name +
                " sekarang Lv" + level + " — poin skill: " +
                _system.SkillPointsOf(index) +
                ". Buka SKILL di roster letnan!";
            LevelUpRoot.SetActive(true);
            LevelUpRoot.transform.SetAsLastSibling();
            _levelUpTimer = 4f;
        }

        void BuildLevelUpToast(Transform canvas)
        {
            LevelUpRoot = new GameObject("ToastNaikLevel",
                typeof(RectTransform), typeof(Image));
            LevelUpRoot.transform.SetParent(canvas, false);
            var rect = LevelUpRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -86f);
            rect.sizeDelta = new Vector2(980f, 64f);
            LevelUpRoot.GetComponent<Image>().color =
                new Color(0.45f, 0.32f, 0.06f, 0.97f);
            _levelUpText = MakeText(LevelUpRoot.transform, "", 23,
                new Color(1f, 0.92f, 0.60f), TextAnchor.MiddleCenter);
            _levelUpText.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(_levelUpText.rectTransform, new Vector2(0f, -6f),
                  new Vector2(940f, 52f), new Vector2(0.5f, 1f));
        }

        void BuildSkillPanel(Transform canvas)
        {
            SkillRoot = new GameObject("PanelSkillLetnan",
                typeof(RectTransform), typeof(Image));
            SkillRoot.transform.SetParent(canvas, false);
            var rect = SkillRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 18f);
            rect.sizeDelta = new Vector2(1120f, 560f);
            SkillRoot.GetComponent<Image>().color =
                new Color(0.07f, 0.07f, 0.11f, 0.98f);

            _skillTitle = MakeText(SkillRoot.transform, "POHON SKILL",
                30, new Color(1f, 0.82f, 0.35f), TextAnchor.MiddleLeft);
            Place(_skillTitle.rectTransform, new Vector2(28f, -12f),
                  new Vector2(860f, 42f), new Vector2(0f, 1f));
            _skillSubtitle = MakeText(SkillRoot.transform, "", 20,
                Color.white, TextAnchor.MiddleLeft);
            Place(_skillSubtitle.rectTransform, new Vector2(28f, -56f),
                  new Vector2(900f, 32f), new Vector2(0f, 1f));
            _skillEffects = MakeText(SkillRoot.transform, "", 18,
                new Color(0.75f, 0.90f, 0.80f), TextAnchor.MiddleLeft);
            Place(_skillEffects.rectTransform, new Vector2(28f, -88f),
                  new Vector2(1064f, 30f), new Vector2(0f, 1f));

            // Bar XP di bawah subtitle.
            var xpBg = new GameObject("BarXpSkillBg",
                typeof(RectTransform), typeof(Image));
            xpBg.transform.SetParent(SkillRoot.transform, false);
            Place(xpBg.GetComponent<RectTransform>(),
                  new Vector2(28f, -120f), new Vector2(700f, 14f),
                  new Vector2(0f, 1f));
            xpBg.GetComponent<Image>().color =
                new Color(0.08f, 0.08f, 0.10f);
            var xpFill = new GameObject("BarXpSkill",
                typeof(RectTransform), typeof(Image));
            xpFill.transform.SetParent(xpBg.transform, false);
            var xfr = xpFill.GetComponent<RectTransform>();
            xfr.anchorMin = xfr.anchorMax = new Vector2(0f, 0.5f);
            xfr.pivot = new Vector2(0f, 0.5f);
            xfr.anchoredPosition = Vector2.zero;
            xfr.sizeDelta = new Vector2(0f, 14f);
            _skillXpFill = xpFill.GetComponent<Image>();
            _skillXpFill.color = new Color(0.95f, 0.75f, 0.20f);

            var back = MakeButton(SkillRoot.transform,
                "TombolKembaliSkill", "KEMBALI",
                new Color(0.65f, 0.16f, 0.16f));
            Place(back.GetComponent<RectTransform>(),
                  new Vector2(-28f, -16f), new Vector2(200f, 52f),
                  new Vector2(1f, 1f));
            back.onClick.AddListener(CloseSkillTree);

            var branches = new[]
            {
                LieutenantSkillBranch.Smuggler,
                LieutenantSkillBranch.Enforcer,
                LieutenantSkillBranch.Negotiator,
            };
            for (int b = 0; b < 3; b++)
            {
                var branch = branches[b];
                float cx = -368f + b * 368f;
                var header = MakeText(SkillRoot.transform,
                    LieutenantSystem.BranchName(branch).ToUpperInvariant(),
                    26, Color.white, TextAnchor.MiddleCenter);
                Place(header.rectTransform, new Vector2(cx, -142f),
                      new Vector2(340f, 34f), new Vector2(0.5f, 1f));
                var headerBg = new GameObject("KepalaCabang_" + branch,
                    typeof(RectTransform), typeof(Image));
                headerBg.transform.SetParent(SkillRoot.transform, false);
                Place(headerBg.GetComponent<RectTransform>(),
                      new Vector2(cx, -140f), new Vector2(340f, 38f),
                      new Vector2(0.5f, 1f));
                headerBg.GetComponent<Image>().color = BranchColor(branch);
                header.transform.SetAsLastSibling();
                var sub = MakeText(SkillRoot.transform,
                    BranchEffectText(branch), 16,
                    new Color(0.85f, 0.85f, 0.88f),
                    TextAnchor.MiddleCenter);
                sub.horizontalOverflow = HorizontalWrapMode.Wrap;
                Place(sub.rectTransform, new Vector2(cx, -180f),
                      new Vector2(340f, 28f), new Vector2(0.5f, 1f));

                for (int tier = 1; tier <= 3; tier++)
                {
                    float y = -212f - (tier - 1) * 96f;
                    if (tier > 1)
                    {
                        var link = new GameObject(
                            "Penghubung_" + branch + tier,
                            typeof(RectTransform), typeof(Image));
                        link.transform.SetParent(SkillRoot.transform, false);
                        Place(link.GetComponent<RectTransform>(),
                              new Vector2(cx, y + 84f),
                              new Vector2(8f, 14f), new Vector2(0.5f, 1f));
                        link.GetComponent<Image>().color =
                            new Color(0.55f, 0.55f, 0.60f);
                    }
                    int bb = b, tt = tier;
                    var nodeBranch = branch;
                    var btn = MakeButton(SkillRoot.transform,
                        "Skill_" + branch + "_T" + tier, "",
                        BranchColor(branch));
                    Place(btn.GetComponent<RectTransform>(),
                          new Vector2(cx, y), new Vector2(340f, 84f),
                          new Vector2(0.5f, 1f));
                    var label = btn.GetComponentInChildren<Text>();
                    label.fontSize = 18;
                    label.horizontalOverflow = HorizontalWrapMode.Wrap;
                    var lr = label.rectTransform;
                    lr.offsetMin = new Vector2(10f, 4f);
                    lr.offsetMax = new Vector2(-10f, -4f);
                    _skillNodes[bb, tt - 1] = btn;
                    _skillNodeLabels[bb, tt - 1] = label;
                    btn.onClick.AddListener(() =>
                    {
                        if (_system != null &&
                            SelectedSkillIndex >= 0)
                            _system.TryUnlockSkill(
                                SelectedSkillIndex, nodeBranch, tt);
                        Refresh();
                    });
                }
            }

            var respec = MakeButton(SkillRoot.transform,
                "TombolRespecSkill", "",
                new Color(0.30f, 0.26f, 0.34f));
            Place(respec.GetComponent<RectTransform>(),
                  new Vector2(28f, 16f), new Vector2(460f, 44f),
                  new Vector2(0f, 0f));
            _respecLabel = respec.GetComponentInChildren<Text>();
            _respecLabel.fontSize = 17;
            _respecLabel.horizontalOverflow = HorizontalWrapMode.Wrap;
            respec.onClick.AddListener(() =>
            {
                if (_system != null && SelectedSkillIndex >= 0)
                    _system.TryRespecSkills(SelectedSkillIndex);
                Refresh();
            });
            var hint = MakeText(SkillRoot.transform,
                "XP: bertugas, gaji terbayar, lolos pos, suap, " +
                "pukul mundur rival. Efek terbaik yang bertugas/Capo.",
                16, new Color(0.80f, 0.80f, 0.84f),
                TextAnchor.MiddleRight);
            hint.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(hint.rectTransform, new Vector2(-28f, 16f),
                  new Vector2(560f, 44f), new Vector2(1f, 0f));
        }

        /// <summary>Segarkan panel pohon skill letnan terpilih.</summary>
        public void RefreshSkillPanel()
        {
            if (SkillRoot == null || _system == null ||
                SelectedSkillIndex < 0 ||
                SelectedSkillIndex >=
                    LieutenantSystem.Definitions.Length) return;
            int i = SelectedSkillIndex;
            var def = LieutenantSystem.Definitions[i];
            int level = _system.LevelOf(i);
            int need = _system.XpToNextLevelOf(i);
            _skillTitle.text = "POHON SKILL — " + def.name;
            _skillSubtitle.text =
                "Lv" + level + "   XP " +
                _system.ExperienceOf(i).ToString("F0") +
                (need > 0 ? "/" + need : " (MAKS)") +
                "   Poin skill: " + _system.SkillPointsOf(i) +
                "   Spesialisasi: " + _system.SpecializationNameOf(i) +
                (_system.IsCapo(i) ? "   [CAPO: efek se-kerajaan]" :
                 _system.AssignedBuilding(i) != null
                    ? "   [efek aktif]"
                    : "   [istirahat]");
            _skillEffects.text =
                "Efek aktif: pos +" +
                _system.SmugglerCheckpointRatingBonus +
                "  •  sitaan x" +
                _system.SmugglerSeizureMultiplier.ToString("F2") +
                (_system.SmugglerPreventsAmbush ? " + anti-sergap" : "") +
                "  •  pertahanan +" +
                (10 * _system.BestActiveSkillTier(
                    LieutenantSkillBranch.Enforcer)) + "%" +
                "  •  suap & upkeep -" +
                (_system.NegotiatorDiscount * 100f).ToString("F0") + "%";
            if (_skillXpFill != null)
                _skillXpFill.rectTransform.sizeDelta = new Vector2(
                    700f * _system.XpProgress01(i), 14f);
            var branches = new[]
            {
                LieutenantSkillBranch.Smuggler,
                LieutenantSkillBranch.Enforcer,
                LieutenantSkillBranch.Negotiator,
            };
            for (int b = 0; b < 3; b++)
            {
                var branch = branches[b];
                int current = _system.SkillTierOf(i, branch);
                for (int tier = 1; tier <= 3; tier++)
                {
                    var skill = LieutenantSystem.SkillAt(branch, tier);
                    bool owned = current >= tier;
                    bool can = _system.CanUnlockSkill(
                        i, branch, tier, out string reason);
                    _skillNodeLabels[b, tier - 1].text =
                        "T" + tier + " " + skill.name + "\n" +
                        skill.description + "\n" +
                        (owned ? "TERBUKA" :
                         can ? ">> BUKA (1 POIN)" :
                         "Terkunci: " + reason);
                    _skillNodes[b, tier - 1].interactable = can;
                    _skillNodes[b, tier - 1].GetComponent<Image>().color =
                        owned ? BranchColor(branch) :
                        can ? Color.Lerp(BranchColor(branch),
                                  Color.white, 0.25f)
                            : new Color(0.16f, 0.16f, 0.19f);
                    _skillNodeLabels[b, tier - 1].color =
                        owned || can ? Color.white
                                     : new Color(0.62f, 0.62f, 0.66f);
                }
            }
            int spent = _system.SkillPointsSpentOf(i);
            _respecLabel.text = spent > 0
                ? "ATUR ULANG SKILL $" +
                  LieutenantSystem.RespecCost.ToString("N0") +
                  " (" + spent + " poin kembali)"
                : "ATUR ULANG SKILL (belum ada skill)";
        }

        // ------------------------------------------------------------ aksi baris
        void RowAction(int index)
        {
            if (_system == null) return;
            if (!_system.IsHired(index)) { _system.TryHire(index); }
            else if (TargetBuilding != null &&
                     _system.AssignedBuilding(index) == TargetBuilding)
                _system.Unassign(index);
            else if (TargetBuilding != null)
                _system.TryAssign(index, TargetBuilding);
            else if (_system.AssignedBuilding(index) != null)
                _system.Unassign(index);
            Refresh();
        }

        // ------------------------------------------------------------ suksesi
        /// <summary>Tampilkan layar suksesi (game sudah di-pause sistem).</summary>
        public void ShowSuccession()
        {
            if (SuccessionRoot == null) return;
            CloseModal();
            SuccessionRoot.SetActive(true);
            SuccessionRoot.transform.SetAsLastSibling();
            RebuildSuccessionList();
        }

        void RebuildSuccessionList()
        {
            if (_successionList == null || _system == null) return;
            for (int i = _successionList.childCount - 1; i >= 0; i--)
            {
                var child = _successionList.GetChild(i).gameObject;
                if (Application.isPlaying) Destroy(child);
                else DestroyImmediate(child);
            }
            _successionReason.text = _system.SuccessionReason +
                "\nPilih letnan aktif untuk naik menjadi Capo baru" +
                " (trait-nya berlaku se-kerajaan):";

            bool anyHired = _system.HiredCount > 0;
            if (!anyHired)
                _successionReason.text = _system.SuccessionReason +
                    "\nBelum ada letnan! Rekrut satu sekarang juga" +
                    " untuk menyelamatkan kerajaan:";

            int slot = 0;
            for (int i = 0; i < LieutenantSystem.Definitions.Length; i++)
            {
                var def = LieutenantSystem.Definitions[i];
                if (anyHired && !_system.IsHired(i)) continue;
                int index = i;
                float x = slot % 2 == 0 ? -215f : 215f;
                float y = -slot / 2 * 118f;
                var btn = MakeButton(_successionList, "Suksesi_" + def.id, "",
                    anyHired ? new Color(0.45f, 0.30f, 0.08f)
                             : new Color(0.16f, 0.15f, 0.20f));
                Place(btn.GetComponent<RectTransform>(), new Vector2(x, y),
                      new Vector2(400f, 104f), new Vector2(0.5f, 1f));
                UiTheme.AccentBar(btn.gameObject, UiTheme.Gold);
                var portrait = MakePortrait(btn.transform, def, 84f);
                Place(portrait.rectTransform, new Vector2(10f, -10f),
                      new Vector2(67f, 84f), new Vector2(0f, 1f));
                var label = btn.GetComponentInChildren<Text>();
                label.alignment = TextAnchor.MiddleLeft;
                label.fontSize = 21;
                label.horizontalOverflow = HorizontalWrapMode.Wrap;
                var lr = label.rectTransform;
                lr.offsetMin = new Vector2(88f, 4f);
                lr.offsetMax = new Vector2(-10f, -4f);
                label.text = def.name + "\n" + def.rank +
                    (anyHired ? "\n>> CAPO BARU"
                              : "\nREKRUT $" + def.hireCost.ToString("N0"));
                btn.interactable = anyHired ||
                    _system.CanHire(index, out _);
                btn.onClick.AddListener(() =>
                {
                    if (anyHired)
                    {
                        if (_system.TryPromoteToCapo(index))
                            SuccessionRoot.SetActive(false);
                    }
                    else
                    {
                        _system.TryHire(index);
                        RebuildSuccessionList();
                    }
                    Refresh();
                });
                slot++;
            }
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
            var go = new GameObject("TombolLetnan",
                typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(canvas, false);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(1f, 1f);
            rect.pivot = new Vector2(1f, 1f);
            rect.anchoredPosition = new Vector2(-24f, -152f); // di bawah RISET
            rect.sizeDelta = new Vector2(210f, 58f);
            go.GetComponent<Image>().color = new Color(0.55f, 0.16f, 0.14f, 0.95f);
            MakeText(go.transform, "LETNAN", 30, Color.white,
                     TextAnchor.MiddleCenter);
            go.GetComponent<Button>().onClick.AddListener(OpenModal);
        }

        void BuildModal(Transform canvas)
        {
            ModalRoot = new GameObject("ModalLetnan",
                typeof(RectTransform), typeof(Image));
            ModalRoot.transform.SetParent(canvas, false);
            var rect = ModalRoot.GetComponent<RectTransform>();
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 18f);
            rect.sizeDelta = new Vector2(1120f, 560f);
            ModalRoot.GetComponent<Image>().color =
                new Color(0.09f, 0.06f, 0.07f, 0.97f);

            _title = MakeText(ModalRoot.transform, "LETNAN", 28,
                new Color(1f, 0.82f, 0.35f), TextAnchor.MiddleLeft);
            Place(_title.rectTransform, new Vector2(28f, -14f),
                  new Vector2(880f, 42f), new Vector2(0f, 1f));
            _subtitle = MakeText(ModalRoot.transform, "", 18,
                new Color(0.85f, 0.85f, 0.85f), TextAnchor.MiddleLeft);
            Place(_subtitle.rectTransform, new Vector2(28f, -58f),
                  new Vector2(900f, 34f), new Vector2(0f, 1f));

            var close = MakeButton(ModalRoot.transform, "TombolTutupLetnan",
                "TUTUP", new Color(0.65f, 0.16f, 0.16f));
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(-28f, -16f), new Vector2(170f, 52f),
                  new Vector2(1f, 1f));
            close.onClick.AddListener(CloseModal);

            var scrollGo = new GameObject("ScrollLetnan",
                typeof(RectTransform), typeof(ScrollRect));
            scrollGo.transform.SetParent(ModalRoot.transform, false);
            var scrollRect = scrollGo.GetComponent<RectTransform>();
            scrollRect.anchorMin = new Vector2(0f, 0f);
            scrollRect.anchorMax = new Vector2(1f, 1f);
            scrollRect.offsetMin = new Vector2(24f, 24f);
            scrollRect.offsetMax = new Vector2(-24f, -100f);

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
            var content = contentGo.GetComponent<RectTransform>();
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.anchoredPosition = Vector2.zero;

            var scroll = scrollGo.GetComponent<ScrollRect>();
            scroll.viewport = vpRect;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            float y = -8f;
            for (int i = 0; i < LieutenantSystem.Definitions.Length; i++)
            {
                var def = LieutenantSystem.Definitions[i];
                var row = new GameObject("BarisLetnan_" + def.id,
                    typeof(RectTransform), typeof(Image));
                row.transform.SetParent(content, false);
                Place(row.GetComponent<RectTransform>(), new Vector2(12f, y),
                      new Vector2(1032f, 124f), new Vector2(0f, 1f));
                row.GetComponent<Image>().color = new Color(0.16f, 0.13f, 0.15f);

                var portrait = MakePortrait(row.transform, def, 88f);
                Place(portrait.rectTransform, new Vector2(8f, -8f),
                      new Vector2(70f, 88f), new Vector2(0f, 1f));

                var text = MakeText(row.transform, "", 17, Color.white,
                                    TextAnchor.MiddleLeft);
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                Place(text.rectTransform, new Vector2(88f, -2f),
                      new Vector2(692f, 78f), new Vector2(0f, 1f));
                _rowTexts[i] = text;

                // Tahap 19: bar loyalitas di bawah teks baris.
                var barBg = new GameObject("BarLoyalitasBg_" + def.id,
                    typeof(RectTransform), typeof(Image));
                barBg.transform.SetParent(row.transform, false);
                Place(barBg.GetComponent<RectTransform>(),
                      new Vector2(88f, -84f), new Vector2(520f, 14f),
                      new Vector2(0f, 1f));
                barBg.GetComponent<Image>().color =
                    new Color(0.08f, 0.08f, 0.10f);
                var barFill = new GameObject("BarLoyalitas_" + def.id,
                    typeof(RectTransform), typeof(Image));
                barFill.transform.SetParent(barBg.transform, false);
                var fillRect = barFill.GetComponent<RectTransform>();
                fillRect.anchorMin = fillRect.anchorMax =
                    new Vector2(0f, 0.5f);
                fillRect.pivot = new Vector2(0f, 0.5f);
                fillRect.anchoredPosition = Vector2.zero;
                fillRect.sizeDelta = new Vector2(416f, 14f);
                _loyaltyFills[i] = barFill.GetComponent<Image>();

                // Tahap 34: bar XP di bawah bar loyalitas.
                var xpBg = new GameObject("BarXpBg_" + def.id,
                    typeof(RectTransform), typeof(Image));
                xpBg.transform.SetParent(row.transform, false);
                Place(xpBg.GetComponent<RectTransform>(),
                      new Vector2(88f, -104f), new Vector2(520f, 12f),
                      new Vector2(0f, 1f));
                xpBg.GetComponent<Image>().color =
                    new Color(0.08f, 0.08f, 0.10f);
                var xpFill = new GameObject("BarXp_" + def.id,
                    typeof(RectTransform), typeof(Image));
                xpFill.transform.SetParent(xpBg.transform, false);
                var xpRect = xpFill.GetComponent<RectTransform>();
                xpRect.anchorMin = xpRect.anchorMax =
                    new Vector2(0f, 0.5f);
                xpRect.pivot = new Vector2(0f, 0.5f);
                xpRect.anchoredPosition = Vector2.zero;
                xpRect.sizeDelta = new Vector2(0f, 12f);
                _xpFills[i] = xpFill.GetComponent<Image>();
                _xpFills[i].color = new Color(0.95f, 0.75f, 0.20f);

                // Tahap 34: tombol SKILL membuka pohon skill.
                int skillIndex = i;
                var skillBtn = MakeButton(row.transform,
                    "LetnanSkill_" + def.id, "SKILL",
                    new Color(0.45f, 0.32f, 0.06f));
                Place(skillBtn.GetComponent<RectTransform>(),
                      new Vector2(640f, -82f), new Vector2(136f, 38f),
                      new Vector2(0f, 1f));
                _skillButtonLabels[i] =
                    skillBtn.GetComponentInChildren<Text>();
                _skillButtonLabels[i].fontSize = 18;
                skillBtn.onClick.AddListener(
                    () => OpenSkillTree(skillIndex));
                _skillButtons[i] = skillBtn;

                int index = i;
                var btn = MakeButton(row.transform, "LetnanAksi_" + def.id, "",
                    new Color(0.30f, 0.22f, 0.48f));
                Place(btn.GetComponent<RectTransform>(),
                      new Vector2(-12f, -14f), new Vector2(232f, 96f),
                      new Vector2(1f, 1f));
                _rowButtonLabels[i] = btn.GetComponentInChildren<Text>();
                _rowButtonLabels[i].fontSize = 23;
                btn.onClick.AddListener(() => RowAction(index));
                _rowButtons[i] = btn;
                y -= 134f;
            }
            content.sizeDelta = new Vector2(0f, -y + 16f);
        }

        void BuildSuccession(Transform canvas)
        {
            SuccessionRoot = new GameObject("LayarSuksesiCapo",
                typeof(RectTransform), typeof(Image));
            SuccessionRoot.transform.SetParent(canvas, false);
            var rect = SuccessionRoot.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            SuccessionRoot.GetComponent<Image>().color =
                new Color(UiTheme.Obsidian.r, UiTheme.Obsidian.g,
                          UiTheme.Obsidian.b, 0.96f);
            UiTheme.TopStrip(SuccessionRoot, UiTheme.Crimson, 6f);

            var title = MakeText(SuccessionRoot.transform,
                "SUKSESI CAPO", 46, UiTheme.Crimson,
                TextAnchor.MiddleCenter);
            Place(title.rectTransform, new Vector2(0f, -36f),
                  new Vector2(1100f, 70f), new Vector2(0.5f, 1f));
            _successionReason = MakeText(SuccessionRoot.transform, "", 24,
                Color.white, TextAnchor.MiddleCenter);
            _successionReason.horizontalOverflow = HorizontalWrapMode.Wrap;
            Place(_successionReason.rectTransform, new Vector2(0f, -112f),
                  new Vector2(1000f, 84f), new Vector2(0.5f, 1f));

            // Kartu dossier Capo saat ini (potret asli capo.png).
            var capoFrame = new GameObject("BingkaiPotretCapo",
                typeof(RectTransform), typeof(Image));
            capoFrame.transform.SetParent(SuccessionRoot.transform, false);
            Place(capoFrame.GetComponent<RectTransform>(),
                  new Vector2(24f, -24f), new Vector2(104f, 130f),
                  new Vector2(0f, 1f));
            capoFrame.GetComponent<Image>().color = UiTheme.Gold;
            capoFrame.GetComponent<Image>().raycastTarget = false;
            var capoGo = new GameObject("PotretCapo",
                typeof(RectTransform), typeof(Image));
            capoGo.transform.SetParent(SuccessionRoot.transform, false);
            Place(capoGo.GetComponent<RectTransform>(),
                  new Vector2(28f, -28f), new Vector2(96f, 120f),
                  new Vector2(0f, 1f));
            var capoImg = capoGo.GetComponent<Image>();
            capoImg.sprite =
                CharacterPortraitDatabase.GetPortrait("capo");
            capoImg.preserveAspect = true;
            capoImg.raycastTarget = false;
            var capoLabel = MakeText(SuccessionRoot.transform,
                "CAPO", 17, UiTheme.Gold, TextAnchor.MiddleCenter);
            Place(capoLabel.rectTransform, new Vector2(24f, -158f),
                  new Vector2(104f, 24f), new Vector2(0f, 1f));

            var list = new GameObject("DaftarSuksesi", typeof(RectTransform));
            list.transform.SetParent(SuccessionRoot.transform, false);
            var listRect = list.GetComponent<RectTransform>();
            listRect.anchorMin = listRect.anchorMax = new Vector2(0.5f, 1f);
            listRect.pivot = new Vector2(0.5f, 1f);
            listRect.anchoredPosition = new Vector2(0f, -210f);
            listRect.sizeDelta = new Vector2(880f, 480f);
            _successionList = list.transform;
        }

        /// <summary>Perbarui judul + status tiap baris letnan.</summary>
        public void Refresh()
        {
            if (!_built || _system == null) return;
            var eco = EconomyAndHeatManager.Instance;
            _title.text = "LETNAN " + _system.HiredCount + "/8" +
                "   Capo: " + _system.CapoName;
            _subtitle.text =
                "Hari ke-" + (_system.DaysElapsed + 1) +
                "  Gaji $" + _system.TotalDailySalary + "/hari (" +
                Mathf.CeilToInt(_system.SecondsToNextSalary) + " dtk)" +
                "  Loyal rata " +
                _system.AverageLoyalty.ToString("F0") + "%" +
                "  Skill aktif: pos +" +
                _system.SmugglerCheckpointRatingBonus +
                ", pertahanan +" + (10 * _system.BestActiveSkillTier(
                    LieutenantSkillBranch.Enforcer)) + "%" +
                ", suap/upkeep -" +
                (_system.NegotiatorDiscount * 100f).ToString("F0") + "%" +
                (TargetBuilding != null
                    ? "  Target: " + TargetBuilding.buildingName
                    : "");
            for (int i = 0; i < LieutenantSystem.Definitions.Length; i++)
            {
                if (_rowTexts[i] == null) continue;
                var def = LieutenantSystem.Definitions[i];
                bool hired = _system.IsHired(i);
                var assigned = _system.AssignedBuilding(i);
                float loyalty = _system.LoyaltyOf(i);
                int missed = _system.MissedSalariesOf(i);
                string status = _system.IsCapo(i) ? "CAPO SEKARANG" :
                    !hired ? "belum direkrut" :
                    _system.IsInHighHeat(i)
                        ? "HEAT TINGGI di " + assigned.buildingName + "!"
                    : assigned != null
                        ? "bertugas di " + assigned.buildingName
                        : "ISTIRAHAT";
                if (hired && missed > 0)
                    status += " | TELAT x" + missed;
                if (hired && loyalty <=
                        LieutenantSystem.LowLoyaltyWarning)
                    status += " | RISIKO KHIANAT!";
                int salaryNow = _system.DailySalaryOf(i);
                _rowTexts[i].text =
                    def.name + " — " + def.rank + "  [" + status + "]\n" +
                    def.traitDescription + "\n" +
                    "Lv" + _system.LevelOf(i) +
                    " XP " + _system.ExperienceOf(i).ToString("F0") +
                    (_system.XpToNextLevelOf(i) > 0
                        ? "/" + _system.XpToNextLevelOf(i) : " MAKS") +
                    "  Poin " + _system.SkillPointsOf(i) +
                    "  " + (_system.SpecializationOf(i) ==
                            LieutenantSkillBranch.None
                        ? "Belum spec"
                        : _system.SpecializationNameOf(i)) +
                    "  Loyal " + loyalty.ToString("F0") + "%" +
                    (salaryNow != def.dailySalary
                        ? "  Gaji $" + def.dailySalary + "->$" +
                          salaryNow + "/hari"
                        : "  Gaji $" + salaryNow + "/hari") +
                    (hired || _system.IsCapo(i) ? ""
                        : "  Rekrut $" + def.hireCost.ToString("N0"));
                if (_loyaltyFills[i] != null)
                {
                    var fr = _loyaltyFills[i].rectTransform;
                    fr.sizeDelta = new Vector2(
                        520f * loyalty / 100f, 14f);
                    _loyaltyFills[i].color =
                        !hired ? new Color(0.45f, 0.45f, 0.50f) :
                        loyalty > 50f ? new Color(0.30f, 0.80f, 0.35f) :
                        loyalty > LieutenantSystem.LowLoyaltyWarning
                            ? new Color(0.95f, 0.70f, 0.15f)
                            : new Color(0.92f, 0.25f, 0.20f);
                }
                if (_xpFills[i] != null)
                    _xpFills[i].rectTransform.sizeDelta = new Vector2(
                        520f * _system.XpProgress01(i), 12f);
                if (_skillButtons[i] != null)
                {
                    bool canSkill = hired || _system.IsCapo(i);
                    _skillButtons[i].interactable = canSkill;
                    _skillButtonLabels[i].text = canSkill
                        ? "SKILL" + (_system.SkillPointsOf(i) > 0
                            ? " (" + _system.SkillPointsOf(i) + " poin)"
                            : "")
                        : "SKILL";
                    _skillButtons[i].GetComponent<Image>().color =
                        canSkill && _system.SkillPointsOf(i) > 0
                            ? new Color(0.62f, 0.44f, 0.08f)
                            : new Color(0.30f, 0.26f, 0.20f);
                }
                string label;
                bool interactable;
                if (_system.IsCapo(i)) { label = "CAPO"; interactable = false; }
                else if (!hired)
                {
                    label = "REKRUT\n$" + def.hireCost.ToString("N0");
                    interactable = _system.CanHire(i, out _);
                }
                else if (TargetBuilding != null && assigned == TargetBuilding)
                { label = "LEPAS TUGAS"; interactable = true; }
                else if (TargetBuilding != null)
                { label = "TUGASKAN\nKE SINI"; interactable = true; }
                else if (assigned != null)
                { label = "LEPAS TUGAS"; interactable = true; }
                else { label = "ISTIRAHAT\n+LOYALITAS"; interactable = false; }
                _rowButtonLabels[i].text = label;
                _rowButtons[i].interactable = interactable;
                _rowButtons[i].GetComponent<Image>().color =
                    _system.IsCapo(i) ? new Color(0.55f, 0.42f, 0.08f) :
                    assigned != null ? new Color(0.14f, 0.42f, 0.20f) :
                    hired ? new Color(0.30f, 0.22f, 0.48f)
                          : new Color(0.42f, 0.20f, 0.14f);
            }
            if (IsSuccessionVisible) RebuildSuccessionList();
            if (IsSkillTreeOpen) RefreshSkillPanel();
        }

        // ------------------------------------------------------------ potret
        static readonly Sprite[] _portraits =
            new Sprite[LieutenantSystem.Definitions.Length];

        /// <summary>
        /// Potret letnan dari CharacterPortraitDatabase
        /// (Assets/_Project/Art/Portraits/<id>.png); bila file
        /// hilang, database memberi siluet poster gelap.
        /// </summary>
        static Image MakePortrait(Transform parent,
                                  LieutenantSystem.Definition def, float size)
        {
            int index = System.Array.IndexOf(
                LieutenantSystem.Definitions, def);
            if (_portraits[index] == null)
                _portraits[index] =
                    CharacterPortraitDatabase.GetPortrait(def.id) ??
                    DrawPortrait(def);
            var go = new GameObject("Potret_" + def.id,
                typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.sprite = _portraits[index];
            image.preserveAspect = true;
            return image;
        }

        static Sprite DrawPortrait(LieutenantSystem.Definition def)
        {
            const int S = 96;
            var tex = new Texture2D(S, S, TextureFormat.RGBA32, false);
            var hair = new[]
            {
                new Color(0.08f, 0.06f, 0.05f), new Color(0.16f, 0.10f, 0.06f),
                new Color(0.35f, 0.35f, 0.36f), new Color(0.10f, 0.07f, 0.05f),
                new Color(0.12f, 0.09f, 0.06f), new Color(0.30f, 0.12f, 0.06f),
                new Color(0.20f, 0.16f, 0.12f), new Color(0.08f, 0.06f, 0.08f),
            }[def.portraitStyle % 8];
            for (int y = 0; y < S; y++)
            for (int x = 0; x < S; x++)
            {
                // Latar gradasi + bingkai emas.
                Color c = Color.Lerp(def.portraitColor * 0.55f,
                                     def.portraitColor, y / (float)S);
                if (x < 3 || y < 3 || x >= S - 3 || y >= S - 3)
                    c = new Color(0.85f, 0.65f, 0.20f);
                float dx = x - 48f;
                // Bahu / pakaian.
                if (y < 30 && Mathf.Abs(dx) < 34f - (30 - y) * 0.25f)
                    c = def.suitColor;
                if (y < 26 && Mathf.Abs(dx) < 7f) // kemeja/kerah
                    c = new Color(0.92f, 0.90f, 0.85f);
                if (def.portraitStyle == 6 && y < 22 && Mathf.Abs(dx) < 3f)
                    c = new Color(0.65f, 0.10f, 0.14f); // dasi merah
                // Leher + kepala.
                if (y >= 26 && y < 38 && Mathf.Abs(dx) < 8f) c = def.skinColor * 0.9f;
                float headDist = Mathf.Sqrt(dx * dx / 1.15f +
                                            (y - 58f) * (y - 58f));
                if (headDist < 21f) c = def.skinColor;
                // Rambut atas; gaya 1/5 rambut panjang di sisi.
                if (headDist < 22f && y > 68f) c = hair;
                if ((def.portraitStyle == 1 || def.portraitStyle == 5) &&
                    y > 34 && y < 72 && Mathf.Abs(dx) > 17f &&
                    Mathf.Abs(dx) < 25f) c = hair;
                // Mata / kacamata / kacamata hitam.
                if (y >= 58 && y <= 61 &&
                    ((x >= 38 && x <= 43) || (x >= 53 && x <= 58)))
                    c = new Color(0.08f, 0.06f, 0.05f);
                if (def.portraitStyle == 0 && y >= 56 && y <= 63 &&
                    x >= 34 && x <= 62)
                    c = new Color(0.05f, 0.05f, 0.07f); // sunglasses
                if ((def.portraitStyle == 1 || def.portraitStyle == 2) &&
                    y >= 55 && y <= 64 &&
                    ((x >= 35 && x <= 46) || (x >= 50 && x <= 61)) &&
                    (y == 55 || y == 64 || x == 35 || x == 46 ||
                     x == 50 || x == 61))
                    c = new Color(0.15f, 0.15f, 0.17f); // bingkai kacamata
                // Hidung + mulut.
                if (x >= 47 && x <= 49 && y >= 50 && y <= 55)
                    c = def.skinColor * 0.82f;
                if (y >= 44 && y <= 46 && x >= 42 && x <= 54)
                    c = new Color(0.45f, 0.20f, 0.16f);
                // Jenggot/kumis gaya 0 & 2.
                if (def.portraitStyle == 0 && headDist < 21f && y < 48)
                    c = hair;
                if (def.portraitStyle == 2 && y >= 47 && y <= 50 &&
                    x >= 40 && x <= 56) c = hair;
                // Topi koboi gaya 3, topi cap gaya 4, helm gaya 7.
                if (def.portraitStyle == 3 && y >= 72 && y <= 76 &&
                    Mathf.Abs(dx) < 32f)
                    c = new Color(0.55f, 0.38f, 0.18f);
                if (def.portraitStyle == 3 && y > 76 && y < 90 &&
                    Mathf.Abs(dx) < 17f)
                    c = new Color(0.62f, 0.44f, 0.22f);
                if (def.portraitStyle == 4 && y >= 70 && y <= 82 &&
                    headDist < 24f)
                    c = new Color(0.14f, 0.30f, 0.55f);
                if (def.portraitStyle == 4 && y >= 68 && y <= 71 &&
                    x >= 48 && x <= 76)
                    c = new Color(0.14f, 0.30f, 0.55f);
                if (def.portraitStyle == 7 && y >= 70 && y <= 86 &&
                    headDist < 25f)
                    c = new Color(0.95f, 0.72f, 0.12f);
                if (def.portraitStyle == 7 && y >= 68 && y <= 71 &&
                    Mathf.Abs(dx) < 27f)
                    c = new Color(0.95f, 0.72f, 0.12f);
                // Anting emas gaya 5.
                if (def.portraitStyle == 5 && y >= 50 && y <= 54 &&
                    (x == 27 || x == 68))
                    c = new Color(0.95f, 0.78f, 0.25f);
                tex.SetPixel(x, y, c);
            }
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, S, S),
                                 new Vector2(0.5f, 0.5f));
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
            UiTheme.StyleButton(go.GetComponent<Button>(),
                UiTheme.Slate,
                new Color(UiTheme.MutedAccent(color).r,
                          UiTheme.MutedAccent(color).g,
                          UiTheme.MutedAccent(color).b, 0.75f));
            var text = MakeText(go.transform, label, 28, UiTheme.Ink,
                                TextAnchor.MiddleCenter);
            var tr = text.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            return go.GetComponent<Button>();
        }
    }
}
