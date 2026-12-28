using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>Jenis lokasi penempatan informan Tahap 37.</summary>
    public enum InformantSiteKind { PolicePrecinct, RivalTown }

    /// <summary>Jenis operasi musuh yang direncanakan intelijen.</summary>
    public enum IntelThreatKind { DeaConvoyRaid, RivalRaid }

    /// <summary>
    /// Tahap 37: Jaringan Informan &amp; Sadap Radar Polisi.
    /// Pemain membayar retainer CleanCash MINGGUAN (1 minggu =
    /// 7 hari game = 420 detik, hari = 60 detik Tahap 23) untuk
    /// menempatkan informan di kantor polisi (precinct) tiap
    /// region dan di kota rival tiap region. Retainer pertama
    /// dibayar di muka, perpanjangan otomatis tiap minggu; bila
    /// CleanCash kurang informan "gelap" (nonaktif), dan tiap
    /// perpanjangan ada peluang 8% informan terbongkar (hilang +
    /// Heat +6).
    ///
    /// Operasi musuh terencana (sistem raid/serangan lama TIDAK
    /// diubah; ini lapisan operasi tambahan ber-cooldown panjang):
    /// - Konvoi raid DEA direncanakan saat Heat &gt;= 75, tiba
    ///   120 detik kemudian dan memicu raid polisi lama (Heat
    ///   dipaksa 100). Bila pemain menurunkan Heat di bawah 55
    ///   sebelum tiba (mis. suap pejabat), operasi DIBATALKAN
    ///   dan konvoi putar balik.
    /// - Raid rival direncanakan saat syarat ancaman rival lama
    ///   terpenuhi, tiba 120 detik kemudian dan meluncurkan
    ///   serangan SUV rival lama dari arah kota rival asal.
    /// Tanpa informan operasi datang sebagai kejutan (konvoi
    /// tidak terlihat). Dengan informan di region yang tepat
    /// (precinct region target untuk DEA, kota rival region asal
    /// untuk rival), operasi terungkap 2 MENIT sebelumnya: jalur
    /// konvoi + hitung mundur tampil di Minimap, banner
    /// peringatan muncul, dan konvoi terlihat bergerak di dunia.
    /// </summary>
    public class InformantNetworkSystem : MonoBehaviour
    {
        public static InformantNetworkSystem Instance { get; private set; }

        public const float WarningLeadSeconds = 120f; // 2 menit
        public const float WeekSeconds = 420f;        // 7 hari x 60 dtk
        public const int PrecinctRetainerPerWeek = 600;
        public const int RivalRetainerPerWeek = 450;
        public const float BurnChancePerWeek = 0.08f;
        public const float BurnHeatPenalty = 6f;
        public const float DeaHeatThreshold = 75f;
        public const float DeaCallOffHeat = 55f;
        public const float DeaCooldownSeconds = 360f;
        public const float RivalCooldownSeconds = 360f;
        const float PlanCheckInterval = 5f;

        public class Site
        {
            public int index;
            public InformantSiteKind kind;
            public int regionIndex;
            public string regionName;
            public Vector3 position;
            public bool active;
            public float paidSecondsLeft;
            public int weeksPaid;
            public int Retainer => kind == InformantSiteKind.PolicePrecinct
                ? PrecinctRetainerPerWeek : RivalRetainerPerWeek;
            public string DisplayName =>
                (kind == InformantSiteKind.PolicePrecinct
                    ? "Kantor Polisi " : "Kota Rival ") + regionName;
            internal GameObject root;
            internal GameObject activeMarker;
            internal Transform pulseRing;
            internal TextMesh label;
        }

        public class Threat
        {
            public IntelThreatKind kind;
            public BuildingBase target;
            public Vector3 origin;
            public string originName;
            public int coverageRegionIndex;
            public float secondsLeft;
            public bool revealed;
            public bool leaving; // dibatalkan: konvoi putar balik
            public Vector3 ConvoyPosition { get; internal set; }
            internal GameObject convoyRoot;
            internal readonly List<Transform> convoyUnits =
                new List<Transform>();
            internal readonly List<Renderer> lightBars =
                new List<Renderer>();
            internal float leaveT;
            internal Vector3 leaveFrom;
            public string DisplayName => kind == IntelThreatKind.DeaConvoyRaid
                ? "Konvoi Raid DEA" : "Raid Rival";
            public string CountdownText
            {
                get
                {
                    int s = Mathf.Max(0, Mathf.CeilToInt(secondsLeft));
                    return (s / 60) + ":" + (s % 60).ToString("00");
                }
            }
        }

        readonly List<Site> _sites = new List<Site>();
        readonly List<Threat> _threats = new List<Threat>();
        public IReadOnlyList<Site> Sites => _sites;
        public IReadOnlyList<Threat> Threats => _threats;

        public int ActiveInformants
        {
            get { int n = 0; foreach (var s in _sites) if (s.active) n++; return n; }
        }
        public int WeeklyRetainerTotal
        {
            get
            {
                int n = 0;
                foreach (var s in _sites) if (s.active) n += s.Retainer;
                return n;
            }
        }
        public int TotalRetainersPaid { get; private set; }
        public int TotalWeeksPaid { get; private set; }
        public int WarningsRevealed { get; private set; }
        public int ThreatsArrived { get; private set; }
        public int ThreatsCalledOff { get; private set; }
        public int InformantsBurned { get; private set; }
        public int InformantsLostNoPay { get; private set; }
        public string LastMessage { get; private set; } = "";
        public event Action OnIntelChanged;

        bool _initialized;
        float _planTimer;
        float _deaCooldown = 30f;
        float _rivalCooldown = 180f;
        float _time;
        float? _forcedBurnRoll;
        float _forcedBurnRollSecondsLeft;

        void Awake() => Init();

        /// <summary>Bangun lokasi informan (juga dipanggil perekam).</summary>
        public void Init()
        {
            if (_initialized) { Instance = this; EnsureSites(); return; }
            _initialized = true;
            Instance = this;
            EnsureSites();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        // -------------------------------------------------------- lokasi
        void EnsureSites()
        {
            if (_sites.Count > 0) return;
            var tm = TerritoryManager.Instance;
            if (tm == null) tm = FindFirstObjectByType<TerritoryManager>();
            if (tm == null || tm.regions == null) return;
            tm.Init();
            // Prop lokasi dibangun runtime; buang sisa prop yang
            // mungkin ikut tersimpan di scene oleh setup editor
            // (material runtime tidak boleh masuk file scene).
            for (int c = transform.childCount - 1; c >= 0; c--)
            {
                var child = transform.GetChild(c);
                if (child.name.StartsWith("KantorPolisi_") ||
                    child.name.StartsWith("KotaRival_") ||
                    child.name.StartsWith("Konvoi"))
                    DestroyObj(child.gameObject);
            }
            int index = 0;
            for (int r = 0; r < tm.regions.Length; r++)
            {
                var region = tm.regions[r];
                // Precinct di kuadran timur laut region, kota rival
                // di kuadran barat daya (jauh dari pusat kota).
                var precinctPos = new Vector3(
                    region.center.x + region.half.x * 0.62f, 0f,
                    region.center.y + region.half.y * 0.62f);
                var rivalPos = new Vector3(
                    region.center.x - region.half.x * 0.62f, 0f,
                    region.center.y - region.half.y * 0.62f);
                _sites.Add(MakeSite(index++, InformantSiteKind.PolicePrecinct,
                                    r, region.regionName, precinctPos));
                _sites.Add(MakeSite(index++, InformantSiteKind.RivalTown,
                                    r, region.regionName, rivalPos));
            }
            Debug.Log("TAHAP37_SITES jumlah=" + _sites.Count +
                      " region=" + tm.regions.Length);
        }

        Site MakeSite(int index, InformantSiteKind kind, int regionIndex,
                      string regionName, Vector3 pos)
        {
            var site = new Site
            {
                index = index, kind = kind, regionIndex = regionIndex,
                regionName = regionName, position = pos,
            };
            BuildSiteProp(site);
            return site;
        }

        /// <summary>
        /// Editor/setup: buang prop lokasi runtime sebelum scene
        /// disimpan (prop dibangun lagi saat game berjalan).
        /// </summary>
        public void ClearSitePropsForEditor()
        {
            foreach (var site in _sites)
                if (site.root != null) DestroyObj(site.root);
            _sites.Clear();
        }

        public Site SiteAt(InformantSiteKind kind, int regionIndex)
        {
            foreach (var s in _sites)
                if (s.kind == kind && s.regionIndex == regionIndex) return s;
            return null;
        }

        public bool HasCoverage(InformantSiteKind kind, int regionIndex)
        {
            var s = SiteAt(kind, regionIndex);
            return s != null && s.active;
        }

        // ---------------------------------------------------- rekrut/bayar
        /// <summary>
        /// Tempatkan informan: retainer minggu pertama dibayar di
        /// muka dari CleanCash. False bila sudah aktif / uang kurang.
        /// </summary>
        public bool TryHireInformant(Site site)
        {
            Init();
            if (site == null || site.active) return false;
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null ||
                !eco.TrySpendCleanCash(site.Retainer,
                                       LedgerCategory.OtherExpenses))
            {
                SetMessage("CleanCash kurang untuk retainer " +
                           site.DisplayName + " ($" +
                           site.Retainer.ToString("N0") + "/minggu).");
                return false;
            }
            site.active = true;
            site.paidSecondsLeft = WeekSeconds;
            site.weeksPaid++;
            TotalWeeksPaid++;
            TotalRetainersPaid += site.Retainer;
            RefreshSiteVisual(site);
            SetMessage("Informan ditempatkan di " + site.DisplayName +
                       " — retainer $" + site.Retainer.ToString("N0") +
                       "/minggu dibayar.");
            Debug.Log("TAHAP37_HIRE site=" + site.DisplayName +
                      " retainer=" + site.Retainer +
                      " clean=" + eco.CleanCash +
                      " aktif=" + ActiveInformants);
            RevealCoveredThreats();
            OnIntelChanged?.Invoke();
            return true;
        }

        /// <summary>Tarik informan (retainer minggu berjalan hangus).</summary>
        public bool FireInformant(Site site)
        {
            if (site == null || !site.active) return false;
            site.active = false;
            site.paidSecondsLeft = 0f;
            RefreshSiteVisual(site);
            SetMessage("Informan di " + site.DisplayName + " ditarik.");
            OnIntelChanged?.Invoke();
            return true;
        }

        void TickRetainers(float dt)
        {
            foreach (var site in _sites)
            {
                if (!site.active) continue;
                site.paidSecondsLeft -= dt;
                if (site.paidSecondsLeft > 0f) continue;
                // Minggu berakhir: risiko terbongkar, lalu perpanjangan.
                // Guliran paksa berlaku untuk semua perpanjangan
                // dalam jendela singkat (dua informan bisa jatuh
                // tempo pada tick yang sama).
                float roll = _forcedBurnRollSecondsLeft > 0f &&
                             _forcedBurnRoll.HasValue
                    ? _forcedBurnRoll.Value
                    : UnityEngine.Random.value * 100f;
                if (roll < BurnChancePerWeek * 100f)
                {
                    site.active = false;
                    site.paidSecondsLeft = 0f;
                    InformantsBurned++;
                    RefreshSiteVisual(site);
                    var ecoBurn = EconomyAndHeatManager.Instance;
                    if (ecoBurn != null) ecoBurn.AddHeat(BurnHeatPenalty);
                    SetMessage("Informan di " + site.DisplayName +
                               " TERBONGKAR! Jaringan bocor, Heat +" +
                               (int)BurnHeatPenalty + ".");
                    Debug.Log("TAHAP37_BURNED site=" + site.DisplayName);
                    OnIntelChanged?.Invoke();
                    continue;
                }
                var eco = EconomyAndHeatManager.Instance;
                if (eco != null &&
                    eco.TrySpendCleanCash(site.Retainer,
                                          LedgerCategory.OtherExpenses))
                {
                    site.paidSecondsLeft += WeekSeconds;
                    site.weeksPaid++;
                    TotalWeeksPaid++;
                    TotalRetainersPaid += site.Retainer;
                    SetMessage("Retainer mingguan " + site.DisplayName +
                               " diperpanjang $" +
                               site.Retainer.ToString("N0") + ".");
                    Debug.Log("TAHAP37_RENEW site=" + site.DisplayName +
                              " minggu=" + site.weeksPaid +
                              " clean=" + eco.CleanCash);
                }
                else
                {
                    site.active = false;
                    site.paidSecondsLeft = 0f;
                    InformantsLostNoPay++;
                    RefreshSiteVisual(site);
                    SetMessage("CleanCash habis — informan di " +
                               site.DisplayName + " gelap (nonaktif).");
                    Debug.Log("TAHAP37_NOPAY site=" + site.DisplayName);
                }
                OnIntelChanged?.Invoke();
            }
        }

        /// <summary>Paksa guliran terbongkar berikutnya (perekam).</summary>
        public void ForceNextBurnRoll(float rollPercent)
        {
            _forcedBurnRoll = rollPercent;
            _forcedBurnRollSecondsLeft = 2f;
        }

        // --------------------------------------------------------- ancaman
        Threat ThreatOf(IntelThreatKind kind)
        {
            foreach (var t in _threats)
                if (t.kind == kind && !t.leaving) return t;
            return null;
        }

        public bool HasThreat(IntelThreatKind kind) =>
            ThreatOf(kind) != null;

        /// <summary>Ancaman yang terungkap informan (untuk UI/minimap).</summary>
        public List<Threat> RevealedThreats()
        {
            var list = new List<Threat>();
            RevealedThreats(list);
            return list;
        }

        /// <summary>Versi tanpa alokasi: isi buffer pemanggil
        /// (minimap memanggilnya tiap frame).</summary>
        public void RevealedThreats(List<Threat> buffer)
        {
            buffer.Clear();
            foreach (var t in _threats)
                if (t.revealed) buffer.Add(t);
        }

        BuildingBase PickTarget()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return null;
            var candidates = new List<BuildingBase>();
            foreach (var b in eco.Buildings)
                if (b != null && b.IsOperational) candidates.Add(b);
            if (candidates.Count == 0) return null;
            return candidates[UnityEngine.Random.Range(0, candidates.Count)];
        }

        int RegionIndexOf(Vector3 pos)
        {
            var tm = TerritoryManager.Instance;
            return tm != null ? tm.RegionIndexAt(pos) : -1;
        }

        /// <summary>
        /// Rencanakan konvoi raid DEA ke bangunan target (tiba
        /// 120 detik lagi). Dipakai perencana otomatis &amp; perekam;
        /// pengungkapan tetap mengikuti cakupan informan.
        /// </summary>
        public Threat PlanDeaConvoy(BuildingBase target)
        {
            Init();
            if (target == null || ThreatOf(IntelThreatKind.DeaConvoyRaid) != null)
                return null;
            int region = RegionIndexOf(target.transform.position);
            var precinct = SiteAt(InformantSiteKind.PolicePrecinct, region);
            var threat = new Threat
            {
                kind = IntelThreatKind.DeaConvoyRaid,
                target = target,
                origin = precinct != null
                    ? precinct.position
                    : target.transform.position + new Vector3(90f, 0f, 90f),
                originName = precinct != null
                    ? precinct.DisplayName : "Markas DEA",
                coverageRegionIndex = region,
                secondsLeft = WarningLeadSeconds,
            };
            threat.ConvoyPosition = threat.origin;
            _threats.Add(threat);
            _deaCooldown = DeaCooldownSeconds;
            TryReveal(threat);
            Debug.Log("TAHAP37_PLAN_DEA target=" + target.buildingName +
                      " dari=" + threat.originName +
                      " terungkap=" + threat.revealed +
                      " tibaDalam=" + (int)WarningLeadSeconds + "dtk");
            OnIntelChanged?.Invoke();
            return threat;
        }

        /// <summary>
        /// Rencanakan raid rival dari kota rival terdekat di region
        /// lain (tiba 120 detik lagi).
        /// </summary>
        public Threat PlanRivalRaid(BuildingBase target)
        {
            Init();
            if (target == null || ThreatOf(IntelThreatKind.RivalRaid) != null)
                return null;
            int targetRegion = RegionIndexOf(target.transform.position);
            Site best = null;
            float bestDist = float.MaxValue;
            foreach (var s in _sites)
            {
                if (s.kind != InformantSiteKind.RivalTown) continue;
                if (s.regionIndex == targetRegion) continue;
                float d = Vector3.Distance(s.position,
                                           target.transform.position);
                if (d < bestDist) { bestDist = d; best = s; }
            }
            if (best == null) return null;
            var threat = new Threat
            {
                kind = IntelThreatKind.RivalRaid,
                target = target,
                origin = best.position,
                originName = best.DisplayName,
                coverageRegionIndex = best.regionIndex,
                secondsLeft = WarningLeadSeconds,
            };
            threat.ConvoyPosition = threat.origin;
            _threats.Add(threat);
            _rivalCooldown = RivalCooldownSeconds;
            TryReveal(threat);
            Debug.Log("TAHAP37_PLAN_RIVAL target=" + target.buildingName +
                      " dari=" + threat.originName +
                      " terungkap=" + threat.revealed +
                      " tibaDalam=" + (int)WarningLeadSeconds + "dtk");
            OnIntelChanged?.Invoke();
            return threat;
        }

        void TryReveal(Threat threat)
        {
            if (threat.revealed || threat.leaving) return;
            var kind = threat.kind == IntelThreatKind.DeaConvoyRaid
                ? InformantSiteKind.PolicePrecinct
                : InformantSiteKind.RivalTown;
            if (!HasCoverage(kind, threat.coverageRegionIndex)) return;
            threat.revealed = true;
            WarningsRevealed++;
            BuildConvoy(threat);
            SetMessage("INTEL: " + threat.DisplayName + " dari " +
                       threat.originName + " menuju " +
                       threat.target.buildingName + " — tiba dalam " +
                       threat.CountdownText + "! Jalur terlihat di minimap.");
            Debug.Log("TAHAP37_REVEALED " + threat.DisplayName +
                      " sisa=" + threat.secondsLeft.ToString("F0") + "dtk");
        }

        void RevealCoveredThreats()
        {
            foreach (var t in _threats) TryReveal(t);
        }

        void TickPlanning(float dt)
        {
            if (_deaCooldown > 0f) _deaCooldown -= dt;
            if (_rivalCooldown > 0f) _rivalCooldown -= dt;
            _planTimer -= dt;
            if (_planTimer > 0f) return;
            _planTimer = PlanCheckInterval;

            var eco = EconomyAndHeatManager.Instance;
            if (eco != null && _deaCooldown <= 0f &&
                eco.GlobalHeat >= DeaHeatThreshold &&
                ThreatOf(IntelThreatKind.DeaConvoyRaid) == null)
            {
                var target = PickTarget();
                if (target != null) PlanDeaConvoy(target);
            }
            var rival = RivalCartelManager.Instance;
            if (rival != null && _rivalCooldown <= 0f &&
                rival.AutoAttacksEnabled &&
                !rival.DiplomacySuppressesAttacks &&
                !rival.AttackActive && rival.ThreatConditionsMet &&
                ThreatOf(IntelThreatKind.RivalRaid) == null)
            {
                var target = PickTarget();
                if (target != null) PlanRivalRaid(target);
            }
        }

        void TickThreats(float dt)
        {
            var eco = EconomyAndHeatManager.Instance;
            for (int i = _threats.Count - 1; i >= 0; i--)
            {
                var t = _threats[i];
                if (t.leaving)
                {
                    t.leaveT += dt / 6f;
                    t.ConvoyPosition = Vector3.Lerp(t.leaveFrom, t.origin,
                        Mathf.Clamp01(t.leaveT));
                    UpdateConvoyVisual(t, dt, reverse: true);
                    if (t.leaveT >= 1f)
                    {
                        DestroyConvoy(t);
                        _threats.RemoveAt(i);
                        OnIntelChanged?.Invoke();
                    }
                    continue;
                }
                if (t.target == null)
                {
                    DestroyConvoy(t);
                    _threats.RemoveAt(i);
                    continue;
                }
                // Kontramanuver nyata: Heat diturunkan di bawah
                // ambang -> operasi DEA dibatalkan, konvoi pulang.
                if (t.kind == IntelThreatKind.DeaConvoyRaid &&
                    eco != null && eco.GlobalHeat < DeaCallOffHeat)
                {
                    ThreatsCalledOff++;
                    if (t.revealed)
                    {
                        t.leaving = true;
                        t.leaveT = 0f;
                        t.leaveFrom = t.ConvoyPosition;
                        SetMessage("INTEL: Heat turun — " + t.DisplayName +
                                   " DIBATALKAN, konvoi putar balik!");
                    }
                    else
                    {
                        _threats.RemoveAt(i);
                    }
                    Debug.Log("TAHAP37_CALLED_OFF dea heat=" +
                              (eco != null
                                  ? eco.GlobalHeat.ToString("F0") : "-"));
                    OnIntelChanged?.Invoke();
                    continue;
                }
                t.secondsLeft -= dt;
                float progress = 1f -
                    Mathf.Clamp01(t.secondsLeft / WarningLeadSeconds);
                Vector3 stop = StopPoint(t);
                t.ConvoyPosition = Vector3.Lerp(t.origin, stop, progress);
                if (t.revealed) UpdateConvoyVisual(t, dt, reverse: false);
                if (t.secondsLeft > 0f) continue;

                // Tiba: jalankan sistem lama apa adanya.
                if (t.kind == IntelThreatKind.DeaConvoyRaid)
                {
                    ThreatsArrived++;
                    DestroyConvoy(t);
                    _threats.RemoveAt(i);
                    SetMessage(t.DisplayName + " TIBA di " +
                               t.target.buildingName + " — raid polisi!");
                    Debug.Log("TAHAP37_ARRIVED_DEA target=" +
                              t.target.buildingName +
                              " terungkap=" + t.revealed);
                    // Raid lama: Heat 100 memicu TriggerPoliceRaid.
                    if (eco != null) eco.AddHeat(200f);
                    OnIntelChanged?.Invoke();
                }
                else
                {
                    var rival = RivalCartelManager.Instance;
                    Vector3 dir = t.origin - t.target.transform.position;
                    dir.y = 0f;
                    bool launched = rival != null &&
                        !rival.AttackActive &&
                        !rival.DiplomacySuppressesAttacks &&
                        rival.TriggerAttack(t.target, dir.normalized);
                    if (launched)
                    {
                        ThreatsArrived++;
                        DestroyConvoy(t);
                        _threats.RemoveAt(i);
                        SetMessage(t.DisplayName + " TIBA — SUV rival " +
                                   "menyerang " + t.target.buildingName + "!");
                        Debug.Log("TAHAP37_ARRIVED_RIVAL target=" +
                                  t.target.buildingName +
                                  " terungkap=" + t.revealed);
                        OnIntelChanged?.Invoke();
                    }
                    else
                    {
                        // Serangan lain berjalan / diplomasi menahan:
                        // raid rival ditunda 30 detik.
                        t.secondsLeft = 30f;
                    }
                }
            }
        }

        Vector3 StopPoint(Threat t)
        {
            Vector3 target = t.target.transform.position;
            Vector3 dir = t.origin - target;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            dir.Normalize();
            float stop = t.kind == IntelThreatKind.RivalRaid
                ? Mathf.Max(t.target.footprint.x, t.target.footprint.y) *
                  0.5f + 7f + 39f // titik spawn SUV rival lama (+46)
                : Mathf.Max(t.target.footprint.x, t.target.footprint.y) *
                  0.5f + 8f;
            return target + dir * stop;
        }

        // ------------------------------------------------------------ tick
        /// <summary>Majukan retainer, perencanaan &amp; konvoi (perekam manual).</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            Init();
            _time += dt;
            if (_forcedBurnRollSecondsLeft > 0f)
                _forcedBurnRollSecondsLeft -= dt;
            TickRetainers(dt);
            TickPlanning(dt);
            TickThreats(dt);
            // Denyut cincin informan aktif + label menghadap kamera.
            var cam = UnityEngine.Camera.main;
            foreach (var site in _sites)
            {
                if (!site.active || site.pulseRing == null) continue;
                float s = 1f + Mathf.Sin(_time * 3f + site.index) * 0.18f;
                site.pulseRing.localScale = new Vector3(s, 1f, s);
                if (cam != null && site.label != null)
                    site.label.transform.rotation = cam.transform.rotation;
            }
        }

        void SetMessage(string message)
        {
            LastMessage = message;
            OnIntelChanged?.Invoke();
        }

        // ------------------------------------------------------ save/load
        /// <summary>Ekspor informan aktif: (indeks lokasi, sisa detik).</summary>
        public List<(int siteIndex, float paidSecondsLeft, int weeksPaid)>
            ExportActive()
        {
            var list = new List<(int, float, int)>();
            foreach (var s in _sites)
                if (s.active)
                    list.Add((s.index, s.paidSecondsLeft, s.weeksPaid));
            return list;
        }

        public void RestoreState(
            List<(int siteIndex, float paidSecondsLeft, int weeksPaid)> active,
            int totalRetainers, int totalWeeks, int warnings,
            int arrived, int calledOff, int burned, int lostNoPay)
        {
            Init();
            foreach (var s in _sites)
            {
                s.active = false;
                s.paidSecondsLeft = 0f;
                s.weeksPaid = 0;
            }
            if (active != null)
                foreach (var entry in active)
                {
                    if (entry.siteIndex < 0 ||
                        entry.siteIndex >= _sites.Count) continue;
                    var site = _sites[entry.siteIndex];
                    site.active = true;
                    site.paidSecondsLeft = Mathf.Clamp(
                        entry.paidSecondsLeft, 1f, WeekSeconds);
                    site.weeksPaid = Mathf.Max(1, entry.weeksPaid);
                }
            TotalRetainersPaid = Mathf.Max(0, totalRetainers);
            TotalWeeksPaid = Mathf.Max(0, totalWeeks);
            WarningsRevealed = Mathf.Max(0, warnings);
            ThreatsArrived = Mathf.Max(0, arrived);
            ThreatsCalledOff = Mathf.Max(0, calledOff);
            InformantsBurned = Mathf.Max(0, burned);
            InformantsLostNoPay = Mathf.Max(0, lostNoPay);
            foreach (var s in _sites) RefreshSiteVisual(s);
            RevealCoveredThreats();
            OnIntelChanged?.Invoke();
        }

        /// <summary>Game baru: jaringan kosong, ancaman dibersihkan.</summary>
        public void ResetInformants()
        {
            Init();
            foreach (var t in _threats) DestroyConvoy(t);
            _threats.Clear();
            foreach (var s in _sites)
            {
                s.active = false;
                s.paidSecondsLeft = 0f;
                s.weeksPaid = 0;
                RefreshSiteVisual(s);
            }
            TotalRetainersPaid = 0;
            TotalWeeksPaid = 0;
            WarningsRevealed = 0;
            ThreatsArrived = 0;
            ThreatsCalledOff = 0;
            InformantsBurned = 0;
            InformantsLostNoPay = 0;
            LastMessage = "";
            _deaCooldown = 30f;
            _rivalCooldown = 180f;
            OnIntelChanged?.Invoke();
        }

        // --------------------------------------------------------- visual
        static Material Mat(Color color, float emission = 0f)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ??
                         Shader.Find("Standard");
            var mat = new Material(shader) { color = color };
            if (emission > 0f)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", color * emission);
            }
            return mat;
        }

        static GameObject Box(Transform parent, string name, Vector3 pos,
                              Vector3 size, Material mat,
                              Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.transform.localRotation = Quaternion.Euler(euler);
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyObj(col);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static GameObject Cyl(Transform parent, string name, Vector3 pos,
                              float radius, float height, Material mat,
                              Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale =
                new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            go.transform.localRotation = Quaternion.Euler(euler);
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyObj(col);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        static void DestroyObj(UnityEngine.Object obj)
        {
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

        static TextMesh MakeLabel(Transform parent, string text,
                                  Vector3 pos, Color color, float size)
        {
            var go = new GameObject("Label");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.fontSize = 64;
            tm.characterSize = size;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
            var renderer = go.GetComponent<MeshRenderer>();
            if (renderer != null)
                renderer.shadowCastingMode =
                    UnityEngine.Rendering.ShadowCastingMode.Off;
            return tm;
        }

        void BuildSiteProp(Site site)
        {
            bool precinct = site.kind == InformantSiteKind.PolicePrecinct;
            var root = new GameObject(
                (precinct ? "KantorPolisi_" : "KotaRival_") +
                site.regionName);
            root.transform.SetParent(transform, false);
            root.transform.position = site.position;
            var t = root.transform;
            site.root = root;

            var wall = Mat(precinct
                ? new Color(0.92f, 0.93f, 0.95f)
                : new Color(0.85f, 0.72f, 0.55f));
            var trim = Mat(precinct
                ? new Color(0.10f, 0.25f, 0.65f)
                : new Color(0.55f, 0.16f, 0.12f));
            var roof = Mat(precinct
                ? new Color(0.16f, 0.30f, 0.55f)
                : new Color(0.62f, 0.24f, 0.16f));
            var dark = Mat(new Color(0.16f, 0.17f, 0.20f));
            var glass = Mat(new Color(0.55f, 0.80f, 0.95f), 0.35f);

            Box(t, "Pad", new Vector3(0f, 0.08f, 0f),
                new Vector3(11f, 0.16f, 9f),
                Mat(new Color(0.62f, 0.60f, 0.56f)));
            Box(t, "Badan", new Vector3(0f, 1.9f, 0.6f),
                new Vector3(8f, 3.8f, 5.6f), wall);
            Box(t, "LisBawah", new Vector3(0f, 0.55f, 0.6f),
                new Vector3(8.15f, 1.1f, 5.75f), trim);
            // Atap pelana dua bidang miring.
            Box(t, "AtapKiri", new Vector3(-2.05f, 4.45f, 0.6f),
                new Vector3(4.9f, 0.28f, 6.4f), roof,
                new Vector3(0f, 0f, 26f));
            Box(t, "AtapKanan", new Vector3(2.05f, 4.45f, 0.6f),
                new Vector3(4.9f, 0.28f, 6.4f), roof,
                new Vector3(0f, 0f, -26f));
            Box(t, "Pintu", new Vector3(0f, 1.45f, -2.26f),
                new Vector3(1.5f, 2.9f, 0.14f), dark);
            foreach (float wx in new[] { -2.6f, 2.6f })
                Box(t, "Jendela", new Vector3(wx, 2.5f, -2.26f),
                    new Vector3(1.7f, 1.2f, 0.12f), glass);
            // Papan nama + tiang bendera/antena.
            Box(t, "PapanNama", new Vector3(0f, 3.85f, -2.3f),
                new Vector3(6.4f, 0.85f, 0.16f), trim);
            MakeLabel(t, precinct ? "POLICIA" : "PUEBLO RIVAL",
                      new Vector3(0f, 3.85f, -2.45f), Color.white, 0.11f);
            Cyl(t, "Tiang", new Vector3(4.6f, 3.4f, -2.6f),
                0.07f, 6.8f, dark);
            Box(t, "Bendera", new Vector3(5.25f, 6.35f, -2.6f),
                new Vector3(1.3f, 0.75f, 0.06f),
                Mat(precinct ? new Color(0.15f, 0.35f, 0.85f)
                             : new Color(0.80f, 0.15f, 0.12f), 0.25f));
            if (precinct)
            {
                // Mobil patroli parkir di depan kantor.
                BuildVehicle(t, new Vector3(-2.8f, 0f, -4.6f), 12f,
                             police: true);
            }
            else
            {
                // SUV gelap + drum di kota rival.
                BuildVehicle(t, new Vector3(2.8f, 0f, -4.6f), -18f,
                             police: false);
                Cyl(t, "Drum", new Vector3(-4.2f, 0.55f, -3.4f),
                    0.42f, 1.1f, trim);
                Cyl(t, "Drum2", new Vector3(-3.3f, 0.55f, -3.9f),
                    0.42f, 1.1f, dark);
            }

            // Penanda informan aktif: piringan sadap + cincin denyut
            // hijau + label (tersembunyi sampai informan ditempatkan).
            var marker = new GameObject("PenandaInforman");
            marker.transform.SetParent(t, false);
            site.activeMarker = marker;
            var green = Mat(new Color(0.25f, 1f, 0.45f), 1.6f);
            Cyl(marker.transform, "TiangSadap",
                new Vector3(-4.6f, 3f, 2.8f), 0.08f, 6f, dark);
            var dish = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dish.name = "PiringanSadap";
            dish.transform.SetParent(marker.transform, false);
            dish.transform.localPosition = new Vector3(-4.6f, 6.3f, 2.8f);
            dish.transform.localScale = new Vector3(1.7f, 1.7f, 0.55f);
            dish.transform.localRotation = Quaternion.Euler(-38f, 30f, 0f);
            var dishCol = dish.GetComponent<Collider>();
            if (dishCol != null) DestroyObj(dishCol);
            dish.GetComponent<Renderer>().sharedMaterial = green;
            var ring = Cyl(marker.transform, "CincinInforman",
                new Vector3(0f, 0.22f, 0f), 6.2f, 0.1f, green);
            site.pulseRing = ring.transform;
            site.label = MakeLabel(marker.transform, "INFORMAN AKTIF",
                new Vector3(0f, 8.2f, 0f),
                new Color(0.45f, 1f, 0.60f), 0.13f);
            marker.SetActive(false);
        }

        void RefreshSiteVisual(Site site)
        {
            if (site.activeMarker != null)
                site.activeMarker.SetActive(site.active);
        }

        /// <summary>SUV stylized; police = putih-biru + light bar.</summary>
        Transform BuildVehicle(Transform parent, Vector3 pos, float yaw,
                               bool police, List<Renderer> lightBars = null)
        {
            var root = new GameObject(police ? "MobilPolisi" : "SuvGelap");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var t = root.transform;
            var body = Mat(police ? new Color(0.94f, 0.95f, 0.97f)
                                  : new Color(0.13f, 0.13f, 0.15f));
            var accent = Mat(police ? new Color(0.10f, 0.28f, 0.75f)
                                    : new Color(0.45f, 0.10f, 0.08f));
            var dark = Mat(new Color(0.08f, 0.08f, 0.10f));
            var glass = Mat(new Color(0.35f, 0.55f, 0.70f), 0.3f);
            Box(t, "Badan", new Vector3(0f, 0.85f, 0f),
                new Vector3(2.1f, 0.95f, 4.6f), body);
            Box(t, "GarisSamping", new Vector3(0f, 0.72f, 0f),
                new Vector3(2.16f, 0.34f, 4.65f), accent);
            Box(t, "Kabin", new Vector3(0f, 1.62f, -0.25f),
                new Vector3(1.9f, 0.85f, 2.5f), body);
            Box(t, "Kaca", new Vector3(0f, 1.68f, -0.25f),
                new Vector3(1.96f, 0.55f, 2.3f), glass);
            foreach (float wx in new[] { -0.95f, 0.95f })
            foreach (float wz in new[] { -1.55f, 1.55f })
                Cyl(t, "Roda", new Vector3(wx, 0.42f, wz),
                    0.42f, 0.3f, dark, new Vector3(0f, 0f, 90f));
            foreach (float hx in new[] { -0.7f, 0.7f })
                Box(t, "LampuDepan", new Vector3(hx, 0.85f, 2.32f),
                    new Vector3(0.45f, 0.3f, 0.08f),
                    Mat(new Color(1f, 0.92f, 0.65f), 1.4f));
            if (police)
            {
                var red = Box(t, "LightBarMerah",
                    new Vector3(-0.45f, 2.22f, -0.25f),
                    new Vector3(0.85f, 0.24f, 0.5f),
                    Mat(new Color(1f, 0.15f, 0.12f), 2f));
                var blue = Box(t, "LightBarBiru",
                    new Vector3(0.45f, 2.22f, -0.25f),
                    new Vector3(0.85f, 0.24f, 0.5f),
                    Mat(new Color(0.15f, 0.35f, 1f), 2f));
                lightBars?.Add(red.GetComponent<Renderer>());
                lightBars?.Add(blue.GetComponent<Renderer>());
                MakeLabel(t, "POLICIA", new Vector3(0f, 1.15f, -2.36f),
                          new Color(0.10f, 0.28f, 0.75f), 0.09f);
            }
            return t;
        }

        void BuildConvoy(Threat threat)
        {
            if (threat.convoyRoot != null) return;
            bool dea = threat.kind == IntelThreatKind.DeaConvoyRaid;
            var root = new GameObject(dea ? "KonvoiDEA" : "KonvoiRival");
            root.transform.SetParent(transform, false);
            threat.convoyRoot = root;
            int units = dea ? 3 : 2;
            for (int i = 0; i < units; i++)
                threat.convoyUnits.Add(BuildVehicle(
                    root.transform, Vector3.zero, 0f, dea,
                    threat.lightBars));
            var label = MakeLabel(root.transform,
                dea ? "KONVOI DEA" : "RAID RIVAL",
                new Vector3(0f, 4.6f, 0f),
                dea ? new Color(0.55f, 0.75f, 1f)
                    : new Color(1f, 0.55f, 0.35f), 0.14f);
            label.name = "LabelKonvoi";
            UpdateConvoyVisual(threat, 0f, reverse: false);
        }

        void UpdateConvoyVisual(Threat threat, float dt, bool reverse)
        {
            if (threat.convoyRoot == null) return;
            Vector3 heading = reverse
                ? threat.origin - threat.ConvoyPosition
                : (threat.target != null
                    ? threat.target.transform.position
                    : threat.origin) - threat.ConvoyPosition;
            heading.y = 0f;
            if (heading.sqrMagnitude < 0.01f) heading = Vector3.forward;
            heading.Normalize();
            Vector3 side = new Vector3(heading.z, 0f, -heading.x);
            for (int i = 0; i < threat.convoyUnits.Count; i++)
            {
                var unit = threat.convoyUnits[i];
                if (unit == null) continue;
                unit.position = threat.ConvoyPosition -
                                heading * (i * 7f) +
                                side * (i % 2 == 0 ? 0f : 2.6f);
                unit.rotation = Quaternion.LookRotation(heading, Vector3.up);
            }
            var label = threat.convoyRoot.transform.Find("LabelKonvoi");
            if (label != null)
            {
                label.position = threat.ConvoyPosition +
                                 new Vector3(0f, 4.6f, 0f);
                var cam = UnityEngine.Camera.main;
                if (cam != null) label.rotation = cam.transform.rotation;
            }
            // Light bar berkedip bergantian merah/biru.
            bool phase = Mathf.FloorToInt(_time * 4f) % 2 == 0;
            for (int i = 0; i < threat.lightBars.Count; i++)
            {
                var renderer = threat.lightBars[i];
                if (renderer == null) continue;
                bool red = i % 2 == 0;
                renderer.enabled = red == phase;
            }
        }

        void DestroyConvoy(Threat threat)
        {
            if (threat.convoyRoot != null) DestroyObj(threat.convoyRoot);
            threat.convoyRoot = null;
            threat.convoyUnits.Clear();
            threat.lightBars.Clear();
        }
    }
}
