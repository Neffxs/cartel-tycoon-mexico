using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>
    /// TAHAP 13: suap pejabat, serangan geng rival & baku tembak otomatis.
    /// - Suap: bayar CleanCash ($1.500 + skala kerajaan) -> Heat -35,
    ///   cooldown 60 detik.
    /// - RivalCartelManager memantau DirtyCash & luas wilayah; bila
    ///   kerajaan makin kaya/terang-terangan, SUV sicario rival meluncur
    ///   ke salah satu bangunan dan menembakinya (integritas turun,
    ///   0 = bangunan tutup sampai diperbaiki).
    /// - Penjaga keamanan (maks 3/bangunan, rekrut $400, gaji $20/menit)
    ///   ditempatkan lewat panel tap-bangunan; mereka otomatis menembak
    ///   SUV rival (muzzle flash, tracer, SFX tembakan prosedural).
    ///   Enforcer bertugas di bangunan itu membuat tembakan penjaga
    ///   1,5x lebih sakit (integrasi Tahap 12).
    /// - Kewalahan? Bayar tebusan dari banner serangan, SUV rival pergi.
    /// Semua visual prosedural dari primitif (tanpa aset eksternal).
    /// </summary>
    public class RivalCartelManager : MonoBehaviour
    {
        public static RivalCartelManager Instance { get; private set; }

        // ---------------------------------------------------------- suap
        // Tahap 50: harga suap dari GameBalanceConfig.json
        // (bawaan sama persis: $1.500, Heat -35, cooldown 60).
        public static int BribeBaseCost =>
            GameBalanceConfig.Current.bribe.officialBaseCost;
        public static float BribeHeatReduction =>
            GameBalanceConfig.Current.bribe.officialHeatReduction;
        public static float BribeCooldownSeconds =>
            GameBalanceConfig.Current.bribe.officialCooldownSeconds;

        // ------------------------------------------------------- penjaga
        public const int GuardHireCost = 400;
        public const int GuardSalaryPerMinute = 20;
        public const int MaxGuardsPerBuilding = 3;

        // -------------------------------------------------------- rival
        public const float RivalMaxHp = 120f;
        public const float RivalSpeed = 13f;
        const float GuardShotInterval = 0.85f;
        const float GuardShotDamage = 8f;
        const float GuardRange = 36f;
        const float RivalShotInterval = 0.75f;
        const float RivalShotDamage = 5f; // integritas bangunan per tembakan
        public const int SalvageReward = 250;

        public float BribeCooldownRemaining { get; private set; }
        public int TotalBribes { get; private set; }
        public int TotalGuardsHired { get; private set; }
        public int TotalGuardSalariesPaid { get; private set; }
        public int AttacksLaunched { get; private set; }
        public int AttacksRepelled { get; private set; }
        public int RansomsPaid { get; private set; }
        public int ShotsFired { get; private set; }
        public string LastMessage { get; private set; } = "";
        public float MessageSecondsLeft { get; private set; }

        /// <summary>Serangan otomatis dari DirtyCash/wilayah (perekam mematikan).</summary>
        public bool AutoAttacksEnabled = true;

        /// <summary>
        /// Tahap 25: true bila semua kartel rival sedang gencatan
        /// senjata/pakta/markasnya direbut (diatur
        /// DiplomacyTurfWarSystem). Serangan SUV otomatis berhenti;
        /// raid polisi &amp; suap tidak terpengaruh.
        /// </summary>
        public bool DiplomacySuppressesAttacks;

        public event Action OnThreatsChanged;

        // ------------------------------------------------------------ SUV
        enum SuvState { Driving, Attacking, Leaving, Wreck }

        class RivalSuv
        {
            public GameObject Root;
            public BuildingBase Target;
            public SuvState State = SuvState.Driving;
            public float Hp = RivalMaxHp;
            public Vector3 AttackPoint;
            public Vector3 ExitPoint;
            public float ShotTimer = 0.4f;
            public float WreckTimer;
            public Transform[] Wheels;
            public Transform GunMuzzle;
            public TextMesh Label;
            public GameObject Smoke;
        }

        class GuardUnit
        {
            public BuildingBase Building;
            public GameObject Root;
            public Transform Muzzle;
            public GameObject Flash;
            public float FlashTimer;
            public float ShotTimer;
        }

        readonly List<RivalSuv> _suvs = new List<RivalSuv>();
        readonly List<GuardUnit> _guards = new List<GuardUnit>();
        readonly Dictionary<BuildingBase, float> _integrity =
            new Dictionary<BuildingBase, float>();
        readonly HashSet<BuildingBase> _damageDisabled =
            new HashSet<BuildingBase>();
        readonly List<(GameObject go, float ttl, Vector3 rise)> _fx =
            new List<(GameObject, float, Vector3)>();

        float _threatCheckTimer = 75f;   // serangan pertama tidak langsung
        float _attackCooldown;
        float _salaryTimer;
        bool _initialized;
        AudioSource _audio;
        AudioClip _gunClip;

        void Awake() => Init();

        /// <summary>Inisialisasi singleton (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            if (_initialized) return;
            _initialized = true;
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            _audio = gameObject.AddComponent<AudioSource>();
            _audio.playOnAwake = false;
            // Patuh slider SFX sejak awal, walau manager ini
            // init sesudah GameAudioManager menerapkan volume.
            _audio.volume = GameAudioManager.SfxVolume;
            _gunClip = MakeGunshotClip();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update() => Tick(Time.deltaTime);

        // --------------------------------------------------------- skala
        int BuildingCount =>
            EconomyAndHeatManager.Instance != null
                ? EconomyAndHeatManager.Instance.Buildings.Count : 0;

        public int UnlockedRegions
        {
            get
            {
                var tm = TerritoryManager.Instance;
                if (tm == null || tm.regions == null) return 1;
                int n = 0;
                foreach (var r in tm.regions) if (r != null && r.unlocked) n++;
                return Mathf.Max(1, n);
            }
        }

        /// <summary>Biaya suap dasar: $1.500, naik ikut bangunan & wilayah.</summary>
        public int BaseBribeCost =>
            BribeBaseCost +
            GameBalanceConfig.Current.bribe.officialPerBuilding *
                BuildingCount +
            GameBalanceConfig.Current.bribe.officialPerRegion *
                (UnlockedRegions - 1);

        /// <summary>
        /// Biaya suap pejabat yang dibayar. Tahap 34: skill
        /// Negotiator letnan bertugas/Capo memotongnya sampai -35%.
        /// </summary>
        public int BribeCost =>
            LieutenantSystem.Instance != null
                ? LieutenantSystem.Instance.ApplyBribeDiscount(BaseBribeCost)
                : BaseBribeCost;

        /// <summary>Tebusan rival: naik ikut ukuran kerajaan.</summary>
        public int RansomCost => 500 + 100 * BuildingCount;

        public bool AttackActive
        {
            get
            {
                foreach (var s in _suvs)
                    if (s.State == SuvState.Driving ||
                        s.State == SuvState.Attacking) return true;
                return false;
            }
        }

        public BuildingBase AttackTarget
        {
            get
            {
                foreach (var s in _suvs)
                    if (s.State == SuvState.Driving ||
                        s.State == SuvState.Attacking) return s.Target;
                return null;
            }
        }

        public float ActiveSuvHp
        {
            get
            {
                foreach (var s in _suvs)
                    if (s.State == SuvState.Driving ||
                        s.State == SuvState.Attacking) return s.Hp;
                return 0f;
            }
        }

        public int TotalGuards => _guards.Count;

        public int GuardsAt(BuildingBase building)
        {
            int n = 0;
            foreach (var g in _guards) if (g.Building == building) n++;
            return n;
        }

        /// <summary>Integritas bangunan 0..100 (100 = utuh).</summary>
        public float IntegrityOf(BuildingBase building) =>
            building != null && _integrity.TryGetValue(building, out float v)
                ? v : 100f;

        /// <summary>
        /// Tahap 26: REPAIR berbayar dari popup inspector memulihkan
        /// integritas serangan rival ke 100%; bangunan rusak berat
        /// buka lagi kecuali sedang ditutup raid polisi.
        /// </summary>
        public void RepairIntegrity(BuildingBase building)
        {
            if (building == null) return;
            _integrity[building] = 100f;
            if (_damageDisabled.Remove(building))
            {
                var eco = EconomyAndHeatManager.Instance;
                if (eco == null || eco.RaidSecondsRemaining <= 0f)
                    building.SetRaidDisabled(false);
                SetMessage(building.buildingName +
                           " diperbaiki, buka lagi.");
            }
            OnThreatsChanged?.Invoke();
        }

        // ------------------------------------------------------------ suap
        public bool CanBribe(out string reason)
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) { reason = "ekonomi belum siap"; return false; }
            // Tahap 32: Corruption Scandal menonaktifkan suap.
            if (DynamicWorldEventManager.CurrentBribesDisabled)
            {
                reason = "skandal korupsi: suap nonaktif";
                return false;
            }
            if (BribeCooldownRemaining > 0f)
            {
                reason = "cooldown " + Mathf.CeilToInt(BribeCooldownRemaining) + " dtk";
                return false;
            }
            if (eco.GlobalHeat < 5f) { reason = "heat sudah rendah"; return false; }
            if (eco.CleanCash < BribeCost)
            {
                reason = "CleanCash kurang ($" + BribeCost.ToString("N0") + ")";
                return false;
            }
            reason = "";
            return true;
        }

        /// <summary>Suap pejabat: bayar CleanCash, Heat turun 35.</summary>
        public bool TryBribe()
        {
            if (!CanBribe(out string reason))
            {
                SetMessage("Suap gagal: " + reason);
                return false;
            }
            var eco = EconomyAndHeatManager.Instance;
            int cost = BribeCost;
            if (!eco.TrySpendCleanCash(cost, LedgerCategory.Bribes)) return false;
            eco.ReduceHeat(BribeHeatReduction);
            BribeCooldownRemaining = BribeCooldownSeconds;
            TotalBribes++;
            // Tahap 44: progres misi harian suap pejabat.
            if (DailyQuestManager.Instance != null)
                DailyQuestManager.Instance.NotifyBribeOfficial();
            // Tahap 34: Negotiator aktif dapat XP dari suap berhasil.
            var negotiator = LieutenantSystem.Instance;
            if (negotiator != null)
            {
                int who = negotiator.BestActiveSkillLieutenant(
                    LieutenantSkillBranch.Negotiator);
                if (who >= 0)
                    negotiator.GrantExperience(who, 20f, "suap pejabat");
            }
            SetMessage("Pejabat disuap $" + cost.ToString("N0") +
                       " — Heat turun " + (int)BribeHeatReduction + "!");
            Debug.Log("BRIBE_OK cost=" + cost + " heat=" +
                      eco.GlobalHeat.ToString("F0") + " clean=" + eco.CleanCash);
            OnThreatsChanged?.Invoke();
            return true;
        }

        // --------------------------------------------------------- penjaga
        /// <summary>Rekrut satu penjaga di bangunan (maks 3).</summary>
        /// <summary>Tahap 14: volume SFX tembakan mengikuti slider.</summary>
        public void SetSfxVolume(float volume)
        {
            if (_audio != null) _audio.volume = Mathf.Clamp01(volume);
        }

        /// <summary>Tahap 14: hapus semua penjaga/integritas (sebelum load).</summary>
        public void ClearGuardsAndIntegrity()
        {
            foreach (var g in _guards)
                if (g.Root != null)
                {
                    if (Application.isPlaying) Destroy(g.Root);
                    else DestroyImmediate(g.Root);
                }
            _guards.Clear();
            _integrity.Clear();
            _damageDisabled.Clear();
        }

        /// <summary>Tahap 14: pulihkan penjaga + integritas dari save.</summary>
        public void RestoreGuards(BuildingBase building, int count, float integrity)
        {
            if (building == null) return;
            _integrity[building] = Mathf.Clamp(integrity, 0f, 100f);
            int want = Mathf.Clamp(count, 0, MaxGuardsPerBuilding);
            while (GuardsAt(building) < want)
                SpawnGuardFigure(building, GuardsAt(building));
        }

        public bool HireGuard(BuildingBase building)
        {
            var eco = EconomyAndHeatManager.Instance;
            if (building == null || eco == null) return false;
            if (GuardsAt(building) >= MaxGuardsPerBuilding)
            {
                SetMessage("Penjaga " + building.buildingName + " sudah maks (3).");
                return false;
            }
            if (!eco.TrySpendCleanCash(GuardHireCost))
            {
                SetMessage("CleanCash kurang untuk rekrut penjaga ($" +
                           GuardHireCost + ").");
                return false;
            }
            SpawnGuardFigure(building, GuardsAt(building));
            TotalGuardsHired++;
            SetMessage("Penjaga direkrut di " + building.buildingName +
                       " (" + GuardsAt(building) + "/" + MaxGuardsPerBuilding +
                       ", gaji $" + GuardSalaryPerMinute + "/menit).");
            Debug.Log("GUARD_HIRED building=" + building.buildingName +
                      " guards=" + GuardsAt(building) + " clean=" + eco.CleanCash);
            OnThreatsChanged?.Invoke();
            return true;
        }

        void SpawnGuardFigure(BuildingBase building, int slot)
        {
            float hx = building.footprint.x * 0.5f;
            float hz = building.footprint.y * 0.5f;
            // Pos di sisi depan (selatan) bangunan: terlihat kamera
            // isometrik dan menghadap arah datang serangan umumnya.
            Vector3[] posts =
            {
                new Vector3(-hx + 1.0f, 0f, -hz - 1.7f),
                new Vector3(hx - 1.0f, 0f, -hz - 1.7f),
                new Vector3(0f, 0f, -hz - 2.4f),
            };
            var root = new GameObject("PenjagaKeamanan");
            root.transform.SetParent(building.transform, false);
            root.transform.localPosition = posts[Mathf.Clamp(slot, 0, 2)];
            root.transform.localScale = Vector3.one * 1.3f;

            var uniform = Mat(new Color(0.10f, 0.16f, 0.38f));   // biru tua
            var vest = Mat(new Color(0.90f, 0.52f, 0.06f));      // rompi oranye mencolok
            var skin = Mat(new Color(0.72f, 0.50f, 0.36f));
            var cap = Mat(new Color(0.05f, 0.05f, 0.07f));

            var body = Prim(PrimitiveType.Capsule, root.transform, uniform,
                new Vector3(0f, 1.05f, 0f), new Vector3(0.68f, 0.78f, 0.68f));
            body.name = "BadanPenjaga";
            Prim(PrimitiveType.Cube, root.transform, vest,
                new Vector3(0f, 1.22f, 0.10f), new Vector3(0.62f, 0.72f, 0.52f));
            Prim(PrimitiveType.Sphere, root.transform, skin,
                new Vector3(0f, 2.02f, 0f), Vector3.one * 0.56f);
            Prim(PrimitiveType.Cylinder, root.transform, cap,
                new Vector3(0f, 2.30f, 0f), new Vector3(0.62f, 0.16f, 0.62f));
            Prim(PrimitiveType.Cube, root.transform, cap, // lidah topi
                new Vector3(0f, 2.24f, 0.38f), new Vector3(0.5f, 0.07f, 0.34f));
            // Senapan diarahkan ke depan (+Z lokal penjaga).
            var rifle = Prim(PrimitiveType.Cube, root.transform, cap,
                new Vector3(0.22f, 1.45f, 0.55f), new Vector3(0.11f, 0.16f, 1.25f));
            rifle.transform.localRotation = Quaternion.Euler(-4f, 0f, 0f);

            var muzzle = new GameObject("MuzzlePenjaga");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0.22f, 1.52f, 1.22f);
            var flash = Prim(PrimitiveType.Sphere, muzzle.transform,
                MatEmissive(new Color(1f, 0.62f, 0.10f)),
                Vector3.zero, Vector3.one * 0.62f);
            flash.name = "MuzzleFlash";
            flash.SetActive(false);

            _guards.Add(new GuardUnit
            {
                Building = building,
                Root = root,
                Muzzle = muzzle.transform,
                Flash = flash,
                ShotTimer = UnityEngine.Random.Range(0.1f, GuardShotInterval),
            });
        }

        // --------------------------------------------------- ancaman rival
        /// <summary>
        /// Syarat serangan rival terpenuhi? DirtyCash menumpuk, wilayah
        /// meluas, atau kerajaan sudah besar (blueprint Tahap 13).
        /// </summary>
        public bool ThreatConditionsMet
        {
            get
            {
                var eco = EconomyAndHeatManager.Instance;
                if (eco == null || BuildingCount == 0) return false;
                return eco.DirtyCash >= 2500 || UnlockedRegions >= 2 ||
                       BuildingCount >= 6;
            }
        }

        /// <summary>Peluang serangan tiap pemeriksaan ancaman (0..0,6).</summary>
        public float ThreatChance
        {
            get
            {
                var eco = EconomyAndHeatManager.Instance;
                if (eco == null) return 0f;
                float chance = Mathf.Clamp(
                    0.15f + eco.DirtyCash / 20000f +
                    (UnlockedRegions - 1) * 0.08f, 0.15f, 0.6f);
                // Tahap 39: jumlah kartel rival skenario kustom
                // menskalakan peluang (bawaan 3 = lama; 0 = aman).
                var scenario = CustomScenarioSystem.Instance;
                if (scenario != null)
                {
                    if (scenario.RivalCount <= 0) return 0f;
                    chance = Mathf.Clamp(
                        chance * scenario.RivalCount /
                        (float)CustomScenarioSystem.DefaultRivalCount,
                        0f, 0.9f);
                }
                return chance;
            }
        }

        /// <summary>Luncurkan serangan rival ke bangunan tertentu.</summary>
        public bool TriggerAttack(BuildingBase target) =>
            TriggerAttack(target, Vector3.zero);

        /// <summary>
        /// Luncurkan serangan rival; spawnDirection = arah datang SUV
        /// dari target (nol = acak). Dipakai sistem ancaman & perekam.
        /// </summary>
        public bool TriggerAttack(BuildingBase target, Vector3 spawnDirection)
        {
            if (target == null || AttackActive) return false;
            Vector3 dir = spawnDirection;
            if (dir.sqrMagnitude < 0.01f)
            {
                float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            }
            dir.y = 0f;
            dir.Normalize();
            Vector3 center = target.transform.position;
            Vector3 spawn = center + dir * 46f;
            spawn.x = Mathf.Clamp(spawn.x, -585f, 585f); // peta 1200
            spawn.z = Mathf.Clamp(spawn.z, -585f, 585f);
            float stop = Mathf.Max(target.footprint.x, target.footprint.y) * 0.5f + 7f;

            var suv = BuildSuv();
            suv.Target = target;
            suv.AttackPoint = center + dir * stop;
            suv.ExitPoint = spawn;
            suv.Root.transform.position = spawn;
            FaceToward(suv.Root.transform, suv.AttackPoint, 1f);
            _suvs.Add(suv);
            AttacksLaunched++;
            SetMessage("SERANGAN GENG RIVAL! SUV sicario menuju " +
                       target.buildingName + "!");
            Debug.Log("RIVAL_ATTACK target=" + target.buildingName +
                      " guards=" + GuardsAt(target) +
                      " dirty=" + (EconomyAndHeatManager.Instance != null
                          ? EconomyAndHeatManager.Instance.DirtyCash : 0) +
                      " regions=" + UnlockedRegions);
            OnThreatsChanged?.Invoke();
            return true;
        }

        /// <summary>Bayar tebusan: SUV rival pergi, serangan selesai.</summary>
        public bool PayRansom()
        {
            var eco = EconomyAndHeatManager.Instance;
            RivalSuv suv = null;
            foreach (var s in _suvs)
                if (s.State == SuvState.Driving || s.State == SuvState.Attacking)
                    suv = s;
            if (suv == null || eco == null) return false;
            int cost = RansomCost;
            if (!eco.TrySpendCleanCash(cost))
            {
                SetMessage("CleanCash kurang untuk tebusan ($" +
                           cost.ToString("N0") + ")!");
                return false;
            }
            suv.State = SuvState.Leaving;
            RansomsPaid++;
            _attackCooldown = 90f;
            SetMessage("Tebusan $" + cost.ToString("N0") +
                       " dibayar — SUV rival pergi.");
            Debug.Log("RANSOM_PAID cost=" + cost + " clean=" + eco.CleanCash +
                      " integrity=" + IntegrityOf(suv.Target).ToString("F0"));
            OnThreatsChanged?.Invoke();
            return true;
        }

        // ------------------------------------------------------------ tick
        /// <summary>
        /// Majukan semua sistem Tahap 13. Di game dipanggil Update;
        /// perekam preview memanggil manual (boleh dipercepat).
        /// </summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            if (BribeCooldownRemaining > 0f)
                BribeCooldownRemaining = Mathf.Max(0f, BribeCooldownRemaining - dt);
            if (MessageSecondsLeft > 0f) MessageSecondsLeft -= dt;
            if (_attackCooldown > 0f) _attackCooldown -= dt;

            TickSalaries(dt);
            TickThreats(dt);
            TickSuvs(dt);
            TickGuards(dt);
            TickIntegrity(dt);
            TickFx(dt);
        }

        void TickSalaries(float dt)
        {
            if (_guards.Count == 0) return;
            _salaryTimer += dt;
            while (_salaryTimer >= 60f)
            {
                _salaryTimer -= 60f;
                var eco = EconomyAndHeatManager.Instance;
                // Tahap 34: upkeep gaji penjaga kena diskon Negotiator.
                int due = _guards.Count * GuardSalaryPerMinute;
                if (LieutenantSystem.Instance != null)
                    due = LieutenantSystem.Instance.ApplyUpkeepDiscount(due);
                if (eco != null && eco.CleanCash >= due)
                {
                    eco.TrySpendCleanCash(due, LedgerCategory.Salaries);
                    TotalGuardSalariesPaid += due;
                    SetMessage("Gaji penjaga dibayar $" + due + " (" +
                               _guards.Count + " orang).");
                    Debug.Log("GUARD_SALARY paid=" + due + " guards=" + _guards.Count);
                }
                else if (_guards.Count > 0)
                {
                    // Tidak sanggup menggaji: satu penjaga berhenti.
                    var g = _guards[_guards.Count - 1];
                    _guards.RemoveAt(_guards.Count - 1);
                    if (g.Root != null) DestroyObj(g.Root);
                    SetMessage("CleanCash habis — satu penjaga berhenti!");
                    Debug.Log("GUARD_QUIT guards=" + _guards.Count);
                }
                OnThreatsChanged?.Invoke();
            }
        }

        void TickThreats(float dt)
        {
            if (!AutoAttacksEnabled || DiplomacySuppressesAttacks ||
                AttackActive || _attackCooldown > 0f)
                return;
            _threatCheckTimer -= dt;
            if (_threatCheckTimer > 0f) return;
            _threatCheckTimer = 25f;
            if (!ThreatConditionsMet) return;
            if (UnityEngine.Random.value > ThreatChance) return;

            var eco = EconomyAndHeatManager.Instance;
            var candidates = new List<BuildingBase>();
            foreach (var b in eco.Buildings)
                if (b != null && b.IsOperational) candidates.Add(b);
            if (candidates.Count == 0) return;
            // Rival mengincar bangunan bernilai: Lab & Laundromat dulu.
            var juicy = candidates.FindAll(b =>
                b is ProductionBuilding p && p.inputKind != GoodsKind.None ||
                b is LaunderingBuilding);
            var pool = juicy.Count > 0 ? juicy : candidates;
            TriggerAttack(pool[UnityEngine.Random.Range(0, pool.Count)]);
        }

        void TickSuvs(float dt)
        {
            for (int i = _suvs.Count - 1; i >= 0; i--)
            {
                var suv = _suvs[i];
                if (suv.Root == null) { _suvs.RemoveAt(i); continue; }
                // Tahap 37: target hancur (mis. load save saat
                // serangan berjalan) -> SUV pergi, jangan crash.
                if (suv.Target == null &&
                    suv.State != SuvState.Leaving &&
                    suv.State != SuvState.Wreck)
                    suv.State = SuvState.Leaving;
                var tr = suv.Root.transform;

                switch (suv.State)
                {
                    case SuvState.Driving:
                        if (DriveToward(suv, suv.AttackPoint, dt))
                        {
                            suv.State = SuvState.Attacking;
                            Debug.Log("RIVAL_IN_POSITION target=" +
                                      suv.Target.buildingName);
                        }
                        break;
                    case SuvState.Attacking:
                        FaceToward(tr, suv.Target.transform.position, dt * 3f);
                        suv.ShotTimer -= dt;
                        if (suv.ShotTimer <= 0f)
                        {
                            suv.ShotTimer = RivalShotInterval;
                            RivalShoot(suv);
                        }
                        break;
                    case SuvState.Leaving:
                        if (DriveToward(suv, suv.ExitPoint, dt))
                        {
                            DestroyObj(suv.Root);
                            _suvs.RemoveAt(i);
                            OnThreatsChanged?.Invoke();
                            continue;
                        }
                        break;
                    case SuvState.Wreck:
                        suv.WreckTimer -= dt;
                        if (suv.Smoke != null)
                        {
                            suv.Smoke.transform.localPosition +=
                                Vector3.up * dt * 1.1f;
                            var sc = suv.Smoke.transform.localScale;
                            suv.Smoke.transform.localScale = sc +
                                new Vector3(dt * 0.8f, dt * 0.35f, dt * 0.8f);
                        }
                        tr.position += Vector3.down * dt * 0.35f; // tenggelam
                        if (suv.WreckTimer <= 0f)
                        {
                            DestroyObj(suv.Root);
                            _suvs.RemoveAt(i);
                            continue;
                        }
                        break;
                }
                if (suv.Label != null)
                {
                    suv.Label.text = suv.State == SuvState.Wreck
                        ? "SUV RIVAL HANCUR"
                        : "SUV RIVAL\nHP " + Mathf.CeilToInt(Mathf.Max(0f, suv.Hp));
                    var cam = UnityEngine.Camera.main;
                    if (cam != null)
                        suv.Label.transform.rotation = cam.transform.rotation;
                }
            }
        }

        bool DriveToward(RivalSuv suv, Vector3 point, float dt)
        {
            var tr = suv.Root.transform;
            Vector3 to = point - tr.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 0.6f) return true;
            FaceToward(tr, point, dt * 2.2f);
            float step = Mathf.Min(dist, RivalSpeed * dt);
            tr.position += to.normalized * step;
            if (suv.Wheels != null)
                foreach (var w in suv.Wheels)
                    if (w != null) w.Rotate(Vector3.right, step * 95f, Space.Self);
            return dist - step < 0.6f;
        }

        static void FaceToward(Transform tr, Vector3 point, float t)
        {
            Vector3 to = point - tr.position;
            to.y = 0f;
            if (to.sqrMagnitude < 0.001f) return;
            var want = Quaternion.LookRotation(to.normalized, Vector3.up);
            tr.rotation = t >= 1f ? want
                : Quaternion.Slerp(tr.rotation, want, Mathf.Clamp01(t));
        }

        void RivalShoot(RivalSuv suv)
        {
            var target = suv.Target;
            if (target == null) return;
            ShotsFired++;
            PlayGunshot(0.85f);
            Vector3 hit = target.transform.position + new Vector3(
                UnityEngine.Random.Range(-2.5f, 2.5f), 2.6f,
                UnityEngine.Random.Range(-2.5f, 2.5f));
            SpawnTracer(suv.GunMuzzle.position, hit,
                        new Color(1f, 0.30f, 0.12f));
            SpawnSparks(hit);
            float integrity = Mathf.Max(0f, IntegrityOf(target) - RivalShotDamage);
            _integrity[target] = integrity;
            // Tahap 26: baku tembak merusak fisik bangunan dan jalan
            // di sekitarnya (kondisi struktural persisten, diperbaiki
            // lewat tombol REPAIR popup inspector).
            target.ApplyStructuralDamage(4f, "baku tembak rival");
            RoadNetwork.DamageNear(target.transform.position, 14f, 1.5f);
            if (integrity <= 0f && !_damageDisabled.Contains(target))
            {
                _damageDisabled.Add(target);
                target.SetRaidDisabled(true);
                SetMessage(target.buildingName +
                           " RUSAK BERAT oleh rival — tutup sampai diperbaiki!");
                Debug.Log("BUILDING_WRECKED building=" + target.buildingName);
            }
            OnThreatsChanged?.Invoke();
        }

        void TickGuards(float dt)
        {
            RivalSuv suv = null;
            foreach (var s in _suvs)
                if (s.State == SuvState.Driving || s.State == SuvState.Attacking)
                    suv = s;

            foreach (var g in _guards)
            {
                if (g.FlashTimer > 0f)
                {
                    g.FlashTimer -= dt;
                    if (g.FlashTimer <= 0f && g.Flash != null)
                        g.Flash.SetActive(false);
                }
                if (g.Root == null || g.Building == null) continue;
                if (suv == null || suv.Target != g.Building) continue;
                Vector3 suvPos = suv.Root.transform.position;
                if (Vector3.Distance(g.Root.transform.position, suvPos) > GuardRange)
                    continue;
                FaceToward(g.Root.transform, suvPos, dt * 6f);
                g.ShotTimer -= dt;
                if (g.ShotTimer > 0f) continue;
                g.ShotTimer = GuardShotInterval *
                              UnityEngine.Random.Range(0.85f, 1.15f);
                GuardShoot(g, suv);
            }
        }

        void GuardShoot(GuardUnit g, RivalSuv suv)
        {
            ShotsFired++;
            PlayGunshot(1f);
            if (g.Flash != null)
            {
                g.Flash.SetActive(true);
                g.FlashTimer = 0.07f;
            }
            Vector3 hit = suv.Root.transform.position + new Vector3(
                UnityEngine.Random.Range(-0.8f, 0.8f), 1.2f,
                UnityEngine.Random.Range(-1.6f, 1.6f));
            SpawnTracer(g.Muzzle.position, hit, new Color(1f, 0.85f, 0.25f));
            SpawnSparks(hit);

            float damage = GuardShotDamage;
            var lieutenants = LieutenantSystem.Instance;
            if (lieutenants != null && lieutenants.IsRaidProtected(g.Building))
                damage *= 1.5f; // Enforcer memimpin penjaga di bangunan ini
            // Tahap 34: skill Enforcer = pertahanan +10% per tier
            // (maks +30%) untuk penjaga bangunan ini / se-kerajaan
            // bila Enforcer-skill jadi Capo.
            if (lieutenants != null)
                damage *= lieutenants.DefensePowerMultiplier(g.Building);
            suv.Hp -= damage;
            if (suv.Hp <= 0f && suv.State != SuvState.Wreck)
                DestroySuv(suv);
            OnThreatsChanged?.Invoke();
        }

        void DestroySuv(RivalSuv suv)
        {
            suv.State = SuvState.Wreck;
            suv.WreckTimer = 3.2f;
            AttacksRepelled++;
            // Tahap 34: letnan di bangunan yang diserang (atau
            // Enforcer-skill aktif) dapat XP memukul mundur rival.
            var defender = LieutenantSystem.Instance;
            if (defender != null)
            {
                int who = defender.LieutenantAt(suv.Target);
                if (who < 0)
                    who = defender.BestActiveSkillLieutenant(
                        LieutenantSkillBranch.Enforcer);
                if (who >= 0)
                    defender.GrantExperience(who, 30f,
                        "memukul mundur serangan rival");
            }
            _attackCooldown = 90f;
            // Bangkai menghitam + asap + kilatan ledakan.
            var charred = Mat(new Color(0.07f, 0.06f, 0.06f));
            foreach (var r in suv.Root.GetComponentsInChildren<Renderer>())
                if (r.GetComponent<TextMesh>() == null) r.sharedMaterial = charred;
            var smoke = Prim(PrimitiveType.Sphere, suv.Root.transform,
                MatTransparent(new Color(0.32f, 0.32f, 0.34f, 0.20f)),
                new Vector3(0f, 3.0f, 0f), new Vector3(2.4f, 1.1f, 2.4f));
            smoke.name = "AsapBangkai";
            suv.Smoke = smoke;
            var blast = Prim(PrimitiveType.Sphere, null,
                MatEmissive(new Color(1f, 0.55f, 0.10f)),
                suv.Root.transform.position + Vector3.up * 1.4f,
                Vector3.one * 2f);
            _fx.Add((blast, 0.35f, Vector3.up * 2f));

            var eco = EconomyAndHeatManager.Instance;
            if (eco != null)
            {
                eco.AddCleanCash(SalvageReward);
                eco.AddHeat(4f); // baku tembak menarik perhatian polisi
            }
            SetMessage("SUV rival HANCUR! Salvage +$" + SalvageReward +
                       ", Heat +4.");
            Debug.Log("RIVAL_DESTROYED target=" + suv.Target.buildingName +
                      " integrity=" + IntegrityOf(suv.Target).ToString("F0") +
                      " shots=" + ShotsFired);
            OnThreatsChanged?.Invoke();
        }

        void TickIntegrity(float dt)
        {
            if (_integrity.Count == 0) return;
            var keys = new List<BuildingBase>(_integrity.Keys);
            foreach (var b in keys)
            {
                if (b == null) { _integrity.Remove(b); continue; }
                float v = _integrity[b];
                bool underAttack = AttackTarget == b && AttackActive;
                if (underAttack || v >= 100f) continue;
                // Perbaikan mandiri; bangunan rusak berat buka lagi di 60%.
                v = Mathf.Min(100f, v + (_damageDisabled.Contains(b) ? 4f : 3f) * dt);
                _integrity[b] = v;
                if (_damageDisabled.Contains(b) && v >= 60f)
                {
                    var eco = EconomyAndHeatManager.Instance;
                    if (eco == null || eco.RaidSecondsRemaining <= 0f)
                    {
                        _damageDisabled.Remove(b);
                        b.SetRaidDisabled(false);
                        SetMessage(b.buildingName + " selesai diperbaiki, buka lagi.");
                        Debug.Log("BUILDING_REPAIRED building=" + b.buildingName);
                        OnThreatsChanged?.Invoke();
                    }
                }
                else if (_damageDisabled.Contains(b) && !b.IsRaidDisabled)
                {
                    b.SetRaidDisabled(true); // raid polisi selesai duluan
                }
            }
        }

        void TickFx(float dt)
        {
            for (int i = _fx.Count - 1; i >= 0; i--)
            {
                var fx = _fx[i];
                fx.ttl -= dt;
                if (fx.go != null)
                {
                    fx.go.transform.position += fx.rise * dt;
                    fx.go.transform.localScale *= 1f + dt * 6f;
                }
                if (fx.ttl <= 0f)
                {
                    if (fx.go != null) DestroyObj(fx.go);
                    _fx.RemoveAt(i);
                }
                else _fx[i] = fx;
            }
        }

        void SpawnTracer(Vector3 from, Vector3 to, Color color)
        {
            // Pool dulu: tanpa CreatePrimitive/Destroy per
            // tembakan. Fallback jalur lama bila pool absen
            // (mis. perekam edit-mode tanpa ObjectPoolManager).
            var pool = ObjectPoolManager.Instance;
            if (pool != null)
            {
                pool.SpawnTracer(from, to, color);
                return;
            }
            Vector3 mid = (from + to) * 0.5f;
            float len = Vector3.Distance(from, to);
            var go = Prim(PrimitiveType.Cube, null, MatEmissive(color), mid,
                          new Vector3(0.07f, 0.07f, len));
            go.name = "Tracer";
            go.transform.LookAt(to);
            _fx.Add((go, 0.08f, Vector3.zero));
        }

        void SpawnSparks(Vector3 at)
        {
            var pool = ObjectPoolManager.Instance;
            if (pool != null)
            {
                pool.SpawnSpark(at, new Color(1f, 0.75f, 0.20f));
                return;
            }
            var go = Prim(PrimitiveType.Sphere, null,
                MatEmissive(new Color(1f, 0.75f, 0.20f)), at,
                Vector3.one * 0.55f);
            go.name = "Percikan";
            _fx.Add((go, 0.13f, Vector3.up * 1.5f));
        }

        // ------------------------------------------------------------ SUV
        RivalSuv BuildSuv()
        {
            var root = new GameObject("SuvRival");
            var bodyMat = Mat(new Color(0.30f, 0.06f, 0.08f));   // merah gelap
            var dark = Mat(new Color(0.08f, 0.08f, 0.10f));
            var glass = Mat(new Color(0.10f, 0.16f, 0.22f));
            var red = Mat(new Color(0.85f, 0.12f, 0.12f));

            Prim(PrimitiveType.Cube, root.transform, bodyMat,
                new Vector3(0f, 1.0f, 0f), new Vector3(2.7f, 1.15f, 5.4f));
            Prim(PrimitiveType.Cube, root.transform, glass,      // kabin
                new Vector3(0f, 1.95f, -0.35f), new Vector3(2.4f, 0.95f, 3.0f));
            Prim(PrimitiveType.Cube, root.transform, bodyMat,    // atap
                new Vector3(0f, 2.48f, -0.35f), new Vector3(2.5f, 0.16f, 3.1f));
            Prim(PrimitiveType.Cube, root.transform, red,        // strip samping
                new Vector3(-1.37f, 1.05f, 0f), new Vector3(0.06f, 0.34f, 5.0f));
            Prim(PrimitiveType.Cube, root.transform, red,
                new Vector3(1.37f, 1.05f, 0f), new Vector3(0.06f, 0.34f, 5.0f));
            Prim(PrimitiveType.Cube, root.transform, dark,       // bullbar
                new Vector3(0f, 0.85f, 2.85f), new Vector3(2.5f, 0.9f, 0.22f));
            var headlight = MatEmissive(new Color(1f, 0.92f, 0.60f));
            Prim(PrimitiveType.Cube, root.transform, headlight,
                new Vector3(-0.85f, 1.15f, 2.72f), new Vector3(0.55f, 0.3f, 0.08f));
            Prim(PrimitiveType.Cube, root.transform, headlight,
                new Vector3(0.85f, 1.15f, 2.72f), new Vector3(0.55f, 0.3f, 0.08f));
            var taillight = MatEmissive(new Color(0.9f, 0.1f, 0.1f));
            Prim(PrimitiveType.Cube, root.transform, taillight,
                new Vector3(-0.9f, 1.2f, -2.72f), new Vector3(0.5f, 0.28f, 0.08f));
            Prim(PrimitiveType.Cube, root.transform, taillight,
                new Vector3(0.9f, 1.2f, -2.72f), new Vector3(0.5f, 0.28f, 0.08f));

            var wheels = new Transform[4];
            Vector3[] wheelPos =
            {
                new Vector3(-1.35f, 0.58f, 1.75f), new Vector3(1.35f, 0.58f, 1.75f),
                new Vector3(-1.35f, 0.58f, -1.75f), new Vector3(1.35f, 0.58f, -1.75f),
            };
            for (int i = 0; i < 4; i++)
            {
                var w = Prim(PrimitiveType.Cylinder, root.transform, dark,
                    wheelPos[i], new Vector3(1.16f, 0.42f, 1.16f));
                w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                wheels[i] = w.transform;
            }

            // Sicario di atap belakang dengan senapan.
            var skin = Mat(new Color(0.62f, 0.42f, 0.30f));
            Prim(PrimitiveType.Capsule, root.transform, dark,
                new Vector3(0f, 3.05f, -1.55f), new Vector3(0.66f, 0.62f, 0.66f));
            Prim(PrimitiveType.Sphere, root.transform, skin,
                new Vector3(0f, 3.85f, -1.55f), Vector3.one * 0.54f);
            Prim(PrimitiveType.Cube, root.transform, red,        // bandana
                new Vector3(0f, 4.02f, -1.55f), new Vector3(0.58f, 0.2f, 0.58f));
            Prim(PrimitiveType.Cube, root.transform, dark,       // senapan
                new Vector3(0.2f, 3.35f, -0.95f), new Vector3(0.11f, 0.16f, 1.3f));
            var muzzle = new GameObject("MuzzleRival");
            muzzle.transform.SetParent(root.transform, false);
            muzzle.transform.localPosition = new Vector3(0.2f, 3.42f, -0.25f);

            var labelGo = new GameObject("LabelRival");
            labelGo.transform.SetParent(root.transform, false);
            labelGo.transform.localPosition = new Vector3(0f, 5.1f, 0f);
            var label = labelGo.AddComponent<TextMesh>();
            label.fontSize = 64;
            label.characterSize = 0.085f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontStyle = FontStyle.Bold;
            label.color = new Color(1f, 0.35f, 0.30f);
            label.text = "SUV RIVAL\nHP " + (int)RivalMaxHp;

            return new RivalSuv
            {
                Root = root,
                Wheels = wheels,
                GunMuzzle = muzzle.transform,
                Label = label,
            };
        }

        // ---------------------------------------------------------- util
        void SetMessage(string message)
        {
            LastMessage = message;
            MessageSecondsLeft = 4f;
        }

        void PlayGunshot(float pitch)
        {
            if (!Application.isPlaying || _audio == null || _gunClip == null)
                return;
            _audio.pitch = pitch * UnityEngine.Random.Range(0.92f, 1.08f);
            _audio.PlayOneShot(_gunClip, 0.45f);
        }

        /// <summary>SFX tembakan prosedural: ledakan noise + dentum rendah.</summary>
        static AudioClip MakeGunshotClip()
        {
            const int rate = 22050;
            const float seconds = 0.22f;
            int samples = (int)(rate * seconds);
            var data = new float[samples];
            var rng = new System.Random(13);
            float low = 0f;
            for (int i = 0; i < samples; i++)
            {
                float t = i / (float)rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                low += (noise - low) * 0.18f; // lowpass kasar
                float crack = noise * Mathf.Exp(-t * 55f);
                float boom = low * Mathf.Exp(-t * 16f) * 1.6f;
                data[i] = Mathf.Clamp(crack * 0.8f + boom, -1f, 1f);
            }
            var clip = AudioClip.Create("GunshotProsedural", samples, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        static readonly Dictionary<string, Material> _matCache =
            new Dictionary<string, Material>();

        static Material Mat(Color color) => CachedMat(color, false, false);
        static Material MatEmissive(Color color) => CachedMat(color, true, false);
        static Material MatTransparent(Color color) => CachedMat(color, false, true);

        static Material CachedMat(Color color, bool emissive, bool transparent)
        {
            string key = color + "|" + emissive + "|" + transparent;
            if (_matCache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            if (emissive)
            {
                m.SetColor("_EmissionColor", color * 2.2f);
                m.EnableKeyword("_EMISSION");
            }
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            _matCache[key] = m;
            return m;
        }

        static GameObject Prim(PrimitiveType type, Transform parent,
                               Material material, Vector3 localPos, Vector3 scale)
        {
            var go = GameObject.CreatePrimitive(type);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = material;
            var col = go.GetComponent<Collider>();
            if (col != null) DestroyObj(col);
            return go;
        }

        static void DestroyObj(UnityEngine.Object obj)
        {
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
