using System.Collections.Generic;
using UnityEngine;
using GameTycoon.Core;

namespace GameTycoon.Building
{
    /// <summary>Prioritas rute kurir bangunan (Tahap 22).</summary>
    public enum BuildingPriority
    {
        Low = 0,    // Rendah: dilayani kurir paling akhir
        Normal = 1, // bawaan semua bangunan
        High = 2,   // Tinggi: dilayani kurir paling dulu
    }

    /// <summary>
    /// Basis semua bangunan: identitas, biaya bangun, heat per tick,
    /// registrasi ke EconomyAndHeatManager saat placement, dan tampilan
    /// abu gelap saat ditutup raid polisi.
    /// Tahap 22: prioritas rute kurir (Low/Normal/High) + saklar
    /// Aktif/Pause dari popup inspector; bangunan Pause berhenti
    /// beroperasi total (produksi, heat, jemput/antar kurir) dan
    /// mendinginkan Heat global perlahan.
    /// </summary>
    public class BuildingBase : MonoBehaviour
    {
        [Header("Bangunan")]
        public string buildingName = "Bangunan";
        public int buildCost = 0;
        [Tooltip("Heat yang ditambah tiap tick 1 detik (0 = tidak menambah).")]
        public float heatGeneratedPerTick = 0f;
        [Tooltip("Tapak bangunan dalam unit dunia (grid 2x2: 8=4 sel, 12=6 sel).")]
        public Vector2 footprint = new Vector2(10f, 10f);
        [Tooltip("Tinggi label status di atas bangunan.")]
        public float labelHeight = 11.5f;

        public bool IsRaidDisabled { get; private set; }
        public bool IsPlaced { get; private set; }

        // ------------------------------------------ Tahap 22: inspector
        /// <summary>Prioritas rute kurir (diatur dari popup inspector).</summary>
        public BuildingPriority Priority { get; private set; } =
            BuildingPriority.Normal;
        /// <summary>True bila operasi dihentikan sementara (Pause).</summary>
        public bool IsPaused { get; private set; }
        /// <summary>Heat global yang didinginkan per detik saat Pause.</summary>
        public const float PauseHeatCoolPerSecond = 0.30f;

        Transform _pauseVisual;

        /// <summary>Nama prioritas Bahasa Indonesia untuk UI/label.</summary>
        public static string PriorityName(BuildingPriority priority) =>
            priority == BuildingPriority.High ? "TINGGI" :
            priority == BuildingPriority.Low ? "RENDAH" : "NORMAL";

        /// <summary>Ubah prioritas rute kurir bangunan ini.</summary>
        public void SetPriority(BuildingPriority priority)
        {
            if (Priority == priority) return;
            Priority = priority;
            RefreshLabel();
            Debug.Log("BUILDING_PRIORITY nama=" + buildingName +
                      " prioritas=" + PriorityName(Priority));
        }

        /// <summary>
        /// Saklar Aktif/Pause: Pause menghentikan produksi, heat, dan
        /// jemput/antar kurir (IsOperational false), menampilkan papan
        /// PAUSE di atas bangunan, dan mendinginkan Heat global.
        /// </summary>
        public void SetPaused(bool paused)
        {
            if (IsPaused == paused) return;
            IsPaused = paused;
            ApplyPauseVisual();
            RefreshLabel();
            Debug.Log("BUILDING_PAUSE nama=" + buildingName +
                      " pause=" + IsPaused);
        }

        /// <summary>Tahap 22: pulihkan prioritas + Pause dari save.</summary>
        public void RestoreInspectorState(int priority, bool paused)
        {
            Priority = (BuildingPriority)Mathf.Clamp(priority, 0, 2);
            IsPaused = paused;
            ApplyPauseVisual();
            RefreshLabel();
        }

        // --------------------------------- Tahap 26: kondisi & perbaikan
        /// <summary>
        /// Kondisi struktural 0..100% (100 = utuh). Aus oleh operasi
        /// terus-menerus, rusak oleh baku tembak/raid; di bawah 50%
        /// efisiensi kerja turun (siklus produksi/cuci/pendapatan
        /// melambat) dan visual retak + asap muncul. Dipulihkan ke
        /// 100% lewat tombol REPAIR popup inspector (CleanCash).
        /// </summary>
        public float StructuralCondition { get; private set; } = 100f;

        /// <summary>Aus operasi per detik bangunan penghasil Heat.</summary>
        public const float WearPerSecondHot = 0.045f;
        /// <summary>Aus operasi per detik bangunan tanpa Heat.</summary>
        public const float WearPerSecondCalm = 0.030f;

        /// <summary>
        /// Pengali efisiensi kerja: 1,0 pada kondisi &gt;= 50%,
        /// turun linear ke 0,35 pada kondisi 0%.
        /// </summary>
        public float EfficiencyMultiplier =>
            StructuralCondition >= 50f ? 1f
                : 0.35f + 0.65f * (StructuralCondition / 50f);

        /// <summary>
        /// Biaya CleanCash REPAIR ke 100%: sebanding kerusakan dan
        /// harga bangun (perbaikan penuh +-24% harga bangun).
        /// 0 bila sudah utuh.
        /// </summary>
        public int RepairCost
        {
            get
            {
                float damage = 100f - StructuralCondition;
                if (damage < 1f) return 0; // aus <1% tidak perlu repair
                int basis = Mathf.Max(buildCost, 500);
                return Mathf.Max(25,
                    Mathf.RoundToInt(basis * 0.0024f * damage));
            }
        }

        Transform _damageVisual;
        int _damageBand = -1; // 0 utuh, 1 retak, 2 asap, 3 rusak berat
        readonly System.Collections.Generic.List<Transform> _smokePuffs =
            new System.Collections.Generic.List<Transform>();
        float _damageAnimTime;
        Transform _repairFlash;
        float _repairFlashTimer;

        int DamageBand =>
            StructuralCondition >= 70f ? 0 :
            StructuralCondition >= 50f ? 1 :
            StructuralCondition >= 25f ? 2 : 3;

        /// <summary>
        /// Kerusakan fisik seketika (baku tembak rival, raid polisi).
        /// </summary>
        public void ApplyStructuralDamage(float amount, string source)
        {
            if (amount <= 0f) return;
            SetStructuralCondition(StructuralCondition - amount);
            Debug.Log("BUILDING_DAMAGE nama=" + buildingName +
                      " sumber=" + source +
                      " kondisi=" + StructuralCondition.ToString("F0") +
                      "% efisiensi=" +
                      Mathf.RoundToInt(EfficiencyMultiplier * 100f) + "%");
        }

        /// <summary>Atur kondisi (save/load, aus, kerusakan, repair).</summary>
        public void SetStructuralCondition(float condition)
        {
            StructuralCondition = Mathf.Clamp(condition, 0f, 100f);
            if (DamageBand != _damageBand) ApplyDamageVisual();
            RefreshLabel();
        }

        /// <summary>Tahap 26: pulihkan kondisi dari save (tanpa biaya).</summary>
        public void RestoreStructuralCondition(float condition) =>
            SetStructuralCondition(condition);

        /// <summary>
        /// REPAIR: potong CleanCash, kondisi kembali 100%, integritas
        /// serangan rival ikut pulih (bangunan rusak berat buka lagi
        /// kecuali sedang ditutup raid polisi). False bila sudah
        /// utuh / saldo kurang.
        /// </summary>
        public bool TryRepair()
        {
            int cost = RepairCost;
            if (cost <= 0) return false;
            if (EconomyAndHeatManager.Instance == null ||
                !EconomyAndHeatManager.Instance.TrySpendCleanCash(cost))
                return false;
            SetStructuralCondition(100f);
            if (RivalCartelManager.Instance != null)
                RivalCartelManager.Instance.RepairIntegrity(this);
            if (MaintenanceSystem.Instance != null)
                MaintenanceSystem.Instance.RegisterBuildingRepair(cost);
            ShowRepairFlash();
            Debug.Log("BUILDING_REPAIR_OK nama=" + buildingName +
                      " cost=" + cost + " kondisi=100%");
            return true;
        }

        /// <summary>
        /// Visual kerusakan mengikuti band kondisi: retak tanah +
        /// puing (di bawah 70%), papan RUSAK + asap naik (di bawah
        /// 50%), asap pekat + puing besar (di bawah 25%).
        /// </summary>
        void ApplyDamageVisual()
        {
            _damageBand = DamageBand;
            _smokePuffs.Clear();
            if (_damageVisual != null)
            {
                if (Application.isPlaying) Destroy(_damageVisual.gameObject);
                else DestroyImmediate(_damageVisual.gameObject);
                _damageVisual = null;
            }
            if (_damageBand == 0) { InvalidateRendererCache(); return; }

            var root = new GameObject("VisualRusakTahap26");
            root.transform.SetParent(transform, false);
            _damageVisual = root.transform;

            var crackMat = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            crackMat.SetColor("_BaseColor", new Color(0.08f, 0.07f, 0.07f));
            var rubbleMat = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            rubbleMat.SetColor("_BaseColor", new Color(0.42f, 0.38f, 0.34f));
            var boardMat = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            boardMat.SetColor("_BaseColor", new Color(0.85f, 0.30f, 0.10f));

            float hx = footprint.x * 0.5f, hz = footprint.y * 0.5f;
            // Retak jagged di tanah mengelilingi tapak: segmen gelap
            // tipis miring acak-tetap (deterministik per bangunan).
            var rng = new System.Random(
                buildingName.GetHashCode() +
                Mathf.RoundToInt(transform.position.x * 10f));
            int cracks = _damageBand == 1 ? 7 : _damageBand == 2 ? 11 : 15;
            for (int i = 0; i < cracks; i++)
            {
                float side = i % 4;
                float along = (float)rng.NextDouble() * 2f - 1f;
                var crack = GameObject.CreatePrimitive(PrimitiveType.Cube);
                crack.name = "RetakTanah";
                crack.transform.SetParent(root.transform, false);
                crack.transform.localPosition = new Vector3(
                    side == 2 ? -hx - 0.4f : side == 3 ? hx + 0.4f
                        : along * hx,
                    0.10f,
                    side == 0 ? -hz - 0.4f : side == 1 ? hz + 0.4f
                        : along * hz);
                crack.transform.localRotation = Quaternion.Euler(
                    0f, (float)rng.NextDouble() * 180f, 0f);
                crack.transform.localScale = new Vector3(
                    1.4f + (float)rng.NextDouble() * 1.8f, 0.10f, 0.20f);
                crack.GetComponent<Renderer>().sharedMaterial = crackMat;
                StripCollider(crack);
            }
            // Puing reruntuhan di sudut depan.
            int rubble = _damageBand == 1 ? 3 : _damageBand == 2 ? 6 : 9;
            for (int i = 0; i < rubble; i++)
            {
                var chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chunk.name = "PuingRusak";
                chunk.transform.SetParent(root.transform, false);
                float s = 0.45f + (float)rng.NextDouble() *
                          (_damageBand == 3 ? 1.0f : 0.6f);
                chunk.transform.localPosition = new Vector3(
                    -hx + 0.8f + (float)rng.NextDouble() * 2.4f,
                    s * 0.35f, -hz - 0.9f -
                    (float)rng.NextDouble() * 0.8f);
                chunk.transform.localRotation = Quaternion.Euler(
                    (float)rng.NextDouble() * 40f,
                    (float)rng.NextDouble() * 180f,
                    (float)rng.NextDouble() * 40f);
                chunk.transform.localScale = new Vector3(s, s * 0.7f, s);
                chunk.GetComponent<Renderer>().sharedMaterial = rubbleMat;
                StripCollider(chunk);
            }
            if (_damageBand >= 2)
            {
                // Papan RUSAK! oranye-merah di bawah label status.
                var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
                board.name = "PapanRusak";
                board.transform.SetParent(root.transform, false);
                board.transform.localPosition =
                    new Vector3(0f, 4.2f, -hz - 1.3f);
                board.transform.localScale = new Vector3(5.6f, 1.6f, 0.22f);
                board.GetComponent<Renderer>().sharedMaterial = boardMat;
                StripCollider(board);
                var textGo = new GameObject("TeksRusak");
                textGo.transform.SetParent(root.transform, false);
                textGo.transform.localPosition =
                    new Vector3(0f, 4.2f, -hz - 1.48f);
                var text = textGo.AddComponent<TextMesh>();
                text.text = _damageBand == 3 ? "RUSAK BERAT!" : "RUSAK!";
                text.fontSize = 64;
                text.characterSize = 0.11f;
                text.anchor = TextAnchor.MiddleCenter;
                text.alignment = TextAlignment.Center;
                text.fontStyle = FontStyle.Bold;
                text.color = Color.white;

                // Asap kerusakan: gumpalan abu naik berputar dari atap.
                var smokeMat = new Material(
                    Shader.Find("Universal Render Pipeline/Lit"));
                smokeMat.SetColor("_BaseColor",
                    new Color(0.22f, 0.22f, 0.23f, 0.34f));
                smokeMat.SetFloat("_Surface", 1f);
                smokeMat.SetFloat("_Blend", 0f);
                smokeMat.SetFloat("_ZWrite", 0f);
                smokeMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                smokeMat.renderQueue =
                    (int)UnityEngine.Rendering.RenderQueue.Transparent;
                int puffs = _damageBand == 3 ? 8 : 5;
                for (int i = 0; i < puffs; i++)
                {
                    var puff = GameObject.CreatePrimitive(
                        PrimitiveType.Sphere);
                    puff.name = "AsapRusak";
                    puff.transform.SetParent(root.transform, false);
                    puff.GetComponent<Renderer>().sharedMaterial = smokeMat;
                    puff.GetComponent<Renderer>().shadowCastingMode =
                        UnityEngine.Rendering.ShadowCastingMode.Off;
                    StripCollider(puff);
                    _smokePuffs.Add(puff.transform);
                }
            }
            InvalidateRendererCache();
        }

        /// <summary>Animasi asap rusak + kilat papan DIPERBAIKI.</summary>
        void TickDamageVisual(float deltaTime)
        {
            _damageAnimTime += deltaTime;
            if (_smokePuffs.Count > 0)
            {
                float baseY = Mathf.Max(4.5f, labelHeight - 5.5f);
                for (int i = 0; i < _smokePuffs.Count; i++)
                {
                    float phase = (_damageAnimTime * 0.22f +
                                   i / (float)_smokePuffs.Count) % 1f;
                    float sway = Mathf.Sin(
                        _damageAnimTime * 1.7f + i * 1.9f) * 0.5f;
                    var puff = _smokePuffs[i];
                    puff.localPosition = new Vector3(
                        sway + phase * 1.6f,
                        baseY + phase * 5.2f,
                        Mathf.Cos(_damageAnimTime * 1.3f + i) * 0.4f);
                    float s = (0.8f + phase * 1.9f) *
                              (_damageBand == 3 ? 1.35f : 1f);
                    puff.localScale = new Vector3(s, s * 0.78f, s);
                }
            }
            if (_repairFlash != null)
            {
                _repairFlashTimer -= deltaTime;
                float bob = Mathf.Sin(_damageAnimTime * 5f) * 0.18f;
                _repairFlash.localPosition =
                    new Vector3(0f, bob, 0f);
                if (_repairFlashTimer <= 0f)
                {
                    if (Application.isPlaying)
                        Destroy(_repairFlash.gameObject);
                    else DestroyImmediate(_repairFlash.gameObject);
                    _repairFlash = null;
                    InvalidateRendererCache();
                }
            }
        }

        /// <summary>Papan hijau DIPERBAIKI sesaat sesudah REPAIR.</summary>
        void ShowRepairFlash()
        {
            if (_repairFlash != null)
            {
                if (Application.isPlaying) Destroy(_repairFlash.gameObject);
                else DestroyImmediate(_repairFlash.gameObject);
            }
            var root = new GameObject("VisualDiperbaiki");
            root.transform.SetParent(transform, false);
            _repairFlash = root.transform;
            _repairFlashTimer = 3.5f;

            var green = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            green.SetColor("_BaseColor", new Color(0.10f, 0.62f, 0.28f));
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "PapanDiperbaiki";
            board.transform.SetParent(root.transform, false);
            board.transform.localPosition = new Vector3(
                0f, 4.2f, -footprint.y * 0.5f - 1.3f);
            board.transform.localScale = new Vector3(7.2f, 1.7f, 0.22f);
            board.GetComponent<Renderer>().sharedMaterial = green;
            StripCollider(board);
            // Palang putih (simbol perbaikan) di kiri papan.
            foreach (bool vertical in new[] { true, false })
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = "PalangPerbaikan";
                bar.transform.SetParent(root.transform, false);
                bar.transform.localPosition = new Vector3(
                    -2.75f, 4.2f, -footprint.y * 0.5f - 1.46f);
                bar.transform.localScale = vertical
                    ? new Vector3(0.34f, 1.05f, 0.1f)
                    : new Vector3(1.05f, 0.34f, 0.1f);
                var white = new Material(
                    Shader.Find("Universal Render Pipeline/Lit"));
                white.SetColor("_BaseColor", Color.white);
                bar.GetComponent<Renderer>().sharedMaterial = white;
                StripCollider(bar);
            }
            var textGo = new GameObject("TeksDiperbaiki");
            textGo.transform.SetParent(root.transform, false);
            textGo.transform.localPosition = new Vector3(
                0.55f, 4.2f, -footprint.y * 0.5f - 1.48f);
            var text = textGo.AddComponent<TextMesh>();
            text.text = "DIPERBAIKI 100%";
            text.fontSize = 64;
            text.characterSize = 0.10f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontStyle = FontStyle.Bold;
            text.color = Color.white;
            InvalidateRendererCache();
        }

        /// <summary>
        /// Renderer visual baru ikut abu saat raid: segarkan cache,
        /// dan terapkan ulang abu bila sedang ditutup raid.
        /// </summary>
        void InvalidateRendererCache()
        {
            _renderers = null;
            _originalMaterials = null;
            if (IsRaidDisabled)
            {
                bool was = IsRaidDisabled;
                IsRaidDisabled = false;
                SetRaidDisabled(was);
            }
        }

        /// <summary>Papan PAUSE melayang di atas bangunan (idempoten).</summary>
        void ApplyPauseVisual()
        {
            if (_pauseVisual != null)
            {
                if (Application.isPlaying) Destroy(_pauseVisual.gameObject);
                else DestroyImmediate(_pauseVisual.gameObject);
                _pauseVisual = null;
            }
            if (!IsPaused) return;

            var root = new GameObject("VisualPause");
            root.transform.SetParent(transform, false);
            _pauseVisual = root.transform;
            var boardMat = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            boardMat.SetColor("_BaseColor", new Color(0.85f, 0.55f, 0.08f));
            var darkMat = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            darkMat.SetColor("_BaseColor", new Color(0.10f, 0.10f, 0.12f));

            // Papan oranye + dua batang pause gelap di depannya.
            var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
            board.name = "PapanPause";
            board.transform.SetParent(root.transform, false);
            board.transform.localPosition = new Vector3(
                0f, 4.2f, -footprint.y * 0.5f - 1.3f);
            board.transform.localScale = new Vector3(5.2f, 1.7f, 0.22f);
            board.GetComponent<Renderer>().sharedMaterial = boardMat;
            StripCollider(board);
            foreach (float x in new[] { -0.55f, 0.55f })
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = "BatangPause";
                bar.transform.SetParent(root.transform, false);
                bar.transform.localPosition = new Vector3(
                    x - 1.55f, labelHeight - 2.6f, -0.16f);
                bar.transform.localScale = new Vector3(0.42f, 1.1f, 0.1f);
                bar.GetComponent<Renderer>().sharedMaterial = darkMat;
                StripCollider(bar);
            }
            var textGo = new GameObject("TeksPause");
            textGo.transform.SetParent(root.transform, false);
            textGo.transform.localPosition =
                new Vector3(0.85f, labelHeight - 2.6f, -0.18f);
            // Sama seperti papan nama BuildingKit: muka TextMesh
            // menghadap -Z, rotasi 0 terbaca benar dari selatan.
            textGo.transform.localRotation = Quaternion.identity;
            var text = textGo.AddComponent<TextMesh>();
            text.text = "PAUSE";
            text.fontSize = 64;
            text.characterSize = 0.11f;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontStyle = FontStyle.Bold;
            text.color = new Color(0.10f, 0.10f, 0.12f);
            // Renderer papan ikut abu saat raid: segarkan cache.
            _renderers = null;
            _originalMaterials = null;
        }

        // ------------------------------------------------ Tahap 11: level
        /// <summary>Level bangunan 1..3 (upgrade lewat tap bangunan).</summary>
        public int Level { get; private set; } = 1;
        public const int MaxLevel = 3;

        /// <summary>Biaya CleanCash naik ke level berikutnya (0 = maks).</summary>
        public int UpgradeCost =>
            Level >= MaxLevel ? 0 :
            Mathf.RoundToInt(buildCost * (Level == 1 ? 0.8f : 1.6f));

        /// <summary>Pengali kapasitas dari level: Lv1 x1, Lv2 x1,5, Lv3 x2.</summary>
        public float LevelCapacityMultiplier =>
            Level == 1 ? 1f : Level == 2 ? 1.5f : 2f;

        /// <summary>Pengali kecepatan kerja dari level.</summary>
        public float LevelSpeedMultiplier =>
            Level == 1 ? 1f : Level == 2 ? 1.1f : 1.2f;

        Transform _levelVisual;

        /// <summary>
        /// Upgrade satu level: potong CleanCash, kapasitas naik, visual
        /// berubah (cincin aksen emas + tiang bendera Lv2, menara aksen
        /// + bendera besar Lv3). False bila maks / saldo kurang.
        /// </summary>
        public bool TryUpgrade()
        {
            if (Level >= MaxLevel) return false;
            int cost = UpgradeCost;
            if (cost > 0 && (EconomyAndHeatManager.Instance == null ||
                !EconomyAndHeatManager.Instance.TrySpendCleanCash(cost)))
                return false;
            Level++;
            ApplyLevelVisual();
            RefreshLabel();
            Debug.Log("BUILDING_UPGRADE_OK nama=" + buildingName +
                      " level=" + Level + " cost=" + cost);
            return true;
        }

        /// <summary>Tahap 14: pulihkan level dari save (tanpa biaya).</summary>
        public void RestoreLevel(int level)
        {
            Level = Mathf.Clamp(level, 1, MaxLevel);
            ApplyLevelVisual();
            RefreshLabel();
        }

        /// <summary>Pasang visual level (idempoten, aman dipanggil ulang).</summary>
        public void ApplyLevelVisual()
        {
            if (_levelVisual != null)
            {
                if (Application.isPlaying) Destroy(_levelVisual.gameObject);
                else DestroyImmediate(_levelVisual.gameObject);
                _levelVisual = null;
            }
            if (Level <= 1) return;

            var root = new GameObject("VisualLevel" + Level);
            root.transform.SetParent(transform, false);
            _levelVisual = root.transform;

            var gold = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            gold.SetColor("_BaseColor", new Color(0.95f, 0.72f, 0.18f));
            gold.SetFloat("_Metallic", 0.55f);
            var accent = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            accent.SetColor("_BaseColor",
                Level == 2 ? new Color(0.12f, 0.55f, 0.85f)
                           : new Color(0.80f, 0.14f, 0.20f));

            float hx = footprint.x * 0.5f, hz = footprint.y * 0.5f;
            // Cincin aksen emas mengelilingi tapak di tanah.
            for (int s = 0; s < 4; s++)
            {
                var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bar.name = "CincinEmas";
                bar.transform.SetParent(root.transform, false);
                bool horiz = s < 2;
                bar.transform.localPosition = new Vector3(
                    horiz ? 0f : (s == 2 ? -hx : hx), 0.18f,
                    horiz ? (s == 0 ? -hz : hz) : 0f);
                bar.transform.localScale = horiz
                    ? new Vector3(footprint.x + 0.5f, 0.36f, 0.45f)
                    : new Vector3(0.45f, 0.36f, footprint.y + 0.5f);
                bar.GetComponent<Renderer>().sharedMaterial = gold;
                StripCollider(bar);
            }
            // Tiang + bendera level di sudut depan.
            float poleH = Level == 2 ? 6f : 8.5f;
            var pole = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pole.name = "TiangLevel";
            pole.transform.SetParent(root.transform, false);
            pole.transform.localPosition = new Vector3(hx - 0.6f, poleH * 0.5f, -hz + 0.6f);
            pole.transform.localScale = new Vector3(0.16f, poleH * 0.5f, 0.16f);
            pole.GetComponent<Renderer>().sharedMaterial = gold;
            StripCollider(pole);

            var flag = GameObject.CreatePrimitive(PrimitiveType.Cube);
            flag.name = "BenderaLevel";
            flag.transform.SetParent(root.transform, false);
            float flagW = Level == 2 ? 2.2f : 3.2f;
            flag.transform.localPosition = new Vector3(
                hx - 0.6f + flagW * 0.5f, poleH - 0.7f, -hz + 0.6f);
            flag.transform.localScale = new Vector3(flagW, 1.25f, 0.08f);
            flag.GetComponent<Renderer>().sharedMaterial = accent;
            StripCollider(flag);

            if (Level >= 3)
            {
                // Menara aksen di sudut belakang + bola emas di puncak.
                var tower = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                tower.name = "MenaraLevel3";
                tower.transform.SetParent(root.transform, false);
                tower.transform.localPosition = new Vector3(-hx + 1.1f, 3.4f, hz - 1.1f);
                tower.transform.localScale = new Vector3(1.7f, 3.4f, 1.7f);
                tower.GetComponent<Renderer>().sharedMaterial = accent;
                StripCollider(tower);
                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = "BolaEmasLevel3";
                orb.transform.SetParent(root.transform, false);
                orb.transform.localPosition = new Vector3(-hx + 1.1f, 7.5f, hz - 1.1f);
                orb.transform.localScale = Vector3.one * 1.25f;
                orb.GetComponent<Renderer>().sharedMaterial = gold;
                StripCollider(orb);
            }
            // Renderer level ikut abu saat raid: segarkan cache renderer.
            _renderers = null;
            _originalMaterials = null;
            if (IsRaidDisabled) { bool was = IsRaidDisabled; IsRaidDisabled = false; SetRaidDisabled(was); }
        }

        static void StripCollider(GameObject go)
        {
            var col = go.GetComponent<Collider>();
            if (col == null) return;
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }

        /// <summary>
        /// Bangunan aktif & bisa kena raid / berproduksi / dilayani
        /// kurir. Tahap 22: bangunan Pause tidak operasional.
        /// </summary>
        public bool IsOperational =>
            isActiveAndEnabled && IsPlaced && !IsRaidDisabled && !IsPaused;

        Renderer[] _renderers;
        Material[] _originalMaterials;
        static Material _raidMaterial;
        float _heatTimer;
        TextMesh _label;
        Renderer _pinRing;
        static Material _pinDiscMat, _pinRingGold, _pinRingRed,
            _pinRingAmber, _pinIconMat;
        static Mesh _pinDiscMesh, _pinRingMesh, _pinTriMesh,
            _pinSquareMesh;

        void Start()
        {
            // Bangunan terpasang di scene / baru di-confirm (preview dalam
            // keadaan disabled sehingga Start belum jalan).
            if (Application.isPlaying) RegisterBuilding();
        }

        void Update() => TickBuilding(Time.deltaTime);

        /// <summary>
        /// Majukan logika bangunan. Di game dipanggil Update; perekam
        /// preview memanggilnya manual dengan delta yang sama.
        /// </summary>
        public void TickBuilding(float deltaTime)
        {
            RefreshLabel();
            // Tahap 26: asap kerusakan + papan DIPERBAIKI beranimasi
            // walau bangunan Pause/ditutup raid.
            if (IsPlaced) TickDamageVisual(deltaTime);
            // Tahap 22: Pause = operasi berhenti, Heat global
            // mendingin perlahan (tidak saat ditutup raid).
            if (IsPaused && IsPlaced && !IsRaidDisabled &&
                EconomyAndHeatManager.Instance != null)
                EconomyAndHeatManager.Instance.ReduceHeat(
                    PauseHeatCoolPerSecond * deltaTime);
            if (!IsOperational) return;

            if (heatGeneratedPerTick > 0f && EconomyAndHeatManager.Instance != null)
            {
                _heatTimer += deltaTime;
                while (_heatTimer >= 1f)
                {
                    _heatTimer -= 1f;
                    float heatMult = LieutenantSystem.Instance != null
                        ? LieutenantSystem.Instance.HeatMultiplier(this) : 1f;
                    EconomyAndHeatManager.Instance.AddHeat(
                        heatGeneratedPerTick * heatMult);
                }
            }
            // Tahap 26: operasi terus-menerus mengauskan kondisi;
            // bangunan penghasil Heat (lab dsb.) aus lebih cepat.
            // Pause/ditutup raid tidak aus (IsOperational di atas).
            SetStructuralCondition(StructuralCondition -
                (heatGeneratedPerTick > 0f ? WearPerSecondHot
                                          : WearPerSecondCalm) *
                deltaTime);
            // Efisiensi di bawah kondisi 50% memperlambat siklus
            // kerja nyata (produksi, cuci, pendapatan legal, kemas).
            OnBuildingTick(deltaTime * EfficiencyMultiplier);
            RefreshLabel();
        }

        /// <summary>Logika khusus tiap jenis bangunan.</summary>
        protected virtual void OnBuildingTick(float deltaTime) { }

        /// <summary>Teks status di atas bangunan (nama + isi).</summary>
        protected virtual string StatusText => buildingName + LevelTag;

        /// <summary>Penanda level di label, mis. " Lv2".</summary>
        protected string LevelTag => " Lv" + Level;

        /// <summary>Baris letnan bertugas di label (Tahap 12), "" bila kosong.</summary>
        protected string LieutenantTag
        {
            get
            {
                var sys = LieutenantSystem.Instance;
                if (sys == null) return "";
                int i = sys.LieutenantAt(this);
                if (i < 0) return "";
                // Nama pendek tanpa julukan agar muat di badge label.
                string name = LieutenantSystem.Definitions[i].name;
                int q1 = name.IndexOf('"');
                int q2 = name.LastIndexOf('"');
                if (q1 >= 0 && q2 > q1)
                    name = (name.Substring(0, q1) +
                            name.Substring(q2 + 1)).Replace("  ", " ").Trim();
                return "\nLetnan: " + name;
            }
        }

        /// <summary>Daftarkan ke EconomyAndHeatManager (dipanggil saat placement).</summary>
        public void RegisterBuilding()
        {
            IsPlaced = true;
            EnsureLabel();
            RefreshLabel();
            if (EconomyAndHeatManager.Instance != null)
                EconomyAndHeatManager.Instance.RegisterBuilding(this);
        }

        void OnDestroy()
        {
            if (EconomyAndHeatManager.Instance != null)
                EconomyAndHeatManager.Instance.UnregisterBuilding(this);
        }

        /// <summary>
        /// Titik bongkar-muat truk kurir: sisi footprint terdekat dari
        /// posisi asal yang tidak masuk footprint bangunan lain (diperluas
        /// radius agen + margin), digeser keluar sejauh clearance agar
        /// truk tidak menempel/menembus bangunan.
        /// </summary>
        public Vector3 DockPoint(Vector3 from,
                                 IReadOnlyList<BuildingBase> buildings = null,
                                 float clearance = 1.8f)
        {
            Vector3 c = transform.position;
            float hx = footprint.x * 0.5f + clearance;
            float hz = footprint.y * 0.5f + clearance;
            Vector3[] candidates =
            {
                new Vector3(c.x, 0f, c.z - hz),
                new Vector3(c.x, 0f, c.z + hz),
                new Vector3(c.x - hx, 0f, c.z),
                new Vector3(c.x + hx, 0f, c.z),
            };
            Vector3 best = candidates[0];
            float bestScore = float.MaxValue;
            foreach (Vector3 cand in candidates)
            {
                Vector3 p = cand;
                p.x = Mathf.Clamp(p.x, -590f, 590f); // peta 1200x1200
                p.z = Mathf.Clamp(p.z, -590f, 590f);
                float score = Vector3.Distance(from, p);
                // Bonus besar bila cell di sisi ini adalah jalan, bonus
                // kecil bila tetangganya juga jalan (skor kecil = menang).
                Vector2Int cell = RoadNetwork.CellOf(p);
                if (RoadNetwork.KindOf(cell) != RoadNetwork.RoadKind.None)
                    score -= 100f;
                for (int i = -1; i <= 1; i++)
                for (int j = -1; j <= 1; j++)
                    if (RoadNetwork.KindOf(cell + new Vector2Int(i, j)) !=
                        RoadNetwork.RoadKind.None)
                        score -= 2f;
                if (buildings != null)
                    foreach (BuildingBase other in buildings)
                    {
                        if (other == null || other == this || !other.IsPlaced) continue;
                        Vector3 oc = other.transform.position;
                        if (Mathf.Abs(p.x - oc.x) < other.footprint.x * 0.5f + 1.3f &&
                            Mathf.Abs(p.z - oc.z) < other.footprint.y * 0.5f + 1.3f)
                            score += 1000f; // sisi ini terhalang bangunan lain
                    }
                if (score < bestScore) { bestScore = score; best = p; }
            }
            return best;
        }

        /// <summary>
        /// Pin bulat minimalis world-space (peta kontinu):
        /// lingkaran gelap obsidian bingkai tipis emas, ikon
        /// kategori putih tajam (bentuk prosedural, bukan emoji),
        /// angka stok kecil di bawah ikon, ekor pin ke bangunan.
        /// Tanpa kotak teks panjang; nama/detail tetap di panel
        /// Inspector saat tap. Bingkai berubah merah saat raid,
        /// kuning saat pause/rusak.
        /// </summary>
        void EnsureLabel()
        {
            if (_label != null) return;
            EnsurePinAssets();
            var go = new GameObject("LabelBangunan");
            go.transform.SetParent(transform, false);
            go.transform.localPosition =
                new Vector3(0f, labelHeight + 1.2f, 0f);
            // Cakram gelap + bingkai tipis.
            PinPart(go.transform, _pinDiscMesh, "PinLingkaran",
                new Vector3(0f, 0f, 0.10f), Vector3.one, _pinDiscMat);
            _pinRing = PinPart(go.transform, _pinRingMesh,
                "PinBingkai", new Vector3(0f, 0f, 0.06f),
                Vector3.one, _pinRingGold)
                .GetComponent<Renderer>();
            // Ekor pin segitiga menunjuk bangunan.
            var tail = PinPart(go.transform, _pinTriMesh, "PinEkor",
                new Vector3(0f, -2.35f, 0.10f),
                new Vector3(1.1f, 1.5f, 1f), _pinDiscMat);
            tail.transform.localRotation =
                Quaternion.Euler(0f, 0f, 180f);
            BuildPinIcon(go.transform);
            // Angka stok kecil (TextMesh, putih tegas).
            var textGo = new GameObject("PinStok");
            textGo.transform.SetParent(go.transform, false);
            textGo.transform.localPosition =
                new Vector3(0f, -0.95f, -0.08f);
            _label = textGo.AddComponent<TextMesh>();
            _label.fontSize = 64;
            _label.characterSize = 0.11f;
            _label.anchor = TextAnchor.MiddleCenter;
            _label.alignment = TextAlignment.Center;
            _label.color = new Color(0.96f, 0.96f, 0.94f);
            _label.fontStyle = FontStyle.Bold;
        }

        static void EnsurePinAssets()
        {
            if (_pinDiscMesh != null) return;
            _pinDiscMesh = DiscMesh(1.85f, 28);
            _pinRingMesh = RingMesh(1.85f, 2.04f, 28);
            _pinTriMesh = TriMesh();
            _pinSquareMesh = SquareMesh();
            _pinDiscMat = PinMat(new Color(0.055f, 0.06f, 0.075f, 0.92f),
                true);
            _pinRingGold = PinMat(new Color(0.83f, 0.69f, 0.22f),
                false);
            _pinRingRed = PinMat(new Color(0.85f, 0.25f, 0.20f),
                false);
            _pinRingAmber = PinMat(new Color(0.95f, 0.68f, 0.18f),
                false);
            _pinIconMat = PinMat(new Color(0.97f, 0.97f, 0.95f),
                false);
        }

        static Material PinMat(Color c, bool transparent)
        {
            var m = new Material(
                Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Smoothness", 0.18f);
            m.SetFloat("_Cull", 0f); // dua sisi (billboard)
            if (transparent)
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend",
                    (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend",
                    (float)UnityEngine.Rendering.BlendMode
                        .OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.renderQueue =
                    (int)UnityEngine.Rendering.RenderQueue.Transparent;
            }
            m.enableInstancing = true;
            return m;
        }

        static Mesh DiscMesh(float radius, int seg)
        {
            var verts = new List<Vector3> { Vector3.zero };
            var tris = new List<int>();
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * radius,
                                      Mathf.Sin(a) * radius, 0f));
            }
            for (int i = 0; i < seg; i++)
            {
                tris.Add(0);
                tris.Add(1 + (i + 1) % seg);
                tris.Add(1 + i);
            }
            var mesh = new Mesh { name = "PinDisc" };
            mesh.SetVertices(verts);
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh RingMesh(float inner, float outer, int seg)
        {
            var verts = new List<Vector3>();
            var tris = new List<int>();
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                verts.Add(new Vector3(Mathf.Cos(a) * inner,
                                      Mathf.Sin(a) * inner, 0f));
                verts.Add(new Vector3(Mathf.Cos(a) * outer,
                                      Mathf.Sin(a) * outer, 0f));
            }
            for (int i = 0; i < seg; i++)
            {
                int a = i * 2, b = ((i + 1) % seg) * 2;
                tris.Add(a); tris.Add(b); tris.Add(a + 1);
                tris.Add(a + 1); tris.Add(b); tris.Add(b + 1);
            }
            var mesh = new Mesh { name = "PinRing" };
            mesh.SetVertices(verts);
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh TriMesh()
        {
            var mesh = new Mesh { name = "PinTri" };
            mesh.SetVertices(new List<Vector3>
            {
                new Vector3(-0.5f, -0.42f, 0f),
                new Vector3(0.5f, -0.42f, 0f),
                new Vector3(0f, 0.55f, 0f),
            });
            mesh.triangles = new[] { 0, 1, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh SquareMesh()
        {
            var mesh = new Mesh { name = "PinSquare" };
            mesh.SetVertices(new List<Vector3>
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),
                new Vector3(-0.5f, 0.5f, 0f),
            });
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        GameObject PinPart(Transform parent, Mesh mesh, string name,
                           Vector3 pos, Vector3 scale, Material mat,
                           float rollDeg = 0f)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.transform.localRotation =
                Quaternion.Euler(0f, 0f, rollDeg);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode =
                UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return go;
        }

        /// <summary>Ikon kategori putih dari bentuk dasar.</summary>
        void BuildPinIcon(Transform pin)
        {
            string n = buildingName ?? "";
            Vector3 c = new Vector3(0f, 0.42f, -0.06f);
            if (n.Contains("Farm") || n.Contains("Avocado"))
            {
                // Daun: elips miring + tangkai.
                PinPart(pin, _pinDiscMesh, "IkonDaun", c,
                    new Vector3(0.42f, 0.72f, 1f), _pinIconMat, -38f);
                PinPart(pin, _pinSquareMesh, "IkonTangkai",
                    c + new Vector3(-0.42f, -0.62f, 0f),
                    new Vector3(0.13f, 0.55f, 1f), _pinIconMat, -38f);
            }
            else if (n.Contains("Lab"))
            {
                // Labu erlenmeyer: segitiga + leher.
                PinPart(pin, _pinTriMesh, "IkonLabu",
                    c + new Vector3(0f, -0.18f, 0f),
                    new Vector3(1.5f, 1.35f, 1f), _pinIconMat);
                PinPart(pin, _pinSquareMesh, "IkonLeherLabu",
                    c + new Vector3(0f, 0.62f, 0f),
                    new Vector3(0.34f, 0.5f, 1f), _pinIconMat);
            }
            else if (n.Contains("Warehouse") ||
                     n.Contains("Packaging") ||
                     n.Contains("Freight"))
            {
                // Peti: kotak + garis silang gelap.
                PinPart(pin, _pinSquareMesh, "IkonPeti", c,
                    new Vector3(1.35f, 1.35f, 1f), _pinIconMat);
                PinPart(pin, _pinSquareMesh, "IkonPetiGaris", c +
                    new Vector3(0f, 0f, -0.02f),
                    new Vector3(1.35f, 0.16f, 1f), _pinDiscMat);
                PinPart(pin, _pinSquareMesh, "IkonPetiGaris", c +
                    new Vector3(0f, 0f, -0.02f),
                    new Vector3(0.16f, 1.35f, 1f), _pinDiscMat);
            }
            else if (n.Contains("Laundromat") ||
                     n.Contains("Water"))
            {
                // Tetes air: lingkaran + segitiga atas.
                PinPart(pin, _pinDiscMesh, "IkonTetes",
                    c + new Vector3(0f, -0.28f, 0f),
                    new Vector3(0.42f, 0.42f, 1f), _pinIconMat);
                PinPart(pin, _pinTriMesh, "IkonTetesAtas",
                    c + new Vector3(0f, 0.38f, 0f),
                    new Vector3(0.95f, 1.05f, 1f), _pinIconMat);
            }
            else if (n.Contains("Safe") || n.Contains("House"))
            {
                // Rumah: badan + atap segitiga.
                PinPart(pin, _pinSquareMesh, "IkonRumah",
                    c + new Vector3(0f, -0.32f, 0f),
                    new Vector3(1.15f, 0.95f, 1f), _pinIconMat);
                PinPart(pin, _pinTriMesh, "IkonAtapRumah",
                    c + new Vector3(0f, 0.42f, 0f),
                    new Vector3(1.65f, 0.95f, 1f), _pinIconMat);
            }
            else if (n.Contains("Crypto"))
            {
                PinPart(pin, _pinSquareMesh, "IkonBerlian", c,
                    new Vector3(1.15f, 1.15f, 1f), _pinIconMat, 45f);
            }
            else if (n.Contains("Fire"))
            {
                // Api: dua segitiga bertumpuk.
                PinPart(pin, _pinTriMesh, "IkonApi", c,
                    new Vector3(1.25f, 1.7f, 1f), _pinIconMat);
                PinPart(pin, _pinTriMesh, "IkonApiDalam",
                    c + new Vector3(0.22f, -0.25f, -0.02f),
                    new Vector3(0.7f, 1.0f, 1f), _pinDiscMat);
            }
            else if (n.Contains("Dock") || n.Contains("Cove"))
            {
                // Jangkar: tiang + palang + cincin bawah.
                PinPart(pin, _pinSquareMesh, "IkonJangkarTiang", c,
                    new Vector3(0.2f, 1.55f, 1f), _pinIconMat);
                PinPart(pin, _pinSquareMesh, "IkonJangkarPalang",
                    c + new Vector3(0f, 0.42f, 0f),
                    new Vector3(1.05f, 0.2f, 1f), _pinIconMat);
                PinPart(pin, _pinRingMesh, "IkonJangkarCincin",
                    c + new Vector3(0f, -0.62f, 0f),
                    new Vector3(0.34f, 0.34f, 1f), _pinIconMat);
            }
            else if (n.Contains("Drone") || n.Contains("Air") ||
                     n.Contains("Helipad") || n.Contains("Media"))
            {
                // Sinyal/terbang: segitiga naik + titik.
                PinPart(pin, _pinTriMesh, "IkonTerbang",
                    c + new Vector3(0f, 0.15f, 0f),
                    new Vector3(1.45f, 1.25f, 1f), _pinIconMat);
                PinPart(pin, _pinDiscMesh, "IkonTitikSinyal",
                    c + new Vector3(0f, -0.72f, 0f),
                    new Vector3(0.16f, 0.16f, 1f), _pinIconMat);
            }
            else if (n.Contains("Street") || n.Contains("Gas") ||
                     n.Contains("Nightclub") ||
                     n.Contains("Textile"))
            {
                // Bintang toko: dua kotak bersilang 45 derajat.
                PinPart(pin, _pinSquareMesh, "IkonBintang", c,
                    new Vector3(1.25f, 1.25f, 1f), _pinIconMat);
                PinPart(pin, _pinSquareMesh, "IkonBintang2", c,
                    new Vector3(1.25f, 1.25f, 1f), _pinIconMat, 45f);
            }
            else
            {
                // Pabrik: badan + cerobong.
                PinPart(pin, _pinSquareMesh, "IkonPabrik",
                    c + new Vector3(-0.12f, -0.3f, 0f),
                    new Vector3(1.35f, 0.95f, 1f), _pinIconMat);
                PinPart(pin, _pinSquareMesh, "IkonCerobong",
                    c + new Vector3(0.52f, 0.42f, 0f),
                    new Vector3(0.34f, 1.0f, 1f), _pinIconMat);
            }
        }

        /// <summary>Detail penuh bangunan: hanya panel Inspector
        /// saat tap, bukan label world-space.</summary>
        public string DetailText => StatusText;

        /// <summary>Angka stok untuk pin; -1 = tampilkan level.</summary>
        int PinStock
        {
            get
            {
                if (this is ProductionBuilding prod)
                    return prod.StoredGoods + prod.StoredInput;
                if (this is WarehouseBuilding wh)
                    return wh.StoredGoods;
                if (this is PackagingAndConcealment pack)
                    return pack.StoredInput + pack.StoredConcealed;
                return -1;
            }
        }

        void RefreshLabel()
        {
            if (_label == null) return;
            int stock = PinStock;
            _label.text = stock >= 0 ? stock.ToString() : "Lv" + Level;
            if (_pinRing != null)
                _pinRing.sharedMaterial = IsRaidDisabled
                    ? _pinRingRed
                    : (IsPaused || StructuralCondition < 70f)
                        ? _pinRingAmber : _pinRingGold;
            // Kualifikasi penuh: namespace GameTycoon.Camera
            // menabrak tipe UnityEngine.Camera di proyek ini.
            UnityEngine.Camera cam = UnityEngine.Camera.main;
            Transform pin = _label.transform.parent;
            if (cam == null)
            {
                if (pin.gameObject.activeSelf)
                    pin.gameObject.SetActive(false);
                return;
            }
            pin.rotation = cam.transform.rotation;
            // Pin tidak menimpa HUD: sembunyi di zona tombol
            // bawah / di luar layar (ambang relatif RenderTexture).
            Vector3 screen = cam.WorldToScreenPoint(pin.position);
            bool inTopHud = screen.y >= cam.pixelHeight * 0.90f;
            bool offscreen = screen.z < 0f || screen.x < 0f ||
                             screen.x > cam.pixelWidth ||
                             screen.y < cam.pixelHeight * 0.13f;
            bool visible = !inTopHud && !offscreen;
            if (pin.gameObject.activeSelf != visible)
                pin.gameObject.SetActive(visible);
        }

        /// <summary>Nonaktifkan/aktifkan lagi bangunan (raid polisi).</summary>
        public void SetRaidDisabled(bool disabled)
        {
            if (IsRaidDisabled == disabled) return;
            IsRaidDisabled = disabled;

            if (_renderers == null)
            {
                // Hanya renderer badan bangunan, bukan pin label.
                var list = new List<Renderer>();
                foreach (Renderer r in GetComponentsInChildren<Renderer>())
                    if (r.GetComponent<TextMesh>() == null &&
                        !r.gameObject.name.StartsWith("Pin") &&
                        !r.gameObject.name.StartsWith("Ikon"))
                        list.Add(r);
                _renderers = list.ToArray();
                _originalMaterials = new Material[_renderers.Length];
                for (int i = 0; i < _renderers.Length; i++)
                    _originalMaterials[i] = _renderers[i].sharedMaterial;
            }

            if (disabled)
            {
                if (_raidMaterial == null)
                {
                    _raidMaterial = new Material(
                        Shader.Find("Universal Render Pipeline/Lit"));
                    _raidMaterial.SetColor("_BaseColor",
                        new Color(0.22f, 0.22f, 0.24f)); // abu gelap
                }
                foreach (Renderer r in _renderers)
                    r.sharedMaterial = _raidMaterial;
            }
            else
            {
                for (int i = 0; i < _renderers.Length; i++)
                    _renderers[i].sharedMaterial = _originalMaterials[i];
            }
        }
    }
}
