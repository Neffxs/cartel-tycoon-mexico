using System;
using UnityEngine;

namespace GameTycoon.Core
{
    /// <summary>
    /// TAHAP 47: Radio Meksiko &amp; Musik Latar Dinamis
    /// (Adaptive Audio). GameAudioManager Tahap 14 TIDAK
    /// diubah: sistem ini berdiri sendiri dengan AudioSource
    /// sendiri dan hanya meredam (duck) sumber gitar lama
    /// ("GitarMeksikoProsedural") selama radio menyala agar
    /// dua musik tidak bertumpuk; angin/mesin/SFX/sirene
    /// lama tetap jalan. Radio mati = gitar lama kembali.
    /// - 3 kanal musik prosedural/sintesis (tanpa file
    ///   eksternal, aman komersial), bisa diganti dari
    ///   widget radio HUD (MexicanRadioUI):
    ///   1) Desert Corridos  — petikan gitar cerah mayor
    ///      G-C-D-G + bass + shaker (rasa corrido jalanan).
    ///   2) Late Night Lounge — akor lembut Am7-Dm7 tempo
    ///      lambat + bass hangat + brush noise.
    ///   3) Tactical Tension  — ostinato minor rendah +
    ///      pulsa bass + tom jarang (siaga).
    /// - Pergantian kanal = crossfade nyata 1,2 detik
    ///   antar dua AudioSource (kanal lama memudar keluar,
    ///   kanal baru memudar masuk).
    /// - Musik adaptif: saat RAID POLISI aktif
    ///   (EconomyAndHeatManager.RaidSecondsRemaining &gt; 0),
    ///   TURF WAR berjalan (DiplomacyTurfWarSystem
    ///   .MissionActive), atau SERANGAN RIVAL aktif
    ///   (RivalCartelManager.AttackActive), lapisan perkusi
    ///   intens (kick/tom/snare 140 BPM) crossfade masuk
    ///   dan kanal radio di-duck ke 35%; keadaan aman =
    ///   perkusi memudar keluar, kanal kembali penuh.
    /// - Volume mengikuti slider Musik Tahap 14/45
    ///   (GameAudioManager.MusicVolume; master = listener).
    /// - Kanal terakhir, daya, dan statistik (ganti kanal,
    ///   aktivasi tegangan, detik mendengar) ikut save
    ///   JSON SaveLoadManager.
    /// </summary>
    public class MexicanRadioSystem : MonoBehaviour
    {
        public static MexicanRadioSystem Instance { get; private set; }

        public const int ChannelCount = 3;
        public const float CrossfadeSeconds = 1.2f;
        public const float TensionFadeSeconds = 0.9f;
        /// <summary>Faktor duck kanal saat perkusi tegangan masuk.</summary>
        public const float TensionDuckFactor = 0.35f;
        /// <summary>Volume dasar kanal radio (x slider Musik).</summary>
        public const float BaseChannelVolume = 0.46f;
        /// <summary>Volume dasar perkusi tegangan (x slider Musik).</summary>
        public const float BaseTensionVolume = 0.55f;

        public static readonly string[] ChannelNames =
        {
            "Desert Corridos",
            "Late Night Lounge",
            "Tactical Tension",
        };

        public static readonly string[] ChannelFrequencies =
        {
            "98.5 FM", "101.3 FM", "87.9 FM",
        };

        public int ChannelIndex { get; private set; }
        public bool RadioOn { get; private set; } = true;
        public string ChannelName => ChannelNames[ChannelIndex];
        public string ChannelFrequency =>
            ChannelFrequencies[ChannelIndex];

        /// <summary>Keadaan bahaya sedang menuntut perkusi intens.</summary>
        public bool TensionActive { get; private set; }
        /// <summary>Alasan tegangan: RAID POLISI / TURF WAR /
        /// SERANGAN RIVAL / kosong bila aman.</summary>
        public string TensionReason { get; private set; } = "";
        /// <summary>Level crossfade perkusi 0..1 saat ini.</summary>
        public float TensionLevel { get; private set; }
        /// <summary>Volume terdengar kanal aktif sekarang
        /// (sudah termasuk crossfade, duck, slider Musik).</summary>
        public float ChannelVolume { get; private set; }
        /// <summary>Volume terdengar perkusi tegangan sekarang.</summary>
        public float TensionVolume { get; private set; }
        /// <summary>Progres crossfade ganti kanal 0..1 (1 = selesai).</summary>
        public float CrossfadeProgress { get; private set; } = 1f;
        /// <summary>Gitar lama Tahap 14 sedang di-duck radio.</summary>
        public bool LegacyGuitarDucked { get; private set; }

        public int ChannelSwitches { get; private set; }
        public int TensionActivations { get; private set; }
        public float ListenSeconds { get; private set; }

        public event Action OnRadioChanged;

        AudioClip[] _channelClips;
        AudioClip _tensionClip;
        AudioSource _srcA, _srcB, _srcTension;
        bool _activeIsA = true;
        float _fadeFromVolume;   // volume sumber lama di awal fade
        bool _initialized;
        bool _subscribed;
        AudioSource _legacyGuitar; // cache sumber gitar lama

        void Awake() => Init();

        /// <summary>Inisialisasi (juga dipanggil perekam preview).</summary>
        public void Init()
        {
            if (_initialized) { Instance = this; Subscribe(); return; }
            _initialized = true;
            if (Instance != null && Instance != this)
            {
                if (Application.isPlaying) Destroy(gameObject);
                return;
            }
            Instance = this;
            _channelClips = new[]
            {
                MakeDesertCorridos(),
                MakeLateNightLounge(),
                MakeTacticalTension(),
            };
            _tensionClip = MakeTensionPercussion();
            _srcA = MakeSource(_channelClips[ChannelIndex]);
            _srcB = MakeSource(null);
            _srcTension = MakeSource(_tensionClip);
            _srcA.volume = 0f;
            _srcB.volume = 0f;
            _srcTension.volume = 0f;
            if (Application.isPlaying)
            {
                if (RadioOn) _srcA.Play();
                _srcTension.Play();
            }
            Subscribe();
            ApplyVolumes(1f);
        }

        AudioSource MakeSource(AudioClip clip)
        {
            var src = gameObject.AddComponent<AudioSource>();
            src.clip = clip;
            src.loop = true;
            src.playOnAwake = false;
            src.spatialBlend = 0f;
            return src;
        }

        void Subscribe()
        {
            if (_subscribed) return;
            var eco = EconomyAndHeatManager.Instance;
            if (eco == null) return;
            eco.OnPoliceRaid += HandlePoliceRaid;
            _subscribed = true;
        }

        void OnDestroy()
        {
            if (_subscribed && EconomyAndHeatManager.Instance != null)
                EconomyAndHeatManager.Instance.OnPoliceRaid -=
                    HandlePoliceRaid;
            if (Instance == this) Instance = null;
        }

        void HandlePoliceRaid(GameTycoon.Building.BuildingBase target)
        {
            // Tick berikutnya membaca RaidSecondsRemaining;
            // log bukti jalur event raid nyata terhubung.
            Debug.Log("TAHAP47_RADIO raid=" +
                      (target != null ? target.buildingName : "none") +
                      " kanal=" + ChannelName);
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>
        /// Majukan crossfade + deteksi bahaya. Di game dari
        /// Update; perekam preview memanggil manual per frame.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (!_initialized) Init();
            if (deltaTime <= 0f) return;
            Subscribe();

            string reason = DetectTensionReason();
            bool tension = reason.Length > 0;
            if (tension && !TensionActive)
            {
                TensionActivations++;
                Debug.Log("TAHAP47_TEGANGAN_MASUK alasan=" + reason +
                          " kanal=" + ChannelName);
            }
            else if (!tension && TensionActive)
            {
                Debug.Log("TAHAP47_TEGANGAN_KELUAR kanal=" +
                          ChannelName);
            }
            TensionActive = tension;
            TensionReason = reason;

            float tensionTarget = tension && RadioOn ? 1f : 0f;
            TensionLevel = Mathf.MoveTowards(
                TensionLevel, tensionTarget,
                deltaTime / TensionFadeSeconds);

            if (CrossfadeProgress < 1f)
                CrossfadeProgress = Mathf.Min(
                    1f, CrossfadeProgress +
                        deltaTime / CrossfadeSeconds);
            if (RadioOn) ListenSeconds += deltaTime;
            ApplyVolumes(deltaTime);
        }

        string DetectTensionReason()
        {
            var eco = EconomyAndHeatManager.Instance;
            if (eco != null && eco.RaidSecondsRemaining > 0f)
                return "RAID POLISI";
            var diplomacy = DiplomacyTurfWarSystem.Instance;
            if (diplomacy != null && diplomacy.MissionActive)
                return "TURF WAR";
            var rival = RivalCartelManager.Instance;
            if (rival != null && rival.AttackActive)
                return "SERANGAN RIVAL";
            return "";
        }

        // -------------------------------------------------- kendali
        /// <summary>Ganti kanal (0..2) dengan crossfade nyata.</summary>
        public void SetChannel(int index)
        {
            if (!_initialized) Init();
            index = Mathf.Clamp(index, 0, ChannelCount - 1);
            if (index == ChannelIndex && RadioOn) return;
            ChannelIndex = index;
            ChannelSwitches++;
            if (!RadioOn) RadioOn = true;
            StartCrossfade(_channelClips[index]);
            ApplyVolumes(0f);
            Debug.Log("TAHAP47_KANAL " + ChannelFrequency + " " +
                      ChannelName + " gantiKe=" + ChannelSwitches);
            OnRadioChanged?.Invoke();
        }

        /// <summary>Kanal berikutnya (tombol >> widget).</summary>
        public void NextChannel() =>
            SetChannel((ChannelIndex + 1) % ChannelCount);

        /// <summary>Kanal sebelumnya (tombol << widget).</summary>
        public void PreviousChannel() =>
            SetChannel((ChannelIndex + ChannelCount - 1) %
                       ChannelCount);

        /// <summary>Nyalakan/matikan radio. Mati = gitar lama
        /// Tahap 14 kembali terdengar, perkusi ikut padam.</summary>
        public void SetPower(bool on)
        {
            if (!_initialized) Init();
            if (RadioOn == on) return;
            RadioOn = on;
            if (on)
            {
                StartCrossfade(_channelClips[ChannelIndex]);
                if (Application.isPlaying && !_srcTension.isPlaying)
                    _srcTension.Play();
            }
            ApplyVolumes(0f);
            Debug.Log("TAHAP47_RADIO daya=" + (on ? "NYALA" : "MATI") +
                      " kanal=" + ChannelName);
            OnRadioChanged?.Invoke();
        }

        public void TogglePower() => SetPower(!RadioOn);

        void StartCrossfade(AudioClip clip)
        {
            var incoming = _activeIsA ? _srcB : _srcA;
            var outgoing = _activeIsA ? _srcA : _srcB;
            _fadeFromVolume = outgoing.volume;
            incoming.clip = clip;
            incoming.volume = 0f;
            if (Application.isPlaying)
            {
                if (!incoming.isPlaying) incoming.Play();
                if (!_srcTension.isPlaying) _srcTension.Play();
            }
            _activeIsA = !_activeIsA;
            CrossfadeProgress = 0f;
        }

        void ApplyVolumes(float deltaTime)
        {
            float music = GameAudioManager.MusicVolume;
            float duck = Mathf.Lerp(1f, TensionDuckFactor,
                                    TensionLevel);
            float target = RadioOn
                ? BaseChannelVolume * music * duck : 0f;
            var active = _activeIsA ? _srcA : _srcB;
            var fading = _activeIsA ? _srcB : _srcA;
            if (active != null)
                active.volume = target * CrossfadeProgress;
            if (fading != null)
                fading.volume = _fadeFromVolume *
                                (1f - CrossfadeProgress);
            ChannelVolume = active != null ? active.volume : 0f;
            TensionVolume = BaseTensionVolume * music * TensionLevel;
            if (_srcTension != null)
                _srcTension.volume = TensionVolume;
            DuckLegacyGuitar();
        }

        /// <summary>
        /// Redam sumber gitar GameAudioManager selama radio
        /// nyala (sumber dikenali dari nama klipnya). Radio
        /// mati = volume ApplyVolumes GameAudioManager persis
        /// (0,17 x slider Musik). Sumber di-cache: dulu
        /// GetComponents tiap Tick (alokasi/frame) DAN tidak
        /// pernah ketemu karena sumber GameAudioManager ada
        /// di child holder, bukan di GameObject-nya sendiri.
        /// </summary>
        void DuckLegacyGuitar()
        {
            if (_legacyGuitar == null)
            {
                var audio = GameAudioManager.Instance;
                if (audio == null)
                {
                    LegacyGuitarDucked = false;
                    return;
                }
                foreach (var src in
                         audio.GetComponentsInChildren<AudioSource>())
                {
                    if (src.clip != null &&
                        src.clip.name == "GitarMeksikoProsedural")
                    {
                        _legacyGuitar = src;
                        break;
                    }
                }
                if (_legacyGuitar == null)
                {
                    LegacyGuitarDucked = false;
                    return;
                }
            }
            _legacyGuitar.volume = RadioOn
                ? 0f : 0.17f * GameAudioManager.MusicVolume;
            LegacyGuitarDucked = RadioOn;
        }

        // -------------------------------------------- save / reset
        /// <summary>Game baru: kanal 1 menyala, statistik bersih.</summary>
        public void ResetRadio()
        {
            if (!_initialized) Init();
            ChannelIndex = 0;
            RadioOn = true;
            ChannelSwitches = 0;
            TensionActivations = 0;
            ListenSeconds = 0f;
            TensionLevel = 0f;
            TensionActive = false;
            TensionReason = "";
            var active = _activeIsA ? _srcA : _srcB;
            if (active != null) active.clip = _channelClips[0];
            CrossfadeProgress = 1f;
            ApplyVolumes(1f);
            OnRadioChanged?.Invoke();
        }

        /// <summary>Pulihkan dari save JSON (save lama = bawaan).</summary>
        public void RestoreState(int channelIndex, bool radioOn,
                                 int channelSwitches,
                                 int tensionActivations,
                                 float listenSeconds)
        {
            if (!_initialized) Init();
            ChannelIndex = Mathf.Clamp(channelIndex, 0,
                                       ChannelCount - 1);
            RadioOn = radioOn;
            ChannelSwitches = Mathf.Max(0, channelSwitches);
            TensionActivations = Mathf.Max(0, tensionActivations);
            ListenSeconds = Mathf.Max(0f, listenSeconds);
            var active = _activeIsA ? _srcA : _srcB;
            if (active != null)
            {
                active.clip = _channelClips[ChannelIndex];
                if (Application.isPlaying && RadioOn &&
                    !active.isPlaying)
                    active.Play();
            }
            CrossfadeProgress = 1f;
            ApplyVolumes(1f);
            OnRadioChanged?.Invoke();
        }

        /// <summary>Panjang klip kanal (detik) untuk verifikasi.</summary>
        public float ClipSeconds(int index) =>
            _channelClips != null &&
            index >= 0 && index < _channelClips.Length
                ? _channelClips[index].length : 0f;

        /// <summary>Panjang klip perkusi tegangan (detik).</summary>
        public float TensionClipSeconds =>
            _tensionClip != null ? _tensionClip.length : 0f;

        // --------------------------------------------- sintesis
        const int Rate = 22050;

        static AudioClip ClipFrom(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1,
                                        Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>
        /// Kanal 1 Desert Corridos: petikan Karplus-Strong
        /// cerah progresi mayor G-C-D-G (2 dtk/akor), bass
        /// ketukan 1 &amp; 3, shaker tiap seperdelapan. Loop 8 dtk.
        /// </summary>
        static AudioClip MakeDesertCorridos()
        {
            var data = new float[Rate * 8];
            float[][] chords =
            {
                new[] { 98.00f, 146.83f, 196.00f, 246.94f, 293.66f }, // G
                new[] { 130.81f, 164.81f, 196.00f, 261.63f, 329.63f }, // C
                new[] { 146.83f, 185.00f, 220.00f, 293.66f, 369.99f }, // D
                new[] { 98.00f, 146.83f, 196.00f, 246.94f, 392.00f }, // G
            };
            var rng = new System.Random(47001);
            for (int bar = 0; bar < 4; bar++)
            {
                var notes = chords[bar];
                for (int step = 0; step < 8; step++)
                {
                    float at = bar * 2f + step * 0.25f;
                    float freq = notes[step % notes.Length] *
                                 (step >= 5 ? 2f : 1f);
                    Pluck(data, at, freq, 0.34f, rng);
                    Shaker(data, at + 0.125f, 0.10f, rng);
                }
                Tone(data, bar * 2f, notes[0] * 0.5f, 0.9f, 0.42f,
                     harmonics: 0.25f);
                Tone(data, bar * 2f + 1f, notes[0] * 0.75f, 0.9f,
                     0.36f, harmonics: 0.25f);
            }
            Normalize(data, 0.82f);
            return ClipFrom("RadioDesertCorridos", data);
        }

        /// <summary>
        /// Kanal 2 Late Night Lounge: akor sine/triangle
        /// lembut Am7 - Dm7 - Fmaj7 - E7 (2 dtk/akor, attack
        /// lambat), bass hangat, brush noise sangat pelan.
        /// Loop 8 detik.
        /// </summary>
        static AudioClip MakeLateNightLounge()
        {
            var data = new float[Rate * 8];
            float[][] chords =
            {
                new[] { 110.00f, 164.81f, 196.00f, 261.63f }, // Am7
                new[] { 146.83f, 174.61f, 220.00f, 261.63f }, // Dm7
                new[] { 174.61f, 220.00f, 261.63f, 329.63f }, // Fmaj7
                new[] { 164.81f, 207.65f, 246.94f, 293.66f }, // E7
            };
            var rng = new System.Random(47002);
            for (int bar = 0; bar < 4; bar++)
            {
                foreach (float freq in chords[bar])
                    PadTone(data, bar * 2f, freq, 2.05f, 0.20f);
                Tone(data, bar * 2f, chords[bar][0] * 0.5f, 1.8f,
                     0.34f, harmonics: 0.12f);
                // Melodi lounge jarang: dua nada lembut.
                PadTone(data, bar * 2f + 0.5f,
                        chords[bar][3] * 2f, 0.9f, 0.10f);
                PadTone(data, bar * 2f + 1.25f,
                        chords[bar][2] * 2f, 0.7f, 0.08f);
                Brush(data, bar * 2f, 2f, 0.035f, rng);
            }
            Normalize(data, 0.72f);
            return ClipFrom("RadioLateNightLounge", data);
        }

        /// <summary>
        /// Kanal 3 Tactical Tension: pulsa bass minor rendah
        /// (A-A-C-A / F-F-G-E), ostinato petik pendek tiap
        /// seperdelapan, tom jarang. Loop 8 detik.
        /// </summary>
        static AudioClip MakeTacticalTension()
        {
            var data = new float[Rate * 8];
            float[] roots = { 55.00f, 55.00f, 65.41f, 55.00f,
                              43.65f, 43.65f, 49.00f, 41.20f };
            var rng = new System.Random(47003);
            for (int bar = 0; bar < 8; bar++)
            {
                float at = bar * 1f;
                for (int step = 0; step < 4; step++)
                    Tone(data, at + step * 0.25f, roots[bar],
                         0.22f, 0.50f, harmonics: 0.45f);
                for (int step = 0; step < 8; step++)
                {
                    float freq = roots[bar] * 4f *
                        (step % 4 == 3 ? 1.1892f : 1f); // minor 3rd
                    Pluck(data, at + step * 0.125f, freq, 0.16f,
                          rng);
                }
                if (bar % 2 == 1) Tom(data, at + 0.75f, 0.35f);
            }
            Normalize(data, 0.80f);
            return ClipFrom("RadioTacticalTension", data);
        }

        /// <summary>
        /// Lapisan perkusi intens 140 BPM: kick tiap ketukan,
        /// snare ketukan 2 &amp; 4, tom pengisi, shaker rapat.
        /// Loop 8 ketukan = 3,43 detik.
        /// </summary>
        static AudioClip MakeTensionPercussion()
        {
            float beat = 60f / 140f;
            var data = new float[Mathf.RoundToInt(Rate * beat * 8f)];
            var rng = new System.Random(47004);
            for (int i = 0; i < 8; i++)
            {
                float at = i * beat;
                Kick(data, at, 0.85f);
                if (i % 2 == 1) Snare(data, at, 0.55f, rng);
                Kick(data, at + beat * 0.5f, 0.45f);
                if (i >= 6) Tom(data, at + beat * 0.75f, 0.40f);
                for (int s = 0; s < 4; s++)
                    Shaker(data, at + s * beat * 0.25f,
                           s % 2 == 0 ? 0.16f : 0.10f, rng);
            }
            Normalize(data, 0.88f);
            return ClipFrom("RadioPerkusiTegangan", data);
        }

        // --------------------------------------- primitif bunyi
        static void Add(float[] data, int index, float value)
        {
            if (index >= 0 && index < data.Length)
                data[index] += value;
        }

        static void Pluck(float[] data, float atSeconds, float freq,
                          float amp, System.Random rng)
        {
            int start = Mathf.RoundToInt(atSeconds * Rate);
            int period = Mathf.Max(2, Mathf.RoundToInt(Rate / freq));
            var ring = new float[period];
            for (int i = 0; i < period; i++)
                ring[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
            int length = Mathf.Min(data.Length - start,
                                   Mathf.RoundToInt(Rate * 1.1f));
            int idx = 0;
            for (int i = 0; i < length; i++)
            {
                float cur = ring[idx];
                float next = ring[(idx + 1) % period];
                ring[idx] = 0.996f * 0.5f * (cur + next);
                Add(data, start + i,
                    cur * amp * Mathf.Exp(-2.4f * i / Rate));
                idx = (idx + 1) % period;
            }
        }

        static void Tone(float[] data, float atSeconds, float freq,
                         float seconds, float amp, float harmonics)
        {
            int start = Mathf.RoundToInt(atSeconds * Rate);
            int length = Mathf.RoundToInt(seconds * Rate);
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t / 0.01f) *
                            Mathf.Exp(-2.0f * t / seconds);
                float v = Mathf.Sin(2f * Mathf.PI * freq * t) +
                          harmonics *
                          Mathf.Sin(4f * Mathf.PI * freq * t);
                Add(data, start + i, v * amp * env);
            }
        }

        static void PadTone(float[] data, float atSeconds, float freq,
                            float seconds, float amp)
        {
            int start = Mathf.RoundToInt(atSeconds * Rate);
            int length = Mathf.RoundToInt(seconds * Rate);
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t / 0.45f) *
                            Mathf.Min(1f, (seconds - t) / 0.45f);
                float v = Mathf.Sin(2f * Mathf.PI * freq * t) +
                          0.18f *
                          Mathf.Sin(4f * Mathf.PI * freq * t);
                Add(data, start + i, v * amp * Mathf.Max(0f, env));
            }
        }

        static void Kick(float[] data, float atSeconds, float amp)
        {
            int start = Mathf.RoundToInt(atSeconds * Rate);
            int length = Mathf.RoundToInt(Rate * 0.22f);
            float phase = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate;
                float freq = Mathf.Lerp(130f, 45f, t / 0.22f);
                phase += 2f * Mathf.PI * freq / Rate;
                Add(data, start + i,
                    Mathf.Sin(phase) * amp * Mathf.Exp(-14f * t));
            }
        }

        static void Tom(float[] data, float atSeconds, float amp)
        {
            int start = Mathf.RoundToInt(atSeconds * Rate);
            int length = Mathf.RoundToInt(Rate * 0.30f);
            float phase = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate;
                float freq = Mathf.Lerp(180f, 90f, t / 0.30f);
                phase += 2f * Mathf.PI * freq / Rate;
                Add(data, start + i,
                    Mathf.Sin(phase) * amp * Mathf.Exp(-9f * t));
            }
        }

        static void Snare(float[] data, float atSeconds, float amp,
                          System.Random rng)
        {
            int start = Mathf.RoundToInt(atSeconds * Rate);
            int length = Mathf.RoundToInt(Rate * 0.16f);
            float hp = 0f, prev = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                hp = 0.72f * (hp + white - prev);
                prev = white;
                float body = Mathf.Sin(2f * Mathf.PI * 190f * t) *
                             0.4f;
                Add(data, start + i,
                    (hp + body) * amp * Mathf.Exp(-22f * t));
            }
        }

        static void Shaker(float[] data, float atSeconds, float amp,
                           System.Random rng)
        {
            int start = Mathf.RoundToInt(atSeconds * Rate);
            int length = Mathf.RoundToInt(Rate * 0.07f);
            float hp = 0f, prev = 0f;
            for (int i = 0; i < length; i++)
            {
                float t = i / (float)Rate;
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                hp = 0.85f * (hp + white - prev);
                prev = white;
                float env = Mathf.Sin(Mathf.PI *
                                      Mathf.Clamp01(t / 0.07f));
                Add(data, start + i, hp * amp * env);
            }
        }

        static void Brush(float[] data, float atSeconds,
                          float seconds, float amp,
                          System.Random rng)
        {
            int start = Mathf.RoundToInt(atSeconds * Rate);
            int length = Mathf.RoundToInt(seconds * Rate);
            float lp = 0f;
            for (int i = 0; i < length; i++)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += 0.05f * (white - lp);
                float t = i / (float)Rate;
                float env = Mathf.Min(1f, t / 0.4f) *
                            Mathf.Min(1f, (seconds - t) / 0.4f);
                Add(data, start + i,
                    lp * amp * Mathf.Max(0f, env));
            }
        }

        static void Normalize(float[] data, float peak)
        {
            float max = 0f;
            foreach (float v in data)
                max = Mathf.Max(max, Mathf.Abs(v));
            if (max <= 0.0001f) return;
            float scale = peak / max;
            for (int i = 0; i < data.Length; i++) data[i] *= scale;
        }
    }
}
