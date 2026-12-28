using System;
using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Building;

namespace GameTycoon.Core
{
    /// <summary>Keadaan hubungan dengan satu kartel rival (Tahap 25).</summary>
    public enum RivalRelationState
    {
        Hostile = 0,  // bermusuhan: serangan SUV Tahap 13 bisa datang
        Truce = 1,    // gencatan senjata berbayar, berbatas waktu
        Pact = 2,     // pakta penyelundupan bersama: bagi hasil berkala
        Captured = 3, // markas direbut: upeti berkala untuk pemain
    }

    /// <summary>Jenis misi regu serbu letnan (Tahap 25).</summary>
    public enum StrikeMissionKind { Assault = 0, Sabotage = 1 }

    /// <summary>Data save satu kartel rival (Tahap 25, JSON).</summary>
    [Serializable]
    public class DiplomacyRivalData
    {
        public int state;          // RivalRelationState
        public float relation;     // -100..100
        public float secondsLeft;  // sisa gencatan/pakta
        public int strength;       // kekuatan markas saat ini
        public float garrisonHp;   // HP garnisun saat ini
        public int sabotages;      // berapa kali disabotase
        public float incomeTimer;  // timer bagi hasil/upeti berjalan
    }

    /// <summary>
    /// TAHAP 25: Diplomasi Kartel Rival, Gencatan Senjata &amp; Perang
    /// Markas (Turf War). Meluaskan RivalCartelManager Tahap 13 tanpa
    /// menghapus serangan SUV-nya:
    /// - 3 markas (compound) kartel rival terlihat di region tetangga:
    ///   Los Halcones (Llanos del Centro), Cartel Escorpion (Costa
    ///   Esmeralda), La Hermandad Roja (Sierra Seca) — tembok, menara
    ///   jaga, hacienda, bendera warna kartel, SUV parkir, penjaga.
    /// - Panel Diplomasi &amp; Turf War: negosiasi GENCATAN SENJATA
    ///   berbayar (CleanCash, 180 dtk), PAKTA penyelundupan bersama
    ///   (syarat gencatan aktif; bagi hasil DirtyCash tiap 15 dtk),
    ///   SABOTASE, dan SERBU MARKAS memakai regu serbu dipimpin
    ///   letnan yang sudah direkrut (Enforcer paling kuat, penjaga
    ///   Tahap 13 ikut menambah kekuatan regu).
    /// - Bila SEMUA rival sedang gencatan/pakta/direbut, serangan SUV
    ///   otomatis Tahap 13 berhenti (DiplomacySuppressesAttacks);
    ///   satu rival bermusuhan saja cukup untuk menghidupkannya lagi.
    /// - Serbuan: konvoi 2 SUV regu meluncur dari bangunan pemain
    ///   terdekat, baku tembak nyata di gerbang markas (tracer, HP
    ///   garnisun vs HP regu). Garnisun habis = markas DIREBUT:
    ///   bendera berganti warna pemain, jarahan DirtyCash, reputasi
    ///   naik, upeti DirtyCash tiap 12 dtk. Regu kalah = mundur,
    ///   kekuatan rival tetap terkikis.
    /// - Sabotase: regu menyusup, meledakkan gudang rival (kekuatan
    ///   -25, jarahan kecil, Heat naik, hubungan memburuk).
    /// - Menyerang saat gencatan/pakta membatalkan perjanjian itu.
    /// Keadaan rival + statistik disimpan ke JSON (SaveLoadManager);
    /// misi yang sedang berjalan tidak disimpan (regu pulang saat load).
    /// Semua visual prosedural primitif, tanpa aset eksternal.
    /// </summary>
    public class DiplomacyTurfWarSystem : MonoBehaviour
    {
        public static DiplomacyTurfWarSystem Instance { get; private set; }

        public const float TruceDurationSeconds = 180f;
        public const float PactDurationSeconds = 300f;
        public const float PactIncomeIntervalSeconds = 15f;
        public const float TributeIntervalSeconds = 12f;
        public const int AssaultCost = 900;
        public const int SabotageCost = 600;
        public const float SquadSpeed = 30f;
        public const float SquadMaxHp = 100f;

        public class RivalCartel
        {
            public int index;
            public string cartelName;
            public string bossName;
            public string regionName;
            public Vector3 hqPosition;
            public Color color;
            public int baseStrength;
            public RivalRelationState state = RivalRelationState.Hostile;
            public float relation;
            public float secondsLeft;
            public int strength;
            public float garrisonHp;
            public int sabotages;
            public float incomeTimer;
            // Visual (dibangun prosedural saat Init).
            public GameObject root;
            public TextMesh label;
            public Renderer banner;
            public Renderer bannerSign;
            public GameObject guardsRoot;
            public GameObject smoke;
            public float MaxGarrisonHp => strength * 2f;
            public bool IsPacified =>
                state != RivalRelationState.Hostile;
            public string StateText =>
                state == RivalRelationState.Truce
                    ? "GENCATAN " + Mathf.CeilToInt(secondsLeft) + " dtk" :
                state == RivalRelationState.Pact
                    ? "PAKTA BERSAMA " + Mathf.CeilToInt(secondsLeft) + " dtk" :
                state == RivalRelationState.Captured
                    ? "MARKAS DIREBUT (upeti jalan)" : "BERMUSUHAN";
        }

        readonly List<RivalCartel> _rivals = new List<RivalCartel>();
        public IReadOnlyList<RivalCartel> Rivals => _rivals;

        public int TrucesSigned { get; private set; }
        public int PactsSigned { get; private set; }
        public int AssaultsLaunched { get; private set; }
        public int SabotagesDone { get; private set; }
        public int CompoundsCaptured { get; private set; }
        public int TotalLootDirtyCash { get; private set; }
        public int TotalPactIncome { get; private set; }
        public int TotalTribute { get; private set; }
        public int TotalDiplomacySpent { get; private set; }
        public string LastMessage { get; private set; } = "";
        public float MessageSecondsLeft { get; private set; }

        public event Action OnDiplomacyChanged;

        /// <summary>Semua rival damai/direbut: serangan Tahap 13 berhenti.</summary>
        public bool AllPacified
        {
            get
            {
                if (_rivals.Count == 0) return false;
                foreach (var r in _rivals) if (!r.IsPacified) return false;
                return true;
            }
        }

        public int CapturedCount
        {
            get
            {
                int n = 0;
                foreach (var r in _rivals)
                    if (r.state == RivalRelationState.Captured) n++;
                return n;
            }
        }

        // ---------------------------------------------------------- regu
        enum SquadState { Driving, Fighting, Planting, Returning }

        class StrikeSquad
        {
            public GameObject root;
            public Transform[] wheels;
            public TextMesh label;
            public RivalCartel target;
            public StrikeMissionKind kind;
            public int lieutenantIndex;
            public float power;
            public float hp = SquadMaxHp;
            public SquadState state = SquadState.Driving;
            public Vector3 homePoint;
            public Vector3 battlePoint;
            public float shotTimer;
            public float plantTimer;
        }

        StrikeSquad _squad;
        public bool MissionActive => _squad != null;
        public string MissionStatusText =>
            _squad == null ? "tidak ada misi berjalan" :
            (_squad.kind == StrikeMissionKind.Assault ? "SERBU " : "SABOTASE ") +
            _squad.target.cartelName + " — " +
            (_squad.state == SquadState.Driving ? "regu meluncur" :
             _squad.state == SquadState.Fighting
                 ? "BAKU TEMBAK (regu HP " + Mathf.CeilToInt(_squad.hp) + ")" :
             _squad.state == SquadState.Planting ? "memasang peledak..." :
                 "regu pulang");

        readonly List<(GameObject go, float ttl, Vector3 rise)> _fx =
            new List<(GameObject, float, Vector3)>();
        bool _initialized;

        void Awake() => Init();

        /// <summary>
        /// Inisialisasi singleton + bangun 3 compound rival
        /// (juga dipanggil perekam preview &amp; Setup Tahap 25).
        /// </summary>
        public void Init()
        {
            if (_initialized) { Instance = this; return; }
            _initialized = true;
            if (Instance != null && Instance != this)
            {
                DestroyObj(gameObject);
                return;
            }
            Instance = this;
            BuildRivals();
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        void BuildRivals()
        {
            _rivals.Clear();
            AddRival(0, "Los Halcones", "El Halcon Mayor",
                     "Llanos del Centro", new Vector3(222f, 0f, 78f),
                     new Color(0.85f, 0.45f, 0.08f), 55, -40f);
            AddRival(1, "Cartel Escorpion", "La Escorpiona",
                     "Costa Esmeralda", new Vector3(-495f, 0f, 78f),
                     new Color(0.55f, 0.16f, 0.62f), 85, -55f);
            AddRival(2, "La Hermandad Roja", "El Cardenal Rojo",
                     "Sierra Seca", new Vector3(498f, 0f, -78f),
                     new Color(0.78f, 0.10f, 0.12f), 115, -70f);
            foreach (var r in _rivals) BuildCompound(r);
            SyncSuppression();
        }

        void AddRival(int index, string name, string boss, string region,
                      Vector3 pos, Color color, int strength, float relation)
        {
            _rivals.Add(new RivalCartel
            {
                index = index,
                cartelName = name,
                bossName = boss,
                regionName = region,
                hqPosition = pos,
                color = color,
                baseStrength = strength,
                strength = strength,
                garrisonHp = strength * 2f,
                relation = relation,
            });
        }

        /// <summary>Game baru: semua rival bermusuhan lagi, statistik nol.</summary>
        public void ResetDiplomacy()
        {
            Init();
            ClearSquad();
            foreach (var r in _rivals)
            {
                r.state = RivalRelationState.Hostile;
                r.strength = r.baseStrength;
                r.garrisonHp = r.MaxGarrisonHp;
                r.secondsLeft = 0f;
                r.sabotages = 0;
                r.incomeTimer = 0f;
                r.relation = r.index == 0 ? -40f :
                             r.index == 1 ? -55f : -70f;
                RefreshCompoundVisual(r);
            }
            TrucesSigned = PactsSigned = AssaultsLaunched = 0;
            SabotagesDone = CompoundsCaptured = 0;
            TotalLootDirtyCash = TotalPactIncome = TotalTribute = 0;
            TotalDiplomacySpent = 0;
            LastMessage = "";
            SyncSuppression();
            OnDiplomacyChanged?.Invoke();
        }

        // ------------------------------------------------------ harga
        public int TruceCost(RivalCartel r) => 1200 + r.strength * 18;
        public int PactCost(RivalCartel r) => 2000 + r.strength * 25;
        public int PactIncomeAmount(RivalCartel r) => 180 + r.strength * 2;
        public int TributeAmount(RivalCartel r) => 150 + r.baseStrength;
        public int CaptureLoot(RivalCartel r) => 1500 + r.strength * 30;

        /// <summary>
        /// Kekuatan regu serbu letnan ini: dasar 38 + trait (Enforcer
        /// +35, Smuggler/Logistician +18, lain +12) + loyalitas/10 +
        /// penjaga Tahap 13 (maks +20).
        /// </summary>
        public float SquadPower(int lieutenantIndex)
        {
            var lt = LieutenantSystem.Instance;
            if (lt == null || lieutenantIndex < 0 ||
                lieutenantIndex >= LieutenantSystem.Definitions.Length)
                return 0f;
            var trait = LieutenantSystem.Definitions[lieutenantIndex].trait;
            float power = 38f + (trait == LieutenantTrait.Enforcer ? 35f :
                trait == LieutenantTrait.Smuggler ||
                trait == LieutenantTrait.Logistician ? 18f : 12f);
            power += lt.LoyaltyOf(lieutenantIndex) * 0.1f;
            var rival = RivalCartelManager.Instance;
            if (rival != null)
                power += Mathf.Min(20, rival.TotalGuards * 4);
            // Tahap 34: skill Enforcer letnan ini menaikkan
            // kekuatan regu/pertahanan +10% per tier (maks +30%).
            power *= lt.SquadDefenseMultiplier(lieutenantIndex);
            return power;
        }

        // ---------------------------------------------------- diplomasi
        public bool TrySignTruce(RivalCartel r)
        {
            var eco = EconomyAndHeatManager.Instance;
            if (r == null || eco == null) return false;
            if (r.state == RivalRelationState.Captured)
                return Fail("Markas " + r.cartelName + " sudah milikmu.");
            if (r.state != RivalRelationState.Hostile)
                return Fail(r.cartelName + " sudah damai (" + r.StateText + ").");
            int cost = TruceCost(r);
            if (!eco.TrySpendCleanCash(cost))
                return Fail("CleanCash kurang untuk gencatan ($" +
                            cost.ToString("N0") + ").");
            TotalDiplomacySpent += cost;
            r.state = RivalRelationState.Truce;
            r.secondsLeft = TruceDurationSeconds;
            r.relation = Mathf.Clamp(r.relation + 45f, -100f, 100f);
            TrucesSigned++;
            SetMessage("GENCATAN SENJATA dengan " + r.cartelName +
                       " ($" + cost.ToString("N0") + ", " +
                       (int)TruceDurationSeconds + " dtk).");
            Debug.Log("DIPLOMACY_TRUCE rival=" + r.cartelName +
                      " cost=" + cost + " relation=" + r.relation.ToString("F0") +
                      " allPacified=" + AllPacified);
            AfterChange(r);
            return true;
        }

        public bool TrySignPact(RivalCartel r)
        {
            var eco = EconomyAndHeatManager.Instance;
            if (r == null || eco == null) return false;
            if (r.state == RivalRelationState.Captured)
                return Fail("Markas " + r.cartelName + " sudah milikmu.");
            if (r.state == RivalRelationState.Pact)
                return Fail("Pakta dengan " + r.cartelName + " sudah jalan.");
            if (r.state != RivalRelationState.Truce)
                return Fail("Pakta butuh gencatan senjata aktif dulu " +
                            "dengan " + r.cartelName + ".");
            int cost = PactCost(r);
            if (!eco.TrySpendCleanCash(cost))
                return Fail("CleanCash kurang untuk pakta ($" +
                            cost.ToString("N0") + ").");
            TotalDiplomacySpent += cost;
            r.state = RivalRelationState.Pact;
            r.secondsLeft = PactDurationSeconds;
            r.incomeTimer = 0f;
            r.relation = Mathf.Clamp(r.relation + 30f, -100f, 100f);
            PactsSigned++;
            eco.AddReputation(5);
            SetMessage("PAKTA PENYELUNDUPAN BERSAMA dengan " +
                       r.cartelName + " ($" + cost.ToString("N0") +
                       ") — bagi hasil $" + PactIncomeAmount(r) +
                       " tiap " + (int)PactIncomeIntervalSeconds + " dtk.");
            Debug.Log("DIPLOMACY_PACT rival=" + r.cartelName +
                      " cost=" + cost + " relation=" + r.relation.ToString("F0") +
                      " income=" + PactIncomeAmount(r) +
                      " allPacified=" + AllPacified);
            AfterChange(r);
            return true;
        }

        // -------------------------------------------------------- misi
        public bool TryDispatchStrike(RivalCartel r, int lieutenantIndex,
                                      StrikeMissionKind kind)
        {
            var eco = EconomyAndHeatManager.Instance;
            var lt = LieutenantSystem.Instance;
            if (r == null || eco == null || lt == null) return false;
            if (_squad != null)
                return Fail("Regu serbu sedang bertugas (" +
                            MissionStatusText + ").");
            if (r.state == RivalRelationState.Captured)
                return Fail("Markas " + r.cartelName + " sudah direbut.");
            if (lieutenantIndex < 0 || !lt.IsHired(lieutenantIndex))
                return Fail("Butuh letnan yang sudah direkrut untuk " +
                            "memimpin regu serbu.");
            int cost = kind == StrikeMissionKind.Assault
                ? AssaultCost : SabotageCost;
            if (!eco.TrySpendCleanCash(cost))
                return Fail("CleanCash kurang untuk misi ($" + cost + ").");
            TotalDiplomacySpent += cost;

            // Menyerang membatalkan perjanjian yang sedang jalan.
            bool brokeDeal = r.state == RivalRelationState.Truce ||
                             r.state == RivalRelationState.Pact;
            if (brokeDeal)
            {
                r.state = RivalRelationState.Hostile;
                r.secondsLeft = 0f;
            }
            r.relation = Mathf.Clamp(r.relation -
                (kind == StrikeMissionKind.Assault ? 50f : 35f),
                -100f, 100f);

            // Regu berangkat dari bangunan pemain terdekat ke markas
            // (tanpa bangunan: dari tepi Valle Inicial).
            Vector3 home = new Vector3(-100f, 0f, -40f);
            float best = float.MaxValue;
            foreach (var b in eco.Buildings)
            {
                if (b == null || !b.IsPlaced) continue;
                float d = Vector3.Distance(b.transform.position,
                                           r.hqPosition);
                if (d < best) { best = d; home = b.transform.position; }
            }
            home.y = 0f;

            _squad = BuildSquad(lt, lieutenantIndex);
            _squad.target = r;
            _squad.kind = kind;
            _squad.lieutenantIndex = lieutenantIndex;
            _squad.power = SquadPower(lieutenantIndex);
            _squad.homePoint = home;
            _squad.battlePoint = r.hqPosition + new Vector3(0f, 0f, -17f);
            _squad.root.transform.position = home;
            FaceToward(_squad.root.transform, _squad.battlePoint, 1f);

            if (kind == StrikeMissionKind.Assault) AssaultsLaunched++;
            SetMessage("Regu " +
                       LieutenantSystem.Definitions[lieutenantIndex].name +
                       " berangkat " +
                       (kind == StrikeMissionKind.Assault
                           ? "MENYERBU" : "MENYABOTASE") +
                       " markas " + r.cartelName +
                       (brokeDeal ? " (perjanjian dibatalkan!)" : "") + ".");
            Debug.Log("STRIKE_DISPATCH kind=" + kind +
                      " rival=" + r.cartelName +
                      " lieutenant=" +
                      LieutenantSystem.Definitions[lieutenantIndex].name +
                      " power=" + _squad.power.ToString("F0") +
                      " strength=" + r.strength +
                      " cost=" + cost + " brokeDeal=" + brokeDeal);
            AfterChange(r);
            return true;
        }

        bool Fail(string message)
        {
            SetMessage(message);
            OnDiplomacyChanged?.Invoke();
            return false;
        }

        void AfterChange(RivalCartel r)
        {
            RefreshCompoundVisual(r);
            SyncSuppression();
            OnDiplomacyChanged?.Invoke();
        }

        /// <summary>
        /// Serangan SUV Tahap 13 berhenti hanya bila semua rival
        /// damai/direbut; raid polisi tidak terpengaruh.
        /// </summary>
        void SyncSuppression()
        {
            var rival = RivalCartelManager.Instance;
            if (rival != null)
                rival.DiplomacySuppressesAttacks = AllPacified;
        }

        // --------------------------------------------------------- tick
        /// <summary>Majukan diplomasi/misi (perekam memanggil manual).</summary>
        public void Tick(float dt)
        {
            if (dt <= 0f) return;
            if (MessageSecondsLeft > 0f) MessageSecondsLeft -= dt;
            TickRivals(dt);
            TickSquad(dt);
            TickFx(dt);
            // Label markas selalu menghadap kamera.
            var cam = UnityEngine.Camera.main;
            if (cam != null)
                foreach (var r in _rivals)
                    if (r.label != null)
                        r.label.transform.rotation = cam.transform.rotation;
            if (_squad != null && _squad.label != null && cam != null)
                _squad.label.transform.rotation = cam.transform.rotation;
        }

        void TickRivals(float dt)
        {
            var eco = EconomyAndHeatManager.Instance;
            foreach (var r in _rivals)
            {
                switch (r.state)
                {
                    case RivalRelationState.Truce:
                    case RivalRelationState.Pact:
                        r.secondsLeft -= dt;
                        if (r.state == RivalRelationState.Pact && eco != null)
                        {
                            r.incomeTimer += dt;
                            if (r.incomeTimer >= PactIncomeIntervalSeconds)
                            {
                                r.incomeTimer -= PactIncomeIntervalSeconds;
                                int amount = PactIncomeAmount(r);
                                eco.AddDirtyCash(amount);
                                TotalPactIncome += amount;
                                SetMessage("Bagi hasil pakta " +
                                           r.cartelName + ": DirtyCash +$" +
                                           amount + ".");
                                Debug.Log("PACT_INCOME rival=" +
                                          r.cartelName + " amount=" + amount +
                                          " total=" + TotalPactIncome);
                                OnDiplomacyChanged?.Invoke();
                            }
                        }
                        if (r.secondsLeft <= 0f)
                        {
                            bool wasPact =
                                r.state == RivalRelationState.Pact;
                            r.state = RivalRelationState.Hostile;
                            r.secondsLeft = 0f;
                            r.relation = Mathf.Clamp(r.relation - 10f,
                                                     -100f, 100f);
                            SetMessage((wasPact ? "Pakta" : "Gencatan") +
                                       " dengan " + r.cartelName +
                                       " BERAKHIR — bermusuhan lagi!");
                            Debug.Log("DIPLOMACY_EXPIRED rival=" +
                                      r.cartelName + " wasPact=" + wasPact);
                            AfterChange(r);
                        }
                        break;
                    case RivalRelationState.Captured:
                        if (eco != null)
                        {
                            r.incomeTimer += dt;
                            if (r.incomeTimer >= TributeIntervalSeconds)
                            {
                                r.incomeTimer -= TributeIntervalSeconds;
                                int amount = TributeAmount(r);
                                eco.AddDirtyCash(amount);
                                TotalTribute += amount;
                                SetMessage("Upeti markas " + r.cartelName +
                                           ": DirtyCash +$" + amount + ".");
                                Debug.Log("TRIBUTE rival=" + r.cartelName +
                                          " amount=" + amount +
                                          " total=" + TotalTribute);
                                OnDiplomacyChanged?.Invoke();
                            }
                        }
                        break;
                    default: // Hostile: garnisun pulih perlahan
                        bool underAttack = _squad != null &&
                            _squad.target == r &&
                            _squad.state == SquadState.Fighting;
                        if (!underAttack && r.garrisonHp < r.MaxGarrisonHp)
                            r.garrisonHp = Mathf.Min(r.MaxGarrisonHp,
                                                     r.garrisonHp + dt * 1.5f);
                        break;
                }
                if (r.smoke != null)
                {
                    r.smoke.transform.localPosition += Vector3.up * dt * 0.8f;
                    if (r.smoke.transform.localPosition.y > 16f)
                        r.smoke.transform.localPosition =
                            new Vector3(0f, 7f, 0f);
                }
            }
        }

        void TickSquad(float dt)
        {
            if (_squad == null) return;
            var squad = _squad;
            var r = squad.target;
            switch (squad.state)
            {
                case SquadState.Driving:
                    if (DriveSquad(squad, squad.battlePoint, dt))
                    {
                        if (squad.kind == StrikeMissionKind.Assault)
                        {
                            squad.state = SquadState.Fighting;
                            // Tahap 29: baku tembak di batas kota
                            // netral menjatuhkan opini penduduk.
                            if (TownProsperityManager.Instance != null)
                                TownProsperityManager.Instance
                                    .ReportGunfight(r.hqPosition);
                            SetMessage("BAKU TEMBAK di markas " +
                                       r.cartelName + "!");
                            Debug.Log("STRIKE_FIGHT rival=" + r.cartelName +
                                      " garrison=" +
                                      r.garrisonHp.ToString("F0"));
                        }
                        else
                        {
                            squad.state = SquadState.Planting;
                            squad.plantTimer = 2.5f;
                            SetMessage("Regu menyusup ke gudang " +
                                       r.cartelName + "...");
                        }
                        OnDiplomacyChanged?.Invoke();
                    }
                    break;
                case SquadState.Fighting:
                    FaceToward(squad.root.transform, r.hqPosition, dt * 4f);
                    squad.shotTimer -= dt;
                    // DPS regu dari kekuatan; balasan garnisun dari
                    // selisih kekuatan markas vs regu.
                    r.garrisonHp -= squad.power * 0.42f * dt;
                    float incoming = Mathf.Clamp(
                        r.strength - squad.power * 0.55f, 3f, 30f) * 0.35f;
                    squad.hp -= incoming * dt;
                    if (squad.shotTimer <= 0f)
                    {
                        squad.shotTimer = 0.28f;
                        SpawnTracer(
                            squad.root.transform.position +
                                new Vector3(UnityEngine.Random.Range(-2f, 2f),
                                            2.2f, 0f),
                            r.hqPosition + new Vector3(
                                UnityEngine.Random.Range(-6f, 6f), 3f,
                                UnityEngine.Random.Range(-4f, 4f)),
                            new Color(1f, 0.85f, 0.25f));
                        SpawnTracer(
                            r.hqPosition + new Vector3(
                                UnityEngine.Random.Range(-7f, 7f), 4.5f, -6f),
                            squad.root.transform.position +
                                new Vector3(UnityEngine.Random.Range(-2f, 2f),
                                            1.6f, 0f),
                            new Color(1f, 0.30f, 0.12f));
                        RefreshCompoundVisual(r);
                        OnDiplomacyChanged?.Invoke();
                    }
                    if (r.garrisonHp <= 0f) CaptureCompound(squad);
                    else if (squad.hp <= 20f) RetreatSquad(squad);
                    break;
                case SquadState.Planting:
                    squad.plantTimer -= dt;
                    if (squad.plantTimer <= 0f) DetonateSabotage(squad);
                    break;
                case SquadState.Returning:
                    if (DriveSquad(squad, squad.homePoint, dt))
                    {
                        ClearSquad();
                        OnDiplomacyChanged?.Invoke();
                    }
                    break;
            }
            if (_squad != null && _squad.label != null)
                _squad.label.text = "REGU " +
                    LieutenantSystem.Definitions[squad.lieutenantIndex].name
                        .Split(' ')[0].ToUpperInvariant() +
                    "\nHP " + Mathf.CeilToInt(Mathf.Max(0f, squad.hp));
        }

        void CaptureCompound(StrikeSquad squad)
        {
            var r = squad.target;
            var eco = EconomyAndHeatManager.Instance;
            r.garrisonHp = 0f;
            r.state = RivalRelationState.Captured;
            r.secondsLeft = 0f;
            r.incomeTimer = 0f;
            r.relation = 100f;
            CompoundsCaptured++;
            int loot = CaptureLoot(r);
            TotalLootDirtyCash += loot;
            if (eco != null)
            {
                eco.AddDirtyCash(loot);
                eco.AddReputation(10);
                eco.AddHeat(8f); // perang markas menarik perhatian
            }
            SpawnBlast(r.hqPosition + new Vector3(0f, 4f, 0f), 3.2f);
            squad.state = SquadState.Returning;
            SetMessage("MARKAS " + r.cartelName.ToUpperInvariant() +
                       " DIREBUT! Jarahan DirtyCash +$" +
                       loot.ToString("N0") + ", reputasi +10, upeti $" +
                       TributeAmount(r) + " tiap " +
                       (int)TributeIntervalSeconds + " dtk.");
            Debug.Log("COMPOUND_CAPTURED rival=" + r.cartelName +
                      " loot=" + loot + " squadHp=" +
                      squad.hp.ToString("F0") +
                      " captured=" + CompoundsCaptured +
                      " allPacified=" + AllPacified);
            AfterChange(r);
        }

        void RetreatSquad(StrikeSquad squad)
        {
            var r = squad.target;
            // Serbuan gagal tetap mengikis kekuatan rival.
            r.strength = Mathf.Max(20, r.strength - 10);
            r.garrisonHp = Mathf.Min(r.garrisonHp, r.MaxGarrisonHp);
            squad.state = SquadState.Returning;
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null) eco.AddHeat(5f);
            SetMessage("Regu MUNDUR dari markas " + r.cartelName +
                       " — kekuatan rival terkikis jadi " + r.strength +
                       ". Perkuat regu (Enforcer/penjaga) lalu coba lagi.");
            Debug.Log("STRIKE_RETREAT rival=" + r.cartelName +
                      " strength=" + r.strength + " squadHp=" +
                      squad.hp.ToString("F0"));
            AfterChange(r);
        }

        void DetonateSabotage(StrikeSquad squad)
        {
            var r = squad.target;
            var eco = EconomyAndHeatManager.Instance;
            SpawnBlast(r.hqPosition + new Vector3(5f, 3f, 2f), 4.5f);
            int before = r.strength;
            r.strength = Mathf.Max(20, r.strength - 25);
            r.garrisonHp = Mathf.Min(r.garrisonHp, r.MaxGarrisonHp);
            r.sabotages++;
            SabotagesDone++;
            int loot = 800;
            TotalLootDirtyCash += loot;
            if (eco != null)
            {
                eco.AddDirtyCash(loot);
                eco.AddHeat(6f);
            }
            squad.state = SquadState.Returning;
            SetMessage("SABOTASE " + r.cartelName +
                       " berhasil! Kekuatan " + before + " -> " +
                       r.strength + ", jarahan DirtyCash +$" + loot +
                       ", Heat +6.");
            Debug.Log("SABOTAGE_DONE rival=" + r.cartelName +
                      " strength=" + before + "->" + r.strength +
                      " loot=" + loot);
            AfterChange(r);
        }

        bool DriveSquad(StrikeSquad squad, Vector3 point, float dt)
        {
            var tr = squad.root.transform;
            Vector3 to = point - tr.position;
            to.y = 0f;
            float dist = to.magnitude;
            if (dist < 1.2f) return true;
            FaceToward(tr, point, dt * 3f);
            float step = Mathf.Min(dist, SquadSpeed * dt);
            tr.position += to.normalized * step;
            if (squad.wheels != null)
                foreach (var w in squad.wheels)
                    if (w != null) w.Rotate(Vector3.right, step * 95f,
                                            Space.Self);
            return dist - step < 1.2f;
        }

        void ClearSquad()
        {
            if (_squad != null && _squad.root != null)
                DestroyObj(_squad.root);
            _squad = null;
        }

        // --------------------------------------------------- save/load
        public List<DiplomacyRivalData> ExportRivals()
        {
            var list = new List<DiplomacyRivalData>();
            foreach (var r in _rivals)
                list.Add(new DiplomacyRivalData
                {
                    state = (int)r.state,
                    relation = r.relation,
                    secondsLeft = r.secondsLeft,
                    strength = r.strength,
                    garrisonHp = r.garrisonHp,
                    sabotages = r.sabotages,
                    incomeTimer = r.incomeTimer,
                });
            return list;
        }

        /// <summary>Pulihkan keadaan rival + statistik dari save JSON.</summary>
        public void RestoreState(List<DiplomacyRivalData> data,
                                 int truces, int pacts, int assaults,
                                 int sabotages, int captured, int loot,
                                 int pactIncome, int tribute, int spent)
        {
            Init();
            ClearSquad(); // misi berjalan tidak disimpan
            if (data != null)
                for (int i = 0; i < _rivals.Count && i < data.Count; i++)
                {
                    var r = _rivals[i];
                    var d = data[i];
                    if (d == null) continue;
                    r.state = (RivalRelationState)Mathf.Clamp(d.state, 0, 3);
                    r.relation = Mathf.Clamp(d.relation, -100f, 100f);
                    r.secondsLeft = Mathf.Max(0f, d.secondsLeft);
                    r.strength = Mathf.Clamp(d.strength, 20, 200);
                    r.garrisonHp = r.state == RivalRelationState.Captured
                        ? 0f : Mathf.Clamp(d.garrisonHp, 0f, r.MaxGarrisonHp);
                    r.sabotages = Mathf.Max(0, d.sabotages);
                    r.incomeTimer = Mathf.Max(0f, d.incomeTimer);
                    RefreshCompoundVisual(r);
                }
            TrucesSigned = truces;
            PactsSigned = pacts;
            AssaultsLaunched = assaults;
            SabotagesDone = sabotages;
            CompoundsCaptured = captured;
            TotalLootDirtyCash = loot;
            TotalPactIncome = pactIncome;
            TotalTribute = tribute;
            TotalDiplomacySpent = spent;
            SyncSuppression();
            Debug.Log("DIPLOMACY_RESTORED captured=" + CapturedCount +
                      " truces=" + TrucesSigned + " pacts=" + PactsSigned +
                      " allPacified=" + AllPacified);
            OnDiplomacyChanged?.Invoke();
        }

        // ------------------------------------------------------ visual
        void RefreshCompoundVisual(RivalCartel r)
        {
            if (r.root == null) return;
            var bannerMat = r.state == RivalRelationState.Captured
                ? Mat(new Color(0.08f, 0.55f, 0.52f)) // warna pemain
                : Mat(r.color);
            if (r.banner != null) r.banner.sharedMaterial = bannerMat;
            if (r.bannerSign != null) r.bannerSign.sharedMaterial = bannerMat;
            if (r.guardsRoot != null)
                r.guardsRoot.SetActive(
                    r.state != RivalRelationState.Captured);
            if (r.label != null)
                r.label.text = "MARKAS " + r.cartelName.ToUpperInvariant() +
                    "\n" + r.StateText +
                    (r.state == RivalRelationState.Captured
                        ? "" : "  Kuat " + r.strength + "  HP " +
                               Mathf.CeilToInt(Mathf.Max(0f, r.garrisonHp)));
            if (r.smoke != null)
                r.smoke.SetActive(
                    r.state == RivalRelationState.Captured ||
                    (_squad != null && _squad.target == r &&
                     _squad.state == SquadState.Fighting));
        }

        void BuildCompound(RivalCartel r)
        {
            var root = new GameObject("MarkasRival_" + r.cartelName);
            root.transform.position = r.hqPosition;
            r.root = root;
            var t = root.transform;
            var wall = Mat(new Color(0.62f, 0.50f, 0.38f));
            var stucco = Mat(new Color(0.88f, 0.76f, 0.58f));
            var roof = Mat(new Color(0.62f, 0.26f, 0.16f));
            var dark = Mat(new Color(0.10f, 0.10f, 0.12f));
            var accent = Mat(r.color);

            // Pad tanah + tembok keliling dengan gerbang selatan.
            Prim(PrimitiveType.Cube, t, Mat(new Color(0.58f, 0.46f, 0.32f)),
                 new Vector3(0f, 0.08f, 0f), new Vector3(24f, 0.16f, 20f));
            Prim(PrimitiveType.Cube, t, wall, new Vector3(0f, 1.6f, 9.6f),
                 new Vector3(24f, 3.2f, 0.8f));                    // utara
            Prim(PrimitiveType.Cube, t, wall, new Vector3(-11.6f, 1.6f, 0f),
                 new Vector3(0.8f, 3.2f, 20f));                    // barat
            Prim(PrimitiveType.Cube, t, wall, new Vector3(11.6f, 1.6f, 0f),
                 new Vector3(0.8f, 3.2f, 20f));                    // timur
            Prim(PrimitiveType.Cube, t, wall, new Vector3(-7.5f, 1.6f, -9.6f),
                 new Vector3(9f, 3.2f, 0.8f));                     // selatan kiri
            Prim(PrimitiveType.Cube, t, wall, new Vector3(7.5f, 1.6f, -9.6f),
                 new Vector3(9f, 3.2f, 0.8f));                     // selatan kanan
            // Gerbang besi + papan nama kartel di atasnya.
            Prim(PrimitiveType.Cube, t, dark, new Vector3(0f, 1.5f, -9.6f),
                 new Vector3(5.6f, 3f, 0.3f));
            var sign = Prim(PrimitiveType.Cube, t, accent,
                            new Vector3(0f, 4.1f, -9.6f),
                            new Vector3(9f, 1.3f, 0.4f));
            sign.name = "PapanMarkas";
            r.bannerSign = sign.GetComponent<Renderer>();

            // Hacienda utama 2 lantai + atap + jendela menyala.
            Prim(PrimitiveType.Cube, t, stucco, new Vector3(-2f, 2.6f, 3.5f),
                 new Vector3(11f, 5.2f, 7f));
            Prim(PrimitiveType.Cube, t, roof, new Vector3(-2f, 5.7f, 3.5f),
                 new Vector3(12f, 1f, 8f));
            Prim(PrimitiveType.Cube, t, stucco, new Vector3(-2f, 6.9f, 3.5f),
                 new Vector3(6f, 1.6f, 4.5f));
            Prim(PrimitiveType.Cube, t, roof, new Vector3(-2f, 8f, 3.5f),
                 new Vector3(7f, 0.7f, 5.5f));
            var window = MatEmissive(new Color(1f, 0.72f, 0.35f));
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cube, t, window,
                     new Vector3(-6f + i * 2.7f, 3.4f, -0.05f),
                     new Vector3(1.2f, 1.4f, 0.15f));
            Prim(PrimitiveType.Cube, t, dark, new Vector3(-2f, 1.6f, -0.05f),
                 new Vector3(1.8f, 3.2f, 0.2f));                  // pintu

            // Menara jaga 2 sudut depan + atap + lampu sorot.
            foreach (float sx in new[] { -10.5f, 10.5f })
            {
                Prim(PrimitiveType.Cube, t, wall,
                     new Vector3(sx, 3.4f, -8.5f),
                     new Vector3(2.6f, 6.8f, 2.6f));
                Prim(PrimitiveType.Cube, t, roof,
                     new Vector3(sx, 7.3f, -8.5f),
                     new Vector3(3.4f, 0.8f, 3.4f));
                Prim(PrimitiveType.Cube, t, dark,
                     new Vector3(sx, 5.9f, -9.85f),
                     new Vector3(1.8f, 1.1f, 0.15f));
                Prim(PrimitiveType.Sphere, t,
                     MatEmissive(new Color(1f, 0.9f, 0.6f)),
                     new Vector3(sx, 6.9f, -9.9f), Vector3.one * 0.55f);
            }

            // Tiang bendera kartel di halaman + bendera warna rival.
            Prim(PrimitiveType.Cylinder, t, Mat(new Color(0.55f, 0.58f, 0.62f)),
                 new Vector3(6.5f, 4.5f, -3f), new Vector3(0.18f, 9f, 0.18f));
            var flag = Prim(PrimitiveType.Cube, t, accent,
                            new Vector3(8.1f, 8.2f, -3f),
                            new Vector3(3.2f, 1.7f, 0.12f));
            flag.name = "BenderaRival";
            r.banner = flag.GetComponent<Renderer>();

            // Gudang samping + peti + drum + SUV parkir warna rival.
            Prim(PrimitiveType.Cube, t, Mat(new Color(0.45f, 0.48f, 0.50f)),
                 new Vector3(7.5f, 1.8f, 5.5f), new Vector3(6f, 3.6f, 5f));
            Prim(PrimitiveType.Cube, t, roof, new Vector3(7.5f, 3.9f, 5.5f),
                 new Vector3(6.6f, 0.6f, 5.6f));
            for (int i = 0; i < 5; i++)
                Prim(PrimitiveType.Cube, t, Mat(new Color(0.48f, 0.34f, 0.20f)),
                     new Vector3(-8.5f + (i % 3) * 1.5f,
                                 0.65f + (i / 3) * 1.3f, -5.5f),
                     Vector3.one * 1.3f);
            for (int i = 0; i < 4; i++)
                Prim(PrimitiveType.Cylinder, t, accent,
                     new Vector3(9.8f, 0.8f, -5f + i * 1.6f),
                     new Vector3(1.1f, 1.6f, 1.1f));
            BuildParkedSuv(t, new Vector3(3.5f, 0f, -5.5f), 18f, r.color);
            BuildParkedSuv(t, new Vector3(-5.5f, 0f, -5.8f), -12f, r.color);

            // Penjaga rival (hilang saat markas direbut).
            var guards = new GameObject("PenjagaRival");
            guards.transform.SetParent(t, false);
            r.guardsRoot = guards;
            BuildFigure(guards.transform, new Vector3(-2.2f, 0f, -8.2f), r.color);
            BuildFigure(guards.transform, new Vector3(2.2f, 0f, -8.2f), r.color);
            BuildFigure(guards.transform, new Vector3(6.5f, 0f, -0.5f), r.color);

            // Asap (perang/direbut) + label status melayang.
            var smoke = Prim(PrimitiveType.Sphere, t,
                MatTransparent(new Color(0.32f, 0.32f, 0.34f, 0.20f)),
                new Vector3(0f, 9f, 2f), new Vector3(4.5f, 2f, 4.5f));
            smoke.name = "AsapMarkas";
            smoke.SetActive(false);
            r.smoke = smoke;

            var labelGo = new GameObject("LabelMarkas");
            labelGo.transform.SetParent(t, false);
            labelGo.transform.localPosition = new Vector3(0f, 12.5f, 0f);
            var label = labelGo.AddComponent<TextMesh>();
            label.fontSize = 64;
            label.characterSize = 0.16f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontStyle = FontStyle.Bold;
            label.color = new Color(1f, 0.55f, 0.45f);
            r.label = label;
            RefreshCompoundVisual(r);
        }

        static void BuildParkedSuv(Transform parent, Vector3 pos, float yaw,
                                   Color color)
        {
            var root = new GameObject("SuvParkirRival");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            root.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            var t = root.transform;
            Prim(PrimitiveType.Cube, t, Mat(color * 0.55f),
                 new Vector3(0f, 1f, 0f), new Vector3(2.7f, 1.15f, 5.4f));
            Prim(PrimitiveType.Cube, t, Mat(new Color(0.10f, 0.16f, 0.22f)),
                 new Vector3(0f, 1.95f, -0.35f), new Vector3(2.4f, 0.95f, 3f));
            foreach (float sx in new[] { -1.35f, 1.35f })
            foreach (float sz in new[] { -1.75f, 1.75f })
            {
                var w = Prim(PrimitiveType.Cylinder, t,
                             Mat(new Color(0.08f, 0.08f, 0.10f)),
                             new Vector3(sx, 0.58f, sz),
                             new Vector3(1.16f, 0.42f, 1.16f));
                w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
        }

        static void BuildFigure(Transform parent, Vector3 pos, Color uniform)
        {
            var root = new GameObject("SosokPenjaga");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = pos;
            root.transform.localScale = Vector3.one * 1.3f;
            var t = root.transform;
            Prim(PrimitiveType.Capsule, t, Mat(uniform * 0.6f),
                 new Vector3(0f, 1.05f, 0f), new Vector3(0.68f, 0.78f, 0.68f));
            Prim(PrimitiveType.Sphere, t, Mat(new Color(0.72f, 0.50f, 0.36f)),
                 new Vector3(0f, 2.02f, 0f), Vector3.one * 0.56f);
            Prim(PrimitiveType.Cube, t, Mat(uniform),
                 new Vector3(0f, 2.28f, 0f), new Vector3(0.6f, 0.22f, 0.6f));
            Prim(PrimitiveType.Cube, t, Mat(new Color(0.08f, 0.08f, 0.10f)),
                 new Vector3(0.22f, 1.45f, -0.55f),
                 new Vector3(0.11f, 0.16f, 1.25f)); // senapan ke gerbang
        }

        StrikeSquad BuildSquad(LieutenantSystem lt, int lieutenantIndex)
        {
            var root = new GameObject("ReguSerbu");
            root.transform.localScale = Vector3.one * 1.35f;
            var t = root.transform;
            var wheels = new List<Transform>();
            var teal = new Color(0.08f, 0.55f, 0.52f);
            // Konvoi 2 SUV pemain: depan + belakang menyamping.
            foreach (var offset in new[]
                     { Vector3.zero, new Vector3(3.4f, 0f, -6f) })
            {
                var suv = new GameObject("SuvRegu");
                suv.transform.SetParent(t, false);
                suv.transform.localPosition = offset;
                var st = suv.transform;
                Prim(PrimitiveType.Cube, st, Mat(teal),
                     new Vector3(0f, 1f, 0f), new Vector3(2.7f, 1.15f, 5.4f));
                Prim(PrimitiveType.Cube, st,
                     Mat(new Color(0.10f, 0.16f, 0.22f)),
                     new Vector3(0f, 1.95f, -0.35f),
                     new Vector3(2.4f, 0.95f, 3f));
                Prim(PrimitiveType.Cube, st,
                     Mat(new Color(0.95f, 0.72f, 0.12f)),
                     new Vector3(0f, 2.5f, -0.35f),
                     new Vector3(2.5f, 0.16f, 3.1f));
                Prim(PrimitiveType.Cube, st,
                     MatEmissive(new Color(1f, 0.92f, 0.6f)),
                     new Vector3(-0.85f, 1.15f, 2.72f),
                     new Vector3(0.55f, 0.3f, 0.08f));
                Prim(PrimitiveType.Cube, st,
                     MatEmissive(new Color(1f, 0.92f, 0.6f)),
                     new Vector3(0.85f, 1.15f, 2.72f),
                     new Vector3(0.55f, 0.3f, 0.08f));
                foreach (float sx in new[] { -1.35f, 1.35f })
                foreach (float sz in new[] { -1.75f, 1.75f })
                {
                    var w = Prim(PrimitiveType.Cylinder, st,
                                 Mat(new Color(0.08f, 0.08f, 0.10f)),
                                 new Vector3(sx, 0.58f, sz),
                                 new Vector3(1.16f, 0.42f, 1.16f));
                    w.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    wheels.Add(w.transform);
                }
                // Sicario regu di atap belakang.
                BuildFigure(st, new Vector3(0f, 2.45f, -1.6f), teal);
            }
            var labelGo = new GameObject("LabelRegu");
            labelGo.transform.SetParent(t, false);
            labelGo.transform.localPosition = new Vector3(0f, 6.4f, 0f);
            var label = labelGo.AddComponent<TextMesh>();
            label.fontSize = 64;
            label.characterSize = 0.09f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontStyle = FontStyle.Bold;
            label.color = new Color(0.45f, 1f, 0.92f);
            label.text = "REGU SERBU";
            return new StrikeSquad
            {
                root = root,
                wheels = wheels.ToArray(),
                label = label,
            };
        }

        // ---------------------------------------------------------- fx
        void SpawnTracer(Vector3 from, Vector3 to, Color color)
        {
            float len = Vector3.Distance(from, to);
            if (len < 0.5f) return;
            var pool = ObjectPoolManager.Instance;
            if (pool != null)
            {
                pool.SpawnTracer(from, to, color, 0.08f, 0.09f, 5f);
                return;
            }
            var go = Prim(PrimitiveType.Cube, null, MatEmissive(color),
                          (from + to) * 0.5f, new Vector3(0.08f, 0.08f, len));
            go.name = "TracerTurfWar";
            go.transform.LookAt(to);
            _fx.Add((go, 0.09f, Vector3.zero));
        }

        void SpawnBlast(Vector3 at, float size)
        {
            var pool = ObjectPoolManager.Instance;
            if (pool != null)
            {
                pool.SpawnSpark(at, new Color(1f, 0.55f, 0.10f),
                    size, 0.45f, 2.5f, 5f);
                return;
            }
            var go = Prim(PrimitiveType.Sphere, null,
                          MatEmissive(new Color(1f, 0.55f, 0.10f)), at,
                          Vector3.one * size);
            go.name = "LedakanTurfWar";
            _fx.Add((go, 0.45f, Vector3.up * 2.5f));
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
                    fx.go.transform.localScale *= 1f + dt * 5f;
                }
                if (fx.ttl <= 0f)
                {
                    if (fx.go != null) DestroyObj(fx.go);
                    _fx.RemoveAt(i);
                }
                else _fx[i] = fx;
            }
        }

        // ---------------------------------------------------------- util
        void SetMessage(string message)
        {
            LastMessage = message;
            MessageSecondsLeft = 5f;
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

        static readonly Dictionary<string, Material> _matCache =
            new Dictionary<string, Material>();

        static Material Mat(Color color) => CachedMat(color, false, false);
        static Material MatEmissive(Color color) => CachedMat(color, true, false);
        static Material MatTransparent(Color color) =>
            CachedMat(color, false, true);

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
                m.renderQueue =
                    (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            _matCache[key] = m;
            return m;
        }

        static GameObject Prim(PrimitiveType type, Transform parent,
                               Material material, Vector3 localPos,
                               Vector3 scale)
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
