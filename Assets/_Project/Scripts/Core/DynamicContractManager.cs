using System;
using UnityEngine;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 20: kontrak ekspor dinamis berwaktu. Secara berkala
    /// pembeli menawarkan kontrak "antar X peti dalam Y menit":
    /// - Tawaran muncul tiap ±90 detik (pertama setelah 45 detik)
    ///   dan kedaluwarsa bila tidak diterima dalam 60 detik.
    /// - Pemain menerima lewat panel KONTRAK; progres dihitung dari
    ///   unit yang benar-benar terjual di Export Dock (ExportDock
    ///   memanggil NotifyExported) selama kontrak aktif.
    /// - Selesai tepat waktu: bonus CleanCash + reputasi kartel naik
    ///   (reputasi memperbesar kontrak berikutnya), skor teror naik
    ///   sedikit karena kiriman besar menarik perhatian negara.
    /// - Gagal (waktu habis): reputasi turun, tanpa bonus.
    /// Keadaan kontrak + statistik disimpan SaveLoadManager ke JSON.
    /// </summary>
    public class DynamicContractManager : MonoBehaviour
    {
        public static DynamicContractManager Instance { get; private set; }

        public const float FirstOfferDelaySeconds = 45f;
        public const float OfferIntervalSeconds = 90f;
        public const float OfferExpirySeconds = 60f;

        static readonly string[] BuyerNames =
        {
            "Pembeli Perbatasan Tijuana",
            "Sindikat Pelabuhan Mazatlan",
            "Jaringan Distribusi Guadalajara",
            "Pembeli Gelap Ciudad Juarez",
            "Konsorsium Ekspor Sonora",
            "Perantara Kartel Teluk",
        };

        public enum ContractState { None, Offered, Active }

        public ContractState State { get; private set; } =
            ContractState.None;
        public string BuyerName { get; private set; } = "";
        /// <summary>Peti (unit ekspor) yang diminta kontrak.</summary>
        public int CratesRequired { get; private set; }
        /// <summary>Peti yang sudah terkirim selama kontrak aktif.</summary>
        public int CratesDelivered { get; private set; }
        /// <summary>Sisa waktu tawaran/kontrak aktif (detik).</summary>
        public float SecondsLeft { get; private set; }
        /// <summary>Batas waktu kontrak saat diterima (detik).</summary>
        public float TimeLimitSeconds { get; private set; }
        public int BonusCleanCash { get; private set; }
        public int BonusReputation { get; private set; }

        public int ContractsOffered { get; private set; }
        public int ContractsCompleted { get; private set; }
        public int ContractsFailed { get; private set; }
        public int TotalBonusEarned { get; private set; }
        public string LastEventText { get; private set; } =
            "Belum ada kontrak. Tawaran pembeli datang berkala.";
        public float SecondsToNextOffer =>
            State == ContractState.None
                ? Mathf.Max(0f, _nextOfferTimer) : 0f;

        /// <summary>Dipicu saat tawaran/progres/hasil kontrak berubah.</summary>
        public event Action OnContractChanged;
        /// <summary>Kontrak selesai (bonus CleanCash, reputasi).</summary>
        public event Action<int, int> OnContractCompleted;
        /// <summary>Kontrak gagal / tawaran kedaluwarsa.</summary>
        public event Action<bool> OnContractFailed; // true = kontrak aktif

        float _nextOfferTimer = FirstOfferDelaySeconds;
        bool _initialized;
        float _uiTimer;

        void Awake() => Init();

        /// <summary>Inisialisasi singleton (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            if (_initialized) return;
            _initialized = true;
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>
        /// Majukan timer tawaran/kontrak. Di game dipanggil Update;
        /// perekam preview memanggil manual (boleh dipercepat).
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            if (State == ContractState.None)
            {
                _nextOfferTimer -= deltaTime;
                if (_nextOfferTimer <= 0f) GenerateOffer();
            }
            else
            {
                SecondsLeft -= deltaTime;
                if (SecondsLeft <= 0f)
                {
                    if (State == ContractState.Offered) ExpireOffer();
                    else FailContract();
                }
                else
                {
                    // Segarkan hitung mundur UI 2x/detik.
                    _uiTimer += deltaTime;
                    if (_uiTimer >= 0.5f)
                    {
                        _uiTimer = 0f;
                        OnContractChanged?.Invoke();
                    }
                }
            }
        }

        /// <summary>
        /// Buat tawaran kontrak baru, diskalakan reputasi kartel:
        /// reputasi tinggi = peti lebih banyak, bonus lebih besar.
        /// </summary>
        public bool GenerateOffer()
        {
            if (State != ContractState.None) return false;
            var eco = EconomyAndHeatManager.Instance;
            int rep = eco != null ? eco.Reputation : 0;
            int crates = Mathf.Clamp(
                UnityEngine.Random.Range(6, 13) + rep / 25, 6, 24);
            float minutes = UnityEngine.Random.Range(3f, 5.01f);
            int bonus = crates * 180 + rep * 4 +
                        UnityEngine.Random.Range(0, 400);
            int repBonus = 5 + crates / 3;
            string buyer = BuyerNames[UnityEngine.Random.Range(
                0, BuyerNames.Length)];
            return ForceOffer(buyer, crates, minutes * 60f, bonus,
                              repBonus);
        }

        /// <summary>
        /// Pasang tawaran kontrak persis (dipakai GenerateOffer dan
        /// perekam preview agar angka deterministik).
        /// </summary>
        public bool ForceOffer(string buyer, int crates, float seconds,
                               int bonusCleanCash, int bonusReputation)
        {
            if (State != ContractState.None || crates <= 0 ||
                seconds <= 0f) return false;
            State = ContractState.Offered;
            BuyerName = string.IsNullOrEmpty(buyer)
                ? BuyerNames[0] : buyer;
            CratesRequired = crates;
            CratesDelivered = 0;
            TimeLimitSeconds = seconds;
            SecondsLeft = OfferExpirySeconds;
            BonusCleanCash = Mathf.Max(0, bonusCleanCash);
            BonusReputation = Mathf.Max(0, bonusReputation);
            ContractsOffered++;
            LastEventText = "TAWARAN KONTRAK: " + BuyerName +
                " minta " + crates + " peti dalam " +
                Mathf.RoundToInt(seconds / 60f) + " menit. Bonus $" +
                BonusCleanCash.ToString("N0") + " + reputasi +" +
                BonusReputation + ".";
            Debug.Log("KONTRAK_TAWARAN pembeli=" + BuyerName +
                      " peti=" + crates +
                      " batasDetik=" + Mathf.RoundToInt(seconds) +
                      " bonus=" + BonusCleanCash +
                      " reputasi=" + BonusReputation);
            OnContractChanged?.Invoke();
            return true;
        }

        /// <summary>Terima tawaran: timer kontrak mulai berjalan.</summary>
        public bool AcceptOffer()
        {
            if (State != ContractState.Offered) return false;
            State = ContractState.Active;
            SecondsLeft = TimeLimitSeconds;
            CratesDelivered = 0;
            LastEventText = "Kontrak DITERIMA: kirim " +
                CratesRequired + " peti ke " + BuyerName + " dalam " +
                Mathf.RoundToInt(TimeLimitSeconds / 60f) + " menit!";
            Debug.Log("KONTRAK_DITERIMA pembeli=" + BuyerName +
                      " peti=" + CratesRequired +
                      " batasDetik=" +
                      Mathf.RoundToInt(TimeLimitSeconds));
            OnContractChanged?.Invoke();
            return true;
        }

        /// <summary>Tolak tawaran (kontrak aktif tidak bisa dibatalkan).</summary>
        public bool DeclineOffer()
        {
            if (State != ContractState.Offered) return false;
            LastEventText = "Tawaran " + BuyerName + " ditolak.";
            Debug.Log("KONTRAK_DITOLAK pembeli=" + BuyerName);
            ClearContract();
            OnContractChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Dipanggil ExportDock tiap unit benar-benar terjual.
        /// Hanya menghitung selama kontrak aktif.
        /// </summary>
        public void NotifyExported(int units)
        {
            if (State != ContractState.Active || units <= 0) return;
            CratesDelivered += units;
            Debug.Log("KONTRAK_PROGRES terkirim=" + CratesDelivered +
                      "/" + CratesRequired + " sisaDetik=" +
                      Mathf.CeilToInt(SecondsLeft));
            if (CratesDelivered >= CratesRequired) CompleteContract();
            else OnContractChanged?.Invoke();
        }

        void CompleteContract()
        {
            var eco = EconomyAndHeatManager.Instance;
            int bonus = BonusCleanCash;
            int rep = BonusReputation;
            ContractsCompleted++;
            TotalBonusEarned += bonus;
            LastEventText = "KONTRAK SELESAI! " + BuyerName +
                " membayar bonus $" + bonus.ToString("N0") +
                " CleanCash, reputasi +" + rep + ".";
            Debug.Log("KONTRAK_SELESAI pembeli=" + BuyerName +
                      " peti=" + CratesDelivered + "/" +
                      CratesRequired + " bonus=" + bonus +
                      " reputasi=+" + rep +
                      " totalSelesai=" + ContractsCompleted);
            ClearContract();
            if (eco != null)
            {
                eco.AddCleanCash(bonus);
                eco.AddReputation(rep);
                // Kiriman besar yang sukses menarik perhatian negara.
                eco.AddTerror(4f);
            }
            OnContractCompleted?.Invoke(bonus, rep);
            OnContractChanged?.Invoke();
        }

        void FailContract()
        {
            ContractsFailed++;
            LastEventText = "KONTRAK GAGAL! Waktu habis (" +
                CratesDelivered + "/" + CratesRequired +
                " peti). " + BuyerName + " kecewa, reputasi -3.";
            Debug.Log("KONTRAK_GAGAL pembeli=" + BuyerName +
                      " terkirim=" + CratesDelivered + "/" +
                      CratesRequired + " totalGagal=" +
                      ContractsFailed);
            ClearContract();
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null) eco.AddReputation(-3);
            OnContractFailed?.Invoke(true);
            OnContractChanged?.Invoke();
        }

        void ExpireOffer()
        {
            LastEventText = "Tawaran " + BuyerName +
                " kedaluwarsa tanpa diterima.";
            Debug.Log("KONTRAK_TAWARAN_KEDALUWARSA pembeli=" +
                      BuyerName);
            ClearContract();
            OnContractFailed?.Invoke(false);
            OnContractChanged?.Invoke();
        }

        void ClearContract()
        {
            State = ContractState.None;
            BuyerName = "";
            CratesRequired = 0;
            CratesDelivered = 0;
            SecondsLeft = 0f;
            TimeLimitSeconds = 0f;
            BonusCleanCash = 0;
            BonusReputation = 0;
            _nextOfferTimer = OfferIntervalSeconds;
        }

        /// <summary>Reset untuk game baru (SaveLoadManager).</summary>
        public void ResetContracts()
        {
            ClearContract();
            _nextOfferTimer = FirstOfferDelaySeconds;
            ContractsOffered = 0;
            ContractsCompleted = 0;
            ContractsFailed = 0;
            TotalBonusEarned = 0;
            LastEventText =
                "Belum ada kontrak. Tawaran pembeli datang berkala.";
            OnContractChanged?.Invoke();
        }

        /// <summary>Pulihkan keadaan kontrak + statistik dari save JSON.</summary>
        public void RestoreState(int state, string buyer, int required,
                                 int delivered, float secondsLeft,
                                 float timeLimit, int bonus, int repBonus,
                                 int offered, int completed, int failed,
                                 int totalBonus)
        {
            ContractsOffered = Mathf.Max(0, offered);
            ContractsCompleted = Mathf.Max(0, completed);
            ContractsFailed = Mathf.Max(0, failed);
            TotalBonusEarned = Mathf.Max(0, totalBonus);
            if (state == (int)ContractState.Offered ||
                state == (int)ContractState.Active)
            {
                State = (ContractState)state;
                BuyerName = buyer ?? "";
                CratesRequired = Mathf.Max(1, required);
                CratesDelivered = Mathf.Clamp(delivered, 0,
                                              CratesRequired);
                TimeLimitSeconds = Mathf.Max(1f, timeLimit);
                SecondsLeft = Mathf.Max(1f, secondsLeft);
                BonusCleanCash = Mathf.Max(0, bonus);
                BonusReputation = Mathf.Max(0, repBonus);
                LastEventText = State == ContractState.Active
                    ? "Kontrak aktif: " + CratesDelivered + "/" +
                      CratesRequired + " peti untuk " + BuyerName + "."
                    : "Tawaran kontrak dari " + BuyerName +
                      " menunggu diterima.";
            }
            else
            {
                ClearContract();
                LastEventText = ContractsCompleted > 0
                    ? "Kontrak selesai: " + ContractsCompleted +
                      "x, bonus total $" +
                      TotalBonusEarned.ToString("N0") + "."
                    : "Belum ada kontrak. Tawaran pembeli datang berkala.";
            }
            OnContractChanged?.Invoke();
        }
    }
}
