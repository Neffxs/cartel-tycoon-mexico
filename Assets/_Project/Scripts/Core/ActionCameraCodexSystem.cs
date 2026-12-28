using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Building;
using GameTycoon.Camera;
using GameTycoon.UI;

namespace GameTycoon.Core
{
    /// <summary>Kategori ensiklopedia Cartel Codex (Tahap 48).</summary>
    public enum CodexCategory
    {
        Buildings = 0,
        Smuggling = 1,
        Terror = 2,
        Lieutenants = 3,
    }

    /// <summary>
    /// TAHAP 48: Kamera Aksi Otomatis &amp; Cartel Codex.
    /// Banner peringatan yang sudah ada (raid polisi HUD,
    /// serangan rival, pos pemeriksaan) dibuat BISA DIKETUK
    /// tanpa mengubah script HUD/kamera lama: mengetuknya
    /// menerbangkan kamera isometrik dengan halus (smoothing
    /// bawaan MobileIsometricCamera) langsung ke lokasi
    /// kejadian + cincin penanda berdenyut di tanah.
    /// Ensiklopedia Codex dibangun dari data NYATA game:
    /// daftar bangunan dari BuildingPlacementSystem (biaya,
    /// heat, footprint prefab), ambang bintang teror dari
    /// EconomyAndHeatManager, dan 9 skill letnan dari
    /// LieutenantSystem.SkillDefinitions, ditambah aturan
    /// penyelundupan (penyamaran, pos pemeriksaan/sergap,
    /// rute darat/laut/udara). Statistik ketukan banner,
    /// penerbangan kamera, pembukaan/pencarian Codex dan
    /// entri terakhir ikut save JSON SaveLoadManager.
    /// </summary>
    public class ActionCameraCodexSystem : MonoBehaviour
    {
        public static ActionCameraCodexSystem Instance
        { get; private set; }

        public class CodexEntry
        {
            public CodexCategory category;
            public string title;
            public string body;
            public string keywords;
        }

        public struct ActiveAlert
        {
            public bool valid;
            public string kind;   // raid / rival / ambush / manual
            public string title;
            public Vector3 position;
        }

        public int BannerTaps { get; private set; }
        public int CameraFlights { get; private set; }
        public int CameraArrivals { get; private set; }
        public int CodexOpens { get; private set; }
        public int CodexSearches { get; private set; }
        public int EntriesRead { get; private set; }
        public int LastCategory { get; private set; } = -1;
        public string LastSearch { get; private set; } = "";
        public string LastEntryTitle { get; private set; } = "";
        public bool IsFlying { get; private set; }
        public Vector3 FlightDestination { get; private set; }
        public string FlightTitle { get; private set; } = "";
        public bool MarkerVisible =>
            _marker != null && _marker.activeSelf;
        public int AttachedBannerCount => _attached.Count;

        public event Action OnCodexChanged;

        readonly List<CodexEntry> _entries =
            new List<CodexEntry>();
        readonly HashSet<int> _attached = new HashSet<int>();
        GameObject _marker;
        float _markerSeconds;
        float _pulseTime;
        float _attachTimer;
        string _manualTitle = "";
        Vector3 _manualPosition;
        float _manualSeconds;
        bool _initialized;

        void Awake() => Init();
        void Start() => Init();

        /// <summary>Siapkan sistem (idempoten; perekam manual).</summary>
        public void Init()
        {
            Instance = this;
            if (_initialized) return;
            _initialized = true;
            BuildEntries();
            AttachTappableBanners();
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Majukan penerbangan/penanda (perekam manual).</summary>
        public void Tick(float deltaTime)
        {
            if (!_initialized) Init();
            _attachTimer -= deltaTime;
            if (_attachTimer <= 0f)
            {
                _attachTimer = 1f;
                AttachTappableBanners();
            }
            if (_manualSeconds > 0f) _manualSeconds -= deltaTime;

            var iso = FindFirstObjectByType<MobileIsometricCamera>();
            if (IsFlying && iso != null)
            {
                Vector3 cur = iso.target;
                cur.y = 0f;
                Vector3 dst = FlightDestination;
                dst.y = 0f;
                if (Vector3.Distance(cur, dst) < 1.6f)
                {
                    IsFlying = false;
                    CameraArrivals++;
                    _markerSeconds = Mathf.Max(_markerSeconds, 2.5f);
                    OnCodexChanged?.Invoke();
                }
            }
            if (_marker != null && _marker.activeSelf)
            {
                _pulseTime += deltaTime;
                float s = 16f + Mathf.Sin(_pulseTime * 5f) * 1.6f;
                _marker.transform.localScale =
                    new Vector3(s, 0.18f, s);
                _markerSeconds -= deltaTime;
                if (_markerSeconds <= 0f && !IsFlying)
                    _marker.SetActive(false);
            }
        }

        // -------------------------------------- banner bisa diketuk
        /// <summary>
        /// Pasang Button pada banner peringatan lama (raid HUD,
        /// rival, pos pemeriksaan) tanpa mengubah scriptnya.
        /// Aman dipanggil berulang; tiap banner hanya sekali.
        /// </summary>
        public void AttachTappableBanners()
        {
            var hud = FindFirstObjectByType<TycoonHUDManager>();
            if (hud != null) Attach(hud.raidBanner, "raid");
            var rivalUi = FindFirstObjectByType<RivalThreatUI>();
            if (rivalUi != null) Attach(rivalUi.BannerRoot, "rival");
            var cpUi = FindFirstObjectByType<CheckpointUI>();
            if (cpUi != null) Attach(cpUi.BannerRoot, "ambush");
        }

        void Attach(GameObject banner, string kind)
        {
            if (banner == null) return;
            int id = banner.GetInstanceID();
            if (_attached.Contains(id)) return;
            var button = banner.GetComponent<Button>();
            if (button == null) button = banner.AddComponent<Button>();
            // Gambar banner jadi target ketuk; tombol anak
            // (mis. TEBUSAN) tetap di atas dan tetap berfungsi.
            var image = banner.GetComponent<Image>();
            if (image != null)
            {
                image.raycastTarget = true;
                button.targetGraphic = image;
            }
            string captured = kind;
            button.onClick.AddListener(() => TapAlert(captured));
            _attached.Add(id);
        }

        /// <summary>
        /// Peringatan aktif terpenting sekarang: serangan rival
        /// &gt; raid polisi &gt; penyergapan pos &gt; manual.
        /// Lokasi raid = bangunan terpasang penghasil heat
        /// terbesar (pusat operasi yang ditutup polisi).
        /// </summary>
        public ActiveAlert CurrentAlert()
        {
            var rival = RivalCartelManager.Instance;
            if (rival != null && rival.AttackActive &&
                rival.AttackTarget != null)
                return new ActiveAlert
                {
                    valid = true, kind = "rival",
                    title = "SERANGAN RIVAL: " +
                            rival.AttackTarget.buildingName,
                    position = rival.AttackTarget.transform.position,
                };

            var eco = EconomyAndHeatManager.Instance;
            if (eco != null && eco.RaidSecondsRemaining > 0f)
            {
                BuildingBase hottest = null;
                foreach (var b in eco.Buildings)
                {
                    if (b == null || !b.IsPlaced) continue;
                    if (hottest == null ||
                        b.heatGeneratedPerTick >
                            hottest.heatGeneratedPerTick)
                        hottest = b;
                }
                return new ActiveAlert
                {
                    valid = true, kind = "raid",
                    title = "RAID POLISI" +
                        (hottest != null
                            ? ": " + hottest.buildingName : ""),
                    position = hottest != null
                        ? hottest.transform.position
                        : Vector3.zero,
                };
            }

            var cpUi = FindFirstObjectByType<CheckpointUI>();
            var checkpoints =
                PoliceCheckpointSystem.Instance;
            if (cpUi != null && cpUi.IsBannerVisible &&
                checkpoints != null)
                return new ActiveAlert
                {
                    valid = true, kind = "ambush",
                    title = "POS PEMERIKSAAN / PENYERGAPAN",
                    position = checkpoints.FirstCheckpointPosition,
                };

            if (_manualSeconds > 0f)
                return new ActiveAlert
                {
                    valid = true, kind = "manual",
                    title = _manualTitle,
                    position = _manualPosition,
                };
            return new ActiveAlert { valid = false };
        }

        /// <summary>
        /// API untuk sistem lain: naikkan peringatan berlokasi
        /// yang bannernya bisa diketuk ke titik kejadian.
        /// </summary>
        public void RaiseAlert(string title, Vector3 position,
                               float seconds = 12f)
        {
            _manualTitle = title ?? "";
            _manualPosition = position;
            _manualSeconds = Mathf.Max(1f, seconds);
            OnCodexChanged?.Invoke();
        }

        /// <summary>Ketuk banner: terbang ke lokasi kejadian.</summary>
        public bool TapAlert(string preferredKind = null)
        {
            var alert = CurrentAlert();
            if (!alert.valid) return false;
            // Banner spesifik yang diketuk menang bila cocok;
            // selain itu peringatan terpenting yang dipakai.
            BannerTaps++;
            return FlyTo(alert.position, alert.title);
        }

        /// <summary>
        /// Terbang halus ke titik tanah: tujuan kamera digeser,
        /// smoothing bawaan kamera yang menggerakkannya, zoom
        /// ditarik ke jarak aksi, cincin penanda menyala.
        /// </summary>
        public bool FlyTo(Vector3 position, string title)
        {
            var iso = FindFirstObjectByType<MobileIsometricCamera>();
            if (iso == null) return false;
            position.y = 0f;
            float zoom = Mathf.Min(iso.DesiredZoom, 20f);
            if (zoom < 14f) zoom = 16f;
            iso.SetDesired(position, iso.DesiredYaw, zoom);
            FlightDestination = iso.DesiredTarget;
            FlightTitle = title ?? "";
            IsFlying = true;
            CameraFlights++;
            ShowMarker(FlightDestination);
            OnCodexChanged?.Invoke();
            return true;
        }

        void ShowMarker(Vector3 position)
        {
            if (_marker == null)
            {
                _marker = GameObject.CreatePrimitive(
                    PrimitiveType.Cylinder);
                _marker.name = "PenandaKameraAksi";
                var col = _marker.GetComponent<Collider>();
                if (col != null) Destroy(col);
                var shader = Shader.Find(
                    "Universal Render Pipeline/Lit") ??
                    Shader.Find("Standard");
                var mat = new Material(shader)
                {
                    color = new Color(1f, 0.32f, 0.08f, 0.85f),
                };
                _marker.GetComponent<Renderer>().material = mat;
            }
            _marker.transform.position =
                new Vector3(position.x, 0.12f, position.z);
            _marker.transform.localScale =
                new Vector3(16f, 0.18f, 16f);
            _marker.SetActive(true);
            _markerSeconds = 6f;
            _pulseTime = 0f;
        }

        // -------------------------------------------------- Codex
        public IReadOnlyList<CodexEntry> Entries
        {
            get
            {
                if (_entries.Count == 0) BuildEntries();
                return _entries;
            }
        }

        /// <summary>Cari entri: kata kunci + filter kategori (-1=semua).</summary>
        public List<CodexEntry> Search(string query, int category)
        {
            var result = new List<CodexEntry>();
            string q = (query ?? "").Trim().ToLowerInvariant();
            foreach (var e in Entries)
            {
                if (category >= 0 &&
                    (int)e.category != category) continue;
                if (q.Length > 0 &&
                    !e.title.ToLowerInvariant().Contains(q) &&
                    !e.body.ToLowerInvariant().Contains(q) &&
                    !(e.keywords ?? "").Contains(q)) continue;
                result.Add(e);
            }
            return result;
        }

        public void NoteCodexOpened()
        {
            CodexOpens++;
            OnCodexChanged?.Invoke();
        }

        public void NoteSearch(string query, int category)
        {
            LastSearch = query ?? "";
            LastCategory = category;
            if (LastSearch.Trim().Length > 0) CodexSearches++;
            OnCodexChanged?.Invoke();
        }

        public void NoteEntryRead(CodexEntry entry)
        {
            if (entry == null) return;
            EntriesRead++;
            LastEntryTitle = entry.title;
            LastCategory = (int)entry.category;
            OnCodexChanged?.Invoke();
        }

        void Add(CodexCategory cat, string title, string body,
                 string keywords = "")
        {
            _entries.Add(new CodexEntry
            {
                category = cat, title = title, body = body,
                keywords = keywords.ToLowerInvariant(),
            });
        }

        void BuildEntries()
        {
            _entries.Clear();

            // Bangunan: dari prefab nyata menu bangun.
            var placement =
                FindFirstObjectByType<BuildingPlacementSystem>();
            var seen = new HashSet<string>();
            if (placement != null && placement.buildingOptions != null)
            {
                foreach (var option in placement.buildingOptions)
                {
                    if (option == null) continue;
                    var bb = option.GetComponent<BuildingBase>();
                    if (bb == null || !seen.Add(bb.buildingName))
                        continue;
                    Add(CodexCategory.Buildings, bb.buildingName,
                        DescribeBuilding(bb.buildingName) +
                        "\n\nBiaya bangun: $" +
                        bb.buildCost.ToString("N0") +
                        "  •  Heat: " +
                        bb.heatGeneratedPerTick.ToString("F2") +
                        "/tick  •  Tapak: " +
                        bb.footprint.x.ToString("F0") + "x" +
                        bb.footprint.y.ToString("F0") +
                        "\nBangunan bisa di-upgrade sampai Lv" +
                        BuildingBase.MaxLevel +
                        " (kapasitas & kecepatan naik), diberi " +
                        "penjaga, diprioritaskan, atau dijeda " +
                        "untuk mendinginkan heat.",
                        "bangunan building biaya heat upgrade");
                }
            }
            if (seen.Count == 0)
                Add(CodexCategory.Buildings, "Bangunan",
                    "Bangun lewat menu BANGUN: produksi, gudang, " +
                    "pengemasan, pencucian uang, dan bisnis depan.",
                    "bangunan building");

            // Penyelundupan: aturan sistem nyata.
            Add(CodexCategory.Smuggling, "Rantai Penyelundupan",
                "Alur barang: produksi → gudang → pengemasan & " +
                "penyamaran → kurir truk/van → Export Dock, " +
                "dermaga rahasia (laut), atau landasan udara. " +
                "Barang terjual jadi Dirty Cash; cuci lewat " +
                "Laundromat, bisnis depan, atau kripto offshore " +
                "menjadi Clean Cash untuk membangun & menyuap.",
                "rantai chain kurir ekspor dirty clean");
            Add(CodexCategory.Smuggling, "Penyamaran Komoditas",
                "Pengemasan memberi rating penyamaran (mis. peti " +
                "alpukat, kaleng kopi, suku cadang). Rating " +
                "lebih tinggi = peluang lolos pos pemeriksaan " +
                "lebih besar, tetapi biaya kemasan per peti " +
                "naik. Letnan Smuggler menambah rating pos.",
                "penyamaran concealment cover rating kemasan");
            Add(CodexCategory.Smuggling,
                "Pos Pemeriksaan & Penyerangan",
                "Truk yang melewati pos polisi diundi: rating " +
                "penyamaran melawan kewaspadaan petugas. Kalah " +
                "tipis = sebagian muatan disita + heat naik. " +
                "Kalah telak (selisih " +
                PoliceCheckpointSystem.AmbushMargin.ToString("F0") +
                "+) = PENYERGAPAN: seluruh muatan disita, " +
                "denda sampai $" +
                PoliceCheckpointSystem.AmbushFine.ToString("N0") +
                ", truk ditahan " +
                PoliceCheckpointSystem.AmbushHoldSeconds
                    .ToString("F1") +
                " detik. Suap petugas membuka jendela aman " +
                "sementara; skill Hantu Perbatasan mencegah " +
                "penyergapan sama sekali.",
                "pos checkpoint ambush sergapan suap bribe");
            Add(CodexCategory.Smuggling, "Rute Laut & Udara",
                "Kapal dari dermaga rahasia membawa muatan besar " +
                "tetapi berisiko terdeteksi patroli; berlayar " +
                "malam hari lebih aman. Pesawat dari landasan " +
                "udara cepat dan bisa membawa uang tunai, " +
                "tetapi bahan bakar mahal dan buffer landasan " +
                "terbatas. Keduanya melewati pos jalan raya.",
                "laut sea kapal udara air pesawat dock");
            Add(CodexCategory.Smuggling, "Heat & Raid Polisi",
                "Produksi dan penjualan menaikkan Heat 0-100. " +
                "Di Heat 100 polisi menyerbu: bangunan " +
                "dinonaktifkan sementara, lalu Heat turun ke " +
                "level aman. Turunkan Heat dengan menjeda " +
                "produksi, menyuap pejabat, bisnis depan, dan " +
                "jaringan informan. Banner RAID bisa diketuk " +
                "untuk menerbangkan kamera ke lokasi raid.",
                "heat raid polisi suap banner kamera");

            // Teror: ambang & respons nyata.
            var eco = EconomyAndHeatManager.Instance;
            for (int stars = 1; stars <= 5; stars++)
            {
                float threshold =
                    EconomyAndHeatManager.TerrorStarThresholds[
                        stars - 1];
                string response = stars switch
                {
                    1 => "Patroli Polisi Lokal",
                    2 => "Patroli Polisi Diperkuat",
                    3 => "SWAT Taktis Dikerahkan",
                    4 => "Helikopter DEA + Blokade Jalan",
                    _ => "PERBURUAN FEDERAL DEA",
                };
                Add(CodexCategory.Terror,
                    "Bintang Teror " + stars + " ★",
                    "Terbuka saat Skor Teror nasional mencapai " +
                    threshold.ToString("F0") +
                    "/100. Respons negara: " + response +
                    ". Skor naik dari heat yang dihasilkan (" +
                    EconomyAndHeatManager.TerrorPerHeat
                        .ToString("F2") +
                    " per poin heat) dan melonjak +" +
                    EconomyAndHeatManager.TerrorPerRaid
                        .ToString("F0") +
                    " tiap raid. Skor meluruh perlahan saat " +
                    "Heat rendah, jadi bermain senyap adalah " +
                    "cara menurunkan bintang.",
                    "teror terror bintang star dea swat heat");
            }
            Add(CodexCategory.Terror, "Menurunkan Bintang Teror",
                "Jaga Heat di bawah 40 agar Skor Teror meluruh " +
                "cepat (" +
                EconomyAndHeatManager.TerrorDecayCalm
                    .ToString("F2") +
                "/detik), hindari raid beruntun, dan pakai " +
                "suap/informan sebelum bintang naik. Bintang " +
                "tinggi memicu respons bersenjata yang " +
                "menyerang bangunan dan memblokade jalan.",
                "teror turun decay senyap suap");

            // Letnan: 9 skill nyata + aturan XP.
            foreach (var def in LieutenantSystem.SkillDefinitions)
            {
                Add(CodexCategory.Lieutenants,
                    LieutenantSystem.BranchName(def.branch) +
                    " T" + def.tier + ": " + def.name,
                    "Cabang " +
                    LieutenantSystem.BranchName(def.branch) +
                    ", tier " + def.tier + " dari " +
                    LieutenantSystem.SkillTiersPerBranch +
                    ".\nEfek: " + def.description +
                    ".\nBuka berurutan dengan poin skill; " +
                    "spesialisasi letnan mengikuti cabang " +
                    "dengan tier tertinggi.",
                    "letnan lieutenant skill " +
                    LieutenantSystem.BranchName(def.branch)
                        .ToLowerInvariant());
            }
            Add(CodexCategory.Lieutenants, "XP, Level & Gaji Letnan",
                "Letnan naik level sampai Lv" +
                LieutenantSystem.MaxLieutenantLevel +
                " dari XP tugas, istirahat, dan gaji tepat " +
                "waktu; tiap level memberi poin skill. Respec " +
                "pohon skill berharga $" +
                LieutenantSystem.RespecCost.ToString("N0") +
                ". Gaji yang telat menurunkan loyalitas dan " +
                "bisa memicu pengkhianatan; Capo memberi bonus " +
                "ke seluruh organisasi.",
                "letnan xp level gaji loyalitas capo respec");
        }

        static string DescribeBuilding(string name)
        {
            string n = name.ToLowerInvariant();
            if (n.Contains("orchard") || n.Contains("farm") ||
                n.Contains("plantation"))
                return "Lahan produksi bahan baku. Hasil panen " +
                       "dikirim kurir ke gudang/pengolahan.";
            if (n.Contains("lab") || n.Contains("refiner") ||
                n.Contains("factory"))
                return "Mengolah bahan baku menjadi barang " +
                       "bernilai tinggi, dengan heat besar.";
            if (n.Contains("warehouse") || n.Contains("gudang"))
                return "Menyimpan bahan & barang jadi; kapasitas " +
                       "naik per level, jaga jangan sampai penuh.";
            if (n.Contains("packag") || n.Contains("conceal"))
                return "Mengemas barang dengan penyamaran legal " +
                       "agar lolos pos pemeriksaan.";
            if (n.Contains("laundromat") || n.Contains("launder"))
                return "Mencuci Dirty Cash menjadi Clean Cash " +
                       "secara bertahap.";
            if (n.Contains("gas") || n.Contains("restaurant") ||
                n.Contains("hotel") || n.Contains("front") ||
                n.Contains("shop") || n.Contains("bar"))
                return "Bisnis depan legal: menghasilkan Clean " +
                       "Cash bersih dan meredam heat sekitar.";
            if (n.Contains("dock") || n.Contains("port") ||
                n.Contains("cove"))
                return "Titik ekspor: barang terjual menjadi " +
                       "Dirty Cash (atau berlayar via rute laut).";
            if (n.Contains("air") || n.Contains("hangar"))
                return "Landasan udara untuk rute pesawat cepat " +
                       "barang & uang tunai.";
            if (n.Contains("vault") || n.Contains("brankas"))
                return "Brankas menyimpan tas Dirty Cash fisik " +
                       "sebelum konvoi mengangkutnya.";
            if (n.Contains("crypto") || n.Contains("offshore"))
                return "Mengonversi Dirty Cash lewat kripto & " +
                       "rekening offshore, risiko audit berkala.";
            if (n.Contains("headquarter") || n.Contains("mansion") ||
                n.Contains("hq"))
                return "Markas kartel: pusat komando dan simbol " +
                       "kekuasaan dinasti.";
            return "Bagian dari rantai operasi kartel; ketuk " +
                   "bangunan di peta untuk detail & upgrade.";
        }

        // ------------------------------------------- save / reset
        public void ResetCodex()
        {
            BannerTaps = 0;
            CameraFlights = 0;
            CameraArrivals = 0;
            CodexOpens = 0;
            CodexSearches = 0;
            EntriesRead = 0;
            LastCategory = -1;
            LastSearch = "";
            LastEntryTitle = "";
            IsFlying = false;
            _manualSeconds = 0f;
            if (_marker != null) _marker.SetActive(false);
            OnCodexChanged?.Invoke();
        }

        public void RestoreState(int bannerTaps, int flights,
            int arrivals, int opens, int searches, int entriesRead,
            int lastCategory, string lastSearch, string lastEntry)
        {
            BannerTaps = Mathf.Max(0, bannerTaps);
            CameraFlights = Mathf.Max(0, flights);
            CameraArrivals = Mathf.Max(0, arrivals);
            CodexOpens = Mathf.Max(0, opens);
            CodexSearches = Mathf.Max(0, searches);
            EntriesRead = Mathf.Max(0, entriesRead);
            LastCategory = lastCategory;
            LastSearch = lastSearch ?? "";
            LastEntryTitle = lastEntry ?? "";
            OnCodexChanged?.Invoke();
        }
    }
}
