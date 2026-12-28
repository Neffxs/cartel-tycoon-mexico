using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace GameTycoon.Core
{
    /// <summary>Fase hari Tahap 33 (dari fraksi hari buku harian).</summary>
    public enum DayPhase
    {
        Night = 0,        // malam
        Morning = 1,      // pagi
        HotAfternoon = 2, // siang panas gurun
        Dusk = 3,         // senja
    }

    /// <summary>
    /// Tahap 33: Siklus Siang-Malam &amp; Badai Pasir Gurun
    /// (Dynamic Weather).
    ///
    /// Pencahayaan URP yang sudah ada TIDAK diganti: matahari
    /// Directional Light, skybox prosedural, ambient trilight, dan
    /// fog linear Tahap 5 tetap dipakai, hanya nilainya digerakkan
    /// halus mengikuti jam hari DailyLedgerManager (1 hari = 60
    /// detik game, ikut Pause/2x/3x Tahap 31) lewat keyframe
    /// malam -> pagi -> siang panas -> senja -> malam: sudut &
    /// warna & intensitas matahari, tint/exposure skybox, ambient,
    /// dan fog diinterpolasi smoothstep antarkeyframe. Skybox
    /// dimutasi lewat salinan material runtime agar aset
    /// Env_LangitSore.mat tidak ikut berubah. WorldAmbienceSystem
    /// (Tahap 23) menyerahkan matahari ke sistem ini dan tetap
    /// mengurus asap cerobong, sirene raid, dan lampu kendaraan.
    ///
    /// BADAI PASIR GURUN (DesertSandstorm): peristiwa cuaca acak
    /// tiap 2-4 hari game, berlangsung setengah hari game, dengan
    /// ramp masuk/keluar 3 detik. Efek nyata selama badai penuh:
    /// - kecepatan kendaraan -30% (x0,70): truk/van kurir
    ///   (CourierVehicle) dan pesawat/helikopter yang sedang
    ///   terbang (AirLogisticsSystem);
    /// - jangkauan deteksi polisi menyusut -45% (x0,55): radius
    ///   pemeriksaan pos jalan raya PoliceCheckpointSystem
    ///   5,5 -> ±3,0 unit, jadi kurir lebih mudah menyelinap.
    /// Visual: fog menutup rapat berwarna pasir, matahari
    /// teredam/difus, skybox kekuningan, dan partikel debu pasir
    /// beterbangan mengikuti kamera. Banner + chip jam/cuaca +
    /// panel detail di DayNightWeatherUI. Keadaan badai (aktif,
    /// sisa waktu, jadwal berikutnya, total) disimpan
    /// SaveLoadManager ke save JSON; jam hari sendiri sudah
    /// disimpan lewat buku harian Tahap 23.
    /// </summary>
    public class DayNightCycleManager : MonoBehaviour
    {
        public static DayNightCycleManager Instance
        { get; private set; }

        /// <summary>Jeda acak antar badai pasir (hari game).</summary>
        public const int MinDaysBetweenSandstorms = 2;
        public const int MaxDaysBetweenSandstorms = 4;
        /// <summary>Lama satu badai pasir (hari game).</summary>
        public const float SandstormDurationDays = 0.5f;
        /// <summary>Ramp masuk/keluar badai (detik game).</summary>
        public const float SandstormRampSeconds = 3f;
        /// <summary>Pengali kecepatan kendaraan saat badai (-30%).</summary>
        public const float SandstormVehicleSpeedMultiplier = 0.70f;
        /// <summary>Pengali jangkauan deteksi polisi (-45%).</summary>
        public const float SandstormDetectionMultiplier = 0.55f;

        /// <summary>Fraksi hari 0..1 (0 = tengah malam).</summary>
        public float DayFraction => DailyLedgerManager.Instance != null
            ? DailyLedgerManager.Instance.DayFraction
            : DailyLedgerManager.StartDayFraction;
        /// <summary>Jam dinding game "HH:MM" dari fraksi hari.</summary>
        public string ClockText
        {
            get
            {
                float hours = DayFraction * 24f;
                int h = Mathf.FloorToInt(hours) % 24;
                int m = Mathf.FloorToInt((hours - Mathf.Floor(hours)) *
                                         60f);
                return h.ToString("D2") + ":" + m.ToString("D2");
            }
        }
        public DayPhase Phase =>
            DayFraction < 0.18f ? DayPhase.Night :
            DayFraction < 0.38f ? DayPhase.Morning :
            DayFraction < 0.70f ? DayPhase.HotAfternoon :
            DayFraction < 0.88f ? DayPhase.Dusk : DayPhase.Night;
        public string PhaseName => PhaseNameOf(Phase);
        /// <summary>Faktor terang matahari hasil siklus 0..1.</summary>
        public float SunFactor { get; private set; } = 1f;
        /// <summary>Sudut elevasi matahari sekarang (derajat).</summary>
        public float SunPitch { get; private set; }
        /// <summary>Azimut matahari sekarang (derajat).</summary>
        public float SunYaw { get; private set; }

        public bool SandstormActive { get; private set; }
        /// <summary>Intensitas badai 0..1 (ramp halus).</summary>
        public float SandstormIntensity { get; private set; }
        public float SandstormSecondsLeft { get; private set; }
        public float NextSandstormSecondsLeft { get; private set; }
        public int TotalSandstorms { get; private set; }
        public string LastEventText { get; private set; } =
            "Cuaca cerah di gurun Meksiko.";
        public float SandstormDaysLeft => SandstormSecondsLeft /
            DailyLedgerManager.DayLengthSeconds;
        public float NextSandstormDaysLeft =>
            NextSandstormSecondsLeft /
            DailyLedgerManager.DayLengthSeconds;
        /// <summary>Partikel debu pasir hidup sekarang (bukti visual).</summary>
        public int DustParticleCount =>
            _dust != null ? _dust.particleCount : 0;

        // ------------------------------------------------ tuas efek nyata
        /// <summary>Pengali kecepatan kendaraan yang berlaku.</summary>
        public float VehicleSpeedMultiplier => Mathf.Lerp(1f,
            SandstormVehicleSpeedMultiplier, SandstormIntensity);
        /// <summary>Pengali jangkauan deteksi polisi yang berlaku.</summary>
        public float PoliceDetectionMultiplier => Mathf.Lerp(1f,
            SandstormDetectionMultiplier, SandstormIntensity);

        /// <summary>Pengali kecepatan aman-null untuk kendaraan lama.</summary>
        public static float CurrentVehicleSpeedMultiplier =>
            Instance != null ? Instance.VehicleSpeedMultiplier : 1f;
        /// <summary>Pengali deteksi aman-null untuk pos polisi lama.</summary>
        public static float CurrentPoliceDetectionMultiplier =>
            Instance != null ? Instance.PoliceDetectionMultiplier : 1f;

        public event Action OnWeatherChanged;
        public event Action OnSandstormStarted;
        public event Action OnSandstormEnded;

        // ------------------------------------------------------ keyframe
        struct Key
        {
            public float at;          // fraksi hari
            public float pitch, yaw;  // sudut matahari
            public float intensity;
            public Color sunColor;
            public Color skyTint;
            public Color groundColor;
            public float exposure;
            public Color ambientSky, ambientEquator, ambientGround;
            public Color fogColor;
            public float fogStart, fogEnd;
        }

        static readonly Key[] Keys =
        {
            // Tengah malam: cahaya bulan biru redup.
            new Key { at = 0.00f, pitch = 14f, yaw = 120f,
                intensity = 0.38f,
                sunColor = new Color(0.45f, 0.58f, 0.95f),
                skyTint = new Color(0.05f, 0.09f, 0.22f),
                groundColor = new Color(0.08f, 0.07f, 0.10f),
                exposure = 0.52f,
                ambientSky = new Color(0.08f, 0.12f, 0.26f),
                ambientEquator = new Color(0.14f, 0.13f, 0.16f),
                ambientGround = new Color(0.07f, 0.06f, 0.07f),
                fogColor = new Color(0.10f, 0.13f, 0.24f),
                fogStart = 224f, fogEnd = 704f },
            // Menjelang fajar, masih malam.
            new Key { at = 0.16f, pitch = 10f, yaw = -130f,
                intensity = 0.34f,
                sunColor = new Color(0.45f, 0.58f, 0.95f),
                skyTint = new Color(0.07f, 0.11f, 0.26f),
                groundColor = new Color(0.10f, 0.08f, 0.10f),
                exposure = 0.55f,
                ambientSky = new Color(0.10f, 0.14f, 0.30f),
                ambientEquator = new Color(0.18f, 0.15f, 0.17f),
                ambientGround = new Color(0.08f, 0.07f, 0.07f),
                fogColor = new Color(0.14f, 0.16f, 0.28f),
                fogStart = 224f, fogEnd = 720f },
            // Matahari terbit: oranye muda dari timur.
            new Key { at = 0.22f, pitch = 16f, yaw = -112f,
                intensity = 0.90f,
                sunColor = new Color(1f, 0.62f, 0.38f),
                skyTint = new Color(0.55f, 0.58f, 0.80f),
                groundColor = new Color(0.62f, 0.44f, 0.30f),
                exposure = 0.95f,
                ambientSky = new Color(0.34f, 0.42f, 0.62f),
                ambientEquator = new Color(0.66f, 0.48f, 0.34f),
                ambientGround = new Color(0.36f, 0.26f, 0.18f),
                fogColor = new Color(0.92f, 0.68f, 0.50f),
                fogStart = 256f, fogEnd = 784f },
            // Pagi cerah.
            new Key { at = 0.32f, pitch = 38f, yaw = -84f,
                intensity = 1.55f,
                sunColor = new Color(1f, 0.90f, 0.74f),
                skyTint = new Color(0.42f, 0.62f, 0.88f),
                groundColor = new Color(0.70f, 0.53f, 0.36f),
                exposure = 1.12f,
                ambientSky = new Color(0.40f, 0.52f, 0.72f),
                ambientEquator = new Color(0.70f, 0.56f, 0.42f),
                ambientGround = new Color(0.42f, 0.31f, 0.21f),
                fogColor = new Color(0.90f, 0.76f, 0.58f),
                fogStart = 272f, fogEnd = 832f },
            // Siang panas gurun: matahari tinggi, cahaya putih-kuning.
            new Key { at = 0.50f, pitch = 62f, yaw = -38f,
                intensity = 1.95f,
                sunColor = new Color(1f, 0.95f, 0.82f),
                skyTint = new Color(0.36f, 0.60f, 0.92f),
                groundColor = new Color(0.76f, 0.58f, 0.38f),
                exposure = 1.22f,
                ambientSky = new Color(0.42f, 0.50f, 0.66f),
                ambientEquator = new Color(0.76f, 0.62f, 0.45f),
                ambientGround = new Color(0.46f, 0.34f, 0.22f),
                fogColor = new Color(0.94f, 0.80f, 0.60f),
                fogStart = 288f, fogEnd = 864f },
            // Sore hangat (dekat tampilan sore Tahap 5).
            new Key { at = 0.68f, pitch = 38f, yaw = 6f,
                intensity = 1.70f,
                sunColor = new Color(1f, 0.886f, 0.69f) /* #FFE2B0 */,
                skyTint = new Color(0.45f, 0.60f, 0.82f),
                groundColor = new Color(0.72f, 0.54f, 0.36f),
                exposure = 1.15f,
                ambientSky = new Color(0.40f, 0.50f, 0.68f),
                ambientEquator = new Color(0.70f, 0.56f, 0.42f),
                ambientGround = new Color(0.42f, 0.30f, 0.20f),
                fogColor = new Color(0.93f, 0.77f, 0.57f),
                fogStart = 272f, fogEnd = 832f },
            // Senja: matahari rendah barat, oranye-merah.
            new Key { at = 0.78f, pitch = 15f, yaw = 48f,
                intensity = 0.85f,
                sunColor = new Color(1f, 0.50f, 0.28f),
                skyTint = new Color(0.42f, 0.36f, 0.62f),
                groundColor = new Color(0.52f, 0.34f, 0.24f),
                exposure = 0.90f,
                ambientSky = new Color(0.28f, 0.30f, 0.52f),
                ambientEquator = new Color(0.62f, 0.38f, 0.28f),
                ambientGround = new Color(0.30f, 0.21f, 0.16f),
                fogColor = new Color(0.88f, 0.55f, 0.38f),
                fogStart = 240f, fogEnd = 768f },
            // Malam turun.
            new Key { at = 0.86f, pitch = 10f, yaw = 92f,
                intensity = 0.40f,
                sunColor = new Color(0.50f, 0.62f, 0.98f),
                skyTint = new Color(0.06f, 0.10f, 0.24f),
                groundColor = new Color(0.09f, 0.08f, 0.10f),
                exposure = 0.52f,
                ambientSky = new Color(0.09f, 0.13f, 0.28f),
                ambientEquator = new Color(0.16f, 0.14f, 0.17f),
                ambientGround = new Color(0.07f, 0.06f, 0.07f),
                fogColor = new Color(0.12f, 0.14f, 0.26f),
                fogStart = 224f, fogEnd = 710f },
            // Tengah malam lagi (sama dengan keyframe 0 agar mulus).
            new Key { at = 1.00f, pitch = 14f, yaw = 120f,
                intensity = 0.38f,
                sunColor = new Color(0.45f, 0.58f, 0.95f),
                skyTint = new Color(0.05f, 0.09f, 0.22f),
                groundColor = new Color(0.08f, 0.07f, 0.10f),
                exposure = 0.52f,
                ambientSky = new Color(0.08f, 0.12f, 0.26f),
                ambientEquator = new Color(0.14f, 0.13f, 0.16f),
                ambientGround = new Color(0.07f, 0.06f, 0.07f),
                fogColor = new Color(0.10f, 0.13f, 0.24f),
                fogStart = 224f, fogEnd = 704f },
        };

        Light _sun;
        Material _skyOriginal;
        Material _skyInstance;
        ParticleSystem _dust;
        bool _initialized;
        float _uiTimer;

        void Awake() => Init();

        /// <summary>
        /// Inisialisasi singleton (juga dipanggil perekam). Sengaja
        /// TIDAK menerapkan pencahayaan di sini agar Setup editor
        /// yang menyimpan scene tidak ikut menyimpan salinan
        /// skybox runtime; pencahayaan diterapkan Tick/ApplyNow.
        /// </summary>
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
            if (!SandstormActive && NextSandstormSecondsLeft <= 0f)
                ScheduleNextSandstorm();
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
        /// Majukan cuaca. Di game dipanggil Update (deltaTime
        /// dunia: ikut Pause/2x/3x); perekam preview manual.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            if (SandstormActive)
            {
                SandstormSecondsLeft -= deltaTime;
                if (SandstormSecondsLeft <= 0f) EndSandstorm();
            }
            else
            {
                NextSandstormSecondsLeft -= deltaTime;
                if (NextSandstormSecondsLeft <= 0f)
                    StartSandstorm(SandstormDurationDays);
            }
            float target = SandstormActive ? 1f : 0f;
            SandstormIntensity = Mathf.MoveTowards(
                SandstormIntensity, target,
                deltaTime / SandstormRampSeconds);
            ApplyLighting();
            TickDust(deltaTime);
            _uiTimer += deltaTime;
            if (_uiTimer >= 0.5f)
            {
                _uiTimer = 0f;
                OnWeatherChanged?.Invoke();
            }
        }

        /// <summary>Terapkan pencahayaan jam sekarang seketika.</summary>
        public void ApplyNow() => ApplyLighting();

        void ScheduleNextSandstorm()
        {
            float days = UnityEngine.Random.Range(
                MinDaysBetweenSandstorms,
                MaxDaysBetweenSandstorms + 1);
            NextSandstormSecondsLeft = days *
                DailyLedgerManager.DayLengthSeconds;
        }

        /// <summary>Mulai badai pasir sekarang (jadwal acak).</summary>
        public bool StartSandstorm(float durationDays)
        {
            if (durationDays <= 0f) return false;
            SandstormActive = true;
            SandstormSecondsLeft = durationDays *
                DailyLedgerManager.DayLengthSeconds;
            NextSandstormSecondsLeft = 0f;
            TotalSandstorms++;
            LastEventText = "BADAI PASIR GURUN — kecepatan " +
                "kendaraan -30%, jangkauan deteksi polisi -45%.";
            Debug.Log("TAHAP33_BADAI_MULAI durasiHari=" +
                      durationDays.ToString("F2") +
                      " total=" + TotalSandstorms);
            OnSandstormStarted?.Invoke();
            OnWeatherChanged?.Invoke();
            return true;
        }

        /// <summary>
        /// Paksa badai mulai sekarang. Hanya perekam
        /// preview/pengujian; game normal memakai jadwal acak.
        /// </summary>
        public bool ForceSandstorm(
            float durationDays = SandstormDurationDays) =>
            StartSandstorm(durationDays);

        /// <summary>
        /// Atur jadwal badai berikutnya (hari dari sekarang).
        /// Hanya perekam preview/pengujian.
        /// </summary>
        public void SetNextSandstormInDays(float days)
        {
            if (SandstormActive) return;
            NextSandstormSecondsLeft = Mathf.Max(0.01f, days) *
                DailyLedgerManager.DayLengthSeconds;
            OnWeatherChanged?.Invoke();
        }

        /// <summary>Akhiri badai, jadwalkan berikutnya 2-4 hari.</summary>
        public void EndSandstorm()
        {
            if (!SandstormActive) return;
            SandstormActive = false;
            SandstormSecondsLeft = 0f;
            ScheduleNextSandstorm();
            LastEventText = "Badai pasir reda. Cuaca cerah lagi; " +
                "badai berikutnya tak terjadwal (" +
                MinDaysBetweenSandstorms + "-" +
                MaxDaysBetweenSandstorms + " hari).";
            Debug.Log("TAHAP33_BADAI_SELESAI berikutnyaHari=" +
                      NextSandstormDaysLeft.ToString("F1"));
            OnSandstormEnded?.Invoke();
            OnWeatherChanged?.Invoke();
        }

        // ---------------------------------------------------- pencahayaan
        void CaptureSunAndSky()
        {
            if (_sun == null)
            {
                foreach (var light in FindObjectsByType<Light>(
                             FindObjectsSortMode.None))
                {
                    if (light.type != LightType.Directional) continue;
                    _sun = light;
                    break;
                }
            }
            if (_skyInstance == null && RenderSettings.skybox != null)
            {
                // Salinan runtime: aset skybox Tahap 5 tidak diubah.
                _skyOriginal = RenderSettings.skybox;
                _skyInstance = new Material(_skyOriginal)
                {
                    name = _skyOriginal.name + " (siklus Tahap 33)",
                };
                RenderSettings.skybox = _skyInstance;
            }
        }

        /// <summary>
        /// Interpolasi keyframe jam sekarang lalu terapkan ke
        /// matahari/skybox/ambient/fog, ditimpa efek badai pasir
        /// sebanding intensitasnya.
        /// </summary>
        void ApplyLighting()
        {
            CaptureSunAndSky();
            float f = Mathf.Repeat(DayFraction, 1f);
            int i = 0;
            while (i < Keys.Length - 2 && f > Keys[i + 1].at) i++;
            Key a = Keys[i], b = Keys[i + 1];
            float t = Mathf.Clamp01((f - a.at) /
                                    Mathf.Max(0.0001f, b.at - a.at));
            t = t * t * (3f - 2f * t); // smoothstep: transisi halus

            float pitch = Mathf.Lerp(a.pitch, b.pitch, t);
            float yaw = Mathf.LerpAngle(a.yaw, b.yaw, t);
            float intensity = Mathf.Lerp(a.intensity, b.intensity, t);
            Color sunColor = Color.Lerp(a.sunColor, b.sunColor, t);
            Color skyTint = Color.Lerp(a.skyTint, b.skyTint, t);
            Color ground = Color.Lerp(a.groundColor, b.groundColor, t);
            float exposure = Mathf.Lerp(a.exposure, b.exposure, t);
            Color ambSky = Color.Lerp(a.ambientSky, b.ambientSky, t);
            Color ambEq = Color.Lerp(a.ambientEquator,
                                     b.ambientEquator, t);
            Color ambGround = Color.Lerp(a.ambientGround,
                                         b.ambientGround, t);
            Color fog = Color.Lerp(a.fogColor, b.fogColor, t);
            float fogStart = Mathf.Lerp(a.fogStart, b.fogStart, t);
            float fogEnd = Mathf.Lerp(a.fogEnd, b.fogEnd, t);

            // Badai pasir (rombak): HANYA tint hangat ringan +
            // partikel debu (TickDust). Fog TIDAK ditebalkan —
            // dulu fogStart 16/fogEnd 88 menutupi peta; sekarang
            // fog harian dipertahankan (peta 100% jelas terbaca),
            // matahari hanya sedikit teredam.
            float s = SandstormIntensity;
            if (s > 0f)
            {
                var sand = new Color(0.92f, 0.76f, 0.55f);
                intensity *= Mathf.Lerp(1f, 0.88f, s);
                sunColor = Color.Lerp(sunColor,
                    new Color(1f, 0.80f, 0.55f), s * 0.6f);
                skyTint = Color.Lerp(skyTint, sand, s * 0.35f);
                exposure = Mathf.Lerp(exposure, 0.97f, s);
                ambSky = Color.Lerp(ambSky, sand, s * 0.30f);
                // fog/fogStart/fogEnd: tidak diubah sama sekali.
            }

            SunPitch = pitch;
            SunYaw = yaw;
            SunFactor = Mathf.Clamp01(intensity / 1.95f);
            if (_sun != null)
            {
                _sun.transform.rotation =
                    Quaternion.Euler(pitch, yaw, 0f);
                _sun.intensity = intensity;
                _sun.color = sunColor;
                if (RenderSettings.sun != _sun)
                    RenderSettings.sun = _sun;
            }
            if (_skyInstance != null)
            {
                if (_skyInstance.HasProperty("_SkyTint"))
                    _skyInstance.SetColor("_SkyTint", skyTint);
                if (_skyInstance.HasProperty("_GroundColor"))
                    _skyInstance.SetColor("_GroundColor", ground);
                if (_skyInstance.HasProperty("_Exposure"))
                    _skyInstance.SetFloat("_Exposure", exposure);
                if (_skyInstance.HasProperty("_AtmosphereThickness"))
                    _skyInstance.SetFloat("_AtmosphereThickness",
                        Mathf.Lerp(1.35f, 2.6f, s));
            }
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ambSky;
            RenderSettings.ambientEquatorColor = ambEq;
            RenderSettings.ambientGroundColor = ambGround;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = fog;
            RenderSettings.fogStartDistance = fogStart;
            RenderSettings.fogEndDistance = fogEnd;
        }

        // --------------------------------------------------- debu pasir
        void EnsureDust()
        {
            if (_dust != null) return;
            var root = new GameObject("DebuBadaiPasir");
            root.transform.SetParent(transform, false);
            _dust = root.AddComponent<ParticleSystem>();
            _dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // fix v2 anti error duration
            var main = _dust.main;
            main.loop = true;
            main.playOnAwake = false;
            main.duration = 3f;
            main.startLifetime =
                new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            main.startSpeed =
                new ParticleSystem.MinMaxCurve(14f, 26f);
            main.startSize =
                new ParticleSystem.MinMaxCurve(0.55f, 1.5f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.88f, 0.68f, 0.42f, 0.38f),
                new Color(0.74f, 0.54f, 0.32f, 0.26f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 420;
            var shape = _dust.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(110f, 16f, 110f);
            var emission = _dust.emission;
            emission.rateOverTime = 0f;
            // Angin kencang menyamping + sedikit naik-turun.
            var velocity = _dust.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(16f);
            velocity.y = new ParticleSystem.MinMaxCurve(1f,
                new AnimationCurve(
                    new Keyframe(0f, 1.2f), new Keyframe(1f, -0.6f)));
            velocity.z = new ParticleSystem.MinMaxCurve(5f);
            var colorOverLifetime = _dust.colorOverLifetime;
            colorOverLifetime.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(Color.white, 0f),
                    new GradientColorKey(Color.white, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.9f, 0.25f),
                    new GradientAlphaKey(0f, 1f),
                });
            colorOverLifetime.color =
                new ParticleSystem.MinMaxGradient(gradient);
            var renderer = _dust.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.material = DustMaterial();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            if (Application.isPlaying) _dust.Play();
        }

        void TickDust(float deltaTime)
        {
            if (SandstormIntensity <= 0.01f && _dust == null) return;
            EnsureDust();
            // Emitter mengikuti area yang dilihat kamera agar debu
            // selalu beterbangan di depan pemain, bukan di satu titik.
            var cam = UnityEngine.Camera.main;
            if (cam == null)
                cam = FindFirstObjectByType<UnityEngine.Camera>();
            if (cam != null)
            {
                Vector3 focus = cam.transform.position +
                                cam.transform.forward * 45f;
                _dust.transform.position = new Vector3(
                    focus.x - 22f, 7f, focus.z - 8f);
            }
            var emission = _dust.emission;
            emission.rateOverTime = 130f * SandstormIntensity;
            if (Application.isPlaying)
            {
                if (!_dust.isPlaying) _dust.Play();
            }
            else
            {
                // Preview editor: majukan partikel manual.
                _dust.Simulate(deltaTime, true, false);
            }
        }

        static Material _dustMaterial;
        static Material DustMaterial()
        {
            if (_dustMaterial != null) return _dustMaterial;
            var shader = Shader.Find(
                "Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            _dustMaterial = new Material(shader);
            _dustMaterial.SetColor("_BaseColor", Color.white);
            _dustMaterial.SetColor("_Color", Color.white);
            var texture = new Texture2D(64, 64, TextureFormat.RGBA32,
                                        false);
            for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float dx = (x - 31.5f) / 31.5f;
                float dy = (y - 31.5f) / 31.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float alpha = Mathf.Clamp01(1f - d);
                alpha *= alpha;
                texture.SetPixel(x, y, new Color(1f, 1f, 1f, alpha));
            }
            texture.Apply();
            _dustMaterial.SetTexture("_BaseMap", texture);
            _dustMaterial.SetTexture("_MainTex", texture);
            // Transparan sungguhan (URP Particles/Unlit): tanpa ini
            // partikel debu tampil sebagai kotak pasir kaku.
            _dustMaterial.SetFloat("_Surface", 1f);
            _dustMaterial.SetFloat("_Blend", 0f);
            _dustMaterial.SetFloat("_SrcBlend",
                (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            _dustMaterial.SetFloat("_DstBlend",
                (float)UnityEngine.Rendering.BlendMode
                    .OneMinusSrcAlpha);
            _dustMaterial.SetFloat("_ZWrite", 0f);
            _dustMaterial.renderQueue =
                (int)UnityEngine.Rendering.RenderQueue.Transparent;
            return _dustMaterial;
        }

        // ------------------------------------------------------ teks UI
        public static string PhaseNameOf(DayPhase phase) =>
            phase == DayPhase.Morning ? "PAGI" :
            phase == DayPhase.HotAfternoon ? "SIANG PANAS" :
            phase == DayPhase.Dusk ? "SENJA" : "MALAM";

        public string WeatherName => SandstormActive
            ? "BADAI PASIR" : "CERAH";

        // ------------------------------------------------------ save/load
        /// <summary>Game baru: cerah, jadwal badai acak 2-4 hari.</summary>
        public void ResetWeather()
        {
            SandstormActive = false;
            SandstormIntensity = 0f;
            SandstormSecondsLeft = 0f;
            TotalSandstorms = 0;
            LastEventText = "Cuaca cerah di gurun Meksiko.";
            ScheduleNextSandstorm();
            ApplyLighting();
            OnWeatherChanged?.Invoke();
        }

        /// <summary>Pulihkan keadaan badai dari save JSON.</summary>
        public void RestoreState(bool sandstormActive,
                                 float sandstormSecondsLeft,
                                 float nextSandstormSecondsLeft,
                                 int totalSandstorms)
        {
            SandstormActive = sandstormActive;
            SandstormSecondsLeft = SandstormActive
                ? Mathf.Max(1f, sandstormSecondsLeft) : 0f;
            NextSandstormSecondsLeft = SandstormActive ? 0f
                : Mathf.Max(1f, nextSandstormSecondsLeft);
            // Badai yang dipulihkan langsung terasa penuh.
            SandstormIntensity = SandstormActive ? 1f : 0f;
            TotalSandstorms = Mathf.Max(0, totalSandstorms);
            LastEventText = SandstormActive
                ? "BADAI PASIR GURUN — kecepatan kendaraan -30%, " +
                  "jangkauan deteksi polisi -45%."
                : "Cuaca cerah di gurun Meksiko.";
            ApplyLighting();
            Debug.Log("TAHAP33_PULIH badai=" + SandstormActive +
                      " sisaDetik=" +
                      SandstormSecondsLeft.ToString("F0") +
                      " jadwalDetik=" +
                      NextSandstormSecondsLeft.ToString("F0") +
                      " total=" + TotalSandstorms);
            OnWeatherChanged?.Invoke();
        }
    }
}
