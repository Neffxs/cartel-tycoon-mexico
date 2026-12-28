using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace GameTycoon.Core
{
    /// <summary>Jenis misi harian Tahap 44.</summary>
    public enum DailyQuestKind
    {
        Deliveries = 0,    // selesaikan pengiriman kurir
        LaunderCash = 1,   // cuci DirtyCash ($)
        BribeOfficials = 2 // suap pejabat (kali)
    }

    /// <summary>
    /// Tahap 44: Misi Harian &amp; Hadiah Login Beruntun
    /// (Daily Quests). Sistem misi lama (kampanye cerita,
    /// kontrak dinamis, teror) TIDAK diubah; manager ini
    /// hanya mendengarkan kejadian nyata mereka:
    /// - Pengiriman selesai: CourierVehicle.DoDropoff
    ///   (muatan benar-benar diterima tujuan).
    /// - Laundering: EconomyAndHeatManager.LaunderMoney /
    ///   ConvertVaultCash (DirtyCash yang benar-benar dicuci).
    /// - Suap pejabat: RivalCartelManager.TryBribe berhasil.
    ///
    /// Aturan tanggal (tanggal LOKAL perangkat):
    /// - Tiap hari kalender baru dibuat 3 misi segar
    ///   (pengiriman, laundering, suap) dengan target &
    ///   hadiah yang berputar deterministik dari tanggal,
    ///   progres/klaim direset.
    /// - Login hari berurutan menaikkan streak; bolong
    ///   sehari streak kembali 1. Hadiah login harian
    ///   CleanCash naik mengikuti hari streak (siklus 7
    ///   hari: $500..$5.000), diklaim sekali per hari.
    /// - Tanggal perangkat mundur tidak membuat misi/
    ///   hadiah baru (anti manipulasi jam).
    /// - Hadiah misi: CleanCash nyata, atau XP letnan
    ///   nyata (Capo bila ada, selain itu letnan rekrutan
    ///   pertama; bila belum ada letnan, XP ditukar
    ///   CleanCash $20/XP agar tidak hilang).
    /// Keadaan ikut save JSON SaveLoadManager; save lama
    /// tanpa field ini mulai streak hari ini.
    /// </summary>
    public class DailyQuestManager : MonoBehaviour
    {
        public static DailyQuestManager Instance { get; private set; }

        public const int QuestsPerDay = 3;
        /// <summary>Hadiah login per hari streak (siklus 7).</summary>
        public static readonly int[] LoginRewards =
            { 500, 750, 1000, 1500, 2000, 3000, 5000 };
        public const int XpFallbackCashPerXp = 20;

        [Serializable]
        public class QuestState
        {
            public int kind;
            public int target;
            public int progress;
            public int rewardCash; // >0 = hadiah CleanCash
            public int rewardXp;   // >0 = hadiah XP letnan
            public bool claimed;
            public bool IsComplete => progress >= target;
            public bool CanClaim => IsComplete && !claimed;
        }

        readonly List<QuestState> _quests = new List<QuestState>();
        public IReadOnlyList<QuestState> Quests => _quests;

        /// <summary>Tanggal lokal misi berjalan (yyyy-MM-dd).</summary>
        public string QuestDate { get; private set; } = "";
        /// <summary>Tanggal login terakhir tercatat.</summary>
        public string LastLoginDate { get; private set; } = "";
        public int LoginStreak { get; private set; }
        public int BestStreak { get; private set; }
        public bool LoginRewardClaimed { get; private set; }
        public int LoginRewardToday => LoginStreak <= 0 ? 0
            : LoginRewards[(LoginStreak - 1) % LoginRewards.Length];
        public bool CanClaimLogin =>
            LoginStreak > 0 && !LoginRewardClaimed;
        public int ClaimableQuestCount
        {
            get { int n = 0; foreach (var q in _quests)
                      if (q.CanClaim) n++; return n; }
        }
        public int ClaimableCount =>
            ClaimableQuestCount + (CanClaimLogin ? 1 : 0);

        // Statistik seumur permainan (ikut save JSON).
        public int TotalQuestsClaimed { get; private set; }
        public int TotalLoginRewardsClaimed { get; private set; }
        public int TotalRewardCash { get; private set; }
        public int TotalRewardXp { get; private set; }
        public string LastMessage { get; private set; } = "";

        public event Action OnDailyChanged;

        bool _initialized;

        void Awake() => Init();

        void Start() => CheckDateRollover(DateTime.Now);

        /// <summary>Inisialisasi singleton (perekam manual).</summary>
        public void Init()
        {
            if (Instance == null) Instance = this;
            if (_initialized) return;
            _initialized = true;
            if (_quests.Count == 0)
                CheckDateRollover(DateTime.Now);
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            // Ganti hari saat game berjalan: misi segar.
            if (Application.isPlaying)
                CheckDateRollover(DateTime.Now);
        }

        public static string DateKey(DateTime date) =>
            date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

        static bool TryParseKey(string key, out DateTime date) =>
            DateTime.TryParseExact(key, "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None, out date);

        /// <summary>
        /// Periksa pergantian hari terhadap tanggal tertentu
        /// (parameter agar perekam bisa mensimulasikan besok
        /// tanpa mengubah jam sistem). Return true bila hari
        /// baru: 3 misi segar + streak login diperbarui.
        /// </summary>
        public bool CheckDateRollover(DateTime now)
        {
            Init();
            string today = DateKey(now.Date);
            if (QuestDate == today && _quests.Count == QuestsPerDay)
                return false;
            if (TryParseKey(QuestDate, out DateTime stored) &&
                now.Date < stored.Date)
                return false; // jam mundur: tidak ada hadiah baru

            // Streak login: kemarin = beruntun, selain itu 1.
            if (TryParseKey(LastLoginDate, out DateTime last) &&
                (now.Date - last.Date).Days == 1)
                LoginStreak = Mathf.Max(1, LoginStreak) + 1;
            else if (LastLoginDate != today)
                LoginStreak = 1;
            if (LoginStreak < 1) LoginStreak = 1;
            BestStreak = Mathf.Max(BestStreak, LoginStreak);
            LastLoginDate = today;
            LoginRewardClaimed = false;

            GenerateQuests(now.Date);
            QuestDate = today;
            LastMessage = "Misi harian baru " + today +
                          " — login beruntun hari ke-" +
                          LoginStreak + "!";
            Debug.Log("DAILY_QUEST_BARU tanggal=" + today +
                      " streak=" + LoginStreak +
                      " hadiahLogin=$" + LoginRewardToday +
                      " misi=" + DescribeQuests());
            OnDailyChanged?.Invoke();
            return true;
        }

        // Target & hadiah berputar deterministik dari tanggal:
        // hari yang sama selalu misi yang sama (anti reroll).
        void GenerateQuests(DateTime date)
        {
            int seed = date.Year * 372 + date.Month * 31 + date.Day;
            _quests.Clear();
            int deliveries = 5 + seed % 6;          // 5..10
            int launder = 5000 + (seed / 6 % 5) * 2500; // $5rb..15rb
            int bribes = 1 + seed / 30 % 2;         // 1..2
            // Hadiah berputar: selalu ada CleanCash & XP.
            bool xpFirst = seed % 2 == 0;
            _quests.Add(new QuestState
            {
                kind = (int)DailyQuestKind.Deliveries,
                target = deliveries,
                rewardCash = xpFirst ? 0 : 1200 + deliveries * 150,
                rewardXp = xpFirst ? 40 + deliveries * 5 : 0
            });
            _quests.Add(new QuestState
            {
                kind = (int)DailyQuestKind.LaunderCash,
                target = launder,
                rewardCash = xpFirst ? launder / 5 : 0,
                rewardXp = xpFirst ? 0 : 60 + launder / 250
            });
            _quests.Add(new QuestState
            {
                kind = (int)DailyQuestKind.BribeOfficials,
                target = bribes,
                rewardCash = 2000 + bribes * 1000,
                rewardXp = 0
            });
        }

        public string DescribeQuests()
        {
            var parts = new List<string>();
            foreach (var q in _quests)
                parts.Add(TitleOf(q) + " " + q.progress + "/" +
                          q.target + " (" + RewardText(q) + ")");
            return string.Join("; ", parts);
        }

        public static string TitleOf(QuestState q) =>
            (DailyQuestKind)q.kind == DailyQuestKind.Deliveries
                ? "Selesaikan " + q.target + " pengiriman" :
            (DailyQuestKind)q.kind == DailyQuestKind.LaunderCash
                ? "Cuci $" + q.target.ToString("N0") + " uang kotor" :
                  "Suap " + q.target + " pejabat";

        public static string RewardText(QuestState q) =>
            q.rewardCash > 0
                ? "$" + q.rewardCash.ToString("N0") + " CleanCash"
                : q.rewardXp + " XP letnan";

        // ------------------------------------------ progres nyata
        void AddProgress(DailyQuestKind kind, int amount)
        {
            if (amount <= 0) return;
            CheckDateRollover(DateTime.Now);
            foreach (var q in _quests)
            {
                if (q.kind != (int)kind || q.claimed) continue;
                int before = q.progress;
                q.progress = Mathf.Min(q.target, q.progress + amount);
                if (q.progress == before) continue;
                if (q.IsComplete && before < q.target)
                {
                    LastMessage = "Misi selesai: " + TitleOf(q) +
                                  " — klaim " + RewardText(q) + "!";
                    Debug.Log("DAILY_QUEST_SELESAI " + LastMessage);
                }
                OnDailyChanged?.Invoke();
            }
        }

        /// <summary>Kurir menyelesaikan satu pengiriman nyata.</summary>
        public void NotifyDeliveryCompleted(int trips = 1) =>
            AddProgress(DailyQuestKind.Deliveries, trips);

        /// <summary>DirtyCash $ benar-benar dicuci.</summary>
        public void NotifyLaundered(int dirtyAmount) =>
            AddProgress(DailyQuestKind.LaunderCash, dirtyAmount);

        /// <summary>Pejabat berhasil disuap.</summary>
        public void NotifyBribeOfficial() =>
            AddProgress(DailyQuestKind.BribeOfficials, 1);

        // ------------------------------------------ klaim hadiah
        /// <summary>
        /// Klaim hadiah misi indeks ini. Return teks hadiah
        /// yang benar-benar diterima ("" = belum bisa).
        /// </summary>
        public string ClaimQuest(int index)
        {
            if (index < 0 || index >= _quests.Count) return "";
            var q = _quests[index];
            if (!q.CanClaim) return "";
            q.claimed = true;
            TotalQuestsClaimed++;
            string granted = GrantReward(q.rewardCash, q.rewardXp,
                                         "misi harian");
            LastMessage = "Hadiah misi diklaim: " + granted;
            Debug.Log("DAILY_QUEST_KLAIM misi=\"" + TitleOf(q) +
                      "\" hadiah=" + granted +
                      " totalKlaim=" + TotalQuestsClaimed);
            OnDailyChanged?.Invoke();
            return granted;
        }

        /// <summary>Klaim hadiah login hari ini ($, 0 = gagal).</summary>
        public int ClaimLoginReward()
        {
            if (!CanClaimLogin) return 0;
            int amount = LoginRewardToday;
            LoginRewardClaimed = true;
            TotalLoginRewardsClaimed++;
            GrantReward(amount, 0, "login beruntun");
            LastMessage = "Hadiah login hari ke-" + LoginStreak +
                          " diklaim: $" + amount.ToString("N0");
            Debug.Log("DAILY_LOGIN_KLAIM streak=" + LoginStreak +
                      " hadiah=$" + amount +
                      " totalKlaim=" + TotalLoginRewardsClaimed);
            OnDailyChanged?.Invoke();
            return amount;
        }

        string GrantReward(int cash, int xp, string reason)
        {
            var eco = EconomyAndHeatManager.Instance;
            var parts = new List<string>();
            if (cash > 0 && eco != null)
            {
                eco.AddCleanCash(cash);
                TotalRewardCash += cash;
                parts.Add("$" + cash.ToString("N0") + " CleanCash");
            }
            if (xp > 0)
            {
                var lieutenants = LieutenantSystem.Instance;
                int who = -1;
                if (lieutenants != null)
                {
                    who = lieutenants.CapoIndex;
                    if (who < 0 && lieutenants.HiredCount > 0)
                        who = lieutenants.HiredIndices[0];
                }
                if (who >= 0)
                {
                    lieutenants.GrantExperience(who, xp, reason);
                    TotalRewardXp += xp;
                    parts.Add(xp + " XP untuk " +
                              LieutenantSystem.Definitions[who].name);
                }
                else if (eco != null)
                {
                    // Belum ada letnan: XP ditukar CleanCash.
                    int fallback = xp * XpFallbackCashPerXp;
                    eco.AddCleanCash(fallback);
                    TotalRewardCash += fallback;
                    parts.Add("$" + fallback.ToString("N0") +
                              " CleanCash (pengganti " + xp +
                              " XP, belum ada letnan)");
                }
            }
            return string.Join(" + ", parts);
        }

        // ------------------------------------------ save / reset
        public void RestoreState(string questDate,
                                 List<QuestState> quests,
                                 string lastLoginDate, int streak,
                                 int bestStreak, bool loginClaimed,
                                 int totalQuests, int totalLogins,
                                 int totalCash, int totalXp)
        {
            Init();
            QuestDate = questDate ?? "";
            _quests.Clear();
            if (quests != null)
                foreach (var q in quests)
                    if (q != null) _quests.Add(q);
            LastLoginDate = lastLoginDate ?? "";
            LoginStreak = Mathf.Max(0, streak);
            BestStreak = Mathf.Max(BestStreak, bestStreak);
            LoginRewardClaimed = loginClaimed;
            TotalQuestsClaimed = Mathf.Max(0, totalQuests);
            TotalLoginRewardsClaimed = Mathf.Max(0, totalLogins);
            TotalRewardCash = Mathf.Max(0, totalCash);
            TotalRewardXp = Mathf.Max(0, totalXp);
            // Save dari hari sebelumnya: misi segar + streak.
            CheckDateRollover(DateTime.Now);
            OnDailyChanged?.Invoke();
        }

        /// <summary>Game baru: streak hari 1, misi hari ini.</summary>
        public void ResetDailyQuests()
        {
            Init();
            QuestDate = "";
            LastLoginDate = "";
            LoginStreak = 0;
            BestStreak = 0;
            LoginRewardClaimed = false;
            TotalQuestsClaimed = 0;
            TotalLoginRewardsClaimed = 0;
            TotalRewardCash = 0;
            TotalRewardXp = 0;
            _quests.Clear();
            CheckDateRollover(DateTime.Now);
        }
    }
}
