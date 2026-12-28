using UnityEngine;
using GameTycoon.Logistics;

namespace GameTycoon.Core
{
    /// <summary>
    /// Tahap 14: audio prosedural (tanpa file eksternal, aman komersial):
    /// gitar akustik Meksiko (petikan Karplus-Strong progresi Am-F-C-E),
    /// angin gurun (noise terfilter), mesin truk kurir, denting uang,
    /// sirene polisi saat raid. Tembakan rival tetap di RivalCartelManager
    /// dan volumenya mengikuti slider SFX di sini. Volume Musik/SFX
    /// disimpan di PlayerPrefs dan ikut save JSON.
    /// </summary>
    public class GameAudioManager : MonoBehaviour
    {
        public static GameAudioManager Instance { get; private set; }

        const string MusicKey = "vol_musik";
        const string SfxKey = "vol_sfx";
        // Cache volume: dibaca radio/mesin TIAP FRAME, jadi
        // jangan PlayerPrefs.GetFloat berulang. Dimuat sekali
        // (lazy), diperbarui SetVolumes (satu-satunya penulis,
        // termasuk restore save & slider pengaturan).
        static float _musicVolume = -1f;
        static float _sfxVolume = -1f;
        public static float MusicVolume => _musicVolume >= 0f
            ? _musicVolume
            : _musicVolume = Mathf.Clamp01(
                PlayerPrefs.GetFloat(MusicKey, 0.7f));
        public static float SfxVolume => _sfxVolume >= 0f
            ? _sfxVolume
            : _sfxVolume = Mathf.Clamp01(
                PlayerPrefs.GetFloat(SfxKey, 0.9f));

        AudioSource _music, _wind, _engine, _sfx;
        AudioClip _cashClip, _sirenClip;
        int _lastClean = -1;
        float _cashCooldown;
        bool _initialized;
        bool _subscribed;
        CourierFleet _fleet;
        float _nextFleetSearch;
        bool _appPaused;
        bool _appFocused = true;

        void Awake() => Init();

        /// <summary>Inisialisasi (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            if (_initialized) { Instance = this; ApplyVolumes(); return; }
            _initialized = true;
            Instance = this;
            _music = MakeSource(MakeGuitarLoop(), loop: true);
            _wind = MakeSource(MakeWindLoop(), loop: true);
            // Fix v2: redam dengung/buzz frekuensi tinggi di
            // speaker HP. Filter dipasang di child khusus agar
            // SFX (denting/sirene) tidak ikut teredam.
            AddLowPass(_music, 5200f);
            AddLowPass(_wind, 1400f);
            _engine = MakeSource(MakeEngineLoop(), loop: true);
            _sfx = MakeSource(null, loop: false);
            _cashClip = MakeCashChime();
            _sirenClip = MakeSiren();
            ApplyVolumes();
            if (Application.isPlaying)
            {
                _music.Play();
                _wind.Play();
                _engine.Play();
            }
            Subscribe();
        }

        static void AddLowPass(AudioSource src, float cutoff)
        {
            if (src == null) return;
            var lp = src.gameObject.AddComponent<AudioLowPassFilter>();
            lp.cutoffFrequency = cutoff;
            lp.lowpassResonanceQ = 0.7f;
        }

        AudioSource MakeSource(AudioClip clip, bool loop)
        {
            // Child per sumber: filter per-sumber tidak bocor.
            var holder = new GameObject("AudioSourceHolder");
            holder.transform.SetParent(transform, false);
            var src = holder.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = loop;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            return src;
        }

        void Subscribe()
        {
            if (_subscribed) return;
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return;
            eco.OnEconomyChanged += HandleEconomyChanged;
            eco.OnPoliceRaid += HandlePoliceRaid;
            _lastClean = eco.CleanCash;
            _subscribed = true;
        }

        void OnDestroy()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (_subscribed && eco != null)
            {
                eco.OnEconomyChanged -= HandleEconomyChanged;
                eco.OnPoliceRaid -= HandlePoliceRaid;
            }
            if (Instance == this)
            {
                Instance = null;
                // Jangan tinggalkan listener ter-pause untuk
                // scene berikutnya bila hancur saat background.
                AudioListener.pause = false;
            }
        }

        // Background: pause SEMUA audio (musik, angin, mesin,
        // SFX, radio, tembakan rival) lewat AudioListener;
        // volume Master/Musik/SFX tidak disentuh sehingga
        // resume persis mengikuti slider. Pause+Focus dua
        // sinyal: resume hanya bila keduanya sudah kembali.
        void OnApplicationPause(bool paused)
        {
            _appPaused = paused;
            ApplyBackgroundPause();
        }

        void OnApplicationFocus(bool focused)
        {
            _appFocused = focused;
            ApplyBackgroundPause();
        }

        void ApplyBackgroundPause()
        {
            AudioListener.pause = _appPaused || !_appFocused;
        }

        void HandleEconomyChanged()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return;
            // Denting uang saat CleanCash naik (laundering/penjualan).
            if (_lastClean >= 0 && eco.CleanCash > _lastClean &&
                _cashCooldown <= 0f && Application.isPlaying)
            {
                _sfx.PlayOneShot(_cashClip, 0.32f);
                _cashCooldown = 1.2f;
            }
            _lastClean = eco.CleanCash;
        }

        void HandlePoliceRaid(GameTycoon.Building.BuildingBase target)
        {
            if (Application.isPlaying) _sfx.PlayOneShot(_sirenClip, 0.45f);
            Debug.Log("TAHAP14_SIRENE raid=" +
                      (target != null ? target.buildingName : "none"));
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>
        /// Volume mesin mengikuti truk yang bergerak (perekam manual).
        /// </summary>
        public void Tick(float deltaTime)
        {
            Subscribe();
            if (_cashCooldown > 0f) _cashCooldown -= deltaTime;
            // Cache armada: FindFirstObjectByType tiap frame
            // mahal; cari lagi maks 2x/detik selama belum ada.
            if (_fleet == null &&
                Time.unscaledTime >= _nextFleetSearch)
            {
                _nextFleetSearch = Time.unscaledTime + 0.5f;
                _fleet = FindFirstObjectByType<CourierFleet>();
            }
            bool moving = false;
            if (_fleet != null)
                foreach (var c in _fleet.Couriers)
                    if (c != null && c.CurrentSpeed > 0.5f) moving = true;
            if (_engine != null)
            {
                float target = moving ? 0.09f * SfxVolume : 0f; // fix v2
                _engine.volume = Mathf.MoveTowards(
                    _engine.volume, target, deltaTime * 0.25f);
            }
        }

        /// <summary>Slider volume (menu + panel save): simpan + terapkan.</summary>
        public static void SetVolumes(float music, float sfx)
        {
            _musicVolume = Mathf.Clamp01(music);
            _sfxVolume = Mathf.Clamp01(sfx);
            PlayerPrefs.SetFloat(MusicKey, _musicVolume);
            PlayerPrefs.SetFloat(SfxKey, _sfxVolume);
            PlayerPrefs.Save();
            if (Instance != null) Instance.ApplyVolumes();
            if (RivalCartelManager.Instance != null)
                RivalCartelManager.Instance.SetSfxVolume(SfxVolume);
        }

        void ApplyVolumes()
        {
            if (_music != null) _music.volume = 0.17f * MusicVolume; // Fase B: lebih halus
            if (_wind != null) _wind.volume = 0.10f * MusicVolume; // fix v2
            if (_sfx != null) _sfx.volume = SfxVolume;
            if (_engine != null && !Application.isPlaying)
                _engine.volume = 0f;
            if (RivalCartelManager.Instance != null)
                RivalCartelManager.Instance.SetSfxVolume(SfxVolume);
        }

        // --------------------------------------------- klip prosedural
        const int Rate = 22050;

        static AudioClip ClipFrom(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Petikan gitar akustik: Karplus-Strong, pola arpeggio
        /// Am - F - C - E (rasa Meksiko/Spanyol), loop 8 detik.
        /// </summary>
        static AudioClip MakeGuitarLoop()
        {
            float seconds = 8f;
            var data = new float[Mathf.RoundToInt(Rate * seconds)];
            // Frekuensi nada dasar tiap akor (Hz).
            float[][] chords =
            {
                new[] { 110.00f, 164.81f, 220.00f, 261.63f, 329.63f }, // Am
                new[] { 87.31f, 130.81f, 174.61f, 220.00f, 261.63f },  // F
                new[] { 130.81f, 164.81f, 196.00f, 261.63f, 329.63f }, // C
                new[] { 82.41f, 123.47f, 164.81f, 207.65f, 246.94f },  // E
            };
            var rng = new System.Random(14014);
            for (int bar = 0; bar < 4; bar++)
            {
                var notes = chords[bar];
                for (int step = 0; step < 8; step++)
                {
                    float freq = notes[step % notes.Length] *
                                 (step >= 5 ? 2f : 1f);
                    int start = Mathf.RoundToInt(
                        (bar * 2f + step * 0.25f) * Rate);
                    Pluck(data, start, freq, 0.20f, rng);
                }
                // Bass di ketukan pertama.
                Pluck(data, Mathf.RoundToInt(bar * 2f * Rate),
                      notes[0] * 0.5f, 0.22f, rng);
            }
            SmoothLoop(data, 0.35f);
            Normalize(data, 0.40f); // Fase B
            return ClipFrom("GitarMeksikoProsedural", data);
        }

        static void Pluck(float[] data, int start, float freq, float amp,
                          System.Random rng)
        {
            int period = Mathf.Max(2, Mathf.RoundToInt(Rate / freq));
            var ring = new float[period];
            for (int i = 0; i < period; i++)
                ring[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
            // Fix v2: haluskan eksitasi noise (sumber buzz/
            // pecah di speaker kecil) dengan rata-rata tetangga.
            for (int pass = 0; pass < 3; pass++)
            {
                float prev = ring[period - 1];
                for (int i = 0; i < period; i++)
                {
                    float cur = ring[i];
                    float next = ring[(i + 1) % period];
                    ring[i] = 0.25f * prev + 0.5f * cur +
                              0.25f * next;
                    prev = cur;
                }
            }
            int length = Mathf.Min(data.Length - start,
                                   Mathf.RoundToInt(Rate * 1.4f));
            int idx = 0;
            for (int i = 0; i < length; i++)
            {
                float cur = ring[idx];
                float next = ring[(idx + 1) % period];
                ring[idx] = 0.993f * 0.5f * (cur + next); // fix v2: redaman lebih lembut
                float env = Mathf.Exp(-2.2f * i / Rate) *
                            Mathf.Min(1f, i / (Rate * 0.004f)); // attack 4ms anti-klik
                data[start + i] += cur * amp * env;
                idx = (idx + 1) % period;
            }
        }

        /// <summary>Angin gurun: noise lowpass + hembusan pelan, loop 6 dtk.</summary>
        static AudioClip MakeWindLoop()
        {
            int n = Rate * 6;
            var data = new float[n];
            var rng = new System.Random(777);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.02f * (white - lp);
                float gust = 0.55f + 0.45f *
                    Mathf.Sin(2f * Mathf.PI * i / (float)n * 3f);
                // Crossfade ujung agar loop mulus.
                float edge = Mathf.Min(1f, Mathf.Min(i, n - i) / (Rate * 0.5f));
                data[i] = lp * 2.4f * gust * edge;
            }
            Normalize(data, 0.38f);
            return ClipFrom("AnginGurunProsedural", data);
        }

        /// <summary>Mesin truk diesel: saw rendah + noise, loop 1 detik.</summary>
        static AudioClip MakeEngineLoop()
        {
            int n = Rate;
            var data = new float[n];
            var rng = new System.Random(55);
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float saw = 2f * (55f * t - Mathf.Floor(55f * t + 0.5f));
                float sub = Mathf.Sin(2f * Mathf.PI * 27.5f * t);
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.08f * (white - lp);
                data[i] = saw * 0.22f + sub * 0.30f + lp * 0.35f;
            }
            SmoothLoop(data, 0.4f);
            Normalize(data, 0.45f);
            return ClipFrom("MesinTrukProsedural", data);
        }

        /// <summary>Denting uang: dua nada sine tinggi berurutan.</summary>
        static AudioClip MakeCashChime()
        {
            int n = Mathf.RoundToInt(Rate * 0.45f);
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Exp(-7f * t);
                data[i] = (Mathf.Sin(2f * Mathf.PI * 1318f * t) * 0.5f +
                           Mathf.Sin(2f * Mathf.PI * 1760f *
                                     Mathf.Max(0f, t - 0.07f)) *
                           (t > 0.07f ? 0.5f : 0f)) * env;
            }
            Normalize(data, 0.5f);
            return ClipFrom("DentingUangProsedural", data);
        }

        /// <summary>Sirene polisi: nada naik-turun 650-950 Hz, 1,6 detik.</summary>
        static AudioClip MakeSiren()
        {
            int n = Mathf.RoundToInt(Rate * 1.6f);
            var data = new float[n];
            float phase = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)Rate;
                float freq = 800f + 150f * Mathf.Sin(2f * Mathf.PI * 0.9f * t);
                phase += 2f * Mathf.PI * freq / Rate;
                float env = Mathf.Min(1f, Mathf.Min(t, 1.6f - t) / 0.15f);
                data[i] = Mathf.Sin(phase) * 0.45f * env;
            }
            Normalize(data, 0.5f);
            return ClipFrom("SirenePolisiProsedural", data);
        }

        /// <summary>Lowpass satu kutub sirkular (loop tetap
        /// mulus) untuk membuang dengung frekuensi tinggi.</summary>
        static void SmoothLoop(float[] data, float alpha)
        {
            if (data == null || data.Length == 0) return;
            float lp = data[data.Length - 1];
            for (int pass = 0; pass < 2; pass++)
                for (int i = 0; i < data.Length; i++)
                {
                    lp += alpha * (data[i] - lp);
                    data[i] = lp;
                }
        }

        static void Normalize(float[] data, float peak)
        {
            float max = 0f;
            foreach (float v in data) max = Mathf.Max(max, Mathf.Abs(v));
            if (max <= 0.0001f) return;
            float scale = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= scale;
        }
    }
}
