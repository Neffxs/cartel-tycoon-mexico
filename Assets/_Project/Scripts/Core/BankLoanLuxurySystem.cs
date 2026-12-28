using System;
using System.Collections.Generic;
using UnityEngine;

namespace GameTycoon.Core
{
    /// <summary>Aset mewah yang bisa dibeli (Tahap 30).</summary>
    public enum LuxuryKind
    {
        Hacienda = 0,  // Private Hacienda
        Nightclub = 1, // Exclusive Nightclub
        Monument = 2,  // Cartel Monument
    }

    /// <summary>
    /// Tahap 30: Pinjaman Bank Darurat &amp; Aset Mewah (Luxury
    /// Haciendas). Memperluas EconomyAndHeatManager tanpa mengubah
    /// logika mata uang lama:
    ///
    /// PINJAMAN DARURAT — pinjam CleanCash $5.000 / $15.000 /
    /// $40.000 saat krisis (satu pinjaman aktif). Tiap hari game
    /// (60 detik, selaras gaji letnan Tahap 19 &amp; buku harian
    /// Tahap 23) bank otomatis memotong cicilan dari CleanCash:
    /// bunga 3% dari sisa pokok + cicilan pokok 10% dari pinjaman
    /// awal. Bila CleanCash tidak cukup, bank mengambil yang ada,
    /// bunga yang belum terbayar dikapitalisasi ke pokok,
    /// reputasi -3 dan heat +5 (penagih bank menarik perhatian).
    /// Pinjaman bisa dilunasi lebih awal kapan pun.
    ///
    /// ASET MEWAH — tiga properti di deret selatan Valle Inicial
    /// (lahan "DIJUAL" terlihat sebelum dibeli, bangunan prosedural
    /// muncul sesudahnya): Private Hacienda $7.000 (+15 reputasi,
    /// +1 slot letnan), Exclusive Nightclub $10.000 (+20 reputasi,
    /// +1 slot), Cartel Monument $15.000 (+30 reputasi, +2 slot).
    /// Reputasi memakai EconomyAndHeatManager.Reputation yang
    /// sudah ada (kontrak Tahap 20); slot letnan membatasi
    /// LieutenantSystem.CanHire: dasar 4 letnan aktif, ketiga aset
    /// menaikkannya sampai 8 (semua letnan). Letnan yang sudah
    /// direkrut di save lama tidak pernah dipecat oleh cap ini —
    /// cap hanya menahan rekrut baru.
    ///
    /// Keadaan pinjaman + kepemilikan aset disimpan SaveLoadManager
    /// ke save JSON.
    /// </summary>
    public class BankLoanLuxurySystem : MonoBehaviour
    {
        public static BankLoanLuxurySystem Instance { get; private set; }

        public const float DayLengthSeconds = 60f;
        public const float DailyInterestRate = 0.03f;
        public const float DailyPrincipalFraction = 0.10f;
        public const int BaseMaxLieutenants = 4;
        public const int MissedPaymentReputationLoss = 3;
        public const float MissedPaymentHeat = 5f;

        public static readonly int[] LoanTiers = { 5000, 15000, 40000 };

        public class LuxuryDefinition
        {
            public LuxuryKind kind;
            public string name;
            public int price;
            public int reputationBonus;
            public int lieutenantSlots;
            public Vector3 position;
        }

        public static readonly LuxuryDefinition[] Definitions =
        {
            new LuxuryDefinition
            {
                kind = LuxuryKind.Hacienda,
                name = "Private Hacienda",
                price = 7000, reputationBonus = 15,
                lieutenantSlots = 1,
                position = new Vector3(-134f, 0f, -54f),
            },
            new LuxuryDefinition
            {
                kind = LuxuryKind.Nightclub,
                name = "Exclusive Nightclub",
                price = 10000, reputationBonus = 20,
                lieutenantSlots = 1,
                position = new Vector3(-108f, 0f, -54f),
            },
            new LuxuryDefinition
            {
                kind = LuxuryKind.Monument,
                name = "Cartel Monument",
                price = 15000, reputationBonus = 30,
                lieutenantSlots = 2,
                position = new Vector3(-82f, 0f, -54f),
            },
        };

        /// <summary>Gedung bank (visual pinjaman) di ujung deret.</summary>
        public static readonly Vector3 BankPosition =
            new Vector3(-56f, 0f, -54f);

        readonly bool[] _owned = new bool[Definitions.Length];
        readonly GameObject[] _plotRoots =
            new GameObject[Definitions.Length];
        readonly GameObject[] _buildingRoots =
            new GameObject[Definitions.Length];
        readonly TextMesh[] _labels = new TextMesh[Definitions.Length];

        bool _initialized;
        float _dayTimer;

        // --------------------------------------------------- pinjaman
        /// <summary>Sisa pokok pinjaman aktif (0 = tidak ada).</summary>
        public int LoanOutstanding { get; private set; }
        /// <summary>Pinjaman awal (dasar cicilan pokok harian).</summary>
        public int LoanOriginal { get; private set; }
        public bool HasActiveLoan => LoanOutstanding > 0;
        public int LoanDaysElapsed { get; private set; }
        public int MissedPayments { get; private set; }
        public int TotalBorrowed { get; private set; }
        public int TotalRepaid { get; private set; }
        public int TotalInterestPaid { get; private set; }
        public float SecondsToNextPayment =>
            HasActiveLoan
                ? Mathf.Max(0f, DayLengthSeconds - _dayTimer) : 0f;

        /// <summary>Bunga hari berikutnya dari sisa pokok.</summary>
        public int NextInterest => HasActiveLoan
            ? Mathf.CeilToInt(LoanOutstanding * DailyInterestRate) : 0;
        /// <summary>Cicilan pokok hari berikutnya.</summary>
        public int NextPrincipal => HasActiveLoan
            ? Mathf.Min(LoanOutstanding,
                Mathf.CeilToInt(LoanOriginal *
                                DailyPrincipalFraction)) : 0;
        /// <summary>Total potongan otomatis hari berikutnya.</summary>
        public int NextPaymentDue => NextInterest + NextPrincipal;

        // -------------------------------------------------- aset mewah
        public int OwnedCount
        {
            get
            {
                int n = 0;
                foreach (bool o in _owned) if (o) n++;
                return n;
            }
        }
        public int TotalLuxurySpent { get; private set; }

        /// <summary>Bonus slot letnan dari aset mewah dimiliki.</summary>
        public int LuxuryLieutenantSlots
        {
            get
            {
                int n = 0;
                for (int i = 0; i < Definitions.Length; i++)
                    if (_owned[i]) n += Definitions[i].lieutenantSlots;
                return n;
            }
        }

        /// <summary>
        /// Maksimum letnan aktif: dasar 4 + slot aset mewah
        /// (maks 8 = semua letnan terdaftar).
        /// </summary>
        public int MaxLieutenants => Mathf.Min(
            LieutenantSystem.Definitions.Length,
            BaseMaxLieutenants + LuxuryLieutenantSlots);

        public bool IsOwned(LuxuryKind kind) => _owned[(int)kind];

        public string LastMessage { get; private set; } =
            "Bank siap meminjamkan CleanCash darurat.";

        public event Action OnBankChanged;

        void Awake() => Init();

        /// <summary>Inisialisasi (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            if (_initialized) { Instance = this; return; }
            _initialized = true;
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildWorld();
            RefreshAllVisuals();
        }

        /// <summary>Kembalikan ke keadaan awal (perekam / game baru).</summary>
        public void ResetBankLuxury()
        {
            Init();
            LoanOutstanding = 0;
            LoanOriginal = 0;
            LoanDaysElapsed = 0;
            MissedPayments = 0;
            TotalBorrowed = 0;
            TotalRepaid = 0;
            TotalInterestPaid = 0;
            TotalLuxurySpent = 0;
            _dayTimer = 0f;
            for (int i = 0; i < _owned.Length; i++) _owned[i] = false;
            LastMessage = "Bank siap meminjamkan CleanCash darurat.";
            RefreshAllVisuals();
            OnBankChanged?.Invoke();
        }

        // --------------------------------------------------- pinjaman
        /// <summary>
        /// Pinjam CleanCash darurat sebesar salah satu LoanTiers.
        /// False bila pinjaman lama belum lunas / nominal tidak sah.
        /// </summary>
        public bool TryBorrow(int amount)
        {
            Init();
            if (Array.IndexOf(LoanTiers, amount) < 0)
            {
                LastMessage = "Nominal pinjaman tidak tersedia.";
                OnBankChanged?.Invoke();
                return false;
            }
            if (HasActiveLoan)
            {
                LastMessage = "Pinjaman lama $" +
                    LoanOutstanding.ToString("N0") +
                    " belum lunas — bank menolak pinjaman baru.";
                OnBankChanged?.Invoke();
                return false;
            }
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return false;
            LoanOutstanding = amount;
            LoanOriginal = amount;
            _dayTimer = 0f;
            TotalBorrowed += amount;
            eco.AddCleanCash(amount, LedgerCategory.OtherIncome);
            LastMessage = "Pinjaman darurat $" +
                amount.ToString("N0") +
                " cair! Cicilan otomatis $" +
                NextPaymentDue.ToString("N0") +
                "/hari (bunga 3% + pokok 10%).";
            Debug.Log("TAHAP30_PINJAM jumlah=" + amount +
                      " clean=" + eco.CleanCash +
                      " cicilanBesok=" + NextPaymentDue);
            OnBankChanged?.Invoke();
            return true;
        }

        /// <summary>Lunasi seluruh sisa pokok sekarang juga.</summary>
        public bool TryRepayEarly()
        {
            Init();
            if (!HasActiveLoan)
            {
                LastMessage = "Tidak ada pinjaman aktif.";
                OnBankChanged?.Invoke();
                return false;
            }
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null ||
                !eco.TrySpendCleanCash(LoanOutstanding,
                                       LedgerCategory.OtherExpenses))
            {
                LastMessage = "CleanCash kurang untuk melunasi $" +
                    LoanOutstanding.ToString("N0") + ".";
                OnBankChanged?.Invoke();
                return false;
            }
            TotalRepaid += LoanOutstanding;
            LastMessage = "Pinjaman $" +
                LoanOutstanding.ToString("N0") +
                " LUNAS lebih awal. Bank puas.";
            Debug.Log("TAHAP30_LUNAS jumlah=" + LoanOutstanding +
                      " clean=" + eco.CleanCash);
            LoanOutstanding = 0;
            LoanOriginal = 0;
            _dayTimer = 0f;
            OnBankChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Potongan cicilan satu hari (dipanggil Tick tiap 60 detik;
        /// publik agar terukur di perekam). Mengembalikan jumlah
        /// yang benar-benar terbayar.
        /// </summary>
        public int ProcessDailyPayment()
        {
            Init();
            if (!HasActiveLoan) return 0;
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return 0;
            LoanDaysElapsed++;
            int interest = NextInterest;
            int principal = NextPrincipal;
            int due = interest + principal;
            int paid = Mathf.Min(eco.CleanCash, due);
            if (paid > 0)
                eco.TrySpendCleanCash(paid,
                                      LedgerCategory.OtherExpenses);
            TotalRepaid += paid;
            if (paid >= due)
            {
                TotalInterestPaid += interest;
                LoanOutstanding -= principal;
                LastMessage = "Cicilan bank hari ke-" +
                    LoanDaysElapsed + " terbayar $" +
                    due.ToString("N0") + " (bunga $" +
                    interest.ToString("N0") + "). Sisa pokok $" +
                    LoanOutstanding.ToString("N0") + ".";
                Debug.Log("TAHAP30_CICILAN hari=" + LoanDaysElapsed +
                          " terbayar=" + paid + " bunga=" + interest +
                          " pokok=" + principal + " sisa=" +
                          LoanOutstanding + " clean=" + eco.CleanCash);
                if (LoanOutstanding <= 0)
                {
                    LoanOutstanding = 0;
                    LoanOriginal = 0;
                    LastMessage += " Pinjaman LUNAS!";
                }
            }
            else
            {
                // Bayar bunga dulu; bunga tak terbayar dikapitalisasi.
                int interestPaid = Mathf.Min(paid, interest);
                TotalInterestPaid += interestPaid;
                int principalPaid = paid - interestPaid;
                LoanOutstanding = LoanOutstanding - principalPaid +
                                  (interest - interestPaid);
                MissedPayments++;
                eco.AddReputation(-MissedPaymentReputationLoss);
                LastMessage = "Cicilan bank GAGAL penuh: terbayar $" +
                    paid.ToString("N0") + " dari $" +
                    due.ToString("N0") +
                    ". Bunga menumpuk ke pokok ($" +
                    LoanOutstanding.ToString("N0") +
                    "), reputasi -" + MissedPaymentReputationLoss +
                    ", penagih menarik perhatian (heat +" +
                    MissedPaymentHeat.ToString("F0") + ").";
                Debug.Log("TAHAP30_CICILAN_GAGAL hari=" +
                          LoanDaysElapsed + " terbayar=" + paid +
                          " tagihan=" + due + " sisaPokok=" +
                          LoanOutstanding + " gagalKe=" +
                          MissedPayments);
                eco.AddHeat(MissedPaymentHeat);
            }
            OnBankChanged?.Invoke();
            return paid;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>
        /// Timer cicilan harian. Di game dipanggil Update; perekam
        /// memanggil manual (dipercepat agar hari muat di video).
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f || !HasActiveLoan) return;
            Init();
            _dayTimer += deltaTime;
            while (_dayTimer >= DayLengthSeconds && HasActiveLoan)
            {
                _dayTimer -= DayLengthSeconds;
                ProcessDailyPayment();
            }
            if (!HasActiveLoan) _dayTimer = 0f;
        }

        // -------------------------------------------------- aset mewah
        /// <summary>
        /// Beli aset mewah dengan CleanCash: reputasi naik seketika
        /// dan slot letnan aktif bertambah. Bangunan muncul di
        /// lahannya di Valle Inicial.
        /// </summary>
        public bool TryBuyLuxury(LuxuryKind kind)
        {
            Init();
            var def = Definitions[(int)kind];
            if (_owned[(int)kind])
            {
                LastMessage = def.name + " sudah milik kartel.";
                OnBankChanged?.Invoke();
                return false;
            }
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null ||
                !eco.TrySpendCleanCash(def.price,
                                       LedgerCategory.OtherExpenses))
            {
                LastMessage = "CleanCash kurang untuk " + def.name +
                    " ($" + def.price.ToString("N0") + ").";
                OnBankChanged?.Invoke();
                return false;
            }
            _owned[(int)kind] = true;
            TotalLuxurySpent += def.price;
            eco.AddReputation(def.reputationBonus);
            LastMessage = def.name + " TERBELI! Reputasi +" +
                def.reputationBonus + " (sekarang " + eco.Reputation +
                "), slot letnan +" + def.lieutenantSlots +
                " (maks " + MaxLieutenants + ").";
            Debug.Log("TAHAP30_ASET_BELI aset=" + def.name +
                      " harga=" + def.price +
                      " reputasi=" + eco.Reputation +
                      " maksLetnan=" + MaxLieutenants +
                      " clean=" + eco.CleanCash);
            RefreshVisual((int)kind);
            OnBankChanged?.Invoke();
            return true;
        }

        // -------------------------------------------------------- save
        public List<bool> ExportOwned() =>
            new List<bool>(_owned);

        /// <summary>
        /// Pulihkan dari save JSON. Reputasi TIDAK ditambah lagi di
        /// sini (sudah tersimpan terpisah di EconomyAndHeatManager).
        /// </summary>
        public void RestoreState(int outstanding, int original,
                                 int loanDays, int missed,
                                 int totalBorrowed, int totalRepaid,
                                 int totalInterest,
                                 List<bool> owned, int luxurySpent)
        {
            Init();
            LoanOutstanding = Mathf.Max(0, outstanding);
            LoanOriginal = LoanOutstanding > 0
                ? Mathf.Max(LoanOutstanding, original) : 0;
            LoanDaysElapsed = Mathf.Max(0, loanDays);
            MissedPayments = Mathf.Max(0, missed);
            TotalBorrowed = Mathf.Max(0, totalBorrowed);
            TotalRepaid = Mathf.Max(0, totalRepaid);
            TotalInterestPaid = Mathf.Max(0, totalInterest);
            TotalLuxurySpent = Mathf.Max(0, luxurySpent);
            _dayTimer = 0f;
            for (int i = 0; i < _owned.Length; i++)
                _owned[i] = owned != null && i < owned.Count &&
                            owned[i];
            LastMessage = HasActiveLoan
                ? "Pinjaman aktif sisa $" +
                  LoanOutstanding.ToString("N0") + "."
                : "Bank siap meminjamkan CleanCash darurat.";
            RefreshAllVisuals();
            OnBankChanged?.Invoke();
        }

        // ------------------------------------------------------ visual
        void BuildWorld()
        {
            // Overlay hasil setup ikut tersimpan di scene;
            // bersihkan agar tidak dobel saat Init membangun ulang.
            for (int i = transform.childCount - 1; i >= 0; i--)
                DestroyObj(transform.GetChild(i).gameObject);

            BuildBank();
            for (int i = 0; i < Definitions.Length; i++)
                BuildLuxuryPlot(i);
        }

        void BuildBank()
        {
            var root = new GameObject("BancoDarurat");
            root.transform.SetParent(transform, false);
            root.transform.position = BankPosition;
            var t = root.transform;
            var stone = Mat(new Color(0.82f, 0.78f, 0.70f));
            var dark = Mat(new Color(0.16f, 0.18f, 0.22f));
            var gold = MatEmissive(new Color(0.95f, 0.75f, 0.20f));

            Prim(PrimitiveType.Cube, t, stone,
                 new Vector3(0f, 0.4f, 0f), new Vector3(18f, 0.8f, 14f));
            Prim(PrimitiveType.Cube, t, stone,
                 new Vector3(0f, 4.2f, 2.5f), new Vector3(15f, 7f, 8f));
            Prim(PrimitiveType.Cube, t, dark,
                 new Vector3(0f, 8.2f, 0f), new Vector3(17f, 1f, 13f));
            // Pilar depan + pintu + jendela emas menyala.
            foreach (float x in new[] { -6f, -2f, 2f, 6f })
                Prim(PrimitiveType.Cylinder, t, stone,
                     new Vector3(x, 4f, -4.6f),
                     new Vector3(0.9f, 8f, 0.9f));
            Prim(PrimitiveType.Cube, t, dark,
                 new Vector3(0f, 2.6f, -1.6f), new Vector3(3.4f, 5.2f, 0.4f));
            foreach (float x in new[] { -5f, 5f })
                Prim(PrimitiveType.Cube, t, gold,
                     new Vector3(x, 4.6f, -1.6f),
                     new Vector3(3.2f, 2.6f, 0.4f));
            var label = MakeLabel(t, new Vector3(0f, 12.5f, -2f),
                                  new Color(0.95f, 0.85f, 0.35f));
            label.text = "BANCO\nPinjaman Darurat";
        }

        void BuildLuxuryPlot(int index)
        {
            var def = Definitions[index];
            var root = new GameObject("AsetMewah_" + def.kind);
            root.transform.SetParent(transform, false);
            root.transform.position = def.position;
            var t = root.transform;

            // Lahan kosong "DIJUAL": slab + pagar + papan harga.
            var plot = new GameObject("LahanDijual");
            plot.transform.SetParent(t, false);
            _plotRoots[index] = plot;
            var p = plot.transform;
            Prim(PrimitiveType.Cube, p,
                 Mat(new Color(0.55f, 0.48f, 0.36f)),
                 new Vector3(0f, 0.25f, 0f), new Vector3(20f, 0.5f, 16f));
            var fence = Mat(new Color(0.40f, 0.27f, 0.15f));
            for (int i = 0; i < 6; i++)
            {
                float x = -10f + i * 4f;
                Prim(PrimitiveType.Cube, p, fence,
                     new Vector3(x, 1.1f, -8f), new Vector3(0.35f, 2.2f, 0.35f));
                Prim(PrimitiveType.Cube, p, fence,
                     new Vector3(x, 1.1f, 8f), new Vector3(0.35f, 2.2f, 0.35f));
            }
            Prim(PrimitiveType.Cube, p, fence,
                 new Vector3(0f, 1.9f, -8f), new Vector3(20f, 0.3f, 0.3f));
            Prim(PrimitiveType.Cube, p, fence,
                 new Vector3(0f, 1.9f, 8f), new Vector3(20f, 0.3f, 0.3f));
            var sign = Prim(PrimitiveType.Cube, p,
                            MatEmissive(new Color(0.90f, 0.25f, 0.18f)),
                            new Vector3(0f, 4.6f, -8f),
                            new Vector3(11f, 2.6f, 0.4f));
            sign.name = "PapanDijual";
            foreach (float x in new[] { -4.5f, 4.5f })
                Prim(PrimitiveType.Cylinder, p, fence,
                     new Vector3(x, 1.8f, -8f),
                     new Vector3(0.35f, 3.6f, 0.35f));

            // Bangunan jadi (tampil setelah dibeli).
            var building = new GameObject("BangunanMewah");
            building.transform.SetParent(t, false);
            _buildingRoots[index] = building;
            if (def.kind == LuxuryKind.Hacienda)
                BuildHacienda(building.transform);
            else if (def.kind == LuxuryKind.Nightclub)
                BuildNightclub(building.transform);
            else
                BuildMonument(building.transform);

            _labels[index] = MakeLabel(t, new Vector3(0f, 14.5f, -4f),
                                       Color.white);
        }

        void BuildHacienda(Transform t)
        {
            var adobe = Mat(new Color(0.88f, 0.72f, 0.50f));
            var terra = Mat(new Color(0.72f, 0.32f, 0.18f));
            var wood = Mat(new Color(0.42f, 0.27f, 0.14f));
            var warm = MatEmissive(new Color(1f, 0.78f, 0.35f));
            var green = Mat(new Color(0.20f, 0.55f, 0.25f));
            var water = MatEmissive(new Color(0.25f, 0.65f, 0.95f));

            Prim(PrimitiveType.Cube, t, Mat(new Color(0.62f, 0.55f, 0.42f)),
                 new Vector3(0f, 0.3f, 0f), new Vector3(20f, 0.6f, 16f));
            // Rumah utama + sayap + atap terracotta.
            Prim(PrimitiveType.Cube, t, adobe,
                 new Vector3(0f, 3.6f, 3f), new Vector3(15f, 7.2f, 8f));
            Prim(PrimitiveType.Cube, t, terra,
                 new Vector3(0f, 7.8f, 3f), new Vector3(16.5f, 1.2f, 9.5f));
            Prim(PrimitiveType.Cube, t, adobe,
                 new Vector3(-6.5f, 2.6f, -2.5f), new Vector3(5f, 5.2f, 6f));
            Prim(PrimitiveType.Cube, t, terra,
                 new Vector3(-6.5f, 5.6f, -2.5f), new Vector3(6f, 1f, 7f));
            Prim(PrimitiveType.Cylinder, t, adobe,
                 new Vector3(7.5f, 5f, 4f), new Vector3(3.6f, 10f, 3.6f));
            Prim(PrimitiveType.Cylinder, t, terra,
                 new Vector3(7.5f, 10.6f, 4f), new Vector3(4.4f, 1.4f, 4.4f));
            // Pintu lengkung + jendela hangat.
            Prim(PrimitiveType.Cube, t, wood,
                 new Vector3(0f, 2.4f, -1.2f), new Vector3(3f, 4.8f, 0.4f));
            foreach (float x in new[] { -5f, 5f })
                Prim(PrimitiveType.Cube, t, warm,
                     new Vector3(x, 4f, -1.2f), new Vector3(2.4f, 2.4f, 0.4f));
            // Air mancur halaman + palem.
            Prim(PrimitiveType.Cylinder, t, adobe,
                 new Vector3(3.5f, 0.9f, -5f), new Vector3(4.6f, 1.8f, 4.6f));
            Prim(PrimitiveType.Cylinder, t, water,
                 new Vector3(3.5f, 1.9f, -5f), new Vector3(4f, 0.3f, 4f));
            Prim(PrimitiveType.Cylinder, t, adobe,
                 new Vector3(3.5f, 2.6f, -5f), new Vector3(0.5f, 2.2f, 0.5f));
            foreach (var pos in new[]
                     {
                         new Vector3(-9f, 0f, -6f),
                         new Vector3(9f, 0f, -6f),
                         new Vector3(-9f, 0f, 6f),
                     })
            {
                Prim(PrimitiveType.Cylinder, t, wood,
                     pos + new Vector3(0f, 3.4f, 0f),
                     new Vector3(0.45f, 6.8f, 0.45f));
                Prim(PrimitiveType.Sphere, t, green,
                     pos + new Vector3(0f, 7.4f, 0f),
                     new Vector3(4.4f, 2f, 4.4f));
            }
        }

        void BuildNightclub(Transform t)
        {
            var dark = Mat(new Color(0.10f, 0.10f, 0.16f));
            var purple = Mat(new Color(0.30f, 0.14f, 0.42f));
            var neonPink = MatEmissive(new Color(1f, 0.20f, 0.75f));
            var neonCyan = MatEmissive(new Color(0.15f, 0.90f, 1f));
            var carpet = Mat(new Color(0.75f, 0.10f, 0.16f));

            Prim(PrimitiveType.Cube, t, Mat(new Color(0.20f, 0.20f, 0.24f)),
                 new Vector3(0f, 0.3f, 0f), new Vector3(20f, 0.6f, 16f));
            Prim(PrimitiveType.Cube, t, dark,
                 new Vector3(0f, 4.4f, 2.5f), new Vector3(16f, 8.8f, 9f));
            Prim(PrimitiveType.Cube, t, purple,
                 new Vector3(0f, 9.3f, 2.5f), new Vector3(17f, 1f, 10f));
            // Strip neon fasad + papan nama menyala.
            Prim(PrimitiveType.Cube, t, neonPink,
                 new Vector3(0f, 7.6f, -2.2f), new Vector3(15f, 0.7f, 0.4f));
            Prim(PrimitiveType.Cube, t, neonCyan,
                 new Vector3(0f, 6.4f, -2.2f), new Vector3(15f, 0.5f, 0.4f));
            foreach (float x in new[] { -7.6f, 7.6f })
                Prim(PrimitiveType.Cube, t, neonPink,
                     new Vector3(x, 4.4f, -2.2f),
                     new Vector3(0.6f, 8.8f, 0.4f));
            var sign = Prim(PrimitiveType.Cube, t, neonPink,
                            new Vector3(0f, 11.4f, 0f),
                            new Vector3(12f, 2.4f, 0.5f));
            sign.name = "NeonNightclub";
            // Pintu + karpet merah + lampu sorot.
            Prim(PrimitiveType.Cube, t, neonCyan,
                 new Vector3(0f, 2.6f, -2.2f), new Vector3(4f, 5.2f, 0.4f));
            Prim(PrimitiveType.Cube, t, carpet,
                 new Vector3(0f, 0.7f, -5.5f), new Vector3(4.4f, 0.25f, 6.5f));
            foreach (float x in new[] { -6f, 6f })
            {
                Prim(PrimitiveType.Cylinder, t, dark,
                     new Vector3(x, 1.6f, -6.5f),
                     new Vector3(0.4f, 3.2f, 0.4f));
                Prim(PrimitiveType.Sphere, t, neonCyan,
                     new Vector3(x, 3.6f, -6.5f),
                     new Vector3(1.3f, 1.3f, 1.3f));
            }
        }

        void BuildMonument(Transform t)
        {
            var stone = Mat(new Color(0.78f, 0.74f, 0.66f));
            var darkStone = Mat(new Color(0.45f, 0.43f, 0.40f));
            var gold = MatEmissive(new Color(0.98f, 0.78f, 0.22f));
            var banner = MatEmissive(new Color(0.80f, 0.16f, 0.14f));

            Prim(PrimitiveType.Cube, t, darkStone,
                 new Vector3(0f, 0.3f, 0f), new Vector3(20f, 0.6f, 16f));
            // Tangga piramida berundak + obelisk + bola emas.
            Prim(PrimitiveType.Cube, t, stone,
                 new Vector3(0f, 1.2f, 1f), new Vector3(14f, 2.4f, 12f));
            Prim(PrimitiveType.Cube, t, stone,
                 new Vector3(0f, 3.2f, 1f), new Vector3(10f, 2f, 9f));
            Prim(PrimitiveType.Cube, t, darkStone,
                 new Vector3(0f, 5f, 1f), new Vector3(6.5f, 1.8f, 6f));
            Prim(PrimitiveType.Cube, t, stone,
                 new Vector3(0f, 10.5f, 1f), new Vector3(2.2f, 9.5f, 2.2f));
            Prim(PrimitiveType.Sphere, t, gold,
                 new Vector3(0f, 16.2f, 1f), new Vector3(3.2f, 3.2f, 3.2f));
            // Pilar sudut + spanduk merah + obor emas.
            foreach (float x in new[] { -8f, 8f })
            {
                Prim(PrimitiveType.Cylinder, t, stone,
                     new Vector3(x, 3.4f, -5.5f),
                     new Vector3(1.1f, 6.8f, 1.1f));
                Prim(PrimitiveType.Sphere, t, gold,
                     new Vector3(x, 7.4f, -5.5f),
                     new Vector3(1.5f, 1.5f, 1.5f));
                Prim(PrimitiveType.Cube, t, banner,
                     new Vector3(x * 0.62f, 4.6f, -3.4f),
                     new Vector3(2.2f, 5.5f, 0.3f));
            }
        }

        void RefreshAllVisuals()
        {
            for (int i = 0; i < Definitions.Length; i++)
                RefreshVisual(i);
        }

        void RefreshVisual(int index)
        {
            var def = Definitions[index];
            bool owned = _owned[index];
            if (_plotRoots[index] != null)
                _plotRoots[index].SetActive(!owned);
            if (_buildingRoots[index] != null)
                _buildingRoots[index].SetActive(owned);
            if (_labels[index] != null)
            {
                _labels[index].text = owned
                    ? def.name.ToUpperInvariant() +
                      "\nReputasi +" + def.reputationBonus +
                      "  Slot Letnan +" + def.lieutenantSlots
                    : "DIJUAL: " + def.name.ToUpperInvariant() +
                      "\n$" + def.price.ToString("N0") +
                      "  Reputasi +" + def.reputationBonus +
                      "  Slot +" + def.lieutenantSlots;
                _labels[index].color = owned
                    ? new Color(0.45f, 1f, 0.55f)
                    : new Color(1f, 0.75f, 0.40f);
            }
        }

        static TextMesh MakeLabel(Transform parent, Vector3 pos,
                                  Color color)
        {
            var go = new GameObject("LabelAsetMewah");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var label = go.AddComponent<TextMesh>();
            label.fontSize = 64;
            label.characterSize = 0.125f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontStyle = FontStyle.Bold;
            label.color = color;
            return label;
        }

        static GameObject Prim(PrimitiveType type, Transform parent,
                               Material mat, Vector3 pos, Vector3 scale,
                               Vector3 euler = default)
        {
            var go = GameObject.CreatePrimitive(type);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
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

        static readonly Dictionary<string, Material> _matCache =
            new Dictionary<string, Material>();

        static Material Mat(Color color) => CachedMat(color, false);
        static Material MatEmissive(Color color) => CachedMat(color, true);

        static Material CachedMat(Color color, bool emissive)
        {
            string key = color + "|" + emissive;
            if (_matCache.TryGetValue(key, out var m) && m != null)
                return m;
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", color);
            if (emissive)
            {
                m.SetColor("_EmissionColor", color * 1.6f);
                m.EnableKeyword("_EMISSION");
            }
            _matCache[key] = m;
            return m;
        }
    }
}
