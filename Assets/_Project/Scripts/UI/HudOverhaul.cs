using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// HUD OVERHAUL (v7): tema kartel Meksiko modern / UI taktis.
    /// Bootstrap runtime setelah scene Main load: TIDAK menghapus
    /// fitur/onClick/script manager Tahap 1-54. Tombol HUD existing
    /// DIPINDAHKAN (reparent, bukan clone) ke 4 drawer
    /// (BANGUN/MANAJEMEN/OPERASI/LAPORAN) + menu PAUSE, sehingga
    /// semua onClick asli tetap jalan. Panel modal existing tetap
    /// dipakai, dipusatkan, dibatasi ukurannya, diberi ScrollRect
    /// + tombol Tutup X yang memanggil tombol TUTUP aslinya.
    ///
    /// Deadlock modal: selama LayarSuksesiCapo (PILIH CAPO) /
    /// PanelSkillLetnan / ModalLetnan tampil, kartu TUTORIAL +
    /// sorot + panah + dialog cerita disembunyikan (gerbang modal);
    /// tutorial baru muncul setelah modal Capo ditutup.
    /// Panel transparan/dekoratif dibuat raycastTarget=false agar
    /// tidak memblokir tap; EventSystem + GraphicRaycaster diaudit.
    ///
    /// Canvas existing 1280x720 (bukan 1920x1080): ukuran di sini
    /// dalam unit canvas itu; tombol drawer 60 unit = 90px pada
    /// skala 1920x1080, kartu drawer 84-140 unit. Font memakai
    /// UnityEngine.UI.Text (LegacyRuntime) seperti UI lama —
    /// bukan TMP — dengan best-fit agar terbaca di HP.
    /// </summary>
    public class HudOverhaul : MonoBehaviour
    {
        public static HudOverhaul Instance { get; private set; }
        /// <summary>True saat modal Capo/Skill/Letnan terbuka:
        /// tutorial wajib menunggu (anti tumpuk/deadlock).</summary>
        public static bool ModalGateOpen { get; private set; }
        public bool IsBuilt { get; private set; }
        public int OpenDrawerIndex { get; private set; } = -1;
        public List<string> UnmappedButtons { get; } =
            new List<string>();

        // Palet wajib rombak estetika (UiTheme terpusat).
        static readonly Color Obsidian = UiTheme.Obsidian;
        static readonly Color ObsidianSoft = UiTheme.ObsidianSoft;
        static readonly Color CardBg = UiTheme.Slate;
        static readonly Color Gold = UiTheme.Gold;           // #D4A64A
        static readonly Color Terracotta = UiTheme.Crimson;  // #C94238
        static readonly Color Ink = UiTheme.Ink;

        Canvas _canvas;
        Transform _root;          // HudOverhaulRoot di bawah Canvas/SafeArea
        Transform _host;          // SafeArea bila ada, selain itu Canvas
        GameObject _drawerPanel;
        GameObject _pausePanel;
        readonly GameObject[] _drawerContents = new GameObject[4];
        readonly Button[] _drawerButtons = new Button[4];
        // tab content per drawer: nama tab -> content transform
        readonly Dictionary<string, Transform> _tabContents =
            new Dictionary<string, Transform>();
        readonly Dictionary<string, List<GameObject>> _tabPages =
            new Dictionary<string, List<GameObject>>();
        Text _cleanText, _dirtyText, _heatText, _statusText;
        Image _heatFill;
        readonly Image[] _starIcons = new Image[5];
        // Toast notifikasi: fade-out otomatis 4-5 detik.
        class ToastState
        {
            public GameObject go;
            public CanvasGroup group;
            public string lastText = "";
            public float shownAt;
            public bool wasActive;
        }
        readonly List<ToastState> _toasts = new List<ToastState>();
        BuildingPlacementSystem _placement;
        RoadPlacementSystem _roads;
        GameObject _roadPasang, _roadBatal;
        GameObject _succession, _skillPanel, _letnanModal;
        // Modal existing yang disiapkan PrepareModal (tombol
        // Back Android menutup yang paling atas).
        readonly List<GameObject> _modals = new List<GameObject>();
        GameObject _menuButton;
        GameObject _tutorialCard, _tutorialHighlight, _tutorialArrow;
        GameObject _storyDialog;
        readonly List<GameObject> _floatingButtons =
            new List<GameObject>();
        // Grup dinamis yang diisolasi nested Canvas (optimasi):
        // ticker banner + minimap + radio bergerak/berubah tiap
        // frame; tanpa isolasi rebuild-nya menyeret seluruh HUD.
        readonly List<GameObject> _dynamicGroups =
            new List<GameObject>();
        float _refreshTimer;
        // Cache nilai bar atas: teks hanya diformat/di-set ulang
        // bila nilainya benar-benar berubah (anti alokasi).
        int _lastClean = int.MinValue;
        int _lastDirty = int.MinValue;
        int _lastHeatShown = int.MinValue;
        int _lastStars = -1;
        float _lastHeatFill = -1f;
        int _lastKurs10 = int.MinValue;
        int _lastDronePct = int.MinValue;
        int _lastSelamPct = int.MinValue;
        int _lastSamaran = int.MinValue;

        static readonly string[] DrawerNames =
            { "BANGUN", "MANAJEMEN", "OPERASI", "LAPORAN" };
        static readonly string[][] DrawerTabs =
        {
            new string[0], // BANGUN: dock geser langsung
            new[] { "Riset", "Letnan", "WaliKota", "Diplomasi",
                    "Kripto", "Intel", "PosJaga" },
            new[] { "Kontrak", "EksporGlobal", "RuteUdara",
                    "RuteLaut", "Drone&Media", "Bencana&Vassal" },
            new[] { "Analitik", "DailyLedger", "Koran", "Codex",
                    "Pencapaian" },
        };

        // Pemetaan tombol existing -> "drawer/tab" (tab kosong =
        // dock BANGUN / menu PAUSE).
        static readonly Dictionary<string, string> ButtonMap =
            new Dictionary<string, string>
        {
            // BANGUN dock
            { "TombolPilihFARM", "0/" },
            { "TombolPilihLAB", "0/" }, { "TombolPilihGUDANG", "0/" },
            { "TombolPilihLAUNDRY", "0/" }, { "TombolPilihEXPORT", "0/" },
            { "TombolPilihPACKING", "0/" }, { "TombolPilihALPUKAT", "0/" },
            { "TombolPilihBENSIN", "0/" }, { "TombolPilihTEKSTIL", "0/" },
            { "TombolPilihPISTA", "0/" }, { "TombolPilihHELIPAD", "0/" },
            { "TombolPilihCOVE", "0/" }, { "TombolPilihKRIPTO", "0/" },
            { "TombolPilihSAFE", "0/" }, { "TombolPilihPEMADAM", "0/" },
            { "TombolPilihAIR", "0/" }, { "TombolPilihKERETA", "0/" },
            { "TombolPilihDRONE", "0/" }, { "TombolPilihMEDIA", "0/" },
            { "TombolPilihJALANAN", "0/" },
            { "TombolJalanTanah", "0/" }, { "TombolJalanAspal", "0/" },
            { "TombolTruck", "0/" },
            // MANAJEMEN
            { "TombolRiset", "1/Riset" },
            { "TombolLetnan", "1/Letnan" },
            { "TombolWaliKota", "1/WaliKota" },
            { "TombolKota", "1/WaliKota" },        // tak terpetakan: kota->WaliKota
            { "TombolDiplomasi", "1/Diplomasi" },
            { "TombolKripto", "1/Kripto" },
            { "TombolBank", "1/Kripto" },          // tak terpetakan: keuangan->Kripto
            { "TombolIntel", "1/Intel" },
            { "TombolPetaTaktis", "1/Intel" },     // tak terpetakan: peta->Intel
            { "TombolPosJaga", "1/PosJaga" },
            // OPERASI
            { "TombolKontrak", "2/Kontrak" },
            { "TombolSamaran", "2/Kontrak" },      // samaran kiriman->Kontrak
            { "TombolEksporGlobal", "2/EksporGlobal" },
            { "TombolUdara", "2/RuteUdara" },
            { "TombolLaut", "2/RuteLaut" },
            { "TombolDroneMedia", "2/Drone&Media" },
            { "TombolBencanaVassal", "2/Bencana&Vassal" },
            { "TombolSafeHouse", "2/Bencana&Vassal" }, // panel safe house->Operasi
            // LAPORAN
            { "TombolAnalitik", "3/Analitik" },
            { "ChipJamCuaca", "3/Analitik" },      // jam/cuaca->Analitik
            { "PanelBintangTeror", "3/Analitik" }, // info teror->Analitik
            { "TombolLedger", "3/DailyLedger" },
            { "TombolKoran", "3/Koran" },
            { "TombolCodex", "3/Codex" },
            { "TrackerCerita", "3/Codex" },        // tracker misi->Codex
            { "ChipPencapaian", "3/Pencapaian" },
            { "TombolMisiHarian", "3/Pencapaian" },// misi harian->Pencapaian
            // PAUSE / MENU gerigi
            { "TombolSkenario", "P/" }, { "TombolLegacy", "P/" },
            { "TombolBranding", "P/" }, { "TombolSimpanMuat", "P/" },
            { "TombolPengaturan", "P/" }, { "TombolTutorial", "P/" },
            { "TombolOffline", "P/" },
        };

        // Banner/toast -> zona ticker di bawah bar atas.
        static readonly string[] TickerNames =
        {
            "RaidBanner", "BannerRival", "ToastAncaman",
            "BannerTerorNasional", "BannerPosJaga", "ChipPeristiwaDunia",
            "BannerPeristiwaDunia", "BannerBadaiPasir",
            "BannerPengkhianatan", "ToastNaikLevel", "ToastPencapaian",
            "BannerIntel", "BannerKripto", "BannerAksiKamera",
            "ToastSimpan",
        };

        [RuntimeInitializeOnLoadMethod(
            RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(),
                          LoadSceneMode.Single);
        }

        static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != "Main") return;
            if (FindFirstObjectByType<HudOverhaul>() != null) return;
            var go = new GameObject("HudOverhaulBootstrap");
            go.AddComponent<HudOverhaul>();
        }

        void Awake() => Instance = this;
        void OnDestroy() { if (Instance == this) Instance = null; }

        IEnumerator Start()
        {
            // Beri UI Tahap 1-54 (Awake/Start Init) selesai dulu.
            yield return null;
            yield return null;
            BuildNow(null);
        }

        void Update()
        {
            if (!IsBuilt) return;
            // Tombol Back Android = Escape.
            if (Input.GetKeyDown(KeyCode.Escape)) HandleBack();
            TickToasts();
            EnforceFloatingGate();
            _refreshTimer += Time.unscaledDeltaTime;
            if (_refreshTimer >= 0.25f)
            {
                _refreshTimer = 0f;
                RefreshTopBar();
                ApplyFeatureLocks();
            }
        }

        /// <summary>
        /// Back Android di gameplay: batalkan placement/mode
        /// jalan, tutup modal paling atas, tutup drawer/menu
        /// pause; bila tidak ada yang terbuka, buka Pause Menu.
        /// Layar suksesi Capo tidak bisa dilewati Back.
        /// </summary>
        public void HandleBack()
        {
            if (ModalGateOpen && IsActive(_succession)) return;
            var placement =
                FindFirstObjectByType<BuildingPlacementSystem>();
            if (placement != null && placement.IsPlacing)
            {
                placement.CancelPlacement();
                return;
            }
            var roads = FindFirstObjectByType<RoadPlacementSystem>();
            if (roads != null && roads.RoadModeActive)
            {
                roads.SetRoadMode(roads.ActiveKind, false);
                return;
            }
            // Modal aktif paling atas (sibling terakhir).
            GameObject top = null;
            int topIndex = -1;
            foreach (var modal in _modals)
            {
                if (modal == null || !modal.activeInHierarchy)
                    continue;
                int idx = modal.transform.GetSiblingIndex();
                if (idx > topIndex) { topIndex = idx; top = modal; }
            }
            if (top != null)
            {
                var x = top.transform.Find("TutupXOverhaul");
                var btn = x != null ? x.GetComponent<Button>()
                                    : null;
                if (btn != null) btn.onClick.Invoke();
                else top.SetActive(false);
                return;
            }
            if (_pausePanel != null && _pausePanel.activeSelf)
            {
                TogglePause();
                return;
            }
            if (OpenDrawerIndex >= 0)
            {
                CloseDrawers();
                return;
            }
            TogglePause();
        }

        void LateUpdate()
        {
            if (!IsBuilt) return;
            EnforceModalGate();
            EnforceFloatingGate();
        }

        /// <summary>
        /// Gerbang modal anti-deadlock: Capo/Skill/Letnan tampil
        /// sendirian; tutorial + dialog cerita menunggu sampai
        /// modal itu ditutup (Pilih/Konfirmasi/TUTUP ditekan).
        /// Dijalankan di LateUpdate agar menang atas Refresh
        /// berkala GuidedTutorialUI/StoryDialogueUI.
        /// </summary>
        public void EnforceModalGate()
        {
            ModalGateOpen =
                IsActive(_succession) || IsActive(_skillPanel) ||
                IsActive(_letnanModal);
            if (!ModalGateOpen) return;
            if (_tutorialCard != null) _tutorialCard.SetActive(false);
            if (_tutorialHighlight != null)
                _tutorialHighlight.SetActive(false);
            if (_tutorialArrow != null) _tutorialArrow.SetActive(false);
            if (_storyDialog != null && _storyDialog.activeSelf)
                _storyDialog.SetActive(false);
            if (_succession != null && _succession.activeSelf)
                _succession.transform.SetAsLastSibling();
        }

        static bool IsActive(GameObject go) =>
            go != null && go.activeInHierarchy;

        // ------------------------------------------------------ bangun
        /// <summary>Bangun overhaul (juga dipanggil perekam preview).</summary>
        public void BuildNow(Canvas canvas)
        {
            if (IsBuilt) return;
            Instance = this; // juga untuk perekam edit-mode
            if (canvas == null)
            {
                foreach (var c in FindObjectsByType<Canvas>(
                             FindObjectsSortMode.None))
                    if (c.isRootCanvas && c.name == "Canvas")
                        canvas = c;
                if (canvas == null)
                    canvas = FindFirstObjectByType<Canvas>();
            }
            if (canvas == null) return;
            _canvas = canvas;
            AuditInput(canvas);

            var safe = canvas.transform.Find("SafeArea");
            _host = safe != null ? safe : canvas.transform;

            var rootGo = new GameObject("HudOverhaulRoot",
                typeof(RectTransform));
            rootGo.transform.SetParent(_host, false);
            Stretch((RectTransform)rootGo.transform);
            _root = rootGo.transform;

            BuildTopBar();
            BuildStatusStrip();
            BuildDrawerPanel();
            BuildPausePanel();
            BuildBottomBar();

            // Inventaris anak langsung host (sebelum dipindah).
            var children = new List<Transform>();
            for (int i = 0; i < _host.childCount; i++)
                children.Add(_host.GetChild(i));

            var modals = new List<GameObject>();
            foreach (var child in children)
            {
                if (child == _root) continue;
                string name = child.name;
                if (ButtonMap.TryGetValue(name, out string dest))
                {
                    MoveToDestination(child, dest);
                    continue;
                }
                switch (name)
                {
                    case "TombolSuap":     // masuk bar atas
                        break;
                    case "TombolBangun":   // duplikat tombol drawer
                        // BANGUN lama (placement default tanpa
                        // harga): sembunyikan, daftar bangunan
                        // langsung tampil di drawer.
                        child.gameObject.SetActive(false);
                        SetRaycast(child, false);
                        break;
                    case "HUDPanel":       // diganti bar atas baru
                    case "BarKontrolWaktu":// isinya sudah dipindah
                        child.gameObject.SetActive(false);
                        SetRaycast(child, false);
                        break;
                    case "PanelMinimap": PlaceMinimap(child); break;
                    case "WidgetRadioMeksiko": PlaceRadio(child); break;
                    case "DialogCerita":
                        _storyDialog = child.gameObject;
                        PlaceStoryDialog(child);
                        break;
                    case "KartuTutorial":
                        _tutorialCard = child.gameObject;
                        PlaceTutorialCard(child);
                        break;
                    case "SorotTutorial":
                        _tutorialHighlight = child.gameObject; break;
                    case "PanahTutorial":
                        _tutorialArrow = child.gameObject; break;
                    case "LayarSuksesiCapo":
                        _succession = child.gameObject; break;
                    case "PanelSkillLetnan":
                        _skillPanel = child.gameObject;
                        modals.Add(child.gameObject); break;
                    case "ModalLetnan":
                        _letnanModal = child.gameObject;
                        modals.Add(child.gameObject); break;
                    case "TombolPasang":
                    case "TombolBatal":
                        RestyleCard(child, 190f, 64f);
                        UiTheme.StyleButton(
                            child.GetComponent<Button>(),
                            name == "TombolPasang"
                                ? new Color(UiTheme.Emerald.r,
                                            UiTheme.Emerald.g,
                                            UiTheme.Emerald.b, 0.95f)
                                : new Color(UiTheme.Crimson.r,
                                            UiTheme.Crimson.g,
                                            UiTheme.Crimson.b, 0.95f),
                            UiTheme.GoldSoft, pill: true);
                        // Sembunyi sampai placement aktif
                        // (EnforceFloatingGate yang mengatur).
                        child.gameObject.SetActive(false);
                        _floatingButtons.Add(child.gameObject);
                        break;
                    default:
                        if (IsTicker(name)) PlaceTicker(child);
                        else if (IsModalPanel(child))
                            modals.Add(child.gameObject);
                        else if (child.GetComponent<Button>() != null)
                        {
                            // Tombol tak terpetakan: jangan hilang.
                            UnmappedButtons.Add(name);
                            MoveToDestination(child, "1/Riset");
                        }
                        else SetRaycast(child, false);
                        break;
                }
            }

            // Tombol di canvas foto + suap masuk bar atas.
            AdoptTopBarButtons(children);
            _modals.AddRange(modals);
            foreach (var modal in modals) PrepareModal(modal);
            if (_succession != null)
                StyleDossier(_succession.transform);

            ScrubDebugText();
            AuditRaycasts();
            OrderSiblings(modals);
            IsolateDynamicCanvases();
            RefreshTopBar();
            EnforceModalGate();
            IsBuilt = true;
            ApplyFeatureLocks();
            Debug.Log("HUD_OVERHAUL_BUILT unmapped=" +
                      string.Join(",", UnmappedButtons));
        }

        void AuditInput(Canvas canvas)
        {
            if (canvas.GetComponent<GraphicRaycaster>() == null)
                canvas.gameObject.AddComponent<GraphicRaycaster>();
            var es = FindFirstObjectByType<EventSystem>();
            if (es == null)
            {
                var go = new GameObject("EventSystem",
                    typeof(EventSystem), typeof(StandaloneInputModule));
                es = go.GetComponent<EventSystem>();
            }
            // activeInputHandler proyek = Input Manager lama (0),
            // jadi StandaloneInputModule adalah modul yang benar.
            if (es.GetComponent<StandaloneInputModule>() == null)
                es.gameObject.AddComponent<StandaloneInputModule>();
            Debug.Log("HUD_OVERHAUL_INPUT eventSystem=" + es.name +
                      " module=StandaloneInputModule raycaster=OK");
        }

        // ------------------------------------------------------ bar atas
        void BuildTopBar()
        {
            // Bar atas terpadu: obsidian gradasi, garis emas tipis
            // di bawah, isi pill status (uang/heat) + tombol waktu.
            var bar = Panel(_root, "BarAtas", Obsidian, true);
            Place(bar, new Vector2(0f, 1f), new Vector2(1f, 1f),
                  new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 60f));
            var barImg = bar.GetComponent<Image>();
            barImg.sprite = UiTheme.GradientPanel;
            barImg.type = Image.Type.Sliced;
            var line = Panel(bar.transform, "GarisEmas", Gold, false);
            Place(line, new Vector2(0f, 0f), new Vector2(1f, 0f),
                  new Vector2(0f, 0f), Vector2.zero, new Vector2(0f, 2f));

            // Pill CleanCash: ikon koin emerald + nominal.
            var cleanPill = MakePill(bar.transform, "PillClean",
                12f, 190f, UiTheme.Emerald);
            UiTheme.AddIcon(cleanPill, "IkonKoin", UiTheme.IconCoin,
                UiTheme.Emerald, new Vector2(0f, 0.5f),
                new Vector2(24f, 0f), new Vector2(28f, 28f));
            _cleanText = MakeText(cleanPill, "CleanCash", "CLEAN $0",
                20, new Color(0.62f, 0.95f, 0.74f),
                TextAnchor.MiddleLeft);
            _cleanText.resizeTextForBestFit = true;
            _cleanText.resizeTextMinSize = 14;
            _cleanText.resizeTextMaxSize = 20;
            _cleanText.horizontalOverflow =
                HorizontalWrapMode.Overflow;
            Place(_cleanText.rectTransform, new Vector2(0f, 0.5f),
                  new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                  new Vector2(46f, 0f), new Vector2(138f, 40f));

            // Pill DirtyCash: ikon koper emas kusam.
            var dirtyPill = MakePill(bar.transform, "PillDirty",
                210f, 190f, Gold);
            UiTheme.AddIcon(dirtyPill, "IkonKoper", UiTheme.IconCase,
                new Color(0.92f, 0.72f, 0.42f), new Vector2(0f, 0.5f),
                new Vector2(24f, 0f), new Vector2(30f, 30f));
            _dirtyText = MakeText(dirtyPill, "DirtyCash", "DIRTY $0",
                20, new Color(0.98f, 0.78f, 0.52f),
                TextAnchor.MiddleLeft);
            _dirtyText.resizeTextForBestFit = true;
            _dirtyText.resizeTextMinSize = 14;
            _dirtyText.resizeTextMaxSize = 20;
            _dirtyText.horizontalOverflow =
                HorizontalWrapMode.Overflow;
            Place(_dirtyText.rectTransform, new Vector2(0f, 0.5f),
                  new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                  new Vector2(46f, 0f), new Vector2(138f, 40f));

            // Pill Heat & Bintang Teror: meter + 5 ikon bintang.
            var heatPill = MakePill(bar.transform, "PillHeat",
                408f, 188f, Terracotta);
            UiTheme.AddIcon(heatPill, "IkonPerisai",
                UiTheme.IconShield, Terracotta,
                new Vector2(0f, 0.5f), new Vector2(22f, 0f),
                new Vector2(24f, 28f));
            _heatText = MakeText(heatPill, "HeatBintang", "HEAT 0",
                18, Ink, TextAnchor.MiddleLeft);
            Place(_heatText.rectTransform, new Vector2(0f, 0.5f),
                  new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                  new Vector2(42f, 10f), new Vector2(92f, 24f));
            for (int i = 0; i < 5; i++)
                _starIcons[i] = UiTheme.AddIcon(heatPill,
                    "BintangTeror" + i, UiTheme.IconStar,
                    new Color(0.35f, 0.33f, 0.30f, 0.9f),
                    new Vector2(0f, 0.5f),
                    new Vector2(126f + i * 12f, 10f),
                    new Vector2(13f, 13f));
            var heatBg = Panel(heatPill, "HeatBarBg",
                new Color(0.16f, 0.16f, 0.18f, 0.95f), false);
            Place(heatBg, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                  new Vector2(0f, 0.5f), new Vector2(42f, -12f),
                  new Vector2(140f, 8f));
            heatBg.GetComponent<Image>().sprite = UiTheme.Track;
            heatBg.GetComponent<Image>().type = Image.Type.Sliced;
            var fillGo = Panel(heatBg.transform, "HeatFill",
                Terracotta, false);
            Stretch(fillGo);
            _heatFill = fillGo.GetComponent<Image>();
            _heatFill.sprite = UiTheme.Track;
            _heatFill.type = Image.Type.Filled;
            _heatFill.fillMethod = Image.FillMethod.Horizontal;
            _heatFill.fillAmount = 0f;
        }

        Transform MakePill(Transform parent, string name, float x,
                           float width, Color accent)
        {
            var pill = Panel(parent, name, CardBg, false);
            Place(pill, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                  new Vector2(0f, 0.5f), new Vector2(x, 0f),
                  new Vector2(width, 46f));
            UiTheme.StylePanel(pill.gameObject, CardBg,
                new Color(accent.r, accent.g, accent.b, 0.65f),
                pill: false, shadow: false);
            return pill.transform;
        }

        void BuildStatusStrip()
        {
            var strip = Panel(_root, "BarStatusTipis", ObsidianSoft, false);
            Place(strip, new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(12f, -64f),
                  new Vector2(680f, 30f));
            UiTheme.StylePanel(strip.gameObject, ObsidianSoft,
                UiTheme.GoldSoft, pill: false, shadow: false);
            _statusText = MakeText(strip.transform, "StatusTeks", "",
                16, new Color(0.85f, 0.88f, 0.80f),
                TextAnchor.MiddleLeft);
            Stretch(_statusText.rectTransform);
            _statusText.rectTransform.offsetMin = new Vector2(16f, 0f);
        }

        void AdoptTopBarButtons(List<Transform> hostChildren)
        {
            var bar = _root.Find("BarAtas");
            // Waktu Pause/1x/2x/3x dari BarKontrolWaktu existing.
            var timeBar = FindHostChild(hostChildren, "BarKontrolWaktu");
            float x = 604f;
            if (timeBar != null)
            {
                var kids = new List<Transform>();
                for (int i = 0; i < timeBar.childCount; i++)
                    kids.Add(timeBar.GetChild(i));
                foreach (var kid in kids)
                {
                    if (kid.name == "TombolAnalitik")
                    {
                        MoveToDestination(kid, "3/Analitik");
                        continue;
                    }
                    kid.SetParent(bar, false);
                    var rt = (RectTransform)kid;
                    float w = kid.name.EndsWith("0") ? 84f : 52f;
                    Place(rt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                          new Vector2(0f, 0.5f), new Vector2(x, 0f),
                          new Vector2(w, 46f));
                    RestyleCard(kid, w, 46f);
                    x += w + 6f;
                }
            }
            // Foto (canvas mode foto) + Suap Cepat + Menu/Pause.
            var foto = FindInScene("TombolModeFoto");
            if (foto != null)
            {
                foto.SetParent(bar, false);
                Place((RectTransform)foto, new Vector2(1f, 0.5f),
                      new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                      new Vector2(-308f, 0f), new Vector2(84f, 46f));
                RestyleCard(foto, 84f, 46f);
                SetLabel(foto, "FOTO");
                UiTheme.AddIcon(foto, "IkonKamera",
                    UiTheme.IconCamera, Gold,
                    new Vector2(0.5f, 1f), new Vector2(0f, -13f),
                    new Vector2(16f, 16f));
                // Label FOTO turun sedikit di bawah ikon.
                var fotoLabel =
                    foto.GetComponentInChildren<Text>(true);
                if (fotoLabel != null)
                {
                    fotoLabel.rectTransform.offsetMin =
                        new Vector2(8f, 2f);
                    fotoLabel.rectTransform.offsetMax =
                        new Vector2(-8f, -22f);
                }
            }
            var suap = FindHostChild(hostChildren, "TombolSuap");
            if (suap != null)
            {
                suap.SetParent(bar, false);
                Place((RectTransform)suap, new Vector2(1f, 0.5f),
                      new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                      new Vector2(-136f, 0f), new Vector2(164f, 46f));
                RestyleCard(suap, 164f, 46f);
            }
            var menu = MakeButton(bar, "TombolMenuPause", "≡ MENU",
                CardBg, 20);
            UiTheme.AccentBar(menu.gameObject, Terracotta);
            Place(menu.GetComponent<RectTransform>(),
                  new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                  new Vector2(1f, 0.5f), new Vector2(-12f, 0f),
                  new Vector2(116f, 46f));
            menu.onClick.AddListener(TogglePause);
            _menuButton = menu.gameObject;
        }

        public void RefreshTopBar()
        {
            // Dipanggil tiap 0,25 dtk: bandingkan nilai mentah
            // dulu, format + set .text hanya bila berubah agar
            // tidak ada alokasi string / rebuild teks sia-sia.
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
            {
                if (_cleanText != null && eco.CleanCash != _lastClean)
                {
                    _lastClean = eco.CleanCash;
                    _cleanText.text = "CLEAN $" +
                        _lastClean.ToString("N0");
                }
                int dirty = eco.TotalDirtyCash;
                if (_dirtyText != null && dirty != _lastDirty)
                {
                    _lastDirty = dirty;
                    _dirtyText.text = "DIRTY $" +
                        dirty.ToString("N0");
                }
                int heatShown = Mathf.RoundToInt(eco.GlobalHeat);
                int stars = Mathf.Clamp(eco.TerrorStars, 0, 5);
                if (_heatText != null &&
                    (heatShown != _lastHeatShown || stars != _lastStars))
                {
                    _lastHeatShown = heatShown;
                    _lastStars = stars;
                    _heatText.text = "HEAT " + heatShown;
                    for (int i = 0; i < _starIcons.Length; i++)
                        if (_starIcons[i] != null)
                            _starIcons[i].color = i < stars
                                ? Terracotta
                                : new Color(0.35f, 0.33f, 0.30f,
                                            0.9f);
                }
                float heatFill = eco.GlobalHeat / 100f;
                if (_heatFill != null &&
                    Mathf.Abs(heatFill - _lastHeatFill) > 0.001f)
                {
                    _lastHeatFill = heatFill;
                    _heatFill.fillAmount = heatFill;
                    _heatFill.color = Color.Lerp(Gold, Terracotta,
                        heatFill);
                }
            }
            if (_statusText != null)
            {
                var end = EndgameSmugglingSystem.Instance;
                var con = ConcealmentSystem.Instance;
                int kurs10 = end != null
                    ? Mathf.RoundToInt(end.PesoRate * 10f)
                    : int.MinValue;
                int dronePct = end != null
                    ? Mathf.RoundToInt(end.DroneProgress * 100f) : -1;
                int selamPct = end != null
                    ? Mathf.RoundToInt(end.SubProgress * 100f) : -1;
                int samaran = con != null
                    ? ConcealmentSystem.RatingFor(con.SelectedCover, 1)
                    : -1;
                if (kurs10 != _lastKurs10 ||
                    dronePct != _lastDronePct ||
                    selamPct != _lastSelamPct ||
                    samaran != _lastSamaran)
                {
                    _lastKurs10 = kurs10;
                    _lastDronePct = dronePct;
                    _lastSelamPct = selamPct;
                    _lastSamaran = samaran;
                    string kurs = end != null
                        ? end.PesoRate.ToString("F1") : "-";
                    string drone = end != null ? dronePct + "%" : "-";
                    string selam = end != null ? selamPct + "%" : "-";
                    string samaranTeks = con != null
                        ? samaran + "%" : "-";
                    _statusText.text = "KURS " + kurs +
                        " MXN/USD   •   DRONE " + drone +
                        "   •   SELAM " + selam +
                        "   •   SAMARAN " + samaranTeks;
                }
            }
        }

        // ------------------------------------------------------ drawer
        void BuildBottomBar()
        {
            var bottom = Panel(_root, "BarBawah",
                new Color(0f, 0f, 0f, 0f), false);
            var dockBg = Panel(bottom.transform, "LatarDock",
                Obsidian, false);
            Place(dockBg, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                  new Vector2(0.5f, 0f), new Vector2(150f, 4f),
                  new Vector2(772f, 68f));
            UiTheme.StylePanel(dockBg.gameObject, Obsidian,
                UiTheme.GoldSoft, pill: false);
            Place(bottom, new Vector2(0f, 0f), new Vector2(1f, 0f),
                  new Vector2(0f, 0f), Vector2.zero, new Vector2(0f, 76f));
            var group = new GameObject("GrupDrawer",
                typeof(RectTransform), typeof(HorizontalLayoutGroup),
                typeof(ContentSizeFitter));
            group.transform.SetParent(bottom.transform, false);
            var grt = (RectTransform)group.transform;
            grt.anchorMin = grt.anchorMax = new Vector2(0.5f, 0f);
            grt.pivot = new Vector2(0.5f, 0f);
            grt.anchoredPosition = new Vector2(150f, 8f);
            grt.sizeDelta = new Vector2(0f, 60f);
            var layout = group.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            layout.childAlignment = TextAnchor.MiddleCenter;
            group.GetComponent<ContentSizeFitter>().horizontalFit =
                ContentSizeFitter.FitMode.PreferredSize;
            for (int i = 0; i < 4; i++)
            {
                int index = i;
                var btn = MakeButton(group.transform,
                    "Drawer" + DrawerNames[i], DrawerNames[i],
                    CardBg, 21);
                // Garis emas aktif di bawah label drawer.
                var activeLine = Panel(btn.transform,
                    "GarisAktifDrawer", Gold, false);
                Place(activeLine, new Vector2(0.5f, 0f),
                      new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                      new Vector2(0f, 7f), new Vector2(64f, 4f));
                activeLine.GetComponent<Image>().sprite =
                    UiTheme.Track;
                activeLine.GetComponent<Image>().type =
                    Image.Type.Sliced;
                activeLine.gameObject.SetActive(false);
                var le = btn.gameObject.AddComponent<LayoutElement>();
                le.preferredWidth = 180f;
                le.preferredHeight = 60f;
                btn.onClick.AddListener(() => ToggleDrawer(index));
                _drawerButtons[i] = btn;
            }
        }

        void BuildDrawerPanel()
        {
            var panel = Panel(_root, "PanelDrawer", Obsidian, true);
            Place(panel, new Vector2(0f, 0f), new Vector2(1f, 0f),
                  new Vector2(0f, 0f), new Vector2(12f, 84f),
                  new Vector2(-24f, 176f));
            UiTheme.StylePanel(panel.gameObject, Obsidian,
                UiTheme.GoldSoft);
            var line = Panel(panel.transform, "GarisEmasDrawer",
                Gold, false);
            Place(line, new Vector2(0f, 1f), new Vector2(1f, 1f),
                  new Vector2(0f, 1f), Vector2.zero, new Vector2(0f, 2f));
            _drawerPanel = panel.gameObject;

            for (int d = 0; d < 4; d++)
            {
                var contentRoot = new GameObject(
                    "IsiDrawer" + DrawerNames[d], typeof(RectTransform));
                contentRoot.transform.SetParent(panel.transform, false);
                Stretch((RectTransform)contentRoot.transform);
                _drawerContents[d] = contentRoot;
                string[] tabs = DrawerTabs[d];
                if (tabs.Length == 0)
                {
                    var scroll = MakeHorizontalScroll(
                        contentRoot.transform, "DockBangun", 8f, 8f);
                    _tabContents[d + "/"] = scroll;
                }
                else
                {
                    var tabBar = new GameObject("TabBar",
                        typeof(RectTransform),
                        typeof(HorizontalLayoutGroup));
                    tabBar.transform.SetParent(contentRoot.transform,
                        false);
                    var trt = (RectTransform)tabBar.transform;
                    trt.anchorMin = new Vector2(0f, 1f);
                    trt.anchorMax = new Vector2(1f, 1f);
                    trt.pivot = new Vector2(0f, 1f);
                    trt.anchoredPosition = new Vector2(8f, -6f);
                    trt.sizeDelta = new Vector2(-16f, 46f);
                    var tl = tabBar.GetComponent<HorizontalLayoutGroup>();
                    tl.spacing = 6f;
                    tl.childControlWidth = true;
                    tl.childControlHeight = true;
                    tl.childForceExpandWidth = true;
                    tl.childForceExpandHeight = true;
                    _tabPages[d.ToString()] = new List<GameObject>();
                    for (int t = 0; t < tabs.Length; t++)
                    {
                        int drawer = d, tab = t;
                        var tabBtn = MakeButton(tabBar.transform,
                            "Tab" + tabs[t], tabs[t].ToUpperInvariant(),
                            CardBg, 16);
                        var tabLe = tabBtn.gameObject
                            .AddComponent<LayoutElement>();
                        tabLe.preferredHeight = 46f;
                        tabLe.minHeight = 46f;
                        tabBtn.onClick.AddListener(
                            () => ShowTab(drawer, tab));
                        var page = new GameObject("Halaman" + tabs[t],
                            typeof(RectTransform));
                        page.transform.SetParent(contentRoot.transform,
                            false);
                        var prt = (RectTransform)page.transform;
                        prt.anchorMin = Vector2.zero;
                        prt.anchorMax = Vector2.one;
                        prt.offsetMin = new Vector2(0f, 0f);
                        prt.offsetMax = new Vector2(0f, -56f);
                        var scroll = MakeHorizontalScroll(
                            page.transform, "Scroll" + tabs[t], 8f, 8f);
                        _tabContents[d + "/" + tabs[t]] = scroll;
                        _tabPages[d.ToString()].Add(page);
                        page.SetActive(t == 0);
                    }
                }
                contentRoot.SetActive(false);
            }
            _drawerPanel.SetActive(false);
        }

        Transform MakeHorizontalScroll(Transform parent, string name,
                                       float padX, float padY)
        {
            var viewport = Panel(parent, name + "Viewport",
                new Color(0f, 0f, 0f, 0.01f), true);
            Stretch(viewport);
            viewport.gameObject.AddComponent<Mask>().showMaskGraphic =
                false;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            var content = new GameObject(name + "Content",
                typeof(RectTransform), typeof(HorizontalLayoutGroup),
                typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            var crt = (RectTransform)content.transform;
            crt.anchorMin = new Vector2(0f, 0.5f);
            crt.anchorMax = new Vector2(0f, 0.5f);
            crt.pivot = new Vector2(0f, 0.5f);
            crt.anchoredPosition = Vector2.zero;
            var layout = content.GetComponent<HorizontalLayoutGroup>();
            layout.spacing = 10f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.padding = new RectOffset(
                (int)padX, (int)padX, (int)padY, (int)padY);
            layout.childAlignment = TextAnchor.MiddleLeft;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            var fitter = content.GetComponent<ContentSizeFitter>();
            fitter.horizontalFit =
                ContentSizeFitter.FitMode.PreferredSize;
            fitter.verticalFit =
                ContentSizeFitter.FitMode.PreferredSize;
            scroll.content = crt;
            scroll.viewport = viewport;
            scroll.horizontal = true;
            scroll.vertical = false;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 40f;
            return content.transform;
        }

        void BuildPausePanel()
        {
            var panel = Panel(_root, "PanelPauseMenu", Obsidian, true);
            Place(panel, new Vector2(1f, 0f), new Vector2(1f, 1f),
                  new Vector2(1f, 1f), new Vector2(-12f, -60f),
                  new Vector2(368f, -144f));
            UiTheme.StylePanel(panel.gameObject, Obsidian,
                UiTheme.GoldSoft);
            var title = MakeText(panel.transform, "JudulPause",
                "MENU KARTEL", 24, Gold, TextAnchor.MiddleLeft);
            Place(title.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(0f, 1f),
                  new Vector2(20f, -14f), new Vector2(260f, 36f));
            var close = MakeButton(panel.transform, "TutupPause", "✕",
                CardBg, 22);
            MakeRoundClose(close);
            Place(close.GetComponent<RectTransform>(),
                  new Vector2(1f, 1f), new Vector2(1f, 1f),
                  new Vector2(1f, 1f), new Vector2(-12f, -10f),
                  new Vector2(52f, 52f));
            close.onClick.AddListener(TogglePause);
            var list = new GameObject("DaftarPause",
                typeof(RectTransform), typeof(VerticalLayoutGroup),
                typeof(ContentSizeFitter));
            list.transform.SetParent(panel.transform, false);
            var lrt = (RectTransform)list.transform;
            lrt.anchorMin = new Vector2(0f, 1f);
            lrt.anchorMax = new Vector2(1f, 1f);
            lrt.pivot = new Vector2(0.5f, 1f);
            lrt.anchoredPosition = new Vector2(0f, -66f);
            lrt.sizeDelta = new Vector2(-32f, 0f);
            var layout = list.GetComponent<VerticalLayoutGroup>();
            layout.spacing = 10f;
            layout.padding = new RectOffset(16, 16, 0, 0);
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = false;
            layout.childForceExpandHeight = false;
            list.GetComponent<ContentSizeFitter>().verticalFit =
                ContentSizeFitter.FitMode.PreferredSize;
            _tabContents["P/"] = list.transform;
            _pausePanel = panel.gameObject;
            _pausePanel.SetActive(false);
        }

        // ------------------------------------------------------ interaksi
        public void ToggleDrawer(int index)
        {
            if (OpenDrawerIndex == index) CloseDrawers();
            else OpenDrawer(index);
        }

        public void OpenDrawer(int index)
        {
            if (_drawerPanel == null) return;
            OpenDrawerIndex = index;
            // Drawer BANGUN ringkas (kartu 84) agar tidak makan
            // sepertiga layar; drawer bertab tetap 176.
            var panelRt = (RectTransform)_drawerPanel.transform;
            panelRt.sizeDelta = new Vector2(panelRt.sizeDelta.x,
                index == 0 ? 104f : 176f);
            _drawerPanel.SetActive(true);
            _drawerPanel.transform.SetAsLastSibling();
            for (int i = 0; i < 4; i++)
            {
                _drawerContents[i].SetActive(i == index);
                SetDrawerActive(i, i == index);
            }
        }

        public void CloseDrawers()
        {
            OpenDrawerIndex = -1;
            if (_drawerPanel != null) _drawerPanel.SetActive(false);
            for (int i = 0; i < 4; i++) SetDrawerActive(i, false);
        }

        public void ShowTab(int drawer, int tab)
        {
            if (!_tabPages.TryGetValue(drawer.ToString(),
                    out var pages)) return;
            for (int i = 0; i < pages.Count; i++)
                pages[i].SetActive(i == tab);
            var content = _drawerContents[drawer];
            var tabBar = content != null
                ? content.transform.Find("TabBar") : null;
            if (tabBar != null)
                for (int i = 0; i < tabBar.childCount; i++)
                {
                    var img = tabBar.GetChild(i)
                        .GetComponent<Image>();
                    if (img != null)
                        img.color = i == tab
                            ? UiTheme.SlateLight : CardBg;
                    var label = tabBar.GetChild(i)
                        .GetComponentInChildren<Text>(true);
                    if (label != null)
                        label.color = i == tab ? Gold : Ink;
                }
        }

        public void TogglePause()
        {
            if (_pausePanel == null) return;
            bool show = !_pausePanel.activeSelf;
            _pausePanel.SetActive(show);
            if (show) _pausePanel.transform.SetAsLastSibling();
        }

        /// <summary>Buka drawer/tab yang memuat target (tutorial).</summary>
        Transform _lastTutorialTarget;

        public bool OpenDrawerFor(Transform target)
        {
            if (target == null || !IsBuilt) return false;
            // Buka sekali per target tutorial; bila pemain menutup
            // drawer, jangan paksa buka lagi untuk target sama
            // (sorot tutorial pindah ke tombol drawer-nya).
            if (_lastTutorialTarget == target) return false;
            foreach (var pair in _tabContents)
            {
                if (!target.IsChildOf(pair.Value)) continue;
                _lastTutorialTarget = target;
                if (pair.Key.StartsWith("P/"))
                {
                    if (!_pausePanel.activeSelf) TogglePause();
                    return true;
                }
                int drawer = pair.Key[0] - '0';
                OpenDrawer(drawer);
                string tabName = pair.Key.Substring(2);
                string[] tabs = DrawerTabs[drawer];
                for (int t = 0; t < tabs.Length; t++)
                    if (tabs[t] == tabName) ShowTab(drawer, t);
                ScrollToTarget(target);
                return true;
            }
            return false;
        }

        /// <summary>
        /// Tombol drawer/menu yang memuat target (untuk sorot
        /// tutorial saat drawer-nya tertutup oleh pemain).
        /// Null bila target tidak di drawer mana pun.
        /// </summary>
        public Transform DrawerButtonFor(Transform target)
        {
            if (target == null || !IsBuilt) return null;
            foreach (var pair in _tabContents)
            {
                if (!target.IsChildOf(pair.Value)) continue;
                if (pair.Key.StartsWith("P/"))
                    return _menuButton != null
                        ? _menuButton.transform : null;
                int drawer = pair.Key[0] - '0';
                return drawer >= 0 && drawer < _drawerButtons.Length
                    && _drawerButtons[drawer] != null
                    ? _drawerButtons[drawer].transform : null;
            }
            return null;
        }

        /// <summary>
        /// Geser dock/tab horizontal agar target terlihat di
        /// tengah viewport (target di ujung dock tidak tersorot
        /// di luar layar/terpotong Mask).
        /// </summary>
        public void ScrollToTarget(Transform target)
        {
            if (target == null) return;
            var scroll = target.GetComponentInParent<ScrollRect>();
            if (scroll == null || scroll.content == null ||
                scroll.viewport == null) return;
            Canvas.ForceUpdateCanvases();
            var content = scroll.content;
            float contentW = content.rect.width;
            float viewW = scroll.viewport.rect.width;
            if (contentW <= viewW || contentW <= 0f) return;
            var rt = target as RectTransform;
            if (rt == null) return;
            // Jarak pusat target dari tepi kiri content:
            // koordinat lokal content bergeser pivot-nya
            // (dock pivot kiri, jadi tanpa tambahan setengah
            // lebar; tambahan itu mendorong target keluar layar).
            Vector3 world = rt.TransformPoint(rt.rect.center);
            float localX = content.InverseTransformPoint(world).x
                           + contentW * content.pivot.x;
            float pos = (localX - viewW * 0.5f) /
                        (contentW - viewW);
            scroll.horizontalNormalizedPosition =
                Mathf.Clamp01(pos);
        }

        // ------------------------------------ progressive disclosure
        // Fitur akhir dikunci di awal Career/Hardcore sampai
        // hari/region cukup; Sandbox selalu terbuka penuh.
        // (nama tombol, hari minimum, region terbuka minimum)
        static readonly (string name, int day, int regions)[]
            FeatureGates =
        {
            ("TombolPilihKRIPTO", 7, 3),   // bangunan Crypto
            ("TombolKripto", 7, 3),        // panel Crypto & Bank
            ("TombolPilihDRONE", 10, 4),   // bangunan Drone Pad
            ("TombolDroneMedia", 10, 4),   // panel Drone & Media
            ("LuncurkanDrone", 10, 4),
            ("LuncurkanSelam", 14, 5),     // kapal selam
            ("TandaSuaka", 21, 6),         // suaka politik
        };
        readonly Dictionary<string, Button> _gateButtons =
            new Dictionary<string, Button>();
        readonly Dictionary<string, Text> _gateLabels =
            new Dictionary<string, Text>();
        string _lastGateState = "";

        /// <summary>
        /// Kunci/buka fitur akhir mengikuti hari (DailyLedger)
        /// + region terbuka (TerritoryManager). Label kunci
        /// mengikuti bahasa ID/EN Pengaturan.
        /// </summary>
        public void ApplyFeatureLocks()
        {
            if (!IsBuilt || _canvas == null) return;
            var save = SaveLoadManager.Instance;
            bool sandbox = save != null &&
                           save.Mode == GameMode.Sandbox;
            int day = DailyLedgerManager.Instance != null
                ? DailyLedgerManager.Instance.CurrentDay : 1;
            int regions = 0;
            var territory = TerritoryManager.Instance;
            if (territory != null && territory.regions != null)
                foreach (var r in territory.regions)
                    if (r != null && r.unlocked) regions++;
            var settings = GameSettingsManager.Instance;
            bool english = settings != null && settings.IsEnglish;
            string state = sandbox + "|" + day + "|" + regions +
                           "|" + english;
            if (state == _lastGateState) return;
            _lastGateState = state;

            foreach (var gate in FeatureGates)
            {
                if (!_gateButtons.TryGetValue(gate.name,
                        out var button) || button == null)
                {
                    var found = FindRecursive(_canvas.transform,
                                              gate.name);
                    button = found != null
                        ? found.GetComponent<Button>() : null;
                    if (button == null) continue;
                    _gateButtons[gate.name] = button;
                }
                bool unlocked = sandbox || day >= gate.day ||
                                regions >= gate.regions;
                button.interactable = unlocked;
                // TryGetComponent, bukan GetComponent ?? Add:
                // fake-null Unity membuat ?? tidak pernah jalan
                // dan .alpha melempar MissingComponentException.
                if (!button.TryGetComponent<CanvasGroup>(
                        out var group))
                    group = button.gameObject
                        .AddComponent<CanvasGroup>();
                group.alpha = unlocked ? 1f : 0.45f;
                if (!_gateLabels.TryGetValue(gate.name,
                        out var label) || label == null)
                {
                    // Strip bawah kartu: tidak menimpa judul
                    // tombol di tengah (emoji gembok tidak ada
                    // di font LegacyRuntime, pakai teks jelas).
                    label = MakeText(button.transform, "KunciFitur",
                        "", BuildingCards.ContainsKey(button.name)
                            ? 13 : 15, Gold,
                        TextAnchor.MiddleCenter);
                    var lrt = label.rectTransform;
                    lrt.anchorMin = new Vector2(0f, 0f);
                    lrt.anchorMax = new Vector2(1f, 0f);
                    lrt.pivot = new Vector2(0.5f, 0f);
                    lrt.anchoredPosition = new Vector2(0f, 2f);
                    lrt.sizeDelta = new Vector2(-8f, 30f);
                    _gateLabels[gate.name] = label;
                }
                label.gameObject.SetActive(!unlocked);
                var lockOverlay = button.transform
                    .Find("OverlayGembok");
                if (lockOverlay != null)
                    lockOverlay.gameObject.SetActive(!unlocked);
                label.transform.SetAsLastSibling();
                if (!unlocked)
                    label.text = english
                        ? "LOCKED\nDay " + gate.day + " / " +
                          gate.regions + " regions"
                        : "TERKUNCI\nHari " + gate.day + " / " +
                          gate.regions + " region";
            }
        }

        // ------------------------------------------------------ penempatan
        void MoveToDestination(Transform child, string dest)
        {
            if (!_tabContents.TryGetValue(dest, out var content))
                return;
            bool pause = dest.StartsWith("P/");
            bool build = dest.StartsWith("0/");
            child.gameObject.SetActive(true);
            child.SetParent(content, false);
            var rt = (RectTransform)child;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.localScale = Vector3.one;
            if (pause) RestyleCard(child, 304f, 56f);
            else if (build) RestyleCard(child, 132f, 84f);
            else if (child.name == "PanelBintangTeror")
                RestyleCard(child, 452f, 110f);
            else if (child.name == "TrackerCerita")
                RestyleCard(child, 340f, 110f);
            else if (child.name == "ChipPencapaian" ||
                     child.name == "TombolMisiHarian" ||
                     child.name == "ChipJamCuaca")
                // Label progres panjang: kartu lebar agar teks
                // tidak menumpuk/terpotong di tab LAPORAN.
                RestyleCard(child, 320f, 110f);
            else RestyleCard(child, 200f, 110f);
        }

        // Harga & kategori kartu BANGUN (buildCost prefab/config).
        static readonly Dictionary<string, (string cat, int price)>
            BuildingCards = new Dictionary<string, (string, int)>
        {
            { "TombolPilihFARM", ("PRODUKSI", 500) },
            { "TombolPilihLAB", ("PRODUKSI", 1000) },
            { "TombolPilihGUDANG", ("LOGISTIK", 600) },
            { "TombolPilihLAUNDRY", ("PENCUCIAN", 800) },
            { "TombolPilihEXPORT", ("EKSPOR", 700) },
            { "TombolPilihPACKING", ("LOGISTIK", 900) },
            { "TombolPilihALPUKAT", ("FRONT BISNIS", 900) },
            { "TombolPilihBENSIN", ("FRONT BISNIS", 1400) },
            { "TombolPilihTEKSTIL", ("FRONT BISNIS", 2200) },
            { "TombolPilihPISTA", ("UDARA", 8000) },
            { "TombolPilihHELIPAD", ("UDARA", 5000) },
            { "TombolPilihCOVE", ("LAUT", 9000) },
            { "TombolPilihKRIPTO", ("KEUANGAN", 25000) },
            { "TombolPilihSAFE", ("KEAMANAN", 6000) },
            { "TombolPilihPEMADAM", ("KEAMANAN", 5000) },
            { "TombolPilihAIR", ("UTILITAS", 4000) },
            { "TombolPilihKERETA", ("LOGISTIK", 9000) },
            { "TombolPilihDRONE", ("UDARA", 12000) },
            { "TombolPilihMEDIA", ("MEDIA", 8000) },
            { "TombolPilihJALANAN", ("DISTRIBUSI", 1500) },
            { "TombolJalanTanah", ("JALAN", 0) },
            { "TombolJalanAspal", ("JALAN", 0) },
            { "TombolTruck", ("LOGISTIK", 0) },
        };

        void RestyleCard(Transform child, float width, float height)
        {
            var rt = (RectTransform)child;
            rt.sizeDelta = new Vector2(width, height);
            if (!child.TryGetComponent<LayoutElement>(out var le))
                le = child.gameObject.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;
            le.minWidth = width * 0.8f;
            le.minHeight = height;
            var img = child.GetComponent<Image>();
            Color accent = Gold;
            if (img != null && child.Find("TemaStripAtas") == null &&
                child.Find("TemaAksenKiri") == null)
                accent = UiTheme.MutedAccent(img.color);
            bool isBuildCard = BuildingCards.TryGetValue(
                child.name, out var card);
            var button = child.GetComponent<Button>();
            if (button != null)
                UiTheme.StyleButton(button, CardBg, UiTheme.GoldSoft);
            else
                UiTheme.StylePanel(child.gameObject, CardBg,
                                   UiTheme.GoldSoft);
            if (img != null) img.raycastTarget = true;
            // Outline lama (kotak kasar) dimatikan; bingkai tema
            // membulat menggantikannya.
            var outline = child.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;

            // Teks langsung: HANYA stretch bila tunggal. Kartu
            // multi-teks (PanelBintangTeror/TrackerCerita/
            // ChipJamCuaca di tab LAPORAN) mempertahankan layout
            // aslinya — dulu semua teks di-stretch penuh sehingga
            // progres menumpuk tab MISI & PENCAPAIAN/ANALITIK.
            var directTexts = new List<Text>();
            for (int i = 0; i < child.childCount; i++)
            {
                var t = child.GetChild(i).GetComponent<Text>();
                if (t != null) directTexts.Add(t);
            }
            foreach (var text in child.GetComponentsInChildren<Text>(true))
            {
                if (text.transform.parent != null &&
                    (text.transform.parent.name.StartsWith("Tema") ||
                     text.transform.parent.name == "PillHarga" ||
                     text.transform.parent.name == "OverlayGembok"))
                    continue;
                text.raycastTarget = false;
                text.color = Ink;
                text.fontStyle = FontStyle.Bold;
                text.alignment = TextAnchor.MiddleCenter;
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 12;
                text.resizeTextMaxSize = isBuildCard ? 19 : 23;
                text.verticalOverflow = VerticalWrapMode.Truncate;
                text.horizontalOverflow = HorizontalWrapMode.Wrap;
                if (directTexts.Count == 1 &&
                    text.transform.parent == child)
                {
                    var trt = text.rectTransform;
                    trt.anchorMin = Vector2.zero;
                    trt.anchorMax = Vector2.one;
                    // Kartu bangunan: nama di tengah, ruang untuk
                    // strip kategori atas + pill harga bawah.
                    trt.offsetMin = new Vector2(8f,
                        isBuildCard ? 32f : 6f);
                    trt.offsetMax = new Vector2(-8f,
                        isBuildCard ? -26f : -6f);
                }
            }

            if (isBuildCard)
            {
                UiTheme.TopStrip(child.gameObject, accent, 5f);
                UiTheme.AddPill(child, "PillKategori", card.cat,
                    new Color(accent.r, accent.g, accent.b, 0.28f),
                    new Color(accent.r, accent.g, accent.b, 0.8f),
                    Ink, 11, new Vector2(0.5f, 1f),
                    new Vector2(0.5f, 1f), new Vector2(0f, -11f),
                    new Vector2(Mathf.Min(width - 20f, 118f), 20f));
                if (card.price > 0)
                    UiTheme.AddPill(child, "PillHarga",
                        "$" + card.price.ToString("N0"),
                        new Color(UiTheme.Emerald.r,
                                  UiTheme.Emerald.g,
                                  UiTheme.Emerald.b, 0.30f),
                        UiTheme.Emerald,
                        new Color(0.72f, 0.98f, 0.82f), 15,
                        new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                        new Vector2(0f, 7f), new Vector2(92f, 24f));
                // Overlay gembok rapi (tampil saat kartu terkunci;
                // ApplyFeatureLocks menyalakannya).
                var lockOverlay = child.Find("OverlayGembok");
                if (lockOverlay == null)
                {
                    var go = new GameObject("OverlayGembok",
                        typeof(RectTransform), typeof(Image));
                    go.transform.SetParent(child, false);
                    var ort = (RectTransform)go.transform;
                    ort.anchorMin = Vector2.zero;
                    ort.anchorMax = Vector2.one;
                    ort.offsetMin = ort.offsetMax = Vector2.zero;
                    var oimg = go.GetComponent<Image>();
                    oimg.sprite = UiTheme.Rounded;
                    oimg.type = Image.Type.Sliced;
                    oimg.color = new Color(0.04f, 0.05f, 0.07f,
                                           0.55f);
                    oimg.raycastTarget = false;
                    UiTheme.AddIcon(go.transform, "IkonGembok",
                        UiTheme.IconLock, Gold,
                        new Vector2(0.5f, 0.5f), new Vector2(0f, 12f),
                        new Vector2(30f, 30f));
                    go.SetActive(false);
                }
            }
            else if (button != null && height >= 52f)
                UiTheme.AccentBar(child.gameObject, accent);
        }

        void PlaceMinimap(Transform child)
        {
            _dynamicGroups.Add(child.gameObject);
            child.SetParent(_root, false);
            child.SetAsFirstSibling();
            var rt = (RectTransform)child;
            rt.anchorMin = rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 1f);
            rt.anchoredPosition = new Vector2(-12f, -68f);
            rt.sizeDelta = new Vector2(232f, 272f);
            UiTheme.StylePanel(child.gameObject, Obsidian, Gold);
            var outline = child.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;
            // Sudut radar taktis: aksen emas kecil di 4 sudut.
            foreach (var corner in new[]
                     { new Vector2(0f, 1f), new Vector2(1f, 1f),
                       new Vector2(0f, 0f), new Vector2(1f, 0f) })
                UiTheme.AddIcon(child,
                    "SudutRadar" + corner.x + corner.y,
                    UiTheme.Circle, Gold, corner,
                    new Vector2(corner.x == 0f ? 8f : -8f,
                                corner.y == 1f ? -8f : 8f),
                    new Vector2(7f, 7f));
        }

        void PlaceRadio(Transform child)
        {
            _dynamicGroups.Add(child.gameObject);
            child.SetParent(_root, false);
            var rt = (RectTransform)child;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(10f, 6f);
            rt.localScale = new Vector3(0.7f, 0.7f, 1f);
            UiTheme.StylePanel(child.gameObject, Obsidian,
                UiTheme.GoldSoft);
            // Equalizer bar dekorasi di tepi atas mini player.
            for (int i = 0; i < 5; i++)
            {
                var eq = Panel(child, "Equalizer" + i,
                    UiTheme.Emerald, false);
                Place(eq, new Vector2(1f, 1f), new Vector2(1f, 1f),
                      new Vector2(1f, 1f),
                      new Vector2(-12f - i * 12f, -10f),
                      new Vector2(6f, 10f + (i % 3) * 7f));
                eq.GetComponent<Image>().sprite = UiTheme.Track;
                eq.GetComponent<Image>().type = Image.Type.Sliced;
            }
        }

        void PlaceStoryDialog(Transform child)
        {
            var rt = (RectTransform)child;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = new Vector2(0f, 86f);
            rt.localScale = new Vector3(0.88f, 0.88f, 1f);
            // Latar dialog tidak memblokir tap; tombolnya tetap bisa.
            var img = child.GetComponent<Image>();
            if (img != null)
            {
                img.color = Obsidian;
                img.raycastTarget = false;
            }
            StyleDossier(child);
        }

        void PlaceTutorialCard(Transform child)
        {
            var rt = (RectTransform)child;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            // Di bawah bar status, kiri minimap.
            rt.anchoredPosition = new Vector2(-150f, -172f);
            var img = child.GetComponent<Image>();
            if (img != null)
            {
                img.color = Obsidian;
                img.raycastTarget = false;
            }
            StyleDossier(child);
        }

        /// <summary>Kartu dossier Capo/Letnan/tutorial: bingkai
        /// emas membulat, strip aksen atas, tombol lanjut modern.
        /// Isi & onClick existing tidak diubah.</summary>
        void StyleDossier(Transform child)
        {
            UiTheme.StylePanel(child.gameObject, Obsidian, Gold);
            UiTheme.TopStrip(child.gameObject, Gold, 5f);
            foreach (var btn in
                     child.GetComponentsInChildren<Button>(true))
            {
                if (btn.transform == child) continue;
                var label = btn.GetComponentInChildren<Text>(true);
                string t = label != null ? label.text : "";
                bool danger = t.Contains("SKIP") ||
                              t.Contains("LEWATI");
                UiTheme.StyleButton(btn,
                    danger ? new Color(UiTheme.Crimson.r,
                                       UiTheme.Crimson.g,
                                       UiTheme.Crimson.b, 0.92f)
                           : UiTheme.SlateLight,
                    UiTheme.GoldSoft, pill: true);
                if (label != null) label.color = Ink;
            }
        }

        bool IsTicker(string name) =>
            System.Array.IndexOf(TickerNames, name) >= 0;

        void PlaceTicker(Transform child)
        {
            _dynamicGroups.Add(child.gameObject);
            var rt = (RectTransform)child;
            float h = Mathf.Clamp(rt.sizeDelta.y, 38f, 52f);
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            // Di bawah bar status tipis (y -64..-94): toast tidak
            // bertabrakan dengan teks autosave/status.
            rt.anchoredPosition = new Vector2(12f, -100f);
            rt.sizeDelta = new Vector2(660f, h);
            foreach (var text in
                     child.GetComponentsInChildren<Text>(true))
            {
                text.resizeTextForBestFit = true;
                text.resizeTextMinSize = 12;
                text.resizeTextMaxSize = 19;
                text.color = Ink;
                text.verticalOverflow = VerticalWrapMode.Truncate;
            }
            // ToastSimpan adalah Text polos: beri latar pill.
            var img = child.GetComponent<Image>();
            if (img == null && child.GetComponent<Text>() != null)
                img = child.gameObject.AddComponent<Image>();
            if (img != null)
            {
                UiTheme.StylePanel(child.gameObject, ObsidianSoft,
                    UiTheme.GoldSoft, pill: true);
                img.raycastTarget =
                    child.GetComponent<Button>() != null;
            }
            UiTheme.AccentBar(child.gameObject, Gold, 4f);
            // Fade-out otomatis hanya untuk toast non-aksi;
            // banner dengan tombol (raid/tebusan) tetap tampil.
            bool actionable =
                child.GetComponentInChildren<Button>(true) != null ||
                child.name == "RaidBanner";
            if (!actionable)
            {
                if (!child.TryGetComponent<CanvasGroup>(
                        out var group))
                    group = child.gameObject
                        .AddComponent<CanvasGroup>();
                _toasts.Add(new ToastState
                {
                    go = child.gameObject, group = group,
                    shownAt = Time.unscaledTime,
                    wasActive = child.gameObject.activeInHierarchy,
                });
            }
        }

        /// <summary>Toast: tampil penuh 4 detik, fade 1 detik,
        /// lalu sembunyi. Teks baru mengulang timer.</summary>
        void TickToasts()
        {
            foreach (var toast in _toasts)
            {
                if (toast.go == null) continue;
                bool active = toast.go.activeInHierarchy;
                var text = toast.go.GetComponentInChildren<Text>(true);
                string current = text != null ? text.text : "";
                if (active && (!toast.wasActive ||
                               current != toast.lastText))
                {
                    toast.shownAt = Time.unscaledTime;
                    toast.group.alpha = 1f;
                }
                toast.wasActive = active;
                toast.lastText = current;
                if (!active) continue;
                float age = Time.unscaledTime - toast.shownAt;
                if (age > 5f)
                {
                    toast.go.SetActive(false);
                    toast.wasActive = false;
                    toast.group.alpha = 1f;
                }
                else if (age > 4f)
                    toast.group.alpha = 1f - (age - 4f);
            }
        }

        /// <summary>
        /// BUG PASANG/BATAL: tombol melayang hanya tampil saat
        /// placement bangunan/jalan aktif DAN tidak ada modal
        /// lain terbuka. Dijalankan tiap frame (LateUpdate juga)
        /// agar menang atas RefreshFloatingButtons/RefreshConfirm.
        /// </summary>
        public void EnforceFloatingGate()
        {
            if (!IsBuilt) return;
            if (_placement == null)
                _placement =
                    FindFirstObjectByType<BuildingPlacementSystem>();
            if (_roads == null)
                _roads = FindFirstObjectByType<RoadPlacementSystem>();
            bool placing = _placement != null &&
                           _placement.IsPlacing;
            bool roadPending = _roads != null &&
                               _roads.PendingCount > 0;
            bool modalOpen = ModalGateOpen;
            if (!modalOpen)
                foreach (var modal in _modals)
                    if (modal != null && modal.activeInHierarchy)
                    { modalOpen = true; break; }
            if (!modalOpen && _pausePanel != null &&
                _pausePanel.activeSelf)
                modalOpen = true;
            foreach (var floating in _floatingButtons)
            {
                if (floating == null) continue;
                bool show = placing && !modalOpen;
                if (floating.activeSelf != show)
                    floating.SetActive(show);
            }
            // Tombol PASANG/BATAL jalan (clone di drawer BANGUN).
            if (_roadPasang == null)
            {
                var f = FindRecursive(_canvas.transform,
                                      "TombolJalanPASANG");
                if (f != null) _roadPasang = f.gameObject;
            }
            if (_roadBatal == null)
            {
                var f = FindRecursive(_canvas.transform,
                                      "TombolJalanBATAL");
                if (f != null) _roadBatal = f.gameObject;
            }
            bool roadShow = roadPending && !modalOpen;
            if (_roadPasang != null &&
                _roadPasang.activeSelf != roadShow)
                _roadPasang.SetActive(roadShow);
            if (_roadBatal != null &&
                _roadBatal.activeSelf != roadShow)
                _roadBatal.SetActive(roadShow);
        }

        bool IsModalPanel(Transform child)
        {
            var rt = child as RectTransform;
            if (rt == null || child.gameObject.activeSelf) return false;
            if (child.GetComponent<Image>() == null) return false;
            return rt.sizeDelta.x >= 380f && rt.sizeDelta.y >= 260f;
        }

        /// <summary>
        /// Modal existing: pusatkan, batasi 1180x620, bungkus isi
        /// ke ScrollRect vertikal halus, tambah Tutup X jelas yang
        /// memanggil tombol TUTUP asli (onClick tidak diputus).
        /// </summary>
        void PrepareModal(GameObject modal)
        {
            var rt = (RectTransform)modal.transform;
            Vector2 orig = rt.sizeDelta;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(
                Mathf.Min(orig.x, 1180f), Mathf.Min(orig.y, 620f));
            var img = modal.GetComponent<Image>();
            if (img != null) img.raycastTarget = true;
            UiTheme.StylePanel(modal,
                new Color(Obsidian.r, Obsidian.g, Obsidian.b,
                          0.97f), UiTheme.GoldSoft);
            UiTheme.TopStrip(modal, Gold, 5f);
            var outline = modal.GetComponent<Outline>();
            if (outline != null) outline.enabled = false;
            // Isi modal: tombol jadi kartu/pill slate senada
            // (warna status yang di-refresh script modal tetap
            // menang sebagai tint), teks terang terbaca.
            foreach (var btn in
                     modal.GetComponentsInChildren<Button>(true))
            {
                var bImg = btn.GetComponent<Image>();
                Color accent = bImg != null
                    ? UiTheme.MutedAccent(bImg.color) : Gold;
                UiTheme.StyleButton(btn, CardBg,
                    new Color(accent.r, accent.g, accent.b, 0.7f));
                var brt = (RectTransform)btn.transform;
                if (brt.sizeDelta.y > 0f && brt.sizeDelta.y < 48f)
                    brt.sizeDelta = new Vector2(brt.sizeDelta.x,
                                                48f);
            }
            foreach (var text in
                     modal.GetComponentsInChildren<Text>(true))
            {
                if (text.fontSize >= 22) text.color = Gold;
                else if (text.color.r < 0.25f &&
                         text.color.g < 0.25f &&
                         text.color.b < 0.25f)
                    text.color = Ink;
                text.lineSpacing = 1.12f;
            }

            if (modal.transform.Find("ScrollIsiModal") == null)
            {
                var content = new GameObject("ScrollIsiModal",
                    typeof(RectTransform));
                content.transform.SetParent(modal.transform, false);
                var crt = (RectTransform)content.transform;
                crt.anchorMin = crt.anchorMax = new Vector2(0f, 1f);
                crt.pivot = new Vector2(0f, 1f);
                crt.anchoredPosition = Vector2.zero;
                crt.sizeDelta = orig;
                var kids = new List<Transform>();
                for (int i = 0; i < modal.transform.childCount; i++)
                {
                    var kid = modal.transform.GetChild(i);
                    if (kid != content.transform) kids.Add(kid);
                }
                foreach (var kid in kids)
                    kid.SetParent(content.transform, false);
                if (modal.GetComponent<Mask>() == null)
                    modal.AddComponent<Mask>().showMaskGraphic = true;
                if (!modal.TryGetComponent<ScrollRect>(
                        out var scroll))
                    scroll = modal.AddComponent<ScrollRect>();
                scroll.content = crt;
                scroll.viewport = rt;
                scroll.horizontal = false;
                scroll.vertical = orig.y > rt.sizeDelta.y + 1f;
                scroll.movementType = ScrollRect.MovementType.Elastic;
                scroll.scrollSensitivity = 40f;
            }

            if (modal.transform.Find("TutupXOverhaul") == null)
            {
                Button closeOriginal = null;
                foreach (var btn in modal.GetComponentsInChildren<Button>(true))
                {
                    var label = btn.GetComponentInChildren<Text>(true);
                    string t = label != null ? label.text.Trim() : "";
                    if (t == "TUTUP" || t == "✕" || t == "X" ||
                        t == "MENGERTI")
                    {
                        closeOriginal = btn;
                        break;
                    }
                }
                var x = MakeButton(modal.transform, "TutupXOverhaul",
                    "✕", CardBg, 24);
                MakeRoundClose(x);
                Place(x.GetComponent<RectTransform>(),
                      new Vector2(1f, 1f), new Vector2(1f, 1f),
                      new Vector2(1f, 1f), new Vector2(-12f, -12f),
                      new Vector2(54f, 54f));
                x.transform.SetAsLastSibling();
                x.onClick.AddListener(() =>
                {
                    if (closeOriginal != null &&
                        closeOriginal.gameObject.activeInHierarchy)
                        closeOriginal.onClick.Invoke();
                    else modal.SetActive(false);
                });
            }
        }

        // ------------------------------------------------------ audit
        void ScrubDebugText()
        {
            var pattern = new Regex(
                @"(?i)(preview\s*)?tahap\s*\d+|preview\s+tahap\d*");
            int scrubbed = 0;
            foreach (var text in _canvas.GetComponentsInChildren<Text>(true))
            {
                if (string.IsNullOrEmpty(text.text)) continue;
                if (!pattern.IsMatch(text.text)) continue;
                text.text = pattern.Replace(text.text, "").Trim();
                scrubbed++;
            }
            Debug.Log("HUD_OVERHAUL_DEBUG_TEXT scrubbed=" + scrubbed);
        }

        void AuditRaycasts()
        {
            foreach (var text in _canvas.GetComponentsInChildren<Text>(true))
                text.raycastTarget = false;
            foreach (var image in
                     _canvas.GetComponentsInChildren<Image>(true))
            {
                if (image.color.a < 0.05f &&
                    image.GetComponent<Button>() == null &&
                    image.GetComponent<Mask>() == null)
                    image.raycastTarget = false;
            }
        }

        void OrderSiblings(List<GameObject> modals)
        {
            _root.SetAsFirstSibling();
            if (_storyDialog != null)
                _storyDialog.transform.SetAsLastSibling();
            foreach (var modal in modals)
                modal.transform.SetAsLastSibling();
            if (_tutorialHighlight != null)
                _tutorialHighlight.transform.SetAsLastSibling();
            if (_tutorialArrow != null)
                _tutorialArrow.transform.SetAsLastSibling();
            if (_tutorialCard != null)
                _tutorialCard.transform.SetAsLastSibling();
            foreach (var floating in _floatingButtons)
                floating.transform.SetAsLastSibling();
            if (_succession != null)
                _succession.transform.SetAsLastSibling();
            var hardcore = _host.Find("PanelHardcoreTamat");
            if (hardcore != null) hardcore.SetAsLastSibling();
        }

        /// <summary>
        /// Optimasi canvas statis vs dinamis: grup yang berubah
        /// tiap frame/0,25 dtk (bar atas angka uang/heat, bar
        /// status tipis, ticker notifikasi, minimap, radio)
        /// diberi nested Canvas + GraphicRaycaster sendiri agar
        /// rebuild batch-nya tidak menyeret seluruh HUD statis
        /// (drawer/menu/modal tetap di canvas root).
        /// overrideSorting=false: urutan gambar & raycast tetap
        /// mengikuti hierarki root, jadi tap tombol bar atas,
        /// minimap, radio, dan chip ticker tetap jalan persis.
        /// </summary>
        void IsolateDynamicCanvases()
        {
            var bar = _root.Find("BarAtas");
            if (bar != null) AddNestedCanvas(bar.gameObject);
            var strip = _root.Find("BarStatusTipis");
            if (strip != null) AddNestedCanvas(strip.gameObject);
            foreach (var group in _dynamicGroups)
                AddNestedCanvas(group);
            Debug.Log("HUD_OVERHAUL_NESTED_CANVAS dinamis=" +
                      (_dynamicGroups.Count + 2));
        }

        static void AddNestedCanvas(GameObject go)
        {
            if (go == null) return;
            var canvas = go.GetComponent<Canvas>();
            if (canvas == null) canvas = go.AddComponent<Canvas>();
            canvas.overrideSorting = false;
            if (go.GetComponent<GraphicRaycaster>() == null)
                go.AddComponent<GraphicRaycaster>();
        }

        void SetDrawerActive(int index, bool active)
        {
            var btn = _drawerButtons[index];
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img != null)
                img.color = active ? UiTheme.SlateLight : CardBg;
            var label = btn.GetComponentInChildren<Text>(true);
            if (label != null)
                label.color = active ? Gold : Ink;
            var line = btn.transform.Find("GarisAktifDrawer");
            if (line != null) line.gameObject.SetActive(active);
        }

        /// <summary>Close X bulat elegan, tidak terpotong.</summary>
        static void MakeRoundClose(Button button)
        {
            if (button == null) return;
            var img = button.GetComponent<Image>();
            if (img != null)
            {
                img.sprite = UiTheme.Circle;
                img.type = Image.Type.Simple;
                img.color = new Color(UiTheme.Crimson.r,
                    UiTheme.Crimson.g, UiTheme.Crimson.b, 0.92f);
            }
            var frame = button.transform.Find("TemaBingkai");
            if (frame != null)
            {
                var fImg = frame.GetComponent<Image>();
                fImg.sprite = UiTheme.Circle;
                fImg.type = Image.Type.Simple;
                fImg.color = new Color(1f, 1f, 1f, 0.18f);
                var frt = (RectTransform)frame;
                frt.offsetMin = new Vector2(3f, 3f);
                frt.offsetMax = new Vector2(-3f, -3f);
            }
            var shadow = button.transform.Find("TemaBayangan");
            if (shadow != null)
                shadow.GetComponent<Image>().sprite =
                    UiTheme.Circle;
            var label = button.GetComponentInChildren<Text>(true);
            if (label != null)
            {
                label.color = Color.white;
                label.transform.SetAsLastSibling();
            }
        }

        // ------------------------------------------------------ util
        Transform FindHostChild(List<Transform> children, string name)
        {
            foreach (var child in children)
                if (child.name == name) return child;
            return null;
        }

        Transform FindInScene(string name)
        {
            foreach (var canvas in FindObjectsByType<Canvas>(
                         FindObjectsInactive.Include,
                         FindObjectsSortMode.None))
            {
                var found = FindRecursive(canvas.transform, name);
                if (found != null) return found;
            }
            return null;
        }

        public static Transform FindRecursive(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindRecursive(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        static void SetRaycast(Transform child, bool value)
        {
            var img = child.GetComponent<Image>();
            if (img != null) img.raycastTarget = value;
        }

        static void SetLabel(Transform child, string label)
        {
            var text = child.GetComponentInChildren<Text>(true);
            if (text != null) text.text = label;
        }

        static RectTransform Panel(Transform parent, string name,
                                   Color color, bool raycast)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.color = color;
            img.raycastTarget = raycast;
            return (RectTransform)go.transform;
        }

        static Text MakeText(Transform parent, string name,
                             string content, int fontSize, Color color,
                             TextAnchor anchor)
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
                                 string label, Color color, int fontSize)
        {
            var go = new GameObject(name, typeof(RectTransform),
                                    typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            UiTheme.StyleButton(go.GetComponent<Button>(), color,
                                UiTheme.GoldSoft);
            var text = MakeText(go.transform, "Label", label, fontSize,
                                Ink, TextAnchor.MiddleCenter);
            Stretch(text.rectTransform);
            text.resizeTextForBestFit = true;
            text.resizeTextMinSize = 12;
            text.resizeTextMaxSize = fontSize;
            return go.GetComponent<Button>();
        }

        static void Place(RectTransform rect, Vector2 anchorMin,
                          Vector2 anchorMax, Vector2 pivot, Vector2 pos,
                          Vector2 size)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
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
