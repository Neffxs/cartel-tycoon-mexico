using UnityEngine;
using UnityEngine.UI;
using GameTycoon.Core;

namespace GameTycoon.UI
{
    /// <summary>
    /// TAHAP 47: widget Radio Mobil Meksiko kompak di HUD
    /// (kiri-bawah, di atas label jalan/bangun): layar
    /// frekuensi + nama kanal, 3 tombol preset kanal
    /// (Desert Corridos / Late Night Lounge / Tactical
    /// Tension), tombol kanal sebelumnya/berikutnya, tombol
    /// daya, indikator equalizer bergerak, dan status
    /// musik adaptif — saat raid polisi / turf war /
    /// serangan rival, widget berubah merah "TEGANGAN"
    /// mengikuti crossfade perkusi MexicanRadioSystem.
    /// </summary>
    public class MexicanRadioUI : MonoBehaviour
    {
        public GameObject WidgetRoot { get; private set; }
        public string DisplayText =>
            _display != null ? _display.text : "";
        public string StatusText =>
            _status != null ? _status.text : "";

        static readonly Color[] ChannelAccents =
        {
            new Color(0.95f, 0.62f, 0.16f, 1f), // korido oranye
            new Color(0.55f, 0.45f, 0.95f, 1f), // lounge ungu
            new Color(0.25f, 0.75f, 0.65f, 1f), // taktis teal
        };

        Text _display;
        Text _status;
        Image _panelImage;
        Image _powerImage;
        Text _powerLabel;
        readonly Image[] _presetImages = new Image[3];
        readonly Image[] _eqBars = new Image[5];
        float _time;
        bool _initialized;
        // Cache kunci Refresh (Tick tiap frame): teks/warna
        // hanya dibangun ulang bila keadaan tampil berubah.
        bool _hasRefreshKey;
        bool _keyEnglish;
        bool _keyRadioOn;
        int _keyChannel = -1;
        int _keyTensionPct = int.MinValue;
        string _keyReason;
        int _keyCrossfadePct = int.MinValue;
        readonly float[] _eqHeights = new float[5];

        void Awake() => Init(null);

        void Start() => Init(null);

        /// <summary>Bangun widget (idempoten; perekam manual).</summary>
        public void Init(Canvas canvas)
        {
            if (canvas == null)
                canvas = FindFirstObjectByType<Canvas>();
            if (canvas == null) return;
            var radio = MexicanRadioSystem.Instance;
            if (radio == null)
                radio = FindFirstObjectByType<MexicanRadioSystem>();
            if (radio != null)
            {
                radio.Init();
                radio.OnRadioChanged -= Refresh;
                radio.OnRadioChanged += Refresh;
            }
            if (_initialized) { Refresh(); return; }
            _initialized = true;
            BuildWidget(canvas.transform);
            Refresh();
        }

        void OnDestroy()
        {
            var radio = MexicanRadioSystem.Instance;
            if (radio != null) radio.OnRadioChanged -= Refresh;
        }

        void Update()
        {
            if (Application.isPlaying) Tick(Time.deltaTime);
        }

        /// <summary>Animasi equalizer + status (perekam manual).</summary>
        public void Tick(float deltaTime)
        {
            _time += deltaTime;
            Refresh();
            var radio = MexicanRadioSystem.Instance;
            float level = radio != null && radio.RadioOn
                ? Mathf.Clamp01(radio.ChannelVolume * 2.4f +
                                radio.TensionLevel * 0.7f)
                : 0f;
            for (int i = 0; i < _eqBars.Length; i++)
            {
                if (_eqBars[i] == null) continue;
                float wave = 0.35f + 0.65f * Mathf.Abs(
                    Mathf.Sin(_time * (5f + i * 1.7f) + i * 1.3f));
                float height = 4f + 18f * level * wave;
                if (Mathf.Abs(height - _eqHeights[i]) < 0.05f)
                    continue;
                _eqHeights[i] = height;
                _eqBars[i].rectTransform.sizeDelta =
                    new Vector2(6f, height);
            }
        }

        // -------------------------------------------------- tombol
        public void PressChannel(int index)
        {
            var radio = MexicanRadioSystem.Instance;
            if (radio != null) radio.SetChannel(index);
            Refresh();
        }

        public void PressNext()
        {
            var radio = MexicanRadioSystem.Instance;
            if (radio != null) radio.NextChannel();
            Refresh();
        }

        public void PressPrevious()
        {
            var radio = MexicanRadioSystem.Instance;
            if (radio != null) radio.PreviousChannel();
            Refresh();
        }

        public void PressPower()
        {
            var radio = MexicanRadioSystem.Instance;
            if (radio != null) radio.TogglePower();
            Refresh();
        }

        public void Refresh()
        {
            if (_display == null) return;
            var radio = MexicanRadioSystem.Instance;
            bool english = GameSettingsManager.Instance != null &&
                           GameSettingsManager.Instance.IsEnglish;
            if (radio != null)
            {
                int tensionPct = radio.TensionLevel > 0.05f
                    ? Mathf.RoundToInt(radio.TensionLevel * 100f)
                    : -1;
                int crossfadePct = radio.CrossfadeProgress < 1f
                    ? Mathf.RoundToInt(
                        radio.CrossfadeProgress * 100f)
                    : 100;
                if (_hasRefreshKey && english == _keyEnglish &&
                    radio.RadioOn == _keyRadioOn &&
                    radio.ChannelIndex == _keyChannel &&
                    tensionPct == _keyTensionPct &&
                    radio.TensionReason == _keyReason &&
                    crossfadePct == _keyCrossfadePct)
                    return;
                _hasRefreshKey = true;
                _keyEnglish = english;
                _keyRadioOn = radio.RadioOn;
                _keyChannel = radio.ChannelIndex;
                _keyTensionPct = tensionPct;
                _keyReason = radio.TensionReason;
                _keyCrossfadePct = crossfadePct;
            }
            else _hasRefreshKey = false;
            if (radio == null)
            {
                _display.text = "RADIO";
                _status.text = english ? "not ready" : "belum siap";
                return;
            }
            _display.text = radio.RadioOn
                ? radio.ChannelFrequency + " — " +
                  radio.ChannelName
                : (english ? "RADIO OFF" : "RADIO MATI");
            _display.color = radio.RadioOn
                ? ChannelAccents[radio.ChannelIndex]
                : new Color(0.55f, 0.55f, 0.58f, 1f);
            if (!radio.RadioOn)
                _status.text = english
                    ? "legacy guitar playing"
                    : "gitar latar lama bermain";
            else if (radio.TensionLevel > 0.05f)
                _status.text = (english ? "TENSION: " : "TEGANGAN: ") +
                    ReasonText(radio.TensionReason, english) +
                    " " + Mathf.RoundToInt(radio.TensionLevel * 100f) +
                    "%";
            else if (radio.CrossfadeProgress < 1f)
                _status.text = (english ? "crossfading " :
                                "crossfade ") +
                    Mathf.RoundToInt(
                        radio.CrossfadeProgress * 100f) + "%";
            else
                _status.text = english ? "ON AIR" : "MENGUDARA";
            _status.color = radio.TensionLevel > 0.05f
                ? new Color(1f, 0.42f, 0.32f, 1f)
                : new Color(0.92f, 0.88f, 0.78f, 1f);
            if (_panelImage != null)
                _panelImage.color = radio.TensionLevel > 0.05f
                    ? new Color(0.30f, 0.08f, 0.06f, 0.96f)
                    : new Color(0.13f, 0.09f, 0.05f, 0.96f);
            for (int i = 0; i < _presetImages.Length; i++)
            {
                if (_presetImages[i] == null) continue;
                bool active = radio.RadioOn &&
                              radio.ChannelIndex == i;
                _presetImages[i].color = active
                    ? ChannelAccents[i]
                    : new Color(0.28f, 0.22f, 0.16f, 1f);
            }
            if (_powerImage != null)
                _powerImage.color = radio.RadioOn
                    ? new Color(0.16f, 0.48f, 0.22f, 1f)
                    : new Color(0.42f, 0.16f, 0.13f, 1f);
            if (_powerLabel != null)
                _powerLabel.text = radio.RadioOn
                    ? (english ? "ON" : "NYALA")
                    : (english ? "OFF" : "MATI");
        }

        static string ReasonText(string reason, bool english)
        {
            if (!english) return reason;
            if (reason == "RAID POLISI") return "POLICE RAID";
            if (reason == "SERANGAN RIVAL") return "RIVAL ATTACK";
            return reason; // TURF WAR sama di dua bahasa
        }

        // ------------------------------------------------------ UI
        void BuildWidget(Transform canvas)
        {
            var old = canvas.Find("WidgetRadioMeksiko");
            if (old != null) DestroyImmediate(old.gameObject);
            WidgetRoot = new GameObject("WidgetRadioMeksiko",
                typeof(RectTransform), typeof(Image));
            WidgetRoot.transform.SetParent(canvas, false);
            // Kiri-bawah HUD (area bebas di bawah kolom
            // SAMARAN/KONTRAK, di atas tombol bangun).
            Place(WidgetRoot.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  new Vector2(14f, 14f), new Vector2(386f, 94f));
            _panelImage = WidgetRoot.GetComponent<Image>();
            _panelImage.color = new Color(0.13f, 0.09f, 0.05f, 0.96f);
            var root = WidgetRoot.transform;

            _display = MakeText(root, "LayarRadio", "RADIO", 18,
                ChannelAccents[0], TextAnchor.MiddleLeft);
            _display.fontStyle = FontStyle.Bold;
            Place(_display.rectTransform, new Vector2(0f, 1f),
                  new Vector2(0f, 1f), new Vector2(12f, -6f),
                  new Vector2(286f, 28f));

            // Equalizer 5 batang di kanan layar.
            for (int i = 0; i < _eqBars.Length; i++)
            {
                var bar = new GameObject("EqRadio" + i,
                    typeof(RectTransform), typeof(Image));
                bar.transform.SetParent(root, false);
                Place(bar.GetComponent<RectTransform>(),
                      new Vector2(0f, 1f), new Vector2(0f, 0f),
                      new Vector2(304f + i * 10f, -36f),
                      new Vector2(6f, 10f));
                _eqBars[i] = bar.GetComponent<Image>();
                _eqBars[i].color = new Color(0.45f, 0.90f, 0.40f, 1f);
                _eqBars[i].raycastTarget = false;
            }

            MakeButton(root, "TombolRadioPrev",
                new Vector2(12f, 8f), new Vector2(44f, 30f),
                PressPrevious, out Text prevLabel, out _);
            prevLabel.text = "<<";
            for (int i = 0; i < 3; i++)
            {
                int index = i;
                MakeButton(root, "TombolRadioKanal" + (i + 1),
                    new Vector2(62f + i * 48f, 8f),
                    new Vector2(42f, 30f),
                    () => PressChannel(index),
                    out Text label, out _presetImages[i]);
                label.text = (i + 1).ToString();
            }
            MakeButton(root, "TombolRadioNext",
                new Vector2(206f, 8f), new Vector2(44f, 30f),
                PressNext, out Text nextLabel, out _);
            nextLabel.text = ">>";
            MakeButton(root, "TombolRadioDaya",
                new Vector2(318f, 8f), new Vector2(56f, 30f),
                PressPower, out _powerLabel, out _powerImage);
            _powerLabel.fontSize = 13;

            _status = MakeText(root, "StatusRadio", "MENGUDARA",
                15, new Color(0.92f, 0.88f, 0.78f, 1f),
                TextAnchor.MiddleLeft);
            _status.fontStyle = FontStyle.Bold;
            Place(_status.rectTransform, new Vector2(0f, 0f),
                  new Vector2(0f, 0f), new Vector2(12f, 42f),
                  new Vector2(362f, 22f));
        }

        GameObject MakeButton(Transform root, string name,
                              Vector2 pos, Vector2 size,
                              UnityEngine.Events.UnityAction action,
                              out Text label, out Image image)
        {
            var go = new GameObject(name, typeof(RectTransform),
                typeof(Image), typeof(Button));
            go.transform.SetParent(root, false);
            Place(go.GetComponent<RectTransform>(),
                  new Vector2(0f, 0f), new Vector2(0f, 0f),
                  pos, size);
            image = go.GetComponent<Image>();
            image.color = new Color(0.28f, 0.22f, 0.16f, 1f);
            go.GetComponent<Button>().onClick.AddListener(action);
            label = MakeText(go.transform, "Label" + name, "",
                16, Color.white, TextAnchor.MiddleCenter);
            label.fontStyle = FontStyle.Bold;
            Stretch(label.rectTransform);
            return go;
        }

        static void Place(RectTransform rect, Vector2 anchor,
                          Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rect.anchorMin = rect.anchorMax = anchor;
            rect.pivot = pivot;
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
        }

        static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        static Text MakeText(Transform parent, string name,
                             string content, int fontSize,
                             Color color, TextAnchor anchor)
        {
            var go = new GameObject(name, typeof(RectTransform),
                typeof(Text));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>(
                "LegacyRuntime.ttf");
            text.fontSize = fontSize;
            text.color = color;
            text.alignment = anchor;
            text.raycastTarget = false;
            text.text = content;
            return text;
        }
    }
}
