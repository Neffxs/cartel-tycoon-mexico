using UnityEngine;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>
    /// Tahap 38: Crypto Exchange &amp; Offshore Shell Office (endgame
    /// fintech). Mengonversi DirtyCash volume besar menjadi CleanCash
    /// secara DIGITAL: menyapu saldo DirtyCash global lebih dulu, lalu
    /// isi brankas tas uang semua bangunan (Export Dock, dermaga,
    /// pangkalan udara, Laundromat) tanpa menunggu konvoi tas fisik —
    /// bottleneck tas/konvoi Tahap 18 terlewati. LaunderingBuilding
    /// lama tidak diubah dan tetap bekerja seperti sebelumnya.
    ///
    /// Penyeimbang endgame: biaya setup sangat tinggi ($25.000 di
    /// prefab), Heat kecil tiap siklus, dan AUDIT SIBER berkala:
    /// tiap ±90 detik regulator menandai transaksi offshore — Heat
    /// melonjak +12 seketika dan konversi BEKU 15 detik selama
    /// audit. Ikut saklar Pause/prioritas/level/kondisi inspector
    /// seperti bangunan lain (OnBuildingTick BuildingBase).
    /// </summary>
    public class CryptoOffshoreBuilding : BuildingBase
    {
        [Header("Kripto & Offshore (Tahap 38)")]
        [Tooltip("Detik per siklus konversi digital.")]
        public float convertInterval = 5f;
        [Tooltip("DirtyCash disapu per siklus pada Level 1.")]
        public int amountPerCycle = 2500;
        [Range(0f, 1f)]
        [Tooltip("Rate konversi dasar (fee exchange+shell).")]
        public float conversionRate = 0.85f;
        [Tooltip("Heat kecil tiap siklus konversi.")]
        public float heatPerCycle = 0.5f;
        [Header("Audit Siber")]
        [Tooltip("Jeda antar audit siber (detik, diacak ±15%).")]
        public float auditInterval = 90f;
        [Tooltip("Lonjakan Heat seketika saat audit siber.")]
        public float auditHeatSpike = 12f;
        [Tooltip("Konversi beku selama audit (detik).")]
        public float auditFreezeSeconds = 15f;

        /// <summary>Total DirtyCash yang sudah dikonversi digital.</summary>
        public int TotalConvertedDirty { get; private set; }
        /// <summary>Total CleanCash diterima dari konversi.</summary>
        public int TotalCleanReceived { get; private set; }
        /// <summary>Jumlah siklus konversi yang sudah jalan.</summary>
        public int ConvertCycles { get; private set; }
        /// <summary>Jumlah audit siber yang pernah menimpa kantor ini.</summary>
        public int Audits { get; private set; }
        /// <summary>True selama audit siber membekukan konversi.</summary>
        public bool AuditActive { get; private set; }
        /// <summary>Sisa beku audit (detik, 0 bila tidak audit).</summary>
        public float AuditSecondsLeft { get; private set; }
        /// <summary>Hitung mundur audit siber berikutnya (detik).</summary>
        public float NextAuditIn { get; private set; } = -1f;
        /// <summary>Lonjakan Heat audit terakhir.</summary>
        public float LastAuditHeat { get; private set; }

        /// <summary>Sapuan efektif per siklus (level + riset cuci).</summary>
        public int EffectiveAmount => Mathf.RoundToInt(amountPerCycle *
            LevelCapacityMultiplier *
            (ResearchTreeManager.Instance != null
                ? ResearchTreeManager.Instance.LaunderAmountMultiplier : 1f) *
            (LieutenantSystem.Instance != null
                ? LieutenantSystem.Instance.LaunderAmountMultiplier(this) : 1f));

        /// <summary>Rate efektif (riset shell/offshore, maks 0,95).</summary>
        public float EffectiveRate => Mathf.Min(0.95f, conversionRate *
            (ResearchTreeManager.Instance != null
                ? ResearchTreeManager.Instance.LaunderRateMultiplier : 1f) +
            (LieutenantSystem.Instance != null
                ? LieutenantSystem.Instance.LaunderRateBonus(this) : 0f));

        /// <summary>
        /// DirtyCash yang bisa disapu digital sekarang: saldo global +
        /// semua brankas tas uang (tanpa menunggu konvoi).
        /// </summary>
        public int AvailableDirty
        {
            get
            {
                var eco = EconomyAndHeatManager.Instance;
                return eco == null ? 0 : eco.DirtyCash + eco.TotalVaultCash;
            }
        }

        float _timer;
        float _animTime;
        Transform _dish;
        Transform _coin;
        Transform _beacon;
        readonly System.Collections.Generic.List<Transform> _serverLights =
            new System.Collections.Generic.List<Transform>();
        bool _visualsSearched;

        protected override string StatusText =>
            buildingName + LevelTag +
            (AuditActive
                ? "\nAUDIT SIBER! Beku " +
                  Mathf.CeilToInt(AuditSecondsLeft) + " dtk"
                : "\nDigital $" + EffectiveAmount.ToString("N0") + "/" +
                  convertInterval.ToString("F0") + " dtk @ " +
                  Mathf.RoundToInt(EffectiveRate * 100f) + "%") +
            "\nTerkonversi: $" + TotalConvertedDirty.ToString("N0") +
            " -> $" + TotalCleanReceived.ToString("N0") +
            "\nAudit berikutnya: " +
            (NextAuditIn >= 0f
                ? Mathf.CeilToInt(NextAuditIn) + " dtk" : "-") +
            LieutenantTag;

        /// <summary>Tahap 38: pulihkan total konversi/audit dari save.</summary>
        public void RestoreCryptoTotals(int totalDirty, int totalClean,
                                        int cycles, int audits)
        {
            TotalConvertedDirty = Mathf.Max(0, totalDirty);
            TotalCleanReceived = Mathf.Max(0, totalClean);
            ConvertCycles = Mathf.Max(0, cycles);
            Audits = Mathf.Max(0, audits);
        }

        /// <summary>Atur hitung mundur audit (perekam/uji).</summary>
        public void SetNextAuditIn(float seconds) =>
            NextAuditIn = Mathf.Max(0f, seconds);

        /// <summary>
        /// Picu audit siber sekarang juga: Heat melonjak dan konversi
        /// beku auditFreezeSeconds. Dipanggil timer berkala dan
        /// perekam preview (diungkap di video).
        /// </summary>
        public void ForceAuditNow()
        {
            if (AuditActive) return;
            var eco = EconomyAndHeatManager.Instance;
            AuditActive = true;
            AuditSecondsLeft = auditFreezeSeconds;
            Audits++;
            LastAuditHeat = auditHeatSpike;
            if (eco != null) eco.AddHeat(auditHeatSpike);
            if (CryptoOffshoreSystem.Instance != null)
                CryptoOffshoreSystem.Instance.NotifyAudit(this);
            Debug.Log("KRIPTO_AUDIT kantor=" + buildingName +
                      " heatSpike=+" + auditHeatSpike.ToString("F0") +
                      " beku=" + auditFreezeSeconds.ToString("F0") +
                      "dtk auditKe=" + Audits);
        }

        /// <summary>
        /// Satu siklus sapuan digital sekarang (tombol panel KRIPTO):
        /// gagal bila sedang audit beku / tidak ada DirtyCash.
        /// Timer siklus otomatis di-reset agar tidak dobel.
        /// </summary>
        public bool ConvertNow()
        {
            if (AuditActive || !IsOperational) return false;
            bool ok = RunConvertCycle();
            if (ok) _timer = 0f;
            return ok;
        }

        bool RunConvertCycle()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return false;
            int want = EffectiveAmount;
            int taken = 0;

            // 1) Saldo DirtyCash global lebih dulu.
            taken += eco.TakeDirtyCash(want - taken);

            // 2) Sapu digital brankas tas uang semua bangunan lain:
            //    uangnya berpindah lewat jaringan shell, bukan tas
            //    fisik — konvoi tidak perlu jalan untuk ini.
            if (taken < want)
            {
                foreach (BuildingBase b in eco.Buildings)
                {
                    if (taken >= want) break;
                    if (b == null || b == this) continue;
                    var vault = b.GetComponent<CashVault>();
                    if (vault == null || vault.Stored <= 0) continue;
                    taken += vault.TakeCash(want - taken);
                    vault.RefreshVisual();
                }
            }
            if (taken <= 0) return false;

            float heatMult = LieutenantSystem.Instance != null
                ? LieutenantSystem.Instance.HeatMultiplier(this) : 1f;
            int clean = eco.ConvertVaultCash(taken, EffectiveRate,
                                             heatPerCycle * heatMult);
            TotalConvertedDirty += taken;
            TotalCleanReceived += clean;
            ConvertCycles++;
            if (CryptoOffshoreSystem.Instance != null)
                CryptoOffshoreSystem.Instance.NotifyConversion(taken, clean);
            Debug.Log("KRIPTO_KONVERSI dirty=$" + taken +
                      " clean=$" + clean +
                      " rate=" + EffectiveRate.ToString("F2") +
                      " totalDirty=$" + TotalConvertedDirty);
            return true;
        }

        protected override void OnBuildingTick(float deltaTime)
        {
            AnimateVisuals(deltaTime);
            if (NextAuditIn < 0f) NextAuditIn = NextAuditDelay();

            // Audit siber: beku konversi sampai selesai, lalu jadwal
            // audit berikutnya diacak lagi.
            if (AuditActive)
            {
                AuditSecondsLeft -= deltaTime;
                if (AuditSecondsLeft <= 0f)
                {
                    AuditActive = false;
                    AuditSecondsLeft = 0f;
                    NextAuditIn = NextAuditDelay();
                    if (CryptoOffshoreSystem.Instance != null)
                        CryptoOffshoreSystem.Instance.NotifyAuditEnded(this);
                    Debug.Log("KRIPTO_AUDIT_SELESAI kantor=" +
                              buildingName + " auditBerikutnya=" +
                              NextAuditIn.ToString("F0") + "dtk");
                }
                return; // timer konversi ikut beku selama audit
            }

            NextAuditIn -= deltaTime;
            if (NextAuditIn <= 0f)
            {
                ForceAuditNow();
                return;
            }

            if (AvailableDirty <= 0) { _timer = 0f; return; }
            _timer += deltaTime;
            while (_timer >= convertInterval && AvailableDirty > 0)
            {
                _timer -= convertInterval;
                if (!RunConvertCycle()) break;
            }
        }

        float NextAuditDelay() =>
            auditInterval * Random.Range(0.85f, 1.15f);

        // ------------------------------------------------------ visual
        void AnimateVisuals(float deltaTime)
        {
            if (!_visualsSearched)
            {
                _visualsSearched = true;
                _dish = FindDeep("DishPutar");
                _coin = FindDeep("KoinHolo");
                _beacon = FindDeep("BeaconAudit");
                CollectDeep("LampuServer", _serverLights);
            }
            _animTime += deltaTime;
            // Parabola satelit offshore berputar mencari uplink.
            if (_dish != null)
                _dish.Rotate(0f, (AuditActive ? 90f : 35f) * deltaTime, 0f);
            // Koin hologram melayang + berputar di atas atap.
            if (_coin != null)
            {
                _coin.Rotate(0f, 70f * deltaTime, 0f);
                var p = _coin.localPosition;
                p.y = 12.6f + Mathf.Sin(_animTime * 1.8f) * 0.35f;
                _coin.localPosition = p;
            }
            // Beacon: denyut pelan normal, denyut cepat besar saat audit.
            if (_beacon != null)
            {
                float pulse = AuditActive
                    ? 1f + Mathf.Abs(Mathf.Sin(_animTime * 9f)) * 1.1f
                    : 1f + Mathf.Abs(Mathf.Sin(_animTime * 2.2f)) * 0.35f;
                _beacon.localScale = Vector3.one * 0.5f * pulse;
            }
            // Lampu rak server berkedip bergantian; saat audit semua
            // menyala membesar (server diperiksa regulator).
            for (int i = 0; i < _serverLights.Count; i++)
            {
                if (_serverLights[i] == null) continue;
                float s = AuditActive ? 1.5f
                    : 0.7f + 0.6f * Mathf.Abs(
                        Mathf.Sin(_animTime * 3f + i * 1.3f));
                _serverLights[i].localScale =
                    new Vector3(0.55f * s, 0.16f, 0.1f);
            }
        }

        Transform FindDeep(string name)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (t.name == name) return t;
            return null;
        }

        void CollectDeep(string prefix,
                         System.Collections.Generic.List<Transform> into)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (t.name.StartsWith(prefix)) into.Add(t);
        }
    }
}
