using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;
using GameTycoon.Logistics;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 16: kampanye cerita 5 bab, 15 misi berurutan, dialog
    /// karakter, dan pilihan bercabang. Objektif misi TIDAK dihitung
    /// dari penghitung internal: semuanya dibaca dari sistem nyata
    /// Tahap 1-15 (bangunan terpasang, GoodsSold ExportDock,
    /// TotalLaundered Laundromat, TotalBribes/penjaga/serangan rival
    /// yang dipukul mundur, letnan direkrut, wilayah terbuka, riset
    /// selesai, CleanCash). Misi kumulatif memakai baseline yang
    /// diambil saat misi dimulai. Hadiah misi = CleanCash nyata;
    /// pilihan bercabang mengubah CleanCash/DirtyCash/Heat nyata,
    /// gencatan senjata rival, atau memicu serangan rival sungguhan.
    /// Keadaan cerita (misi, baseline, tahap dialog, pilihan, sisa
    /// gencatan) disimpan SaveLoadManager ke save JSON yang sama.
    /// </summary>
    public class StoryCampaignManager : MonoBehaviour
    {
        public static StoryCampaignManager Instance { get; private set; }

        public enum ObjectiveKind
        {
            BuildKind,        // jumlah bangunan pemain jenis tertentu
            GoodsSoldDelta,   // ProcessedGoods terjual sejak misi mulai
            LaunderedDelta,   // DirtyCash dicuci sejak misi mulai
            BribesDelta,      // suap pejabat sejak misi mulai
            Lieutenants,      // letnan direkrut (absolut)
            Guards,           // total penjaga bangunan (absolut)
            AttacksRepelledDelta,
            Regions,          // wilayah terbuka (absolut)
            Research,         // riset selesai (absolut)
            CleanCash,        // saldo CleanCash (absolut)
        }

        public enum Stage { Intro = 0, Active = 1, Outro = 2, Complete = 3 }

        public class Character
        {
            public string id, name, role;
            public Color portraitColor, suitColor, skinColor;
            public int portraitStyle;
        }

        public class DialogueLine
        {
            public string speakerId, text;
            public DialogueLine(string speaker, string line)
            { speakerId = speaker; text = line; }
        }

        public class ChoiceOption
        {
            public string label, effectText;
            public int cleanCost, cleanGain, dirtyGain, dirtyLoss;
            public float heatDelta;
            public float truceSeconds;       // >0: serangan rival berhenti
            public bool triggerRivalAttack;  // picu serangan rival sekarang
        }

        public class Mission
        {
            public int chapter;              // 0..4
            public string title, objectiveText;
            public ObjectiveKind kind;
            public string buildingKind;      // untuk BuildKind
            public int target, rewardClean;
            public DialogueLine[] intro, outro;
            public string choicePrompt;      // null = tanpa pilihan
            public ChoiceOption[] choices;   // tepat 2 bila ada
        }

        public static readonly string[] ChapterTitles =
        {
            "Bab 1 — Benih di Gurun",
            "Bab 2 — Uang & Pengaruh",
            "Bab 3 — Badai Federal",
            "Bab 4 — Perang Wilayah",
            "Bab 5 — Imperio",
        };

        static Character FromLieutenant(int index, string id)
        {
            var d = LieutenantSystem.Definitions[index];
            return new Character
            {
                id = id, name = d.name, role = d.rank,
                portraitColor = d.portraitColor, suitColor = d.suitColor,
                skinColor = d.skinColor, portraitStyle = d.portraitStyle,
            };
        }

        public static readonly Character[] Characters =
        {
            new Character { id = "alejandro",
                name = "Don Alejandro \"El Patron\" Ruiz",
                role = "Capo Kartel Ruiz", portraitStyle = 0,
                portraitColor = new Color(0.36f, 0.20f, 0.08f),
                suitColor = new Color(0.16f, 0.12f, 0.10f),
                skinColor = new Color(0.74f, 0.52f, 0.38f) },
            FromLieutenant(0, "marco"), FromLieutenant(1, "lucia"),
            FromLieutenant(2, "ernesto"), FromLieutenant(3, "rosa"),
            FromLieutenant(4, "diego"), FromLieutenant(5, "carmen"),
            FromLieutenant(6, "javier"), FromLieutenant(7, "valeria"),
            new Character { id = "cardenas",
                name = "Lic. Fernando Cárdenas",
                role = "Pejabat Negara Bagian", portraitStyle = 6,
                portraitColor = new Color(0.12f, 0.22f, 0.42f),
                suitColor = new Color(0.10f, 0.14f, 0.26f),
                skinColor = new Color(0.84f, 0.62f, 0.46f) },
            new Character { id = "salazar",
                name = "Mayor Federal Salazar",
                role = "Komandan Operasi Federal", portraitStyle = 4,
                portraitColor = new Color(0.14f, 0.20f, 0.14f),
                suitColor = new Color(0.18f, 0.26f, 0.18f),
                skinColor = new Color(0.70f, 0.48f, 0.34f) },
            new Character { id = "cuervo",
                name = "\"El Cuervo\"",
                role = "Bos Kartel Rival", portraitStyle = 5,
                portraitColor = new Color(0.10f, 0.10f, 0.12f),
                suitColor = new Color(0.05f, 0.05f, 0.07f),
                skinColor = new Color(0.78f, 0.56f, 0.40f) },
        };

        public static Character GetCharacter(string id)
        {
            foreach (var c in Characters) if (c.id == id) return c;
            return Characters[0];
        }

        static DialogueLine L(string speaker, string text) =>
            new DialogueLine(speaker, text);

        public static readonly Mission[] Missions =
        {
            // ---------------- Bab 1: farm kecil di gurun
            new Mission { chapter = 0, title = "Tanah Pertama",
                kind = ObjectiveKind.BuildKind, buildingKind = "Farm",
                target = 1, rewardClean = 500,
                objectiveText = "Bangun 1 Farm di Valle Inicial",
                intro = new[] {
                    L("alejandro", "Kita mulai dari tanah ini, Valle Inicial. Kecil, kering, tapi jauh dari mata federal."),
                    L("rosa", "Tanahnya bagus untuk tanaman kita, Patron. Bangun Farm pertama, biar saya yang urus panennya.") },
                outro = new[] {
                    L("rosa", "Bibit pertama sudah ditanam. Sekarang kita butuh tempat menyimpan hasil panen.") } },
            new Mission { chapter = 0, title = "Gudang Panen",
                kind = ObjectiveKind.BuildKind, buildingKind = "Warehouse",
                target = 1, rewardClean = 600,
                objectiveText = "Bangun 1 Warehouse",
                intro = new[] {
                    L("diego", "Panen tanpa gudang cuma jadi makanan burung gurun, Patron. Bangun Warehouse, rute kurir saya atur.") },
                outro = new[] {
                    L("diego", "Gudang siap. Truk bisa mulai bergerak: Farm ke Lab, Lab ke gudang, gudang ke dermaga.") } },
            new Mission { chapter = 0, title = "Pengiriman Pertama",
                kind = ObjectiveKind.GoodsSoldDelta, target = 3,
                rewardClean = 1000,
                objectiveText = "Jual 3 ProcessedGoods lewat Export Dock",
                intro = new[] {
                    L("lucia", "Hasil olahan Lab jauh lebih mahal dari bahan mentah. Bangun Lab dan Export Dock, lalu jual tiga unit pertama."),
                    L("alejandro", "Uang pertama dari ekspor akan membuktikan kita bukan petani biasa lagi.") },
                outro = new[] {
                    L("carmen", "Pengiriman pertama lolos, Patron. Tapi polisi lokal mulai bertanya-tanya soal truk kita...") },
                choicePrompt = "Kapten polisi lokal menawarkan \"perlindungan\". Bagaimana sikapmu?",
                choices = new[] {
                    new ChoiceOption { label = "Bayar perlindungan",
                        effectText = "-$800 CleanCash, Heat -15",
                        cleanCost = 800, heatDelta = -15f },
                    new ChoiceOption { label = "Tolak, simpan uangnya",
                        effectText = "+$600 DirtyCash, Heat +10",
                        dirtyGain = 600, heatDelta = 10f } } },

            // ---------------- Bab 2: suap pejabat
            new Mission { chapter = 1, title = "Uang Harus Bersih",
                kind = ObjectiveKind.BuildKind, buildingKind = "Laundromat",
                target = 1, rewardClean = 800,
                objectiveText = "Bangun 1 Laundromat",
                intro = new[] {
                    L("ernesto", "DirtyCash tidak bisa dipakai membangun kerajaan, Patron. Kita butuh Laundromat untuk mencucinya jadi CleanCash.") },
                outro = new[] {
                    L("ernesto", "Mesin cuci berputar. Sekarang buktikan arusnya: cuci uang dalam jumlah besar.") } },
            new Mission { chapter = 1, title = "Arus Uang",
                kind = ObjectiveKind.LaunderedDelta, target = 1500,
                rewardClean = 1200,
                objectiveText = "Cuci total $1.500 DirtyCash di Laundromat",
                intro = new[] {
                    L("ernesto", "Target kita $1.500 tercuci. Makin banyak ekspor, makin deras arus ke Laundromat.") },
                outro = new[] {
                    L("javier", "Uang bersih mengalir. Saatnya membeli hal terpenting di negara bagian ini: pejabat.") } },
            new Mission { chapter = 1, title = "Membeli Pejabat",
                kind = ObjectiveKind.BribesDelta, target = 1,
                rewardClean = 1500,
                objectiveText = "Suap pejabat 1 kali (panel RIVAL, Heat minimal 5)",
                intro = new[] {
                    L("javier", "Licenciado Cárdenas mengendalikan izin dan patroli. Satu suap lewat panel RIVAL, dan Heat kita turun drastis."),
                    L("cardenas", "Saya tidak pernah melihat truk Anda, Don Alejandro. Tentu saja... ada biaya administrasi.") },
                outro = new[] {
                    L("cardenas", "Senang berbisnis dengan Anda. Tapi pemilu negara bagian sebentar lagi, dan kampanye itu mahal...") },
                choicePrompt = "Cárdenas meminta dana kampanye agar tetap di pihakmu.",
                choices = new[] {
                    new ChoiceOption { label = "Danai kampanyenya",
                        effectText = "-$2.000 CleanCash, Heat -20",
                        cleanCost = 2000, heatDelta = -20f },
                    new ChoiceOption { label = "Ancam balik",
                        effectText = "+$1.000 DirtyCash, Heat +12",
                        dirtyGain = 1000, heatDelta = 12f } } },

            // ---------------- Bab 3: raid federal
            new Mission { chapter = 2, title = "Orang-Orang Kepercayaan",
                kind = ObjectiveKind.Lieutenants, target = 2,
                rewardClean = 1500,
                objectiveText = "Rekrut total 2 Letnan (panel LETNAN)",
                intro = new[] {
                    L("salazar", "Perhatian, Valle Inicial. Operasi federal dimulai. Semua aktivitas mencurigakan akan ditindak."),
                    L("alejandro", "Federal datang. Kita butuh letnan-letnan terbaik di sisi kita, sekarang.") },
                outro = new[] {
                    L("marco", "Letnan siap, Patron. Berikutnya: penjaga bersenjata di bangunan-bangunan kita.") } },
            new Mission { chapter = 2, title = "Benteng Valle",
                kind = ObjectiveKind.Guards, target = 3,
                rewardClean = 1500,
                objectiveText = "Pasang total 3 penjaga di bangunanmu",
                intro = new[] {
                    L("marco", "SUV rival dan patroli federal mengincar bangunan tanpa penjaga. Pasang tiga penjaga, biar mereka berpikir dua kali.") },
                outro = new[] {
                    L("marco", "Benteng siap. Dengar itu? Mesin SUV di kejauhan. Mereka datang, Patron.") } },
            new Mission { chapter = 2, title = "Bertahan dari Badai",
                kind = ObjectiveKind.AttacksRepelledDelta, target = 1,
                rewardClean = 2500,
                objectiveText = "Pukul mundur 1 serangan kartel rival",
                intro = new[] {
                    L("cuervo", "Valle ini wilayahku, Ruiz. SUV-ku akan mengambil kembali apa yang jadi hakku."),
                    L("alejandro", "Biarkan dia datang. Penjaga kita akan menyambutnya.") },
                outro = new[] {
                    L("salazar", "Laporan masuk: baku tembak di Valle. Operasi federal akan diperketat..."),
                    L("alejandro", "Kita selamat dari badai pertama. Tapi stok kita terlalu mencolok sekarang.") },
                choicePrompt = "Federal mengawasi. Apa yang dilakukan dengan stok mencolok itu?",
                choices = new[] {
                    new ChoiceOption { label = "Sembunyikan stok",
                        effectText = "-$1.000 DirtyCash, Heat -10",
                        dirtyLoss = 1000, heatDelta = -10f },
                    new ChoiceOption { label = "Jual terang-terangan",
                        effectText = "+$2.000 DirtyCash, Heat +15",
                        dirtyGain = 2000, heatDelta = 15f } } },

            // ---------------- Bab 4: rebut wilayah rival
            new Mission { chapter = 3, title = "Meluas ke Utara",
                kind = ObjectiveKind.Regions, target = 3,
                rewardClean = 3000,
                objectiveText = "Buka total 3 wilayah di peta",
                intro = new[] {
                    L("carmen", "Satu lembah tidak cukup, Patron. Wilayah tetangga punya launderette dan airstrip tersembunyi. Buka tiga wilayah.") },
                outro = new[] {
                    L("carmen", "Bendera kita berkibar di tiga wilayah. El Cuervo pasti mendidih.") } },
            new Mission { chapter = 3, title = "Keunggulan Teknologi",
                kind = ObjectiveKind.Research, target = 4,
                rewardClean = 3000,
                objectiveText = "Selesaikan total 4 riset (panel RISET)",
                intro = new[] {
                    L("lucia", "Rival memakai cara lama. Dengan empat riset selesai, produksi dan logistik kita tak terkejar.") },
                outro = new[] {
                    L("lucia", "Laboratorium kita sekarang yang terbaik di negara bagian ini.") } },
            new Mission { chapter = 3, title = "Membanjiri Pasar",
                kind = ObjectiveKind.GoodsSoldDelta, target = 25,
                rewardClean = 4000,
                objectiveText = "Jual 25 ProcessedGoods lagi lewat Export Dock",
                intro = new[] {
                    L("alejandro", "Saatnya membanjiri pasar. Dua puluh lima unit ekspor, dan wilayah El Cuervo akan runtuh dari dalam.") },
                outro = new[] {
                    L("cuervo", "Cukup, Ruiz! Pasarku hancur. Kita bicara... atau kita berperang habis-habisan.") },
                choicePrompt = "El Cuervo menawarkan gencatan senjata berbayar, atau perang terbuka.",
                choices = new[] {
                    new ChoiceOption { label = "Gencatan senjata",
                        effectText = "-$3.000 CleanCash, serangan rival berhenti 3 menit",
                        cleanCost = 3000, truceSeconds = 180f },
                    new ChoiceOption { label = "Perang terbuka",
                        effectText = "Serangan rival datang sekarang, Heat +10",
                        heatDelta = 10f, triggerRivalAttack = true } } },

            // ---------------- Bab 5: imperio
            new Mission { chapter = 4, title = "Enam Bendera",
                kind = ObjectiveKind.Regions, target = 6,
                rewardClean = 6000,
                objectiveText = "Buka total 6 wilayah di peta",
                intro = new[] {
                    L("diego", "Rute kita sudah menjangkau separuh negara bagian. Enam wilayah, Patron, dan peta ini milik kita.") },
                outro = new[] {
                    L("diego", "Enam bendera berkibar. Tinggal membuktikan kekayaannya.") } },
            new Mission { chapter = 4, title = "Sungai Uang Bersih",
                kind = ObjectiveKind.LaunderedDelta, target = 20000,
                rewardClean = 8000,
                objectiveText = "Cuci total $20.000 DirtyCash lagi",
                intro = new[] {
                    L("ernesto", "Dua puluh ribu tercuci, dan bank-bank mulai memanggil kita \"klien prioritas\". Lucu, ya?") },
                outro = new[] {
                    L("ernesto", "Arus uang bersih kita sekarang sebesar sungai Rio Bravo.") } },
            new Mission { chapter = 4, title = "El Patron",
                kind = ObjectiveKind.CleanCash, target = 75000,
                rewardClean = 10000,
                objectiveText = "Capai saldo CleanCash $75.000",
                intro = new[] {
                    L("alejandro", "Dari farm kecil di gurun sampai ke sini. Satu langkah lagi: $75.000 uang bersih, dan tak ada yang berani menyentuh kita.") },
                outro = new[] {
                    L("alejandro", "Lihat peta itu. Dulu kita petani gurun. Sekarang... kita adalah imperio."),
                    L("rosa", "Selamat, Patron. Valle Inicial bangga padamu.") },
                choicePrompt = "Bagaimana El Patron akan dikenang?",
                choices = new[] {
                    new ChoiceOption { label = "Raja bayangan",
                        effectText = "Heat -30, berkuasa dalam senyap",
                        heatDelta = -30f },
                    new ChoiceOption { label = "Terang-terangan",
                        effectText = "+$15.000 DirtyCash, Heat +20",
                        dirtyGain = 15000, heatDelta = 20f } } },
        };

        // ---------------------------------------------------------- keadaan
        int _missionIndex;
        Stage _stage = Stage.Intro;
        int _baseline;
        readonly List<int> _choices = new List<int>(); // misi*10 + opsi
        readonly List<DialogueLine> _queue = new List<DialogueLine>();
        int _lineIndex;
        bool _choicePending;
        bool _showingChoice;
        float _truceLeft;
        float _checkTimer;
        bool _initialized;

        public event Action OnStoryChanged;

        public int MissionIndex => _missionIndex;
        public Stage CurrentStage => _stage;
        public int Baseline => _baseline;
        public float TruceSecondsLeft => _truceLeft;
        public IReadOnlyList<int> ChoicesEncoded => _choices;
        public bool IsCampaignComplete => _stage == Stage.Complete;
        public Mission CurrentMission =>
            _stage == Stage.Complete || _missionIndex >= Missions.Length
                ? null : Missions[_missionIndex];
        public string LastEventText { get; private set; } = "";

        public bool HasPendingDialogue =>
            _showingChoice || (_queue.Count > 0 && _lineIndex < _queue.Count);
        public bool IsShowingChoice => _showingChoice;
        public DialogueLine CurrentLine =>
            !_showingChoice && _lineIndex < _queue.Count
                ? _queue[_lineIndex] : null;

        public int ObjectiveTarget =>
            CurrentMission != null ? CurrentMission.target : 0;

        public int ObjectiveProgress
        {
            get
            {
                var m = CurrentMission;
                if (m == null) return 0;
                int value = MetricValue(m);
                if (IsDelta(m.kind)) value -= _baseline;
                return Mathf.Clamp(value, 0, m.target);
            }
        }

        static bool IsDelta(ObjectiveKind kind) =>
            kind == ObjectiveKind.GoodsSoldDelta ||
            kind == ObjectiveKind.LaunderedDelta ||
            kind == ObjectiveKind.BribesDelta ||
            kind == ObjectiveKind.AttacksRepelledDelta;

        void Awake() => Init();

        /// <summary>Inisialisasi singleton (juga dipanggil perekam).</summary>
        public void Init()
        {
            if (_initialized) { Instance = this; return; }
            _initialized = true;
            Instance = this;
            StartMission(0);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Timer cek objektif + gencatan (perekam manual).</summary>
        public void Tick(float deltaTime)
        {
            if (_truceLeft > 0f)
            {
                _truceLeft -= deltaTime;
                if (_truceLeft <= 0f)
                {
                    _truceLeft = 0f;
                    var rival = RivalCartelManager.Instance;
                    if (rival != null) rival.AutoAttacksEnabled = true;
                    LastEventText = "Gencatan senjata berakhir.";
                    Debug.Log("TAHAP16_GENCATAN_BERAKHIR");
                    OnStoryChanged?.Invoke();
                }
            }
            if (_stage != Stage.Active) return;
            _checkTimer += deltaTime;
            if (_checkTimer >= 0.4f)
            {
                _checkTimer = 0f;
                CheckObjectiveNow();
            }
        }

        void StartMission(int index)
        {
            _missionIndex = Mathf.Clamp(index, 0, Missions.Length - 1);
            _stage = Stage.Intro;
            _baseline = MetricValue(Missions[_missionIndex]);
            QueueDialogue(Missions[_missionIndex].intro, false);
            var m = Missions[_missionIndex];
            Debug.Log("TAHAP16_MISI_MULAI misi=" + (_missionIndex + 1) +
                      "/15 bab=" + (m.chapter + 1) + " judul=" + m.title +
                      " objektif=" + m.objectiveText +
                      " baseline=" + _baseline);
            OnStoryChanged?.Invoke();
        }

        void QueueDialogue(DialogueLine[] lines, bool withChoice)
        {
            _queue.Clear();
            if (lines != null) _queue.AddRange(lines);
            _lineIndex = 0;
            _choicePending = withChoice;
            _showingChoice = _queue.Count == 0 && withChoice;
        }

        /// <summary>Lanjut ke baris dialog berikutnya / pilihan / selesai.</summary>
        public void AdvanceDialogue()
        {
            if (_showingChoice) return;
            if (_lineIndex < _queue.Count - 1)
            {
                _lineIndex++;
                OnStoryChanged?.Invoke();
                return;
            }
            if (_choicePending)
            {
                _showingChoice = true;
                OnStoryChanged?.Invoke();
                return;
            }
            FinishDialogue();
        }

        void FinishDialogue()
        {
            _queue.Clear();
            _lineIndex = 0;
            _choicePending = false;
            _showingChoice = false;
            if (_stage == Stage.Intro)
            {
                _stage = Stage.Active;
                Debug.Log("TAHAP16_OBJEKTIF_AKTIF misi=" +
                          (_missionIndex + 1) + " progres=" +
                          ObjectiveProgress + "/" + ObjectiveTarget);
                OnStoryChanged?.Invoke();
                CheckObjectiveNow(); // mungkin sudah terpenuhi
            }
            else if (_stage == Stage.Outro)
            {
                if (_missionIndex >= Missions.Length - 1)
                {
                    _stage = Stage.Complete;
                    LastEventText = "Kampanye cerita selesai. Imperio berdiri!";
                    Debug.Log("TAHAP16_KAMPANYE_SELESAI pilihan=" +
                              _choices.Count);
                    OnStoryChanged?.Invoke();
                }
                else StartMission(_missionIndex + 1);
            }
        }

        /// <summary>Cek objektif sekarang; selesaikan misi bila tercapai.</summary>
        public bool CheckObjectiveNow()
        {
            if (_stage != Stage.Active) return false;
            var m = CurrentMission;
            if (m == null || ObjectiveProgress < m.target) return false;
            _stage = Stage.Outro;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null && m.rewardClean > 0)
                eco.AddCleanCash(m.rewardClean);
            LastEventText = "Misi selesai: " + m.title + " (hadiah $" +
                            m.rewardClean.ToString("N0") + " CleanCash)";
            QueueDialogue(m.outro, m.choices != null);
            Debug.Log("TAHAP16_MISI_SELESAI misi=" + (_missionIndex + 1) +
                      "/15 judul=" + m.title + " hadiah=" + m.rewardClean +
                      " clean=" + (eco != null ? eco.CleanCash : -1));
            OnStoryChanged?.Invoke();
            return true;
        }

        public bool CanAfford(ChoiceOption option)
        {
            var eco = EconomyAndHeatManager.Instance;
            return option != null &&
                   (option.cleanCost <= 0 ||
                    (eco != null && eco.CleanCash >= option.cleanCost));
        }

        /// <summary>Pilih opsi bercabang: efek nyata langsung diterapkan.</summary>
        public bool ChooseOption(int optionIndex)
        {
            var m = CurrentMission;
            if (!_showingChoice || m == null || m.choices == null ||
                optionIndex < 0 || optionIndex >= m.choices.Length)
                return false;
            var option = m.choices[optionIndex];
            if (!CanAfford(option)) return false;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
            {
                if (option.cleanCost > 0)
                    eco.TrySpendCleanCash(option.cleanCost);
                if (option.cleanGain > 0) eco.AddCleanCash(option.cleanGain);
                if (option.dirtyGain > 0) eco.AddDirtyCash(option.dirtyGain);
                if (option.dirtyLoss > 0)
                    eco.AddDirtyCash(-Mathf.Min(option.dirtyLoss,
                                                eco.DirtyCash));
                if (option.heatDelta > 0f) eco.AddHeat(option.heatDelta);
                else if (option.heatDelta < 0f)
                    eco.ReduceHeat(-option.heatDelta);
            }
            var rival = RivalCartelManager.Instance;
            if (option.truceSeconds > 0f && rival != null)
            {
                rival.AutoAttacksEnabled = false;
                _truceLeft = option.truceSeconds;
            }
            bool attackLaunched = false;
            if (option.triggerRivalAttack && rival != null)
            {
                var buildings = PlayerBuildings();
                if (buildings.Count > 0)
                    attackLaunched = rival.TriggerAttack(buildings[0]);
            }
            _choices.RemoveAll(c => c / 10 == _missionIndex);
            _choices.Add(_missionIndex * 10 + optionIndex);
            LastEventText = "Pilihan: " + option.label + " (" +
                            option.effectText + ")";
            Debug.Log("TAHAP16_PILIHAN misi=" + (_missionIndex + 1) +
                      " opsi=" + optionIndex + " label=" + option.label +
                      " clean=" + (eco != null ? eco.CleanCash : -1) +
                      " dirty=" + (eco != null ? eco.DirtyCash : -1) +
                      " heat=" + (eco != null
                          ? eco.GlobalHeat.ToString("F0") : "-") +
                      " gencatan=" + _truceLeft.ToString("F0") +
                      " seranganRival=" + attackLaunched);
            FinishDialogue();
            return true;
        }

        /// <summary>Pilihan tercatat untuk misi (-1 = belum memilih).</summary>
        public int ChoiceForMission(int missionIndex)
        {
            foreach (int c in _choices)
                if (c / 10 == missionIndex) return c % 10;
            return -1;
        }

        /// <summary>Mulai ulang kampanye dari Bab 1 (game baru).</summary>
        public void ResetStory()
        {
            _choices.Clear();
            _truceLeft = 0f;
            var rival = RivalCartelManager.Instance;
            if (rival != null) rival.AutoAttacksEnabled = true;
            LastEventText = "";
            StartMission(0);
        }

        /// <summary>Pulihkan keadaan cerita dari save JSON (Tahap 16).</summary>
        public void RestoreState(int missionIndex, int baseline, int stage,
                                 List<int> choices, float truceSecondsLeft)
        {
            _initialized = true;
            Instance = this;
            _missionIndex = Mathf.Clamp(missionIndex, 0,
                                        Missions.Length - 1);
            _baseline = baseline;
            _stage = (Stage)Mathf.Clamp(stage, 0, 3);
            _choices.Clear();
            if (choices != null) _choices.AddRange(choices);
            _truceLeft = Mathf.Max(0f, truceSecondsLeft);
            var rival = RivalCartelManager.Instance;
            if (rival != null && _truceLeft > 0f)
                rival.AutoAttacksEnabled = false;
            var m = Missions[_missionIndex];
            if (_stage == Stage.Intro) QueueDialogue(m.intro, false);
            else if (_stage == Stage.Outro)
                QueueDialogue(m.outro, m.choices != null &&
                               ChoiceForMission(_missionIndex) < 0);
            else QueueDialogue(null, false);
            Debug.Log("TAHAP16_PULIH misi=" + (_missionIndex + 1) +
                      "/15 tahap=" + _stage + " baseline=" + _baseline +
                      " pilihan=" + _choices.Count +
                      " gencatan=" + _truceLeft.ToString("F0"));
            OnStoryChanged?.Invoke();
        }

        // ------------------------------------------------------ metrik nyata
        List<BuildingBase> PlayerBuildings()
        {
            var list = new List<BuildingBase>();
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return list;
            var tm = TerritoryManager.Instance;
            foreach (var b in eco.Buildings)
            {
                if (b == null || !b.IsPlaced || !b.enabled) continue;
                bool reveal = false;
                if (tm != null && tm.regions != null)
                    foreach (var r in tm.regions)
                        if (r != null && r.revealRoot != null &&
                            b.transform.IsChildOf(r.revealRoot.transform))
                        { reveal = true; break; }
                if (!reveal) list.Add(b);
            }
            return list;
        }

        int MetricValue(Mission m)
        {
            var eco = EconomyAndHeatManager.Instance;
            var rival = RivalCartelManager.Instance;
            switch (m.kind)
            {
                case ObjectiveKind.BuildKind:
                {
                    int n = 0;
                    foreach (var b in PlayerBuildings())
                        if (b.buildingName == m.buildingKind) n++;
                    return n;
                }
                case ObjectiveKind.GoodsSoldDelta:
                {
                    int n = 0;
                    foreach (var b in PlayerBuildings())
                        if (b is ExportDock d) n += d.GoodsSold;
                    return n;
                }
                case ObjectiveKind.LaunderedDelta:
                {
                    int n = 0;
                    foreach (var b in PlayerBuildings())
                        if (b is LaunderingBuilding l) n += l.TotalLaundered;
                    return n;
                }
                case ObjectiveKind.BribesDelta:
                    return rival != null ? rival.TotalBribes : 0;
                case ObjectiveKind.Lieutenants:
                    return LieutenantSystem.Instance != null
                        ? LieutenantSystem.Instance.HiredCount : 0;
                case ObjectiveKind.Guards:
                    return rival != null ? rival.TotalGuards : 0;
                case ObjectiveKind.AttacksRepelledDelta:
                    return rival != null ? rival.AttacksRepelled : 0;
                case ObjectiveKind.Regions:
                {
                    var tm = TerritoryManager.Instance;
                    if (tm == null || tm.regions == null) return 1;
                    int n = 0;
                    foreach (var r in tm.regions)
                        if (r != null && r.unlocked) n++;
                    return Mathf.Max(1, n);
                }
                case ObjectiveKind.Research:
                    return ResearchTreeManager.Instance != null
                        ? ResearchTreeManager.Instance.UnlockedCount : 0;
                case ObjectiveKind.CleanCash:
                    return eco != null ? eco.CleanCash : 0;
                default:
                    return 0;
            }
        }
    }
}
